namespace AnilistConEnie.Application.Helpers;

public static class CitaMensaje
{
    private const string Spoiler = "||";

    /// <summary>Arma la cita de Discord (<c>&gt; </c> en cada línea), sin líneas vacías y recortada a <paramref name="largoMaximo"/>.</summary>
    public static string Formatear(string contenido, int largoMaximo)
    {
        string[] lineas = Recortar(contenido.Trim(), largoMaximo)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return string.Join('\n', lineas.Select(linea => $"> {linea}"));
    }

    /// <summary>Corta entre palabras, para no partir emotes ni links.</summary>
    public static string Recortar(string texto, int largo)
    {
        if (texto.Length <= largo) return texto;

        string corte = texto[..(largo - 1)];
        int espacio = corte.LastIndexOfAny([' ', '\n']);
        if (espacio > 0)
            corte = corte[..espacio].TrimEnd();
        else if (char.IsHighSurrogate(corte[^1]))
            corte = corte[..^1];

        // Un spoiler que queda sin cerrar se mostraría destapado.
        bool spoilerAbierto = (corte.Split(Spoiler).Length - 1) % 2 != 0;
        return $"{corte}…{(spoilerAbierto ? Spoiler : string.Empty)}";
    }
}
