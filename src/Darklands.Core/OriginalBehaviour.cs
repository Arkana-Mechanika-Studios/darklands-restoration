namespace Darklands.Core;

/// <summary>
/// The original game's bugs and quirks that the rules reproduce, in one place. Each flag is
/// off (faithful) by default; setting it applies the obvious fix. Quirks without a flag are
/// reproduced only (listed in the remarks below).
/// </summary>
/// <remarks>
/// Reproduced without a fix flag:
/// <list type="bullet">
/// <item><c>place-query</c> 2..11, 15..35, 40, 41 read the current city record whatever location is asked about; codes 39–41 read the current location.</item>
/// <item><c>place-query</c> codes without a case return the code itself (42 and up, and negative codes: what the original leaves in AX) or 0 for 19, 21, 22, 25, 30 and 36 (there the original returns the caller's BX).</item>
/// <item>Card-visible side effects kept: the overnight healing test leaves the best healer in <c>top-scoring-member</c>/<c>top-value-so-far</c>; the attribute queries' own member (DS:9A44); <c>thunk 09C0:2175</c>'s return is the last event's slot.</item>
/// <item><c>event-datum</c> and the quest/fact queries ignore the DS:00F0 suppression flag; the presence queries honour it.</item>
/// <item>Event scans leave the last visited slot in <c>latest-event</c>; <c>event-here-lengthen</c> leaves −1 or 300 there when it creates an event.</item>
/// <item><c>event-refresh</c> gives a new event its hours literally (9999 is not "forever" there).</item>
/// <item><c>event-delete</c>, <c>place-flags-reset</c> and <c>attribute-overshoot-limit</c> return the AX left over when slot 299 holds the kind; a brew records its place and risk in <c>events[latest-event]</c>.</item>
/// <item>Potion weapon bonuses (kind 0x4A) are never undone at expiry.</item>
/// <item>The daily city politics change sides and measure strengths at the <em>current</em> location, not the event's city.</item>
/// <item><c>carries-item</c>'s formula test reads the formula table at member × 22 + code − 0x5F (other members' formulas for low codes).</item>
/// <item><c>exercise-skill</c> for one member rolls even when the member is absent.</item>
/// <item>The jewelers' guild at night passes the party's lowest Stealth value as the member: record 20's skill byte is the last battle's place action of combatant 11 (<see cref="Rules.RecordOverrun"/>).</item>
/// <item>A member who is the leader but not able is replaced by the first able member only when time passes.</item>
/// <item>Potions above quality 45 take the last arm of their switch and are the weakest; weapon potions add to the bonus byte without limit; Strongedge and Great Power record the pack index.</item>
/// <item>A camp guard's weapon test leaves out Impact Weapons; day jobs needing a second set of buildings are never open.</item>
/// <item>The camp's teacher rows are numbered by teacher events met in the whole log.</item>
/// <item>On the character sheet Ctrl-F2..F5 with the pack open also give the selected item to member (n − 1) (the case falls through).</item>
/// <item>Barter: standing only surcharges and fame never changes a price (integer truncation); in places with flag 8 the price shown and the price paid differ (rnd(10) quality each time).</item>
/// <item>Barter: D drops an item from the <em>leader's</em> pack at the row shown for the bartering member; Ctrl-F1..F5 change the leader only while the shop is open.</item>
/// <item>Item store: an entry's count is a byte (the 256th item of a kind wraps it to 0); an emptied store is forgotten by the place but stays in the store table; the screen's list positions persist between visits.</item>
/// <item>Loot: found florins are dropped and groschen and pfennigs are capped at 10; a full pile (45 entries) or a full pack loses the item moved; a dead leader is replaced by the first slot that is not dead (even an empty one).</item>
/// <item>Character generator: Esc from the childhood attributes returns to the background list at age 15, where a row then serves the adult occupation of that number.</item>
/// <item>Character generator: saints are set with bit <c>1 &lt;&lt; (n % 8)</c> but read with <c>0x80 &gt;&gt; (n % 8)</c> (the saint learned is mirrored in its byte); a second formula of a potion increments its byte (grade 1 becomes grade 2).</item>
/// <item>"Create a new party" fills only four of the five party slots; a slot keeps its figure colours whoever joins it; heraldry changed in the party is lost when the member leaves it.</item>
/// <item>Packs are 64 entries with a signed count: deleting leaves stale entries, <c>item-keep-percent</c> on an empty pack makes the count −1 and the next item added goes to the entry before the pack (the previous member's last entry).</item>
/// <item>The member data of segment 2E38 is addressed as the original lays it out: <c>carries-item</c>'s formula byte and <c>member-flag-set</c>(−1) reach the packs, formula and saint tables around (<c>Party.MemoryByte</c>).</item>
/// <item>Rows past the end of the barter, item store and loot screens' pack lists, and of the item store list, act on the stale entries there (the store's working table keeps what earlier stores left in this run).</item>
/// <item><c>place-standing-adjust</c>(−1) (the open country) reads a null record: one chance drawn, nothing changed.</item>
/// </list>
/// Not reproduced (the original reads undefined memory): a loot pile row past the last entry (the
/// pile's buffer is a fresh DOS block whose tail is freed battle memory), empty event slots in scans,
/// the quest getters without a quest, handler 3's write through an undefined slot, and member −2's skill in
/// <c>skill-temporary-drop</c> (taken as 0 here).
/// </remarks>
public sealed class OriginalBehaviour
{
    // the flags by index of RuleTable (the switch register's order): the properties below are reads of this table
    private readonly bool[] _on = new bool[RuleTable.Flags.Count];
    // the flags set by hand (developer mode's "rule" command, loader question 7): the game plays as Custom, and a saved game records them
    private readonly bool[] _byHand = new bool[RuleTable.Flags.Count];
    private static readonly HashSet<string> Reported = new(StringComparer.Ordinal);

    /// <summary>Where an unknown key is reported, once a key (from a newer save or a typo in the settings): System.Diagnostics.Trace by default (a host sets its own log).</summary>
    public static Action<string> ReportUnknown { get; set; } = message => System.Diagnostics.Trace.TraceWarning(message);

    /// <summary>The faithful game: every bug as in the original.</summary>
    public static OriginalBehaviour Faithful => new();

    /// <summary>The flags a preset turns on (switches.csv's presets column, through <see cref="RuleTable"/>); Faithful turns none on.</summary>
    public static OriginalBehaviour Of(RulePreset preset)
    {
        var behaviour = new OriginalBehaviour { Preset = preset };
        for (var i = 0; i < RuleTable.Flags.Count; i++)
        {
            behaviour._on[i] = RuleTable.Flags[i].In(preset);
        }
        return behaviour;
    }

    /// <summary>The preset this set was made from (Faithful for <c>new()</c>); flags turned on or off since are <see cref="Differences"/>.</summary>
    public RulePreset Preset { get; private init; }

    /// <summary>The flags whose state differs from <see cref="Preset"/>'s, by register id, with their state here (what a saved game records beside the preset).</summary>
    public IReadOnlyList<(string Id, bool On)> Differences()
    {
        var list = new List<(string, bool)>();
        for (var i = 0; i < RuleTable.Flags.Count; i++)
        {
            if (_on[i] != RuleTable.Flags[i].In(Preset))
            {
                list.Add((RuleTable.Flags[i].Id, _on[i]));
            }
        }
        return list;
    }

    /// <summary>Whether this set turns on the same flags as <paramref name="other"/> (whatever presets they were made from).</summary>
    public bool SameFlags(OriginalBehaviour other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return _on.AsSpan().SequenceEqual(other._on);
    }

    /// <summary>The player's reference set, <see cref="RulePreset.Original"/>: the same flags as <see cref="DataSafe"/>.</summary>
    public static OriginalBehaviour Original => Of(RulePreset.Original);

    /// <summary>Whether the flag with register id <paramref name="key"/> (<c>fix.&lt;area&gt;.&lt;name&gt;</c>) is on; an unknown key is reported once and is off.</summary>
    public bool IsOn(string key)
    {
        var index = RuleTable.IndexOf(key);
        if (index < 0)
        {
            Unknown(key);
            return false;
        }
        return _on[index];
    }

    /// <summary>Turns the flag with register id <paramref name="key"/> on or off; an unknown key is reported once and changes nothing.</summary>
    public void Set(string key, bool on)
    {
        var index = RuleTable.IndexOf(key);
        if (index < 0)
        {
            Unknown(key);
            return;
        }
        _on[index] = on;
    }

    /// <summary>The class of switch a player may set by hand: a gameplay fix or restoration. The data-safety and drawing fixes stay as every preset has them.</summary>
    public const string HandSettableClass = "gameplay";

    /// <summary>
    /// Sets a gameplay switch by hand (developer mode's console command <c>rule &lt;id&gt; on|off</c>, loader question 7): the game then plays
    /// as Custom, and its saves record the switch as set by hand. Null when done; else why not (an unknown id, a data-safety or drawing
    /// fix, which no game turns off).
    /// </summary>
    // Not in the original: the Custom rules (release 1.3 step L3).
    public string? SetByHand(string key, bool on)
    {
        var index = RuleTable.IndexOf(key);
        if (index < 0)
        {
            return $"no switch has the id \"{key}\" (docs/faithfulness/SWITCHES.md lists them)";
        }
        if (RuleTable.Flags[index].Class != HandSettableClass)
        {
            return $"{key} is a {RuleTable.Flags[index].Class} fix, which every game keeps; only gameplay switches can be set by hand";
        }
        _on[index] = on;
        _byHand[index] = true;
        return null;
    }

    /// <summary>Marks a flag as set by hand without changing its state (a saved game's record read again); an unknown key changes nothing.</summary>
    public void MarkSetByHand(string key)
    {
        if (RuleTable.IndexOf(key) is var index and >= 0)
        {
            _byHand[index] = true;
        }
    }

    /// <summary>The register ids of the flags set by hand, in the register's order (empty: the game plays its preset's rules).</summary>
    public IEnumerable<string> SetByHandIds => RuleTable.Flags.Where((_, i) => _byHand[i]).Select(rule => rule.Id);

    /// <summary>Whether any switch is set by hand: the game plays as Custom (loader question 7).</summary>
    public bool IsCustom => _byHand.Contains(true);

    /// <summary>
    /// The rules' name for the log and the settings screen: the preset's, or "Custom (Fixed, 2 switches set by hand)" when switches are set
    /// by hand.
    /// </summary>
    public string Title
    {
        get
        {
            var count = _byHand.Count(b => b);
            return count == 0 ? RulePresets.Title(Preset) : $"Custom ({RulePresets.Title(Preset)}, {count} switch{(count == 1 ? "" : "es")} set by hand)";
        }
    }

    /// <summary>The register ids of the flags that are on, in the register's order.</summary>
    public IEnumerable<string> On => RuleTable.Flags.Where((_, i) => _on[i]).Select(rule => rule.Id);

    private static void Unknown(string? key)
    {
        bool first;
        lock (Reported)
        {
            first = Reported.Add(key ?? "");
        }
        if (first)
        {
            ReportUnknown($"rules: unknown switch '{key}' ignored");
        }
    }

