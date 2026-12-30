using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class StringHelperTests
{
    [Fact]
    public void CreateString_GivenLength_ReturnsAllowedChars()
    {
        const string permitidos = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz0123456789";

        string result = StringHelper.CreateString(50);

        Assert.Equal(50, result.Length);
        Assert.All(result, c => Assert.Contains(c, permitidos));
        Assert.DoesNotContain('l', result); // la 'l' minúscula está excluida del alfabeto
    }

    [Fact]
    public void CreateString_ZeroLength_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, StringHelper.CreateString(0));
    }

    [Fact]
    public void NormalizarField_LongText_TruncatesTo1024()
    {
        string s = new('x', 2000);

        string result = StringHelper.NormalizarField(s);

        Assert.EndsWith(" ...", result);
        Assert.Equal(1024, result.Length);
    }

    [Fact]
    public void NormalizarBoton_LongText_TruncatesTo80WithEllipsis()
    {
        string s = new('z', 100);

        string result = StringHelper.NormalizarBoton(s);

        Assert.Equal(80, result.Length); // 76 + " ..."
        Assert.EndsWith(" ...", result);
    }

    [Fact]
    public void NormalizarBoton_TextUpTo80_Unchanged()
    {
        string s = new('z', 80);
        Assert.Equal(s, StringHelper.NormalizarBoton(s));
    }

    [Theory]
    [InlineData("hola", 4, "hola")]
    [InlineData("holas", 4, "hol…")]
    [InlineData("", 4, "")]
    public void Recortar_TextOverLimit_CutsWithEllipsis(string texto, int largo, string esperado)
    {
        Assert.Equal(esperado, StringHelper.Recortar(texto, largo));
    }
}
