using System.Diagnostics;
using Darklands.Content;
using Darklands.Simulation;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's Try (release 1.3 step 2): ready scenarios that show what a mod changes in the real game, started with the mod.
/// A city's shops (its prices, what it stocks at its qualities), arriving in a city, and (step R3) a battle against an enemy. Each is a scenario file
/// (<see cref="GameScenario"/>) the game opens at, as "Play this card" does on the Cards page, plus <c>--mod</c> with the mod's folder.
/// </summary>
// Not in the original: the Workshop's Records page.
internal static class RecordsTry
{
    /// <summary>A city shop the game opens from a card: its number in the city record's shop table, the card of its quarter by day, its name.</summary>
    /// <remarks>Each card's first line visits the shop (the guild cards' "Visit the shop", the soldiers' street's arms outfitter).</remarks>
    public static readonly IReadOnlyList<(int Shop, int Card, string Words)> Shops =
    [
        (0, 0x4B, "the blacksmith"),
        (1, 0x4D, "the merchant (the arms outfitter)"),
        (2, 0x4F, "the swordsmith"),
        (3, 0x51, "the armorer"),
        (5, 0x55, "the bowyer"),
        (6, 0x57, "the tinker (the artificers)"),
    ];

    /// <summary>
    /// The quality of one of a city's shops as <paramref name="game"/> has it (the game's records with the mod's changes): the city
    /// record's quality byte for the shop, a signed byte; 0 when the city has no such shop (RecordCatalogue's "0: no such shop").
    /// </summary>
    public static int ShopQuality(GameData game, int city, int shop) => game.World.LoadCity(city).Shop((Darklands.Core.World.CityShop)(0x62 + shop));

    /// <summary>
    /// The shops of <see cref="Shops"/> that city <paramref name="city"/> has (a quality above 0), as <paramref name="game"/> has them:
    /// the only ones Try offers there (rough spot 6 of the 1.3 dry run: a visit to a shop the city lacks opened a shop that is not there).
    /// </summary>
    public static IReadOnlyList<(int Shop, int Card, string Words)> ShopsOf(GameData game, int city) =>
        [.. Shops.Where(s => ShopQuality(game, city, s.Shop) > 0)];

    /// <summary>
    /// The city Try proposes for a shop visit: the one with the most of the Try's shops (the lowest number of those), so most shops can
    /// be chosen without changing the city.
    /// </summary>
    public static int ShopCity(GameData game)
    {
        var cities = game.World.Cities.Cities.Count;
        return Enumerable.Range(0, cities).OrderByDescending(c => ShopsOf(game, c).Count).ThenBy(c => c).FirstOrDefault();
    }

    /// <summary>A city by its name and number, as Try's words give it ("Köln (city 3)").</summary>
    public static string CityWords(GameData game, int city) =>
        game.World.Cities.Find(city) is { } c && c.ShortName.Length > 0 ? $"{c.ShortName} (city {city})" : $"city {city}";

    /// <summary>The scenario of a visit to one of a city's shops, by day: the quarter's card, its first line taken (the shop opens).</summary>
    public static GameScenario Shop(int city, (int Shop, int Card, string Words) shop, GameData game, string mod) => new()
    {
        Title = $"{shop.Words} of {CityWords(game, city)}, with the mod {mod}",
        Card = shop.Card,
        Place = city,
        Hour = 12,
        Steps = [0],
        Watch = true,
        PauseMilliseconds = 600,
        Notes = ["Started by the Workshop's Records page (Try): the shop as the mod makes it."],
    };

    /// <summary>
    /// The scenario of a new game at place <paramref name="place"/> (release 1.3 step R6): the party stands at the place by day, on its
    /// arrival card as <paramref name="game"/> (the layer with the mod) has it, so a moved village is where the mod puts it.
    /// </summary>
    public static GameScenario Place(int place, GameData game, string mod) => new()
    {
        Title = $"a new game at place {place}, with the mod {mod}",
        Card = game.World.CreateLocations()[place].ArrivalCard,
        Place = place,
        Hour = 12,
        Notes = ["Started by the Workshop's Records page (Try): a new game, the place as the mod makes it (places reach new games only)."],
    };

