using System.Globalization;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Triggers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Interactivity;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>
/// Panel de <c>/trigger agregar</c> y <c>/trigger modificar</c>: edita un borrador, con su previsualización en un
/// segundo embed, que solo se escribe en la base al tocar "Guardar".
/// </summary>
public class TriggerEditorPanel(ITriggersRepository triggersRepository, TriggersState triggersState, InteractivityExtension interactivity)
{
    // Los componentes del panel responden su propia interacción: el handler global no debe diferirlos.
    public const string PrefijoComponentes = "trigger-editor-";

    private const int OpcionesPorSelect = 25;

    private const int MaxNombre = 100;

    private static readonly TimeSpan Inactividad = TimeSpan.FromMinutes(5);

    // El token de la interacción vence a los 15 minutos; se corta antes para alcanzar a cerrar el panel.
    private static readonly TimeSpan VidaPanel = TimeSpan.FromMinutes(14);

    private const string BotonDatos = $"{PrefijoComponentes}datos";
    private const string SelectTipo = $"{PrefijoComponentes}tipo";
    private const string BotonGuardar = $"{PrefijoComponentes}guardar";
    private const string BotonDescartar = $"{PrefijoComponentes}descartar";
    private const string SelectElegirTrigger = $"{PrefijoComponentes}elegir";
    private const string BotonPaginaAnterior = $"{PrefijoComponentes}anterior";
    private const string BotonPaginaSiguiente = $"{PrefijoComponentes}siguiente";

    private const string InputNombre = "nombre";
    private const string InputTexto = "texto";
    private const string InputImagen = "imagen";

    private enum Cierre { Guardado, Descartado, Expirado }

    private sealed class Sesion
    {
        public string? NombreOriginal { get; init; }
        public required TriggerBorrador Original { get; init; }
        public required TriggerBorrador Borrador { get; set; }
        public string? Aviso { get; set; }

        public bool EsNuevo => NombreOriginal is null;
        public bool HayCambios => EsNuevo || Original != Borrador;
    }

    public async Task AgregarAsync(SlashCommandContext ctx)
    {
        TriggerBorrador nuevo = new();
        string modalId = $"{PrefijoComponentes}nuevo-{ctx.Interaction.Id}";
        await ctx.Interaction.CreateResponseAsync(DiscordInteractionResponseType.Modal, ModalDatos(modalId, "Nuevo trigger", nuevo));

        InteractivityResult<ModalSubmittedEventArgs> modal =
            await interactivity.WaitForModalAsync(modalId, ctx.User, Inactividad).EsperandoUsuario();
        if (modal.TimedOut) return;

        await modal.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredChannelMessageWithSource);

