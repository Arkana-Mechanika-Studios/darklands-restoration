namespace Darklands.Core.World;

/// <summary>
/// The read of a city record from DARKLAND.CTY into the working copy <c>city-record</c>, as every
/// reader does it. Skip the count byte and one 0x26E-byte record per preceding city, then read 0x26E bytes from
/// a file just opened. For a city of the file the record is that city's; for a negative number
/// the seek fails and the read starts at the file's beginning (the count byte and most of city
/// 0); past the last city the read returns nothing and the working copy keeps what it held.
/// </summary>
// orig: the city-record read (fseek city * 0x26E + 1, read 0x26E bytes), repeated inline in world-read R043+0x0100 (1462:0100),
// repeated inline in saved-game-read R037+0x8ED4 (1C7D:0D24), city-read R029+0x4E68 (0E76:4E68, CardContext.LoadCity),
// repeated inline in world-map-loop R030+0x02C0 (1462:02C0) and the cards that load a city themselves
// C: fseek to a negative offset fails and leaves the handle at 0; a seek past the end succeeds and the read returns 0 bytes; a read
// that ends at the end of the file fills only its start.
public static class CityFile
{
    /// <summary>The working copy after reading city <paramref name="city"/> over <paramref name="before"/> (null: none yet).</summary>
    public static CityRecord? Read(IGameData data, int city, CityRecord? before)
    {
        if (city is >= 0 and < Location.CityCount)
        {
            return data.LoadCity(city);
        }
        var offset = (long)city * CityRecord.Size + 1;
        var bytes = data.CityFileBytes(offset < 0 ? 0 : offset, CityRecord.Size);
        if (bytes is null || (bytes.Length == 0 && before is null))
        {
            return before;
        }
        var record = before?.ToArray() ?? new byte[CityRecord.Size];
        bytes.CopyTo(record, 0);
        // C: a record kept from before (a read past the file's end) keeps its city: the darkland.dsc read beside it also returns nothing and
        //   leaves city-description (DS:978B) as it was.
        // DIVERGENCE: the record read at the file's start (a negative index: the wilderness, -1) belongs to no city (-1), so its description is
        //   none (city 0's before 1.1.5, see below). The original's city-description is then DARKLAND.DSC bytes 0x200..0x24F: the darkland.dsc stream's fgetc (root 06A1:12DC)
        //   filled its 0x200-byte buffer (the buffer set-up at root 06A1:0AE4 asks for 0x200 bytes), fseek to the negative offset is refused by lseek
        //   (root 06A1:131A tests the sign before any DOS call) after the buffer was dropped, and fread goes on from the handle's place 0x200.
        //   Not shown in play: $PlaceDesc is only in the city-arrival texts ($CityE00/01/03, $Enter00, $Outsi00), shown after the overland
        //   read of that city.
        // C: the original reads the city's record on every arrival (the end of world-map-loop R030+0x02C0); the rewrite reads it when the
        //   working copy is not that city's (GameState.City). Taken as city 0's, the record read at the file's start (a game loaded in the
        //   wilderness) was never read again on arriving in city 0, Groningen: its fields one byte off (no Stadtplatz, no market, a stray
        //   byte before the name, the inn's name garbled; GitHub issue 7). It belongs to no city, so the arrival reads Groningen's own, as the
        //   original does. Our mistake since 0.9.0, fixed in every rule set (1.1.5).
        return new CityRecord(offset < 0 ? -1 : before?.City ?? 0, record);
    }

    /// <summary>
    /// After every battle (a card's and the main loop's) cards-setup reloads the world: the working copy is read again for location-now, so
    /// what place-assign wrote into it (city size, the shops' qualities: LocationRules.Set codes 2..8 and 11) is lost.
    /// </summary>
    // orig: world-read R043+0x0100 (1462:0100) matched, called by cards-setup R043+0x078E (1462:078E) matched after cards-teardown
    //   R043+0x054E freed the old copy; tests: CityReloadTests (the original's shutdown and startup run directly on a city state after
    //   place-assign(location-now, 3, 0x55): city-record is DARKLAND.CTY's record again, local/batch/nmB)
    // DIVERGENCE: at a place past the last city the read returns nothing into the block just allocated, uninitialised memory in the
    //   original; the working copy is kept here (in the wilderness, location-now -1, the read is defined: the file's first bytes, as Read).
    public static void ReloadAfterBattle(GameState s) => s.City = Read(s.Data, s.CurrentLocation, s.City) ?? s.City;
}
