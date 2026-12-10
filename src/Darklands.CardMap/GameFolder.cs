using Darklands.Content;
using Darklands.Content.Formats.Text;
using Darklands.Core.World;

namespace Darklands.CardMap;

/// <summary>Reads what the joins need from the player's own game folder: places, cities and the message files.</summary>
public static class GameFolder
{
    /// <summary>The places and cities of the player's DARKLAND.LOC and DARKLAND.CTY.</summary>
    public static GameData LoadData(string folder)
    {
        var files = new GameFiles(folder);
        var world = Darklands.Content.GameData.For(files).World;
        var locations = world.CreateLocations();
        var cities = new List<(int, string, int, IReadOnlyDictionary<string, int>, int)>();
        for (var i = 0; i < Location.CityCount && i < locations.Count; i++)
        {
            var city = world.LoadCity(i);
            var shops = Enum.GetValues<CityShop>().Distinct().ToDictionary(s => s.ToString(), city.Shop);
            cities.Add((i, locations[i].Name, city.Contents, shops, city.CitySize));
        }
        return new GameData(
            files.Root,
            [.. locations.Select(l => l.Flags)],
            [.. locations.Select(l => (l.Index, l.Name, l.ArrivalCard, l.EncounterCard))],
            cities);
    }

    /// <summary>Every message file of the player's MSGFILES, by its name without ".MSG", upper case.</summary>
    public static Dictionary<string, MsgCardDocument> LoadMessages(string folder)
    {
        var files = new GameFiles(folder);
        var archive = new MsgFilesArchiveDecoder().Decode(files.Read("MSGFILES"));
        var result = new Dictionary<string, MsgCardDocument>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var key = FileKey(entry.Name);
            if (key.Length == 0 || result.ContainsKey(key))
            {
                continue;
            }
            try
            {
                result[key] = MsgCardDocumentParser.ParseEntryPayload(archive.ReadPayload(entry));
            }
            catch (InvalidDataException)
            {
                // not a card text file
            }
        }
        return result;
    }

    /// <summary>A card's MSG name as the archive is searched for it ("$NoGo00.msg" and "$NoGo00" are the same file).</summary>
    public static string FileKey(string name)
    {
        var n = name.Trim().TrimEnd('\0').ToUpperInvariant();
        while (n.EndsWith(".MSG", StringComparison.Ordinal))
        {
            n = n[..^4];
        }
        return n.TrimEnd('.');
    }
}
