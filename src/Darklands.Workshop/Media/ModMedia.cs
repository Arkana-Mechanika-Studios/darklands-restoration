using Darklands.Audio.Packs;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.MediaPage;

/// <summary>One of a mod's picture files and the cards that show it.</summary>
/// <param name="Name">Its public name, mod:&lt;id&gt;/&lt;path&gt;.</param>
/// <param name="Path">The file.</param>
/// <param name="Cards">The mod's cards that name it as their picture (and what goes with it there).</param>
public sealed record MediaPicture(string Name, string Path, IReadOnlyList<(int Card, ModPicture Use)> Cards);

/// <summary>One of a mod's sound files and where its cards play it.</summary>
/// <param name="Name">Its public name, mod:&lt;id&gt;/&lt;path&gt;.</param>
/// <param name="Path">The file.</param>
/// <param name="Uses">Where it plays, in words ("card 366's music", "card 366, page shrine").</param>
public sealed record MediaSound(string Name, string Path, IReadOnlyList<string> Uses);

/// <summary>
/// A mod's own pictures and sounds as the Workshop's Pictures and Sounds pages show them (release 1.3, beta): every picture and
/// sound file in the mod's folder, and the cards of its mod.json that use them; and the check of them (docs/MODS.md "Pictures",
/// "sound"): a file a card names must be there and usable, within the size limits (mod spec D10); its proportions and a MIDI
/// file's SoundFont are notes that do not stop packing.
/// </summary>
/// <remarks>Not in the original: the Workshop's media pages. It reads the mod's folder only; it never writes.</remarks>
public sealed class ModMedia
{
    /// <summary>The longest sound (mod spec D10).</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromMinutes(30);

    /// <summary>A picture's proportions further than this from 16:10 (as a fraction) are a note.</summary>
    public const double ProportionTolerance = 0.03;

    private ModMedia(string folder, ModFolder mod, IReadOnlyList<MediaPicture> pictures, IReadOnlyList<MediaSound> sounds)
    {
        Folder = folder;
        Mod = mod;
        Pictures = pictures;
        Sounds = sounds;
    }

    /// <summary>The mod's folder.</summary>
    public string Folder { get; }

    /// <summary>The mod.json as the game reads it.</summary>
    public ModFolder Mod { get; }