    /// <summary>
    /// The faithful game with the data-safety fixes on: the original's bugs that damage the player's data (saved games, the item
    /// stores in CACHE.TMP) or end the program in play (the game since the last save lost, as a load crash loses it) are fixed, every
    /// other quirk stays. The fixed files are still read by the original. The player's game
    /// uses this; future data-safety fixes go here, and besides them only the evident display fixes the user chose for every player
    /// game (<see cref="FixRosterFigurePreview"/>, <see cref="FixPartyInfoBattleCycles"/>, <see cref="FixSheetSkillValueColumn"/>,
    /// <see cref="FixPartyInfoTownHover"/>, <see cref="FixPointerHotSpotAfterTheMap"/>, <see cref="FixCreationFigurePreview"/>,
    /// <see cref="FixSheetDropFigure"/>, <see cref="FixSheetPanelLeftovers"/>, <see cref="FixSheetDragHighlight"/>).
    /// It is the <see cref="RulePreset.Original"/> preset: the flags whose presets in switches.csv include it.
    /// </summary>
    public static OriginalBehaviour DataSafe => Of(RulePreset.Original);

    /// <summary>
    /// Leaving an item store that already has a stored list rewrites CACHE.TMP with a 101-byte header over the 198-byte header's
    /// offsets, copying the other stores from the wrong place (heap bytes, store data lost or garbled); fixed: the file is laid out
    /// as a game's file is, every store kept (the compact layout of <see cref="FixCacheStoreLimit"/>).
    /// </summary>
    // orig: stash-store R035+0x1468 (1462:1468), data safety, data-damaging; the clean layout is saved-game-read R037+0x4184 (0x63, 0, 0x62 zero words) with stash-store(-1) appending after it
    public bool FixInnCacheRewrite { get => _on[RuleTable.FixInnCacheRewrite]; set => _on[RuleTable.FixInnCacheRewrite] = value; }

    /// <summary>
    /// The 99th item store's offset is written over the first store's count byte and first item, so the file is damaged
    /// (the original also reads, appends and rewrites only a small offset table correctly); fixed: the file is laid out compactly
    /// (a 126-byte table, at most 62 stores, at most 127 entries a store, stores no place refers to dropped and the rest renumbered)
    /// and Put at a place that would need more is refused, the item staying in the pack.
    /// </summary>
    // orig: stash-store R035+0x1468 (1462:1468), the append at R035+0x1532 and the rewrite at R035+0x15A2 (cbw R035+0x1615), data safety, data-damaging
    public bool FixCacheStoreLimit { get => _on[RuleTable.FixCacheStoreLimit]; set => _on[RuleTable.FixCacheStoreLimit] = value; }

    /// <summary>The item stores are laid out compactly and Put is limited (either of <see cref="FixInnCacheRewrite"/>, <see cref="FixCacheStoreLimit"/>).</summary>
    public bool CompactCache => FixInnCacheRewrite || FixCacheStoreLimit;

    /// <summary>
    /// The save writer leaves out the record of a party slot whose status is 0 but writes the full record count, so the file is
    /// short and the original can crash loading it (the Wild Hunt's victim causes it); fixed: every roster record is written.
    /// </summary>
    // orig: save writer R037+0x2ACE (1462:2ACE), data safety, data-damaging
    public bool FixSaveWriterSkipsEmptySlots { get => _on[RuleTable.FixSaveWriterSkipsEmptySlots]; set => _on[RuleTable.FixSaveWriterSkipsEmptySlots] = value; }

    /// <summary>
    /// A member who leaves the party through <c>party-leave</c> (gone away, sent off by a card) has only the 0x80-byte member record
    /// written back to CHARACTR.TMP: the saints, formulas and pack entries there stay as the file last had them (the member joined, the
    /// game was loaded) while the item count is the member's own, so on rejoining the member has the old saints, formulas and items
    /// (what was learned or gained since is lost; a count above the old list's brings stale or empty entries); fixed: the whole record
    /// is written.
    /// </summary>
    // orig: party-leave R037+0x3B58 (1462:3B58), data safety, data-damaging
    public bool FixLeavingMemberRecordTail { get => _on[RuleTable.FixLeavingMemberRecordTail]; set => _on[RuleTable.FixLeavingMemberRecordTail] = value; }

    /// <summary>
    /// A saved game cut short (a file that ends inside the header and party block, a record or the location table its own counts say it
    /// holds: copied badly, a full disk) is loaded all the same: the original reads what the file still holds and goes on from what the
    /// missing bytes leave in its buffers, so the game that results is garbage (a party without members, the places zeroed) or the
    /// program ends back in DOS ("pics\shield.pic: No such file or directory" from a header cut at 0 or 96 bytes). Fixed: the load is refused before anything changes and a notice says so (the load screen or
    /// the start screen stays); a file that holds all its records, whatever its cache or its battle file, loads as before.
    /// </summary>
    // orig: saved-game load R037+0x8ED4 (1C7D:0D24): each _dos_read of the header, party block, records and location block ignores a short count (checked in the emulated original: header cut at 0 or 96 bytes ends in DOS, cut at 512 or 9374 plays on)
    public bool FixDamagedSavedGame { get => _on[RuleTable.FixDamagedSavedGame]; set => _on[RuleTable.FixDamagedSavedGame] = value; }

    /// <summary>
    /// A saved game whose header holds what no game has (edited by hand or by another tool: a month above 11, a day above 31, an hour above
    /// 23, location-now outside the places, a location table shorter than the game's places) is loaded all the same: the original reads past
    /// its tables where they are indexed (the month names, the days per month, the place records), and the rewrite stops with an exception
    /// in the code that indexes (a card, the party information, a trade). Fixed: the load is refused before anything changes and a notice
    /// says so, as for a damaged file (<see cref="FixDamagedSavedGame"/>); every saved game play writes loads as before.
    /// </summary>
    // orig: saved-game load R037+0x8ED4 (1C7D:0D24): the date, location-now and the location table are read with no check (card fuzz: a month
    //   of 12 read past the month table in the original, an IndexOutOfRange in the rewrite); data safety, a crash
    public bool FixImpossibleSavedGame { get => _on[RuleTable.FixImpossibleSavedGame]; set => _on[RuleTable.FixImpossibleSavedGame] = value; }

    /// <summary>
    /// The inn's roster ("reform your party"): an arrow key onto a row past the figure list (row 4 or later with the game's four figure
    /// pictures) whose character is in the party loads "pics\small.pic", which does not exist, and the program ends (exit 99, the C
    /// library's "No such file or directory"): the game since the last save is lost. Fixed: nothing is drawn and the roster goes on.
    /// </summary>
    // orig: R038+0x02F8 (the arrows, R038+0x045F..0x04CA): "pics\" (DS:4A3D) + the 4-byte entry DS:E7E2 + 4 x DS:E7DA + "small.pic" (DS:4A43),
    //   root 0617:045C, whose opener root 0617:000E ends the program on a missing file (root 0617:067E: mode 3, perror, exit(99)); data safety, a crash
    public bool FixRosterMissingFigure { get => _on[RuleTable.FixRosterMissingFigure]; set => _on[RuleTable.FixRosterMissingFigure] = value; }

    /// <summary>
    /// The inn's roster ("reform your party"): the colour keys 1, 2, 3 act on the party slot whose roster entry equals the highlighted ROW
    /// number, not on the row's character (as Heraldry and Select Character Image do): once a record before a member is not listed (a
    /// character left at another inn), a colour key changes another member's figure colours, which the saved game keeps, or nobody's.
    /// Fixed: the highlighted row's own character's colours change (none on a row without a character).
    /// </summary>
    // orig: R038+0x02F8 keys 0x231 / 0x332 / 0x433 (R038+0x127F, 0x1807, 0x1E87: the five slots' ids compared with DS:E7DA itself); the
    //   part's bytes written into the slot's colours (segment DS:7ED2 + 0x33FC + 0x18 x slot); measured: vis10 roster-colour; data safety, data-damaging
    public bool FixRosterColourRow { get => _on[RuleTable.FixRosterColourRow]; set => _on[RuleTable.FixRosterColourRow] = value; }

    /// <summary>
    /// The inn's roster ("reform your party"): the highlight goes down to as many rows as the roster has characters, listed here or not,
    /// and a row the list did not fill keeps the character an earlier list left there (the first character before any list): Heraldry
    /// and Select Character Image on such an empty row change that character's shield or figure, which the saved game keeps, if the
    /// character is in the party. Fixed: nobody's changes on a row without a character.
    /// </summary>
    // orig: R038+0x02F8 keys 0x2348 (R038+0x0EB7) and 0x1F53 (R038+0x1083): the five slots' ids compared with DS:8D06[DS:E7DA]; the list
    //   R038+0x23EC writes DS:8D06 only for the rows it lists and sets DS:E7DC to the number of records (R038+0x259D); measured: vis10
    //   roster-stale; data safety, data-damaging
    public bool FixRosterStaleRow { get => _on[RuleTable.FixRosterStaleRow]; set => _on[RuleTable.FixRosterStaleRow] = value; }

    /// <summary>
    /// The inn's roster's figure preview shows the wrong figure in the wrong place: Up, Left and Right draw it at the bottom of the
    /// party column, which is never cleared (each figure lands over the earlier ones); Down draws it below the commands; the picture is
    /// the figure list's entry of the highlighted ROW number, in the colours of the member whose slot holds that number; a click on a
    /// row moves only the highlight. Fixed (an evident display fix the user chose for every player game): the highlighted character's
    /// own figure in its own colours, in one place at the bottom of the party column, the previous one cleared, shown when the roster
    /// opens and after an arrow, a click, Add, Select Image and the colour keys; nothing for a character not in the party.
    /// </summary>
    // orig: R038+0x02F8 keys 0x4800/0x4B00/0x4D00 (draw at (0x0C, 0xA4), R038+0x05AD..0x05B9) and 0x5000 (draw at (0x46, 0xA5)); only
    //   (0x46, 0xA5, 0x23 x 0x23) is copied back (R038+0x0396 / 0x061E); the name DS:E7E2 + 4 x DS:E7DA (the row); the colours of the slot
    //   whose id equals DS:E7DA; R038+0x0000's list click moves only the highlight; measured: vis10 roster-figure (11 shots at 0 px)
    public bool FixRosterFigurePreview { get => _on[RuleTable.FixRosterFigurePreview]; set => _on[RuleTable.FixRosterFigurePreview] = value; }

    /// <summary>
    /// The party information (F6, or the battle bar's Party Info) opened in a battle shows its picture's colours with the battle's
    /// palette cycles still turning over colours 16..30: the battle's water and fire colours flash over the screen until it closes.
    /// Fixed (an evident display fix, as the load screen's own stop of the cycles): the cycles are held while the screen is open and
    /// run again when the battle is back.
    /// </summary>
    // orig: the F6 hot key (root 0000, key 0x4000 with DS:987F == 1) and the battle bar's item call the overlay vector 09C0:185B, which
    //   is the party information screen itself (R034+0x0EE6): its background, R034+0x11BC, loads pics\ptystats.pic with its palette
    //   (palette-load, root 0410:0364) and nothing stops the cycles (root 047C:040B) or clears DS:07D8, so the timer's frame work
    //   (root 047C:000A -> 047C:042A) writes the battle's ranges at their next steps. The load screen stops them (R037+0x8400..0x8426)
    public bool FixPartyInfoBattleCycles { get => _on[RuleTable.FixPartyInfoBattleCycles]; set => _on[RuleTable.FixPartyInfoBattleCycles] = value; }

