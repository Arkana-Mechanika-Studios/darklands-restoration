using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Darklands.Rendering;

/// <summary>
/// One taller picture's foreground mask, unpacked: per picture pixel (row by row) its <see cref="Coverage"/> (0: not part of a
/// foreground object; up to 255: wholly) and its <see cref="Root"/> row, the picture row where that object meets the ground.
/// </summary>
internal sealed record ForegroundMask(byte[] Coverage, ushort[] Root);

/// <summary>
/// The foreground masks of a picture layer's taller terrain pictures (<c>travel-art/foreground-v1.bin</c>, docs/PACKS.md "Terrain
/// layering"): for each taller picture that has one, per picture pixel how much of it is a foreground object (a tree, a ridge, a
/// roof) and the picture row where that object meets the ground. With the display option <c>display.terrainLayering</c>, the
/// traveller walking behind an object's foot is drawn under that object (<see cref="ForegroundCover"/>). Presentation only.
/// </summary>
/// <remarks>
/// <para>The file is optional and named by nothing: <c>travel-art.json</c> (version 1), <c>pack.json</c> and <c>mod.json</c> are
/// unchanged. Builds without terrain layering never read it (it is no picture) and draw such a pack as before.</para>
/// <para>Version 1, little-endian:</para>
/// <code>
/// "WPFGMASK"                    8 bytes
/// version                       uint16, 1
/// reserved                      uint16, 0
/// count                         uint32, the masks that follow (at most MaxMasks)
/// each mask:
///   name length                 uint16, 1 to MaxNameBytes
///   name                        UTF-8: the taller picture's file inside the terrain directory, "/" between folders, with ".png"
///                               (MAPICONS.PIC#r9c0.winter.png)
///   width, height               uint16 each: the taller picture's size (the sidecar's footprintPx plus extraTopPx; at most 2048)
///   digest                      32 bytes: SHA-256 of the decoded picture the mask was made for, its pixels row by row as
///                               4 bytes each (blue, green, red, alpha)
///   packed length               uint32
///   packed                      raw DEFLATE (RFC 1951) of width * height coverage bytes (0: not foreground), then
///                               width * height root rows (uint16 each, 0 to height; ignored where the coverage is 0)
/// </code>
/// <para>Bound to its layer, its picture's exact name and size, and the very pixels it was made for: a picture replaced in place
/// (another digest) gets no foreground until its mask is made again.</para>
/// <para>Read with the layer, its layout checked whole; a file too large, of another version, broken, or whose masks would take
/// more than <see cref="MaxUnpackedBytes"/> unpacked is left out whole before anything is unpacked. A mask is unpacked (and its
/// picture's digest compared) only when terrain layering first draws its picture, once; one that does not fit is left out alone.
/// Each file says on one line what its reading left out, and at most once more for each kind of mask its drawing left out.</para>
/// New code (replacement graphics, not part of the game; terrain layering, 2026-12-16).
/// </remarks>
public sealed class ForegroundMasks
{
    /// <summary>The file's path inside a picture layer.</summary>
    public const string FileName = "travel-art/foreground-v1.bin";

    /// <summary>The only version this build reads.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The file's first bytes.</summary>
    internal static ReadOnlySpan<byte> Magic => "WPFGMASK"u8;

    /// <summary>The largest file read (a pack's 844 masks of 96x96 take about 3 MB).</summary>
    internal const long MaxFileBytes = 64L * 1024 * 1024;

    /// <summary>The most memory a file's masks may take unpacked (a pack's 844 masks of 96x96 take 23 MB).</summary>
    public const long MaxUnpackedBytes = 128L * 1024 * 1024;

    /// <summary>The tallest (and widest) picture a mask may be for (the sidecar's footprint and raise are at most 1024 each).</summary>
    public const int MaxSide = 2048;

    /// <summary>The most masks one file may hold.</summary>
    internal const int MaxMasks = 16384;

    /// <summary>The longest name, in UTF-8 bytes.</summary>
    internal const int MaxNameBytes = 512;

