using Darklands.Content.Formats.Graphics;
using Darklands.Content.Formats.Text;
using Darklands.Content.Formats.World;

namespace Darklands.Content;

/// <summary>
/// Decoded game assets, loaded on first use and kept: pictures, fonts and MSG card texts.
/// </summary>
public sealed class GameAssets(GameFiles files)
{
    private readonly Dictionary<string, Pic> _pictures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MessageFile> _messages = new(StringComparer.OrdinalIgnoreCase);
    private Fnt? _fonts;
    private MsgFilesArchive? _messageArchive;

    public GameFiles Files => files;

    /// <summary>A picture from the PICS folder by base name ("startscr") or file name.</summary>
    public Pic Picture(string name)
    {
        var file = name.Contains('.') ? name : name + ".PIC";
        if (!_pictures.TryGetValue(file, out var pic))
        {
            var path = files.Exists("PICS\\" + file) ? "PICS\\" + file : file;
            pic = new PicDecoder().Decode(path.ToUpperInvariant(), files.Read(path));
            _pictures[file] = pic;
        }
        return pic;
    }

    /// <summary>The shared sprites of COMMONSP.IMG (panel frames, box corners, backgrounds), loaded once.</summary>
    // orig: R000+0x1010 (0E76:1010) draft (loaded once at start-up)
    public CommonSprites CommonSprites => _common ??= CommonSprites.Decode(files.Read("COMMONSP.IMG"));

    private CommonSprites? _common;

    /// <summary>The rules' messages in the original's words, from the player's DARKLAND.EXE (loaded on first use).</summary>
    public Formats.Text.Strings.OriginalMessageText MessageText =>
        _messageText ??= new(Formats.Exe.DarklandsExecutable.Load(files));

    private Formats.Text.Strings.OriginalMessageText? _messageText;

    /// <summary>The original's word tables (fame titles, standing, directions, shop, job, skill and risk words), from the player's DARKLAND.EXE.</summary>
    public Formats.Text.Strings.OriginalWords Words => _words ??= Formats.Text.Strings.OriginalWords.Load(files);

    private Formats.Text.Strings.OriginalWords? _words;

    public bool PictureExists(string name)
    {
        var file = name.Contains('.') ? name : name + ".PIC";
        return files.Exists("PICS\\" + file) || files.Exists(file);
    }

    /// <summary>
    /// The font in a graphics-driver font slot (1..3). The driver fills slot n with font n−1
    /// of FONTS.FNT.
    /// </summary>
    // orig: the driver loader root 047C:07CE("mgraphic.exe", "fonts.fnt") (called from R000+0x052A (0E76:052A) game start) and font-read root 0617:02F6 (slot, idx, name) draft (the C copies font number idx of the file into the driver's slot); the driver itself (mgraphic.exe, asm) is not in the sources; status asm
    // C: "slot n holds font n-1" is how the screens look (card text = slot 1, party panel = slot 3), not read from the driver; the C names only the slot argument. Slots outside 1..3 are clamped here (the original has the slot count of the driver).
    public FntFont Font(int slot)
    {
        _fonts ??= new FntDecoder().Decode("FONTS.FNT", files.Read("FONTS.FNT"));
        return _fonts.Fonts[Math.Clamp(slot - 1, 0, _fonts.Fonts.Count - 1)];
    }

    /// <summary>A saint's description for the prayer screen (DARKLAND.SNT record), "" when there is none.</summary>
    // orig: saint-backdrop-load R034+0x0720 (1462:0720) matched: fopen("darkland.snt", "r"),
    //   fseek(saint * 360 + 1), fread 360 bytes
    // C: text mode: CR LF would read as LF and ^Z would end the read; the stock file has neither.
    // DIVERGENCE: without the file the original prints "saint file" and exits to DOS; here the description is empty.
    // C: the file is decoded once by the data layer (GameData.SaintDescription).
    public string SaintDescription(int saint) => GameData.For(files).SaintDescription(saint);

