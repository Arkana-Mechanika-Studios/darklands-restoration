using System.Globalization;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Rules;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Cards.Scripts;

/// <summary>
/// "$Guild00": an audience with the masters of the guild handed on in party-map-column. Ask about
/// training, argue the city's politics with them, buy their support, or press them with the
/// guild leader's secret (and the evidence for it).
/// </summary>
// orig: R070+0x177A (19AF:000A) matched; tests: CardSmokeTests
// orig: handler setup R070+0x24A2 (standard pop-ups, none offered; unused-line handler 0dd4)
public sealed class GuildMastersAudience : Card
{
    private const int PoliticsQuest = 2;
    private const int FactKind = 0x1C;

    /// <summary>The evidence item for each of the seven secrets.</summary>
    private static readonly int[] EvidenceForSecret = [0x78, 0x79, 0x78, 0x7C, 0x7E, 0x7F, 0x80];

    public override int Number => 0x6A;

    public override int Run(CardContext c)
    {
        Show(c, 356);
        c.Next = Number;
        var guild = c.GuildCode;
        var menu = Menu(c, 0);
        menu.Enable(1, 2, 9);
        c.Support[0] = c.SideOf(guild);
        if (guild is 2 or 4 or 0x10 or 8 or 0x20)
        {
            menu[0] = OptionState.Enabled;
        }
        if (Fact(c, 0x17) == guild)
        {
            menu[1] = OptionState.Hidden;
        }
        else if ((Fact(c, 0x0D) & guild) != 0)
        {
            menu[1] = OptionState.Shown;
        }
        var side = Fact(c, 0);
        if (side == -1 && c.SideOf(guild) == 1)
        {
            menu[1] = menu[2] = menu[3] = OptionState.Hidden;
        }
        else if (side == 1 && c.SideOf(guild) == 2)
        {
            // DORMANT: place-side-read returns −1, 0 or 1, never 2.
            menu[1] = menu[2] = menu[3] = OptionState.Hidden;
        }
        else if (side == -1)
        {
            c.Variables.Named[0] = c.ExeText("exe:DS:5E47");  // "rebel"
        }
        else if (side == 1)
        {
            c.Variables.Named[0] = c.ExeText("exe:DS:5E4D");  // "conservative"
        }
        c.Variables.Money[0] = Money.From(0, 0, Contribution(c));
        if (c.State.Party.Purse < c.Variables.Money[0])
        {
            menu[2] = OptionState.Shown;
        }
        if ((Fact(c, 9) & guild) != 0)
        {
            menu[3] = OptionState.Enabled;
        }

        return menu.Run(
            new MenuLine(chance => AskAboutTraining(c, menu, guild, chance), () => TrainingChance(c, guild)),
            new MenuLine(chance => ArgueThePolitics(c, menu, guild, chance),
                () => new OptionHint(Math.Clamp(Math.Max(Insight(c), Bearing(c)), 0, 99), "", c.Leader)),
            new MenuLine(_ => BuyTheirSupport(c, menu, guild), () => new OptionHint(-1, NoRisk, c.Leader)),
            new MenuLine(chance => PressTheLeader(c, guild, chance), () => BlackmailChance(c)),
            // DORMANT: line 4 (card-option-flag-4 = 0) does nothing. orig: R070+0x2314 (hint 0ba6 "No risk.", leader)
            new MenuLine(_ => { }, () => new OptionHint(-1, NoRisk, c.Leader)),
            // DORMANT: lines 5..8 (option-flag = 0): time passes. orig: R070+0x2350/0c24/0c68/0cac (hints 0bec/0c30/0c74/0cb8)
            new MenuLine(_ => c.PassHours(0), OptionHint.Saying(SuccessAssured)),
            new MenuLine(_ => c.PassHours(0), OptionHint.Saying(SuccessAssured)),
            new MenuLine(_ => c.PassHours(0), OptionHint.Saying(SuccessAssured)),
            new MenuLine(_ => c.PassHours(0), OptionHint.Saying(SuccessAssured)),
            // orig: R070+0x2460 (hint 0cf8): back to the card before.
            new MenuLine(_ => c.Next = c.PreviousCard, () => new OptionHint(-1, SuccessAssured, c.Leader)));
    }

