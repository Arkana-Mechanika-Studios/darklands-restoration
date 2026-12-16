namespace Darklands.Workshop;

/// <summary>
/// The Workshop's command line made safe before it is read: an empty or blank argument (<c>""</c>, <c>"   "</c>, as a shortcut,
/// a script or a file manager can pass) is taken as not given. A blank pack folder is dropped, so the start page opens as it
/// does without one; an option that takes a folder (<c>--game ""</c>, <c>--cards-db " "</c>, ...) is dropped together with its
/// blank value, so the Workshop looks for that folder as it does when the option is missing. Each one is said in one line on the
/// error output; nothing stops and no error box opens. Until 1.3 a blank pack folder stopped the Workshop at its start
/// ("The path is empty").
/// </summary>
// Not in the original: the Workshop (host tool).
internal static class StartArguments
{
    /// <summary>
    /// <paramref name="args"/> without its blank arguments; <paramref name="valueFlags"/> are the options whose next argument is
    /// their value (not a pack folder). <paramref name="log"/> gets one line for each argument left out.
    /// </summary>
    public static string[] WithoutBlankPaths(IReadOnlyList<string> args, IReadOnlySet<string> valueFlags, Action<string> log)
    {
        var kept = new List<string>(args.Count);
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            // an option followed by a blank value: both left out, as if the option had not been given
            if (valueFlags.Contains(arg) && i + 1 < args.Count && string.IsNullOrWhiteSpace(args[i + 1]))
            {
                log($"start: the empty value of {arg} was ignored (as if {arg} had not been given)");
                i++;
                continue;
            }
            // a blank pack folder: left out, the start page opens as it does without one
            if (string.IsNullOrWhiteSpace(arg))
            {
                log("start: an empty folder argument was ignored (the start page opens as without one)");
                continue;
            }
            kept.Add(arg);
        }
        return [.. kept];
    }
}
