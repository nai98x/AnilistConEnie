using System.Diagnostics;
using AnilistConEnie.Application.Helpers;
using OpenTelemetry;

namespace AnilistConEnie.Bot.Observabilidad;

public sealed class RedactorUrlsProcessor : BaseProcessor<Activity>
{
    private const string EtiquetaUrl = "url.full";

    public override void OnEnd(Activity data)
    {
        if (data.GetTagItem(EtiquetaUrl) is string url)
            data.SetTag(EtiquetaUrl, LogRedactor.RedactarUrlDiscord(url));
    }
}
