using System.Text;
using Darklands.Content.Formats.Text;

namespace Darklands.CardMap;

/// <summary>
/// The text join: every block of every message file of the player's game, marked shown, only behind an impossible
/// condition, only in a Fixed or Restored rule, only in a card with no known way in, maybe (a computed index), or never
/// named; and the menu twins: blocks of one file with the same option lines and another opening (likely the same scene in
/// another situation).
/// </summary>
internal static class TextJoin
{
    private static readonly HashSet<byte> OptionMarkers = [0x06, 0x10, 0x15, 0x16];

    public static List<MsgFileEntry> Build(Dictionary<string, MsgCardDocument> docs, List<CardEntry> cards)
    {
        var byNumber = cards.ToDictionary(c => c.Number);
        // refs per (file, block); unresolved-index refs per file
        var refs = new Dictionary<(string File, int Block), List<(string Ref, string Verdict)>>();
        var computed = new Dictionary<string, List<string>>();
        var loaders = new Dictionary<string, SortedSet<int>>();

        void AddRef(string file, int? block, string text, string verdict)
        {
            var key = GameFolder.FileKey(file);
            if (block is int b)
            {
                if (!refs.TryGetValue((key, b), out var list))
                {
                    refs[(key, b)] = list = [];
                }
                list.Add((text, verdict));
            }
            else
            {
                if (!computed.TryGetValue(key, out var list))
                {
                    computed[key] = list = [];
                }
                list.Add(text);
            }
        }

        foreach (var card in cards)
        {
            foreach (var l in card.Loads)
            {
                var key = GameFolder.FileKey(l.File);
                if (!loaders.TryGetValue(key, out var set))
                {
                    loaders[key] = set = [];
                }
                set.Add(card.Number);
            }
            // a card only a Fixed or Restored rule lets the party reach shows its texts only with that rule on
            var cardVerdict = card.Flags.Contains("mode-only-entry") ? Verdicts.ModeOnly : card.Flags.Contains("no-entry") ? Verdicts.NoEntry : Verdicts.Possible;
            foreach (var t in card.Texts)
            {
                var verdict = t.Verdict == Verdicts.Possible ? cardVerdict : t.Verdict;
                var where = $"card 0x{card.Number:X2} {card.Class} {t.Via}{(t.MenuLine is { } ml ? $" (line {ml})" : "")} at {t.At.File}:{t.At.Line}";
                if (t.File == CardScanner.PreviousFile)
                {
                    // the texts of the card that led here
                    // (a closed card, the developers' test card among them, leads nowhere in play)
                    var froms = card.Incoming.Where(byNumber.ContainsKey).Select(n => byNumber[n])
                        .Where(f => f.Number != 0 && !f.Flags.Contains("only-impossible-entries")).ToList();
                    foreach (var from in froms)
                    {
                        foreach (var f in from.Loads.Where(x => x.Kind == "loads" && !x.File.StartsWith('(')).Select(x => x.File).Distinct())
                        {
                            AddRef(f, t.Block, $"{where}, read from the file of card 0x{from.Number:X2} that led here", verdict);
                        }
                    }
                    continue;
                }
                if (t.File.StartsWith('('))
                {
                    continue;
                }
                AddRef(t.File, t.Block, where, verdict);
            }
        }

        var result = new List<MsgFileEntry>();
        foreach (var (name, doc) in docs.OrderBy(d => d.Key, StringComparer.Ordinal))
        {
            var entry = new MsgFileEntry
            {
                Name = name,
                Cards = [.. loaders.GetValueOrDefault(name, [])],
            };
            foreach (var card in doc.Cards)
            {
                var (opening, options, full) = Decode(card.RawTextBytes);
                var block = new BlockEntry { Index = card.Index, Opening = opening, Options = options, Text = full };
                var list = refs.GetValueOrDefault((name, card.Index), []);
                block.Refs = [.. list.Select(r => r.Verdict == Verdicts.Possible ? r.Ref : $"{r.Ref} [{r.Verdict}]").Distinct()];
                block.Status = Status(list.Select(r => r.Verdict).ToList(), computed.ContainsKey(name));
                entry.Blocks.Add(block);
            }
            Twins(entry);
            entry.Status = entry.Cards.Count == 0 ? "no card loads it" : entry.Blocks.All(b => b.Status == BlockStatus.Shown) ? "all shown" : "some not shown";
            result.Add(entry);
        }
        return result;
    }

    private static string Status(List<string> verdicts, bool computedIndex)
    {
        if (verdicts.Contains(Verdicts.Possible))
        {
            return BlockStatus.Shown;
        }
        if (verdicts.Contains(Verdicts.ModeOnly))
        {
            return BlockStatus.ModeOnly;
        }
        if (verdicts.Contains(Verdicts.NoEntry))
        {
            return BlockStatus.NoEntry;
        }
        if (verdicts.Contains(Verdicts.Impossible) || verdicts.Contains(Verdicts.Dormant))
        {
            return BlockStatus.Impossible;
        }
        return computedIndex ? BlockStatus.Maybe : BlockStatus.NeverNamed;
    }

    /// <summary>A block's text: the opening (before the first option line), the option lines, and the whole block.</summary>
    internal static (string Opening, List<string> Options, string Full) Decode(byte[] bytes)
    {
        var opening = new StringBuilder();
        var options = new List<StringBuilder>();
        var full = new StringBuilder();
        StringBuilder current = opening;
        foreach (var b in bytes)
        {
            if (OptionMarkers.Contains(b))
            {
                current = new StringBuilder();
                options.Add(current);
                full.Append("\n  > ");
                continue;
            }
            var ch = b switch
            {
                0x0A or 0x14 => "\n",
                0x1D => "  ",
                < 0x20 => "",
                < 0x7F => ((char)b).ToString(),
                >= 0xA0 => ((char)b).ToString(),
                _ => "?",
            };
            current.Append(ch);
            full.Append(ch);
        }
        static string Clean(string s) => string.Join(' ', s.Split((char[])[' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries));
        return (Clean(opening.ToString()), [.. options.Select(o => Clean(o.ToString())).Where(o => o.Length > 0)], full.ToString().Trim());
    }

    private static void Twins(MsgFileEntry file)
    {
        var groups = file.Blocks.Where(b => b.Options.Count > 0)
            .GroupBy(b => string.Join("|", b.Options.Select(o => o.ToUpperInvariant())))
            .Where(g => g.Count() > 1 && g.Select(b => b.Opening).Distinct().Count() > 1);
        foreach (var g in groups)
        {
            foreach (var b in g)
            {
                b.MenuTwins = [.. g.Where(x => x != b).Select(x => x.Index)];
            }
        }
    }
}
