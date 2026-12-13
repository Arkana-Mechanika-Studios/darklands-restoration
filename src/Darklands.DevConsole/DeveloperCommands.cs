using Darklands.Core;

namespace Darklands.DevConsole;

/// <summary>
/// The console's commands of developer mode (dev.mode, --dev; loader question 8): <c>rule</c> sets a gameplay switch of the game being
/// played by hand, which makes it a Custom game (loader question 7). The hosts register them only with developer mode on; a replay
/// registers them always, as a recording that holds one was made with it on.
/// </summary>
// Not in the original: developer mode (release 1.3 step L3).
public static class DeveloperCommands
{
    /// <summary>The command's help line.</summary>
    public const string RuleHelp = "rule [<switch id> on|off]  (developer mode: set a gameplay switch of this game by hand; it then plays as Custom. "
        + "Without an id: the switches set by hand)";

    /// <summary>Registers <c>rule</c>; <paramref name="game"/> gives the game being played (null when none is).</summary>
    public static void RegisterRule(GameConsole console, Func<GameState?> game)
    {
        ArgumentNullException.ThrowIfNull(console);
        console.Add(new ConsoleCommand("rule", RuleHelp, words => game() is { } state ? Rule(state.Behaviour, words) : ConsoleResult.Error("no game is being played yet")));
    }

    /// <summary>
    /// <c>rule</c>: no word, the switches set by hand; an id, its state; an id and on or off, the switch set by hand (a gameplay switch
    /// only: the data-safety and drawing fixes stay).
    /// </summary>
    public static ConsoleResult Rule(OriginalBehaviour rules, string[] words)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(words);
        if (words.Length == 0)
        {
            var byHand = rules.SetByHandIds.ToList();
            return byHand.Count == 0
                ? ConsoleResult.Ok($"this game plays {rules.Title}; no switch is set by hand")
                : ConsoleResult.Ok([$"this game plays {rules.Title}:", .. byHand.Select(id => $"  {id} {(rules.IsOn(id) ? "on" : "off")}")]);
        }
        var id = words[0];
        if (RuleTable.IndexOf(id) < 0)
        {
            return ConsoleResult.Error($"no switch has the id \"{id}\" (docs/faithfulness/SWITCHES.md lists them)");
        }
        if (words.Length == 1)
        {
            return ConsoleResult.Ok($"{id} is {(rules.IsOn(id) ? "on" : "off")}{(rules.SetByHandIds.Contains(id) ? " (set by hand)" : "")}");
        }
        var on = words[1].Equals("on", StringComparison.OrdinalIgnoreCase);
        if (words.Length != 2 || (!on && !words[1].Equals("off", StringComparison.OrdinalIgnoreCase)))
        {
            return ConsoleResult.Error("rule <switch id> on or rule <switch id> off?");
        }
        return rules.SetByHand(id, on) is { } why
            ? ConsoleResult.Error(why)
            : ConsoleResult.Ok($"{id} {(on ? "on" : "off")}, set by hand: this game now plays {rules.Title}; its saves record it");
    }
}