    /// <summary>The scenario of arriving in a city: its arrival card, by day.</summary>
    public static GameScenario Arrive(int city, GameData game, string mod) => new()
    {
        Title = $"arriving in {CityWords(game, city)}, with the mod {mod}",
        Card = game.World.CreateLocations()[city].ArrivalCard,
        Place = city,
        Hour = 12,
        Notes = ["Started by the Workshop's Records page (Try): the city as the mod makes it."],
    };

    /// <summary>
    /// The scenario of a battle against a band of enemy <paramref name="type"/> (step R3): <paramref name="count"/> of them at
    /// <paramref name="quality"/> (the variant of its kind), on the road ambush's battlefield, ordered as a card's battle with a fixed seed,
    /// so the same band comes each time. After it the party is on the map.
    /// </summary>
    public static GameScenario Battle(int type, int quality, int count, string mod) => new()
    {
        Title = $"a battle against enemy {type} (quality {quality}), with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Battle = new ScenarioBattle { Type = type, Quality = quality, Count = count },
        Notes = ["Started by the Workshop's Records page (Try): the enemy as the mod makes it. E in the battle shows the enemy's sheet."],
    };

    /// <summary>
    /// The scenario of a battle against a band of the mod's new enemy type <paramref name="id"/> (release 1.3 step R5a), as
    /// <see cref="Battle(int, int, int, string)"/>: the game numbers the type when it starts with the mod.
    /// </summary>
    public static GameScenario Battle(string id, int quality, int count, string mod) => new()
    {
        Title = $"a battle against the new enemy type {id} (quality {quality}), with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Battle = new ScenarioBattle { NewEnemy = id, Quality = quality, Count = count },
        Notes = ["Started by the Workshop's Records page (Try): the new enemy type as the mod makes it. E in the battle shows its sheet."],
    };

    /// <summary>
    /// The scenario of a mod's card (release 1.3 V5: a card with a battle): the game starts on the card, by day, at city
    /// <paramref name="city"/> (the place the card's texts name), so the card plays as when the party comes to it.
    /// </summary>
    public static GameScenario Card(int card, int city, string mod) => new()
    {
        Title = $"card {card} of the mod {mod}, at city {city}",
        Card = card,
        Place = city,
        Hour = 12,
        Notes = ["Started by the Workshop's Records page (Try): the mod's card, with its battle."],
    };

    /// <summary>
    /// The scenario of a mod's quest (release 1.3 V6): the game starts on one of the mod's cards at city <paramref name="city"/>, by day,
    /// with the quest already where <paramref name="quest"/> says (active with days left, past its deadline, done or failed; or not
    /// started when null) and the mod's values as <paramref name="values"/> sets them, as if earlier cards had set them.
    /// </summary>
    public static GameScenario Quest(int card, int city, string mod, ScenarioQuest? quest, IReadOnlyList<ScenarioValue> values) => new()
    {
        Title = quest is null ? $"card {card} of the mod {mod}, at city {city}, its quests not started"
            : $"card {card} of the mod {mod}, at city {city}, the quest \"{quest.Id}\" {QuestWords(quest)}",
        Card = card,
        Place = city,
        Hour = 12,
        ModQuests = quest is null ? null : [quest],
        ModValues = values.Count == 0 ? null : [.. values],
        Notes = ["Started by the Workshop's Records page (Try): the mod's card with its quest set as chosen; the cards before were skipped."],
    };

    /// <summary>
    /// The scenario of a mod's encounter on the road (release 1.3 V7): the game opens on the encounter's card as if the party had just
    /// met it on the map beside city <paramref name="city"/> (the place nearest, which <c>$PlaceName</c> names), at noon or at ten at
    /// night; leading back to the map, the party is in the open country there.
    /// </summary>
    public static GameScenario Encounter(int card, int city, bool night, string mod) => new()
    {
        Title = $"card {card} of the mod {mod}, met on the road by {(night ? "night" : "day")} near city {city}",
        Card = card,
        PreviousCard = Darklands.Simulation.CardDispatcher.OverlandMap,
        Place = city,
        Hour = night ? 22 : 12,
        ModEncounter = true,
        Notes = ["Started by the Workshop's Records page (Try): the mod's encounter, as if met on the map; the roll before was skipped."],
    };

