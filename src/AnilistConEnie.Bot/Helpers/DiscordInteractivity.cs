using System.Globalization;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Domain.Entities.Anilist;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.EventArgs;
using DSharpPlus.Interactivity;
using Microsoft.Extensions.DependencyInjection;

namespace AnilistConEnie.Bot.Helpers;

/// <summary>Helpers de interactividad (confirmaciones, selección y pestañas) sobre DSharpPlus.</summary>
public static class DiscordInteractivity
{
    /// <summary>
    /// Espera a la vez un botón y (si <paramref name="haySelect"/>) un select de <paramref name="mensaje"/>, y
    /// (si <paramref name="modalId"/> no es null) el envío de ese modal, todos de <paramref name="usuario"/>.
    /// Devuelve lo primero que llegue; ambos null si se agota <paramref name="espera"/>. No responde la
    /// interacción recibida.
    /// </summary>
    public static async Task<(ComponentInteractionCreatedEventArgs? Componente, ModalSubmittedEventArgs? Modal)> EsperarInteraccionAsync(
        InteractivityExtension interactivity, DiscordMessage mensaje, DiscordUser usuario, string? modalId, bool haySelect, TimeSpan espera)
    {
        using CancellationTokenSource cts = new(espera);
        bool DelUsuario(ComponentInteractionCreatedEventArgs e) => e.User.Id == usuario.Id;

        Task<InteractivityResult<ComponentInteractionCreatedEventArgs>> boton = interactivity.WaitForButtonAsync(mensaje, DelUsuario, cts.Token);
        Task<InteractivityResult<ComponentInteractionCreatedEventArgs>>? select = haySelect
            ? interactivity.WaitForSelectAsync(mensaje, DelUsuario, cts.Token)
            : null;
        Task<InteractivityResult<ModalSubmittedEventArgs>>? modal = modalId is null
            ? null
            : interactivity.WaitForModalAsync(modalId, usuario, cts.Token);

        List<Task> tareas = [boton];
        if (select is not null) tareas.Add(select);
        if (modal is not null) tareas.Add(modal);

        await Task.WhenAny(tareas).EsperandoUsuario();
        await cts.CancelAsync();
        await Task.WhenAll(tareas);

        if (modal is not null && !modal.Result.TimedOut) return (null, modal.Result.Result);
        if (!boton.Result.TimedOut) return (boton.Result.Result, null);
        if (select is not null && !select.Result.TimedOut) return (select.Result.Result, null);
        return (null, null);
    }

    /// <summary>Texto ingresado en un campo de <paramref name="modal"/>, o vacío si no se completó.</summary>
    public static string TextoModal(ModalSubmittedEventArgs modal, string inputId) =>
        modal.Values.TryGetValue(inputId, out IModalSubmission? valor) && valor is TextInputModalSubmission texto
            ? texto.Value.Trim()
            : string.Empty;

    /// <summary>Archivos adjuntados en un campo de <paramref name="modal"/>, en orden; vacío si no se adjuntó ninguno.</summary>
    public static IReadOnlyList<DiscordAttachment> ArchivosModal(ModalSubmittedEventArgs modal, string inputId) =>
        modal.Values.TryGetValue(inputId, out IModalSubmission? valor) && valor is FileUploadModalSubmission archivos
            ? archivos.UploadedFiles
            : [];

    /// <summary>
    /// Muestra un mensaje de confirmación (botones "Si"/"No") como followup y devuelve la respuesta del
    /// usuario. Devuelve <c>false</c> si se agota el tiempo de espera. Requiere que la interacción ya
    /// haya sido diferida.
    /// </summary>
    public static Task<bool> GetSiNoInteractivity(CommandContext ctx, string titulo, string descripcion, DiscordEmbed? embed = null, bool borrarMensaje = false) =>
        ConfirmarAsync(
            ctx.ServiceProvider.GetRequiredService<InteractivityExtension>(),
            ctx.User,
            async builder => await ctx.FollowupAsync(builder),
            borrarMensaje ? msg => BorrarFollowupAsync(ctx, msg) : null,
            titulo, descripcion, embed);

