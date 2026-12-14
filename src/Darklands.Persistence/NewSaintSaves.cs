using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Characters;

namespace Darklands.Persistence;

/// <summary>What a saved game needs to know of a played mod's new saint (release 1.3 step R5b): its number now and its id.</summary>
/// <param name="Number">The number the game knows it by now (136 to 159, in load order).</param>
/// <param name="Id">Its id, <c>&lt;mod&gt;:&lt;name&gt;</c>.</param>
public sealed record SavedNewSaint(int Number, string Id);

/// <summary>A new saint a character knows, as the companion file lists it (<c>saints</c>): the character's record and the saint's id.</summary>
public sealed record KnownNewSaint(int Record, string Saint);

/// <summary>
/// The new saints the characters know, in a saved game (release 1.3 step R5b; design note "R5b decisions", question 3). The .SAV never
/// holds one: when a game is saved, the bits of the played mods' new saints are taken out of each character's saint bytes, and the
/// companion file lists each character's new saints by id. Loaded with the mod, each is known again by its number in this game (the
/// mods' load order may have changed); loaded without it, the character does not know it, and the entry is kept for the next save, so
/// the saint is known again once the mod is back.
/// </summary>
/// <remarks>
/// <para>
/// A saint byte's bits 136 to 159 (bytes 17 to 19 of 20) are no saint of the game's, but the original can set some: a card's formula
/// bit for a member past the fifth runs on into the saint bytes (S116, WitchAtYourMercy.SetFormulaBit). A game loaded with mods that add
/// saints sets those bits aside on each character (Character.SetAsideSaintBits; else they would read as the mods' saints), where the
/// witch card's overflow during play also goes, and writes them back unchanged when it is saved, so the original's own bytes survive.
/// </para>
/// <para>Not in the original: the 1.3 mods' new saints. A game without new saints is written and read exactly as before.</para>
/// </remarks>
public static class NewSaintSaves
{
    /// <summary>The first byte of a record's saint bytes past the game's 136 saints (saint 136), and how many there are (136 to 159).</summary>
    private const int ModBytesFrom = 136 / 8, ModBytes = CharacterRecords.SaintBytes - ModBytesFrom;

    // what a loaded game keeps for its next save: the entries of mods not loaded now
    private sealed class Held
    {
        public List<JsonObject> Dormant { get; } = [];
    }

    private static readonly ConditionalWeakTable<GameState, Held> HeldBy = new();

    /// <summary>
    /// Sets aside the bits 136 to 159 of each character's saint bytes, in a game just read from a .SAV, when the played mods add saints:
    /// the game then knows no saint past its own 136 but the mods' (from the companion file), and the next save writes the bits back.
    /// Each roster record's character and the file's copy of it (a party member's stored record) keep their own.
    /// </summary>
    public static void SetAside(GameState state)
    {
        for (var r = 0; r < state.Roster.Characters.Count; r++)
        {
            SetAside(state.Roster.Characters[r]);
            if (state.Roster.StoredRecord(r) is { } stored && !ReferenceEquals(stored, state.Roster.Characters[r]))
            {
                SetAside(stored);
            }
        }
    }

    // one character's bits 136 to 159 moved from its saint bytes to the bits set aside
    private static void SetAside(Character character)
    {
        var bytes = character.Saints.Bytes.AsSpan(ModBytesFrom, ModBytes);
        for (var i = 0; i < ModBytes; i++)
        {
            character.SetAsideSaintBits[i] |= bytes[i];
        }
        bytes.Clear();
    }

