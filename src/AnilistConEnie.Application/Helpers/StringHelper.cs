namespace AnilistConEnie.Application.Helpers;

public static class StringHelper
{
    private const string AllowedChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz0123456789";

    public static string CreateString(int length)
    {
        char[] chars = new char[length];
        for (int i = 0; i < length; i++)
            chars[i] = AllowedChars[Random.Shared.Next(AllowedChars.Length)];
        return new string(chars);
    }

    public static string NormalizarField(string s)
    {
        if (s.Length <= 1024) return s;
        
        string aux = s.Remove(1024);
        int index = aux.LastIndexOf('[');
        if (index != -1)
            return aux.Remove(aux.LastIndexOf('[')) + "...";
        else
            return aux.Remove(aux.Length - 4) + " ...";
    }
    
    public static string NormalizarBoton(string s)
    {
        if (s.Length > 80)
        {
            return s.Remove(76) + " ...";
        }
        return s;
    }
    
    public static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : $"{texto[..(largo - 1)]}…";
}