    /// <summary>
    /// Igual que <see cref="GetSiNoInteractivity(CommandContext, string, string, DiscordEmbed?, bool)"/> pero
    /// sobre una interacción suelta (ej: el envío de un modal), que también tiene que estar diferida.
    /// </summary>
    public static Task<bool> GetSiNoInteractivity(InteractivityExtension interactivity, DiscordInteraction interaccion, string titulo, string descripcion) =>
        ConfirmarAsync(
            interactivity,
            interaccion.User,
            async builder => await interaccion.CreateFollowupMessageAsync(builder),
            null,
            titulo, descripcion, null);

    private static async Task<bool> ConfirmarAsync(
        InteractivityExtension interactivity,
        DiscordUser usuario,
        Func<DiscordFollowupMessageBuilder, Task<DiscordMessage>> enviar,
        Func<DiscordMessage, Task>? borrar,
        string titulo,
        string descripcion,
        DiscordEmbed? embed)
    {
        DiscordFollowupMessageBuilder builder = new DiscordFollowupMessageBuilder()
            .AddEmbed(new DiscordEmbedBuilder { Title = titulo, Description = descripcion });

        if (embed != null) builder.AddEmbed(embed);

        builder.AddActionRowComponent(
            new DiscordButtonComponent(DiscordButtonStyle.Success, "true", "Si"),
            new DiscordButtonComponent(DiscordButtonStyle.Danger, "false", "No"));

        DiscordMessage msg = await enviar(builder);

        InteractivityResult<ComponentInteractionCreatedEventArgs> result =
            await interactivity.WaitForButtonAsync(msg, usuario, TimeSpan.FromMinutes(2)).EsperandoUsuario();

        if (result.TimedOut)
        {
            if (borrar is not null) await borrar(msg);
            return false;
        }

        await result.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

        if (borrar is not null) await borrar(msg);

        return bool.Parse(result.Result.Id);
    }

    // Un followup efímero no existe para el endpoint de canales: hay que borrarlo por el webhook de la interacción.
    private static async Task BorrarFollowupAsync(CommandContext ctx, DiscordMessage msg)
    {
        if (ctx is SlashCommandContext slashCtx)
            await slashCtx.Interaction.DeleteFollowupMessageAsync(msg.Id);
        else
            await msg.DeleteAsync();
    }

    public static async Task<int> GetElegidoAsync(CommandContext ctx, double timeoutGeneral, List<TitleDescription> opciones)
    {
        int cantidadOpciones = opciones.Count;
        if (cantidadOpciones == 1)
        {
            return 1;
        }

        InteractivityExtension interactivity = ctx.ServiceProvider.GetRequiredService<InteractivityExtension>();
        List<DiscordSelectComponentOption> options = [];
        const string customId = "dropdownGetElegido";

        int i = 0;
        opciones.ForEach(opc =>
        {
            if (i >= 25 || opc.Title == null) return;
            i++;
            options.Add(new DiscordSelectComponentOption(StringHelper.NormalizarBoton(opc.Title), $"{i}", opc.Description ?? string.Empty));
        });

        DiscordSelectComponent dropdown = new(customId, "Selecciona una opción", options);

        DiscordEmbedBuilder embed = new()
        {
            Color = DiscordColor.Blurple,
            Title = "Elige una opción",
        };

        DiscordMessage elegirMsg = await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddActionRowComponent(dropdown).AddEmbed(embed));

        InteractivityResult<ComponentInteractionCreatedEventArgs> msgElegirInter = await interactivity.WaitForSelectAsync(elegirMsg, ctx.User, customId, TimeSpan.FromSeconds(timeoutGeneral)).EsperandoUsuario();

        if (msgElegirInter.TimedOut) return -1;

