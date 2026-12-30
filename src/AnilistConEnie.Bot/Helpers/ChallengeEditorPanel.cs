using System.Globalization;
using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Interactivity;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>
/// Panel de <c>/challenges set</c>: crea o edita un challenge sobre un borrador que solo se escribe en la base
/// al tocar "Guardar".
/// </summary>
public class ChallengeEditorPanel(
    IChallengesRepository challengesRepository, InteractivityExtension interactivity, BadgesPublicador badgesPublicador, BadgesSettings settings)
{
    public const int MaxBadgesPorChallenge = 9;

    // Los componentes de challenges responden su propia interacción: el handler global no debe diferirlos.
    public const string PrefijoComponentes = "challenge-";

    private const int OpcionesPorSelect = 25;

    private static readonly TimeSpan Inactividad = TimeSpan.FromMinutes(5);

    // El token de la interacción vence a los 15 minutos; se corta antes para alcanzar a cerrar el panel.
    private static readonly TimeSpan VidaPanel = TimeSpan.FromMinutes(14);

    private const string BotonNombreLink = "challenge-editor-nombre-link";
    private const string BotonVencimiento = "challenge-editor-vencimiento";
    private const string BotonVeces = "challenge-editor-veces";
    private const string BotonEstado = "challenge-editor-estado";
    private const string BotonEditarBadges = "challenge-editor-editar-badges";
    private const string BotonVolver = "challenge-editor-volver";
    private const string BotonAgregarBadges = "challenge-editor-agregar-badges";
    private const string BotonReemplazarBadge = "challenge-editor-reemplazar-unico";
    private const string SelectQuitarBadge = "challenge-editor-quitar-badge";
    private const string SelectReemplazarBadge = "challenge-editor-reemplazar-badge";
    private const string SelectCategoria = "challenge-editor-categoria";
    private const string BotonGuardar = "challenge-editor-guardar";
    private const string BotonDescartar = "challenge-editor-descartar";
    private const string SelectElegirChallenge = "challenge-editor-elegir";

    private const string InputNombre = "nombre";
    private const string InputLink = "link";
    private const string InputVencimiento = "vencimiento";
    private const string InputVeces = "veces";
    private const string InputImagenes = "imagenes";

    private static readonly string[] ExtensionesImagen = [".png", ".jpg", ".jpeg", ".gif", ".webp"];

    private enum TipoModal { NombreLink, Vencimiento, Reabrir, Veces, Badges, ReemplazarBadge }

    private enum Cierre { Guardado, Descartado, Expirado }

    private sealed class Sesion
    {
        public required ChallengeBorrador Original { get; init; }
        public required ChallengeBorrador Borrador { get; set; }
        public required List<Challenge> Existentes { get; set; }
        public required List<ChallengeCategoria> Categorias { get; set; }
        public int UsuariosCompletaron { get; init; }
        public int MaxCompletadosDeUnUsuario { get; init; }
        public string? Aviso { get; set; }
        public bool EditandoBadges { get; set; }
    }

    public async Task EjecutarAsync(SlashCommandContext ctx, bool crear)
    {
        List<Challenge> existentes = await challengesRepository.GetLista();
        List<ChallengeCategoria> categorias = await challengesRepository.GetCategorias();

        Sesion sesion;
        DiscordInteraction ancla;
        DateTimeOffset limite;

        if (crear)
        {
            ChallengeBorrador nuevo = new();
            string modalId = $"challenge-editor-nuevo-{ctx.Interaction.Id}";
            await ctx.Interaction.CreateResponseAsync(DiscordInteractionResponseType.Modal, ModalNombreLink(modalId, "Nuevo challenge", nuevo));

            InteractivityResult<ModalSubmittedEventArgs> modal =
                await interactivity.WaitForModalAsync(modalId, ctx.User, Inactividad).EsperandoUsuario();
            if (modal.TimedOut) return;

            await modal.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredChannelMessageWithSource);
            ancla = modal.Result.Interaction;
            limite = DateTimeOffset.UtcNow.Add(VidaPanel);
            sesion = new Sesion
            {
                Original = nuevo,
                Borrador = nuevo with { Nombre = DiscordInteractivity.TextoModal(modal.Result, InputNombre), Link = DiscordInteractivity.TextoModal(modal.Result, InputLink) },
                Existentes = existentes,
                Categorias = categorias
            };
        }
        else
        {
            await ctx.DeferResponseAsync();
            ancla = ctx.Interaction;
            limite = DateTimeOffset.UtcNow.Add(VidaPanel);

            Challenge? challenge = await ElegirChallengeAsync(ancla, ctx.User, existentes, categorias, limite);
            if (challenge is null) return;

            List<ChallengeBadge> badges = await challengesRepository.GetBadges(challenge.Nombre);
            List<ChallengeCompletado> completaron = await challengesRepository.GetListaUsuariosCompletaron(challenge.Nombre);
            ChallengeBorrador original = ChallengeEditor.Desde(challenge, badges);
            sesion = new Sesion
            {
                Original = original,
                Borrador = original,
                Existentes = existentes,
                Categorias = categorias,
                UsuariosCompletaron = completaron.Count,
                MaxCompletadosDeUnUsuario = completaron.Count == 0 ? 0 : completaron.Max(x => x.Completados)
            };
        }

        await EditarAsync(ancla, sesion, ctx.User, limite);
    }

    private async Task<Challenge?> ElegirChallengeAsync(
        DiscordInteraction ancla, DiscordUser usuario, List<Challenge> existentes, List<ChallengeCategoria> categorias, DateTimeOffset limite)
    {
        if (existentes.Count == 0)
        {
            await ancla.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("No hay challenges para editar.")));
            return null;
        }

        List<Challenge> ordenados = ChallengeEditor.OrdenParaElegir(existentes);
        int totalPaginas = (ordenados.Count + OpcionesPorSelect - 1) / OpcionesPorSelect;
        int pagina = 0;

        while (true)
        {
            DiscordMessage mensaje = await ancla.EditOriginalResponseAsync(RenderEleccion(ordenados, categorias, pagina, totalPaginas, cerrado: null));

            TimeSpan restante = limite - DateTimeOffset.UtcNow;
            (ComponentInteractionCreatedEventArgs? componente, _) = restante <= TimeSpan.Zero
                ? (null, null)
                : await DiscordInteractivity.EsperarInteraccionAsync(interactivity, mensaje, usuario, null, haySelect: true, restante < Inactividad ? restante : Inactividad);

            if (componente is null)
            {
                await ancla.EditOriginalResponseAsync(RenderEleccion(ordenados, categorias, pagina, totalPaginas, "Se agotó el tiempo para elegir el challenge."));
                return null;
            }

            await componente.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            switch (componente.Id)
            {
                case SelectElegirChallenge:
                    Challenge? elegido = long.TryParse(componente.Values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out long id)
                        ? ordenados.Find(x => x.Id == id)
                        : null;
                    if (elegido is not null) return elegido;
                    break;
                case BotonDescartar:
                    await ancla.EditOriginalResponseAsync(RenderEleccion(ordenados, categorias, pagina, totalPaginas, "Edición cancelada."));
                    return null;
                default:
                    pagina = DiscordInteractivity.NuevaPagina(componente.Id, pagina, totalPaginas);
                    break;
            }
        }
    }

    private static DiscordWebhookBuilder RenderEleccion(
        List<Challenge> ordenados, List<ChallengeCategoria> categorias, int pagina, int totalPaginas, string? cerrado)
    {
        string texto = "## Editar challenge\nElige el challenge a editar.";
        if (totalPaginas > 1) texto += $"\n-# Página {pagina + 1}/{totalPaginas} · {ordenados.Count} challenges";
        if (cerrado is not null) texto = $"## Editar challenge\n-# {cerrado}";

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .EnableV2Components()
            .AddContainerComponent(new DiscordContainerComponent([new DiscordTextDisplayComponent(texto)],
                color: cerrado is null ? DiscordColor.Blurple : DiscordColor.Gray));

        if (cerrado is not null) return builder;

        IEnumerable<DiscordSelectComponentOption> opciones = ordenados
            .Skip(pagina * OpcionesPorSelect)
            .Take(OpcionesPorSelect)
            .Select(c => new DiscordSelectComponentOption(StringHelper.Recortar(c.Nombre, 100), c.Id.ToString(CultureInfo.InvariantCulture), DescripcionOpcion(c, categorias)));

        builder.AddActionRowComponent(new DiscordSelectComponent(SelectElegirChallenge, "Elige un challenge…", opciones));

        List<DiscordButtonComponent> botones = [];
        if (totalPaginas > 1)
            botones.AddRange(DiscordInteractivity.BotonesNavegacion(pagina == 0, pagina == totalPaginas - 1));
        botones.Add(new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonDescartar, "Cancelar"));
        builder.AddActionRowComponent(botones);

        return builder;
    }

    private static string DescripcionOpcion(Challenge c, List<ChallengeCategoria> categorias)
    {
        string estado = (c.Disponible, c.Vencimiento) switch
        {
            (true, { } v) => $"Disponible · vence el {v.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}",
            (true, null) => "Disponible · sin límite de tiempo",
            _ => "No disponible"
        };
        return categorias.Find(x => x.Id == c.CategoriaId) is { } categoria ? $"{categoria.Nombre} · {estado}" : estado;
    }

    private async Task EditarAsync(DiscordInteraction ancla, Sesion sesion, DiscordUser usuario, DateTimeOffset limite)
    {
        (string Id, TipoModal Tipo, int Indice)? modalAbierto = null;

        while (true)
        {
            List<ProblemaChallenge> problemas = Problemas(sesion);
            DiscordMessage panel = await ancla.EditOriginalResponseAsync(Render(sesion, problemas, cierre: null));
            sesion.Aviso = null;

            TimeSpan restante = limite - DateTimeOffset.UtcNow;
            if (restante <= TimeSpan.Zero) break;

            (ComponentInteractionCreatedEventArgs? componente, ModalSubmittedEventArgs? modal) = await DiscordInteractivity.EsperarInteraccionAsync(
                interactivity, panel, usuario, modalAbierto?.Id, haySelect: true, restante < Inactividad ? restante : Inactividad);

            if (modal is not null)
            {
                await modal.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                AplicarModal(sesion, modalAbierto!.Value.Tipo, modalAbierto.Value.Indice, modal);
                modalAbierto = null;
                continue;
            }

            modalAbierto = null;
            if (componente is null) break;

            DiscordInteraction interaccion = componente.Interaction;
            switch (componente.Id)
            {
                case BotonNombreLink:
                    modalAbierto = await AbrirModalAsync(interaccion, TipoModal.NombreLink, id => ModalNombreLink(id, "Nombre y link", sesion.Borrador));
                    break;
                case BotonVencimiento:
                    modalAbierto = await AbrirModalAsync(interaccion, TipoModal.Vencimiento, id => ModalVencimiento(id, "Vencimiento", sesion.Borrador));
                    break;
                case BotonVeces:
                    modalAbierto = await AbrirModalAsync(interaccion, TipoModal.Veces, id => ModalVeces(id, sesion.Borrador));
                    break;
                case BotonEditarBadges:
                case BotonVolver:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    sesion.EditandoBadges = componente.Id == BotonEditarBadges;
                    break;
                case BotonAgregarBadges:
                    modalAbierto = await AbrirModalAsync(interaccion, TipoModal.Badges, id => ModalBadges(id, sesion.Borrador));
                    break;
                case BotonEstado when ChallengeEditor.AccionEstado(sesion.Borrador, RelojServidor.Hoy) == AccionEstadoChallenge.ReabrirConFechaNueva:
                    modalAbierto = await AbrirModalAsync(interaccion, TipoModal.Reabrir, id => ModalVencimiento(id, "Reabrir: nueva fecha", sesion.Borrador with { Vencimiento = null }));
                    break;
                case BotonEstado:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    sesion.Borrador = sesion.Borrador with { Disponible = !sesion.Borrador.Disponible };
                    break;
                case SelectQuitarBadge:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    if (IndiceElegido(componente) is { } quitar && quitar < sesion.Borrador.Badges.Count)
                    {
                        bool estabaGuardado = sesion.Borrador.Badges[quitar].Id is not null;
                        sesion.Borrador = ChallengeEditor.QuitarBadge(sesion.Borrador, quitar);
                        if (estabaGuardado)
                            sesion.Aviso = $"Se quitó el {ChallengeBadges.Etiqueta(quitar)}. Al guardar, los usuarios que lo tenían lo pierden; " +
                                           "si solo hay que cambiar la imagen, descarta y usa **Reemplazar imagen**.";
                    }
                    break;
                case SelectCategoria:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    if (long.TryParse(componente.Values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out long categoriaId))
                        sesion.Borrador = sesion.Borrador with { CategoriaId = categoriaId };
                    break;
                case BotonReemplazarBadge:
                    modalAbierto = await AbrirModalAsync(interaccion, TipoModal.ReemplazarBadge, id => ModalReemplazarBadge(id, 0), 0);
                    break;
                case SelectReemplazarBadge:
                    if (IndiceElegido(componente) is { } reemplazar && reemplazar < sesion.Borrador.Badges.Count)
                        modalAbierto = await AbrirModalAsync(interaccion, TipoModal.ReemplazarBadge, id => ModalReemplazarBadge(id, reemplazar), reemplazar);
                    else
                        await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    break;
                case BotonGuardar:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    if (await GuardarAsync(sesion))
                    {
                        await ancla.EditOriginalResponseAsync(Render(sesion, [], Cierre.Guardado));
                        return;
                    }
                    break;
                case BotonDescartar:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    await ancla.EditOriginalResponseAsync(Render(sesion, [], Cierre.Descartado));
                    return;
                default:
                    await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                    break;
            }
        }

        await ancla.EditOriginalResponseAsync(Render(sesion, Problemas(sesion), Cierre.Expirado));
    }

    private static List<ProblemaChallenge> Problemas(Sesion sesion) =>
        ChallengeEditor.Validar(sesion.Borrador, sesion.Existentes, sesion.Categorias, sesion.MaxCompletadosDeUnUsuario, RelojServidor.Hoy);

    private async Task<bool> GuardarAsync(Sesion sesion)
    {
        sesion.Existentes = await challengesRepository.GetLista();
        sesion.Categorias = await challengesRepository.GetCategorias();
        if (!ChallengeEditor.PuedeGuardarse(Problemas(sesion)))
        {
            sesion.Aviso = "No se guardó: hay problemas por resolver.";
            return false;
        }

        ResultadoPublicarBadges publicacion = await badgesPublicador.PublicarAsync(sesion.Borrador);
        if (publicacion.Error is not null)
        {
            sesion.Borrador = publicacion.Borrador;
            sesion.Aviso = $"No se guardó: {publicacion.Error}";
            return false;
        }

        ChallengeBorrador vista = sesion.Borrador;
        ChallengeBorrador b = publicacion.Borrador;
        long? id = await challengesRepository.Guardar(b.Id, b.Nombre.Trim(), b.Link.Trim(), b.Disponible, b.Vencimiento, b.MaxCompletados, b.CategoriaId!.Value,
            [.. b.Badges.Select(x => (x.Id, x.Url!))]);
        if (id is null)
        {
            sesion.Borrador = b;
            sesion.Aviso = "No se guardó: el challenge ya no existe.";
            return false;
        }

        sesion.Borrador = vista with { Id = id };
        return true;
    }


    private static async Task<(string, TipoModal, int)> AbrirModalAsync(DiscordInteraction interaccion, TipoModal tipo, Func<string, DiscordModalBuilder> modal, int indice = -1)
    {
        string id = $"challenge-editor-{tipo}-{interaccion.Id}".ToLowerInvariant();
        await interaccion.CreateResponseAsync(DiscordInteractionResponseType.Modal, modal(id));
        return (id, tipo, indice);
    }

    private static int? IndiceElegido(ComponentInteractionCreatedEventArgs componente) =>
        int.TryParse(componente.Values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out int indice) ? indice : null;

    private void AplicarModal(Sesion sesion, TipoModal tipo, int indice, ModalSubmittedEventArgs modal)
    {
        switch (tipo)
        {
            case TipoModal.NombreLink:
                sesion.Borrador = sesion.Borrador with { Nombre = DiscordInteractivity.TextoModal(modal, InputNombre), Link = DiscordInteractivity.TextoModal(modal, InputLink) };
                break;

            case TipoModal.Vencimiento:
            case TipoModal.Reabrir:
                string texto = DiscordInteractivity.TextoModal(modal, InputVencimiento);
                if (!ChallengeEditor.TryParsearVencimiento(texto, out DateTime? vencimiento))
                {
                    sesion.Aviso = $"Fecha `{texto}` inválida: usa el formato dd/MM/yyyy.";
                    break;
                }

                if (tipo == TipoModal.Vencimiento && vencimiento is null && !sesion.Borrador.Disponible)
                    sesion.Aviso = "Sin fecha de vencimiento, el challenge vuelve a estar disponible.";

                sesion.Borrador = tipo == TipoModal.Reabrir
                    ? sesion.Borrador with { Vencimiento = vencimiento, Disponible = true }
                    : ChallengeEditor.CambiarVencimiento(sesion.Borrador, vencimiento);
                break;

            case TipoModal.Veces:
                string veces = DiscordInteractivity.TextoModal(modal, InputVeces);
                if (ChallengeEditor.TryParsearVeces(veces, out int maxCompletados))
                    sesion.Borrador = sesion.Borrador with { MaxCompletados = maxCompletados };
                else
                    sesion.Aviso = $"`{veces}` no es una cantidad válida: debe ser un número entero mayor o igual a 1.";
                break;

            case TipoModal.Badges:
                ResultadoAgregarBadges resultado = ChallengeEditor.AgregarBadges(sesion.Borrador, Imagenes(modal), MaxBadgesPorChallenge, settings.MaxTamanoBytes);
                sesion.Borrador = resultado.Borrador;
                sesion.Aviso = AvisoBadges(resultado);
                break;

            case TipoModal.ReemplazarBadge:
                (ChallengeBorrador reemplazado, ResultadoReemplazoBadge resultadoReemplazo) =
                    ChallengeEditor.ReemplazarBadge(sesion.Borrador, indice, Imagenes(modal).FirstOrDefault(), settings.MaxTamanoBytes);
                sesion.Borrador = reemplazado;
                sesion.Aviso = resultadoReemplazo switch
                {
                    ResultadoReemplazoBadge.Reemplazado =>
                        $"Se reemplazó la imagen del {ChallengeBadges.Etiqueta(indice)}: se publica al guardar. Los usuarios que lo tenían lo conservan.",
                    ResultadoReemplazoBadge.ImagenInvalida => $"No se reemplazó: el archivo debe ser {RequisitosImagen}.",
                    _ => "No se reemplazó: el badge ya no existe."
                };
                break;
        }
    }

    private string RequisitosImagen => $"una imagen PNG, JPG, GIF o WebP de hasta {settings.MaxTamanoBytes / (1024 * 1024)} MB";

    private static IEnumerable<ImagenAdjunta> Imagenes(ModalSubmittedEventArgs modal) =>
        DiscordInteractivity.ArchivosModal(modal, InputImagenes).Select(x => new ImagenAdjunta(x.Url ?? string.Empty, x.MediaType, x.FileSize));

    private string AvisoBadges(ResultadoAgregarBadges r)
    {
        List<string> partes = [$"Se agregaron {r.Agregadas} badge(s)."];
        if (r.Invalidas > 0) partes.Add($"{r.Invalidas} ignorada(s): cada archivo debe ser {RequisitosImagen}.");
        if (r.Excedidas > 0) partes.Add($"{r.Excedidas} ignorada(s) por superar el máximo de {MaxBadgesPorChallenge}.");
        return string.Join(' ', partes);
    }

    private static DiscordModalBuilder ModalNombreLink(string id, string titulo, ChallengeBorrador b) => new DiscordModalBuilder()
        .WithCustomId(id)
        .WithTitle(titulo)
        .AddTextInput(new DiscordTextInputComponent(InputNombre, "Nombre del challenge", NullSiVacio(b.Nombre), true, DiscordTextInputStyle.Short, 1, 100), "Nombre")
        .AddTextInput(new DiscordTextInputComponent(InputLink, "https://anilist.co/activity/...", NullSiVacio(b.Link), true, DiscordTextInputStyle.Short, 1, 500), "Link del post en AniList");

    private static DiscordModalBuilder ModalVencimiento(string id, string titulo, ChallengeBorrador b) => new DiscordModalBuilder()
        .WithCustomId(id)
        .WithTitle(titulo)
        .AddTextInput(new DiscordTextInputComponent(InputVencimiento, "dd/MM/yyyy", b.Vencimiento?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), false, DiscordTextInputStyle.Short, 0, 10),
            "Fecha de vencimiento", "Déjalo vacío para que no tenga límite de tiempo.");

    private static DiscordModalBuilder ModalVeces(string id, ChallengeBorrador b) => new DiscordModalBuilder()
        .WithCustomId(id)
        .WithTitle("Veces que se puede completar")
        .AddTextInput(new DiscordTextInputComponent(InputVeces, "1", b.MaxCompletados.ToString(CultureInfo.InvariantCulture), true, DiscordTextInputStyle.Short, 1, 3),
            "Máximo de veces por usuario", "Con 1 se completa una sola vez; con más, el mismo usuario puede repetirlo.");

    private static DiscordModalBuilder ModalBadges(string id, ChallengeBorrador b) => new DiscordModalBuilder()
        .WithCustomId(id)
        .WithTitle("Agregar badges")
        .AddFileUpload(new DiscordFileUploadComponent(InputImagenes, 1, MaxBadgesPorChallenge - b.Badges.Count, true, ExtensionesImagen),
            "Imágenes de los badges", "Puedes subir varias: se agregan en el orden en que las adjuntes.");

    private static DiscordModalBuilder ModalReemplazarBadge(string id, int indice) => new DiscordModalBuilder()
        .WithCustomId(id)
        .WithTitle($"Reemplazar imagen del {ChallengeBadges.Etiqueta(indice)}")
        .AddFileUpload(new DiscordFileUploadComponent(InputImagenes, 1, 1, true, ExtensionesImagen),
            "Nueva imagen", "Los usuarios que ya tienen este badge lo conservan.");

    private static string? NullSiVacio(string texto) => string.IsNullOrWhiteSpace(texto) ? null : texto;

    private static DiscordWebhookBuilder Render(Sesion sesion, List<ProblemaChallenge> problemas, Cierre? cierre)
    {
        ChallengeBorrador b = sesion.Borrador;
        bool esNuevo = sesion.Original.Id is null;
        bool hayCambios = ChallengeEditor.HayCambios(sesion.Original, b);

        string encabezado = $"## {(string.IsNullOrWhiteSpace(b.Nombre) ? "(sin nombre)" : b.Nombre.Trim())}";
        encabezado += cierre switch
        {
            Cierre.Guardado => esNuevo ? "\n✅ Challenge creado" : "\n✅ Challenge guardado",
            Cierre.Descartado => "\n-# Edición descartada, no se guardó ningún cambio.",
            Cierre.Expirado => hayCambios || esNuevo
                ? "\n-# Panel cerrado por inactividad: los cambios sin guardar se descartaron."
                : "\n-# Panel cerrado por inactividad.",
            _ => esNuevo ? "\n-# Nuevo challenge (sin guardar)" : hayCambios ? "\n-# Cambios sin guardar" : string.Empty
        };

        string vencimiento = b.Vencimiento is { } v ? v.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "Sin límite";
        string categoria = sesion.Categorias.Find(x => x.Id == b.CategoriaId)?.Nombre ?? "(sin elegir)";
        string datos =
            $"**Categoría:** {categoria}\n" +
            $"**Post:** {(string.IsNullOrWhiteSpace(b.Link) ? "(sin link)" : b.Link.Trim())}\n" +
            $"**Estado:** {(b.Disponible ? "🟢 Disponible" : "🔴 No disponible")}\n" +
            $"**Vencimiento:** {vencimiento}\n" +
            $"**Se puede completar:** {(b.MaxCompletados == 1 ? "una sola vez por usuario" : $"hasta {b.MaxCompletados} veces por usuario")}";
        if (!esNuevo) datos += $"\n**Completado por:** {sesion.UsuariosCompletaron} usuario(s)";

        List<DiscordComponent> componentes =
        [
            new DiscordTextDisplayComponent(encabezado),
            new DiscordTextDisplayComponent(datos),
            new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small)
        ];

        if (b.Badges.Count == 0)
        {
            componentes.Add(new DiscordTextDisplayComponent("**Badges:** (ninguno)"));
        }
        else
        {
            string titulo = b.Badges.Count > 1 ? $"**Badges ({b.Badges.Count}/{MaxBadgesPorChallenge}):**\n-# En orden: Badge 1, Badge 2…" : "**Badge:**";
            componentes.Add(new DiscordTextDisplayComponent(titulo));
            componentes.Add(new DiscordMediaGalleryComponent(
                b.Badges.Select((badge, i) => new DiscordMediaGalleryItem(badge.Vista, description: ChallengeBadges.Etiqueta(i)))));
        }

        List<string> lineasProblemas = [.. problemas.Select(p => $"{(ChallengeEditor.EsBloqueante(p) ? "⛔" : "⚠️")} {TextoProblema(p, sesion)}")];
        if (sesion.Aviso is not null && cierre is null) lineasProblemas.Add($"ℹ️ {sesion.Aviso}");
        if (lineasProblemas.Count > 0)
        {
            componentes.Add(new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small));
            componentes.Add(new DiscordTextDisplayComponent(string.Join('\n', lineasProblemas)));
        }

        DiscordColor color = cierre switch
        {
            Cierre.Guardado => DiscordColor.Green,
            Cierre.Descartado or Cierre.Expirado => DiscordColor.Gray,
            _ => DiscordColor.Blurple
        };

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .EnableV2Components()
            .AddContainerComponent(new DiscordContainerComponent(componentes, color: color));

        if (cierre is null)
        {
            if (sesion.EditandoBadges) AgregarControlesBadges(builder, b);
            else AgregarControles(builder, sesion, problemas, hayCambios || esNuevo);
        }

        return builder;
    }

    private static void AgregarControles(DiscordWebhookBuilder builder, Sesion sesion, List<ProblemaChallenge> problemas, bool hayCambios)
    {
        ChallengeBorrador b = sesion.Borrador;

        builder.AddActionRowComponent(
            new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonNombreLink, "Nombre y link"),
            new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonVencimiento, "Vencimiento"),
            new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonVeces, "Veces que se puede completar"));

        string? textoEstado = ChallengeEditor.AccionEstado(b, RelojServidor.Hoy) switch
        {
            AccionEstadoChallenge.DarPorVencido => "Dar por vencido",
            AccionEstadoChallenge.ReabrirConFechaNueva => "Reabrir (nueva fecha)",
            AccionEstadoChallenge.Reabrir => "Reabrir",
            _ => null
        };

        List<DiscordComponent> fila2 = [];
        if (textoEstado is not null)
            fila2.Add(new DiscordButtonComponent(b.Disponible ? DiscordButtonStyle.Danger : DiscordButtonStyle.Success, BotonEstado, textoEstado));
        fila2.Add(b.Badges.Count == 0
            ? new DiscordButtonComponent(DiscordButtonStyle.Primary, BotonAgregarBadges, "Agregar badges")
            : new DiscordButtonComponent(DiscordButtonStyle.Primary, BotonEditarBadges, "Editar badges"));
        if (!problemas.Contains(ProblemaChallenge.LinkInvalido))
            fila2.Add(new DiscordLinkButtonComponent(b.Link.Trim(), "Ver post"));
        builder.AddActionRowComponent(new DiscordActionRowComponent(fila2));

        if (sesion.Categorias.Count > 0)
        {
            builder.AddActionRowComponent(new DiscordSelectComponent(SelectCategoria, "Categoría…",
                sesion.Categorias.Take(OpcionesPorSelect).Select(c => new DiscordSelectComponentOption(
                    StringHelper.Recortar(c.Nombre, 100), c.Id.ToString(CultureInfo.InvariantCulture), isDefault: c.Id == b.CategoriaId))));
        }

        builder.AddActionRowComponent(
            new DiscordButtonComponent(DiscordButtonStyle.Success, BotonGuardar, "Guardar", !hayCambios || !ChallengeEditor.PuedeGuardarse(problemas)),
            new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonDescartar, "Descartar"));
    }

    private static void AgregarControlesBadges(DiscordWebhookBuilder builder, ChallengeBorrador b)
    {
        List<DiscordComponent> botones =
        [
            new DiscordButtonComponent(DiscordButtonStyle.Primary, BotonAgregarBadges, "Agregar badges", b.Badges.Count >= MaxBadgesPorChallenge)
        ];
        if (b.Badges.Count == 1)
            botones.Add(new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonReemplazarBadge, "Reemplazar imagen"));
        builder.AddActionRowComponent(new DiscordActionRowComponent(botones));

        if (b.Badges.Count > 1)
        {
            builder.AddActionRowComponent(new DiscordSelectComponent(SelectReemplazarBadge, "Reemplazar imagen de…", OpcionesBadges(b)));
            builder.AddActionRowComponent(new DiscordSelectComponent(SelectQuitarBadge, "Quitar badge…", OpcionesBadges(b)));
        }

        builder.AddActionRowComponent(new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonVolver, "Volver"));
    }

    private static IEnumerable<DiscordSelectComponentOption> OpcionesBadges(ChallengeBorrador b) =>
        b.Badges.Select((_, i) => new DiscordSelectComponentOption(ChallengeBadges.Etiqueta(i), i.ToString(CultureInfo.InvariantCulture)));

    private static string TextoProblema(ProblemaChallenge problema, Sesion sesion) => problema switch
    {
        ProblemaChallenge.NombreVacio => "Falta el nombre.",
        ProblemaChallenge.NombreRepetido => "Ya existe otro challenge con ese nombre.",
        ProblemaChallenge.LinkInvalido => "Falta el link o no es una URL válida (http/https).",
        ProblemaChallenge.SinBadges => "Debe tener al menos un badge.",
        ProblemaChallenge.SinCategoria => sesion.Categorias.Count == 0
            ? "No hay categorías cargadas en la base: no se puede guardar."
            : "Falta elegir la categoría.",
        ProblemaChallenge.LinkNoEsActividad => "El link no parece una actividad de AniList: `/challenges ver` y `/challenges usuario` no podrán encontrar participantes.",
        ProblemaChallenge.VencimientoPasado => "La fecha de vencimiento ya pasó: la tarea diaria lo cerrará.",
        ProblemaChallenge.VecesMenorQueCompletados => $"Hay usuarios que ya lo completaron {sesion.MaxCompletadosDeUnUsuario} veces, más de las que se permitirían.",
        _ => problema.ToString()
    };
}
