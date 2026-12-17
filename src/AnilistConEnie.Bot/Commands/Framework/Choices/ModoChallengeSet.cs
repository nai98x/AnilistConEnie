using System.ComponentModel;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;

namespace AnilistConEnie.Bot.Commands.Framework.Choices;

public enum ModoChallengeSet
{
    [ChoiceDisplayName("Crear nuevo")] [Description("Crear nuevo")]
    Crear,
    [ChoiceDisplayName("Editar")] [Description("Editar")]
    Editar
}
