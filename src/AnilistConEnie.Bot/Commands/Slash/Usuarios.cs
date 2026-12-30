using System.ComponentModel;
using System.Globalization;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Application.Membership;
using AnilistConEnie.Application.Xp;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Commands.Framework.Choices;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.ArgumentModifiers;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Services;

namespace AnilistConEnie.Bot.Commands.Slash;

//[TestCommand]
[Command("usuarios")]
public class Usuarios(
    IUsuariosRepository usuariosRepository,
    IXpUsuariosRepository xpUsuariosRepository,
    FechaEntradaState fechaEntradaState,
    RangoRoles rangoRoles,
    RelojPais relojPais,
    BotConfiguration config,
    DiscordLogService logService,
    DiscordBotService discordBotService)
{
    [Command("birthdays")]
    [Description("Muestra los cumpleaños de los usuarios")]
    public async Task Birthdays(
        SlashCommandContext ctx,
        [Parameter("Filtro")] [Description("Si quieres ver los cumpleaños del mes o todos los registrados")] FiltroCumple filtro = FiltroCumple.SoloDelMes)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        bool month = filtro == FiltroCumple.SoloDelMes;
        DateTime hoy = RelojServidor.Hoy;

        DiscordGuild guild = ctx.Guild!;
        CultureInfo es = CultureInfo.CreateSpecificCulture("es");

        List<Usuario> cumples = await usuariosRepository.GetCumples();
        List<UserCumple> lista = CumpleCalculator.Proximos(cumples, RelojServidor.Ahora, month);

        List<(UserCumple Cumple, DiscordMember Miembro)> proximos = lista
            .OrderBy(x => x.Proximo)
            .Select(x => (Cumple: x, Miembro: guild.Members.GetValueOrDefault((ulong)x.Id)))
            .Where(x => x.Miembro is not null)
            .Select(x => (x.Cumple, x.Miembro!))
            .ToList();

        string header = "# Cumpleaños\n";

        List<string> festejanHoy = [];
        foreach (Usuario u in cumples)
        {
            DiscordMember? miembro = guild.Members.GetValueOrDefault((ulong)u.UserId);
            if (miembro is null) continue;
            if (CumpleCalculator.EsDelDia(u, await relojPais.HoyDe(guild, miembro)))
                festejanHoy.Add(miembro.DisplayName);
        }

        if (festejanHoy.Count > 0)
        {
            header += "**Cumplen años hoy:**\n" +
                      string.Join("\n", festejanHoy.Select(nombre => $"- **{nombre}**")) + "\n\n";
        }

        header += month ? "**Cumplen años en el próximo mes:**" : "**Cumplen años próximamente:**";

        if (proximos.Count == 0)
            header += month
                ? "\n-# (No hay ningún usuario registrado que cumpla años este mes)"
                : "\n-# (No hay ningún usuario con cumpleaños registrado)";

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            proximos,
            porPagina: 8,
            header: header,
            renderItem: x =>
            {
                string dia = x.Cumple.Proximo.ToString("dddd", es);
                string mes = x.Cumple.Proximo.ToString("MMMM", es);
                return new DiscordSectionComponent(
                    text: $"### {x.Miembro.DisplayName}\n" +
                          $"Cumple el {dia} {x.Cumple.Proximo.Day} de {mes} · {CumpleCalculator.TextoFaltante(x.Cumple.Proximo, hoy)}" +
                          (rangoRoles.EsInactivo(x.Miembro) ? $"\n{RangoRoles.LeyendaInactivo}" : ""),
                    accessory: new DiscordThumbnailComponent(x.Miembro.AvatarUrlPreferido()));
            },
            separarItems: true);
    }

    [Command("color")]
    [Description("Elige el color de tu usuario entre los que desbloqueó tu rango")]
    public async Task Color(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        DiscordGuild guild = ctx.Guild!;
        List<BotConfiguration.ColorRangoConfiguration> disponibles = config.Roles.ColoresRango
            .Where(x => rangoRoles.RangoAPartirDe(guild, ctx.Member!, Enum.Parse<RangoEnum>(x.Rango), false))
            .ToList();

        DiscordWebhookBuilder builder = new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Colores disponibles",
            Description = $"Tienes {disponibles.Count} colores desbloqueados por tu rango. Elige uno de las listas de abajo; reemplaza al que tengas puesto.",
            Color = DiscordColor.Blurple
        });

        foreach (DiscordSelectComponent select in ColoresRangoMenu.Selects(disponibles, "colores-usuario-"))
            builder.AddActionRowComponent(select);

        await ctx.EditResponseAsync(builder);
    }

    [Command("set_birthday")]
    [Description("Agrega o modifica tu cumpleaños")]
    public async Task SetBirthday(
        SlashCommandContext ctx,
        [Parameter("Dia")] [Description("Día de tu cumpleaños")] [MinMaxValue(1, 31)] int day,
        [Parameter("Mes")] [Description("Mes de tu cumpleaños")] Mes mes)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        int month = (int)mes;
        string fecha = $"{day} de {((Enum)mes).GetDescription().ToLowerInvariant()}";

        if (!CumpleCalculator.EsFechaValida(day, month))
        {
            await ctx.ResponderErrorAsync($"El `{fecha}` no existe. Elige un día que tenga ese mes.");
            return;
        }

        BotConfiguration.PaisTimezoneConfiguration? userTimezone =
            config.PaisTimezones.FirstOrDefault(x => ctx.Member!.Roles.Any(y => y.Id == x.RoleId));

        if (userTimezone is null)
        {
            await ctx.ResponderErrorAsync("Debes tener asignado un rol de país antes de registrar tu cumpleaños.");
            return;
        }

        await ctx.DeferResponseAsync(true);

        await usuariosRepository.SetCumple(ctx.Member!.Id, (short)day, (short)month);

        DiscordWebhookBuilder builder = new();
        builder.AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Cumpleaños registrado con éxito",
            Description = $"Tu cumpleaños quedó registrado el **{fecha}**.",
            Color = DiscordColor.Green
        });

        UserXp rango = await xpUsuariosRepository.Obtener(ctx.Member.Id) ?? new UserXp();
        long xpRangoNecesario = RangoXp.XpRequerida(RangoEnum.Casual);
        if (rango.Total < xpRangoNecesario)
        {
            builder.AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Advertencia",
                Description = $"El aviso de cumpleaños no saldrá hasta llegar a rango {((Enum)RangoEnum.Casual).GetDescription()} ({xpRangoNecesario.ToSpanish()} de xp)",
                Color = DiscordColor.Yellow
            });
        }

        await ctx.EditResponseAsync(builder);
    }

    [Command("delete_birthday")]
    [Description("Elimina tu cumpleaños")]
    public async Task DeleteBirthday(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        await usuariosRepository.BorrarCumple(ctx.Member!.Id);

        await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder
        {
            Title = "Cumpleaños eliminado",
            Description = "Tu cumpleaños ha sido eliminado del servidor",
            Color = DiscordColor.Green
        }));

        try
        {
            DiscordRole bdayRole = ctx.Guild!.Roles[config.Roles.Cumple];
            if (ctx.Member.Roles.Contains(bdayRole))
                await ctx.Member.RevokeRoleAsync(bdayRole);
        }
        catch (Exception ex) { await logService.LogException(ctx.Guild!, ex, "DeleteBirthday - revocar rol cumpleaños"); }
    }

    [Command("fundadores")]
    [Description("Visualiza los fundadores del servidor")]
    public async Task Fundadores(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync();

        DiscordGuild guild = ctx.Guild!;
        DateTimeOffset guildCreation = RelojServidor.EnHoraLocal(guild.CreationTimestamp.UtcDateTime);
        DiscordRole noVerificadoRole = guild.Roles[config.Roles.NoVinculado];

        List<DiscordMember> miembrosFundadores = guild.Members.Values
            .Where(x => FundadorCalculator.EsFundador(fechaEntradaState.GetFechaEntrada(x.Id, x.JoinedAt), guildCreation) && !x.Roles.Contains(noVerificadoRole) && !x.IsBot)
            .OrderBy(x => fechaEntradaState.GetFechaEntrada(x.Id, x.JoinedAt))
            .ToList();

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);
        Dictionary<ulong, UserXp> xpPorUsuario = await xpUsuariosRepository.ObtenerXpPorUsuario();

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            miembrosFundadores,
            porPagina: 8,
            header: "# Miembros fundadores del servidor\n" +
                    "Personas que entraron al server en sus primeras 24 horas.",
            renderItem: miembro =>
            {
                DateTimeOffset entrada = fechaEntradaState.GetFechaEntrada(miembro.Id, miembro.JoinedAt);
                long xp = xpPorUsuario.TryGetValue(miembro.Id, out UserXp? xpMiembro) ? xpMiembro.Total : 0;
                DiscordRole rango = rangoRoles.GetRoleByXp(guild, xp);
                return new DiscordSectionComponent(
                    text: $"### {miembro.DisplayName}\n" +
                          $"Entró el {Formatter.Timestamp(entrada, TimestampFormat.LongDateTime)}\n" +
                          $"{xp.ToSpanish()} {umaPoints} - {rango.Mention}" +
                          (rangoRoles.EsInactivo(miembro) ? $"\n{RangoRoles.LeyendaInactivo}" : ""),
                    accessory: new DiscordThumbnailComponent(miembro.AvatarUrlPreferido()));
            },
            separarItems: true);
    }

    [Command("pais")]
    [Description("Muestra los usuarios que tienen el rol de un país")]
    public async Task Pais(
        SlashCommandContext ctx,
        [Parameter("Pais")] [Description("País a consultar")] [SlashAutoCompleteProvider<PaisesAutoCompleteProvider>] string pais)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        DiscordGuild guild = ctx.Guild!;
        DiscordRole? rolPais = ulong.TryParse(pais, out ulong roleId) && config.PaisTimezones.Any(x => x.RoleId == roleId)
            ? guild.Roles.GetValueOrDefault(roleId)
            : null;

        if (rolPais is null)
        {
            await ctx.ResponderErrorAsync("Debes elegir un país de la lista.");
            return;
        }

        await ctx.DeferResponseAsync();

        List<DiscordMember> miembros = guild.Members.Values
            .Where(x => !x.IsBot && x.Roles.Any(y => y.Id == rolPais.Id))
            .OrderBy(rangoRoles.EsInactivo)
            .ThenBy(x => x.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        DiscordEmoji umaPoints = await DiscordEmojiHelper.GetApplicationEmojiAsync(ctx.Client, config.Emotes.Bot.UmaPoints);
        Dictionary<ulong, UserXp> xpPorUsuario = await xpUsuariosRepository.ObtenerXpPorUsuario();

        string header = $"# Usuarios de {rolPais.Name}\n" +
                        (miembros.Count == 0
                            ? "-# (No hay ningún usuario con este país)"
                            : $"{miembros.Count} {(miembros.Count == 1 ? "usuario" : "usuarios")} con el rol {rolPais.Mention}");

        await DiscordInteractivity.PaginarContainerV2Async(
            ctx,
            miembros,
            porPagina: 8,
            header: header,
            renderItem: miembro =>
            {
                long xp = xpPorUsuario.TryGetValue(miembro.Id, out UserXp? xpMiembro) ? xpMiembro.Total : 0;
                DiscordRole rango = rangoRoles.GetRoleByXp(guild, xp);
                return new DiscordSectionComponent(
                    text: $"### {miembro.DisplayName}\n" +
                          $"{miembro.Mention}\n" +
                          $"{xp.ToSpanish()} {umaPoints} - {rango.Mention}" +
                          (rangoRoles.EsInactivo(miembro) ? $"\n{RangoRoles.LeyendaInactivo}" : ""),
                    accessory: new DiscordThumbnailComponent(miembro.AvatarUrlPreferido()));
            },
            separarItems: true);
    }
}