    /// <summary>
    /// Takes the new saints out of a saved game just written (<paramref name="sav"/>): each character's bits of <paramref name="saints"/>
    /// are cleared, and each is added to <paramref name="known"/>; then the bits each character holds set aside (read from the .SAV, or
    /// the witch card's overflow during play) are written back. <paramref name="written"/>: the character each file record was written
    /// from (OriginalSaves.Write). Returns the .SAV to write (the same bytes when nothing changed).
    /// </summary>
    public static byte[] InSave(byte[] sav, IReadOnlyList<Character> written, IReadOnlyList<SavedNewSaint> saints, List<KnownNewSaint> known)
    {
        var file = SaveFile.Parse(sav);
        var changed = false;
        for (var r = 0; r < file.Characters.Count; r++)
        {
            var record = file.Characters[r];
            if (record.Length < CharacterRecords.SaintsAt + CharacterRecords.SaintBytes)
            {
                continue;
            }
            var bytes = record.AsSpan(CharacterRecords.SaintsAt, CharacterRecords.SaintBytes);
            foreach (var saint in saints)
            {
                var bit = (byte)(0x80 >> (saint.Number & 7));
                if ((bytes[saint.Number >> 3] & bit) != 0)
                {
                    bytes[saint.Number >> 3] &= (byte)~bit;
                    known.Add(new KnownNewSaint(r, saint.Id));
                    changed = true;
                }
            }
            // the original's own bits past saint 135, as the game read them or the witch card set them
            if (r < written.Count && written[r].SetAsideSaintBits.AsSpan().ContainsAnyExcept((byte)0))
            {
                for (var i = 0; i < ModBytes; i++)
                {
                    bytes[ModBytesFrom + i] |= written[r].SetAsideSaintBits[i];
                }
                changed = true;
            }
        }
        return changed ? file.ToBytes() : sav;
    }

    /// <summary>
    /// The companion file's <c>saints</c>: <c>[ { "record": 2, "saint": "wayside-shrine:st-wayfarer" } ]</c>, the saints the characters
    /// know now, then those of mods not loaded now as they were read (empty when none: the file is written as before).
    /// </summary>
    public static JsonArray ToJson(GameState state, IEnumerable<KnownNewSaint> known, IReadOnlyList<ModMark> active)
    {
        var list = new JsonArray(known.Select(k => (JsonNode)new JsonObject { ["record"] = k.Record, ["saint"] = k.Saint }).ToArray());
        if (HeldBy.TryGetValue(state, out var held))
        {
            foreach (var dormant in held.Dormant.Where(d => active.All(m => m.Id != ModOf((string?)d["saint"]))))
            {
                list.Add(dormant.DeepClone());
            }
        }
        return list;
    }

    /// <summary>
    /// Reads the companion file's <c>saints</c> into a game just loaded: a saint of a mod loaded now is known again by its number in this
    /// game; one of a mod not loaded now is kept for the next save, with a line in <paramref name="notes"/>; one its mod no longer adds
    /// is dropped, with a line. Returns how many are known again.
    /// </summary>
    public static int Restore(JsonArray? saved, GameState state, IReadOnlyList<SavedNewSaint> saints, IReadOnlyList<ModMark> active, List<string> notes)
    {
        var restored = 0;
        foreach (var one in (saved ?? []).OfType<JsonObject>())
        {
            var id = (string?)one["saint"];
            var record = one["record"]?.GetValueKind() == System.Text.Json.JsonValueKind.Number ? (int)one["record"]! : -1;
            if (id is null || record < 0)
            {
                continue;
            }
            if (active.All(m => m.Id != ModOf(id)))
            {
                HeldBy.GetOrCreateValue(state).Dormant.Add((JsonObject)one.DeepClone());
                notes.Add($"record {record} knew the saint {id}; its mod is not loaded, so it is kept for when the mod returns");
                continue;
            }
            if (saints.FirstOrDefault(s => s.Id == id) is not { } saint)
            {
                notes.Add($"record {record} knew the saint {id}, which its mod no longer adds; it is forgotten");
                continue;
            }
            if (record >= state.Roster.Characters.Count)
            {
                notes.Add($"record {record} knew the saint {id}, but the game has no such record; it is forgotten");
                continue;
            }
            state.Roster.Characters[record].Saints.Add(saint.Number);
            // the record the roster keeps for a party member (CHARACTR.TMP's, as the game was loaded) knew it as well
            state.Roster.StoredRecord(record).Saints.Add(saint.Number);
            restored++;
        }
        return restored;
    }

    // the mod of a new record's id ("wayside-shrine" of "wayside-shrine:st-wayfarer")
    private static string? ModOf(string? id) => id?.IndexOf(':') is > 0 and var at ? id[..at] : null;
}