    /// <summary>
    /// The scenario of a way in (release 1.3 V8): the game opens on the game's card <paramref name="card"/> (a city gate, square, street,
    /// inn or church) in city <paramref name="city"/>, at noon or at ten at night, where the mod's line is shown with the card's own.
    /// </summary>
    public static GameScenario WayIn(int card, int city, bool night, string mod) => new()
    {
        Title = $"card {card} in city {city} by {(night ? "night" : "day")}, with the lines of the mod {mod}",
        Card = card,
        Place = city,
        Hour = night ? 22 : 12,
        Notes = ["Started by the Workshop's Records page (Try): the game's card with the mod's line; the cards before were skipped."],
    };

    /// <summary>
    /// The scenario of a formula (release 1.3 step R4): the game opens on the map with the alchemy bench of the first member, who knows
    /// the formula and carries its ingredients for <paramref name="batches"/> batches (<paramref name="ingredients"/>: the formula's
    /// slots as the mod leaves them), so brewing it shows the mod's mystic number, risk and ingredients.
    /// </summary>
    public static GameScenario Alchemy(int formula, IReadOnlyList<Darklands.Core.Items.Ingredient> ingredients, int batches, string mod) => new()
    {
        Title = $"the alchemy bench with formula {formula} and its ingredients, with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Screen = "AlchemyScreen",
        Formulas = [formula],
        Items = [.. ingredients.Where(i => i.Count != 0).GroupBy(i => i.Item).Select(g => new ScenarioItem { Item = g.Key, Count = g.Sum(i => i.Count) * batches })],
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the formula and carries its ingredients."],
    };

    /// <summary>
    /// The scenario of a mod's new potion (release 1.3 step R5c), named by its id: the game opens at the first member's alchemy bench,
    /// the member knowing the potion's three formulae and carrying the ingredients of <paramref name="ingredients"/> (one grade's) for
    /// <paramref name="batches"/> batches.
    /// </summary>
    public static GameScenario NewPotionAlchemy(string id, IReadOnlyList<Darklands.Core.Items.Ingredient> ingredients, int batches, string mod) => new()
    {
        Title = $"the alchemy bench with the new potion {id} and its ingredients, with the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Hour = 12,
        Screen = "AlchemyScreen",
        NewPotion = id,
        Items = [.. ingredients.Where(i => i.Count != 0).GroupBy(i => i.Item).Select(g => new ScenarioItem { Item = g.Key, Count = g.Sum(i => i.Count) * batches })],
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the new potion's formulae and carries the ingredients of one of them."],
    };

    /// <summary>
    /// The scenario of a saint (release 1.3 step R4): the game opens at the church of city <paramref name="city"/> by day, with the
    /// first member knowing the saint and praying to it; on the saint's feast day when <paramref name="feastDay"/> is given (the day of
    /// the year, as the mod leaves it).
    /// </summary>
    public static GameScenario Prayer(int saint, int city, int? feastDay, string mod) => new()
    {
        Title = $"a prayer to saint {saint} at the church of city {city}{(feastDay is { } d ? $" on day {d} of the year" : "")}, with the mod {mod}",
        Card = ChurchDistrict,
        Place = city,
        Hour = 12,
        DayOfYear = feastDay,
        Screen = "SaintPrayerScreen",
        Saints = [saint],
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the saint and prays to it at the church."],
    };

    /// <summary>
    /// The scenario of a mod's new saint (release 1.3 step R5b), named by its id: as <see cref="Prayer(int, int, int?, string)"/>, the
    /// first member knowing the new saint and praying to it at the church, on its feast day when given.
    /// </summary>
    public static GameScenario Prayer(string id, int city, int? feastDay, string mod) => new()
    {
        Title = $"a prayer to the new saint {id} at the church of city {city}{(feastDay is { } d ? $" on day {d} of the year" : "")}, with the mod {mod}",
        Card = ChurchDistrict,
        Place = city,
        Hour = 12,
        DayOfYear = feastDay,
        Screen = "SaintPrayerScreen",
        NewSaint = id,
        Notes = ["Started by the Workshop's Records page (Try): the first member knows the new saint and prays to it at the church."],
    };

    /// <summary>The city gate by day (card 2), where the new item Try opens by default: the first card a city shows.</summary>
    public const int CityGate = 2;

