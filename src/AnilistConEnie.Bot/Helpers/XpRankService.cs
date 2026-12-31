using System.Globalization;
using AnilistConEnie.Application.Charts;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Entities.Charts;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;

namespace AnilistConEnie.Bot.Helpers;

public class XpRankService(
    BotConfiguration config,
    XpSettings xpSettings,
    RangoRoles rangoRoles,
    XpChartService xpChartService,
    IChartRenderer chartRenderer,
    IXpUsuariosRepository xpUsuariosRepository,
    IXpDiarioRepository xpDiarioRepository)
{
    public async Task ResponderAsync(SlashCommandContext ctx, DiscordUser user, bool efimero)
    {
        await ctx.DeferResponseAsync(efimero);

        DiscordMember? member = user.Id == ctx.User.Id ? ctx.Member : ctx.Guild!.Members.GetValueOrDefault(user.Id);
        if (member is null)
        {
            await ctx.ResponderErrorAsync($"{user.Mention} no se encuentra en el servidor");
            return;
        }

        if (member.IsBot)
        {
            await ctx.ResponderErrorAsync($"{user.Mention} es un bot. Los bots no pueden obtener experiencia.");
            return;
        }

        List<UserXp> totalOrdered = (await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!)).OrderByDescending(x => x.Total).ToList();
        UserXp rank = totalOrdered.FirstOrDefault(x => (ulong)x.UserId == member.Id) ?? new UserXp();

        if (rank.Total <= 0)
        {
            await ctx.ResponderErrorAsync(member.Id == ctx.User.Id
                ? "Todavía no tienes experiencia. Se obtiene participando en el servidor."
                : $"{member.DisplayName} todavía no tiene experiencia.");
            return;
        }

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);
        DiscordRole role = rangoRoles.GetRoleByXp(ctx.Guild!, rank.Total);

        List<UserDailyXp> chartHistory = await xpChartService.GetUserChartHistory(member.Id);
        chartHistory.Add(new UserDailyXp { Xp = rank.Total, Date = RelojServidor.Ahora, UserId = (long)member.Id });

        bool esPropio = member.Id == ctx.User.Id;
        int userRank = totalOrdered.FindIndex(x => (ulong)x.UserId == member.Id) + 1;

        string encabezado =
            $"## Experiencia de {member.DisplayName}\n" +
            $"**{rank.Total.ToSpanish()}** {umaPoints} · {role.Mention} · Puesto **#{userRank}**";
        string avatar = member.AvatarUrlPreferido();
        DiscordColor color = role.Colors.PrimaryColor.Value == 0 ? DiscordEmojiHelper.GetColor() : role.Colors.PrimaryColor;

        TabV2 Tab(string id, string label, List<DiscordComponent> items, ImagenTab? imagen = null, List<VarianteTab>? variantes = null) =>
            new(id, label, encabezado, items, "(Sin datos)", color, avatar, imagen, variantes);

        #region Resumen
        double promedioXp = chartHistory.GetPromedio();
        HashSet<long> participantes = [.. totalOrdered.Select(x => x.UserId)];
        List<XpDiarioExtremos> extremos = [.. (await xpDiarioRepository.ObtenerExtremos()).Where(x => participantes.Contains(x.UserId))];
        int? puestoCotorreo = XpRanking.PuestoCotorreo(extremos, member.Id, RelojServidor.Hoy);
        XpProgressionInfo prog = XpProgression.Describe(rank.Total);
        RangoEnum nextRango = prog.NextRango;
        long nextRangeXp = prog.NextRangeXp;
        long nextXp = prog.NextXp;
        string nextRangoName = ((Enum)nextRango).GetDescription();

        List<DiscordComponent> resumen =
        [
            new DiscordTextDisplayComponent($"### Promedio diario\n**{promedioXp.ToSpanish()}** {umaPoints} por día" +
                (puestoCotorreo is { } puesto ? $" · Puesto **#{puesto}** en cotorreo" : string.Empty))
        ];
        ImagenTab? progreso = null;

        if (nextXp > 0)
        {
            resumen.Add(new DiscordSeparatorComponent(divider: true, spacing: DiscordSeparatorSpacing.Small));
            resumen.Add(new DiscordTextDisplayComponent(
                $"### Próximo rango: {rangoRoles.GetRoleByXp(ctx.Guild!, nextRangeXp).Mention}\n" +
                $"- {(esPropio ? "Te" : "Le")} faltan **{nextXp.ToSpanish()}** {umaPoints}\n" +
                XpProgression.EstimarTiempo(nextXp, promedioXp, nextRangoName, prog.MensajesNecesarios, esPropio)));

            progreso = new ImagenTab("xpchartprogress.png", () => chartRenderer.RenderAsync(XpCharts.ProgressBar(rank.Total, nextRangeXp)));
        }
        #endregion

        #region Detalle (distribución)
        List<PieSlice> valores = [];
        List<(long Valor, string Detalle)> detalles = [];

        foreach (XpCategoryShare share in XpDistribution.Build(rank))
        {
            if (share.Value <= 0) continue;

            (string label, string colorCategoria, _) = ChartColors.ForXpCategory(share.Category);

            valores.Add(new PieSlice(label, share.Value, colorCategoria));
            detalles.Add((share.Value, $"- **{label}**: {share.Value.ToSpanish()} {umaPoints} ({share.Percentage}%)"));
        }

        List<DiscordComponent> detalle =
        [
            new DiscordTextDisplayComponent("### La experiencia fue obtenida de las siguientes formas:\n" + string.Join("\n", detalles.OrderByDescending(x => x.Valor).Select(x => x.Detalle)))
        ];
        ImagenTab distribucion = new("xpchartdistribution.png", () => chartRenderer.RenderAsync(XpCharts.Distribution(valores)));
        #endregion

        #region Historial
        VarianteTab Evolucion(string label, string titulo, string archivo, List<UserDailyXp> puntos, Func<LineChartSpec> chart)
        {
            UserDailyXp inicio = puntos.MinBy(x => x.Xp)!;
            double dias = (RelojServidor.Hoy - inicio.Date).TotalDays;

            string texto =
                $"### {titulo}\n" +
                $"- {(esPropio ? "Empezaste" : "Empezó")} teniendo **{inicio.Xp.ToSpanish()}** {umaPoints} ({inicio.Date.Day}/{inicio.Date.Month}/{inicio.Date.Year})\n" +
                $"- En {dias.ToSpanish()} días {(esPropio ? "subiste" : "subió")} **{(rank.Total - inicio.Xp).ToSpanish()}** {umaPoints}";

            return new VarianteTab(label, [new DiscordTextDisplayComponent(texto)], new ImagenTab(archivo, () => chartRenderer.RenderAsync(chart())));
        }

        VarianteTab EvolucionPeriodo(string label, string titulo, XpTopChartPeriodo periodo)
        {
            List<UserDailyXp> puntos = XpTopChartHistory.Build((long)member.Id, chartHistory, RelojServidor.Hoy, rank.Total, periodo);
            return Evolucion(label, titulo, $"xpcharthistory{periodo.ToString().ToLowerInvariant()}.png", puntos,
                () => XpCharts.HistoryAjustado([.. puntos.Select(x => (x.Xp, x.Date))]));
        }

        List<UserDailyXp> historico = XpHistorialMuestreo.Muestrear(chartHistory, RelojServidor.Hoy, maximo: 60);
        long minXpChart = RangoXp.XpRequerida(RangoXp.RangoAnterior(historico.Min(x => x.Xp)));
        long maxXpChart = (long)(historico.Max(x => x.Xp) * 1.1);

        List<VarianteTab> historial =
        [
            Evolucion("Histórico", "Evolución histórica", "xpcharthistory.png", historico,
                () => XpCharts.History([.. historico.Select(x => (x.Xp, x.Date))], minXpChart, maxXpChart)),
            EvolucionPeriodo("Anual", "Último año", XpTopChartPeriodo.Anual),
            EvolucionPeriodo("Mensual", "Último mes", XpTopChartPeriodo.Mensual),
            EvolucionPeriodo("Semanal", "Última semana", XpTopChartPeriodo.Semanal)
        ];

        List<PromedioMes> promedios = XpPromedioMensual.Calcular(chartHistory, xpSettings.PromedioMensualDiasMinimos);
        if (promedios.Count >= xpSettings.PromedioMensualMesesMinimos)
        {
            CultureInfo es = new("es-ES");
            string NombreMes(PromedioMes promedio) => promedio.Mes.ToString("MMMM 'de' yyyy", es);

            PromedioMes mejor = promedios.MaxBy(x => x.XpPorDia);
            PromedioMes ultimo = promedios[^1];

            string texto =
                "### Promedio diario de cada mes\n" +
                $"- {(esPropio ? "Tu" : "Su")} mejor mes fue **{NombreMes(mejor)}**, con **{mejor.XpPorDia.ToSpanish()}** {umaPoints} por día\n" +
                $"- En {NombreMes(ultimo)}: **{ultimo.XpPorDia.ToSpanish()}** {umaPoints} por día\n" +
                $"- Promedio general: **{promedioXp.ToSpanish()}** {umaPoints} por día";

            historial.Add(new VarianteTab("Promedio", [new DiscordTextDisplayComponent(texto)],
                new ImagenTab("xpchartpromedio.png", () => chartRenderer.RenderAsync(XpCharts.PromedioMensual(promedios)))));
        }
        #endregion

        await DiscordInteractivity.SwitchTabsContainerV2Async(ctx,
        [
            Tab("resumen", "Resumen", resumen, progreso),
            Tab("detalle", "Detalle", detalle, distribucion),
            Tab("historial", "Historial", [], variantes: historial)
        ], porPagina: 5, botonesIntegrados: true);
    }
}