    private static int Fact(CardContext c, int type) => c.Events.FactValue(PoliticsQuest, type, c.Here);

    /// <summary>The contribution that buys the guild ($Money1, in pfennigs): richer parties pay more, bigger cities more.</summary>
    // C: (unsigned)purse-in-pfennigs(): the purse in pfennigs cut to 16 bits; the rest is unsigned 16-bit arithmetic.
    private static int Contribution(CardContext c)
    {
        var pfennigs = (ushort)c.State.Party.Purse.TotalPfennigs;
        var perSize = (ushort)(pfennigs / 20 + 120);
        return (ushort)((ushort)(perSize * (ushort)c.LocationQuery(c.Here, 2)) / 6);
    }

    // orig: R070+0x1C50
    private static OptionHint TrainingChance(CardContext c, int guild)
    {
        var chance = Fact(c, 0x17) == guild && Fact(c, 0) == -1
            ? 100
            : c.Attribute(Who.Leader, (int)Attribute.Charisma) + (c.HereQuery(0) + c.PartyGet(4) / 20);
        return new OptionHint(Math.Clamp(chance, 0, 99), "", c.Leader);
    }

    /// <summary>A teacher of the guild's skills ($Money1 a day) for a week, or a sneer.</summary>
    // orig: R070+0x1B04
    private static void AskAboutTraining(CardContext c, CardMenu menu, int guild, int chance)
    {
        if (c.Succeeds(chance))
        {
            // C: (unsigned) location-now-query(0x21) % 15: the unsigned remainder; no "already there" test here.
            int Teacher(int skillQuery) => c.HereQuery(skillQuery) + (ushort)c.HereQuery(0x21) % 15 - 5;
            int ability;
            List<int> taught = [];
            switch (guild)
            {
                case 2:
                case 0x10:
                    ability = Teacher(4);
                    taught = [0, 1];
                    break;
                case 4:
                    ability = Teacher(5);
                    taught = [0, 1];
                    break;
                case 8:
                    ability = Teacher(6);
                    // BUG: guild 8's teacher teaches "skill" 0x80, which is no skill (0..18): a lesson practises skill byte 0x80 of the
                    //   member, which is Edged Weapons of the NEXT member's record (for the fifth: memory no saved game holds), the camp's box
                    //   names a word read past the skill names, and the rewrite had an exception there (B-08941b, set 3b).
                    //   Fixed (FixBowyersTeacherSkill, data safety, every player mode): the Bowyers' own journeyman's skill, by the same
                    //   (party seed + city) % 3 rule. Decision: fix, the 1992 behaviour exact behind the switch (the user's choice, 2026-11-28).
                    taught = [c.State.Behaviour.FixBowyersTeacherSkill ? BowyersGuild.JourneymanKind(c) : CampStay.PastTheSkills];
                    break;
                default:
                    ability = Teacher(8);
                    taught = [0x0E];
                    break;
            }
            foreach (var skill in taught)
            {
                Hire(c, ability, skill);
            }
            // BUG: the text names the fee as $Money1, 80 to 150 pfennigs a day, but the teacher event records 0x32 = 50 pfennigs (Hire),
            //   which the camp charges: the party is told one price and pays another. (Text 2 itself names no fee: see below.)
            //   Fixed (FixTeacherFeeTold): the text tells what the camp charges. Decision: fix, in Fixed (the user's choice, 2026-11-28, F-1 set 3b).
            c.Variables.Money[0] = TeacherFee.Told(c, Money.From(0, 0, Math.Clamp(c.Random(ability + 100), 80, 150)), [.. taught]);
            c.Screen.Text(2, TextFrame.BlankPage);
            // BUG: text 2 says "teach $Text1 ... our teacher's ability is $Text2", but the card sets neither slot (R070 sets only $Money1): they
            //   print whatever an earlier card left there. In fact text 2 holds none of the three: the texts that do ("our guild can teach $Text1 for
            //   $Money1 per day ... our teacher's ability is $Text2, so you cannot progress beyond that") are $GUILD00's texts 9 and 10, which the card
            //   never shows (text 9 ends "I forgot to mention another...", for a guild with two teachers; text 10 is the last or only one).
            //   With the teacher's limit (FixTeacherAbilityLimit, set 3 Q6) the party is told before it pays. Fixed (FixTeacherAbilityLimit):
            //   after text 2 ("finally the leader returns") each teacher is named in 9 (not the last) or 10 (the last), with $Text1 = the skill,
            //   $Text2 = his ability and $Money1 = the fee the camp charges. Decision: fix, in Fixed (the user's choice, 2026-11-28, F-1 set 3b, Q0/Q2c).
            if (c.State.Behaviour.FixTeacherAbilityLimit)
            {
                for (var k = 0; k < taught.Count; k++)
                {
                    c.Variables.Texts[0] = c.Word(OriginalWords.SkillNames, taught[k]);
                    c.Variables.Texts[1] = ability.ToString(CultureInfo.InvariantCulture);
                    c.Variables.Money[0] = TeacherFee.Charged(c, taught[k]) ?? c.Variables.Money[0];
                    c.Screen.Text(k < taught.Count - 1 ? 9 : 10, TextFrame.BlankPage);
                }
            }
        }
        else
        {
            c.Screen.Text(1, TextFrame.BlankPage);
            c.Next = c.PreviousCard;
        }
        menu[0] = OptionState.Shown;
    }

