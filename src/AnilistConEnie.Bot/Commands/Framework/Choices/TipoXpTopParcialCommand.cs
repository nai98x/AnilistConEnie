using System.ComponentModel;

namespace AnilistConEnie.Bot.Commands.Framework.Choices;

public enum TipoXpTopParcialCommand
{
    [Description("Anual")]
    Anual,
    [Description("Mensual")]
    Mensual,
    [Description("Semanal")]
    Semanal,
    [Description("Diario")]
    Diario
}
