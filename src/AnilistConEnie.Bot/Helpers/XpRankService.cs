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
    RangoRoles rangoRoles,
    XpChartService xpChartService,
    IChartRenderer chartRenderer,
    IXpUsuariosRepository xpUsuariosRepository)
{
    public async Task ResponderAsync(SlashCommandContext ctx, DiscordUser user, bool efimero)
    {
        await ctx.DeferResponseAsync(efimero);

        DiscordMember? member = user.Id == ctx.User.Id ? ctx.Member : ctx.Guild!.Members.GetValueOrDefault(user.Id);
        if (member is null)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{user.Mention} no se encuentra en el servidor")));
            return;
        }

        if (member.IsBot)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{user.Mention} es un bot. Los bots no pueden obtener experiencia.")));
            return;
        }

        List<UserXp> totalOrdered = (await xpUsuariosRepository.ObtenerRankingDelGuild(ctx.Guild!)).OrderByDescending(x => x.Total).ToList();
        UserXp rank = totalOrdered.FirstOrDefault(x => (ulong)x.UserId == member.Id) ?? new UserXp();

        if (rank.Total <= 0)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(member.Id == ctx.User.Id
                ? "Todavía no tienes experiencia. Se obtiene participando en el servidor."
                : $"{member.DisplayName} todavía no tiene experiencia.")));
            return;
        }

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);
        DiscordRole role = rangoRoles.GetRoleByXp(ctx.Guild!, rank.Total);

        List<UserDailyXp> chartHistory = await xpChartService.GetUserChartHistory(member.Id);
        chartHistory.Add(new UserDailyXp { Xp = rank.Total, Date = RelojServidor.Ahora, UserId = (long)member.Id });

        Dictionary<string, DiscordInteractivity.TabContent> embeds = new();

        #region Resumen
        double promedioXp = chartHistory.GetPromedio();
        XpProgressionInfo prog = XpProgression.Describe(rank.Total);
        RangoEnum nextRango = prog.NextRango;
        long nextRangeXp = prog.NextRangeXp;
        long nextXp = prog.NextXp;
        int mensajesNecesarios = prog.MensajesNecesarios;

        int userRank = totalOrdered.FindIndex(x => (ulong)x.UserId == member.Id) + 1;

        bool esPropio = member.Id == ctx.User.Id;
        string tiene = esPropio ? "Tienes" : "Tiene";
        string rangoActual = esPropio ? "Tu rango actual es" : "Su rango actual es";

        string desc = $"### {tiene} {rank.Total.ToSpanish()} {umaPoints}\n\n- {rangoActual} {role.Mention}\n";
        if (nextXp > 0) desc += $"- Obteniendo **{nextXp.ToSpanish()} {umaPoints}** {(esPropio ? "llegarás" : "llegará")} a **{((Enum)nextRango).GetDescription()}**\n";
        desc += $"- {(esPropio ? "Eres" : "Es")} la persona **#{userRank}** con mas xp {umaPoints} del servidor\n";
        desc += $"- {(esPropio ? "Estás" : "Está")} obteniendo en promedio **{promedioXp.ToSpanish()}** de xp por día\n";
        if (nextXp > 0) desc += XpProgression.EstimarTiempo(nextXp, promedioXp, ((Enum)nextRango).GetDescription(), mensajesNecesarios, esPropio);

        DiscordEmbedBuilder resumenEmbed = new DiscordEmbedBuilder()
            .WithTitle($"Experiencia de {member.DisplayName}")
            .WithThumbnail(member.AvatarUrlPreferido())
            .WithDescription(desc);

        if (nextXp > 0)
        {
            byte[] progressBarImage = await chartRenderer.RenderAsync(XpCharts.ProgressBar(rank.Total, nextRangeXp));
            const string progressBarFile = "xpchartprogress.png";

            embeds.Add("Resumen", new DiscordInteractivity.TabContent(
                resumenEmbed.WithImageUrl($"attachment://{progressBarFile}").Build(),
                progressBarImage,
                progressBarFile));
        }
        else
        {
            embeds.Add("Resumen", new DiscordInteractivity.TabContent(resumenEmbed.Build()));
        }
        #endregion

        #region Detalle (distribución)
        List<PieSlice> valores = [];
        List<(long Valor, string Detalle)> detalles = [];

        foreach (XpCategoryShare share in XpDistribution.Build(rank))
        {
            if (share.Value <= 0) continue;

            (string label, string color, string motivo) = ChartColors.ForXpCategory(share.Category);

            valores.Add(new PieSlice(label, share.Value, color));
            detalles.Add((share.Value, $"- {share.Value.ToSpanish()} {umaPoints} ({share.Percentage}%) fueron obtenidos por {motivo}"));
        }

        byte[] pieImage = await chartRenderer.RenderAsync(XpCharts.Distribution(valores));
        const string pieFile = "xpchartdistribution.png";

        embeds.Add("Detalle", new DiscordInteractivity.TabContent(
            new DiscordEmbedBuilder()
                .WithTitle($"Experiencia de {member.DisplayName}")
                .WithThumbnail(member.AvatarUrlPreferido())
                .WithDescription($"### Total: {rank.Total.ToSpanish()} {umaPoints}\n" + string.Join("\n", detalles.OrderByDescending(x => x.Valor).Select(x => x.Detalle)))
                .WithImageUrl($"attachment://{pieFile}")
                .Build(),
            pieImage,
            pieFile));
        #endregion

        #region Historial
        List<UserDailyXp> resultado = XpHistorialMuestreo.Muestrear(chartHistory, RelojServidor.Hoy, maximo: 60);

        UserDailyXp minXpValue = resultado.MinBy(x => x.Xp)!;
        RangoEnum prevRango = RangoXp.RangoAnterior(minXpValue.Xp);
        long prevRangeXp = RangoXp.XpRequerida(prevRango);
        long xpSubida = rank.Total - minXpValue.Xp;
        double days = (RelojServidor.Hoy - minXpValue.Date).TotalDays;
        long maxXpChart = (long)(resultado.Max(x => x.Xp) * 1.1);

        string descHistorial =
            $"### {tiene} {rank.Total.ToSpanish()} {umaPoints}\n\n- {rangoActual} {role.Mention}\n" +
            $"- {(esPropio ? "Empezaste" : "Empezó")} teniendo **{minXpValue.Xp.ToSpanish()} {umaPoints}** ({minXpValue.Date.Day}/{minXpValue.Date.Month}/{minXpValue.Date.Year})\n" +
            $"- En {days.ToSpanish()} dias {(esPropio ? "subiste" : "subió")} **{xpSubida.ToSpanish()} {umaPoints}**";

        if (nextRango != prevRango && nextRango != RangoXp.RangoAnterior(rank.Total))
            descHistorial += $"\n- El siguiente rango es **{((Enum)nextRango).GetDescription()}** llegando a **{nextRangeXp.ToSpanish()} {umaPoints}**";

        byte[] lineImage = await chartRenderer.RenderAsync(XpCharts.History([.. resultado.Select(x => (x.Xp, x.Date))], prevRangeXp, maxXpChart));
        const string lineFile = "xpcharthistory.png";

        embeds.Add("Historial", new DiscordInteractivity.TabContent(
            new DiscordEmbedBuilder()
                .WithTitle($"Experiencia de {member.DisplayName}")
                .WithDescription(descHistorial)
                .WithThumbnail(member.AvatarUrlPreferido())
                .WithImageUrl($"attachment://{lineFile}")
                .Build(),
            lineImage,
            lineFile));
        #endregion

        await DiscordInteractivity.SwitchTabsAsync(ctx, embeds);
    }
}