    /// <summary>The bytes a digest takes.</summary>
    internal const int DigestBytes = 32;

    /// <summary>A mask as the file holds it: its picture's size, the digest of the pixels it was made for, its packed data.</summary>
    private sealed record Entry(string Name, int Width, int Height, byte[] Digest, ReadOnlyMemory<byte> Packed);

    private readonly string _path;
    private readonly Dictionary<string, Entry> _entries;
    private readonly Dictionary<string, ForegroundMask?> _unpacked = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private bool _toldDigest, _toldUnpack;

    private ForegroundMasks(string path, Dictionary<string, Entry> entries) => (_path, _entries) = (path, entries);

    /// <summary>How many masks were read (their layout checked; none unpacked yet).</summary>
    public int Count => _entries.Count;

    /// <summary>How many masks have been unpacked so far (each once, when terrain layering first draws its picture).</summary>
    public int Unpacked
    {
        get
        {
            lock (_gate)
            {
                return _unpacked.Values.Count(mask => mask is not null);
            }
        }
    }

    /// <summary>
    /// The mask of a taller picture (by its full path, as <see cref="TerrainArt.FileOf"/> gives it) for the picture as decoded
    /// (<paramref name="picture"/>): null when it has none, when the picture is not the one the mask was made for (its digest differs:
    /// the art was replaced in place), or when the mask does not unpack to fit it. Unpacked and compared once per picture; the first of
    /// each kind of refusal is told through <paramref name="tell"/>.
    /// </summary>
    internal ForegroundMask? MaskOf(string file, RgbaImage picture, Action<string> tell)
    {
        var key = Path.GetFullPath(file);
        lock (_gate)
        {
            if (_unpacked.TryGetValue(key, out var known))
            {
                return known;
            }
            ForegroundMask? mask = null;
            if (_entries.TryGetValue(key, out var entry))
            {
                if (picture.Width != entry.Width || picture.Height != entry.Height || !Digest(picture).AsSpan().SequenceEqual(entry.Digest))
                {
                    if (!_toldDigest)
                    {
                        _toldDigest = true;
                        tell($"{_path}: the mask of \"{entry.Name}\" was made for other pixels (the picture was changed); that picture and any "
                            + "other changed one are drawn without layering until their masks are made again");
                    }
                }
                else if (Unpack(entry) is { } unpacked)
                {
                    mask = unpacked;
                }
                else if (!_toldUnpack)
                {
                    _toldUnpack = true;
                    tell($"{_path}: the mask of \"{entry.Name}\" does not unpack to its {entry.Width}x{entry.Height} pixels with root rows inside "
                        + "the picture; that picture and any other such one are drawn without layering");
                }
            }
            _unpacked[key] = mask;
            return mask;
        }
    }

