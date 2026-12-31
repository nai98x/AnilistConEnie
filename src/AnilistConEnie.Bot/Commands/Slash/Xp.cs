using System.ComponentModel;
using System.Globalization;
using AnilistConEnie.Application.Charts;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Commands.Framework.Choices;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Entities.Charts;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;
using DSharpPlus.Interactivity;
using AnilistConEnie.Bot.Extensions;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("xp")]
public class Xp(
    BotConfiguration config,
    XpSettings xpSettings,
    ImagenesSettings imagenes,
    RangoRoles rangoRoles,
    XpChartService xpChartService,
    XpRankService xpRankService,
    IChartRenderer chartRenderer,
    IXpDiarioRepository xpDiarioRepository,
    IXpUsuariosRepository xpUsuariosRepository,
    DiscordBotService discordBotService,
    InteractivityExtension interactivity)
{
    private ValueTask<DiscordEmoji> UmaPointsAsync(SlashCommandContext ctx) =>
        DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

    [Command("top")]
    [Description("Muestra el ranking de experiencia del servidor")]
    public async Task Top(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        (List<UserXp> xp, Dictionary<ulong, DiscordMember> miembros) = await xpUsuariosRepository.ObtenerRankingConMiembros(ctx.Guild!);
        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);
        DateTime hoy = RelojServidor.Hoy;

        async Task<ContenidoVista> CargarAsync(TipoXpTopCommand categoria)
        {
            Dictionary<ulong, double> promedios = categoria == TipoXpTopCommand.Total
                ? (await xpDiarioRepository.ObtenerExtremos()).ToDictionary(x => (ulong)x.UserId, x => x.GetPromedio(hoy))
                : [];

            return ContenidoRanking(ctx, ((Enum)categoria).GetDescription(), XpRanking.Build(xp, Categoria(categoria)), id => PerfilDe(miembros[id]), umaPoints,
                rk => promedios.TryGetValue(rk.UserId, out double promedio) ? promedio : null,
                "(No hay registros en esta categoría)");
        }

        TipoXpTopCommand[] categorias = Enum.GetValues<TipoXpTopCommand>();

        await DiscordInteractivity.PaginarVistasContainerV2Async(
            ctx,
            [.. categorias.Select(x => new VistaPaginada(((Enum)x).GetDescription(), () => CargarAsync(x)))],
            porPagina: 7,
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            headerThumbnail: imagenes.Logo);
    }

    private static XpRankingCategory Categoria(TipoXpTopCommand tipo) => tipo switch
    {
        TipoXpTopCommand.Total => XpRankingCategory.Total,
        TipoXpTopCommand.Mensajes => XpRankingCategory.Mensajes,
        TipoXpTopCommand.Intercambios => XpRankingCategory.Intercambios,
        TipoXpTopCommand.Eventos => XpRankingCategory.Eventos,
        TipoXpTopCommand.Challenges => XpRankingCategory.Challenges,
        TipoXpTopCommand.Booster => XpRankingCategory.Booster,
        _ => XpRankingCategory.Otros
    };

    private ContenidoVista ContenidoRanking(
        SlashCommandContext ctx,
        string titulo,
        IReadOnlyList<XpRankEntry> rankings,
        Func<ulong, PerfilRanking> perfil,
        DiscordEmoji umaPoints,
        Func<XpRankEntry, double?> promedioDiario,
        string vacio,
        bool cerrado = false,
        Func<Range, Task>? prepararItems = null,
        string? aviso = null)
    {
        string RivalName(ulong rivalId) => perfil(rivalId).Nombre;

        RankPosition pos = XpRanking.ResolvePosition(rankings, ctx.User.Id);
        string positionDesc = pos.Kind switch
        {
            RankPositionKind.Absent when cerrado => "No participaste en este ranking",
            RankPositionKind.SoloLeader when cerrado => "Terminaste #1",
            RankPositionKind.Behind when cerrado => $"Terminaste #{pos.PositionNumber}, a {pos.Diff.ToSpanish()} de xp de {RivalName(pos.RivalUserId)}",
            RankPositionKind.Leader when cerrado => $"Terminaste #1, con {pos.Diff.ToSpanish()} de xp de ventaja sobre {RivalName(pos.RivalUserId)}",
            RankPositionKind.Absent => "No participas en este ranking",
            RankPositionKind.SoloLeader => "Tu posición es #1",
            RankPositionKind.Behind => $"Tu posición es #{pos.PositionNumber} y te faltan {pos.Diff.ToSpanish()} de xp para alcanzar a {RivalName(pos.RivalUserId)}",
            _ => $"Tu posición es #1 y a {RivalName(pos.RivalUserId)} le faltan {pos.Diff.ToSpanish()} de xp para alcanzarte"
        };

        DiscordComponent Fila(int indice)
        {
            XpRankEntry rk = rankings[indice];
            PerfilRanking usuario = perfil(rk.UserId);
            return new DiscordSectionComponent(
                text: $"### #{rk.Rank} {usuario.Nombre}\n" +
                      $"{rk.Score.ToSpanish()} {umaPoints}" +
                      (promedioDiario(rk) is { } promedio ? $"\n*Promedio diario: {promedio.ToSpanish()}*" : "") +
                      (usuario.Leyenda is null ? "" : $"\n{usuario.Leyenda}"),
                accessory: new DiscordThumbnailComponent(usuario.Avatar));
        }

        return new ContenidoVista(
            $"## Ranking de experiencia [{titulo.ToUpper()}]\n-# {positionDesc}" + (aviso is null ? "" : $"\n-# {aviso}"),
            rankings.Count,
            Fila,
            Math.Max(0, rankings.ToList().FindIndex(rk => rk.UserId == ctx.User.Id)),
            vacio,
            prepararItems);
    }

    private sealed record PerfilRanking(string Nombre, string Avatar, string? Leyenda);

    private PerfilRanking PerfilDe(DiscordMember miembro) =>
        new(miembro.DisplayName, miembro.AvatarUrlPreferido(), rangoRoles.EsInactivo(miembro) ? RangoRoles.LeyendaInactivo : null);

    [Command("rank")]
    [Description("Muestra el ranking de experiencia de un usuario")]
    public async Task Rank(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("El usuario que quieres ver su xp")] DiscordUser? user = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await xpRankService.ResponderAsync(ctx, user ?? ctx.User, efimero: false);
    }

    [Command("top_chart")]
    [Description("Muestra el ranking de experiencia del top en forma de chart")]
    public async Task TopChart(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<UserXp> serverRanking = (await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!)).OrderByDescending(x => x.Total).ToList();

        List<string> colors = [.. Enumerable.Range(0, 5).Select(ChartColors.ForIndex)];

        const int porPagina = 5;
        int start = 0;
        int indexOf = serverRanking.FindIndex(x => x.UserId == (long)ctx.User.Id);
        if (indexOf >= 0)
            start = indexOf / porPagina * porPagina;

        XpTopChartPeriodo periodo = XpTopChartPeriodo.Anual;
        DateTimeOffset limite = DateTimeOffset.UtcNow.AddMinutes(14);

        while (true)
        {
            List<UserXp> rankings = serverRanking.Skip(start).Take(porPagina).ToList();

            List<(DiscordMember Member, List<UserDailyXp> History)> memberHistories = [];
            foreach (UserXp ranking in rankings)
            {
                if (!ctx.Guild!.Members.TryGetValue((ulong)ranking.UserId, out DiscordMember? member))
                    continue;

                List<UserDailyXp> chartHistory = await xpChartService.GetUserTopChartHistory(member.Id, ranking.Total, periodo);
                memberHistories.Add((member, chartHistory));
            }

            if (memberHistories.Count == 0)
            {
                await ctx.EditResponseAsync(new DiscordWebhookBuilder().WithContent("No hay datos de experiencia para mostrar."));
                return;
            }

            long minXpValue = NumberHelper.ObtenerMultiploAnterior(memberHistories.SelectMany(x => x.History).Min(x => x.Xp), 1000);
            long maxXpValue = NumberHelper.ObtenerMultiploSiguiente(memberHistories.SelectMany(x => x.History).Max(x => x.Xp), 1000);

            // La grilla de fechas es la del historial más largo: como todos arrancan la cuenta desde
            // "hoy" en pasos fijos, un historial más corto (usuario más nuevo) es la cola de uno
            // más largo, así que alinearlo "a la derecha" reconstruye su fecha real de ingreso.
            List<UserDailyXp> chartHistoryLabels = memberHistories.MaxBy(x => x.History.Count).History;

            List<LineSeries> series = [];
            int it = 0;
            colors.Shuffle();
            foreach ((DiscordMember member, List<UserDailyXp> history) in memberHistories)
            {
                double[] alignedData = XpTopChartHistory.AlignToGrid(history, chartHistoryLabels.Count);
                series.Add(new LineSeries(member.DisplayName, alignedData, colors[it]));
                it++;
            }

            byte[] image = await chartRenderer.RenderAsync(
                XpCharts.TopMultiLine(series, [.. chartHistoryLabels.Select(x => x.Date)], minXpValue, maxXpValue));
            string fileName = $"{StringHelper.CreateString(10)}.png";

            int end = Math.Min(start + porPagina, serverRanking.Count);
            DiscordWebhookBuilder Construir(bool inactivo) => new DiscordWebhookBuilder()
                .AddActionRowComponent(
                    BotonPeriodo(XpTopChartPeriodo.Anual, "Anual", periodo, inactivo),
                    BotonPeriodo(XpTopChartPeriodo.Mensual, "Mensual", periodo, inactivo),
                    BotonPeriodo(XpTopChartPeriodo.Semanal, "Semanal", periodo, inactivo))
                .AddActionRowComponent(DiscordInteractivity.BotonesNavegacion(inactivo || start == 0, inactivo || start + porPagina >= serverRanking.Count))
                .AddEmbed(new DiscordEmbedBuilder()
                    .WithTitle("Top de experiencia")
                    .WithDescription($"Puestos del {start + 1} al {end} · {DescripcionPeriodo(periodo)}")
                    .WithThumbnail(imagenes.Logo)
                    .WithImageUrl($"attachment://{fileName}"))
                .AddFile(fileName, image.ToMemoryStream());

            DiscordMessage message = await ctx.Interaction.EditOriginalResponseAsync(Construir(inactivo: false), []);

            TimeSpan restante = limite - DateTimeOffset.UtcNow;
            TimeSpan espera = restante < TimeSpan.FromMinutes(3) ? restante : TimeSpan.FromMinutes(3);
            if (espera <= TimeSpan.Zero)
            {
                await ctx.Interaction.EditOriginalResponseAsync(Construir(inactivo: true), []);
                return;
            }

            InteractivityResult<DSharpPlus.EventArgs.ComponentInteractionCreatedEventArgs> interaction =
                await interactivity.WaitForButtonAsync(message, ctx.User, espera).EsperandoUsuario();

            if (interaction.TimedOut)
            {
                await ctx.Interaction.EditOriginalResponseAsync(Construir(inactivo: true), []);
                return;
            }

            await interaction.Result.Interaction.CreateResponseAsync(DiscordInteractionResponseType.DeferredMessageUpdate);

            string value = interaction.Result.Id;
            if (Enum.TryParse(value, out XpTopChartPeriodo nuevoPeriodo))
            {
                periodo = nuevoPeriodo;
                continue;
            }

            int totalPaginas = (serverRanking.Count + porPagina - 1) / porPagina;
            start = DiscordInteractivity.NuevaPagina(value, start / porPagina, totalPaginas) * porPagina;
        }
    }

    private static DiscordButtonComponent BotonPeriodo(XpTopChartPeriodo valor, string label, XpTopChartPeriodo actual, bool inactivo) =>
        new(DiscordButtonStyle.Primary, valor.ToString(), label, inactivo || valor == actual);

    private static string DescripcionPeriodo(XpTopChartPeriodo periodo) => periodo switch
    {
        XpTopChartPeriodo.Mensual => "Último mes",
        XpTopChartPeriodo.Semanal => "Última semana",
        _ => "Último año"
    };

    [Command("top_paises")]
    [Description("Muestra el ranking de experiencia del servidor por pais")]
    public async Task TopPaises(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<UserXp> serverRanking = await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!);
        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);

        Dictionary<ulong, ulong> paisPorUsuario = [];
        Dictionary<ulong, string> nombres = [];
        foreach (UserXp ranking in serverRanking)
        {
            if (!ctx.Guild!.Members.TryGetValue((ulong)ranking.UserId, out DiscordMember? member)) continue;

            DiscordRole? pais = rangoRoles.GetMemberPais(member);
            if (pais is null) continue;

            paisPorUsuario[member.Id] = pais.Id;
            nombres[pais.Id] = pais.Id == config.Roles.OtrosPais ? "Otros" : pais.Name;
        }

        VarianteTab Variante(string label, string titulo, string archivo, IReadOnlyList<XpRankEntry> ranking)
        {
            IReadOnlyList<CountryXp> paises = XpCountryRanking.Build(ranking, paisPorUsuario, nombres);
            if (paises.Count == 0)
                return new VarianteTab(label, [new DiscordTextDisplayComponent($"### {titulo}\nNo hay miembros con rol de país y experiencia registrada.")]);

            IEnumerable<string> lineas = paises
                .Where(x => x.CountryId != config.Roles.OtrosPais)
                .Select((x, i) => $"{i + 1}. **{x.Name}**: {x.Xp.ToSpanish()} {umaPoints}");

            IReadOnlyList<PieSlice> slices = XpCharts.CountrySlices(
                XpCountryRanking.BuildChartSeries(paises, config.Roles.OtrosPais, ChartColors.MaxPorcionesTorta), config.Roles.OtrosPais);

            return new VarianteTab(label, [new DiscordTextDisplayComponent($"### {titulo}\n{string.Join("\n", lineas)}")],
                new ImagenTab(archivo, () => chartRenderer.RenderAsync(XpCharts.CountryPie(slices))));
        }

        await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
        [
            new TabV2("paises", "Países", "## Top de experiencia por país", [], "(Sin datos)", DiscordEmojiHelper.GetColor(), imagenes.Logo,
                Variantes: await VariantesPorPeriodoAsync(serverRanking, "xpchartcountries", Variante))
        ], porPagina: 5);
    }

    private delegate VarianteTab CrearVariante(string label, string titulo, string archivo, IReadOnlyList<XpRankEntry> ranking);

    /// <summary>Una variante con la XP histórica y una por cada período móvil (último año, mes y semana).</summary>
    private async Task<List<VarianteTab>> VariantesPorPeriodoAsync(List<UserXp> xp, string prefijoArchivo, CrearVariante crear)
    {
        List<VarianteTab> variantes = [crear("Histórico", "Histórico", $"{prefijoArchivo}.png", XpRanking.Build(xp, XpRankingCategory.Total))];
        Dictionary<long, long> primerosRegistros = (await xpDiarioRepository.ObtenerExtremos()).ToDictionary(x => x.UserId, x => x.PrimerXp);

        foreach (XpTopChartPeriodo periodo in (XpTopChartPeriodo[])[XpTopChartPeriodo.Anual, XpTopChartPeriodo.Mensual, XpTopChartPeriodo.Semanal])
        {
            DateOnly inicio = DateOnly.FromDateTime(XpTopChartHistory.InicioVentana(periodo, RelojServidor.Hoy));
            Dictionary<long, long> baselines = (await xpDiarioRepository.ObtenerBaseline(inicio)).ToDictionary(x => x.UserId, x => x.Xp);

            variantes.Add(crear(periodo.ToString(), DescripcionPeriodo(periodo), $"{prefijoArchivo}{periodo.ToString().ToLowerInvariant()}.png",
                XpRankingParcial.Build(xp, baselines, primerosRegistros)));
        }

        return variantes;
    }

    [Command("top_genero")]
    [Description("Muestra el ranking de experiencia del servidor por género")]
    public async Task TopGenero(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<UserXp> serverRanking = await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!);
        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);

        ulong[] rolesGenero = [config.Roles.GeneroHeHim, config.Roles.GeneroSheHer, config.Roles.GeneroTheyThem, config.Roles.GeneroHeShe, config.Roles.GeneroAnyPronouns];

        Dictionary<ulong, ulong> generoPorUsuario = [];
        foreach (UserXp ranking in serverRanking)
        {
            if (!ctx.Guild!.Members.TryGetValue((ulong)ranking.UserId, out DiscordMember? member)) continue;

            DiscordRole? genero = member.Roles.Where(x => rolesGenero.Contains(x.Id)).MinBy(x => Array.IndexOf(rolesGenero, x.Id));
            if (genero is not null) generoPorUsuario[member.Id] = genero.Id;
        }

        VarianteTab Variante(string label, string titulo, string archivo, IReadOnlyList<XpRankEntry> ranking)
        {
            IReadOnlyList<GeneroXp> generos = XpGeneroRanking.Build(ranking, generoPorUsuario, cantidadTop: 3);
            if (generos.Count == 0)
                return new VarianteTab(label, [new DiscordTextDisplayComponent($"### {titulo}\nNo hay miembros con rol de género y experiencia registrada.")]);

            string Nombre(ulong generoId) => ctx.Guild!.Roles[generoId].Name;

            List<DiscordComponent> items =
            [
                new DiscordTextDisplayComponent($"### {titulo}\n" +
                    string.Join("\n", generos.Select(x => $"- **{Nombre(x.GeneroId)}**: {x.Xp.ToSpanish()} {umaPoints}")))
            ];

            foreach (GeneroXp genero in generos.Take(2))
            {
                items.Add(new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small));
                items.Add(new DiscordTextDisplayComponent($"### Top 3 {Nombre(genero.GeneroId)}\n" +
                    string.Join("\n", genero.Top.Select(x =>
                    {
                        DiscordMember miembro = ctx.Guild!.Members[x.UserId];
                        return $"{x.Rank}. **{miembro.DisplayName}**: {x.Score.ToSpanish()} {umaPoints}" +
                               (rangoRoles.EsInactivo(miembro) ? $" · {RangoRoles.LeyendaInactivo}" : "");
                    }))));
            }

            List<PieSlice> slices = generos
                .Select(x => new PieSlice(Nombre(x.GeneroId), x.Xp, ChartColors.ForIndex(Array.IndexOf(rolesGenero, x.GeneroId))))
                .ToList();

            return new VarianteTab(label, items, new ImagenTab(archivo, () => chartRenderer.RenderAsync(XpCharts.Distribution(slices))));
        }

        await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
        [
            new TabV2("genero", "Género", "## Top de experiencia por género", [], "(Sin datos)", DiscordEmojiHelper.GetColor(), imagenes.Logo,
                Variantes: await VariantesPorPeriodoAsync(serverRanking, "xpchartgenero", Variante))
        ], porPagina: 5);
    }

    [Command("top_parcial")]
    [Description("Muestra el ranking de experiencia ganada en el período en curso")]
    public async Task TopPorFecha(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        (List<UserXp> xp, Dictionary<ulong, DiscordMember> miembros) = await xpUsuariosRepository.ObtenerRankingConMiembros(ctx.Guild!);
        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);
        DateOnly hoy = DateOnly.FromDateTime(RelojServidor.Hoy);
        Dictionary<long, long> primerosRegistros = (await xpDiarioRepository.ObtenerExtremos()).ToDictionary(x => x.UserId, x => x.PrimerXp);

        async Task<ContenidoVista> CargarAsync(TipoXpTopParcialCommand periodo)
        {
            DateOnly inicio = XpRankingParcial.InicioRango(RangoParcial(periodo), hoy);
            Dictionary<long, long> baselines = (await xpDiarioRepository.ObtenerBaseline(inicio))
                .ToDictionary(x => x.UserId, x => x.Xp);

            return ContenidoRanking(ctx, ((Enum)periodo).GetDescription(), XpRankingParcial.Build(xp, baselines, primerosRegistros), id => PerfilDe(miembros[id]), umaPoints,
                rk => periodo == TipoXpTopParcialCommand.Diario ? null : XpRankingParcial.PromedioDiario(rk.Score, inicio, hoy),
                "(Todavía no hay experiencia ganada en este período)");
        }

        TipoXpTopParcialCommand[] periodos =
            [TipoXpTopParcialCommand.Diario, TipoXpTopParcialCommand.Semanal, TipoXpTopParcialCommand.Mensual, TipoXpTopParcialCommand.Anual];

        await DiscordInteractivity.PaginarVistasContainerV2Async(
            ctx,
            [.. periodos.Select(x => new VistaPaginada(((Enum)x).GetDescription(), () => CargarAsync(x)))],
            porPagina: 7,
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            vistaInicial: Array.IndexOf(periodos, TipoXpTopParcialCommand.Mensual),
            headerThumbnail: imagenes.Logo);
    }

    [Command("top_anual")]
    [Description("Muestra el ranking de experiencia ganada en un año, incluidos quienes ya se fueron")]
    public async Task TopAnual(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        DateOnly hoy = DateOnly.FromDateTime(RelojServidor.Hoy);
        DateOnly creacionServidor = DateOnly.FromDateTime(RelojServidor.EnHoraLocal(ctx.Guild!.CreationTimestamp.UtcDateTime).DateTime);
        int tolerancia = xpSettings.ToleranciaCapturaDias;
        List<int> anios = [.. XpRankingAnual.AniosDisponibles(await xpDiarioRepository.ObtenerExtremos(), creacionServidor, hoy).Take(25)];
        Dictionary<ulong, DiscordMember> miembros = ctx.Guild.Members.Values.ToDictionary(x => x.Id);
        Dictionary<ulong, DiscordUser> exMiembros = [];
        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);

        async Task ResolverExMiembroAsync(ulong id)
        {
            if (miembros.ContainsKey(id) || exMiembros.ContainsKey(id)) return;

            try { exMiembros[id] = await ctx.Client.GetUserAsync(id); }
            catch (NotFoundException) { }
        }

        PerfilRanking Perfil(ulong id)
        {
            if (miembros.TryGetValue(id, out DiscordMember? miembro)) return PerfilDe(miembro);

            return exMiembros.TryGetValue(id, out DiscordUser? usuario)
                ? new PerfilRanking(usuario.GlobalName ?? usuario.Username, usuario.AvatarUrl, LeyendaExMiembro)
                : new PerfilRanking("Usuario desconocido", imagenes.Logo, LeyendaExMiembro);
        }

        async Task<ContenidoVista> CargarAsync(int anio)
        {
            DateOnly inicio = XpRankingAnual.Inicio(anio, creacionServidor);
            DateOnly inicioSiguiente = new(anio + 1, 1, 1);
            DateOnly fin = XpRankingAnual.Fin(anio, hoy);
            bool cerrado = anio < hoy.Year;

            Dictionary<long, long> cierres = cerrado
                ? XpRankingAnual.Acumulados(inicioSiguiente, await xpDiarioRepository.ObtenerVecinos(inicioSiguiente), tolerancia)
                : (await xpUsuariosRepository.ObtenerRanking()).ToDictionary(x => x.UserId, x => x.Total);
            foreach (DiscordMember bot in miembros.Values.Where(x => x.IsBot))
                cierres.Remove((long)bot.Id);

            IReadOnlyList<XpRankEntry> rankings = XpRankingAnual.Build(
                anio, creacionServidor, cierres, await xpDiarioRepository.ObtenerVecinos(new DateOnly(anio, 1, 1)), tolerancia);

            RankPosition posicion = XpRanking.ResolvePosition(rankings, ctx.User.Id);
            if (posicion.Kind is RankPositionKind.Behind or RankPositionKind.Leader)
                await ResolverExMiembroAsync(posicion.RivalUserId);

            return ContenidoRanking(ctx, anio.ToString(CultureInfo.InvariantCulture), rankings, Perfil, umaPoints,
                rk => XpRankingParcial.PromedioDiario(rk.Score, inicio, fin),
                "(Todavía no hay experiencia ganada en este año)",
                cerrado,
                async rango =>
                {
                    foreach (XpRankEntry rk in rankings.Take(rango))
                        await ResolverExMiembroAsync(rk.UserId);
                },
                XpRankingAnual.TieneDatosParciales(anio) ? AvisoDatosParciales : null);
        }

        await DiscordInteractivity.PaginarVistasContainerV2Async(
            ctx,
            [.. anios.Select(x => new VistaPaginada(x.ToString(CultureInfo.InvariantCulture), () => CargarAsync(x)))],
            porPagina: 7,
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            headerThumbnail: imagenes.Logo);
    }

    private const string LeyendaExMiembro = "*Ya no está en el servidor*";

    private const string AvisoDatosParciales = "⚠️ Datos parciales: puede faltar gente de la que no hay registros suficientes de ese año";

    private static XpRangoParcial RangoParcial(TipoXpTopParcialCommand rango) => rango switch
    {
        TipoXpTopParcialCommand.Anual => XpRangoParcial.Anual,
        TipoXpTopParcialCommand.Mensual => XpRangoParcial.Mensual,
        TipoXpTopParcialCommand.Semanal => XpRangoParcial.Semanal,
        _ => XpRangoParcial.Diario
    };

    [Command("proximos_rangos")]
    [Description("Muestra las personas que estan por subir de rango")]
    public async Task ProxPorSubirRango(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);
        List<UserXp> xp = await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!);
        List<(DiscordMember Member, long NextXp, RangoEnum NextRango)> ret = [];

        foreach (UserXp member in xp)
        {
            RangoEnum nextRango = RangoXp.RangoSiguiente(member.Total);
            long nextXp = RangoXp.XpRequerida(nextRango) - member.Total;

            if (nextXp <= 0 || !ctx.Guild!.Members.TryGetValue((ulong)member.UserId, out DiscordMember? user)) continue;
            if (rangoRoles.EsInactivo(user)) continue;

            if (XpProgression.EstaProximoASubir(nextRango, nextXp)) ret.Add((user, nextXp, nextRango));
        }

        if (ret.Count == 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Sin resultados")
                .WithDescription("No hay nadie que esté por subir de rango en este momento")
                .WithColor(DiscordColor.Yellow)));
            return;
        }

        List<(DiscordMember Member, long NextXp, RangoEnum NextRango)> ordenados = [.. ret.OrderBy(x => x.NextXp).Take(10)];

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            ordenados,
            porPagina: 10,
            header: "## Usuarios que están por subir de rango",
            renderItem: x => new DiscordSectionComponent(
                text: $"### {x.Member.DisplayName}\n" +
                      $"Le faltan **{x.NextXp.ToSpanish()}** {umaPoints} para llegar a **{((Enum)x.NextRango).GetDescription()}**",
                accessory: new DiscordThumbnailComponent(x.Member.AvatarUrlPreferido())),
            color: DiscordColor.Green,
            headerThumbnail: imagenes.Logo);
    }

    [Command("beneficios")]
    [Description("Muestra tus beneficios desbloqueados y los próximos a desbloquear")]
    public async Task Beneficios(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        DiscordMember member = ctx.Member!;
        List<string> secciones = [];
        string? proximos = null;

        foreach (RangoEnum rango in Enum.GetValues<RangoEnum>())
        {
            string? items = RangoBeneficios.Items(rango, ctx.Guild!, config);
            if (items is null) continue;

            if (rangoRoles.RangoAPartirDe(member, rango, false))
            {
                secciones.Add($"### {RangoBeneficios.Emoji(rango)} {((Enum)rango).GetDescription()}\n{items}");
            }
            else if (proximos is null)
            {
                long xpActual = (await xpUsuariosRepository.Obtener(member.Id))?.Total ?? 0;
                long faltante = Math.Max(0, RangoXp.XpRequerida(rango) - xpActual);
                proximos = $"### 🔒 Próximos beneficios, en {((Enum)rango).GetDescription()}\n{items}\n-# Te faltan {faltante.ToSpanish()} de xp";
            }
        }

        if (member.PremiumSince != null)
            secciones.Add($"### 😇 Tenshi\n{RangoBeneficios.ItemsTenshi(ctx.Client, config, xpSettings)}");

        if (secciones.Count == 0) secciones.Add("Sin beneficios desbloqueados");
        if (proximos is not null) secciones.Add(proximos);

        List<DiscordComponent> componentes =
        [
            new DiscordSectionComponent($"## Beneficios de {member.DisplayName}", new DiscordThumbnailComponent(member.AvatarUrlPreferido()))
        ];
        foreach (string seccion in secciones)
        {
            componentes.Add(new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small));
            componentes.Add(new DiscordTextDisplayComponent(seccion));
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .EnableV2Components()
            .AddContainerComponent(new DiscordContainerComponent(componentes, color: DiscordColor.Blurple)));
    }
}
