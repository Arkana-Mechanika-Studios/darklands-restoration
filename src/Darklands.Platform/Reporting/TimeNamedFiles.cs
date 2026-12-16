namespace Darklands.Platform.Reporting;

/// <summary>
/// The program's own files named after the time they were made: the session logs (<c>walpurgis-yyyyMMdd-HHmmss.log</c>) and the
/// problem reports (<c>walpurgis-report-yyyyMMdd-HHmmss.zip</c>). Before the 1.3 rename to Walpurgis they began with
/// <c>darklands-</c>; files of both names are listed together, so the newest are kept and the older ones (of either name) are
/// pruned as before (<see cref="SessionLog.Prune"/>, <see cref="ReportBuilder.PruneReports"/>).
/// </summary>
// Not in the original: the program's logs and reports (host feature).
public static class TimeNamedFiles
{
    /// <summary>The session log's name before the time: <c>walpurgis-</c>.</summary>
    public const string LogPrefix = "walpurgis-";

    /// <summary>A problem report's name before the time: <c>walpurgis-report-</c>.</summary>
    public const string ReportPrefix = "walpurgis-report-";

    /// <summary>The session log's prefix before 1.3 (<c>darklands-</c>): only to list and prune the old logs.</summary>
    public const string EarlierLogPrefix = "darklands-";

    /// <summary>A problem report's prefix before 1.3 (<c>darklands-report-</c>): only to list and prune the old reports.</summary>
    public const string EarlierReportPrefix = "darklands-report-";

    /// <summary>
    /// The files in <paramref name="folder"/> named <c>&lt;prefix&gt;&lt;time&gt;&lt;extension&gt;</c> for any of
    /// <paramref name="prefixes"/>, newest first: ordered by the part after the prefix (the time), so an old-named file and a
    /// new-named one are compared by when they were made, not by their names. Empty when the folder is missing or unreadable.
    /// </summary>
    public static IReadOnlyList<string> NewestFirst(string folder, string extension, params string[] prefixes)
    {
        try
        {
            if (!Directory.Exists(folder))
            {
                return [];
            }
            return
            [
                .. Directory.EnumerateFiles(folder, "*" + extension)
                    .Select(path => (Path: path, Time: TimePart(Path.GetFileName(path), extension, prefixes)))
                    .Where(f => f.Time is not null)
                    .OrderByDescending(f => f.Time, StringComparer.Ordinal)
                    .Select(f => f.Path),
            ];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// The time part of a file's name (what follows the longest matching prefix, without the extension), or null when the name
    /// has none of the prefixes. The longest prefix first: <c>darklands-report-…</c> is a report, not a log named "report-…".
    /// </summary>
    private static string? TimePart(string name, string extension, string[] prefixes)
    {
        if (!name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var prefix = prefixes.Where(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase)).OrderByDescending(p => p.Length).FirstOrDefault();
        if (prefix is null)
        {
            return null;
        }
        var time = name[prefix.Length..^extension.Length];
        // a time begins with a digit (yyyyMMdd-HHmmss): "darklands-report-….log" is not a log
        return time.Length > 0 && char.IsDigit(time[0]) ? time : null;
    }
}
