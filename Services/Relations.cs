using System;
using System.Collections.Generic;
using System.Linq;
using EmpireGame;

/// <summary>
/// Feelings between powers (the plan's Part 1, the user's rule): every power has a feeling towards each other power,
/// from 0 to 100, kept in <see cref="Player.Feelings"/>. It is directional: A's feeling towards B need not be B's
/// towards A. From 50 up a power is on the other's side and never attacks it; below 50 it is hostile, the more so the
/// nearer 0, and it never goes below 0. Both ways at 50 or more is an alliance: allies share sight
/// (<see cref="Player.UpdateVision"/>), may share a square but not a city, and a game in which only allies still hold
/// cities and bases is over.
///
/// Feelings move with what happens: an attack, a capture and a nuclear strike lower them (these replace the old
/// per-player revenge counter, AggressionLevelTowardsPlayer, which only a computer power's losses raised); two powers
/// that both hate the same third one warm to each other; a scenario may set a slow drift. Crossing 50 is news
/// (NewsKind.WarDeclared, PactSigned and Betrayal). The numbers are the plan's starting numbers, kept here together so
/// they can be tuned by playing.
/// </summary>
public static class Relations
{
    /// <summary>The line between the sides: at or above it, on the same side; below it, hostile.</summary>
    public const int Friendly = 50;
    public const int Lowest = 0, Highest = 100;

    /// <summary>A feeling nothing has set: towards a power a save from before feelings never recorded, or one a
    /// hand-built test game never seeded. Hostile, because before feelings every power fought every other.</summary>
    public const int Unset = 30;

    /// <summary>A attacks B: B's feeling towards A falls by this...</summary>
    public const int AttackedFall = 10;
    /// <summary>...and A's towards B by this, a little: it has chosen B as an enemy.</summary>
    public const int AttackerFall = 3;
    /// <summary>A takes one of B's cities or bases: B's feeling towards A falls by this.</summary>
    public const int CaptureFall = 30;
    /// <summary>A nuclear strike: the target's owner's feeling towards the firer falls by this...</summary>
    public const int NuclearTargetFall = 50;
    /// <summary>...and everyone else's by this: the whole world saw it.</summary>
    public const int NuclearWitnessFall = 10;
    /// <summary>When a power turns below 50 against one it was friendly to, that one's feeling back drops to this.</summary>
    public const int BetrayedFeeling = 20;

    /// <summary>Common enemy: every CommonEnemyEvery rounds, two powers that both feel below CommonEnemyBelow towards
    /// the same third power each gain CommonEnemyGain towards the other, up to CommonEnemyCap. This is how alliances
    /// form in a game that starts with everyone hostile.</summary>
    public const int CommonEnemyBelow = 30, CommonEnemyGain = 1, CommonEnemyCap = 75, CommonEnemyEvery = 3;

    /// <summary>A random game's starting feelings: RandomLowest to RandomHighest by the seed, for each directed pair;
    /// PersonalityShift less for an Aggressive power, more for a Defensive or Buildup one; never above RandomCap, so
    /// every random game starts as games always have, with everyone hostile.</summary>
    public const int RandomLowest = 15, RandomHighest = 45, PersonalityShift = 10, RandomCap = Friendly - 1;

    /// <summary>Why a feeling moved: it decides who is named as breaking a pact or declaring a war.</summary>
    public enum Cause
    {
        Attacked,         // b attacked a
        Attacking,        // a attacked b
        Captured,         // b took one of a's cities or bases
        NuclearStrike,    // b fired a nuclear weapon at a
        NuclearOutrage,   // b fired one at someone else
        CommonEnemy,
        Drift,
        Betrayed          // b (the player) chose to break with a
    }

    // ───────────────────────── reading ─────────────────────────

    /// <summary>A's feeling towards B. A power feels 100 towards itself.</summary>
    public static int Feeling(Player a, Player b) =>
        a == b ? Highest : a.Feelings.TryGetValue(b.PlayerId, out int feeling) ? feeling : Unset;

    public static int Feeling(Game game, int a, int b)
    {
        if (a == b) return Highest;
        Player? from = Find(game, a), to = Find(game, b);
        return from == null || to == null ? Unset : Feeling(from, to);
    }

    /// <summary>A's feeling towards B is at least 50: A is on B's side and will not attack it.</summary>
    public static bool IsFriendly(Player a, Player b) => Feeling(a, b) >= Friendly;

    public static bool IsFriendly(Game game, int a, int b) => Feeling(game, a, b) >= Friendly;

