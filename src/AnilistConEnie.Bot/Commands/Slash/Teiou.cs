using System.ComponentModel;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Configuration;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Entities;
using DSharpPlus.Exceptions;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Services;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("teiou")]
[Description("Comandos para rango teiou")]
//[TestCommand]
public class Teiou(CooldownsSettings cooldownsSettings, RangoRoles rangoRoles, ITeiouCooldownRepository teiouCooldownRepository, DiscordBotService discordBotService)
{
    private const int MaxLargoNickname = 32;

    [Command("nickname")]
    [Description("Cambia el nickname de una persona")]
    public async Task Nickname(
        SlashCommandContext ctx,
        [Parameter("Usuario")] [Description("Usuario a cambiar el nickname")] DiscordUser user,
        [Parameter("Nickname")] [Description("Nuevo nickname")] string nickname)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await ctx.DeferResponseAsync(true);

        if (ctx.Member is null || !rangoRoles.RangoAPartirDe(ctx.Guild!, ctx.Member, RangoEnum.Teiou, false))
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Sin permiso")
                .WithDescription("Solo los miembros con el rango **Teiou** pueden usar este comando.")
                .WithColor(DiscordColor.Red)));
            return;
        }

        if (nickname.Length > MaxLargoNickname)
        {
            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"El nickname no puede superar los {MaxLargoNickname} caracteres.")));
            return;
        }

        DateTime? cooldown = await teiouCooldownRepository.Obtener(ctx.User.Id);

        if (cooldown is null || cooldown.Value <= DateTime.UtcNow)
        {
            DiscordMember member;
            try
            {
                member = await ctx.Guild!.GetMemberAsync(user.Id);
            }
            catch (NotFoundException)
            {
                await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"{user.Mention} no se encuentra en el servidor.")));
                return;
            }

            string oldNickname = member.Nickname ?? member.DisplayName;

            try
            {
                await member.ModifyAsync(x => x.Nickname = nickname);
            }
            catch (UnauthorizedException)
            {
                await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De(
                    $"No puedo cambiarle el nickname a {member.Mention}: es el dueño del servidor o tiene un rol igual o superior al mío.")));
                return;
            }

            await teiouCooldownRepository.Upsert(ctx.User.Id, DateTime.UtcNow.AddHours(cooldownsSettings.TeiouApodoHoras));

            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(new DiscordEmbedBuilder()
                .WithTitle("Nickname modificado")
                .WithDescription($"Se modificó el nickname de {oldNickname} a {member.Mention}")
                .WithColor(DiscordColor.Green)));
        }
        else
        {
            DateTimeOffset disponible = new(DateTime.SpecifyKind(cooldown.Value, DateTimeKind.Utc));

            await ctx.EditResponseAsync(new DiscordWebhookBuilder().AddEmbed(ErrorEmbed.De($"Podrás volver a usar el comando {Formatter.Timestamp(disponible, TimestampFormat.RelativeTime)}.")));
        }
    }
}
