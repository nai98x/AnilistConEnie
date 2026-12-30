using System.Globalization;
using AnilistConEnie.Application.Anilist;
using AnilistConEnie.Application.Helpers;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Challenges;

public sealed record ResultadoAgregarBadges(ChallengeBorrador Borrador, int Agregadas, int Invalidas, int Excedidas);

public enum ResultadoReemplazoBadge { Reemplazado, ImagenInvalida, IndiceInvalido }

/// <summary>
/// Reglas del editor de challenges: validación del borrador, transiciones de estado y edición de sus badges.
/// </summary>
public static class ChallengeEditor
{
    private const int HoraUtcVencimiento = 5;

    public static ChallengeBorrador Desde(Challenge challenge, IEnumerable<ChallengeBadge> badges) => new()
    {
        Id = challenge.Id,
        Nombre = challenge.Nombre,
        Link = challenge.Link,
        Disponible = challenge.Disponible,
        Vencimiento = challenge.Vencimiento,
        MaxCompletados = challenge.MaxCompletados,
        CategoriaId = challenge.CategoriaId,
        Badges = [.. badges.Select(b => new BadgeBorrador(b.Id, b.Url))]
    };

    /// <summary>
    /// Orden para elegir qué challenge editar: primero los disponibles (los que vencen antes primero, los sin
    /// límite al final) y después los no disponibles, cada grupo desempatado por nombre.
    /// </summary>
    public static List<Challenge> OrdenParaElegir(IEnumerable<Challenge> challenges) =>
        [.. challenges
            .OrderBy(c => !c.Disponible)
            .ThenBy(c => c.Disponible ? c.Vencimiento ?? DateTime.MaxValue : DateTime.MaxValue)
            .ThenBy(c => c.Nombre, StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Los challenges para elegir cuál editar, agrupados por categoría y en el orden de <see cref="OrdenParaElegir"/>.
    /// Una categoría con más de <paramref name="maximo"/> se parte en varios grupos numerados.
    /// </summary>
    public static List<GrupoCategoria> GruposParaElegir(
        IEnumerable<Challenge> challenges, IEnumerable<ChallengeCategoria> categorias, int maximo)
    {
        List<GrupoCategoria> grupos = [];
        foreach (GrupoCategoria grupo in ChallengeListado.PorCategoria(challenges, categorias))
        {
            List<Challenge[]> partes = [.. OrdenParaElegir(grupo.Challenges).Chunk(maximo)];
            grupos.AddRange(partes.Select((parte, i) => new GrupoCategoria(
                partes.Count == 1 ? grupo.Categoria : $"{grupo.Categoria} {i + 1}/{partes.Count}", [.. parte])));
        }
        return grupos;
    }

    /// <summary>
    /// Problemas del borrador. <paramref name="maxCompletadosDeUnUsuario"/> es la mayor cantidad de veces que
    /// un mismo usuario ya completó el challenge (0 si es nuevo o nadie lo completó).
    /// </summary>
    public static List<ProblemaChallenge> Validar(
        ChallengeBorrador borrador, IEnumerable<Challenge> existentes, IEnumerable<ChallengeCategoria> categorias,
        int maxCompletadosDeUnUsuario, DateTime hoy)
    {
        List<ProblemaChallenge> problemas = [];

        string nombre = borrador.Nombre.Trim();
        if (nombre.Length == 0)
            problemas.Add(ProblemaChallenge.NombreVacio);
        else if (existentes.Any(c => c.Id != borrador.Id && string.Equals(c.Nombre.Trim(), nombre, StringComparison.OrdinalIgnoreCase)))
            problemas.Add(ProblemaChallenge.NombreRepetido);

        if (!UrlHelper.EsHttp(borrador.Link))
            problemas.Add(ProblemaChallenge.LinkInvalido);
        else if (!AnilistActivityUrl.TryGetActivityId(borrador.Link, out _))
            problemas.Add(ProblemaChallenge.LinkNoEsActividad);

        if (borrador.Badges.Count == 0)
            problemas.Add(ProblemaChallenge.SinBadges);

        if (borrador.CategoriaId is not { } categoriaId || !categorias.Any(c => c.Id == categoriaId))
            problemas.Add(ProblemaChallenge.SinCategoria);

        if (ChallengePolicy.EstaVencido(new Challenge { Disponible = borrador.Disponible, Vencimiento = borrador.Vencimiento }, hoy))
            problemas.Add(ProblemaChallenge.VencimientoPasado);

        if (borrador.MaxCompletados < maxCompletadosDeUnUsuario)
            problemas.Add(ProblemaChallenge.VecesMenorQueCompletados);

        return problemas;
    }

    public static bool EsBloqueante(ProblemaChallenge problema) => problema is
        ProblemaChallenge.NombreVacio or ProblemaChallenge.NombreRepetido or ProblemaChallenge.LinkInvalido or ProblemaChallenge.SinBadges
        or ProblemaChallenge.SinCategoria;

    public static bool PuedeGuardarse(IEnumerable<ProblemaChallenge> problemas) => !problemas.Any(EsBloqueante);

    /// <summary>
    /// Qué hace el botón de estado, o null si no corresponde: un challenge sin vencimiento está siempre
    /// disponible. Reabrir un challenge cuya fecha ya pasó exige una fecha nueva (o quitar
    /// el límite): si no, la tarea diaria lo volvería a cerrar.
    /// </summary>
    public static AccionEstadoChallenge? AccionEstado(ChallengeBorrador borrador, DateTime hoy)
    {
        if (borrador.Disponible)
            return borrador.Vencimiento is null ? null : AccionEstadoChallenge.DarPorVencido;

        bool quedariaVencido = ChallengePolicy.EstaVencido(new Challenge { Disponible = true, Vencimiento = borrador.Vencimiento }, hoy);
        return quedariaVencido ? AccionEstadoChallenge.ReabrirConFechaNueva : AccionEstadoChallenge.Reabrir;
    }

    /// <summary>
    /// Cambia la fecha de vencimiento. Quitarla deja disponible al challenge, aunque estuviera cerrado.
    /// </summary>
    public static ChallengeBorrador CambiarVencimiento(ChallengeBorrador borrador, DateTime? vencimiento) =>
        borrador with { Vencimiento = vencimiento, Disponible = borrador.Disponible || vencimiento is null };

    /// <summary>
    /// Formatos de imagen que se aceptan para un badge.
    /// </summary>
    public static bool EsFormatoPermitido(string? contentType) => contentType is "image/png" or "image/jpeg" or "image/gif" or "image/webp";

    /// <summary>
    /// Agrega las imágenes al final, en orden: ignora las de un formato no permitido, las que pesen más que
    /// <paramref name="maxTamano"/> bytes y las que superen el máximo de badges.
    /// </summary>
    public static ResultadoAgregarBadges AgregarBadges(ChallengeBorrador borrador, IEnumerable<ImagenAdjunta> imagenes, int maximo, long maxTamano)
    {
        List<BadgeBorrador> badges = [.. borrador.Badges];
        int agregadas = 0, invalidas = 0, excedidas = 0;

        foreach (ImagenAdjunta imagen in imagenes)
        {
            if (!EsValida(imagen, maxTamano)) invalidas++;
            else if (badges.Count >= maximo) excedidas++;
            else
            {
                badges.Add(new BadgeBorrador(null, null, imagen.Url));
                agregadas++;
            }
        }

        return new ResultadoAgregarBadges(borrador with { Badges = badges }, agregadas, invalidas, excedidas);
    }

    public static ChallengeBorrador QuitarBadge(ChallengeBorrador borrador, int indice) =>
        indice < 0 || indice >= borrador.Badges.Count
            ? borrador
            : borrador with { Badges = [.. borrador.Badges.Where((_, i) => i != indice)] };

    /// <summary>
    /// Cambia la imagen del badge en <paramref name="indice"/> conservando su identidad y su link: los usuarios
    /// que ya lo obtuvieron lo siguen teniendo.
    /// </summary>
    public static (ChallengeBorrador Borrador, ResultadoReemplazoBadge Resultado) ReemplazarBadge(
        ChallengeBorrador borrador, int indice, ImagenAdjunta? imagen, long maxTamano)
    {
        if (indice < 0 || indice >= borrador.Badges.Count) return (borrador, ResultadoReemplazoBadge.IndiceInvalido);
        if (imagen is null || !EsValida(imagen, maxTamano)) return (borrador, ResultadoReemplazoBadge.ImagenInvalida);

        List<BadgeBorrador> badges = [.. borrador.Badges];
        badges[indice] = badges[indice] with { ImagenNueva = imagen.Url };
        return (borrador with { Badges = badges }, ResultadoReemplazoBadge.Reemplazado);
    }

    private static bool EsValida(ImagenAdjunta imagen, long maxTamano) =>
        UrlHelper.EsHttp(imagen.Url) && EsFormatoPermitido(imagen.ContentType) && imagen.Tamano <= maxTamano;

    public static bool HayCambios(ChallengeBorrador original, ChallengeBorrador actual) =>
        original.Nombre != actual.Nombre
        || original.Link != actual.Link
        || original.Disponible != actual.Disponible
        || original.Vencimiento != actual.Vencimiento
        || original.MaxCompletados != actual.MaxCompletados
        || original.CategoriaId != actual.CategoriaId
        || !original.Badges.SequenceEqual(actual.Badges);

    /// <summary>
    /// Fecha de vencimiento a partir de dd/MM/yyyy (d/M/yyyy también vale). Vacío significa sin límite.
    /// </summary>
    public static bool TryParsearVencimiento(string? texto, out DateTime? vencimiento)
    {
        vencimiento = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;

        if (!DateTime.TryParseExact(texto.Trim(), ["dd/MM/yyyy", "d/M/yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fecha))
            return false;

        vencimiento = new DateTime(fecha.Year, fecha.Month, fecha.Day, HoraUtcVencimiento, 0, 0, DateTimeKind.Utc);
        return true;
    }

    public static bool TryParsearVeces(string? texto, out int veces) =>
        int.TryParse(texto?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out veces) && veces >= 1;
}