    /// <summary>The mod's id: its folder's name.</summary>
    public string Id => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));

    /// <summary>The picture files (PNG) in the mod's folder, in name order; those its cards name first among equals.</summary>
    public IReadOnlyList<MediaPicture> Pictures { get; }

    /// <summary>The sound files (OGG, WAV, MIDI) in the mod's folder and those its cards name, in name order.</summary>
    public IReadOnlyList<MediaSound> Sounds { get; }

    /// <summary>Reads a mod folder: its files and its mod.json.</summary>
    public static ModMedia Read(string folder)
    {
        var mod = ModFolder.From(ModFolders.Read(folder));
        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));
        string NameOf(string path) => ModFileNames.Prefix + id + "/" + Path.GetRelativePath(folder, path).Replace('\\', '/');
        var files = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToList() : [];

        // the pictures: every PNG of the folder, and any a card names that is not there (the check says so)
        var uses = mod.Cards.Where(c => c.PictureFile is not null).Select(c => (c.Number, Use: c.PictureFile!)).ToList();
        var picturePaths = files.Where(f => ModFileNames.PictureExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Concat(uses.Select(u => u.Use.Path)).Concat(uses.Select(u => u.Use.SmallPath).OfType<string>())
            .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        var pictures = picturePaths.Select(p => new MediaPicture(NameOf(p), p,
            uses.Where(u => string.Equals(Path.GetFullPath(u.Use.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => (u.Number, u.Use)).ToList())).ToList();

        // the sounds: the files of the folder, and the music and sounds the cards name
        var soundUses = new List<(string Path, string Use)>();
        foreach (var card in mod.Cards)
        {
            if (card.MusicPath is { } music)
            {
                soundUses.Add((music, $"card {card.Number}'s music"));
            }
            foreach (var page in card.Pages)
            {
                if (page.Effects.Sound is { } sound)
                {
                    soundUses.Add((sound, $"card {card.Number}, page \"{page.Id}\""));
                }
                foreach (var (option, i) in page.Options.Select((o, i) => (o, i)))
                {
                    if (option.Effects.Sound is { } chosen)
                    {
                        soundUses.Add((chosen, $"card {card.Number}, page \"{page.Id}\", option {i + 1}"));
                    }
                }
            }
        }
        var soundPaths = files.Where(f => ModFileNames.MusicExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
            .Concat(soundUses.Select(u => u.Path))
            .Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        var sounds = soundPaths.Select(p => new MediaSound(NameOf(p), p,
            soundUses.Where(u => string.Equals(Path.GetFullPath(u.Path), p, StringComparison.OrdinalIgnoreCase)).Select(u => u.Use).ToList())).ToList();
        return new ModMedia(folder, mod, pictures, sounds);
    }

    /// <summary>
    /// The check of the media the mod's cards use: problems (a file missing, not a PNG, interlaced, too large; a hand-made picture
    /// not 320x200; a sound missing, too large or too long), which stop packing, and notes (a picture far from 16:10; a MIDI file,
    /// which needs the player's SoundFont; a file no card uses), which do not.
    /// </summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) Check()
    {
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        foreach (var picture in Pictures)
        {
            var (p, n) = CheckPicture(picture);
            problems.AddRange(p);
            notes.AddRange(n);
        }
        foreach (var sound in Sounds)
        {
            var (p, n) = CheckSound(sound);
            problems.AddRange(p);
            notes.AddRange(n);
        }
        return (problems, notes);
    }

    /// <summary>The check of one picture (see <see cref="Check"/>).</summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) CheckPicture(MediaPicture picture)
    {
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        var used = picture.Cards.Count > 0;
        var where = used ? string.Join(", ", picture.Cards.Select(c => $"card {c.Card}")) : "";
        if (ModPictures.Check(picture.Path, out var why) is not { } size)
        {
            // a file no card uses is only a note, even when it could not be shown
            (used ? problems : notes).Add(new RecordFinding(picture.Name, where, why ?? "cannot be read"));
        }
        else
        {
            var proportion = (double)size.Width / size.Height;
            if (Math.Abs(proportion / 1.6 - 1) > ProportionTolerance)
            {
                notes.Add(new RecordFinding(picture.Name, where,
                    $"{size.Width}x{size.Height} is not 16:10 (as 1280x800): the game stretches it over the card, so it will look {(proportion > 1.6 ? "squeezed" : "stretched")} sideways"));
            }
            else if (size is not (PictureReducer.Width * 4, PictureReducer.Height * 4) && size.Width % PictureReducer.Width != 0)
            {
                notes.Add(new RecordFinding(picture.Name, where, $"{size.Width}x{size.Height}: 1280x800 (four times 320x200) is the advised size"));
            }
            try
            {
                // read once, as the game reads it: a broken file is found here rather than in play
                _ = PngCodec.Read(picture.Path);
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                (used ? problems : notes).Add(new RecordFinding(picture.Name, where, e.Message));
            }
        }
        foreach (var small in picture.Cards.Select(c => c.Use.SmallPath).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var smallSize = ModPictures.Check(small, out var smallWhy);
            if (smallSize != (PictureReducer.Width, PictureReducer.Height))
            {
                problems.Add(new RecordFinding(picture.Name, where,
                    $"its smallPicture {Path.GetFileName(small)} {(smallSize is { } s ? $"is {s.Width}x{s.Height}, not 320x200" : smallWhy)}"));
            }
        }
        if (!used && !Mod.Cards.Any(c => c.PictureFile?.SmallPath is { } s && string.Equals(Path.GetFullPath(s), picture.Path, StringComparison.OrdinalIgnoreCase)))
        {
            notes.Add(new RecordFinding(picture.Name, "", "no card of the mod shows it"));
        }
        return (problems, notes);
    }

    /// <summary>The check of one sound (see <see cref="Check"/>).</summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) CheckSound(MediaSound sound)
    {
        var problems = new List<RecordFinding>();
        var notes = new List<RecordFinding>();
        var used = sound.Uses.Count > 0;
        var where = string.Join(", ", sound.Uses);
        if (!File.Exists(sound.Path))
        {
            problems.Add(new RecordFinding(sound.Name, where, "the file is not there"));
            return (problems, notes);
        }
        if (new FileInfo(sound.Path).Length > AudioPack.MaxModSoundBytes)
        {
            (used ? problems : notes).Add(new RecordFinding(sound.Name, where, "larger than 200 MB"));
        }
        else if (Path.GetExtension(sound.Path).ToLowerInvariant() is ".mid" or ".midi")
        {
            notes.Add(new RecordFinding(sound.Name, where, "a MIDI file plays only with the player's SoundFont (without one the game's own music plays)"));
        }
        else
        {
            try
            {
                var clip = AudioClip.Load(sound.Path, 8000);
                if (TimeSpan.FromSeconds((double)clip.Frames / clip.SampleRate) > MaxLength)
                {
                    (used ? problems : notes).Add(new RecordFinding(sound.Name, where, "longer than 30 minutes"));
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException)
            {
                (used ? problems : notes).Add(new RecordFinding(sound.Name, where, e.Message));
            }
        }
        if (!used)
        {
            notes.Add(new RecordFinding(sound.Name, "", "no card of the mod plays it"));
        }
        return (problems, notes);
    }

    /// <summary>How long a sound is, or null when it cannot be read (a MIDI file is rendered only in the game).</summary>
    public static TimeSpan? Length(string path)
    {
        try
        {
            if (Path.GetExtension(path).ToLowerInvariant() is ".mid" or ".midi")
            {
                return null;
            }
            var clip = AudioClip.Load(path, 8000);
            return TimeSpan.FromSeconds((double)clip.Frames / clip.SampleRate);
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            return null;
        }
    }

    /// <summary>The line a card needs in mod.json to show a picture.</summary>
    public static string PictureLine(string name) => $"\"picture\": \"{name}\"";

    /// <summary>The lines a card needs in mod.json to play a sound: as its music, or once from a page's or an option's "do".</summary>
    public static (string Music, string Effect) SoundLines(string name) => ($"\"music\": \"{name}\"", $"\"do\": {{ \"sound\": \"{name}\" }}");
}