    /// <summary>
    /// The character sheet's closed skill boxes print the values of the third group (Healing to Woodwise) three pixels left of the
    /// two groups above (x 0x109, the box's x + 3, where the others print at 0x10C), so its column of numbers stands out of line.
    /// Fixed (an evident display fix, every player game, GitHub issue 4): at 0x10C as the others.
    /// </summary>
    // orig: R031+0x39C6 box 7 prints "%02d" (DS:2EED) at the box's x + 3; boxes 4 and 5 at 0x10C (DS:2E73, DS:2E95); measured: the
    //   original's own sheet frame of vis10 comm-inn (live) is byte-identical to the Faithful C#'s
    public bool FixSheetSkillValueColumn { get => _on[RuleTable.FixSheetSkillValueColumn]; set => _on[RuleTable.FixSheetSkillValueColumn] = value; }

    /// <summary>
    /// The party information's small map reveals the town under the pointer with another scale than the party marker's and a few
    /// pixels off the pointer, while the towns' dots are drawn by hand in the picture: the place that reveals a town drifts off its
    /// dot (Erfurt and Wien are missed). Fixed (an evident display fix, every player game, GitHub issue 8): the dots are found in the
    /// picture and the town whose dot is under the tip of the hand is shown.
    /// </summary>
    // orig: R034+0x0EE6 seeks R034+0x1A86 (the town within 10 of the map's distance) at (x - 3, y + 3) of the map, x × 327 / 118,
    //   y × 931 / 106, where R034+0x19D0 places the marker at 116x / 327, 106y / 931; the dots are pics\ptystats.pic's own
    public bool FixPartyInfoTownHover { get => _on[RuleTable.FixPartyInfoTownHover]; set => _on[RuleTable.FixPartyInfoTownHover] = value; }

    /// <summary>
    /// The travel map sets the pointer's hot spot to (5, 0) and no screen after it puts it back, so on the cards, in the camp and in
    /// the shops after the map the hand is drawn 5 pixels left of where the mouse acts: a line lights while the hand stands beside its
    /// end. Fixed (an evident display fix, every player game, GitHub issue 11): off the map the hand is drawn where the mouse acts.
    /// What the game computes from the hot spot (a Shift hint's leftover chance) is unchanged.
    /// </summary>
    // orig: pointer-shape-set(5, 0, DS:9C42) at world-map-start R030+0x0242, never undone by the card engine (R043), the camp (R036),
    //   the inn or the shops (GameUi.PointerHotSpot)
    public bool FixPointerHotSpotAfterTheMap { get => _on[RuleTable.FixPointerHotSpotAfterTheMap]; set => _on[RuleTable.FixPointerHotSpotAfterTheMap] = value; }

    /// <summary>
    /// Party creation's figure (bottom of the party column) follows only the arrow keys: a click on a name in the list moves the
    /// highlight and leaves the figure of the character highlighted before, and Delete from the Party and Kill Character leave the
    /// figure of the character just taken out until the next arrow key. Fixed (an evident display fix, every player game, GitHub
    /// issue 17): after a click, Delete and Kill the figure shown is the highlighted character's, nothing when it is not in the party.
    /// What the colour keys change is untouched: the shared figure colours are loaded by the arrows only, as in the original.
    /// </summary>
    // orig: R037+0x0444 arrows (0x4800/0x4B00/0x4D00/0x5000) copy back (0x0A, 0xA5) and draw the figure; R037+0x0000's list click,
    //   D (R037+0x0EF1) and K (R037+0x126B, R037+0x4048) redraw only the highlight, the party row and the list (CharacterCreationScreen)
    public bool FixCreationFigurePreview { get => _on[RuleTable.FixCreationFigurePreview]; set => _on[RuleTable.FixCreationFigurePreview] = value; }

    /// <summary>
    /// The character sheet with the Pack open: D drops the lit stack and draws the figure again, but the sheet kept under the Pack is
    /// not brought up to date, so closing the Pack shows it as it was before the drop (a dropped worn item still on the figure until
    /// the sheet is drawn again). Fixed (an evident display fix, every player game, senner007's GitHub PR 16): it is saved again after
    /// the drop, as after a give, and closing shows the member as they now are.
    /// </summary>
    // orig: R031+0x185E (D) jumps from R031+0x192B to R031+0x17A6, past the panel rect's new save (047C:04D5 at R031+0x1796, DS:867A)
    //   that the give to a member makes (CharacterSheetScreen)
    public bool FixSheetDropFigure { get => _on[RuleTable.FixSheetDropFigure]; set => _on[RuleTable.FixSheetDropFigure] = value; }

    /// <summary>
    /// The character sheet's scrolls (the Pack, Formulae, Saints) are unrolled on the back page over the screen saved under them,
    /// text included, and that screen stays in the back page: the equipment and load boxes, copied from the back page and written
    /// again after a ready, unready, drop, give or drink, come back over old letters (the first letter of the equipment box, the load
    /// box after the tall Saints scroll), and the equipment box loses its frame's top line. Fixed (an evident display fix, every
    /// player game, senner007's GitHub issue 18): the back page is given back its clean background after the unroll, and the sheet
    /// under an open scroll is brought up to date as the Comfort interface does (the figure in its niche, the equipment box with its
    /// frame kept).
    /// </summary>
    // orig: R031+0x2749 saves the panel rect (047C:04D5, DS:867A); R031+0x2815 (each unroll piece), R031+0x1999 (A), R031+0x1A50 (U)
    //   draw it onto the back page; R031+0x1B21 copies box 6 back from it (CharacterSheetScreen)
    public bool FixSheetPanelLeftovers { get => _on[RuleTable.FixSheetPanelLeftovers]; set => _on[RuleTable.FixSheetPanelLeftovers] = value; }

    /// <summary>
    /// The character sheet's Pack: a stack dragged to another line moves there, but the highlight stays on the line it was picked
    /// from, now another stack, and U, A, D and P act on that one. Fixed (an evident display fix, every player game, senner007's
    /// GitHub issue 18): the highlight follows the moved stack, and the keys act on it.
    /// </summary>
    // orig: R031+0x1E42 (the list click): item-relocate (18E7:10D2) at R031+0x2044, the list redrawn (R031+0x25DE) at R031+0x204F;
    //   nothing writes the box's lit line (its record +0x0B) between them (CharacterSheetScreen)
    public bool FixSheetDragHighlight { get => _on[RuleTable.FixSheetDragHighlight]; set => _on[RuleTable.FixSheetDragHighlight] = value; }

    /// <summary>
    /// A saved game whose two party slots name one character record: the load reads the record into the first slot only, the second
    /// keeps a shield letter of 0, and the load screen's shield pictures then ask for "pics\shield.pic", which does not exist: the program
    /// ends (exit 99). Fixed: the game goes on with that slot empty (its id kept, so the save is written back as it was).
    /// </summary>
    // orig: saved-game-read R037+0x8ED4 (R037+0x96BE..0x96D3), the load screen R037+0x84BA (R037+0x86DA..0x8754 "pics\shield<letter>.pic"
    //   for every slot whose id is not -1), measured live: lockstep session carry-dup-resave (synthetic save dup01), program exit 99 at
    //   R037+0x84BA+0x29F; data safety, a load crash
    public bool FixLoadTwoSlotsOneRecord { get => _on[RuleTable.FixLoadTwoSlotsOneRecord]; set => _on[RuleTable.FixLoadTwoSlotsOneRecord] = value; }

    /// <summary>
    /// Alt-Q read by the travel map's own key look frees the map's row and cell buffers before it asks "Quit to DOS?"; after "no" the
    /// map goes on without them, and the next free of one (a second Alt-Q, the camp, a portrait click, leaving the map) frees a buffer
    /// already freed: the memory manager ends the program ("M - Buffer dealloc error", "S - ...", "Map - ...", exit 0). Fixed: the map
    /// keeps its buffers.
    /// </summary>
    // orig: R030+0x0FD8..0x101B, then R030+0x0F06 (camp), R030+0x031F (portrait), R030+0x026C (map exit) (root 05BA:00C2 with handle 0: root 044A:0164 fails, root 0000:1354, DOS function 9, exit(0));
    //   measured: session tk-map-altq-twice (local/batch/mapquit); data safety, a crash
    public bool FixMapQuitFreedBuffers { get => _on[RuleTable.FixMapQuitFreedBuffers]; set => _on[RuleTable.FixMapQuitFreedBuffers] = value; }

    /// <summary><c>event-advance</c> with "add" on a new event leaves 2 × value; fixed: the value.</summary>
    public bool FixNewEventAddDoubles { get => _on[RuleTable.FixNewEventAddDoubles]; set => _on[RuleTable.FixNewEventAddDoubles] = value; }

    /// <summary><c>stat-cap-assign</c> ignores its 0..99 limit; fixed: the limit applies.</summary>
    public bool FixSetAttributeMaximumLimit { get => _on[RuleTable.FixSetAttributeMaximumLimit]; set => _on[RuleTable.FixSetAttributeMaximumLimit] = value; }

    /// <summary><c>member-top-skill</c> always reports skill 6; fixed: the best skill's number.</summary>
    public bool FixBestWeaponSkillNumber { get => _on[RuleTable.FixBestWeaponSkillNumber]; set => _on[RuleTable.FixBestWeaponSkillNumber] = value; }

    /// <summary>The attribute-sum queries record 2 × a; fixed: a + b.</summary>
    public bool FixAttributeSums { get => _on[RuleTable.FixAttributeSums]; set => _on[RuleTable.FixAttributeSums] = value; }

    /// <summary><c>place-hostile</c>'s unrest test has its arguments swapped; fixed: unrest here.</summary>
    public bool FixHostileUnrestTest { get => _on[RuleTable.FixHostileUnrestTest]; set => _on[RuleTable.FixHostileUnrestTest] = value; }

    /// <summary><c>place-assign</c> 6 and 11 write each other's shop; fixed: the shop <c>place-query</c> reads.</summary>
    public bool FixShopSetSwap { get => _on[RuleTable.FixShopSetSwap]; set => _on[RuleTable.FixShopSetSwap] = value; }

    /// <summary><c>place-assign</c> 37 overwrites every occupied slot; fixed: the list shifts.</summary>
    public bool FixRecordedListShift { get => _on[RuleTable.FixRecordedListShift]; set => _on[RuleTable.FixRecordedListShift] = value; }

    /// <summary><c>give-item-record-form</c>(−2) gives each member the items twice; fixed: once.</summary>
    public bool FixPartyItemsAddedTwice { get => _on[RuleTable.FixPartyItemsAddedTwice]; set => _on[RuleTable.FixPartyItemsAddedTwice] = value; }

    /// <summary>
    /// A temporary boost owned by −2 (the whole party) is never taken back at expiry (the
    /// presence test reads the byte before the member records); fixed: taken back from everybody.
    /// </summary>
    public bool FixEverybodyBoostsUndone { get => _on[RuleTable.FixEverybodyBoostsUndone]; set => _on[RuleTable.FixEverybodyBoostsUndone] = value; }

    /// <summary>
    /// <c>member-flag-set</c>(−1) does not resolve the leader: the saint is not learned and member
    /// 4's formula bytes get the bit; fixed: the leader learns it.
    /// </summary>
    public bool FixSaintLearnedByLeader { get => _on[RuleTable.FixSaintLearnedByLeader]; set => _on[RuleTable.FixSaintLearnedByLeader] = value; }

    /// <summary>
    /// St.Cecilia's standing goes to <c>location-now</c> even in the open country (−1: a null record,
    /// nothing changes), where the other saints take the nearest city; fixed: the nearest city.
    /// </summary>
    public bool FixSaintStandingInOpenCountry { get => _on[RuleTable.FixSaintStandingInOpenCountry]; set => _on[RuleTable.FixSaintStandingInOpenCountry] = value; }