    /// <summary>
    /// The scenario of a mod's new item (release 1.3 R5): the game starts at <paramref name="card"/> (the city gate, or one of the
    /// mod's cards) of city <paramref name="city"/> by day, the first member carrying the item, named by its id, so its name, value and
    /// weight show in the pack, and the shops buy it unless it is not traded.
    /// </summary>
    public static GameScenario NewItem(string id, int card, int city, string mod) => new()
    {
        Title = $"carrying the new item {id} at card {card} of city {city}, with the mod {mod}",
        Card = card,
        Place = city,
        Hour = 12,
        Items = [new ScenarioItem { NewItem = id }],
        Notes = ["Started by the Workshop's Records page (Try): the first member carries the mod's new item. Save, then load the save with and without the mod."],
    };

    /// <summary>
    /// The scenario of the Try's saved games (release 1.3 R5): the game opens at its load screen on the Try folder's saves, with the mod
    /// or without it, so a save that holds a new item can be loaded both ways (without the mod, the stand-in is in its place).
    /// </summary>
    public static GameScenario SavedGames(string mod, bool withMod) => new()
    {
        Title = withMod ? $"the saved games of Try, with the mod {mod}" : $"the saved games of Try, without the mod {mod}",
        Card = Darklands.Simulation.CardDispatcher.OverlandMap,
        Screen = "LoadGameScreen",
        Notes = ["Started by the Workshop's Records page (Try): the load screen on the Try folder's saved games."],
    };

    /// <summary>The church district of a city by day (card 0x13), where the prayer Try opens.</summary>
    public const int ChurchDistrict = 0x13;

    /// <summary>Where a scenario's quest stands, in words: "active, 12 days left", "past its deadline", "done".</summary>
    public static string QuestWords(ScenarioQuest quest) => quest.Status switch
    {
        "active" => quest.DaysLeft is { } days ? $"active, {days} day(s) left" : "active, with no deadline",
        "expired" => "past its deadline",
        _ => quest.Status,
    };

    /// <summary>The folder the Try scenarios and their saved games are kept in (the Workshop's own, never the game folder).</summary>
    public static string Folder => Path.Combine(WorkshopSettings.Folder, "try");

    /// <summary>The tests' stand-in for starting the game (null: the game is started).</summary>
    internal static Func<ProcessStartInfo, bool>? StartProcessForTests { get; set; }

    /// <summary>
    /// Starts the game beside the Workshop at <paramref name="scenario"/> with the mod in <paramref name="modFolder"/> (its saves in the
    /// Try folder, so the player's own saved games are untouched); <paramref name="withMod"/> false: with no mod at all (a saved game
    /// loaded without its mod). Returns what happened, in words.
    /// </summary>
    public static string Start(GameScenario scenario, string modFolder, string? gameFolder, bool withMod = true)
    {
        var program = WorkshopApp.GameProgram;
        if (StartProcessForTests is null && !File.Exists(program))
        {
            return $"The game's program is not beside the Workshop ({program}).";
        }
        if (StartProcessForTests is null && WorkshopApp.OlderGame() is { } older)
        {
            return older;
        }
        try
        {
            Directory.CreateDirectory(Path.Combine(Folder, "saves"));
            var file = Path.Combine(Folder, scenario.Battle is { } battle ? $"try-battle-{battle.NewEnemy?[(battle.NewEnemy.IndexOf(':') + 1)..] ?? battle.Type.ToString(System.Globalization.CultureInfo.InvariantCulture)}.json"
                : scenario.Screen == "LoadGameScreen" ? "try-saved-games.json" : $"try-{scenario.Card:X2}-{scenario.Place ?? 0}.json");
            File.WriteAllText(file, scenario.ToJson());
            var start = new ProcessStartInfo(program) { UseShellExecute = false };
            foreach (var argument in Arguments(file, withMod ? modFolder : null, gameFolder))
            {
                start.ArgumentList.Add(argument);
            }
            var started = StartProcessForTests is { } stand ? stand(start) : Process.Start(start) is not null;
            return started ? $"The game starts: {scenario.Title}." : "The game could not be started.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return "The game could not be started: " + e.Message;
        }
    }

    /// <summary>
    /// The game's command line for a Try: the scenario, the Try folder's saves, the mod (null: <c>--no-mods</c>, the game without any
    /// mod, whatever its settings file lists), the game folder.
    /// </summary>
    public static IReadOnlyList<string> Arguments(string scenarioFile, string? modFolder, string? gameFolder) =>
        ["--scenario", scenarioFile, "--saves", Path.Combine(Folder, "saves"), .. modFolder is null ? ["--no-mods"] : new[] { "--mod", modFolder },
            .. gameFolder is null ? Array.Empty<string>() : [gameFolder]];
}
