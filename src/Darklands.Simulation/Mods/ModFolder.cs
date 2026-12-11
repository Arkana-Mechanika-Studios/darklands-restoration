using System.Text;
using System.Text.Json;
using Darklands.Cards;
using Darklands.Content;

namespace Darklands.Simulation.Mods;

/// <summary>One card of a mod.json, read and checked, not yet registered.</summary>
public sealed record DataCardDefinition(int Number, string Name, bool Overrides, int? SavesAs, string Picture, IReadOnlyList<DataPage> Pages, MessageFile Texts, string? MusicPath = null)
{
    /// <summary>The mod's own picture when <see cref="Picture"/> names one (mod:&lt;id&gt;/&lt;file&gt;.png); null for a game picture.</summary>
    public ModPicture? PictureFile { get; init; }
}

/// <summary>
/// A mod: a folder with a mod.json that names it and describes its cards (docs/MODS.md). Reading it never runs anything
/// from the folder: a mod is data (texts, choices and a few effects), not code.
/// </summary>
public sealed class ModFolder
{
    /// <summary>The file that makes a folder a mod.</summary>
    public const string ManifestName = ModFolders.ManifestName;

    /// <summary>The block layout a page gets unless it sets its own (the usual place of a card's first text).</summary>
    public const int DefaultX = 10, DefaultY = 10, DefaultWidth = 232;

    /// <summary>The largest amount of money an effect or a condition may name (1,000 florins).</summary>
    public const int MaxPfennigs = 1000 * 20 * 12;

    /// <summary>The longest time a single effect may pass.</summary>
    public const int MaxHours = 24 * 7;

    /// <summary>The game's items a mod may name: item:0 to item:199 (DARKLAND.LST's 200 records).</summary>
    public const int ItemCodes = 200;

    /// <summary>The game's saints a mod may name: saint:0 to saint:135.</summary>
    public const int SaintCount = Core.Characters.SaintTable.Count;

    /// <summary>The most items one action gives or takes (a pack's stack holds 255).</summary>
    public const int MaxItemCount = Core.Rules.Inventory.MaxCount;

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private ModFolder(string folder, CardSource source, string description, IReadOnlyList<DataCardDefinition> cards, IReadOnlyList<string> problems)
    {
        Folder = folder;
        Source = source;
        Description = description;
        Cards = cards;
        Problems = problems;
    }

    public string Folder { get; }

    /// <summary>The mod's id (its folder's name), name and version.</summary>
    public CardSource Source { get; }

    public string Description { get; }

    /// <summary>The cards that were read without a problem.</summary>
    public IReadOnlyList<DataCardDefinition> Cards { get; }

    /// <summary>What is wrong with the mod, one line each (any problem: the mod is not played, ModSet).</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>A mod from its manifest as read from disk (Content's ModFolders.Read): parsed, or the read problem.</summary>
    public static ModFolder From(ModManifest manifest) =>
        manifest.Json is { } json
            ? Parse(manifest.Folder, manifest.Id, json)
            : new ModFolder(manifest.Folder, new CardSource(manifest.Id, manifest.Id, ""), "", [], [manifest.Problem ?? $"{manifest.Id}: no {ManifestName}"]);

    /// <summary>Reads a mod.json's text (the folder gives the mod's id).</summary>
    /// <remarks>Never throws for a bad text: JSON that cannot be read, or a value of the wrong type, is a problem line naming the mod.</remarks>
    public static ModFolder Parse(string folder, string id, string json)
    {
        try
        {
            return ParseOrThrow(folder, id, json);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or ArgumentException)
        {
            return new ModFolder(folder, new CardSource(id, id, ""), "", [], [$"{id}: {ManifestName} cannot be read: {e.Message}"]);
        }
    }