    /// <summary>
    /// A saint's weapon-skill boost (<c>gear-bonus-sums</c>) for a prayer for the party (−1) looks up
    /// the equipped weapons of the record before the members' (menu-bar words), finds none and
    /// changes nothing; fixed: the leader's weapons.
    /// </summary>
    public bool FixSaintWeaponSkillsForParty { get => _on[RuleTable.FixSaintWeaponSkillsForParty]; set => _on[RuleTable.FixSaintWeaponSkillsForParty] = value; }

    /// <summary><c>item-keep-percent</c> starts one past the last stack; fixed: at the last stack.</summary>
    public bool FixKeepItemsOffByOne { get => _on[RuleTable.FixKeepItemsOffByOne]; set => _on[RuleTable.FixKeepItemsOffByOne] = value; }

    /// <summary><c>item-grade-flags</c> tests item 0's flags; fixed: each stack's.</summary>
    public bool FixItemQualityByFlags { get => _on[RuleTable.FixItemQualityByFlags]; set => _on[RuleTable.FixItemQualityByFlags] = value; }

    /// <summary>
    /// <c>skill-temporary-drop</c>(−2) boosts everybody once per present member; and
    /// <c>stat-temporary-boost</c>(−2) stops at a member above the boost and carries the reduced
    /// boost on. Fixed: each present member gets the boost once.
    /// </summary>
    public bool FixWholePartyBoosts { get => _on[RuleTable.FixWholePartyBoosts]; set => _on[RuleTable.FixWholePartyBoosts] = value; }

    /// <summary><c>battle-driver</c> adds the party seed to a location seed twice; fixed: once.</summary>
    public bool FixBattleSeed { get => _on[RuleTable.FixBattleSeed]; set => _on[RuleTable.FixBattleSeed] = value; }

    /// <summary>The fame cost sets fame to cost − fame; fixed: fame − cost.</summary>
    public bool FixFameCost { get => _on[RuleTable.FixFameCost]; set => _on[RuleTable.FixFameCost] = value; }

    /// <summary>
    /// <c>groups-repair</c> drops every enemy group after the first empty one (it shifts the groups
    /// but keeps testing the stale counter); fixed: only empty groups are dropped.
    /// </summary>
    public bool FixEnemyGroupCompaction { get => _on[RuleTable.FixEnemyGroupCompaction]; set => _on[RuleTable.FixEnemyGroupCompaction] = value; }

    /// <summary>
    /// Changing a camp activity gives back an unfinished brew's ingredients from all five
    /// ingredient slots, so an empty slot adds an empty stack of item 0; fixed: only the
    /// formula's ingredients.
    /// </summary>
    public bool FixUnbrewEmptyIngredientSlots { get => _on[RuleTable.FixUnbrewEmptyIngredientSlots]; set => _on[RuleTable.FixUnbrewEmptyIngredientSlots] = value; }

    /// <summary>
    /// Changing a camp activity looks for the member's brews from event slot (number of formulas) up, not from slot 0, so it
    /// finds none in a game with fewer events and the brew goes on; fixed: every slot is scanned.
    /// </summary>
    public bool FixCallOffScansEveryEvent { get => _on[RuleTable.FixCallOffScansEveryEvent]; set => _on[RuleTable.FixCallOffScansEveryEvent] = value; }

    /// <summary>
    /// The shop stock test reads the city size from an uninitialised stack slot, so the first
    /// item and the item after each of the first four goods use the stock table's row 1; fixed:
    /// always the city size − 1.
    /// </summary>
    public bool FixShopStockSize { get => _on[RuleTable.FixShopStockSize]; set => _on[RuleTable.FixShopStockSize] = value; }

    /// <summary>
    /// <c>cloud-on-line-test</c> loops to the cloud count inclusive, so the slot after the last
    /// effect cloud (an old cloud's copy) still blocks shots; fixed: only the clouds there are.
    /// </summary>
    public bool FixCloudLineOneTooMany { get => _on[RuleTable.FixCloudLineOneTooMany]; set => _on[RuleTable.FixCloudLineOneTooMany] = value; }

    /// <summary>
    /// With the party split over two levels and the game paused, the U key's stairs order copies entry [selected] of the member
    /// table DS:C8B2 into DS:C77E whoever is selected; with nobody selected (−1) it copies the byte before the first entry,
    /// DS:C8B1 into DS:C77D. Fixed: nothing is copied without a selection. (Nothing visible reads those two bytes: harmless.)
    /// </summary>
    // orig: R016+0x014E (1EF8:014E), the copy at R016+0x0165..0x0169, no test of DS:A6B2
    public bool FixStairsKeyWithoutSelection { get => _on[RuleTable.FixStairsKeyWithoutSelection]; set => _on[RuleTable.FixStairsKeyWithoutSelection] = value; }

    /// <summary>
    /// Esc with nobody selected (paused, outside order mode) writes the Following bit to flags[−1]'s high byte, which is the pause
    /// byte DS:A695: with DS:D6EA = 1 it becomes 0x11, which the tests for "paused" (== 1) and for "running" (== 0) both refuse
    /// (the battle's tests of it are mixed: Space then resumes, the AI and melee stay frozen). Fixed: no Following bit is written.
    /// </summary>
    // orig: R016+0x13D4 (1EF8:13D4), the xor at R016+0x13F9 with bx = −2
    public bool FixEscapeWithoutSelectionPauseByte { get => _on[RuleTable.FixEscapeWithoutSelectionPauseByte]; set => _on[RuleTable.FixEscapeWithoutSelectionPauseByte] = value; }

    /// <summary>
    /// The loot screen's D after a battle skips a party slot "gone through an exit" by reading the combat floor table (bytes, one a
    /// combatant) as words at twice the slot: a member who left the battlefield is not skipped (his items can be shared to him), and
    /// slot s is skipped, with the "can't view" message, only when combatant 2s's floor is -99 and combatant 2s + 1's is -1. Fixed:
    /// the slot's own floor byte is tested.
    /// </summary>
    // orig: R040+0x0DB3..0x0DB7 `shl si, 1; cmp word [si - 0x594C], -0x63`
    public bool FixLootExitTestReadsWords { get => _on[RuleTable.FixLootExitTestReadsWords]; set => _on[RuleTable.FixLootExitTestReadsWords] = value; }

    /// <summary>
    /// Dissolve Lock uses up the pack entry the Eater-Water was found at (DS:C7CD, a byte) when the order was given or, for the leader,
    /// at the last tick, whatever the pack holds when the member acts: after an item given or dropped on the character sheet in order
    /// mode it is another stack, or the stale entry past the last one (the last stack is then lost, an empty pack's count becomes −1),
    /// and with the Eater-Water gone (slot 0xFF) entry 255 lies in another member's pack or past the packs. Fixed: only an Eater-Water is
    /// used up, the weakest one the pack still holds (none: nothing).
    /// </summary>
    // orig: fighter-goto-action R014+0x2256..0x2263 (use-up-slot 18BF:0FA4 with DS:C7CD[m]), data safety, data-damaging
    public bool FixStaleDissolveSlot { get => _on[RuleTable.FixStaleDissolveSlot]; set => _on[RuleTable.FixStaleDissolveSlot] = value; }

    /// <summary>
    /// The Stairs order of a member alone on another level is carried out by use-exit with his stairs-back record number (DS:C8B2,
    /// a record of HIS level), read from the level SHOWN when the order is given: with the view moved back to the party's level
    /// before Space (another member selected after Use Stairs, GitHub issue 3) it is that level's record n, past its count as a
    /// rule. Those slots hold what the generators left there (castles and mines build every level in one buffer and clear only the
    /// counts): zeros (level 0 at (0, 0)), another level's record or stale bytes, so he goes to the wrong place or level, or comes
    /// back by chance (the Rotenburg keep). Fixed: his own level's record is taken (the view goes to his level first), so he always
    /// takes his own stairs back, as Use Stairs is offered for.
    /// </summary>
    // orig: fighter-goto-action R014+0x22B2..0x22CB (use-exit with DS:C77E[i]), use-exit R023+0x1618 (record n of the level shown,
    //   R023+0x162B..0x164A, no count test), data safety
    public bool FixStairsRecordOfShownLevel { get => _on[RuleTable.FixStairsRecordOfShownLevel]; set => _on[RuleTable.FixStairsRecordOfShownLevel] = value; }

    /// <summary>
    /// With the party split over two levels and the battle running (not paused), U sends the leader through his stairs-back record
    /// number (DS:C8B2[leader], a record of HIS level) read from the level SHOWN: with the view on another floor (the lone member
    /// selected, then deselected: GitHub issue 3) it is that floor's record n, past its count as a rule, so the leader leaves through
    /// stairs of a floor he is not on, to the wrong place or level, and the lone member stays. Fixed: the leader still takes the
    /// stairs (U outside order mode is his action), through his own level's record (the view goes to his level first).
    /// </summary>
    // orig: fight-keys R016+0x014E (1EF8:014E, the U case with DS:11CA != DS:C623, not paused), use-exit R023+0x1618 (record n of
    //   the level shown, R023+0x162B..0x164A, no count test), data safety
    public bool FixLeaderStairsRecordOfShownLevel { get => _on[RuleTable.FixLeaderStairsRecordOfShownLevel]; set => _on[RuleTable.FixLeaderStairsRecordOfShownLevel] = value; }

    /// <summary>
    /// A member who left through an exit keeps status 1 with floor -99. The end test then takes "nobody able on the enemies' floor and
    /// somebody gone through an exit" for the party's flight even when the others are alive on another level (gone by the stairs): the
    /// battle ends as fled (or left) and every member on another level becomes Away, which the next card may turn into leaving the party
    /// for good. use-exit's reunion test counts him too, so the last member to take the stairs never brings the party together.
    /// The same test ends the party's flight through the exit with a member alone on another level: he becomes Away too.
    /// Fixed: a member gone through an exit counts in neither test while an able member is still on the battlefield (the battle goes on
    /// with those still there).
    /// </summary>
    // orig: fight-finished R014+0x08FE (the fled test), use-exit R023+0x1618 (the alone loop), data safety
    public bool FixExitedMemberStrandsTheRest { get => _on[RuleTable.FixExitedMemberStrandsTheRest]; set => _on[RuleTable.FixExitedMemberStrandsTheRest] = value; }

    /// <summary>
    /// The level image in memory is the one SHOWN: the place tests of each tick (which door, stairs, chest region a member stands in) and
    /// the place actions (Use Door, Pick Lock, Open Chest, Dissolve Lock, Disarm Trap) read it whatever level the member is on. A member on
    /// another level whose order runs while it is shown toggles, picks, opens or disarms the door or chest with his index on the level
    /// shown (waking that level's encounter behind it; a zero record past its count), and his own is untouched; standing at a place of
    /// the shown level's map he gets its index. Fixed: the place tests leave a member on another level alone, and his place action is
    /// carried out with his own level shown (the level shown before comes back).
    /// </summary>
    // orig: party-place-table R014+0xDC14, fighter-goto-action R014+0x2170 (door-flip R023+0x00B8, lock-picking R023+0x12C0, chest-opening
    //   R023+0x13D0, R023+0x153E), data safety
    public bool FixPlaceActionsOnOwnLevel { get => _on[RuleTable.FixPlaceActionsOnOwnLevel]; set => _on[RuleTable.FixPlaceActionsOnOwnLevel] = value; }

