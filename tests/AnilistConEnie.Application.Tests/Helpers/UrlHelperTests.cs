using AnilistConEnie.Application.Helpers;

namespace AnilistConEnie.Application.Tests.Helpers;

public class UrlHelperTests
{
    [Theory]
    [InlineData("https://img.com/a.png", true)]
    [InlineData("http://img.com/a.png", true)]
    [InlineData("  https://img.com/a.png  ", true)]
    [InlineData("ftp://img.com/a.png", false)]
    [InlineData("img.com/a.png", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void EsHttp_VariousUrls_AcceptsOnlyAbsoluteHttp(string? url, bool esperado)
    {
        Assert.Equal(esperado, UrlHelper.EsHttp(url));
    }
}
