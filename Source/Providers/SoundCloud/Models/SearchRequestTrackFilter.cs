namespace YtPlaylist.SoundCloud;

enum DurationFilter
{
    Any,
    Short,
    Medium,
    Long,
    Epic,
}

enum CreatedAtFilter
{
    Any,
    LastHour,
    LastDay,
    LastWeek,
    LastMonth,
    LastYear,
}

enum LicenseFilter
{
    Any,
    ToModifyCommercially,
    ToShare,
    ToUseCommercially,
}


sealed class SearchRequestTrackFilter : SearchRequestFilter
{
    public string? GenreOrTag { get; set; }
    public string? Genre { get; set; }
    public DurationFilter Duration { get; set; }
    public CreatedAtFilter CreatedAt { get; set; }
    public LicenseFilter License { get; set; }
}