    /// <summary>
    /// The trigger test of each tick (secret doors, hidden traps, dart and spell traps, pits, wall openings, alarms) reads the triggers of
    /// the level SHOWN at the place of every member, and of every enemy for the traps, whatever level they are on: a member on another
    /// level sets off the shown level's alarm (the battle ends with its card though nobody is there), its dart or spell trap (hitting
    /// whoever stands there) or finds its secret doors and traps by remote. Fixed: only those on the level shown spring its triggers.
    /// </summary>
    // orig: R014+0xD6DA (no floor test), handlers R014+0xD882 / 0xD966 / 0xDA18 / 0xDACA, R023+0x0D88 / 0x0E30 / 0x0812, data safety
    public bool FixTriggersOfOtherLevels { get => _on[RuleTable.FixTriggersOfOtherLevels]; set => _on[RuleTable.FixTriggersOfOtherLevels] = value; }

    /// <summary>
    /// The pack of a combatant who falls becomes a loot pile on the level SHOWN, merged with a pile of that level near his place and
    /// nudged by the shown screen's tiles, whatever level he fell on: a member who dies alone on a level not shown leaves his belongings
    /// on another level (in a wall there, perhaps), out of reach until a victory gathers every pile; after a flight they are lost with the
    /// battlefield. Fixed: the pile lies on his own level, merged only with a pile there.
    /// </summary>
    // orig: fighter-dying R014+0x2324 (the pile's level = DS:11CA, the merge test on DS:11CA), R014+0x2802, data safety
    public bool FixPileOfOtherLevel { get => _on[RuleTable.FixPileOfOtherLevel]; set => _on[RuleTable.FixPileOfOtherLevel] = value; }

    /// <summary>
    /// use-exit writes a member's stairs-back record number (DS:C8B2) after its level switch: right when he goes alone (the old level is
    /// shown again), but the NEW level's record when the party comes together, and never for a member separated without moving alone (0:
    /// unconscious left behind, the last of a group move). With the party split Use Stairs is offered anywhere and sends him through
    /// that number: record 0 of his level, or a slot past its count (a zero record: level 0 at (0, 0), outside the map). Fixed: a number
    /// past his own level's stairs count is not taken (the order does nothing).
    /// </summary>
    // orig: use-exit R023+0x1618 (DS:C8B2[who] = record n's +0x0D read after the level switch), fight-keys R016+0x014E, data safety
    public bool FixStaleStairsBackRecord { get => _on[RuleTable.FixStaleStairsBackRecord]; set => _on[RuleTable.FixStaleStairsBackRecord] = value; }

    /// <summary>
    /// When the party has gone down (or up) the stairs, the enemies of the kinds that follow are placed after a delay of 1 to 4 seconds
    /// around the arrival spot on the level SHOWN at that moment: with the view moved to a member left behind on the old level (an
    /// unconscious one can be selected), they appear on his level, and the next end test, finding nobody able on the enemies' level, turns
    /// him Away (lost from the party) and removes the enemies. Fixed: they are placed on the party's level.
    /// </summary>
    // orig: R025+0x0CFC (placed on DS:11CA around DS:C3CD), the delay DS:C2BB from R023+0x17D2, fight-finished R014+0x08FE, data safety
    public bool FixFollowersOnShownLevel { get => _on[RuleTable.FixFollowersOnShownLevel]; set => _on[RuleTable.FixFollowersOnShownLevel] = value; }

    /// <summary>
    /// After a fight the unconscious are woken and put on a free spot near where they lay, tested against the walls and sight of the
    /// level SHOWN, and after 60 pixels next to any able member, on whatever level: a member woken on a level not shown can land inside a
    /// wall of his own level (stuck) or at the coordinates of a member of another level. Fixed: the search is made on his own level (the
    /// level shown coming back), next to members of that level only.
    /// </summary>
    // orig: fight-recovery R014+0x0DEE (the free-spot and sight tests on DS:11CA, the anchors any able member), data safety
    public bool FixWokenOnOtherLevel { get => _on[RuleTable.FixWokenOnOtherLevel]; set => _on[RuleTable.FixWokenOnOtherLevel] = value; }

    /// <summary>
    /// The leader's keys outside order mode (U, O, P, D, the battle running) act on his stairs record, door or chest index from the place
    /// tests of the level SHOWN: with the leader alone on another level and the view on the party's level, he takes that level's stairs,
    /// opens its door or chest or picks its lock by remote; travelling together, U sends every able member, on whatever level, through
    /// the leader's record. Fixed: the leader's keys do nothing while he is not on the level shown, and U travelling together takes only
    /// the members on his level.
    /// </summary>
    // orig: fight-keys R016+0x1182 / 0x1072 / 0x10B2 / 0x0F76 with the place tests R014+0xD04E / 0xD328 / 0xD402, data safety
    public bool FixLeaderKeysOnOtherLevel { get => _on[RuleTable.FixLeaderKeysOnOtherLevel]; set => _on[RuleTable.FixLeaderKeysOnOtherLevel] = value; }

    /// <summary>
    /// use-exit places the combatant who took the stairs around the arrival spot of the record (+8..+11) on the new level; when no place
    /// there is free (place-nearby fails), he keeps the coordinates he had on the old level. Some generated mines hold a record whose
    /// arrival spot lies away from the stairs it belongs to, amid cells that are not ground (mines 0x0E, 0x0F, 0x10 at some seeds, on the
    /// way back up to level 0): he stands in the void, out of reach. Fixed: when the arrival spot gives no place, he is placed around the
    /// new level's stairs that lead back to his old level, then around a member standing on that level.
    /// </summary>
    // orig: use-exit R023+0x1618 with place-nearby R024+0x08F2 (the coordinates kept on failure), data safety
    public bool FixStairsArrivalWithoutPlace { get => _on[RuleTable.FixStairsArrivalWithoutPlace]; set => _on[RuleTable.FixStairsArrivalWithoutPlace] = value; }

    /// <summary>
    /// A battle taken up again on the same battlefield in mode 1 (members standing where the last one left them: the cards of a dungeon's
    /// desk, fountain, riddle door, pit or chest, which a member on the level shown sets off) puts every member on the level shown at the
    /// end, at the x/y he had: a member who was alone on another level stands on the shown level at his own level's coordinates, in a
    /// wall or the void perhaps. Fixed: each member is taken up again on his own level.
    /// </summary>
    // orig: R002+0x0000 (the members' floors DS:A6B4 cleared at the end), fight-main-loop R014+0x0000 (DS:A6B4 = DS:C623 = DS:11CA at the
    //   start), data safety
    public bool FixFloorsOfResumedBattle { get => _on[RuleTable.FixFloorsOfResumedBattle]; set => _on[RuleTable.FixFloorsOfResumedBattle] = value; }

    /// <summary>
    /// The enemies' sight test sees the members on the level SHOWN, from enemies on any level, and drops the targets that are not on it;
    /// archers and casters who lost theirs then see every able member on any level. A missile is made on the level shown at its launch and
    /// a spell or potion effect lands there: with a member alone on another level shown, enemies on the party's level drop the party and
    /// go for him, and their shots and spells reach him through the floors (he can die of them); shots between combatants on a hidden
    /// level never hit (the ammunition lost). Fixed: an enemy sees, keeps and chooses only targets on its own level, a missile flies on
    /// its shooter's level and an effect lands on the level of its missile.
    /// </summary>
    // orig: enemy-line-of-sight R018+0x04B6, the drop block R018+0x0706, R018+0x0000 (missile +0x18 = DS:11CA), R014+0xED10 (the hit test
    //   on DS:A6B4[target]), R019+0x0000 / 0x0300 (effect level = DS:11CA), data safety
    public bool FixCombatAcrossLevels { get => _on[RuleTable.FixCombatAcrossLevels]; set => _on[RuleTable.FixCombatAcrossLevels] = value; }

    /// <summary>
    /// The collision test of every step, path search and re-path (fighter-collision-pass R014+0x5ECA) reads the walls and furniture of
    /// the level SHOWN, for a combatant on any level: a member walking on a hidden level is stopped by the shown level's walls and walks
    /// through his own, and can stop inside one of them. Fixed: a combatant on a level not shown is tested against his own level's walls
    /// and furniture.
    /// </summary>
    // orig: fighter-collision-pass R014+0x5ECA, the step R014+0x1624, path search R014+0x481A, re-path R014+0xF67A, data safety
    public bool FixWalkingOnOwnLevel { get => _on[RuleTable.FixWalkingOnOwnLevel]; set => _on[RuleTable.FixWalkingOnOwnLevel] = value; }

    /// <summary>
    /// The Devil's Bridge Crossing (a won argument, then the battle lost or fled) sets the status of party slot DS:EE8E to able, a
    /// variable the won argument never assigned (the slot of the member the demon took in an earlier crossing, or a start value): the
    /// slot just emptied by dismissing the away members comes back with status 1 but no character record (id −1, the roster one short):
    /// a ghost member in a saved game. Fixed: a slot that was emptied stays empty.
    /// </summary>
    // orig: R088+0x05C6..0x05CF and R088+0x060E..0x0617 (`mov bx,[EE8E]; shl bx,7; mov byte [bx-6397h],1`), data safety, data-damaging
    public bool FixGhostPartySlot { get => _on[RuleTable.FixGhostPartySlot]; set => _on[RuleTable.FixGhostPartySlot] = value; }

    /// <summary>
    /// The Dissolve key (D) outside order mode, where the leader dissolves the lock, uses up the pack entry at member 0's slot byte
    /// (DS:C7CD) of the selected member (DS:A6B2): the party member under the pointer, else nobody (−1). With the pointer on another
    /// member that member's stack at member 0's slot is used up, whatever it is (or the stale entry past his last one: the last stack is
    /// then lost); with nobody selected the entry 64 before member 0's (before the packs, or with slot 0xFF member 2's entry 63) and the
    /// count byte 0x80 before member 0's (DS:9C53). The leader's own Eater-Water is used up only when the pointer is on member 0 and he leads.
    /// Fixed: the leader's Eater-Water is used up (his slot byte, as Dissolve Lock's, with <see cref="FixStaleDissolveSlot"/>).
    /// </summary>
    // orig: R016+0x0F9A..0x0FBA (use-up-slot 18BF:0FA4 of DS:A6B2 with the byte DS:C7CD), data safety, data-damaging
    public bool FixDissolveKeyMember { get => _on[RuleTable.FixDissolveKeyMember]; set => _on[RuleTable.FixDissolveKeyMember] = value; }

    /// <summary>
    /// Enter travelling individually with nobody selected (after the button held over a member and let go elsewhere) leaves order
    /// mode giving that member's last order to "member -1": the bytes before the tables, among them the pause byte (bits 0x10 and
    /// 0x02), the last combatant's exchange state, repath and give-up times, and the "USE STAIRS" message with the party split. Fixed:
    /// nothing is given (the parts on undefined memory, such as the active member DS:17B0 = 0xFF, are not reproduced either way).
    /// </summary>
    // orig: R014+0xBCA8 (19CD:0738) with DS:A6B2 = 0xFF, called by R016+0x0734
    public bool FixLeaveOrderModeWithoutSelection { get => _on[RuleTable.FixLeaveOrderModeWithoutSelection]; set => _on[RuleTable.FixLeaveOrderModeWithoutSelection] = value; }

