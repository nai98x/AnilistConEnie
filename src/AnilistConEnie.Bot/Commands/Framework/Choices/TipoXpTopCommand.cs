using System.ComponentModel;

namespace AnilistConEnie.Bot.Commands.Framework.Choices;

public enum TipoXpTopCommand
{
    [Description("Total")]
    Total,
    [Description("Mensajes")]
    Mensajes,
    [Description("Intercambios")]
    Intercambios,
    [Description("Eventos y actividades")]
    Eventos,
    [Description("Challenges")]
    Challenges,
    [Description("Extra por Boosting")]
    Booster,
    [Description("Otros")]
    Otros
}
