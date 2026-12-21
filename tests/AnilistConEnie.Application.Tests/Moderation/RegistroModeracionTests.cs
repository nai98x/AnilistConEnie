using AnilistConEnie.Application.Moderation;

namespace AnilistConEnie.Application.Tests.Moderation;

public class RegistroModeracionTests
{
    private const ulong Responsable = 1;
    private const ulong Objetivo = 2;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Corresponde_PersonOnAnotherMember_ReturnsTrue(bool esSancion) =>
        Assert.True(RegistroModeracion.Corresponde(esSancion, Responsable, responsableEsBot: false, Objetivo));

    [Fact]
    public void Corresponde_SanctionByBot_ReturnsTrue() =>
        Assert.True(RegistroModeracion.Corresponde(esSancion: true, Responsable, responsableEsBot: true, Objetivo));

    [Fact]
    public void Corresponde_NonSanctionByBot_ReturnsFalse() =>
        Assert.False(RegistroModeracion.Corresponde(esSancion: false, Responsable, responsableEsBot: true, Objetivo));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Corresponde_MemberOnThemselves_ReturnsFalse(bool esSancion) =>
        Assert.False(RegistroModeracion.Corresponde(esSancion, Objetivo, responsableEsBot: false, Objetivo));
}