    /// <summary>
    /// <c>level-change</c> saves the level it leaves only when DS:D4E4 is set, and <c>use-exit</c> writes the stairs record's
    /// +0x07 byte (0xFF: its wall group is uncovered) before that switch without setting it: after a switch with DS:D4E4 clear
    /// (and at the battle's end) the level comes back without the write, so the wall group opens again on the next use. Fixed: the
    /// write always persists.
    /// </summary>
    // orig: use-exit R023+0x1618 (the write at R023+0x1657, the switch at R023+0x16C7, DS:D4E4 set at R023+0x1764), level-change R024+0x05B4, battle save R003+0x0132
    public bool FixStairsWallMarkLost { get => _on[RuleTable.FixStairsWallMarkLost]; set => _on[RuleTable.FixStairsWallMarkLost] = value; }

    /// <summary>
    /// Loading from inside a game (Alt-L) clears the party's slots and the events before the load
    /// screen opens; leaving that screen with Esc goes on with that emptied game; fixed: Esc goes
    /// back to the game as it was.
    /// </summary>
    // orig: game-load-entry R037+0x8B76 (1C7D:09C6) matched: `party[i][0] = 0` and the events freed, then R037+0x81B2 and longjmp(DS:A752, -1) whatever it returned
    public bool FixLoadScreenEscape { get => _on[RuleTable.FixLoadScreenEscape]; set => _on[RuleTable.FixLoadScreenEscape] = value; }

    /// <summary>
    /// The university card (0x31) records a failed formulas search as a tried saints search, so
    /// the saints line is shut for the week instead; fixed: the formulas line is.
    /// </summary>
    // orig: R056+0x0D88 pushes type 0 where the other searches push their own line (R056+0x0F35 2, R056+0x1070 3, R056+0x126B 4)
    public bool FixUniversityFormulasTried { get => _on[RuleTable.FixUniversityFormulasTried]; set => _on[RuleTable.FixUniversityFormulasTried] = value; }

    /// <summary>
    /// The church-at-night card (0x35) asked about Mass between 09:00 and 14:59 names a stale
    /// stack word (−1, Matins) as the hour; fixed: the hour named when no Mass is held (Prime).
    /// </summary>
    // orig: R057+0x0D6A reads the uninitialised [bp-2]
    public bool FixChurchAltarBoyStaleHour { get => _on[RuleTable.FixChurchAltarBoyStaleHour]; set => _on[RuleTable.FixChurchAltarBoyStaleHour] = value; }


    /// <summary>
    /// The "come back" appointment of the council hall's errand and the fortress's service names expiry handler 4 (a one-day welcome, event
    /// 0x3B) but its flags are 0, so the handler never runs and the 99 chance the audience, errand and admission lines give a welcome party is
    /// never given; fixed: the appointment is created with the flag that runs its handler.
    /// </summary>
    // orig: R054+0x22F8 and R050+0x2298 create the event with flags 0 (B-227a55, B-86c8e5); handler 4 is R029+0x4436
    public bool FixWelcomeAppointment { get => _on[RuleTable.FixWelcomeAppointment]; set => _on[RuleTable.FixWelcomeAppointment] = value; }

    /// <summary>
    /// The fortress gives the City Lord's commission where the city has no town hall, but only the town hall's audience pays a finished one,
    /// so a fortress commission is never paid; fixed: the fortress's commission line pays it first, as the town hall does (seven florins a
    /// size of the city, then the reward card, which already has the fortress among its patrons).
    /// </summary>
    // orig: R050+0x21F8 / R050+0x24E0 start the quest for owner 0x0A with no resolved-commission test (B-169e5e); the payer is R054+0x1D08
    public bool FixFortressCommissionPay { get => _on[RuleTable.FixFortressCommissionPay]; set => _on[RuleTable.FixFortressCommissionPay] = value; }

    /// <summary>
    /// The village Schulz's robber-knight task (quest 3, owner 9) is never paid: the reward card has the Schulz among its patrons and a text for
    /// him, but the Schulz never tests for a finished task; fixed: asking him for information pays a finished task first (the five florins a
    /// size of the village he promised), then the reward card.
    /// </summary>
    // orig: R077 ($Villa02) starts the quest and goes to $Raubi00 with the patron 0x86; R080 ($Raubi01) has the case 0x86; no card sends there
    public bool FixVillageSchulzReward { get => _on[RuleTable.FixVillageSchulzReward]; set => _on[RuleTable.FixVillageSchulzReward] = value; }

    /// <summary>An alchemist offers formulas 0..21 only (modulo 22, the potions' count, used as a formula number); fixed: modulo 66, every formula.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-10641a
    public bool FixAlchemistFormulaRange { get => _on[RuleTable.FixAlchemistFormulaRange]; set => _on[RuleTable.FixAlchemistFormulaRange] = value; }

    /// <summary>The events made in a battle are lost when the event table is read back after it; fixed: they are kept, so they end.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-e1b48f
    public bool FixBattleEventsKept { get => _on[RuleTable.FixBattleEventsKept]; set => _on[RuleTable.FixBattleEventsKept] = value; }

    /// <summary>The teacher list counts the teachers of every town; fixed: this town's only.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-459e15
    public bool FixTeacherRows { get => _on[RuleTable.FixTeacherRows]; set => _on[RuleTable.FixTeacherRows] = value; }

    /// <summary>A temporary attribute boost records the asked amount, not the amount added; fixed: the added amount, taken back exactly.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-6eb045
    public bool FixBoostRecordsApplied { get => _on[RuleTable.FixBoostRecordsApplied]; set => _on[RuleTable.FixBoostRecordsApplied] = value; }

    /// <summary>Deadly Blade, Strongedge and Great Power never wear off and add up; fixed: about a day, a new dose replaces the old one, each with the weapons the manual names.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-11a75a
    public bool FixWeaponPotionsWearOff { get => _on[RuleTable.FixWeaponPotionsWearOff]; set => _on[RuleTable.FixWeaponPotionsWearOff] = value; }

    /// <summary>Equal items merged into a loot pile add their counts in a byte, so past 255 the excess is lost; fixed: the excess is a further entry of the same item.</summary>
    // Not in the original: a data-safety fix, battle Q4 (taken under the overnight authority, 2026-12-14); B-e080d4
    public bool FixLootCountsPast255 { get => _on[RuleTable.FixLootCountsPast255]; set => _on[RuleTable.FixLootCountsPast255] = value; }

    /// <summary>Armour wear lowers the quality of the whole stack the worn piece is in, and a worn-through piece throws away every spare of its quality; fixed: the worn piece is split off its stack first (a full pack puts the spares down in a pile at the member's feet).</summary>
    // Not in the original: a data-safety fix, battle Q5 (taken under the overnight authority, 2026-12-14); B-8e79e5, B-fd2f1c
    public bool FixWornArmourSplitOff { get => _on[RuleTable.FixWornArmourSplitOff]; set => _on[RuleTable.FixWornArmourSplitOff] = value; }

    /// <summary>A castle attack draws the party's room until it is not the gate room, so the game freezes when the gate room is the only one; fixed: the party starts in the gate room at once (off: after 1000 draws, as before).</summary>
    // Not in the original: a data-safety fix, battle Q8 (taken under the overnight authority, 2026-12-14); B-8fdd39
    public bool FixCastleGateRoomOnly { get => _on[RuleTable.FixCastleGateRoomOnly]; set => _on[RuleTable.FixCastleGateRoomOnly] = value; }

    /// <summary>Hardarmor and Firewall never wear off; fixed: about a day, a new dose replaces the old one, Firewall against flame weapons only.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-d0b264
    public bool FixArmourPotionsWearOff { get => _on[RuleTable.FixArmourPotionsWearOff]; set => _on[RuleTable.FixArmourPotionsWearOff] = value; }

    /// <summary>St. Polycarp's charm never wears off; fixed: fire protection 90 for the party for about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-44772a
    public bool FixPolycarpFireForADay { get => _on[RuleTable.FixPolycarpFireForADay]; set => _on[RuleTable.FixPolycarpFireForADay] = value; }

    /// <summary>A hit counts the charm byte's fire bits (Firewall, St. Polycarp and other saints) as armour for good; fixed: only its low four bits are armour.</summary>
    // Not in the original: the Fixed rule set, battle Q6 (taken under the overnight authority, 2026-12-14); B-2e264a
    public bool FixCharmFireBitsNotArmour { get => _on[RuleTable.FixCharmFireBitsNotArmour]; set => _on[RuleTable.FixCharmFireBitsNotArmour] = value; }

    /// <summary>A blow's penetration is (the potions' bonus + the weapon's) and 15, so a potion on a weapon of high penetration wraps it to almost none; fixed: the potions' penetration adds to the weapon's with no wrap.</summary>
    // Not in the original: the Fixed rule set, battle Q7 (taken under the overnight authority, 2026-12-14); B-0d81e6
    public bool FixPenetrationNoWrap { get => _on[RuleTable.FixPenetrationNoWrap]; set => _on[RuleTable.FixPenetrationNoWrap] = value; }

    /// <summary>A member who threw his last javelin or axe practises Edged Weapons (the skill of no weapon) at the battle's end; fixed: the skill of the weapon he threw.</summary>
    // Not in the original: the Fixed rule set, battle Q9 (taken under the overnight authority, 2026-12-14); B-f19453
    public bool FixThrownSkillPractised { get => _on[RuleTable.FixThrownSkillPractised]; set => _on[RuleTable.FixThrownSkillPractised] = value; }

    /// <summary>Damage queued on a target faster than it is applied wraps past 127 to a negative queue, which heals; fixed: the queue stops at 127.</summary>
    // Not in the original: the Fixed rule set, battle Q10 (taken under the overnight authority, 2026-12-14); B-08f8dd
    public bool FixDamageQueueStops { get => _on[RuleTable.FixDamageQueueStops]; set => _on[RuleTable.FixDamageQueueStops] = value; }

    /// <summary>A castle corridor's wall decoration is counted from the corridor's far end, so it falls past it on any roll but 1; fixed: counted from its start, on the corridor.</summary>
    // Not in the original: the Fixed rule set, battle Q12 (taken under the overnight authority, 2026-12-14); B-c90740
    public bool FixCorridorDecorationInside { get => _on[RuleTable.FixCorridorDecorationInside]; set => _on[RuleTable.FixCorridorDecorationInside] = value; }

    /// <summary>The relics of the fortress monastery and of the mines' deepest section are quality 35 and of no weapon's type; fixed: each as the item list gives it.</summary>
    // Not in the original: the Fixed rule set, battle Q13 (the user's choice, 2026-12-14); B-ab0e37, B-f20e47
    public bool FixRelicsOwnQuality { get => _on[RuleTable.FixRelicsOwnQuality]; set => _on[RuleTable.FixRelicsOwnQuality] = value; }

    /// <summary>A battle saved after the enemy whose death ends it fell (a castle's knight, a mine's leader) forgets that death when loaded, so it no longer ends with the victory and leaving counts as fleeing; fixed: the death is read back from the levels on a load.</summary>
    // Not in the original: a data-safety fix, battle Q14 (the user's choice, 2026-12-14); B-61f351
    public bool FixVictoryKeptOnLoad { get => _on[RuleTable.FixVictoryKeptOnLoad]; set => _on[RuleTable.FixVictoryKeptOnLoad] = value; }

