using System.ComponentModel;
using AnilistConEnie.Application.Charts;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Commands.Framework.Choices;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Observabilidad;
using AnilistConEnie.Bot.Services;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Entities.Charts;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.Interactivity;
using Microsoft.Extensions.DependencyInjection;
using AnilistConEnie.Bot.Extensions;

namespace AnilistConEnie.Bot.Commands.Slash;

//[TestCommand]
[Command("xp")]
public class Xp(
    BotConfiguration config,
    XpSettings xpSettings,
    RangoRoles rangoRoles,
    XpChartService xpChartService,
    XpRankService xpRankService,
    IChartRenderer chartRenderer,
    IXpDiarioRepository xpDiarioRepository,
    IXpUsuariosRepository xpUsuariosRepository,
    DiscordBotService discordBotService,
    InteractivityExtension interactivity)
{
    private const string RankThumbnail = "https://media.discordapp.net/attachments/862568630365323264/990747470508204032/unknown.png";

    private ValueTask<DiscordEmoji> UmaPointsAsync(SlashCommandContext ctx) =>
        DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);

    [Command("top")]
    [Description("Muestra el ranking de experiencia del servidor")]
    public async Task Top(
        SlashCommandContext ctx,
        [Parameter("Categoria")] [Description("Como contabilizar la xp")] TipoXpTopCommand tipo = TipoXpTopCommand.Total)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        List<UserXp> xp = await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!);

        XpRankingCategory category = tipo switch
        {
            TipoXpTopCommand.Total => XpRankingCategory.Total,
            TipoXpTopCommand.Mensajes => XpRankingCategory.Mensajes,
            TipoXpTopCommand.Intercambios => XpRankingCategory.Intercambios,
            TipoXpTopCommand.Eventos => XpRankingCategory.Eventos,
            TipoXpTopCommand.Challenges => XpRankingCategory.Challenges,
            TipoXpTopCommand.Booster => XpRankingCategory.Booster,
            _ => XpRankingCategory.Otros
        };

        IReadOnlyList<XpRankEntry> rankings = XpRanking.Build(xp, category);

        if (rankings.Count == 0 && tipo is not (TipoXpTopCommand.Total or TipoXpTopCommand.Mensajes))
        {
            await ctx.ResponderErrorAsync($"No hay registros para la categoria `{((Enum)tipo).GetDescription()}`");
            return;
        }

        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);

        string RivalName(ulong rivalId) => ctx.Guild!.Members[rivalId].DisplayName;

        RankPosition pos = XpRanking.ResolvePosition(rankings, ctx.User.Id);
        string positionDesc = pos.Kind switch
        {
            RankPositionKind.Absent => "No participas en este ranking",
            RankPositionKind.SoloLeader => "Tu posición es #1",
            RankPositionKind.Behind => $"Tu posición es #{pos.PositionNumber} y te faltan {pos.Diff.ToSpanish()} de xp para alcanzar a {RivalName(pos.RivalUserId)}",
            _ => $"Tu posición es #1 y a {RivalName(pos.RivalUserId)} le faltan {pos.Diff.ToSpanish()} de xp para alcanzarte"
        };

        DateTime hoy = RelojServidor.Hoy;
        Dictionary<ulong, double> promedios = tipo == TipoXpTopCommand.Total
            ? (await xpDiarioRepository.ObtenerExtremos()).ToDictionary(x => (ulong)x.UserId, x => x.GetPromedio(hoy))
            : [];

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            rankings,
            porPagina: 7,
            header: $"## Ranking de experiencia [{((Enum)tipo).GetDescription().ToUpper()}]\n-# {positionDesc}",
            renderItem: rk =>
            {
                DiscordMember miembro = ctx.Guild!.Members[rk.UserId];
                return new DiscordSectionComponent(
                    text: $"### #{rk.Rank} {miembro.DisplayName}\n" +
                          $"{rk.Score.ToSpanish()} {umaPoints}" +
                          (promedios.TryGetValue(rk.UserId, out double promedio) ? $"\n*Promedio diario: {promedio.ToSpanish()}*" : "") +
                          (rangoRoles.EsInactivo(miembro) ? $"\n{RangoRoles.LeyendaInactivo}" : ""),
                    accessory: new DiscordThumbnailComponent(miembro.AvatarUrlPreferido()));
            },
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            indiceInicial: Math.Max(0, rankings.ToList().FindIndex(rk => rk.UserId == ctx.User.Id)),
            headerThumbnail: RankThumbnail);
    }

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
                    .WithThumbnail(RankThumbnail)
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

        Dictionary<ulong, CountryXp> xpPerCountry = [];
        foreach (UserXp ranking in serverRanking)
        {
            if (!ctx.Guild!.Members.TryGetValue((ulong)ranking.UserId, out DiscordMember? member)) continue;

            DiscordRole? pais = rangoRoles.GetMemberPais(member);
            if (pais is null) continue;

            long acumulado = xpPerCountry.TryGetValue(pais.Id, out CountryXp prev) ? prev.Xp : 0;
            string nombre = pais.Id == config.Roles.OtrosPais ? "Otros" : pais.Name;
            xpPerCountry[pais.Id] = new CountryXp(pais.Id, nombre, acumulado + ranking.Total);
        }

        if (xpPerCountry.Count == 0)
        {
            await ctx.ResponderErrorAsync("No hay miembros con rol de país y experiencia registrada.");
            return;
        }

        List<CountryXp> rankingPaises = xpPerCountry.Values
            .Where(x => x.CountryId != config.Roles.OtrosPais)
            .OrderByDescending(x => x.Xp)
            .ToList();

        IReadOnlyList<CountryXp> res = XpCountryRanking.BuildChartSeries([.. xpPerCountry.Values], config.Roles.OtrosPais, ChartColors.MaxPorcionesTorta);
        IReadOnlyList<PieSlice> slices = XpCharts.CountrySlices(res, config.Roles.OtrosPais);

        byte[] image = await chartRenderer.RenderAsync(XpCharts.CountryPie(slices));

        await ctx.EditResponseAsync(new DiscordWebhookBuilder()
            .AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Top de experiencia por país")
                .WithDescription(string.Join("\n", rankingPaises.Select(x => $"**{x.Name}**: {x.Xp.ToSpanish()} {umaPoints}")))
                .WithImageUrl("attachment://xpchartcountries.png"))
            .AddFile("xpchartcountries.png", image.ToMemoryStream()));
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

        async Task<VarianteTab> VariantePeriodoAsync(XpTopChartPeriodo periodo)
        {
            DateOnly inicio = DateOnly.FromDateTime(XpTopChartHistory.InicioVentana(periodo, RelojServidor.Hoy));
            Dictionary<long, long> baselines = (await xpDiarioRepository.ObtenerBaseline(inicio)).ToDictionary(x => x.UserId, x => x.Xp);

            return Variante(periodo.ToString(), DescripcionPeriodo(periodo), $"xpchartgenero{periodo.ToString().ToLowerInvariant()}.png",
                XpRankingParcial.Build(serverRanking, baselines));
        }

        List<VarianteTab> variantes =
        [
            Variante("Histórico", "Histórico", "xpchartgenero.png", XpRanking.Build(serverRanking, XpRankingCategory.Total)),
            await VariantePeriodoAsync(XpTopChartPeriodo.Anual),
            await VariantePeriodoAsync(XpTopChartPeriodo.Mensual),
            await VariantePeriodoAsync(XpTopChartPeriodo.Semanal)
        ];

        await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
        [
            new TabV2("genero", "Género", "## Top de experiencia por género", [], "(Sin datos)", DiscordEmojiHelper.GetColor(), RankThumbnail, Variantes: variantes)
        ], porPagina: 5);
    }

    [Command("top_parcial")]
    [Description("Muestra el ranking de experiencia ganada en el período en curso")]
    public async Task TopPorFecha(
        SlashCommandContext ctx,
        [Parameter("Rango")] [Description("Período calendario a contabilizar")] TipoXpTopParcialCommand rango = TipoXpTopParcialCommand.Mensual)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        XpRangoParcial rangoParcial = rango switch
        {
            TipoXpTopParcialCommand.Anual => XpRangoParcial.Anual,
            TipoXpTopParcialCommand.Mensual => XpRangoParcial.Mensual,
            TipoXpTopParcialCommand.Semanal => XpRangoParcial.Semanal,
            _ => XpRangoParcial.Diario
        };

        DateOnly hoy = DateOnly.FromDateTime(RelojServidor.Hoy);
        DateOnly inicio = XpRankingParcial.InicioRango(rangoParcial, hoy);

        List<UserXp> xp = await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!);
        Dictionary<long, long> baselines = (await xpDiarioRepository.ObtenerBaseline(inicio))
            .ToDictionary(x => x.UserId, x => x.Xp);

        IReadOnlyList<XpRankEntry> rankings = XpRankingParcial.Build(xp, baselines);

        if (rankings.Count == 0)
        {
            await ctx.ResponderErrorAsync($"Todavía no hay experiencia ganada en el rango `{((Enum)rango).GetDescription()}`");
            return;
        }

        DiscordEmoji umaPoints = await UmaPointsAsync(ctx);

        string RivalName(ulong rivalId) => ctx.Guild!.Members[rivalId].DisplayName;

        RankPosition pos = XpRanking.ResolvePosition(rankings, ctx.User.Id);
        string positionDesc = pos.Kind switch
        {
            RankPositionKind.Absent => "No participas en este ranking",
            RankPositionKind.SoloLeader => "Tu posición es #1",
            RankPositionKind.Behind => $"Tu posición es #{pos.PositionNumber} y te faltan {pos.Diff.ToSpanish()} de xp para alcanzar a {RivalName(pos.RivalUserId)}",
            _ => $"Tu posición es #1 y a {RivalName(pos.RivalUserId)} le faltan {pos.Diff.ToSpanish()} de xp para alcanzarte"
        };

        bool mostrarPromedio = rangoParcial != XpRangoParcial.Diario;

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            rankings,
            porPagina: 7,
            header: $"## Ranking de experiencia [{((Enum)rango).GetDescription().ToUpper()}]\n-# {positionDesc}",
            renderItem: rk =>
            {
                DiscordMember miembro = ctx.Guild!.Members[rk.UserId];
                return new DiscordSectionComponent(
                    text: $"### #{rk.Rank} {miembro.DisplayName}\n" +
                          $"{rk.Score.ToSpanish()} {umaPoints}" +
                          (mostrarPromedio ? $"\n*Promedio diario: {XpRankingParcial.PromedioDiario(rk.Score, inicio, hoy).ToSpanish()}*" : "") +
                          (rangoRoles.EsInactivo(miembro) ? $"\n{RangoRoles.LeyendaInactivo}" : ""),
                    accessory: new DiscordThumbnailComponent(miembro.AvatarUrlPreferido()));
            },
            color: DiscordEmojiHelper.GetColor(),
            separarItems: true,
            indiceInicial: Math.Max(0, rankings.ToList().FindIndex(rk => rk.UserId == ctx.User.Id)),
            headerThumbnail: RankThumbnail);
    }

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
            headerThumbnail: RankThumbnail);
    }

    [Command("beneficios")]
    [Description("Muestra tus beneficios desbloqueados y los próximos a desbloquear")]
    public async Task Beneficios(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        DiscordMember member = ctx.Member!;
        string desc = string.Empty;

        foreach (RangoEnum rango in Enum.GetValues<RangoEnum>())
        {
            string? items = RangoBeneficios.Items(rango, ctx.Guild!, config);
            if (items == null || !rangoRoles.RangoAPartirDe(ctx.Guild!, member, rango, false)) continue;

            desc += $"### {RangoBeneficios.Emoji(rango)} {((Enum)rango).GetDescription()}:\n{items}\n\n";
        }

        if (member.PremiumSince != null)
            desc += $"### 😇 Tenshi:\n{RangoBeneficios.ItemsTenshi(ctx.Client, config, xpSettings)}\n\n";

        if (string.IsNullOrEmpty(desc)) desc = "Sin beneficios desbloqueados\n\n";

        foreach (RangoEnum rango in Enum.GetValues<RangoEnum>())
        {
            string? items = RangoBeneficios.Items(rango, ctx.Guild!, config);
            if (items is null || rangoRoles.RangoAPartirDe(ctx.Guild!, member, rango, false)) continue;

            long xpActual = (await xpUsuariosRepository.Obtener(member.Id))?.Total ?? 0;
            long faltante = Math.Max(0, RangoXp.XpRequerida(rango) - xpActual);
            desc += $"### 🔒 Próximos beneficios, en {((Enum)rango).GetDescription()}:\n{items}\n-# Te faltan {faltante.ToSpanish()} de xp";
            break;
        }

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
            .WithTitle("Beneficios")
            .WithDescription(desc)
            .WithAuthor(member.DisplayName, iconUrl: member.AvatarUrlPreferido())
            .WithColor(DiscordColor.Blurple)));
    }
}