        ComponentInteractionCreatedEventArgs resultElegir = msgElegirInter.Result;
        return int.Parse(resultElegir.Values[0]);
    }

    /// <summary>
    /// Muestra varios embeds (uno por pestaña) en un único mensaje, con un botón por pestaña para
    /// alternar entre ellos. La pestaña activa queda con su botón deshabilitado. Admite entre 1 y 5
    /// pestañas. Los botones se deshabilitan tras 3 minutos de inactividad o al acercarse al límite
    /// de vida de la interacción (15 minutos por regla de Discord), lo que ocurra primero.
    /// </summary>
    public static Task SwitchTabsAsync(CommandContext ctx, Dictionary<string, DiscordEmbed> tabs) =>
        SwitchTabsAsync(ctx, tabs.ToDictionary(kv => kv.Key, kv => new TabContent(kv.Value)));

    /// <summary>Contenido de una pestaña: el embed y, opcionalmente, una imagen para adjuntar como archivo.</summary>
    public readonly record struct TabContent(DiscordEmbed Embed, byte[]? Image = null, string? FileName = null);

    /// <summary>
    /// Igual que <see cref="SwitchTabsAsync(CommandContext, Dictionary{string, DiscordEmbed})"/> pero
    /// permite que cada pestaña adjunte además una imagen (ej: gráficos generados localmente), que se
    /// re-adjunta en cada edición del mensaje al cambiar de pestaña.
    /// </summary>
    public static async Task SwitchTabsAsync(CommandContext ctx, Dictionary<string, TabContent> tabs)
    {
        if (tabs.Count is 0 or > 5) return;

        InteractivityExtension interactivity = ctx.ServiceProvider.GetRequiredService<InteractivityExtension>();

        // El token de la interacción expira a los 15 minutos (regla de Discord). Cortamos un poco
        // antes para alcanzar a editar el mensaje y dejar los botones deshabilitados mientras el
        // token sigue siendo válido.
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(14);
        TimeSpan inactivityTimeout = TimeSpan.FromMinutes(3);

        string activeTab = tabs.First().Key;

        DiscordWebhookBuilder BuildTab(bool disabled)
        {
            TabContent tab = tabs[activeTab];
            DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
                .AddEmbed(tab.Embed)
                .AddActionRowComponent(BuildTabButtons(tabs.Keys, activeTab, disabled));

            if (tab.Image is not null) builder.AddFile(tab.FileName!, tab.Image.ToMemoryStream());
            return builder;
        }

        // Sin la lista vacía de attachments, Discord conserva la imagen de la pestaña anterior al
        // pasar a una pestaña que no adjunta ninguna.
        async Task<DiscordMessage> EditTabAsync(bool disabled) => ctx is SlashCommandContext slash
            ? await slash.Interaction.EditOriginalResponseAsync(BuildTab(disabled), [])
            : await ctx.EditResponseAsync(BuildTab(disabled));

        while (true)
        {
            DiscordMessage message = await EditTabAsync(disabled: false);

            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) break;

            TimeSpan waitFor = remaining < inactivityTimeout ? remaining : inactivityTimeout;

            InteractivityResult<ComponentInteractionCreatedEventArgs> response =
                await interactivity.WaitForButtonAsync(message, ctx.User, waitFor).EsperandoUsuario();

            if (response.TimedOut) break;

            await response.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);
            activeTab = response.Result.Id;
        }

        // Inactividad o límite de vida de la interacción alcanzado: dejamos la última pestaña con
        // todos los botones deshabilitados.
        await EditTabAsync(disabled: true);
    }

    private static IEnumerable<DiscordButtonComponent> BuildTabButtons(IEnumerable<string> keys, string activeTab, bool disabled) =>
        keys.Select(key => new DiscordButtonComponent(DiscordButtonStyle.Primary, key, key, disabled || key == activeTab)).ToList();

    // Límite de Discord para la descripción de un embed.
    public const int CaracteresDescripcionEmbed = 4096;

    // Con líneas cortas el límite de caracteres daría páginas larguísimas.
    private const int MaxLineasPorPagina = 40;

    /// <summary>
    /// Parte <paramref name="texto"/> entre líneas, llenando cada página hasta el límite de la descripción de
    /// un embed o <see cref="MaxLineasPorPagina"/> líneas, y devuelve un embed por página construido a partir de
    /// <paramref name="plantilla"/> (ver <see cref="GenerarPaginas"/>).
    /// </summary>
    public static IReadOnlyList<DiscordEmbed> GenerarPaginasPorLineas(string texto, DiscordEmbedBuilder plantilla) =>
        GenerarPaginas(PaginadorLineas.Paginar(texto.Split('\n'), CaracteresDescripcionEmbed, MaxLineasPorPagina), plantilla);

    /// <summary>
    /// Un embed por página a partir de <paramref name="plantilla"/>, con "Página x/n" en el pie si hay más de una.
    /// </summary>
    public static IReadOnlyList<DiscordEmbed> GenerarPaginas(IReadOnlyList<string> textos, DiscordEmbedBuilder plantilla)
    {
        List<string> paginas = [.. textos];
        if (paginas.Count == 0) paginas.Add(string.Empty);

        DiscordEmbed baseEmbed = plantilla.Build();
        return paginas.Select((pagina, i) =>
        {
            DiscordEmbedBuilder embed = new DiscordEmbedBuilder(baseEmbed).WithDescription(pagina);
            if (paginas.Count > 1) embed.WithFooter($"Página {i + 1}/{paginas.Count}");
            return embed.Build();
        }).ToList();
    }

    /// <summary>
    /// Muestra distintas vistas (una por pestaña) como embed, cada una paginada de forma independiente
    /// con los botones de <see cref="BotonesNavegacion"/> si no entra en una sola página (generar las páginas de cada
    /// pestaña con <see cref="GenerarPaginasPorLineas"/>). Los botones de pestaña solo se muestran si hay
    /// más de una; los de paginación solo si la pestaña activa tiene más de una página. Si hay una sola
    /// pestaña con una sola página, se muestra directo sin botones. Admite entre 1 y 5 pestañas; los
    /// botones de paginación van en una fila aparte, debajo de las pestañas. Los botones se deshabilitan tras 3
    /// minutos de inactividad o al acercarse al límite de vida de la interacción (15 minutos por regla de
    /// Discord). Requiere que la respuesta ya haya sido diferida.
    /// </summary>
    public static async Task SwitchTabsPaginadoAsync(
        CommandContext ctx,
        IReadOnlyList<(string Id, string Label, IReadOnlyList<DiscordEmbed> Paginas)> tabs)
    {
        if (tabs.Count is 0 or > 5) return;

        string activeTab = tabs[0].Id;
        Dictionary<string, int> paginaPorTab = tabs.ToDictionary(t => t.Id, _ => 0);

        DiscordWebhookBuilder Build(bool botonesDeshabilitados)
        {
            (string Id, string Label, IReadOnlyList<DiscordEmbed> Paginas) tab = tabs.First(t => t.Id == activeTab);
            int totalPaginas = tab.Paginas.Count;
            DiscordEmbed embed = tab.Paginas[paginaPorTab[tab.Id]];

            DiscordWebhookBuilder builder = new DiscordWebhookBuilder().AddEmbed(embed);

            List<DiscordButtonComponent> botonesTabs = tabs.Count > 1
                ? tabs.Select(t => new DiscordButtonComponent(DiscordButtonStyle.Primary, $"tab-{t.Id}", t.Label, botonesDeshabilitados || t.Id == activeTab)).ToList()
                : [];

            List<DiscordButtonComponent> botonesPaginas = [];
            if (totalPaginas > 1)
            {
                int pagina = paginaPorTab[tab.Id];
                botonesPaginas.AddRange(BotonesNavegacion(botonesDeshabilitados || pagina == 0, botonesDeshabilitados || pagina == totalPaginas - 1));
            }

            if (botonesTabs.Count > 0) builder.AddActionRowComponent(botonesTabs);
            if (botonesPaginas.Count > 0) builder.AddActionRowComponent(botonesPaginas);

            return builder;
        }

        if (tabs.Count == 1 && tabs[0].Paginas.Count == 1)
        {
            await ctx.EditResponseAsync(Build(botonesDeshabilitados: false));
            return;
        }

        InteractivityExtension interactivity = ctx.ServiceProvider.GetRequiredService<InteractivityExtension>();

        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(14);
        TimeSpan inactivityTimeout = TimeSpan.FromMinutes(3);

        while (true)
        {
            DiscordMessage message = await ctx.EditResponseAsync(Build(botonesDeshabilitados: false));

            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) break;

            TimeSpan waitFor = remaining < inactivityTimeout ? remaining : inactivityTimeout;

            InteractivityResult<ComponentInteractionCreatedEventArgs> response =
                await interactivity.WaitForButtonAsync(message, ctx.User, waitFor).EsperandoUsuario();

            if (response.TimedOut) break;

            await response.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            string id = response.Result.Id;
            if (id.StartsWith("tab-", StringComparison.Ordinal))
            {
                activeTab = id["tab-".Length..];
            }
            else
            {
                paginaPorTab[activeTab] = NuevaPagina(id, paginaPorTab[activeTab], tabs.First(t => t.Id == activeTab).Paginas.Count);
            }
        }

        await ctx.EditResponseAsync(Build(botonesDeshabilitados: true));
    }

    /// <summary>
    /// Pestañas sobre un container de Components V2: cada pestaña tiene su encabezado y sus items, paginados
    /// de forma independiente con los botones de <see cref="BotonesNavegacion"/>. Los items por página se
    /// recortan para no pasar el límite de componentes del mensaje. Una pestaña sin items muestra
    /// <see cref="TabV2.Vacio"/>. Si la pestaña trae imagen, va debajo de los items en todas
    /// sus páginas. Con <paramref name="botonesIntegrados"/> los botones van dentro del container, tras un
    /// separador, en lugar de debajo. Una pestaña con <see cref="TabV2.Variantes"/> muestra, en vez de sus items,
    /// los de la variante elegida (sin paginar) con una fila de botones propia al final de su contenido. Una pestaña con
    /// <see cref="TabV2.Selector"/> muestra, en vez de sus items, las páginas de la opción elegida en un select;
    /// requiere que haya más de una pestaña. Admite entre 1 y 5 pestañas; los botones se deshabilitan tras 3 minutos
    /// de inactividad o al acercarse al límite de vida de la interacción. Requiere que la respuesta ya haya
    /// sido diferida.
    /// </summary>
    public static async Task SwitchTabsContainerV2Async(CommandContext ctx, IReadOnlyList<TabV2> tabs, int porPagina, bool botonesIntegrados = false)
    {
        if (tabs.Count is 0 or > 5) return;

        // Container, encabezado, separador, fila de pestañas y fila de navegación.
        int overhead = 3 + (tabs.Count > 1 ? 1 + tabs.Count : 0) + 1 + BotonesNavegacion(false, false).Length
            + (botonesIntegrados ? 1 : 0)
            + tabs.Max(t => (t.Thumbnail is null ? 0 : 2) + (t.Imagen is null ? 0 : 1) + (t.Selector is null ? 0 : 2));

        List<List<DiscordComponent>> Paginar(IReadOnlyList<DiscordComponent> items)
        {
            int costo = items.Count == 0 ? 1 : items.Max(ContarComponentes);
            int tamanio = Math.Max(1, Math.Min(porPagina, (LimiteComponentesV2 - overhead) / costo));
            return items.Chunk(tamanio).Select(c => c.ToList()).DefaultIfEmpty([]).ToList();
        }

        List<List<DiscordComponent>>[][] paginasPorOpcion = [.. tabs.Select(t => t.Selector is null
            ? new[] { Paginar(t.Items) }
            : [.. t.Selector.Opciones.Select(o => o.Paginas.Select(p => new List<DiscordComponent> { p }).DefaultIfEmpty([]).ToList())])];

        int activa = 0;
        int[] paginaPorTab = new int[tabs.Count];
        int[] variantePorTab = new int[tabs.Count];
        int[] opcionPorTab = [.. tabs.Select(t => t.Selector is null ? 0 : Math.Max(0, t.Selector.Opciones.ToList().FindIndex(o => o.Inicial)))];

        List<List<DiscordComponent>> PaginasActivas() => paginasPorOpcion[activa][opcionPorTab[activa]];

        async Task<DiscordWebhookBuilder> BuildAsync(bool inactivo)
        {
            TabV2 tab = tabs[activa];
            VarianteTab? variante = tab.Variantes?[variantePorTab[activa]];
            IReadOnlyList<DiscordComponent> items = variante?.Items ?? PaginasActivas()[paginaPorTab[activa]];
            ImagenTab? imagen = variante is null ? tab.Imagen : variante.Imagen;
            int total = PaginasActivas().Count;
            int pagina = paginaPorTab[activa];

            string encabezado = tab.Encabezado + (total > 1 ? $"\n-# Página {pagina + 1}/{total}" : string.Empty);
            List<DiscordComponent> componentes =
            [
                tab.Thumbnail is null
                    ? new DiscordTextDisplayComponent(encabezado)
                    : new DiscordSectionComponent(encabezado, new DiscordThumbnailComponent(tab.Thumbnail)),
                new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large)
            ];
            if (items.Count == 0) componentes.Add(new DiscordTextDisplayComponent(tab.Vacio));
            else componentes.AddRange(items);

            if (imagen is not null)
                componentes.Add(new DiscordMediaGalleryComponent([new DiscordMediaGalleryItem($"attachment://{imagen.NombreArchivo}")]));

            if (tab.Variantes is not null)
            {
                componentes.Add(new DiscordActionRowComponent([.. tab.Variantes.Select((v, i) =>
                    new DiscordButtonComponent(DiscordButtonStyle.Secondary, $"variante-{i}", v.Label, inactivo || i == variantePorTab[activa]))]));
            }

            if (tab.Selector is not null)
            {
                componentes.Add(new DiscordActionRowComponent([new DiscordSelectComponent(SelectOpcionTab, tab.Selector.Placeholder,
                    tab.Selector.Opciones.Select((o, i) => new DiscordSelectComponentOption(
                        o.Label, i.ToString(CultureInfo.InvariantCulture), isDefault: i == opcionPorTab[activa])),
                    inactivo)]));
            }

            List<DiscordActionRowComponent> filasBotones = [];
            if (tabs.Count > 1)
            {
                filasBotones.Add(new DiscordActionRowComponent([.. tabs.Select((t, i) =>
                    new DiscordButtonComponent(DiscordButtonStyle.Primary, $"tab-{i}", t.Label, inactivo || i == activa))]));
            }

            if (total > 1)
                filasBotones.Add(new DiscordActionRowComponent(BotonesNavegacion(inactivo || pagina == 0, inactivo || pagina == total - 1)));

            if (botonesIntegrados && filasBotones.Count > 0)
            {
                componentes.Add(new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large));
                componentes.AddRange(filasBotones);
            }

            DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
                .EnableV2Components()
                .AddContainerComponent(new DiscordContainerComponent(componentes, color: tab.Color));

            if (!botonesIntegrados)
            {
                foreach (DiscordActionRowComponent fila in filasBotones)
                    builder.AddActionRowComponent(fila);
            }

            if (imagen is not null)
                builder.AddFile(imagen.NombreArchivo, (await imagen.ObtenerAsync()).ToMemoryStream());

            return builder;
        }

        // Sin la lista vacía de attachments, Discord conserva las imágenes de las pestañas anteriores.
        bool hayImagenes = tabs.Any(t => t.Imagen is not null || t.Variantes?.Any(v => v.Imagen is not null) == true);
        async Task<DiscordMessage> EditarAsync(bool inactivo) => hayImagenes && ctx is SlashCommandContext slash
            ? await slash.Interaction.EditOriginalResponseAsync(await BuildAsync(inactivo), [])
            : await ctx.EditResponseAsync(await BuildAsync(inactivo));

        if (tabs.Count == 1 && PaginasActivas().Count == 1 && tabs[0].Variantes is null)
        {
            await EditarAsync(inactivo: false);
            return;
        }

        InteractivityExtension interactivity = ctx.ServiceProvider.GetRequiredService<InteractivityExtension>();

        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(14);
        TimeSpan inactivityTimeout = TimeSpan.FromMinutes(3);

        while (true)
        {
            DiscordMessage message = await EditarAsync(inactivo: false);

            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) break;

            TimeSpan waitFor = remaining < inactivityTimeout ? remaining : inactivityTimeout;

            (ComponentInteractionCreatedEventArgs? componente, _) = await EsperarInteraccionAsync(
                interactivity, message, ctx.User, null, haySelect: tabs[activa].Selector is not null, waitFor);

            if (componente is null) break;

            await componente.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            string id = componente.Id;
            if (id == SelectOpcionTab)
            {
                opcionPorTab[activa] = int.Parse(componente.Values[0], CultureInfo.InvariantCulture);
                paginaPorTab[activa] = Math.Min(paginaPorTab[activa], PaginasActivas().Count - 1);
            }
            else if (IndiceBoton(id, "tab-") is { } t && t < tabs.Count)
            {
                activa = t;
            }
            else if (IndiceBoton(id, "variante-") is { } v && v < tabs[activa].Variantes?.Count)
            {
                variantePorTab[activa] = v;
            }
            else
            {
                paginaPorTab[activa] = NuevaPagina(id, paginaPorTab[activa], PaginasActivas().Count);
            }
        }

        await EditarAsync(inactivo: true);
    }

    public const string SelectOpcionTab = "opcion-tab";

    private static int? IndiceBoton(string id, string prefijo) =>
        id.StartsWith(prefijo, StringComparison.Ordinal)
        && int.TryParse(id[prefijo.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int indice)
            ? indice
            : null;

    /// <summary>
    /// Pagina una lista en un container de Components V2 con botones de primera/anterior/siguiente/última página. Cada item se
    /// renderiza con <paramref name="renderItem"/>; el header recibe una línea "Página x/x" cuando hay más
    /// de una página. Arranca en la página que contiene el item en <paramref name="indiceInicial"/>.
    /// "Primera"/"Anterior" se deshabilitan en la primera página y "Siguiente"/"Última" en la última; todos se
    /// deshabilitan tras 3 minutos de inactividad o al acercarse al límite de vida de la interacción (15
    /// minutos por regla de Discord). Requiere que la respuesta ya haya sido diferida.
    /// </summary>
    public static async Task PaginarContainerV2Async<T>(
        CommandContext ctx,
        IReadOnlyList<T> items,
        int porPagina,
        string header,
        Func<T, DiscordComponent> renderItem,
        DiscordColor? color = null,
        bool separarItems = false,
        int indiceInicial = 0,
        string? headerThumbnail = null)
    {
        // Discord limita a 40 componentes (anidados incluidos) por mensaje. Recortamos los items por
        // página al máximo que entra para no exceder el límite si el render de cada item es pesado.
        porPagina = AjustarPorPagina(items, porPagina, renderItem, separarItems, headerThumbnail is not null);

        int totalPaginas = Math.Max(1, (int)Math.Ceiling(items.Count / (double)porPagina));
        int pagina = Math.Clamp(indiceInicial / porPagina, 0, totalPaginas - 1);

        DiscordWebhookBuilder Build(bool inactivo)
        {
            string textoHeader = header + (totalPaginas > 1 ? $"\n-# Página {pagina + 1}/{totalPaginas}" : "");
            List<DiscordComponent> componentes =
            [
                headerThumbnail is null
                    ? new DiscordTextDisplayComponent(textoHeader)
                    : new DiscordSectionComponent(textoHeader, new DiscordThumbnailComponent(headerThumbnail)),
                new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Large)
            ];

            bool primero = true;
            foreach (T item in items.Skip(pagina * porPagina).Take(porPagina))
            {
                if (separarItems && !primero)
                    componentes.Add(new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small));
                componentes.Add(renderItem(item));
                primero = false;
            }

            DiscordWebhookBuilder builder = new DiscordWebhookBuilder()
                .EnableV2Components()
                .AddContainerComponent(new DiscordContainerComponent(componentes, color: color ?? DiscordColor.Blurple));

            if (totalPaginas > 1)
                builder.AddActionRowComponent(BotonesNavegacion(inactivo || pagina == 0, inactivo || pagina == totalPaginas - 1));

            return builder;
        }

        if (totalPaginas <= 1)
        {
            await ctx.EditResponseAsync(Build(inactivo: false));
            return;
        }

        InteractivityExtension interactivity = ctx.ServiceProvider.GetRequiredService<InteractivityExtension>();

        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddMinutes(14);
        TimeSpan inactivityTimeout = TimeSpan.FromMinutes(3);

        while (true)
        {
            DiscordMessage message = await ctx.EditResponseAsync(Build(inactivo: false));

            TimeSpan remaining = deadline - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) break;

            TimeSpan waitFor = remaining < inactivityTimeout ? remaining : inactivityTimeout;

            InteractivityResult<ComponentInteractionCreatedEventArgs> response =
                await interactivity.WaitForButtonAsync(message, ctx.User, waitFor).EsperandoUsuario();

            if (response.TimedOut) break;

            await response.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            pagina = NuevaPagina(response.Result.Id, pagina, totalPaginas);
        }

        await ctx.EditResponseAsync(Build(inactivo: true));
    }

    public const string BotonPrimera = "primera";
    public const string BotonAnterior = "anterior";
    public const string BotonSiguiente = "siguiente";
    public const string BotonUltima = "ultima";

    public static DiscordButtonComponent[] BotonesNavegacion(bool inicioDeshabilitado, bool finDeshabilitado) =>
    [
        new(DiscordButtonStyle.Secondary, BotonPrimera, null!, inicioDeshabilitado, new DiscordComponentEmoji("⏮️")),
        new(DiscordButtonStyle.Secondary, BotonAnterior, null!, inicioDeshabilitado, new DiscordComponentEmoji("◀️")),
        new(DiscordButtonStyle.Secondary, BotonSiguiente, null!, finDeshabilitado, new DiscordComponentEmoji("▶️")),
        new(DiscordButtonStyle.Secondary, BotonUltima, null!, finDeshabilitado, new DiscordComponentEmoji("⏭️"))
    ];

    public static int NuevaPagina(string botonId, int pagina, int totalPaginas) => botonId switch
    {
        BotonPrimera => 0,
        BotonAnterior => Math.Max(0, pagina - 1),
        BotonSiguiente => Math.Min(totalPaginas - 1, pagina + 1),
        BotonUltima => totalPaginas - 1,
        _ => pagina
    };

    private const int LimiteComponentesV2 = 40;

    private static int AjustarPorPagina<T>(IReadOnlyList<T> items, int porPagina, Func<T, DiscordComponent> renderItem, bool separarItems, bool headerConThumbnail)
    {
        if (items.Count == 0) return Math.Max(1, porPagina);

        // Overhead fijo del container: el propio container, el text display del header, el separador y la
        // fila de botones (acción + los 4 de navegación) por si hay más de una página. Con thumbnail, el
        // header es una section (section + text display + thumbnail).
        int overhead = 1 + (headerConThumbnail ? 3 : 1) + 1 + 5;
        int costoItem = ContarComponentes(renderItem(items[0])) + (separarItems ? 1 : 0);

        int maximo = Math.Max(1, (LimiteComponentesV2 - overhead) / costoItem);
        return Math.Min(porPagina, maximo);
    }

    private static int ContarComponentes(DiscordComponent componente) => componente switch
    {
        DiscordContainerComponent container => 1 + container.Components.Sum(ContarComponentes),
        DiscordActionRowComponent row => 1 + row.Components.Sum(ContarComponentes),
        DiscordSectionComponent section => 1 + section.Components.Sum(ContarComponentes)
                                             + (section.Accessory is null ? 0 : ContarComponentes(section.Accessory)),
        _ => 1
    };
}