    /// <summary>A teacher of <paramref name="skill"/> whose ability is <paramref name="ability"/> (the event's extra word), a week, 50 pfennigs a day.</summary>
    private static void Hire(CardContext c, int ability, int skill)
    {
        var slot = c.Events.Create(-2, c.Here, ability, 0x28, skill, 0x32, 0, 0xA8, 0, 0);
        // Not in the original: the guild's teachers are marked (the event's first data word, which a teacher event leaves 0 and no
        // reader of teachers asks for) so the camp can tell them from the others': FixTeacherAbilityLimit, F-1 set 3.
        if (slot >= 0 && c.State.Behaviour.FixTeacherAbilityLimit)
        {
            c.Events[slot]!.Data1 = CampStay.GuildTeacherMark;
        }
    }

    private static int Insight(CardContext c) =>
        c.Skill(Who.Leader, (int)Skill.SpeakCommon) / 10 + (c.HereQuery(0) / 2 + (c.PartyGet(4) / 20 + c.Attribute(Who.Leader, (int)Attribute.Charisma) / 4));

    private static int Bearing(CardContext c) =>
        c.Attribute(Who.Leader, (int)Attribute.Charisma) + (c.HereQuery(0) / 10 + (c.Skill(Who.Leader, (int)Skill.SpeakCommon) / 2 + c.PartyGet(4) / 100));

    /// <summary>
    /// Argue the politics: success moves the guild towards the party's cause (from a side to
    /// neutral, or from neutral to the cause); charm (text 4) or bearing (text 5) wins it.
    /// </summary>
    // orig: R070+0x1CCE (hint R070+0x1E8C)
    // C: the hint's larger-of(a, b) evaluates b (bearing) first; neither draws.
    private void ArgueThePolitics(CardContext c, CardMenu menu, int guild, int chance)
    {
        c.PassHours(1);
        if (c.Succeeds(chance))
        {
            c.Support[0] = c.SideOf(guild);
            c.SetSide(guild, c.Support[0] != 0 ? 0 : Fact(c, 0));
            c.Support[0] = c.SideOf(guild);
            if (Insight(c) <= Bearing(c))
            {
                c.AdjustReputation(c.Here, 1, 1);
                c.Screen.Text(4);
                c.PracticeSkill(c.Leader, (int)Skill.SpeakCommon, 1, 8, -1);
            }
            else
            {
                c.Screen.Text(5);
            }
        }
        else
        {
            c.AdjustReputation(c.Here, -1, -1);
            c.Screen.Text(3);
            c.PracticeSkill(c.Leader, (int)Skill.SpeakCommon, 0, 8, -1);
        }
        menu[1] = OptionState.Shown;
        c.Events.Update(-2, c.Here, FactKind, 0x0D, guild, PoliticsQuest, EventUpdate.Or);
        c.Next = Number;
    }

