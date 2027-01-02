using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Triggers;

public static class TriggerMatcher
{
    /// <summary>
    /// Triggers que dispara el mensaje, salvo los que estén contenidos en alguno de los nombres de su autor.
    /// </summary>
    public static List<Trigger> Aplicables(string mensaje, IEnumerable<string?> nombresAutor, IReadOnlyDictionary<string, Trigger> triggers)
    {
        string lower = mensaje.ToLower();
        List<string> nombres = nombresAutor.OfType<string>().Select(x => x.ToLower()).ToList();
        return triggers
            .Where(x => Coincide(lower, x.Key, (TipoTrigger)x.Value.Tipo) && !nombres.Any(nombre => nombre.Contains(x.Key)))
            .Select(x => x.Value)
            .ToList();
    }

    public static bool Coincide(string mensaje, string clave, TipoTrigger tipo) => tipo switch
    {
        TipoTrigger.TEXTO_EXACTO => mensaje == clave,
        TipoTrigger.TERMINA_EN => mensaje.EndsWith(clave),
        TipoTrigger.EMPIEZA_CON => mensaje.StartsWith(clave),
        TipoTrigger.LIBRE => mensaje.Contains(clave),
        _ => false
    };
}
