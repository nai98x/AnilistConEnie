using AnilistConEnie.Application.Challenges;
using AnilistConEnie.Domain.Entities;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeEditorTests
{
    private static readonly DateTime Hoy = new(2026, 6, 25);

    private const string LinkActividad = "https://anilist.co/activity/123456";

    private static ChallengeBorrador Valido(long? id = null) => new()
    {
        Id = id,
        Nombre = "Challenge",
        Link = LinkActividad,
        CategoriaId = 1,
        Badges = [new BadgeBorrador(1, "https://img/a.png")]
    };

    private static readonly List<ChallengeCategoria> Categorias = [new() { Id = 1, Nombre = "Temáticos", Orden = 1 }];

    private static BadgeBorrador B(long? id, string? url, string? nueva = null) => new(id, url, nueva);

    private const long MaxTamano = 1000;

    private static ImagenAdjunta Imagen(string url, string? contentType = "image/png", long tamano = 10) => new(url, contentType, tamano);

    private static Challenge Existente(long id, string nombre) => new() { Id = id, Nombre = nombre, Link = LinkActividad };

    [Fact]
    public void Desde_Challenge_CopiesDataAndBadgeUrlsInOrder()
    {
        Challenge challenge = new() { Id = 7, Nombre = "c", Link = LinkActividad, Disponible = false, Vencimiento = Hoy, MaxCompletados = 3, CategoriaId = 4 };
        ChallengeBorrador borrador = ChallengeEditor.Desde(challenge, [new ChallengeBadge { Id = 2, Url = "b" }, new ChallengeBadge { Id = 1, Url = "a" }]);

        Assert.Equal(7, borrador.Id);
        Assert.Equal("c", borrador.Nombre);
        Assert.False(borrador.Disponible);
        Assert.Equal(Hoy, borrador.Vencimiento);
        Assert.Equal(3, borrador.MaxCompletados);
        Assert.Equal(4, borrador.CategoriaId);
        Assert.Equal([new BadgeBorrador(2, "b"), new BadgeBorrador(1, "a")], borrador.Badges);
    }

    [Fact]
    public void OrdenParaElegir_MixedChallenges_AvailableByDueDateThenUnavailableByName()
    {
        List<Challenge> challenges =
        [
            new() { Nombre = "z cerrado", Disponible = false, Vencimiento = Hoy.AddDays(-30) },
            new() { Nombre = "sin limite", Disponible = true },
            new() { Nombre = "vence lejos", Disponible = true, Vencimiento = Hoy.AddDays(20) },
            new() { Nombre = "A cerrado", Disponible = false },
            new() { Nombre = "vence pronto", Disponible = true, Vencimiento = Hoy.AddDays(2) }
        ];

        Assert.Equal(["vence pronto", "vence lejos", "sin limite", "A cerrado", "z cerrado"],
            ChallengeEditor.OrdenParaElegir(challenges).Select(c => c.Nombre));
    }

    [Fact]
    public void GruposParaElegir_SeveralCategories_GroupsInCategoryOrderWithAvailableFirst()
    {
        List<ChallengeCategoria> categorias = [new() { Id = 1, Nombre = "Segunda", Orden = 2 }, new() { Id = 2, Nombre = "Primera", Orden = 1 }];
        List<Challenge> challenges =
        [
            new() { Nombre = "a cerrado", CategoriaId = 1, Vencimiento = Hoy.AddDays(-5) },
            new() { Nombre = "b", CategoriaId = 1, Disponible = true },
            new() { Nombre = "c", CategoriaId = 2, Disponible = true }
        ];

        List<GrupoCategoria> grupos = ChallengeEditor.GruposParaElegir(challenges, categorias, 25);

        Assert.Equal(["Primera", "Segunda"], grupos.Select(g => g.Categoria));
        Assert.Equal(["b", "a cerrado"], grupos[1].Challenges.Select(c => c.Nombre));
    }

    [Fact]
    public void GruposParaElegir_CategoryOverMaximum_SplitsIntoNumberedGroups()
    {
        List<ChallengeCategoria> categorias = [new() { Id = 1, Nombre = "Temáticos" }];
        List<Challenge> challenges = [.. new[] { "c", "a", "b" }.Select(n => new Challenge { Nombre = n, CategoriaId = 1, Disponible = true })];

        List<GrupoCategoria> grupos = ChallengeEditor.GruposParaElegir(challenges, categorias, 2);

        Assert.Equal(["Temáticos 1/2", "Temáticos 2/2"], grupos.Select(g => g.Categoria));
        Assert.Equal(["a", "b", "c"], grupos.SelectMany(g => g.Challenges).Select(c => c.Nombre));
    }

    [Fact]
    public void Validar_ValidDraft_ReturnsNoProblems()
    {
        Assert.Empty(ChallengeEditor.Validar(Valido(), [], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_BlankName_ReturnsNombreVacio()
    {
        Assert.Contains(ProblemaChallenge.NombreVacio, ChallengeEditor.Validar(Valido() with { Nombre = "  " }, [], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_NameUsedByOtherChallengeIgnoringCase_ReturnsNombreRepetido()
    {
        List<ProblemaChallenge> problemas = ChallengeEditor.Validar(Valido(id: 1), [Existente(2, "CHALLENGE")], Categorias, 0, Hoy);

        Assert.Contains(ProblemaChallenge.NombreRepetido, problemas);
    }

    [Fact]
    public void Validar_NameOfSameChallenge_IsNotRepeated()
    {
        Assert.DoesNotContain(ProblemaChallenge.NombreRepetido, ChallengeEditor.Validar(Valido(id: 1), [Existente(1, "Challenge")], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_NewDraftWithExistingName_ReturnsNombreRepetido()
    {
        Assert.Contains(ProblemaChallenge.NombreRepetido, ChallengeEditor.Validar(Valido(), [Existente(1, "Challenge")], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_LinkNotHttp_ReturnsLinkInvalido()
    {
        List<ProblemaChallenge> problemas = ChallengeEditor.Validar(Valido() with { Link = "anilist.co/activity/1" }, [], Categorias, 0, Hoy);

        Assert.Contains(ProblemaChallenge.LinkInvalido, problemas);
        Assert.DoesNotContain(ProblemaChallenge.LinkNoEsActividad, problemas);
    }

    [Fact]
    public void Validar_LinkWithoutActivityId_ReturnsLinkNoEsActividad()
    {
        Assert.Contains(ProblemaChallenge.LinkNoEsActividad, ChallengeEditor.Validar(Valido() with { Link = "https://anilist.co/forum" }, [], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_NoBadges_ReturnsSinBadges()
    {
        Assert.Contains(ProblemaChallenge.SinBadges, ChallengeEditor.Validar(Valido() with { Badges = [] }, [], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_AvailableWithPastDate_ReturnsVencimientoPasado()
    {
        Assert.Contains(ProblemaChallenge.VencimientoPasado, ChallengeEditor.Validar(Valido() with { Vencimiento = Hoy.AddDays(-1) }, [], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_ClosedWithPastDate_IsNotVencimientoPasado()
    {
        ChallengeBorrador borrador = Valido() with { Disponible = false, Vencimiento = Hoy.AddDays(-1) };

        Assert.DoesNotContain(ProblemaChallenge.VencimientoPasado, ChallengeEditor.Validar(borrador, [], Categorias, 0, Hoy));
    }

    [Fact]
    public void Validar_TimesBelowAlreadyCompleted_ReturnsVecesMenorQueCompletados()
    {
        Assert.Contains(ProblemaChallenge.VecesMenorQueCompletados, ChallengeEditor.Validar(Valido() with { MaxCompletados = 1 }, [], Categorias, 2, Hoy));
    }

    [Theory]
    [InlineData(ProblemaChallenge.NombreVacio, true)]
    [InlineData(ProblemaChallenge.NombreRepetido, true)]
    [InlineData(ProblemaChallenge.LinkInvalido, true)]
    [InlineData(ProblemaChallenge.SinBadges, true)]
    [InlineData(ProblemaChallenge.LinkNoEsActividad, false)]
    [InlineData(ProblemaChallenge.VencimientoPasado, false)]
    [InlineData(ProblemaChallenge.VecesMenorQueCompletados, false)]
    public void EsBloqueante_EachProblem_ReturnsExpected(ProblemaChallenge problema, bool esperado)
    {
        Assert.Equal(esperado, ChallengeEditor.EsBloqueante(problema));
    }

    [Fact]
    public void PuedeGuardarse_OnlyWarnings_ReturnsTrue()
    {
        Assert.True(ChallengeEditor.PuedeGuardarse([ProblemaChallenge.LinkNoEsActividad, ProblemaChallenge.VencimientoPasado]));
    }

    [Fact]
    public void PuedeGuardarse_AnyBlocking_ReturnsFalse()
    {
        Assert.False(ChallengeEditor.PuedeGuardarse([ProblemaChallenge.LinkNoEsActividad, ProblemaChallenge.SinBadges]));
    }

    [Fact]
    public void AccionEstado_AvailableWithDate_ReturnsDarPorVencido()
    {
        Assert.Equal(AccionEstadoChallenge.DarPorVencido, ChallengeEditor.AccionEstado(Valido() with { Vencimiento = Hoy.AddDays(5) }, Hoy));
    }

    [Fact]
    public void AccionEstado_AvailableWithoutDate_ReturnsNull()
    {
        Assert.Null(ChallengeEditor.AccionEstado(Valido(), Hoy));
    }

    [Fact]
    public void AccionEstado_ClosedWithoutDate_ReturnsReabrir()
    {
        Assert.Equal(AccionEstadoChallenge.Reabrir, ChallengeEditor.AccionEstado(Valido() with { Disponible = false }, Hoy));
    }

    [Fact]
    public void AccionEstado_ClosedWithFutureDate_ReturnsReabrir()
    {
        ChallengeBorrador borrador = Valido() with { Disponible = false, Vencimiento = Hoy.AddDays(5) };

        Assert.Equal(AccionEstadoChallenge.Reabrir, ChallengeEditor.AccionEstado(borrador, Hoy));
    }

    [Fact]
    public void AccionEstado_ClosedWithPastDate_ReturnsReabrirConFechaNueva()
    {
        ChallengeBorrador borrador = Valido() with { Disponible = false, Vencimiento = Hoy.AddDays(-1) };

        Assert.Equal(AccionEstadoChallenge.ReabrirConFechaNueva, ChallengeEditor.AccionEstado(borrador, Hoy));
    }

    [Fact]
    public void CambiarVencimiento_ClosedWithoutNewDate_BecomesAvailable()
    {
        ChallengeBorrador borrador = Valido() with { Disponible = false, Vencimiento = Hoy.AddDays(-5) };

        ChallengeBorrador resultado = ChallengeEditor.CambiarVencimiento(borrador, null);

        Assert.True(resultado.Disponible);
        Assert.Null(resultado.Vencimiento);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CambiarVencimiento_WithNewDate_KeepsAvailability(bool disponible)
    {
        ChallengeBorrador borrador = Valido() with { Disponible = disponible, Vencimiento = Hoy.AddDays(-5) };

        ChallengeBorrador resultado = ChallengeEditor.CambiarVencimiento(borrador, Hoy.AddDays(5));

        Assert.Equal(disponible, resultado.Disponible);
        Assert.Equal(Hoy.AddDays(5), resultado.Vencimiento);
    }

    [Fact]
    public void AgregarBadges_MixedInput_AddsValidOnesAndCountsTheRest()
    {
        ChallengeBorrador borrador = Valido() with { Badges = [B(1, "https://img/a.png")] };

        ResultadoAgregarBadges resultado = ChallengeEditor.AgregarBadges(borrador,
            [
                Imagen("https://cdn/b.png"),
                Imagen("https://cdn/video.mp4", "video/mp4"),
                Imagen("https://cdn/pesada.png", tamano: MaxTamano + 1),
                Imagen("https://cdn/c.gif", "image/gif", MaxTamano),
                Imagen("https://cdn/d.png")
            ], 3, MaxTamano);

        Assert.Equal([B(1, "https://img/a.png"), B(null, null, "https://cdn/b.png"), B(null, null, "https://cdn/c.gif")], resultado.Borrador.Badges);
        Assert.Equal(2, resultado.Agregadas);
        Assert.Equal(2, resultado.Invalidas);
        Assert.Equal(1, resultado.Excedidas);
    }

    [Theory]
    [InlineData("image/png", true)]
    [InlineData("image/jpeg", true)]
    [InlineData("image/gif", true)]
    [InlineData("image/webp", true)]
    [InlineData("image/bmp", false)]
    [InlineData("image/avif", false)]
    [InlineData("text/html", false)]
    [InlineData(null, false)]
    public void EsFormatoPermitido_EachContentType_ReturnsExpected(string? contentType, bool esperado)
    {
        Assert.Equal(esperado, ChallengeEditor.EsFormatoPermitido(contentType));
    }

    [Fact]
    public void QuitarBadge_ValidIndex_RemovesIt()
    {
        ChallengeBorrador borrador = Valido() with { Badges = [B(1, "a"), B(2, "b"), B(3, "c")] };

        Assert.Equal([B(1, "a"), B(3, "c")], ChallengeEditor.QuitarBadge(borrador, 1).Badges);
    }

    [Fact]
    public void QuitarBadge_InvalidIndex_ReturnsSameDraft()
    {
        ChallengeBorrador borrador = Valido() with { Badges = [B(1, "a")] };

        Assert.Same(borrador, ChallengeEditor.QuitarBadge(borrador, 3));
    }

    [Fact]
    public void HayCambios_EqualContentInDifferentLists_ReturnsFalse()
    {
        ChallengeBorrador original = Valido() with { Badges = [B(1, "a"), B(2, "b")] };

        Assert.False(ChallengeEditor.HayCambios(original, original with { Badges = [B(1, "a"), B(2, "b")] }));
    }

    [Fact]
    public void HayCambios_BadgeOrderChanged_ReturnsTrue()
    {
        ChallengeBorrador original = Valido() with { Badges = [B(1, "a"), B(2, "b")] };

        Assert.True(ChallengeEditor.HayCambios(original, original with { Badges = [B(2, "b"), B(1, "a")] }));
    }

    [Fact]
    public void HayCambios_BadgeUrlReplaced_ReturnsTrue()
    {
        ChallengeBorrador original = Valido() with { Badges = [B(1, "https://img/a.png")] };

        Assert.True(ChallengeEditor.HayCambios(original, original with { Badges = [B(1, "https://img/nueva.png")] }));
    }

    [Fact]
    public void ReemplazarBadge_PublishedBadge_KeepsIdPositionAndUrl()
    {
        ChallengeBorrador borrador = Valido() with { Badges = [B(1, "https://img/a.png"), B(2, "https://img/b.png")] };

        (ChallengeBorrador nuevo, ResultadoReemplazoBadge resultado) = ChallengeEditor.ReemplazarBadge(borrador, 0, Imagen("https://cdn/nueva.png"), MaxTamano);

        Assert.Equal(ResultadoReemplazoBadge.Reemplazado, resultado);
        Assert.Equal([B(1, "https://img/a.png", "https://cdn/nueva.png"), B(2, "https://img/b.png")], nuevo.Badges);
        Assert.True(ChallengeEditor.HayCambios(borrador, nuevo));
    }

    [Fact]
    public void ReemplazarBadge_UnsavedBadge_StaysUnsaved()
    {
        ChallengeBorrador borrador = Valido() with { Badges = [B(null, null, "https://cdn/a.png")] };

        Assert.Equal([B(null, null, "https://cdn/x.png")],
            ChallengeEditor.ReemplazarBadge(borrador, 0, Imagen("https://cdn/x.png"), MaxTamano).Borrador.Badges);
    }

    [Fact]
    public void ReemplazarBadge_InvalidOrMissingImage_ReturnsImagenInvalidaUnchanged()
    {
        ChallengeBorrador borrador = Valido();

        foreach (ImagenAdjunta? imagen in new[] { null, Imagen("https://cdn/a.pdf", "application/pdf"), Imagen("https://cdn/a.png", tamano: MaxTamano + 1) })
        {
            (ChallengeBorrador nuevo, ResultadoReemplazoBadge resultado) = ChallengeEditor.ReemplazarBadge(borrador, 0, imagen, MaxTamano);

            Assert.Equal(ResultadoReemplazoBadge.ImagenInvalida, resultado);
            Assert.Same(borrador, nuevo);
        }
    }

    [Fact]
    public void ReemplazarBadge_InvalidIndex_ReturnsIndiceInvalido()
    {
        Assert.Equal(ResultadoReemplazoBadge.IndiceInvalido, ChallengeEditor.ReemplazarBadge(Valido(), 5, Imagen("https://cdn/x.png"), MaxTamano).Resultado);
    }

    [Fact]
    public void Validar_NoCategory_ReturnsBlockingProblem()
    {
        List<ProblemaChallenge> problemas = ChallengeEditor.Validar(Valido() with { CategoriaId = null }, [], Categorias, 0, Hoy);

        Assert.Contains(ProblemaChallenge.SinCategoria, problemas);
        Assert.False(ChallengeEditor.PuedeGuardarse(problemas));
    }

    [Fact]
    public void Validar_CategoryNoLongerExists_ReturnsNoCategoryProblem()
    {
        Assert.Contains(ProblemaChallenge.SinCategoria, ChallengeEditor.Validar(Valido() with { CategoriaId = 99 }, [], Categorias, 0, Hoy));
    }

    [Fact]
    public void HayCambios_CategoryChanged_ReturnsTrue()
    {
        ChallengeBorrador original = Valido(id: 1);

        Assert.True(ChallengeEditor.HayCambios(original, original with { CategoriaId = 2 }));
    }

    [Fact]
    public void HayCambios_FieldChanged_ReturnsTrue()
    {
        ChallengeBorrador original = Valido();

        Assert.True(ChallengeEditor.HayCambios(original, original with { MaxCompletados = 2 }));
    }

    [Fact]
    public void TryParsearVencimiento_Empty_ReturnsTrueWithoutDate()
    {
        Assert.True(ChallengeEditor.TryParsearVencimiento("  ", out DateTime? vencimiento));
        Assert.Null(vencimiento);
    }

    [Theory]
    [InlineData("05/03/2027")]
    [InlineData("5/3/2027")]
    public void TryParsearVencimiento_ValidFormats_ReturnsDateAtFiveUtc(string texto)
    {
        Assert.True(ChallengeEditor.TryParsearVencimiento(texto, out DateTime? vencimiento));
        Assert.Equal(new DateTime(2027, 3, 5, 5, 0, 0, DateTimeKind.Utc), vencimiento);
        Assert.Equal(DateTimeKind.Utc, vencimiento!.Value.Kind);
    }

    [Fact]
    public void TryParsearVencimiento_InvalidDate_ReturnsFalse()
    {
        Assert.False(ChallengeEditor.TryParsearVencimiento("31/02/2027", out _));
    }

    [Theory]
    [InlineData("3", true)]
    [InlineData(" 1 ", true)]
    [InlineData("0", false)]
    [InlineData("-2", false)]
    [InlineData("dos", false)]
    public void TryParsearVeces_Input_ReturnsExpected(string texto, bool esperado)
    {
        Assert.Equal(esperado, ChallengeEditor.TryParsearVeces(texto, out _));
    }
}
