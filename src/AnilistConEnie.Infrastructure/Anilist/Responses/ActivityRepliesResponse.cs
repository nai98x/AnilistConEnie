namespace AnilistConEnie.Infrastructure.Anilist.Responses;

/// <summary>Respuesta de la query de replies de una actividad: <c>{ "Page": { "activityReplies": [ ... ] } }</c>.</summary>
internal sealed class ActivityRepliesResponse
{
    public ActivityRepliesPageDto? Page { get; set; }
}

internal sealed class ActivityRepliesPageDto
{
    public PageInfoDto? PageInfo { get; set; }
    public List<ActivityReplyDto>? ActivityReplies { get; set; }
}

internal sealed class PageInfoDto
{
    public bool HasNextPage { get; set; }
}

internal sealed class ActivityReplyDto
{
    public int UserId { get; set; }
}

/// <summary>Respuesta de la query de replies por lote: <c>{ "Page": { "activities": [ ... ] } }</c>.</summary>
internal sealed class ActivitiesRepliesResponse
{
    public ActivitiesRepliesPageDto? Page { get; set; }
}

internal sealed class ActivitiesRepliesPageDto
{
    public List<ActivityWithRepliesDto>? Activities { get; set; }
}

internal sealed class ActivityWithRepliesDto
{
    public int Id { get; set; }
    public int ReplyCount { get; set; }
    public List<ActivityReplyDto>? Replies { get; set; }
}