    /// <summary>True when the game's MSGFILES holds a message file of that card name (as text-bank-read would find it: name + ".MSG", 12 characters).</summary>
    public bool IsGameMessageFile(string cardName)
    {
        _messageArchive ??= files.Exists("MSGFILES") ? new MsgFilesArchiveDecoder().Decode(files.Read("MSGFILES")) : null;
        var wanted = cardName + ".MSG";
        return _messageArchive?.Find(wanted.Length > 12 ? wanted[..12] : wanted) is not null;
    }

    /// <summary>
    /// Adds a mod card's texts: <see cref="Messages"/> gives them for its name from now on. A name of the game's own cards
    /// is refused (ArgumentException): a mod's texts never replace the game's.
    /// </summary>
    public void AddMessages(MessageFile file)
    {
        if (IsGameMessageFile(file.Name))
        {
            throw new ArgumentException($"{file.Name} is a message file of the game; a mod card needs a name of its own", nameof(file));
        }
        _messages[file.Name] = file;
    }

    /// <summary>The text blocks of a card's .MSG file in MSGFILES ("$Party02").</summary>
    public MessageFile Messages(string cardName)
    {
        if (!_messages.TryGetValue(cardName, out var file))
        {
            _messageArchive ??= new MsgFilesArchiveDecoder().Decode(files.Read("MSGFILES"));
            // C: text-bank-read asks the catalogue for name + ".msg", and catalog-lookup compares names with strnicmp(.., 12)
            // (root 0617:0736): a card named "$MeetI00.msg" finds "$MEETI00.MSG" by its first twelve characters.
            var wanted = cardName + ".MSG";
            var key = wanted.Length > 12 ? wanted[..12] : wanted;
            var payload = _messageArchive.ReadPayload(key);
            var document = MsgCardDocumentParser.ParseEntryPayload(payload);
            file = new MessageFile(cardName, document.Cards
                .Select(MessageBlock.From)
                .ToList()) { Bytes = payload };
            _messages[cardName] = file;
        }
        return file;
    }
}

/// <summary>A card's texts: the blocks of one .MSG file.</summary>
public sealed record MessageFile(string Name, IReadOnlyList<MessageBlock> Blocks)
{
    /// <summary>The file's bytes as text-bank-read reads them into text-bank-file (DS:A895).</summary>
    public byte[] Bytes { get; init; } = [];

    /// <summary>
    /// A mod card's text keys, one list per block: the page's text, then each option line (<c>mod:&lt;id&gt;/card-366-shrine</c>,
    /// <c>…-option-1</c>: docs/modding/SPEC-DRAFT.md §7.2). Null for the game's files, whose blocks are translated as <c>msg:$NAME#n</c>.
    /// </summary>
    // Not in the original: the 1.3 mods' own text keys.
    public IReadOnlyList<IReadOnlyList<string>>? TextKeys { get; init; }
}

/// <summary>
/// One text block of a card: where it is drawn (x, y and wrapping width, in card-window pixels)
/// and its text bytes, including the option markers and control codes.
/// </summary>
public sealed record MessageBlock(int X, int Y, int Width, byte[] Text)
{
    /// <summary>A card's block as the scanner stores it: y clamped to 0..200 and x to 0..320 (signed), the width as read.</summary>
    // C: the MSG scanner (R043+0x0C9E, cited on MsgCardDocumentParser) does this: the y byte through limit-to-range(y, 0, 0xC8) (R029+0x4F76) into DS:E90B, the x word through limit-to-range(x, 0, 0x140) into DS:E8D9, the width word as it is
    public static MessageBlock From(Formats.Text.MsgCard card) =>
        new(card.ScannerValues.BoundedTextX, card.ScannerValues.BoundedTextY, card.Layout.TextMaxX, card.RawTextBytes);
}
