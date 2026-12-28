using AnilistConEnie.Application.Aniversario;

namespace AnilistConEnie.Application.Tests.Aniversario;

public class HuellaAniversarioTests
{
    private static readonly string Base = HuellaAniversario.Calcular("Luz", "Luna", "luna", "https://cdn.example/a.png", false);

    [Fact]
    public void Calcular_SameData_ReturnsSameValue()
    {
        Assert.Equal(Base, HuellaAniversario.Calcular("Luz", "Luna", "luna", "https://cdn.example/a.png", false));
    }

    [Theory]
    [InlineData("Otra", "Luna", "luna", "https://cdn.example/a.png", false)]
    [InlineData(null, "Luna", "luna", "https://cdn.example/a.png", false)]
    [InlineData("Luz", "Otra", "luna", "https://cdn.example/a.png", false)]
    [InlineData("Luz", "Luna", "otra", "https://cdn.example/a.png", false)]
    [InlineData("Luz", "Luna", "luna", "https://cdn.example/b.png", false)]
    [InlineData("Luz", "Luna", "luna", "https://cdn.example/a.png", true)]
    public void Calcular_AnyFieldChanged_ReturnsDifferentValue(string? apodo, string? nombreGlobal, string username, string avatarUrl, bool esAdmin)
    {
        Assert.NotEqual(Base, HuellaAniversario.Calcular(apodo, nombreGlobal, username, avatarUrl, esAdmin));
    }

    [Fact]
    public void Calcular_ValueMovedBetweenFields_ReturnsDifferentValue()
    {
        Assert.NotEqual(
            HuellaAniversario.Calcular("Luz", null, "luna", "a", false),
            HuellaAniversario.Calcular(null, "Luz", "luna", "a", false));
    }
}