    /// <summary>A "contribution" buys the guild for the party's cause (no roll).</summary>
    // orig: R070+0x1F82 (hint 088e "No risk.", leader)
    // C: $Money1 is the contribution unless a training offer has replaced it meanwhile.
    private void BuyTheirSupport(CardContext c, CardMenu menu, int guild)
    {
        c.PassHours(1);
        c.AdjustReputation(c.Here, 1, 1);
        c.State.Party.Purse = c.State.Party.Purse.Subtract(c.Variables.Money[0]);
        c.Support[0] = c.SideOf(guild);
        c.SetSide(guild, Fact(c, 0));
        c.Support[0] = c.SideOf(guild);
        c.Screen.Text(0x0B);
        menu[2] = OptionState.Shown;
        c.Next = Number;
    }

    /// <summary>The evidence for the city's secret, or −1 when the remainder is negative.</summary>
    // C: a negative (q + 2) % 7 matches no case: the original then counts an uninitialised item code.
    private static int Evidence(CardContext c)
    {
        var secret = (c.LocationQuery(c.Here, 0x21) + 2) % 7;
        return secret is >= 0 and <= 6 ? EvidenceForSecret[secret] : -1;
    }

    // orig: R070+0x222C
    private static OptionHint BlackmailChance(CardContext c)
    {
        var chance = c.Skill(Who.Leader, (int)Skill.SpeakCommon) / 4 + (Math.Abs(c.HereQuery(0)) / 4 + c.PartyGet(4) / 50);
        // C: with no matching secret the original counts the item code k left uninitialised: a return offset of the R043+0x1BD2 call chain
        // (>= 0x100), never an item code (<= 0x80), so R029+0x0C76 gives 0, as nothing counted here.
        var evidence = Evidence(c);
        if (evidence != -1 && c.CountItems(Who.Everybody, evidence) != 0)
        {
            chance += 50;
        }
        return new OptionHint(Math.Clamp(chance, 0, 100), "", c.Leader);
    }

    /// <summary>
    /// Hint at the leader's secret: he gives way and the guild takes the party's side, or he
    /// laughs (and if the party shows its evidence, he takes it).
    /// </summary>
    // orig: R070+0x2038
    private void PressTheLeader(CardContext c, int guild, int chance)
    {
        var evidence = Evidence(c);
        if (c.Succeeds(chance))
        {
            c.AdjustReputation(c.Here, 5, 5);
            c.PassHours(2);
            c.Support[0] = c.SideOf(guild);
            c.SetSide(guild, Fact(c, 0));
            c.Support[0] = c.SideOf(guild);
            c.Screen.Text(7);
            ForgetTheSecret(c);
            // C: the success path jumps into the evidence switch of the failure path: the evidence is handed over.
            if (evidence != -1)
            {
                c.TakeItem(Who.Everybody, evidence);
            }
        }
        else
        {
            c.PassHours(1);
            if (evidence == -1 || c.CountItems(Who.Everybody, evidence) == 0)
            {
                c.Screen.Text(6);
            }
            else
            {
                c.Screen.Text(8);
                ForgetTheSecret(c);
                c.TakeItem(Who.Everybody, evidence);
            }
        }
        c.Next = Number;
    }

    private static void ForgetTheSecret(CardContext c)
    {
        c.Events.Update(-2, c.Here, FactKind, 8, -3, PoliticsQuest, EventUpdate.And);
        c.Events.Update(-2, c.Here, FactKind, 9, -3, PoliticsQuest, EventUpdate.And);
    }
}
