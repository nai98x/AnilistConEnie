using AnilistConEnie.Application.Triggers;
using AnilistConEnie.Domain.Entities;
using AnilistConEnie.Domain.Enum;

namespace AnilistConEnie.Application.Tests.Triggers;

public class TriggerEditorTests
{
    private static readonly TriggerBorrador Valido = new()
    {
        Nombre = "hola",
        Tipo = TipoTrigger.LIBRE,
        Texto = "buenas",
        ImageUrl = "https://img.com/a.png"
    };

    [Fact]
    public void Desde_Trigger_CopiesAllData()
    {
        Trigger trigger = new() { Nombre = "hola", Tipo = (int)TipoTrigger.LIBRE, Texto = "buenas", ImageUrl = "https://img.com/a.png" };

        Assert.Equal(Valido, TriggerEditor.Desde(trigger));
    }

    [Fact]
    public void ConDatos_RawInput_LowercasesNameTrimsAndKeepsTipo()
    {
        TriggerBorrador resultado = TriggerEditor.ConDatos(Valido, " CHAU ", " Nos Vemos ", " https://img.com/B.png ");

        Assert.Equal(new TriggerBorrador { Nombre = "chau", Tipo = TipoTrigger.LIBRE, Texto = "Nos Vemos", ImageUrl = "https://img.com/B.png" }, resultado);
    }

    [Fact]
    public void Validar_ValidDraft_NoProblems()
    {
        Assert.Empty(TriggerEditor.Validar(Valido, null, ["chau"]));
    }

    [Fact]
    public void Validar_EmptyDraft_ReportsMissingData()
    {
        Assert.Equal(
            [ProblemaTrigger.NombreVacio, ProblemaTrigger.SinTipo, ProblemaTrigger.SinContenido],
            TriggerEditor.Validar(new TriggerBorrador(), null, []));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("chau", true)]
    [InlineData("hola", false)]
    public void Validar_ExistingName_RepeatedUnlessItIsTheOriginal(string? nombreOriginal, bool repetido)
    {
        List<ProblemaTrigger> problemas = TriggerEditor.Validar(Valido, nombreOriginal, ["hola", "chau"]);

        Assert.Equal(repetido, problemas.Contains(ProblemaTrigger.NombreRepetido));
    }

    [Fact]
    public void Validar_OnlyTextOrOnlyImage_NoProblems()
    {
        Assert.Empty(TriggerEditor.Validar(Valido with { ImageUrl = "" }, null, []));
        Assert.Empty(TriggerEditor.Validar(Valido with { Texto = "" }, null, []));
    }

    [Fact]
    public void Validar_TextOverLimit_ReportsTextoLargo()
    {
        Assert.Empty(TriggerEditor.Validar(Valido with { Texto = new string('a', TriggerEditor.MaxTexto) }, null, []));
        Assert.Equal([ProblemaTrigger.TextoLargo],
            TriggerEditor.Validar(Valido with { Texto = new string('a', TriggerEditor.MaxTexto + 1) }, null, []));
    }

    [Fact]
    public void Validar_InvalidImageUrl_ReportsImagenInvalida()
    {
        Assert.Equal([ProblemaTrigger.ImagenInvalida], TriggerEditor.Validar(Valido with { ImageUrl = "no es url" }, null, []));
    }

    [Fact]
    public void Validar_UndefinedTipo_ReportsSinTipo()
    {
        Assert.Equal([ProblemaTrigger.SinTipo], TriggerEditor.Validar(Valido with { Tipo = (TipoTrigger)999 }, null, []));
    }

    [Fact]
    public void ImagenValida_UrlOverLimit_ReturnsFalse()
    {
        Assert.False(TriggerEditor.ImagenValida("https://img.com/" + new string('a', TriggerEditor.MaxImageUrl)));
    }

    [Fact]
    public void ATrigger_ValidDraft_CopiesAllData()
    {
        Trigger trigger = TriggerEditor.ATrigger(Valido);

        Assert.Equal("hola", trigger.Nombre);
        Assert.Equal((int)TipoTrigger.LIBRE, trigger.Tipo);
        Assert.Equal("buenas", trigger.Texto);
        Assert.Equal("https://img.com/a.png", trigger.ImageUrl);
    }
}
