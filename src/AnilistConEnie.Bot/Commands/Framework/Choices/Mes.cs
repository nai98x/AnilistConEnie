using System.ComponentModel;
using DSharpPlus.Commands.Processors.SlashCommands.ArgumentModifiers;

namespace AnilistConEnie.Bot.Commands.Framework.Choices;

public enum Mes
{
    [ChoiceDisplayName("Enero")] [Description("Enero")]
    Enero = 1,
    [ChoiceDisplayName("Febrero")] [Description("Febrero")]
    Febrero,
    [ChoiceDisplayName("Marzo")] [Description("Marzo")]
    Marzo,
    [ChoiceDisplayName("Abril")] [Description("Abril")]
    Abril,
    [ChoiceDisplayName("Mayo")] [Description("Mayo")]
    Mayo,
    [ChoiceDisplayName("Junio")] [Description("Junio")]
    Junio,
    [ChoiceDisplayName("Julio")] [Description("Julio")]
    Julio,
    [ChoiceDisplayName("Agosto")] [Description("Agosto")]
    Agosto,
    [ChoiceDisplayName("Septiembre")] [Description("Septiembre")]
    Septiembre,
    [ChoiceDisplayName("Octubre")] [Description("Octubre")]
    Octubre,
    [ChoiceDisplayName("Noviembre")] [Description("Noviembre")]
    Noviembre,
    [ChoiceDisplayName("Diciembre")] [Description("Diciembre")]
    Diciembre
}