    /// <summary>An enemy's way plan that ends early (its goal blocked) puts the level's doors back as an earlier enemy's plan found them, so a door the party opened or shut since flips back; fixed: such a plan leaves the doors as they are.</summary>
    // Not in the original: the Fixed rules, battle Q15 (the user's choice, 2026-12-14); B-e1ca2c
    public bool FixDoorsKeptOnFailedPlan { get => _on[RuleTable.FixDoorsKeptOnFailedPlan]; set => _on[RuleTable.FixDoorsKeptOnFailedPlan] = value; }

    /// <summary>An enemy caster choosing his target draws each sight line, from the second member on, from the member counted before instead of from himself, so a member behind a wall can count as seen; fixed: every line starts at the caster.</summary>
    // Not in the original: the Fixed rules, battle Q16 (the user's choice, 2026-12-14); B-a2387d
    public bool FixCasterSightFromCaster { get => _on[RuleTable.FixCasterSightFromCaster]; set => _on[RuleTable.FixCasterSightFromCaster] = value; }

    /// <summary>A fighter that re-plans its route first takes the step queued from its old route, then goes on from the new route's second step; fixed: it starts the new route at its first step.</summary>
    // Not in the original: the Fixed rules, battle Q17 (the user's choice, 2026-12-14); B-43d98d
    public bool FixRepathFirstStep { get => _on[RuleTable.FixRepathFirstStep]; set => _on[RuleTable.FixRepathFirstStep] = value; }

    /// <summary>A group move whose leader's route has fewer than 2 steps lays the formation out facing by bytes read before the route; fixed: it faces toward the point.</summary>
    // Not in the original: the Fixed rules, battle Q18 (the user's choice, 2026-12-14); B-71b924
    public bool FixGroupMoveShortRoute { get => _on[RuleTable.FixGroupMoveShortRoute]; set => _on[RuleTable.FixGroupMoveShortRoute] = value; }

    /// <summary>U sends an unconscious leader's body through the stairs, alone; fixed: U does nothing while the leader is down.</summary>
    // Not in the original: the Fixed rules, battle Q21 (the user's choice, 2026-12-14); B-69078f
    public bool FixFallenLeaderTakesNoStairs { get => _on[RuleTable.FixFallenLeaderTakesNoStairs]; set => _on[RuleTable.FixFallenLeaderTakesNoStairs] = value; }

    /// <summary>A lock in a battle is picked with the first lock picks in the picker's pack; fixed: with the best he carries.</summary>
    // Not in the original: the Fixed rules, battle Q22 (the user's choice, 2026-12-14); B-9bc071
    public bool FixBestLockPicks { get => _on[RuleTable.FixBestLockPicks]; set => _on[RuleTable.FixBestLockPicks] = value; }

    /// <summary>
    /// A member rejoining the party by the stairs makes the foes the party is fighting where he arrives count as left behind (they
    /// freeze and come again at the stairs, or vanish); fixed: only the enemies away from the party's new floor count as left behind.
    /// </summary>
    // Not in the original: the Fixed rules, battle Q23 (the user's choice, 2026-12-14); B-4595d9
    public bool FixArrivalFoesStay { get => _on[RuleTable.FixArrivalFoesStay]; set => _on[RuleTable.FixArrivalFoesStay] = value; }

    /// <summary>An enemy on any floor opens a closed, unlocked door of the floor shown when he stands in its doorway; fixed: only one on that floor.</summary>
    // Not in the original: the Fixed rules, battle Q24 (the user's choice, 2026-12-15); B-9116a9
    public bool FixEnemyDoorsOnOwnFloor { get => _on[RuleTable.FixEnemyDoorsOnOwnFloor]; set => _on[RuleTable.FixEnemyDoorsOnOwnFloor] = value; }

    /// <summary>A Dissolve Lock order whose member has no Eater-Water left when he reaches the lock still opens it; fixed: the order is cancelled, the lock stays shut.</summary>
    // Not in the original: the Fixed rules, battle Q25 (the user's choice, 2026-12-15); B-12142a
    public bool FixDissolveWithoutEaterWater { get => _on[RuleTable.FixDissolveWithoutEaterWater]; set => _on[RuleTable.FixDissolveWithoutEaterWater] = value; }

    /// <summary>A member's Dissolve Lock order works on a door or a chest by the leader's last place; fixed: by the member's own place.</summary>
    // Not in the original: the Fixed rules, battle Q26 (the user's choice, 2026-12-15); B-b2de46
    public bool FixDissolveByOwnPlace { get => _on[RuleTable.FixDissolveByOwnPlace]; set => _on[RuleTable.FixDissolveByOwnPlace] = value; }

    /// <summary>
    /// Walk or Flee given with no destination readies the hand weapon and leaves a standing missile order: the member shoots at the
    /// hand weapon's speed ("rapid fire"); fixed: the order changes nothing until a destination is given.
    /// </summary>
    // Not in the original: the Fixed rules, battle Q27 (the user's choice, 2026-12-15); B-dd294a
    public bool FixWalkWithoutDestination { get => _on[RuleTable.FixWalkWithoutDestination]; set => _on[RuleTable.FixWalkWithoutDestination] = value; }

    /// <summary>A lone member on another level, at the place of a hidden encounter of the party's level, finds it; fixed: only members on the party's level do.</summary>
    // Not in the original: the Fixed rules, battle Q28 (the user's choice, 2026-12-15); B-7ac4d6
    public bool FixEncountersFoundOnPartyFloor { get => _on[RuleTable.FixEncountersFoundOnPartyFloor]; set => _on[RuleTable.FixEncountersFoundOnPartyFloor] = value; }

    /// <summary>A reinforcement wave is placed on the level shown, a lone member's when the view is on him; fixed: on the party's level.</summary>
    // Data safety, battle Q29 (the user's choice, 2026-12-15); B-6212cc
    public bool FixWaveOnPartyFloor { get => _on[RuleTable.FixWaveOnPartyFloor]; set => _on[RuleTable.FixWaveOnPartyFloor] = value; }

    /// <summary>A member gone out through the exit keeps the floor -99, so Group and Single file stay greyed; fixed: he is left out of the one-floor test.</summary>
    // Not in the original: the Fixed rules, battle Q30 (the user's choice, 2026-12-15); B-d94fc5
    public bool FixGroupMoveAfterExit { get => _on[RuleTable.FixGroupMoveAfterExit]; set => _on[RuleTable.FixGroupMoveAfterExit] = value; }

    /// <summary>St. Patrick adds armour against every blow for good; fixed: +2 against missiles for about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-a19878
    public bool FixPatrickMissileArmour { get => _on[RuleTable.FixPatrickMissileArmour]; set => _on[RuleTable.FixPatrickMissileArmour] = value; }

    /// <summary>St. Charity gives no fire resistance but a lasting charm; fixed: fire 90 for the one prayed for, 50 for the others, about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-315695
    public bool FixCharityFire { get => _on[RuleTable.FixCharityFire]; set => _on[RuleTable.FixCharityFire] = value; }

    /// <summary>St. Erasmus gives no fire resistance but a lasting charm; fixed: fire 50 for the party for about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-f32e0e
    public bool FixErasmusFire { get => _on[RuleTable.FixErasmusFire]; set => _on[RuleTable.FixErasmusFire] = value; }

    /// <summary>St. Pantaleon gives a lasting charm instead of what his text says; fixed: fire 30 and +1 armour against wolves, boars, bears and spiders, about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-ce6144
    public bool FixPantaleonFireAndAnimals { get => _on[RuleTable.FixPantaleonFireAndAnimals]; set => _on[RuleTable.FixPantaleonFireAndAnimals] = value; }

    /// <summary>St. Dunstan adds armour against every blow for good; fixed: +20 quality to the party's metal armour for about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-243faa
    public bool FixDunstanMetalArmour { get => _on[RuleTable.FixDunstanMetalArmour]; set => _on[RuleTable.FixDunstanMetalArmour] = value; }

    /// <summary>The bank standings are not saved; fixed: kept in the save's spare header words (the 1992 game clears them when it saves).</summary>
    // Not in the original: the Fixed rule set, F-1 set 1b (the user's choice, 2026-11-25); B-047d71
    public bool FixBankStandingsSaved { get => _on[RuleTable.FixBankStandingsSaved]; set => _on[RuleTable.FixBankStandingsSaved] = value; }

    /// <summary>Healing pulls an attribute boosted above its maximum down; fixed: it leaves it alone and never heals past the maximum.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-308359
    public bool FixHealingKeepsBoosts { get => _on[RuleTable.FixHealingKeepsBoosts]; set => _on[RuleTable.FixHealingKeepsBoosts] = value; }

    /// <summary>Great Power adds to the damage-and-penetration byte; fixed: the manual's weapon quality, about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-555b7a
    public bool FixGreatPowerQuality { get => _on[RuleTable.FixGreatPowerQuality]; set => _on[RuleTable.FixGreatPowerQuality] = value; }

    /// <summary>The potion thrown at footpads stays in the pack; fixed: it is used up.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-556a53
    public bool FixFootpadsPotionUsedUp { get => _on[RuleTable.FixFootpadsPotionUsedUp]; set => _on[RuleTable.FixFootpadsPotionUsedUp] = value; }

    /// <summary>St. Dismas helps one member only; fixed: as his text says.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-5eb6aa
    public bool FixDismasForTheParty { get => _on[RuleTable.FixDismasForTheParty]; set => _on[RuleTable.FixDismasForTheParty] = value; }

    /// <summary>St. Christopher neither speeds travel nor heals; fixed: heals a little, faster travel for a week.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-623452
    public bool FixChristopherTravelAndHealing { get => _on[RuleTable.FixChristopherTravelAndHealing]; set => _on[RuleTable.FixChristopherTravelAndHealing] = value; }

    /// <summary>St. Michael does not improve the party's weapons and armour; fixed: +20 quality in combat for about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-723764
    public bool FixMichaelArmsQuality { get => _on[RuleTable.FixMichaelArmsQuality]; set => _on[RuleTable.FixMichaelArmsQuality] = value; }

    /// <summary>St. Anthony boosts Strength and Endurance for a day; fixed: he heals them, up to the maximum.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-747355
    public bool FixAnthonyHealingOnly { get => _on[RuleTable.FixAnthonyHealingOnly]; set => _on[RuleTable.FixAnthonyHealingOnly] = value; }

    /// <summary>St. Thomas Aquinas gives no Religion; fixed: Religion for a day and standing at places of learning.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-78a26c
    public bool FixAquinasReligion { get => _on[RuleTable.FixAquinasReligion]; set => _on[RuleTable.FixAquinasReligion] = value; }

    /// <summary>At the walls by night the grapple never works and everyone climbing always does; fixed: the climbers' own chances, as by day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 2 (the user's choice, 2026-11-27); B-79145e
    public bool FixNightWallsClimbers { get => _on[RuleTable.FixNightWallsClimbers]; set => _on[RuleTable.FixNightWallsClimbers] = value; }

    /// <summary>The wolf pack's "outrun them" chance ignores the horses; fixed: the weakest rider's Riding plus his own best mount's quality.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-3a767e
    public bool FixWolfPackMountQuality { get => _on[RuleTable.FixWolfPackMountQuality]; set => _on[RuleTable.FixWolfPackMountQuality] = value; }

    /// <summary>The wild boars' "outrun them" chance is always 1 %; fixed: the weakest rider's Riding plus his own best mount's quality.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-cf6e40
    public bool FixBoarsOutrunChance { get => _on[RuleTable.FixBoarsOutrunChance]; set => _on[RuleTable.FixBoarsOutrunChance] = value; }