    /// <summary>Both ways at least 50: an alliance. Allies share sight and may share a square.</summary>
    public static bool Allied(Player a, Player b) => a != b && IsFriendly(a, b) && IsFriendly(b, a);

    public static bool Allied(Game game, int a, int b) => a != b && IsFriendly(game, a, b) && IsFriendly(game, b, a);

    /// <summary>How hostile A is towards B: 0 when friendly, rising to 1 at a feeling of 0. The AI's target choices
    /// weigh by it where they used to weigh by the revenge counter.</summary>
    public static double Hostility(Player a, Player b)
    {
        int feeling = Feeling(a, b);
        return feeling >= Friendly ? 0 : (Friendly - feeling) / (double)Friendly;
    }

    public static double Hostility(Game game, int a, int b)
    {
        int feeling = Feeling(game, a, b);
        return feeling >= Friendly ? 0 : (Friendly - feeling) / (double)Friendly;
    }

    private static Player? Find(Game game, int id) => game.Players.FirstOrDefault(p => p.PlayerId == id);

    // ───────────────────────── changing ─────────────────────────

    /// <summary>
    /// Moves A's feeling towards B by <paramref name="delta"/>, kept within 0 to 100, and tells the news when it
    /// crosses 50. Falling below 50 is a declaration of war, or the betrayal of a pact if the two were allied; the
    /// one to blame is B when A was wronged (attacked, robbed of a city, struck by a nuclear weapon, betrayed),
    /// otherwise A. Whoever A turns against has its own feeling back dropped to BetrayedFeeling. Rising to 50 is a
    /// pact once both feel it.
    /// </summary>
    public static void Adjust(Game? game, Player a, Player b, int delta, Cause cause)
    {
        if (a == b || delta == 0) return;
        int before = Feeling(a, b);
        bool wasAllied = Allied(a, b);
        int after = Math.Clamp(before + delta, Lowest, Highest);
        a.Feelings[b.PlayerId] = after;

        if (before >= Friendly && after < Friendly)
        {
            bool wronged = cause is Cause.Attacked or Cause.Captured or Cause.NuclearStrike or Cause.Betrayed;
            Player culprit = wronged ? b : a, other = wronged ? a : b;
            Tell(game, wasAllied ? NewsKind.Betrayal : NewsKind.WarDeclared, culprit, other);
            // Set, not adjusted: the fall is the betrayal's, one story already tells it, and a second crossing would
            // tell it again
            if (Feeling(b, a) > BetrayedFeeling) b.Feelings[a.PlayerId] = BetrayedFeeling;
        }
        else if (before < Friendly && after >= Friendly && Allied(a, b))
            Tell(game, NewsKind.PactSigned, a, b);
    }

    // A change of sides is world news, but only between powers the player knows of: their own, or two they have met
    // (Player.HasContacted), which is who could know there was anything to break. NewsDesk.Reportable reads KnownTo.
    private static void Tell(Game? game, NewsKind kind, Player actor, Player subject)
    {
        if (game == null) return;
        game.Report(new NewsEvent
        {
            Kind = kind, ActorId = actor.PlayerId, SubjectId = subject.PlayerId,
            KnownTo = game.Players.Where(p => p == actor || p == subject
                                              || (p.HasContacted(actor.PlayerId) && p.HasContacted(subject.PlayerId)))
                          .Select(p => p.PlayerId).ToList()
        });
    }

    /// <summary>A attacked B (a fight, a strike on a structure, a steered fall, an anti-satellite kill).</summary>
    public static void Attacked(Game game, int attackerId, int victimId)
    {
        if (attackerId == victimId || Find(game, attackerId) is not Player attacker || Find(game, victimId) is not Player victim) return;
        Adjust(game, victim, attacker, -AttackedFall, Cause.Attacked);
        Adjust(game, attacker, victim, -AttackerFall, Cause.Attacking);
    }

    /// <summary>A took one of B's cities or bases.</summary>
    public static void Captured(Game game, int takerId, int loserId)
    {
        if (takerId == loserId || Find(game, takerId) is not Player taker || Find(game, loserId) is not Player loser) return;
        Adjust(game, loser, taker, -CaptureFall, Cause.Captured);
    }