        Sesion sesion = new() { Original = nuevo, Borrador = AplicarModal(nuevo, modal.Result) };
        await EditarAsync(modal.Result.Interaction, sesion, ctx.User, DateTimeOffset.UtcNow.Add(VidaPanel));
    }

    public async Task ModificarAsync(SlashCommandContext ctx, string? nombre)
    {
        await ctx.DeferResponseAsync();
        DateTimeOffset limite = DateTimeOffset.UtcNow.Add(VidaPanel);

        Trigger? trigger = string.IsNullOrWhiteSpace(nombre)
            ? await ElegirTriggerAsync(ctx.Interaction, ctx.User, limite)
            : await BuscarTriggerAsync(ctx.Interaction, nombre);
        if (trigger is null) return;

        TriggerBorrador original = TriggerEditor.Desde(trigger);
        Sesion sesion = new() { NombreOriginal = trigger.Nombre, Original = original, Borrador = original };
        await EditarAsync(ctx.Interaction, sesion, ctx.User, limite);
    }

    private async Task<Trigger?> BuscarTriggerAsync(DiscordInteraction ancla, string nombre)
    {
        IReadOnlyDictionary<string, Trigger> triggers = triggersState.GetActiveTriggers();
        Trigger? trigger = triggers.GetValueOrDefault(nombre)
            ?? triggers.Values.FirstOrDefault(x => x.Nombre.Equals(nombre.Trim(), StringComparison.OrdinalIgnoreCase));

        if (trigger is null)
            await ancla.EditOriginalResponseAsync(new DiscordWebhookBuilder()
                .AddEmbed(ErrorEmbed.De($"No existe el trigger {Formatter.InlineCode(StringHelper.Recortar(nombre, 200))}.")));

        return trigger;
    }

    private async Task<Trigger?> ElegirTriggerAsync(DiscordInteraction ancla, DiscordUser usuario, DateTimeOffset limite)
    {
        List<Trigger> triggers = [.. triggersState.GetActiveTriggers().Values.OrderBy(x => x.Nombre, StringComparer.OrdinalIgnoreCase)];
        if (triggers.Count == 0)
        {
            await ancla.EditOriginalResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De("No hay triggers para modificar.")));
            return null;
        }

        int totalPaginas = (triggers.Count + OpcionesPorSelect - 1) / OpcionesPorSelect;
        int pagina = 0;

        while (true)
        {
            DiscordMessage mensaje = await ancla.EditOriginalResponseAsync(RenderEleccion(triggers, pagina, totalPaginas));

            ComponentInteractionCreatedEventArgs? componente = null;
            TimeSpan espera = EsperaRestante(limite);
            if (espera > TimeSpan.Zero)
                (componente, _) = await DiscordInteractivity.EsperarInteraccionAsync(interactivity, mensaje, usuario, null, haySelect: true, espera);

            if (componente is null)
            {
                await ancla.EditOriginalResponseAsync(RenderEleccionCerrada("Se agotó el tiempo para elegir el trigger."));
                return null;
            }

            await componente.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            switch (componente.Id)
            {
                case SelectElegirTrigger:
                    if (ValorElegido(componente) is { } indice && indice < triggers.Count) return triggers[indice];
                    break;
                case BotonPaginaAnterior:
                    pagina = Math.Max(0, pagina - 1);
                    break;
                case BotonPaginaSiguiente:
                    pagina = Math.Min(totalPaginas - 1, pagina + 1);
                    break;
                case BotonDescartar:
                    await ancla.EditOriginalResponseAsync(RenderEleccionCerrada("Modificación cancelada."));
                    return null;
            }
        }
    }

    private static DiscordWebhookBuilder RenderEleccionCerrada(string motivo) =>
        new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Modificar trigger",
            Description = motivo,
            Color = DiscordColor.Gray
        });

    private static DiscordWebhookBuilder RenderEleccion(List<Trigger> triggers, int pagina, int totalPaginas)
    {
        DiscordEmbedBuilder embed = new()
        {
            Title = "Modificar trigger",
            Description = "Elige el trigger a modificar.",
            Color = DiscordColor.Blurple
        };
        if (totalPaginas > 1) embed.WithFooter($"Página {pagina + 1}/{totalPaginas} · {triggers.Count} triggers");

        // El valor es el índice y no el nombre: Discord limita el valor de una opción a 100 caracteres.
        IEnumerable<DiscordSelectComponentOption> opciones = triggers
            .Select((trigger, indice) => (trigger, indice))
            .Skip(pagina * OpcionesPorSelect)
            .Take(OpcionesPorSelect)
            .Select(x => new DiscordSelectComponentOption(
                StringHelper.Recortar(x.trigger.Nombre, 100),
                x.indice.ToString(CultureInfo.InvariantCulture),
                ((TipoTrigger)x.trigger.Tipo).GetDescription()));

        List<DiscordButtonComponent> botones = [];
        if (totalPaginas > 1)
        {
            botones.Add(new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonPaginaAnterior, "Anterior", pagina == 0));
            botones.Add(new DiscordButtonComponent(DiscordButtonStyle.Secondary, BotonPaginaSiguiente, "Siguiente", pagina == totalPaginas - 1));
        }
        botones.Add(new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonDescartar, "Cancelar"));

        return new DiscordWebhookBuilder()
            .AddEmbed(embed)
            .AddActionRowComponent(new DiscordSelectComponent(SelectElegirTrigger, "Elige un trigger…", opciones))
            .AddActionRowComponent(botones);
    }

    private async Task EditarAsync(DiscordInteraction ancla, Sesion sesion, DiscordUser usuario, DateTimeOffset limite)
    {
        string? modalAbierto = null;

        while (true)
        {
            DiscordMessage panel = await ancla.EditOriginalResponseAsync(Render(sesion, cierre: null));
            sesion.Aviso = null;

            TimeSpan espera = EsperaRestante(limite);
            if (espera <= TimeSpan.Zero) break;

            (ComponentInteractionCreatedEventArgs? componente, ModalSubmittedEventArgs? modal) =
                await DiscordInteractivity.EsperarInteraccionAsync(interactivity, panel, usuario, modalAbierto, haySelect: true, espera);
            modalAbierto = null;

            if (modal is not null)
            {
                await modal.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
                sesion.Borrador = AplicarModal(sesion.Borrador, modal);
                continue;
            }

            if (componente is null) break;

            DiscordInteraction interaccion = componente.Interaction;
            if (componente.Id == BotonDatos)
            {
                modalAbierto = $"{PrefijoComponentes}modal-{interaccion.Id}";
                await interaccion.CreateResponseAsync(DiscordInteractionResponseType.Modal, ModalDatos(modalAbierto, "Datos del trigger", sesion.Borrador));
                continue;
            }

            await interaccion.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
            switch (componente.Id)
            {
                case SelectTipo:
                    if (ValorElegido(componente) is { } tipo) sesion.Borrador = sesion.Borrador with { Tipo = (TipoTrigger)tipo };
                    break;
                case BotonGuardar:
                    if (await GuardarAsync(sesion))
                    {
                        await ancla.EditOriginalResponseAsync(Render(sesion, Cierre.Guardado));
                        return;
                    }
                    break;
                case BotonDescartar:
                    await ancla.EditOriginalResponseAsync(Render(sesion, Cierre.Descartado));
                    return;
            }
        }

        await ancla.EditOriginalResponseAsync(Render(sesion, Cierre.Expirado));
    }

    private async Task<bool> GuardarAsync(Sesion sesion)
    {
        if (Problemas(sesion).Count > 0)
        {
            sesion.Aviso = "No se guardó: hay problemas por resolver.";
            return false;
        }

        if (sesion.NombreOriginal is { } original && !triggersState.GetActiveTriggers().ContainsKey(original))
        {
            sesion.Aviso = "No se guardó: el trigger ya no existe.";
            return false;
        }

        Trigger trigger = TriggerEditor.ATrigger(sesion.Borrador);
        await triggersRepository.Upsert(trigger);
        triggersState.SetTrigger(trigger);

        if (sesion.NombreOriginal is { } anterior && anterior != trigger.Nombre)
        {
            await triggersRepository.Delete(anterior);
            triggersState.RemoveTriggerFromActiveList(anterior);
        }

        return true;
    }

    private List<ProblemaTrigger> Problemas(Sesion sesion) =>
        TriggerEditor.Validar(sesion.Borrador, sesion.NombreOriginal, triggersState.GetActiveTriggers().Keys);

    private static TimeSpan EsperaRestante(DateTimeOffset limite)
    {
        TimeSpan restante = limite - DateTimeOffset.UtcNow;
        return restante < Inactividad ? restante : Inactividad;
    }

    private static int? ValorElegido(ComponentInteractionCreatedEventArgs componente) =>
        int.TryParse(componente.Values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out int valor) ? valor : null;

    private static TriggerBorrador AplicarModal(TriggerBorrador borrador, ModalSubmittedEventArgs modal) =>
        TriggerEditor.ConDatos(borrador,
            DiscordInteractivity.TextoModal(modal, InputNombre),
            DiscordInteractivity.TextoModal(modal, InputTexto),
            DiscordInteractivity.TextoModal(modal, InputImagen));

    // Discord rechaza el modal si el valor precargado supera el máximo del campo, y hay triggers viejos sin límite.
    private static DiscordModalBuilder ModalDatos(string id, string titulo, TriggerBorrador b) => new DiscordModalBuilder()
        .WithCustomId(id)
        .WithTitle(titulo)
        .AddTextInput(new DiscordTextInputComponent(InputNombre, "Nombre del trigger", NullSiVacio(b.Nombre), true, DiscordTextInputStyle.Short, 1, Math.Max(MaxNombre, b.Nombre.Length)),
            "Nombre", "Es el texto que activa el trigger.")
        .AddTextInput(new DiscordTextInputComponent(InputTexto, "Texto a mostrar", NullSiVacio(b.Texto), false, DiscordTextInputStyle.Paragraph, 0, Math.Max(TriggerEditor.MaxTexto, b.Texto.Length)),
            "Texto", "Opcional si hay imagen.")
        .AddTextInput(new DiscordTextInputComponent(InputImagen, "https://...", NullSiVacio(b.ImageUrl), false, DiscordTextInputStyle.Short, 0, Math.Max(TriggerEditor.MaxImageUrl, b.ImageUrl.Length)),
            "URL de la imagen", "Opcional si hay texto.");

    private static string? NullSiVacio(string texto) => string.IsNullOrWhiteSpace(texto) ? null : texto;

    private DiscordWebhookBuilder Render(Sesion sesion, Cierre? cierre)
    {
        List<ProblemaTrigger> problemas = cierre is null ? Problemas(sesion) : [];

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
            .AddEmbed(EmbedDatos(sesion, problemas, cierre))
            .AddEmbed(EmbedPrevisualizacion(sesion.Borrador));

        if (cierre is not null) return builder;

        return builder
            .AddActionRowComponent(new DiscordSelectComponent(SelectTipo, "Elige el tipo…",
                Enum.GetValues<TipoTrigger>().Select(tipo => new DiscordSelectComponentOption(
                    tipo.GetDescription(), ((int)tipo).ToString(CultureInfo.InvariantCulture), DescripcionTipo(tipo), tipo == sesion.Borrador.Tipo))))
            .AddActionRowComponent(
                new DiscordButtonComponent(DiscordButtonStyle.Primary, BotonDatos, "Nombre, texto e imagen"),
                new DiscordButtonComponent(DiscordButtonStyle.Success, BotonGuardar, "Guardar", !sesion.HayCambios || problemas.Count > 0),
                new DiscordButtonComponent(DiscordButtonStyle.Danger, BotonDescartar, "Descartar"));
    }

    private static DiscordEmbedBuilder EmbedDatos(Sesion sesion, List<ProblemaTrigger> problemas, Cierre? cierre)
    {
        TriggerBorrador b = sesion.Borrador;

        string nombre = string.IsNullOrWhiteSpace(b.Nombre) ? "(sin nombre)" : Formatter.InlineCode(StringHelper.Recortar(b.Nombre, 200));
        if (!sesion.EsNuevo && sesion.NombreOriginal != b.Nombre)
            nombre += $" (antes {Formatter.InlineCode(StringHelper.Recortar(sesion.NombreOriginal!, 200))})";

        string descripcion =
            $"**Nombre:** {nombre}\n" +
            $"**Tipo:** {(b.Tipo is { } tipo ? tipo.GetDescription() : "(sin elegir)")}\n" +
            $"**Texto:** {(string.IsNullOrWhiteSpace(b.Texto) ? "No" : "Sí")}\n" +
            $"**Imagen:** {(string.IsNullOrWhiteSpace(b.ImageUrl) ? "No" : "Sí")}";

        List<string> avisos = [.. problemas.Select(p => $"⛔ {TextoProblema(p)}")];
        if (sesion.Aviso is not null && cierre is null) avisos.Add($"ℹ️ {sesion.Aviso}");
        if (avisos.Count > 0) descripcion += $"\n\n{string.Join('\n', avisos)}";

        string? pie = cierre switch
        {
            Cierre.Guardado => null,
            Cierre.Descartado => "Descartado, no se guardó ningún cambio.",
            Cierre.Expirado => sesion.HayCambios
                ? "Panel cerrado por inactividad: los cambios sin guardar se descartaron."
                : "Panel cerrado por inactividad.",
            _ => sesion.EsNuevo ? "Nuevo trigger (sin guardar)" : sesion.HayCambios ? "Cambios sin guardar" : null
        };

        DiscordEmbedBuilder embed = new()
        {
            Title = (sesion.EsNuevo, cierre) switch
            {
                (true, Cierre.Guardado) => "Trigger agregado",
                (false, Cierre.Guardado) => "Trigger modificado",
                (true, _) => "Agregar trigger",
                _ => "Modificar trigger"
            },
            Description = descripcion,
            Color = cierre switch
            {
                Cierre.Guardado => DiscordColor.Green,
                Cierre.Descartado or Cierre.Expirado => DiscordColor.Gray,
                _ => DiscordColor.Blurple
            }
        };
        if (pie is not null) embed.WithFooter(pie);

        return embed;
    }

    private static DiscordEmbedBuilder EmbedPrevisualizacion(TriggerBorrador b)
    {
        bool hayImagen = TriggerEditor.ImagenValida(b.ImageUrl);
        DiscordEmbedBuilder embed = new() { Title = "Previsualización", Color = DiscordEmojiHelper.GetColor() };

        if (!string.IsNullOrWhiteSpace(b.Texto)) embed.WithDescription(StringHelper.Recortar(b.Texto, TriggerEditor.MaxTexto));
        else if (!hayImagen) embed.WithDescription("(sin contenido)");

        if (hayImagen) embed.WithImageUrl(b.ImageUrl);

        return embed;
    }

    private static string DescripcionTipo(TipoTrigger tipo) => tipo switch
    {
        TipoTrigger.TEXTO_EXACTO => "El mensaje es exactamente el nombre",
        TipoTrigger.TERMINA_EN => "El mensaje termina con el nombre",
        TipoTrigger.EMPIEZA_CON => "El mensaje empieza con el nombre",
        TipoTrigger.LIBRE => "El mensaje contiene el nombre",
        _ => tipo.ToString()
    };

    private static string TextoProblema(ProblemaTrigger problema) => problema switch
    {
        ProblemaTrigger.NombreVacio => "Falta el nombre.",
        ProblemaTrigger.NombreRepetido => "Ya existe otro trigger con ese nombre.",
        ProblemaTrigger.SinTipo => "Falta elegir el tipo.",
        ProblemaTrigger.SinContenido => "Debe tener un texto o una imagen (o ambos).",
        ProblemaTrigger.TextoLargo => $"El texto supera los {TriggerEditor.MaxTexto} caracteres.",
        ProblemaTrigger.ImagenInvalida => "La URL de la imagen no es válida (http/https).",
        _ => problema.ToString()
    };
}