    /// <summary>Two riddles at the dwarf king's door lead to the wrong card and the door list skips one door; fixed: the king's own card, the list repaired with the same draws.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-7ec55a
    public bool FixKingDoorRiddles { get => _on[RuleTable.FixKingDoorRiddles]; set => _on[RuleTable.FixKingDoorRiddles] = value; }

    /// <summary>The tenth at the city church gives its Divine Favor to a phantom member first and never to the last; fixed: the best-Religion member first, then the others in turn.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-f30456
    public bool FixChurchTenthMember { get => _on[RuleTable.FixChurchTenthMember]; set => _on[RuleTable.FixChurchTenthMember] = value; }

    /// <summary>A pupil gains past a guild teacher's ability; fixed: no gain at or above it, the fee paid.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-c0e7af
    public bool FixTeacherAbilityLimit { get => _on[RuleTable.FixTeacherAbilityLimit]; set => _on[RuleTable.FixTeacherAbilityLimit] = value; }

    /// <summary>The texts that name a teacher's fee tell a random figure while the camp charges the event's 50 or 25 pfennigs; fixed: the text tells what the camp charges.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3b (the user's choice, 2026-11-28); B-8830f5
    public bool FixTeacherFeeTold { get => _on[RuleTable.FixTeacherFeeTold]; set => _on[RuleTable.FixTeacherFeeTold] = value; }

    /// <summary>
    /// The Bowyers' guild master hires a teacher of "skill" 0x80, which is no skill. The original's lesson practises byte 0x80 of the member's
    /// skills, which is skill 0 (Edged Weapons) of the NEXT party record (the pupil gains nothing; for the fifth member the write falls in
    /// memory no saved game holds), the camp's teacher box names the word the program reads at entry 0x80 of its skill names' pointer table
    /// (a title: the next table's entry), and the notice names it too; in the rewrite that is an exception (the game ends). Fixed: the teacher
    /// teaches the Bowyers' own journeyman's skill, by the same (party seed + city) % 3 rule, so every lesson is an ordinary one; a teacher
    /// of skill 0x80 that an older saved game holds teaches nothing and has an empty line in the box (the crash guard). Behind the switch
    /// (Faithful, the oracle) the exact 1992 behaviour above is reproduced.
    /// </summary>
    // orig: audience R070+0x1B04 (event-create with type 0x80); lesson R036+0x147A (practise-skill(i, type, 1, ability * 20 / 100, -1));
    //   member-ability / raise-skill-by R029+0x01A0, R029+0x02EA (the skills at DS:9CC0 = DS:9C69 + 0x57, 0x80-byte records); data safety, a crash and a write into a record that is not the pupil's; B-08941b
    public bool FixBowyersTeacherSkill { get => _on[RuleTable.FixBowyersTeacherSkill]; set => _on[RuleTable.FixBowyersTeacherSkill] = value; }

    /// <summary>A fact query also finds quests, skewing the dragon's blight, the mine statue and a robber knight's raids; fixed: fact reads and updates skip quests.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-d8f504
    public bool FixFactsIgnoreQuests { get => _on[RuleTable.FixFactsIgnoreQuests]; set => _on[RuleTable.FixFactsIgnoreQuests] = value; }
    /// <summary>Hardarmor gives thickness only; fixed: the clue book's thickness and quality on worn armour, about a day.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-87887e
    public bool FixHardarmorQuality { get => _on[RuleTable.FixHardarmorQuality]; set => _on[RuleTable.FixHardarmorQuality] = value; }

    /// <summary>A failed brew's mishap works backwards; fixed: low risk none, moderate an explosion in 1 of 3 mishaps, high in 3 of 4.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-ace31b
    public bool FixBrewMishapRisk { get => _on[RuleTable.FixBrewMishapRisk]; set => _on[RuleTable.FixBrewMishapRisk] = value; }

    /// <summary>St. Nicholas gives Flail, Endurance and standing anywhere; fixed: his text's Agility, Charisma and Riding, standing in Nancy.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-a1a2bc
    public bool FixNicholasText { get => _on[RuleTable.FixNicholasText]; set => _on[RuleTable.FixNicholasText] = value; }

    /// <summary>St. Theodore Tiro boosts the weapon in hand and Flail twice; fixed: all seven weapon skills, Riding and Charisma.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-bf6543
    public bool FixTheodoreTiroText { get => _on[RuleTable.FixTheodoreTiroText]; set => _on[RuleTable.FixTheodoreTiroText] = value; }

    /// <summary>St. Eustace raises three weapon skills a little; fixed: five by 15..29 and a week of faster travel in the woods.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-e8ecd2
    public bool FixEustaceHelp { get => _on[RuleTable.FixEustaceHelp]; set => _on[RuleTable.FixEustaceHelp] = value; }

    /// <summary>St. Edward's quarter of the purse wraps and is always charged; fixed: a true quarter, only when a Virtue was raised.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-fe1d2c
    public bool FixEdwardPurse { get => _on[RuleTable.FixEdwardPurse]; set => _on[RuleTable.FixEdwardPurse] = value; }

    /// <summary>St. Edward boosts Endurance for a day; fixed: he heals it, up to the maximum.</summary>
    // Not in the original: the Fixed rule set, F-1 set 3 (the user's choice, 2026-11-27); B-32871d
    public bool FixEdwardHealingOnly { get => _on[RuleTable.FixEdwardHealingOnly]; set => _on[RuleTable.FixEdwardHealingOnly] = value; }

    /// <summary>A Hussite band's friendship succeeds only on a roll equal to the chance; fixed: at or below it.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-7bfead
    public bool FixHussiteFriendship { get => _on[RuleTable.FixHussiteFriendship]; set => _on[RuleTable.FixHussiteFriendship] = value; }

    /// <summary>The peat bog's rope line tests the Rope's item type as a flag mask; fixed: the Rope's flag.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-03246c
    public bool FixPeatBogRope { get => _on[RuleTable.FixPeatBogRope]; set => _on[RuleTable.FixPeatBogRope] = value; }

    /// <summary>A stay left by a click on an empty party row skips its clean-up; fixed: it runs.</summary>
    // Not in the original: the Fixed rule set, F-1 set 1 (the user's choice, 2026-11-25); B-2a4a58
    public bool FixCampEmptyRowCleanUp { get => _on[RuleTable.FixCampEmptyRowCleanUp]; set => _on[RuleTable.FixCampEmptyRowCleanUp] = value; }

    // ---- the Restored rule set (class restoration, presets restored only: restoration.csv) ----------------------------------------

    /// <summary>
    /// The business district's line to the physician (card 0x18) starts hidden and nothing raises it, so the house is reached only through
    /// the crafts quarter; restored: the line is offered, and hidden in the small towns and years the crafts quarter hides its physician in
    /// (the card's own test, which the original already makes). Restoration R-5a84a7.
    /// </summary>
    // orig: R049+0x034A (1838:034A): option 3's state is never set before the hide test (Z-4e29af)
    public bool RestoreBusinessDistrictPhysician { get => _on[RuleTable.RestoreBusinessDistrictPhysician]; set => _on[RuleTable.RestoreBusinessDistrictPhysician] = value; }

    /// <summary>
    /// The council hall's line 5, weapons training with the city guard, has flag 0 and nothing raises it; restored: it is offered while the
    /// city is not hostile and the guard was not asked since the day began (the event 0x41 its handler sets), greyed otherwise, as the
    /// audience and errand lines are. Restoration R-d1c1d4.
    /// </summary>
    // orig: R054+0x1A78: line 5 is not among the enabled lines (Z-a901ed; handler R054+0x29F8, hint R054+0x2B8C)
    public bool RestoreGuardTraining { get => _on[RuleTable.RestoreGuardTraining]; set => _on[RuleTable.RestoreGuardTraining] = value; }

    /// <summary>
    /// The road table's rolls 19 to 22 of 29 meet card 0x104 everywhere; 483.04 to 483.06 first asked for the city nearest the party (into
    /// the text slot of the place) and met the Hussite band (card 0x119) when it was St. Joachimsthal, Buerglitz, Prag, Kuttenberg or Bruenn
    /// (locations 0x44 to 0x47 and 0x4A). 483.07 removed only that branch: the card, its texts and battle are in the program, and the wartime
    /// state it sets (place flags 0x81, event 0x5E) is read by the gossip, the notices, the docks and the boat landing. On: the branch is
    /// back. Restoration R-13ad91, held out of every player preset for 1.2 by the user (2026-11-29: the war never ends and its consequences
    /// are unweighed); the headless host can turn it on.
    /// </summary>
    // orig: 483.07 R030+0x0B52 returns 0x104; 483.06 R029+0x0AB4..0x0AE7 (closest-city(DS:DE97, DS:DE99) to DS:E259, then 0x119 or 0x104)
    public bool RestoreHussiteRoadEncounter { get => _on[RuleTable.RestoreHussiteRoadEncounter]; set => _on[RuleTable.RestoreHussiteRoadEncounter] = value; }

    /// <summary>
    /// In the city prison (card 286) a bribe that works and the attack line free the companion at once, the attack before its fight (so a
    /// lost fight frees him too), and a won fight after a failed bribe or potion frees nobody; card 288 (the freed companion) is reached by
    /// nothing. 483.04 to 483.06 sent the bribe and every won fight to card 288 instead. Restored: as 483.06, and the attack first shows the
    /// prison card's text 7 (the guards of every floor must fall first), which 483.07 wrote and never shows; a lost fight or a flight frees
    /// nobody. Restoration R-b3f475 (the user's choice of 2026-11-25).
    /// </summary>
    // orig: 483.07 R115+0x1000 (bribe), R115+0x1090 (attack: rescue, then fight), R115+0x0EEC (fight); 483.06 R114+0x1014 (bribe -> 0x120), R114+0x10B8 (attack: fight only), R114+0x0EEC (won -> 0x120)
    public bool RestorePrisonRescue { get => _on[RuleTable.RestorePrisonRescue]; set => _on[RuleTable.RestorePrisonRescue] = value; }

    /// <summary>
    /// The clothmakers' street by day (card 0x25) hides its shop line 0 (shop 8, the guild's non-metal armour), so the guild sells only to a
    /// party that wakes somebody at night (card 0x26, line 0). Restored: the day line is offered, as the street's other lines are. Restoration
    /// R-e0e0ff.
    /// </summary>
    // orig: R053+0x0EC4 sets option 0 hidden (Z-cb3c75); handler R053+0x117E (barter, shop 8, categories 0x04000000), the same in 483.04 to 483.07
    public bool RestoreClothGuildShop { get => _on[RuleTable.RestoreClothGuildShop]; set => _on[RuleTable.RestoreClothGuildShop] = value; }

    /// <summary>
    /// A prayer on the saint's own feast day costs the same Divine Favor as on any other day: no code of the game reads the day, which
    /// only the prayer screen shows. The manual says the cost is much less on that day, the clue book that a significant part of the
    /// favor is refunded. Restored: half of the favor offered (rounded down) comes back after the prayer, on success or failure; the
    /// extra loss of a bad failure is not refunded. Restoration R-3d8065.
    /// </summary>
    // orig: saint-prayer R034+0x0102 spends the whole offer on any day (SaintPrayer.Pray); the feast day is read only by the screen's
    //   date line (R034, SaintPrayerScreen)
    public bool RestoreSaintDayRefund { get => _on[RuleTable.RestoreSaintDayRefund]; set => _on[RuleTable.RestoreSaintDayRefund] = value; }
}