    /// <summary>
    /// The masks of the layer folder <paramref name="layer"/> for its taller pictures <paramref name="terrain"/>; null when it has no
    /// mask file, or the file is left out whole (said through <paramref name="tell"/>, once). Nothing is unpacked here.
    /// </summary>
    internal static ForegroundMasks? Read(string layer, TerrainArt terrain, Action<string> tell)
    {
        var path = Path.Combine(layer, FileName.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            return null;
        }
        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes)
            {
                tell($"{path}: larger than {MaxFileBytes / (1024 * 1024)} MB; no terrain layering");
                return null;
            }
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            tell($"{path}: {e.Message}; no terrain layering");
            return null;
        }
        var entries = Parse(bytes, terrain, out var whole, out var leftOut, out var firstReason);
        if (entries is null)
        {
            tell($"{path}: {whole}; no terrain layering");
            return null;
        }
        if (leftOut > 0)
        {
            tell($"{path}: {leftOut} of its masks left out (first: {firstReason}); those pictures are drawn without layering");
        }
        return new ForegroundMasks(path, entries);
    }

    /// <summary>
    /// The masks of a file's bytes, their layout checked and nothing unpacked; null when the file is left out whole, for
    /// <paramref name="whole"/>. Otherwise <paramref name="leftOut"/> masks were left out alone, the first for <paramref name="firstReason"/>.
    /// </summary>
    private static Dictionary<string, Entry>? Parse(byte[] bytes, TerrainArt terrain, out string? whole, out int leftOut, out string? firstReason)
    {
        (whole, leftOut, firstReason) = (null, 0, null);
        var span = bytes.AsSpan();
        if (span.Length < 16 || !span[..8].SequenceEqual(Magic))
        {
            whole = "not a foreground mask file (it does not start with WPFGMASK)";
            return null;
        }
        var version = BinaryPrimitives.ReadUInt16LittleEndian(span[8..]);
        if (version != SupportedVersion)
        {
            whole = $"version {version}; this build reads version {SupportedVersion}";
            return null;
        }
        var count = BinaryPrimitives.ReadUInt32LittleEndian(span[12..]);
        if (BinaryPrimitives.ReadUInt16LittleEndian(span[10..]) != 0 || count > MaxMasks)
        {
            whole = $"a bad header (reserved bytes not 0, or more than {MaxMasks} masks)";
            return null;
        }
        // the framing of every mask first, and the memory they would take unpacked, before any of them is looked at
        var framed = new List<(ReadOnlyMemory<byte> Name, int Width, int Height, byte[] Digest, ReadOnlyMemory<byte> Packed)>();
        long unpacked = 0;
        var at = 16;
        for (var n = 0; n < count; n++)
        {
            var nameBytes = span.Length - at >= 2 ? BinaryPrimitives.ReadUInt16LittleEndian(span[at..]) : 0;
            if (nameBytes is 0 or > MaxNameBytes || span.Length - at - 2 < nameBytes + 4 + DigestBytes + 4)
            {
                whole = $"mask {n + 1} of {count} is cut short or has a bad name length";
                return null;
            }
            var name = bytes.AsMemory(at + 2, nameBytes);
            at += 2 + nameBytes;
            var (w, h) = (BinaryPrimitives.ReadUInt16LittleEndian(span[at..]), BinaryPrimitives.ReadUInt16LittleEndian(span[(at + 2)..]));
            var digest = span.Slice(at + 4, DigestBytes).ToArray();
            var packed = BinaryPrimitives.ReadUInt32LittleEndian(span[(at + 4 + DigestBytes)..]);
            at += 4 + DigestBytes + 4;
            if (packed == 0 || packed > span.Length - at)
            {
                whole = $"mask {n + 1} of {count} is cut short";
                return null;
            }
            framed.Add((name, w, h, digest, bytes.AsMemory(at, (int)packed)));
            at += (int)packed;
            unpacked += UnpackedBytes(w, h);
        }
        if (at != span.Length)
        {
            whole = $"{span.Length - at} bytes after its last mask";
            return null;
        }
        if (unpacked > MaxUnpackedBytes)
        {
            whole = $"its masks would take {unpacked / (1024 * 1024)} MB unpacked, more than {MaxUnpackedBytes / (1024 * 1024)} MB";
            return null;
        }
        var entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, w, h, digest, packed) in framed)
        {
            if (Add(name.Span, w, h, digest, packed, terrain, entries) is { } why)
            {
                leftOut++;
                firstReason ??= why;
            }
        }
        return entries;
    }

    /// <summary>The bytes a mask of <paramref name="width"/> by <paramref name="height"/> takes unpacked (a coverage byte and a root row each).</summary>
    private static long UnpackedBytes(int width, int height) => (long)width * height * 3;

    /// <summary>
    /// Checks one mask's place against the layer's taller pictures and adds it to <paramref name="entries"/> (under its picture's full
    /// path); returns why it is left out, or null.
    /// </summary>
    private static string? Add(ReadOnlySpan<byte> nameBytes, int w, int h, byte[] digest, ReadOnlyMemory<byte> packed, TerrainArt terrain,
        Dictionary<string, Entry> entries)
    {
        string name;
        try
        {
            name = new UTF8Encoding(false, true).GetString(nameBytes);
        }
        catch (DecoderFallbackException)
        {
            return "a name that is not UTF-8";
        }
        // the very taller picture the drawing finds under that name (TerrainArt.FileOf), inside the terrain directory
        if (TravelArt.Inside(terrain.Folder, name) is not { } file || !name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            || terrain.FileOf("PICS/" + name.Replace('\\', '/')[..^4]) is not { } taller
            || !string.Equals(Path.GetFullPath(taller), file, StringComparison.OrdinalIgnoreCase))
        {
            return $"\"{name}\" is no taller picture of the pack";
        }
        if (entries.ContainsKey(file))
        {
            return $"\"{name}\" has two masks";
        }
        var (width, height) = (terrain.FootprintWidth, terrain.FootprintHeight + terrain.ExtraTop);
        if (w != width || h != height || w > MaxSide || h > MaxSide)
        {
            return $"\"{name}\" is {w}x{h}, not the taller pictures' {width}x{height}";
        }
        entries[file] = new Entry(name, w, h, digest, packed);
        return null;
    }

    /// <summary>
    /// A mask unpacked: its raw DEFLATE data giving exactly its coverage bytes and root rows, every root row of a covered pixel inside
    /// the picture (0 to its height); null otherwise.
    /// </summary>
    private static ForegroundMask? Unpack(Entry entry)
    {
        var pixels = entry.Width * entry.Height;
        var raw = new byte[UnpackedBytes(entry.Width, entry.Height)];
        try
        {
            using var stream = new DeflateStream(new MemoryStream(entry.Packed.ToArray()), CompressionMode.Decompress);
            stream.ReadExactly(raw);
            if (stream.ReadByte() != -1)
            {
                return null;
            }
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            return null;
        }
        var coverage = raw.AsSpan(0, pixels).ToArray();
        var root = new ushort[pixels];
        for (var p = 0; p < pixels; p++)
        {
            root[p] = BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(pixels + 2 * p));
            if (coverage[p] != 0 && root[p] > entry.Height)
            {
                return null;
            }
        }
        return new ForegroundMask(coverage, root);
    }

    /// <summary>The digest a mask is bound to: SHA-256 of a decoded picture's pixels, row by row, 4 bytes each (blue, green, red, alpha).</summary>
    public static byte[] Digest(RgbaImage picture) => SHA256.HashData(MemoryMarshal.AsBytes(picture.Argb.AsSpan()));

    /// <summary>
    /// Writes a version-1 mask file (for the tools that make one, and for tests): each mask under its taller picture's name inside the
    /// terrain directory (with ".png"), for the picture <paramref name="width"/> by <paramref name="height"/> whose
    /// <see cref="Digest"/> is given, with its coverage and root rows row by row.
    /// </summary>
    public static void Write(Stream output, int width, int height, IEnumerable<(string Name, byte[] Digest, byte[] Coverage, ushort[] Root)> masks)
    {
        var list = masks.ToList();
        using var writer = new BinaryWriter(output, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write((ushort)SupportedVersion);
        writer.Write((ushort)0);
        writer.Write((uint)list.Count);
        foreach (var (name, digest, coverage, root) in list)
        {
            if (coverage.Length != width * height || root.Length != width * height || digest.Length != DigestBytes)
            {
                throw new ArgumentException($"the mask of {name} is not {width}x{height} with a {DigestBytes}-byte digest");
            }
            var nameBytes = Encoding.UTF8.GetBytes(name.Replace('\\', '/'));
            using var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                deflate.Write(coverage);
                var rows = new byte[root.Length * 2];
                for (var p = 0; p < root.Length; p++)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(rows.AsSpan(2 * p), root[p]);
                }
                deflate.Write(rows);
            }
            writer.Write((ushort)nameBytes.Length);
            writer.Write(nameBytes);
            writer.Write((ushort)width);
            writer.Write((ushort)height);
            writer.Write(digest);
            writer.Write((uint)packed.Length);
            writer.Write(packed.GetBuffer(), 0, (int)packed.Length);
        }
    }
}