    private static ModFolder ParseOrThrow(string folder, string id, string json)
    {
        var problems = new List<string>();
        using var document = JsonDocument.Parse(json, Options);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new ModFolder(folder, new CardSource(id, id, ""), "", [], [$"{id}: {ManifestName} must be an object"]);
        }
        var name = Text(root, "name") ?? id;
        var version = Text(root, "version") ?? "";
        var description = Text(root, "description") ?? "";
        var cards = new List<DataCardDefinition>();
        if (root.TryGetProperty("cards", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var element in list.EnumerateArray())
            {
                var reader = new CardReader(id, index++, folder);
                if (reader.Read(element) is { } card)
                {
                    if (cards.Any(c => c.Number == card.Number))
                    {
                        problems.Add($"{id}: card {card.Number} is described twice");
                    }
                    else if (cards.FirstOrDefault(c => string.Equals(c.Name, card.Name, StringComparison.OrdinalIgnoreCase)) is { } same)
                    {
                        problems.Add($"{id}: card {card.Number} has the name \"{card.Name}\" of card {same.Number}; every card of a mod needs its own name");
                    }
                    else if (card.PictureFile is { } own
                        && cards.FirstOrDefault(c => c.PictureFile is { } p && string.Equals(p.Name, own.Name, StringComparison.OrdinalIgnoreCase) && p != own) is { } differs)
                    {
                        // a picture is one thing on the screen: its fallback, hand-made version and text colour are the same wherever it shows
                        problems.Add($"{id}: card {card.Number} shows {own.Name} with another pictureFallback, smallPicture or lightText than card {differs.Number}; give it the same");
                    }
                    else
                    {
                        cards.Add(card);
                    }
                }
                problems.AddRange(reader.Problems);
            }
        }
        else if (root.TryGetProperty("cards", out _))
        {
            problems.Add($"{id}: \"cards\" in {ManifestName} must be a list");
        }
        // no "cards" list: a mod of the records only (its records folder, read by ModSet), or one with nothing to play
        return new ModFolder(folder, new CardSource(id, name, version), description, cards, problems);
    }

    /// <summary>A whole number of the JSON (false for a text "400", a fraction or a value too large).</summary>
    private static bool TryReadInt(JsonElement e, out int value)
    {
        value = 0;
        return e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out value);
    }

    private static string? Text(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Reads one card, collecting its problems; a card with any problem is not returned.</summary>
    private sealed class CardReader(string mod, int index, string folder)
    {
        public List<string> Problems { get; } = [];

        private string _where = $"{mod}: card #{index + 1}";

        public DataCardDefinition? Read(JsonElement card)
        {
            if (card.ValueKind != JsonValueKind.Object)
            {
                return Fail("must be an object");
            }
            if (!card.TryGetProperty("number", out var n) || !TryReadInt(n, out var number))
            {
                return Fail("needs a whole \"number\" (not text)");
            }
            _where = $"{mod}: card {number}";
            var overrides = false;
            if (card.TryGetProperty("overrides", out var o))
            {
                if (o.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail("\"overrides\" must be true or false");
                }
                overrides = o.ValueKind == JsonValueKind.True;
            }
            int? savesAs = null;
            if (card.TryGetProperty("savesAs", out var s))
            {
                if (!TryReadInt(s, out var saved))
                {
                    return Fail("\"savesAs\" must be a whole card number (not text)");
                }
                savesAs = saved;
            }
            var name = Text(card, "name") ?? $"$Mod{number}";
            if (name.Length == 0 || name.Length > 12 || name.Any(ch => ch is < '!' or > '~'))
            {
                return Fail($"\"name\" \"{name}\" must be 1 to 12 printable characters without spaces");
            }
            if (CardTable.All.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return Fail($"\"name\" \"{name}\" is the name of one of the game's cards; give the mod card its own");
            }
            var picture = card.TryGetProperty("picture", out var p) ? p.ValueKind switch
            {
                JsonValueKind.Number when TryReadInt(p, out var pn) => PictureNames.Of(pn),
                JsonValueKind.String => p.GetString() ?? "",
                _ => null,
            } : overrides && number is >= 0 and <= CardRegistry.LastOriginalCard ? PictureNames.Of(CardTable.Find(number)?.Picture ?? -1) : "";
            if (picture is null)
            {
                return Fail("\"picture\" must be a picture number, a picture name or a picture of the mod (mod:<id>/<file>.png)");
            }
            ModPicture? pictureFile = null;
            if (ModFileNames.IsModName(picture))
            {
                if (ReadModPicture(card, picture) is not { } read)
                {
                    return null;
                }
                pictureFile = read;
                picture = read.Name;
            }
            else if (card.TryGetProperty("pictureFallback", out _) || card.TryGetProperty("smallPicture", out _) || card.TryGetProperty("lightText", out _))
            {
                return Fail("\"pictureFallback\", \"smallPicture\" and \"lightText\" go with a picture of the mod (\"picture\": \"mod:<id>/<file>.png\")");
            }
            string? music = null;
            if (card.TryGetProperty("music", out var m))
            {
                if (m.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(m.GetString()))
                {
                    return Fail("\"music\" must name a sound file of the mod (.ogg, .wav or .mid)");
                }
                // mod:<id>/<path> (mod spec §5), or, as cards v0 wrote it, a path relative to the mod's folder
                var named = m.GetString()!;
                var musicName = ModFileNames.IsModName(named) ? named : ModFileNames.Prefix + mod + "/" + named;
                if (ModFileNames.Resolve(folder, mod, musicName, ModFileNames.MusicExtensions, out var problem) is not { } file)
                {
                    return Fail($"\"music\": {problem}");
                }
                music = file.Path;
            }
            if (!card.TryGetProperty("pages", out var pageList) || pageList.ValueKind != JsonValueKind.Array || pageList.GetArrayLength() == 0)
            {
                return Fail("needs a \"pages\" list with at least one page");
            }
            var blocks = new List<MessageBlock>();
            var pages = new List<DataPage>();
            var pageIndex = 0;
            foreach (var page in pageList.EnumerateArray())
            {
                if (ReadPage(page, pageIndex++, overrides, blocks) is not { } read)
                {
                    return null;
                }
                if (pages.Any(x => x.Id == read.Id))
                {
                    return Fail($"two pages are called \"{read.Id}\"");
                }
                pages.Add(read);
            }
            foreach (var target in pages.SelectMany(Targets))
            {
                if (target is CardTarget.Page to && pages.All(x => x.Id != to.Id))
                {
                    return Fail($"a page leads to \"{to.Id}\", which is not a page of this card (nor original or previous)");
                }
            }
            // each text block's keys for a translation (spec §7.2): the page's text, then its option lines
            var keys = pages.Where(x => x.Block >= 0).OrderBy(x => x.Block)
                .Select(x => (IReadOnlyList<string>)[ModTextKeys.Page(mod, number, x.Id), .. x.Options.Select((_, i) => ModTextKeys.Option(mod, number, x.Id, i + 1))])
                .ToList();
            var texts = new MessageFile(name, blocks) { TextKeys = keys };
            return new DataCardDefinition(number, name, overrides, savesAs, picture, pages, texts, music) { PictureFile = pictureFile };
        }

        /// <summary>
        /// A card's own picture (<c>"picture": "mod:&lt;id&gt;/&lt;file&gt;.png"</c>) with what may go with it: the game picture shown if the
        /// file cannot be used (<c>"pictureFallback"</c>), a hand-made 320x200 version (<c>"smallPicture"</c>) and white text
        /// (<c>"lightText"</c>). Only the names are checked here; the files are read when the card shows (docs/MODS.md "Pictures").
        /// </summary>
        private ModPicture? ReadModPicture(JsonElement card, string named)
        {
            if (ModFileNames.Resolve(folder, mod, named, ModFileNames.PictureExtensions, out var problem) is not { } file)
            {
                return Fail<ModPicture>($"\"picture\": {problem}");
            }
            var fallback = "";
            if (card.TryGetProperty("pictureFallback", out var f))
            {
                var game = f.ValueKind switch
                {
                    JsonValueKind.Number when TryReadInt(f, out var number) => PictureNames.Of(number),
                    JsonValueKind.String when !ModFileNames.IsModName(f.GetString()) => f.GetString(),
                    _ => null,
                };
                if (string.IsNullOrEmpty(game))
                {
                    return Fail<ModPicture>("\"pictureFallback\" must be one of the game's pictures (a number or a name)");
                }
                fallback = game;
            }
            string? small = null;
            if (card.TryGetProperty("smallPicture", out var s))
            {
                if (s.ValueKind != JsonValueKind.String)
                {
                    return Fail<ModPicture>("\"smallPicture\" must name a picture of the mod (mod:<id>/<file>.png)");
                }
                if (ModFileNames.Resolve(folder, mod, s.GetString()!, ModFileNames.PictureExtensions, out var smallProblem) is not { } smallFile)
                {
                    return Fail<ModPicture>($"\"smallPicture\": {smallProblem}");
                }
                small = smallFile.Path;
            }
            var light = false;
            if (card.TryGetProperty("lightText", out var l))
            {
                if (l.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail<ModPicture>("\"lightText\" must be true or false");
                }
                light = l.ValueKind == JsonValueKind.True;
            }
            return new ModPicture(file.Name, file.Path, small, fallback, light);
        }

        private static IEnumerable<CardTarget> Targets(DataPage page) => ModSet.Targets(page);

        private DataPage? ReadPage(JsonElement page, int index, bool overrides, List<MessageBlock> blocks)
        {
            var where = $"page {index + 1}";
            if (page.ValueKind != JsonValueKind.Object)
            {
                return Fail<DataPage>($"{where} must be an object");
            }
            var id = Text(page, "id") ?? $"page{index + 1}";
            where = $"page \"{id}\"";
            var effects = ReadEffects(page, where);
            if (effects is null)
            {
                return null;
            }
            if (page.TryGetProperty("ifPreviousCard", out var beforeValue))
            {
                var before = new List<int>();
                foreach (var item in beforeValue.ValueKind == JsonValueKind.Array ? beforeValue.EnumerateArray().ToList() : [beforeValue])
                {
                    if (!TryReadInt(item, out var number) || number < 0)
                    {
                        return Fail<DataPage>($"{where}: \"ifPreviousCard\" must be a card number or a list of them");
                    }
                    before.Add(number);
                }
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _) || page.TryGetProperty("chance", out _))
                {
                    return Fail<DataPage>($"{where}: an ifPreviousCard page has no text, options or chance (it only chooses where to go)");
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, null, [], effects, yes, no) { PreviousCards = before };
            }
            if (page.TryGetProperty("if", out var ifValue))
            {
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _) || page.TryGetProperty("chance", out _)
                    || page.TryGetProperty("do", out _))
                {
                    return Fail<DataPage>($"{where}: an \"if\" page has no text, options, chance or \"do\" (it only chooses where to go)");
                }
                if (ReadCondition(ifValue, $"{where}, \"if\"") is not { } condition)
                {
                    return null;
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, null, [], effects, yes, no) { If = condition };
            }
            if (page.TryGetProperty("chance", out var chanceValue))
            {
                if (!TryReadInt(chanceValue, out var chance) || chance is < 0 or > 100)
                {
                    return Fail<DataPage>($"{where}: \"chance\" must be a whole number from 0 to 100");
                }
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _))
                {
                    return Fail<DataPage>($"{where}: a chance page has no text or options (it only chooses where to go)");
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, chance, [], effects, yes, no);
            }
            var text = Text(page, "text");
            var options = new List<DataOption>();
            if (page.TryGetProperty("options", out var optionList))
            {
                if (optionList.ValueKind != JsonValueKind.Array || optionList.GetArrayLength() == 0 || optionList.GetArrayLength() > 20)
                {
                    return Fail<DataPage>($"{where}: \"options\" must be a list of 1 to 20 options");
                }
                if (text is null)
                {
                    return Fail<DataPage>($"{where}: a page with options needs a \"text\"");
                }
                var number = 0;
                foreach (var option in optionList.EnumerateArray())
                {
                    if (ReadOption(option, $"{where}, option {++number}", overrides, effects) is not { } read)
                    {
                        return null;
                    }
                    options.Add(read);
                }
                if (options.All(x => !x.Condition.IsNone))
                {
                    return Fail<DataPage>($"{where}: at least one option must have no \"if\" (else the party could be left with nothing to choose)");
                }
            }
            var block = -1;
            if (text is not null)
            {
                if (Bytes(text, where) is not { } bytes)
                {
                    return null;
                }
                var all = new List<byte>(bytes);
                foreach (var option in options)
                {
                    if (Bytes(option.Text, where) is not { } line)
                    {
                        return null;
                    }
                    all.Add((byte)'\n');
                    all.Add(0x15);
                    all.AddRange(line);
                }
                var x = Whole(page, "x", DefaultX, 0, 300, where);
                var y = Whole(page, "y", DefaultY, 0, 190, where);
                var width = Whole(page, "width", DefaultWidth, 40, 260, where);
                if (x is null || y is null || width is null)
                {
                    return null;
                }
                block = blocks.Count;
                blocks.Add(new MessageBlock(x.Value, y.Value, width.Value, all.ToArray()));
            }
            CardTarget? next = null;
            if (options.Count == 0)
            {
                next = ReadTarget(page, "next", where, overrides);
                if (next is null)
                {
                    return null;
                }
            }
            if (!ReadIfNoRoom(page, where, overrides, effects.GivesItem, out var noRoom))
            {
                return null;
            }
            return new DataPage(id, block, null, options, effects, next, null) { IfNoRoom = noRoom };
        }

        /// <summary>
        /// The optional <c>"ifNoRoom"</c>: where a page or an option leads when an item it gives found no member with room. It goes only
        /// with a <c>giveItem</c> (<paramref name="gives"/>). False on a problem.
        /// </summary>
        private bool ReadIfNoRoom(JsonElement holder, string where, bool overrides, bool gives, out CardTarget? target)
        {
            target = null;
            if (!holder.TryGetProperty("ifNoRoom", out _))
            {
                return true;
            }
            if (!gives)
            {
                Problems.Add($"{_where}: {where}: \"ifNoRoom\" goes with a \"giveItem\" in its \"do\"");
                return false;
            }
            target = ReadTarget(holder, "ifNoRoom", where, overrides);
            return target is not null;
        }

        private DataOption? ReadOption(JsonElement option, string where, bool overrides, CardEffects pageEffects)
        {
            if (option.ValueKind != JsonValueKind.Object || Text(option, "text") is not { } text)
            {
                return Fail<DataOption>($"{where} needs a \"text\"");
            }
            var condition = CardCondition.None;
            if (option.TryGetProperty("if", out var asked))
            {
                if (ReadCondition(asked, $"{where}, \"if\"") is not { } read)
                {
                    return null;
                }
                condition = read;
            }
            var effects = ReadEffects(option, where);
            var next = ReadTarget(option, "next", where, overrides);
            if (effects is null || next is null || !ReadIfNoRoom(option, where, overrides, effects.GivesItem || pageEffects.GivesItem, out var noRoom))
            {
                return null;
            }
            return new DataOption(text, condition.Pfennigs, effects, next) { Condition = condition, IfNoRoom = noRoom };
        }

        /// <summary>The money keys of a <c>do</c> or an <c>if</c>.</summary>
        private static readonly string[] MoneyKeys = ["florins", "groschen", "pfennigs"];

        /// <summary>
        /// An <c>if</c>: money the party must have (florins, groschen, pfennigs; more than nothing) and tests that must all hold: <c>has</c>
        /// (with <c>count</c> and <c>quality</c>), <c>knows</c>, <c>not</c> (one test, the opposite), for <c>who</c> (leader, anyone or a
        /// member's number; default the leader).
        /// </summary>
        private CardCondition? ReadCondition(JsonElement condition, string where)
        {
            if (condition.ValueKind != JsonValueKind.Object)
            {
                return Fail<CardCondition>($"{where} must be an object, e.g. {{ \"groschen\": 1 }} or {{ \"has\": \"item:58\" }}");
            }
            foreach (var property in condition.EnumerateObject())
            {
                if (!MoneyKeys.Contains(property.Name) && property.Name is not ("has" or "count" or "quality" or "knows" or "not" or "who"))
                {
                    return Fail<CardCondition>($"{where} knows florins, groschen, pfennigs, has, count, quality, knows, not and who, not \"{property.Name}\"");
                }
            }
            var pfennigs = 0;
            if (MoneyKeys.Any(k => condition.TryGetProperty(k, out _)))
            {
                if (Pfennigs(condition, where) is not { } need || need <= 0)
                {
                    return Fail<CardCondition>($"{where}: the money the party must have is more than nothing, e.g. {{ \"groschen\": 1 }}");
                }
                pfennigs = need;
            }
            if (ReadTests(condition, where, allowNot: true) is not { } tests)
            {
                return null;
            }
            if (pfennigs == 0 && tests.Count == 0)
            {
                return Fail<CardCondition>($"{where} names the money the party must have ({{ \"groschen\": 1 }}) or a test (has, knows, not)");
            }
            return new CardCondition(pfennigs, tests);
        }

        /// <summary>The tests of an <c>if</c> object (or of its <c>not</c>, which holds one test and no money).</summary>
        private List<CardTest>? ReadTests(JsonElement holder, string where, bool allowNot)
        {
            var tests = new List<CardTest>();
            var who = CardWho.Leader;
            if (holder.TryGetProperty("who", out var w))
            {
                if (ReadWho(w, $"{where}: \"who\"", WhoKind.Leader, WhoKind.Anyone, WhoKind.Member) is not { } read)
                {
                    return null;
                }
                who = read;
            }
            if (holder.TryGetProperty("has", out var has))
            {
                if (ReadId(has, "item", ItemCodes, $"{where}: \"has\"") is not { } code)
                {
                    return null;
                }
                var count = Whole(holder, "count", 1, 1, MaxItemCount, where);
                var quality = Whole(holder, "quality", 0, 1, 99, where);
                if (count is null || quality is null)
                {
                    return null;
                }
                tests.Add(new CardTest.Has(code, count.Value, quality.Value, who));
            }
            else if (holder.TryGetProperty("count", out _) || holder.TryGetProperty("quality", out _))
            {
                return Fail<List<CardTest>>($"{where}: \"count\" and \"quality\" go with \"has\"");
            }
            if (holder.TryGetProperty("knows", out var knows))
            {
                if (ReadId(knows, "saint", SaintCount, $"{where}: \"knows\"") is not { } saint)
                {
                    return null;
                }
                tests.Add(new CardTest.Knows(saint, who));
            }
            if (holder.TryGetProperty("not", out var not))
            {
                if (!allowNot)
                {
                    return Fail<List<CardTest>>($"{where}: a \"not\" holds one test, not another \"not\"");
                }
                if (not.ValueKind != JsonValueKind.Object || not.EnumerateObject().Any(p => p.Name is not ("has" or "count" or "quality" or "knows" or "who")))
                {
                    return Fail<List<CardTest>>($"{where}: \"not\" holds one test: has (with count, quality), knows, and who");
                }
                if (ReadTests(not, $"{where}, \"not\"", allowNot: false) is not { } inner)
                {
                    return null;
                }
                if (inner.Count != 1)
                {
                    return Fail<List<CardTest>>($"{where}: \"not\" holds one test (has or knows)");
                }
                tests.Add(new CardTest.Not(inner[0]));
            }
            if (holder.TryGetProperty("who", out _) && tests.Count == 0)
            {
                return Fail<List<CardTest>>($"{where}: \"who\" goes with a test (has, knows)");
            }
            return tests;
        }

        /// <summary>
        /// A game record's id: <c>"item:58"</c>, <c>"saint:22"</c> (the record's number in the game's list, spec §5). The names are
        /// not written: they are the game's text, in the player's language.
        /// </summary>
        private int? ReadId(JsonElement value, string kind, int count, string where)
        {
            var prefix = kind + ":";
            if (value.ValueKind == JsonValueKind.String && value.GetString() is { } id && id.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(id.AsSpan(prefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
                && number < count && id.Length - prefix.Length == number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length)
            {
                return number;
            }
            return FailNumber($"{where} must be one of the game's {kind}s by its id, \"{kind}:0\" to \"{kind}:{count - 1}\"");
        }

        /// <summary>
        /// Whom an action or a test is for: <c>"leader"</c>, <c>"party"</c>, <c>"anyone"</c> or a member's number 1 to 5 (the party's
        /// order), of those <paramref name="allowed"/> here.
        /// </summary>
        private CardWho? ReadWho(JsonElement value, string where, params WhoKind[] allowed)
        {
            CardWho? who = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() switch
                {
                    "leader" => CardWho.Leader,
                    "party" => CardWho.Party,
                    "anyone" => CardWho.Anyone,
                    _ => null,
                },
                JsonValueKind.Number when TryReadInt(value, out var member) && member is >= 1 and <= Core.Characters.Party.MaxMembers =>
                    new CardWho(WhoKind.Member, member - 1),
                _ => null,
            };
            if (who is null || !allowed.Contains(who.Kind))
            {
                var words = allowed.Select(k => k == WhoKind.Member ? "a member's number 1 to 5" : $"\"{k.ToString().ToLowerInvariant()}\"");
                return Fail<CardWho>($"{where} must be {string.Join(", ", words)}");
            }
            return who;
        }

        /// <summary>The actions of a <c>do</c> and the keys that may go with each.</summary>
        private static readonly Dictionary<string, string[]> ActionKeys = new()
        {
            ["giveItem"] = ["count", "quality", "to"],
            ["takeItem"] = ["count", "from"],
            ["loseItems"] = [],
            ["keepItems"] = ["percent"],
            ["teachSaint"] = ["to"],
        };

        /// <summary>
        /// A page's or an option's <c>do</c>: an object (money, hours, a sound and at most one item or saint action, done in that order),
        /// or a list of such objects, done in the list's order (one sound in all).
        /// </summary>
        private CardEffects? ReadEffects(JsonElement holder, string where)
        {
            if (!holder.TryGetProperty("do", out var effects))
            {
                return CardEffects.None;
            }
            if (effects.ValueKind == JsonValueKind.Array)
            {
                if (effects.GetArrayLength() is 0 or > 20)
                {
                    return Fail<CardEffects>($"{where}: a \"do\" list holds 1 to 20 objects");
                }
                var actions = new List<CardAction>();
                string? listSound = null;
                var n = 0;
                foreach (var part in effects.EnumerateArray())
                {
                    if (ReadEffectObject(part, $"{where}, \"do\" {++n}") is not { } one)
                    {
                        return null;
                    }
                    if (one.Sound is not null && listSound is not null)
                    {
                        return Fail<CardEffects>($"{where}: a \"do\" list plays one sound");
                    }
                    listSound ??= one.Sound;
                    if (one.Pfennigs != 0)
                    {
                        actions.Add(new CardAction.Money(one.Pfennigs));
                    }
                    if (one.Hours != 0)
                    {
                        actions.Add(new CardAction.Hours(one.Hours));
                    }
                    actions.AddRange(one.Actions);
                }
                return new CardEffects { Sound = listSound, Actions = actions };
            }
            return ReadEffectObject(effects, $"{where}, \"do\"");
        }

        /// <summary>One object of a <c>do</c> (see <see cref="ReadEffects"/>).</summary>
        private CardEffects? ReadEffectObject(JsonElement effects, string where)
        {
            if (effects.ValueKind != JsonValueKind.Object)
            {
                return Fail<CardEffects>($"{where} must be an object (or a list of them)");
            }
            var named = effects.EnumerateObject().Select(p => p.Name).Where(ActionKeys.ContainsKey).ToList();
            if (named.Count > 1)
            {
                return Fail<CardEffects>($"{where} holds one of {string.Join(", ", ActionKeys.Keys)}; for more, make \"do\" a list");
            }
            var extra = named.Count == 1 ? ActionKeys[named[0]] : [];
            foreach (var property in effects.EnumerateObject())
            {
                if (!MoneyKeys.Contains(property.Name) && property.Name is not ("hours" or "sound") && !ActionKeys.ContainsKey(property.Name) && !extra.Contains(property.Name))
                {
                    var goesWith = ActionKeys.FirstOrDefault(a => a.Value.Contains(property.Name)).Key;
                    return Fail<CardEffects>(goesWith is null
                        ? $"{where} knows florins, groschen, pfennigs, hours, sound, {string.Join(", ", ActionKeys.Keys)}, not \"{property.Name}\""
                        : $"{where}: \"{property.Name}\" goes with {string.Join(" or ", ActionKeys.Where(a => a.Value.Contains(property.Name)).Select(a => $"\"{a.Key}\""))}");
                }
            }
            CardAction? action = null;
            if (named.Count == 1 && (action = ReadAction(effects, named[0], where)) is null)
            {
                return null;
            }
            var money = Pfennigs(effects, where);
            var hours = Whole(effects, "hours", 0, 0, MaxHours, where);
            // a sound of the mod (mod:<id>/<file>.ogg or .wav), played as the page shows or the option is chosen; it changes nothing
            string? sound = null;
            if (effects.TryGetProperty("sound", out var s))
            {
                if (s.ValueKind != JsonValueKind.String)
                {
                    return Fail<CardEffects>($"{where}: \"sound\" must name a sound of the mod (mod:<id>/<file>.ogg or .wav)");
                }
                if (ModFileNames.Resolve(folder, mod, s.GetString()!, ModFileNames.SoundExtensions, out var problem) is not { } file)
                {
                    return Fail<CardEffects>($"{where}: \"sound\": {problem}");
                }
                sound = file.Path;
            }
            return money is null || hours is null ? null : new CardEffects(money.Value, hours.Value) { Sound = sound, Actions = action is null ? [] : [action] };
        }

        /// <summary>The item or saint action <paramref name="key"/> of a <c>do</c> object, with its keys.</summary>
        private CardAction? ReadAction(JsonElement effects, string key, string where)
        {
            var value = effects.GetProperty(key);
            var at = $"{where}: \"{key}\"";
            CardWho? WhoOf(string word, CardWho fallback, params WhoKind[] allowed) =>
                effects.TryGetProperty(word, out var w) ? ReadWho(w, $"{where}: \"{word}\"", allowed) : fallback;
            switch (key)
            {
                case "giveItem":
                {
                    var code = ReadId(value, "item", ItemCodes, at);
                    var count = Whole(effects, "count", 1, 1, MaxItemCount, where);
                    int? quality = effects.TryGetProperty("quality", out _) ? Whole(effects, "quality", 0, 1, 99, where) : null;
                    var to = WhoOf("to", CardWho.Leader, WhoKind.Leader, WhoKind.Party, WhoKind.Member);
                    if (code is null || count is null || effects.TryGetProperty("quality", out _) && quality is null || to is null)
                    {
                        return null;
                    }
                    return new CardAction.GiveItem(code.Value, count.Value, quality, to);
                }
                case "takeItem":
                {
                    var code = ReadId(value, "item", ItemCodes, at);
                    var count = Whole(effects, "count", 1, 1, MaxItemCount, where);
                    var from = WhoOf("from", CardWho.Leader, WhoKind.Leader, WhoKind.Anyone, WhoKind.Member);
                    return code is null || count is null || from is null ? null : new CardAction.TakeItem(code.Value, count.Value, from);
                }
                case "loseItems":
                    return ReadWho(value, at, WhoKind.Leader, WhoKind.Party, WhoKind.Member) is { } loser ? new CardAction.LoseItems(loser) : null;
                case "keepItems":
                {
                    var keeper = ReadWho(value, at, WhoKind.Leader, WhoKind.Party, WhoKind.Member);
                    if (!effects.TryGetProperty("percent", out _))
                    {
                        return Fail<CardAction>($"{where}: \"keepItems\" needs \"percent\", the chance in 100 that each stack is kept");
                    }
                    var percent = Whole(effects, "percent", 0, 0, 100, where);
                    return keeper is null || percent is null ? null : new CardAction.KeepItems(keeper, percent.Value);
                }
                default:
                {
                    var saint = ReadId(value, "saint", SaintCount, at);
                    var to = WhoOf("to", CardWho.Leader, WhoKind.Leader, WhoKind.Party, WhoKind.Member);
                    return saint is null || to is null ? null : new CardAction.TeachSaint(saint.Value, to);
                }
            }
        }

        /// <summary>florins, groschen and pfennigs of an object as one sum of pfennigs (each may be negative).</summary>
        private int? Pfennigs(JsonElement holder, string where)
        {
            if (holder.ValueKind != JsonValueKind.Object)
            {
                return FailNumber($"{where} must be an object");
            }
            long total = 0;
            foreach (var (key, worth) in new[] { ("florins", 240), ("groschen", 12), ("pfennigs", 1) })
            {
                if (holder.TryGetProperty(key, out var v))
                {
                    if (!TryReadInt(v, out var count))
                    {
                        return FailNumber($"{where}: \"{key}\" must be a whole number");
                    }
                    total += (long)count * worth;
                }
            }
            if (Math.Abs(total) > MaxPfennigs)
            {
                return FailNumber($"{where}: at most 1000 florins");
            }
            return (int)total;
        }

        private CardTarget? ReadTarget(JsonElement holder, string key, string where, bool overrides)
        {
            if (!holder.TryGetProperty(key, out var v))
            {
                return Fail<CardTarget>($"{where} needs \"{key}\": a page id, a card number, \"original\" or \"previous\"");
            }
            if (v.ValueKind == JsonValueKind.Number)
            {
                return TryReadInt(v, out var card) && card is >= 0 and <= CardRegistry.LastModCard
                    ? new CardTarget.Card(card)
                    : Fail<CardTarget>($"{where}: \"{key}\" card numbers are 0 to {CardRegistry.LastModCard}");
            }
            if (v.ValueKind != JsonValueKind.String || v.GetString() is not { Length: > 0 } word)
            {
                return Fail<CardTarget>($"{where}: \"{key}\" must be a page id, a card number, \"original\" or \"previous\"");
            }
            return word switch
            {
                "original" when !overrides => Fail<CardTarget>($"{where}: \"original\" is only for a card that overrides one of the game's"),
                "original" => new CardTarget.Original(),
                "previous" => new CardTarget.Previous(),
                _ => new CardTarget.Page(word),
            };
        }

        private int? Whole(JsonElement holder, string key, int fallback, int low, int high, string where)
        {
            if (!holder.TryGetProperty(key, out var v))
            {
                return fallback;
            }
            return TryReadInt(v, out var value) && value >= low && value <= high ? value : FailNumber($"{where}: \"{key}\" must be a whole number from {low} to {high}");
        }

        /// <summary>A text as the card font's bytes: printable ASCII and line breaks; $Name inserts a value as in the game's texts.</summary>
        private byte[]? Bytes(string text, string where)
        {
            var at = text.AsSpan().IndexOfAnyExceptInRange(' ', '~');
            while (at >= 0 && text[at] == '\n')
            {
                var rest = text.AsSpan(at + 1).IndexOfAnyExceptInRange(' ', '~');
                at = rest < 0 ? -1 : at + 1 + rest;
            }
            if (at >= 0)
            {
                return Fail<byte[]>($"{where}: the text may hold printable ASCII and line breaks only, not U+{(int)text[at]:X4}");
            }
            return Encoding.ASCII.GetBytes(text);
        }

        private T? Fail<T>(string why) where T : class
        {
            Problems.Add($"{_where}: {why}");
            return null;
        }

        private DataCardDefinition? Fail(string why) => Fail<DataCardDefinition>(why);

        private int? FailNumber(string why)
        {
            Problems.Add($"{_where}: {why}");
            return null;
        }
    }
}