    /// <summary>A fired a nuclear weapon: the owners of what was aimed at fall a long way towards it, and every other
    /// power still in the game some way.</summary>
    public static void Nuclear(Game game, int firerId, IEnumerable<int> targetIds)
    {
        if (Find(game, firerId) is not Player firer) return;
        var targets = new HashSet<int>(targetIds.Where(id => id != firerId));
        foreach (Player other in game.Players.Where(p => p != firer && !p.HasBeenEliminated).ToList())
            Adjust(game, other, firer, targets.Contains(other.PlayerId) ? -NuclearTargetFall : -NuclearWitnessFall,
                   targets.Contains(other.PlayerId) ? Cause.NuclearStrike : Cause.NuclearOutrage);
    }

    /// <summary>The player has chosen to act against a power that feels friendly towards them (the window asks
    /// first): that power's feeling towards them drops to BetrayedFeeling.</summary>
    public static void Betray(Game game, int betrayerId, int victimId)
    {
        if (betrayerId == victimId || Find(game, betrayerId) is not Player betrayer || Find(game, victimId) is not Player victim) return;
        int feeling = Feeling(victim, betrayer);
        if (feeling > BetrayedFeeling) Adjust(game, victim, betrayer, BetrayedFeeling - feeling, Cause.Betrayed);
    }

    /// <summary>
    /// Once a round (Game.ProcessTurnMechanics): the common enemy, every CommonEnemyEvery rounds, then any drift a
    /// scenario has set. The pairs that share an enemy are found before anything changes, so the order the powers are
    /// listed in does not decide who warms to whom.
    /// </summary>
    public static void RoundPassed(Game game)
    {
        var live = game.Players.Where(p => !p.HasBeenEliminated).ToList();
        if (game.TurnNumber % CommonEnemyEvery == 0)
        {
            var warming = new List<(Player A, Player B)>();
            for (int i = 0; i < live.Count; i++)
                for (int j = i + 1; j < live.Count; j++)
                {
                    Player a = live[i], b = live[j];
                    if (live.Any(c => c != a && c != b && Feeling(a, c) < CommonEnemyBelow && Feeling(b, c) < CommonEnemyBelow))
                        warming.Add((a, b));
                }
            foreach (var (a, b) in warming)
            {
                if (Feeling(a, b) < CommonEnemyCap) Adjust(game, a, b, CommonEnemyGain, Cause.CommonEnemy);
                if (Feeling(b, a) < CommonEnemyCap) Adjust(game, b, a, CommonEnemyGain, Cause.CommonEnemy);
            }
        }

        foreach (Player a in live)
            foreach (var (towards, drift) in a.Drift.ToList())
                if (drift.Every > 0 && game.TurnNumber % drift.Every == 0 && live.FirstOrDefault(p => p.PlayerId == towards) is Player b)
                    Adjust(game, a, b, drift.Amount, Cause.Drift);
    }

    /// <summary>
    /// A random game's starting feelings, from the map's seed. Drawn from a generator of their own rather than the
    /// map's, so every seed still gives the map it always gave (MainWindow.GenerateMap draws in a fixed order).
    /// </summary>
    public static void SeedRandomGame(Game game, int seed)
    {
        var random = new Random(unchecked(seed * 31 + 17));
        foreach (Player a in game.Players.OrderBy(p => p.PlayerId))
        {
            int shift = a.Personality?.Playstyle switch
            {
                AIPlaystyle.Aggressive => -PersonalityShift,
                AIPlaystyle.Defensive or AIPlaystyle.Buildup => PersonalityShift,
                _ => 0
            };
            foreach (Player b in game.Players.OrderBy(p => p.PlayerId))
                if (a != b)
                    a.Feelings[b.PlayerId] = Math.Clamp(random.Next(RandomLowest, RandomHighest + 1) + shift, Lowest, RandomCap);
        }
    }

    // ───────────────────────── the end of the game ─────────────────────────

    /// <summary>The powers still holding a city or base.</summary>
    public static List<Player> Holders(Game game) =>
        game.Players.Where(p => !p.HasBeenEliminated && p.Structures.Any(s => s is City || s is Base)).ToList();

    /// <summary>
    /// True when at least two powers still hold cities or bases and every one of them is allied with every other: there
    /// is nobody left for them to fight, so the game is over (a shared victory, if the player is among them). A single
    /// holder is left to the old rule, which waits for the last of the others' units, so that ending is unchanged.
    /// </summary>
    public static bool OnlyAlliesRemain(Game game)
    {
        var holders = Holders(game);
        if (holders.Count < 2) return false;
        for (int i = 0; i < holders.Count; i++)
            for (int j = i + 1; j < holders.Count; j++)
                if (!Allied(holders[i], holders[j])) return false;
        return true;
    }
}