public sealed record TabV2(string Id, string Label, string Encabezado, IReadOnlyList<DiscordComponent> Items, string Vacio, DiscordColor Color,
    string? Thumbnail = null, ImagenTab? Imagen = null, IReadOnlyList<VarianteTab>? Variantes = null,
    SelectorTab? Selector = null);

/// <summary>Select de una pestaña que cambia sus páginas según la opción elegida. Hasta 25 opciones.</summary>
public sealed record SelectorTab(string Placeholder, IReadOnlyList<OpcionTab> Opciones);

/// <summary>Opción de un <see cref="SelectorTab"/>: cada componente de <paramref name="Paginas"/> ocupa una página entera.</summary>
public sealed record OpcionTab(string Label, IReadOnlyList<DiscordComponent> Paginas, bool Inicial = false);

/// <summary>Vista alternativa dentro de una pestaña (ej: el período de un gráfico). Hasta 5 por pestaña.</summary>
public sealed record VarianteTab(string Label, IReadOnlyList<DiscordComponent> Items, ImagenTab? Imagen = null);

/// <summary>Imagen adjunta de una pestaña: se genera la primera vez que se muestra y se reutiliza después.</summary>
public sealed class ImagenTab(string nombreArchivo, Func<Task<byte[]>> generar)
{
    private Task<byte[]>? contenido;

    public string NombreArchivo { get; } = nombreArchivo;

    public Task<byte[]> ObtenerAsync() => contenido ??= generar();
}
