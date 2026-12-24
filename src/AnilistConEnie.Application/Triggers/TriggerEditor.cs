using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Triggers;

/// <summary>
/// Reglas del editor de triggers: carga de datos y validación del borrador.
/// </summary>
public static class TriggerEditor
{
    // Límites de Discord para el contenido de un mensaje y la URL de un embed.
    public const int MaxTexto = 2000;
    public const int MaxImageUrl = 2048;

    public static TriggerBorrador Desde(Trigger trigger) => new()
    {
        Nombre = trigger.Nombre,
        Tipo = (TipoTrigger)trigger.Tipo,
        Texto = trigger.Texto,
        ImageUrl = trigger.ImageUrl
    };

    /// <summary>
    /// Aplica los datos ingresados. El nombre va en minúsculas porque se compara contra el mensaje en minúsculas.
    /// </summary>
    public static TriggerBorrador ConDatos(TriggerBorrador borrador, string nombre, string texto, string imageUrl) => borrador with
    {
        Nombre = nombre.Trim().ToLower(),
        Texto = texto.Trim(),
        ImageUrl = imageUrl.Trim()
    };

    /// <summary>
    /// Problemas que impiden guardar. <paramref name="nombreOriginal"/> es el nombre del trigger que se está
    /// modificando, o null si es nuevo.
    /// </summary>
    public static List<ProblemaTrigger> Validar(TriggerBorrador borrador, string? nombreOriginal, IEnumerable<string> nombresExistentes)
    {
        List<ProblemaTrigger> problemas = [];

        if (string.IsNullOrWhiteSpace(borrador.Nombre))
            problemas.Add(ProblemaTrigger.NombreVacio);
        else if (borrador.Nombre != nombreOriginal && nombresExistentes.Contains(borrador.Nombre))
            problemas.Add(ProblemaTrigger.NombreRepetido);

        if (borrador.Tipo is not { } tipo || !Enum.IsDefined(tipo))
            problemas.Add(ProblemaTrigger.SinTipo);

        bool sinTexto = string.IsNullOrWhiteSpace(borrador.Texto);
        bool sinImagen = string.IsNullOrWhiteSpace(borrador.ImageUrl);
        if (sinTexto && sinImagen)
            problemas.Add(ProblemaTrigger.SinContenido);

        if (borrador.Texto.Length > MaxTexto)
            problemas.Add(ProblemaTrigger.TextoLargo);

        if (!sinImagen && !ImagenValida(borrador.ImageUrl))
            problemas.Add(ProblemaTrigger.ImagenInvalida);

        return problemas;
    }

    public static bool ImagenValida(string imageUrl) => imageUrl.Length <= MaxImageUrl && UrlHelper.EsHttp(imageUrl);

    public static Trigger ATrigger(TriggerBorrador borrador) => new()
    {
        Nombre = borrador.Nombre,
        Texto = borrador.Texto,
        ImageUrl = borrador.ImageUrl,
        Tipo = (int)borrador.Tipo!.Value
    };
}
