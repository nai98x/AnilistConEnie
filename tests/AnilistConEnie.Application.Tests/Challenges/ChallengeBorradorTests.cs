using AnilistConEnie.Application.Challenges;

namespace AnilistConEnie.Application.Tests.Challenges;

public class ChallengeBorradorTests
{
    [Fact]
    public void Vista_PendingImage_IsShownOverThePublishedOne()
    {
        Assert.Equal("https://cdn/nueva.png", new BadgeBorrador(1, "https://img/a.png", "https://cdn/nueva.png").Vista);
        Assert.Equal("https://img/a.png", new BadgeBorrador(1, "https://img/a.png").Vista);
    }
}
