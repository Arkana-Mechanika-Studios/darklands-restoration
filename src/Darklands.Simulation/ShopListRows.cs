namespace Darklands.Simulation;

/// <summary>
/// How many rows the two lists of the shops' page show (the barter screen, the item store and the loot screen): the upper list (the
/// shop's, the store's or the pile's) and the lower list (the member's pack). Four each, the original's; fewer when a language pack's
/// font asks for taller rows than a list has room for four of (plan 16a). A session's cursor scrolls its list when it moves past the
/// last row shown.
/// </summary>
// Not in the original: the 1.2 CJK pixel fonts (plan 16a); the original's lists have four rows, written as 4 and 3 in its tests.
public sealed class ShopListRows
{
    /// <summary>The rows a list has in the original.</summary>
    public const int Original = 4;

    /// <summary>How many rows the upper list shows.</summary>
    public int Upper { get; set; } = Original;

    /// <summary>How many rows the lower list (the member's pack) shows.</summary>
    public int Lower { get; set; } = Original;

    /// <summary>The upper list's last row shown (3 in the original).</summary>
    public int LastUpper => Upper - 1;

    /// <summary>The lower list's last row shown (3 in the original).</summary>
    public int LastLower => Lower - 1;
}
