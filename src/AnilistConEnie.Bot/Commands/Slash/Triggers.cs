using System.ComponentModel;
using AnilistConEnie.Application.Extensions;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Bot.Commands.Framework.Attributes;
using AnilistConEnie.Bot.Commands.Framework.AutoComplete;
using AnilistConEnie.Bot.Commands.Framework.Checks;
using AnilistConEnie.Bot.Helpers;
using AnilistConEnie.Bot.Services.State;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;
using AnilistConEnie.Domain.Interfaces.Repositories;
using DSharpPlus;
using DSharpPlus.Commands;
using DSharpPlus.Commands.ContextChecks;
using DSharpPlus.Commands.Processors.SlashCommands;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;
using DSharpPlus.Entities;
using AnilistConEnie.Bot.Extensions;
using AnilistConEnie.Bot.Services;

namespace AnilistConEnie.Bot.Commands.Slash;

[Command("trigger")]
[Description("Comandos para triggers")]
//[TestCommand]
public class Triggers(ITriggersRepository triggersRepository, TriggersState triggersState, DiscordBotService discordBotService, TriggerEditorPanel triggerEditorPanel)
{
    [Command("agregar")]
    [Description("Agrega un trigger (staff)")]
    [RequireKamiSama]
    public async Task Agregar(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await triggerEditorPanel.AgregarAsync(ctx);
    }

    [Command("modificar")]
    [Description("Modifica un trigger existente (staff)")]
    [RequireKamiSama]
    public async Task Modificar(
        SlashCommandContext ctx,
        [Parameter("Nombre")] [Description("Trigger a modificar; si lo omites, lo eliges de una lista")] [SlashAutoCompleteProvider<TriggersAutoCompleteProvider>] string? nombre = null)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        await triggerEditorPanel.ModificarAsync(ctx, nombre);
    }

    [Command("eliminar")]
    [Description("Desactiva un trigger (staff)")]
    [RequireKamiSama]
    public async Task Eliminar(
        SlashCommandContext ctx,
        [Parameter("Nombre")] [Description("Trigger a desactivar")] [SlashAutoCompleteProvider<TriggersAutoCompleteProvider>] string nombre)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        bool exito = await triggersRepository.Delete(nombre.ToLower());

        if (exito)
        {
            triggersState.RemoveTriggerFromActiveList(nombre.ToLower());

            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Trigger eliminado",
                Description = $"Trigger {Formatter.InlineCode(nombre)} fue eliminado correctamente.",
                Color = DiscordColor.Green
            }));
        }
        else
        {
            await ctx.ResponderErrorAsync($"Trigger {Formatter.InlineCode(nombre)} no pudo desactivarse.");
        }
    }

    [Command("lista")]
    [Description("Ve los triggers")]
    public async Task Lista(SlashCommandContext ctx)
    {
        if (!await ctx.BotInicializadoAsync(discordBotService)) return;

        IReadOnlyDictionary<string, Trigger> activeTriggers = triggersState.GetActiveTriggers();

        if (activeTriggers.Count == 0)
        {
            await ctx.RespondAsync(new DiscordMessageBuilder().AddEmbed(new DiscordEmbedBuilder
            {
                Title = "Sin registros",
                Description = "No hay ningun trigger registrado!",
                Color = DiscordColor.Red
            }));
            return;
        }

        await ctx.DeferResponseAsync();

        await DiscordInteractivity.SwitchTabsPaginadoAsync(ctx,
        [
            .. activeTriggers
                .GroupBy(x => x.Value.Tipo)
                .OrderBy(x => x.Key)
                .Select(tipo =>
                {
                    string nombreTipo = ((TipoTrigger)tipo.Key).GetDescription();
                    string lineas = string.Join('\n', tipo
                        .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(x => $"- {Formatter.InlineCode(StringHelper.Recortar(x.Key.ReplaceLineEndings(" "), MaxLargoListado))}"));
                    DiscordEmbedBuilder plantilla = new DiscordEmbedBuilder().WithTitle($"Triggers del server: {nombreTipo}").WithColor(DiscordColor.Green);

                    return ($"tipo-{tipo.Key}", $"{nombreTipo} ({tipo.Count()})", DiscordInteractivity.GenerarPaginasPorLineas(lineas, TriggersPorPagina, plantilla));
                })
        ]);
    }

    private const int TriggersPorPagina = 20;

    private const int MaxLargoListado = 100;
}
