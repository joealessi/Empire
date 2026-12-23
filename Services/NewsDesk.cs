using System;
using System.Collections.Generic;
using System.Linq;

public enum NewsKind
{
    Battle, StructureCaptured, StructureDestroyed, PlayerEliminated, HydrogenBomb,
    SiegeDeclared, SiegeLifted, Deficit, Recovered, AircraftLost, MarketWatch,
    RoadsOpened, HighwaysOpened, FirstSatellite, SatelliteDown, OrbitalDrop, StationLost,
    NuclearStrike, MissileIntercepted,
    WarReport, FirstContact, BaseFounded, BridgeCompleted, SupplyCut, SupplyRestored,
    CapitalShipLost, TechnologyGained, LossesMilestone, KillsMilestone,
    WarDeclared, PactSigned, Betrayal
}

/// <summary>
/// Something that happened and might make the Enterprise News Network ticker. The engine
/// only records the facts (Game.News); NewsDesk decides what the player may know and how
/// it is said.
/// </summary>
public class NewsEvent
{
    public NewsKind Kind;
    public int Turn;

    // Battle: winner and loser (-1 when both units were lost). Capture: new and old owner.
    // Hydrogen bomb: who dropped it and on whom. Others: the player it concerns, as Subject.
    public int ActorId = -1, SubjectId = -1;
    // A battle that cost both units: the defender's owner, since Subject is the attacker's and there is no winner.
    // Without it a power that lost a unit defending could not be told, nor its loss counted (Game.GatherNews).
    public int OtherId = -1;
    public string ActorUnit, SubjectUnit;   // unit type names: the winner's and the loser's
    public string Promotion;                // "Veteran" or "Elite" when the winner was promoted
    // The names the units carried (Unit.Designation), the winner's and the loser's, as ActorUnit and SubjectUnit.
    // The loser's is fixed at the fight; the window fills in the winner's when the player names it on promotion.
    public string? ActorDesignation, SubjectDesignation;
    public string Place;                    // a structure's name
    public bool Retracted;                  // a fight the player broke off: it did not happen
    public bool Tallied;                    // a battle already counted toward losses and kills (Game.GatherNews), so a second gathering does not count it again
    public int Casualties;                  // a satellite's fall or a nuclear strike: units lost on the ground. A losses or kills milestone: the total reached
    public bool Steered;                    // a satellite's fall: brought down on a chosen target
    public int Aboard;                      // an orbital station lost: the troops that went with it
    public List<int>? SeenBy;               // what happens at one square (an orbital drop, a first contact, a base or bridge built): the players who could see it
    public string? Destination;             // a supply line cut or restored: the city or base it delivers to
    public string? Technology;              // a technology gained: "High Technology", "High Technology 2", "Roads" or "Highways"
    public List<int>? KnownTo;              // a war, a pact or a betrayal (Relations): the players who know of both powers, so may hear of it

    // A war report: each power still in the field, the cities and bases the human knows it holds, and the same at the
    // last report (-1 when there was none to compare with). Since: the turn of that last report, 0 for none.
    public List<(int PlayerId, int Cities, int Bases, int CitiesBefore, int BasesBefore)>? Standings;
    public int Since;

    // Market Watch: each traded resource's price now, and when Market Watch last ran
    public List<(ResourceType Resource, double Now, double Before)> Prices;
}

/// <summary>Who is speaking: the anchor reads the headlines, the rest are NewsCommentators. Sagen and Curie are two, as on screen.</summary>
public enum NewsSpeaker { Anchor, Biff, Carly, Sagen, Curie, Pattoff }

/// <summary>One speaker's words in a story: a caption on the ENN television.</summary>
public readonly record struct NewsSegment(NewsSpeaker Speaker, string Text);

/// <summary>
/// One item of the news: the headline the anchor reads and, sometimes, a commentator's remark on it.
/// Kept in its parts because the ENN television shows who is speaking; ToString is the one line the
/// message log and the ticker have always shown, "headline ENN title Name: remark", unchanged.
/// A quiet turn's commentator line is a story with no headline.
/// </summary>
public sealed class NewsStory
{
    /// <summary>How a special report's headline begins. The television shows it as a banner instead of reading it out.</summary>
    public const string SpecialMark = "ENN SPECIAL REPORT.";

    public string Headline = "";
    public NewsCommentators.Remark? Remark;

    public bool Special => Headline.StartsWith(SpecialMark, StringComparison.Ordinal);

    /// <summary>A story that is a headline alone: the welcome, a filler, the ticker's still.</summary>
    public static NewsStory Read(string headline) => new NewsStory { Headline = headline ?? "" };

    /// <summary>Who says what, in order: the anchor reads the headline, then the remark's speaker or speakers.</summary>
    public List<NewsSegment> Segments()
    {
        var segments = new List<NewsSegment>();
        if (Headline.Length > 0)
            segments.Add(new NewsSegment(NewsSpeaker.Anchor, Special ? Headline.Substring(SpecialMark.Length).TrimStart() : Headline));
        if (Remark != null) segments.AddRange(Remark.Segments());
        return segments;
    }

    public override string ToString() =>
        Remark == null ? Headline : Headline.Length == 0 ? Remark.ToString() : Headline + " " + Remark;
}

/// <summary>
/// The Enterprise News Network: turns a turn's NewsEvents into the headlines the human
/// player sees. No window code, so the wording and the rules can be tested.
///
/// The ticker shows only when there is news. The voice is a plain news bulletin: the user
/// asked for reports that read like real ones, not jokes. Colour comes only from the
/// commentators (NewsCommentators), brought on after some headlines, never more than
/// MostComments in one turn's news. When QuietGap turns have gone by with nothing to
/// report, one quiet-turn item runs: a report built from the player's own numbers
/// (Filler), or a commentator's quiet-turn line. Then the count starts again.
/// </summary>
public static class NewsDesk
{
    /// <summary>Turns with nothing on the ticker before a quiet-turn item is run.</summary>
    public const int QuietGap = 3;

    // Each is followed by a clause ("ENN reports Emperor Alessi has..."), so every headline must be written as one
    private static readonly string[] Openers =
    {
        "ENN reports", "ENN can confirm", "ENN correspondents report", "ENN has learned", "Reports reaching ENN say"
    };

    /// <summary>Commentators heard in one turn's news, at the most. A hydrogen bomb always gets one.</summary>
    public const int MostComments = 2;

    /// <summary>How often a quiet-turn item is a commentator's line rather than a report from the numbers: one in this many.</summary>
    public const int QuietVoiceOdds = 4;

    // The kind of filler run last, so the same report does not run twice in a row
    private static int lastFiller = -1;

    /// <summary>
    /// One item for a quiet stretch: now and then a commentator's quiet-turn line, otherwise a
    /// report from the human's own state (Filler). The commentators keep their own memory of
    /// lines used lately (NewsCommentators.Comment); a filler's numbers change with the game.
    /// </summary>
    public static NewsStory Fluff(Game game, int humanId, Random random)
    {
        if (random.Next(QuietVoiceOdds) == 0)
        {
            var remark = NewsCommentators.Speak(NewsCommentators.Topic.QuietTurn, random);
            if (remark != null) return new NewsStory { Remark = remark };
        }
        string? filler = Filler(game, humanId, random);
        return filler != null ? NewsStory.Read(filler) : new NewsStory { Remark = NewsCommentators.Speak(NewsCommentators.Topic.QuietTurn, random) };
    }

    /// <summary>For the self-test only: forget the filler run last and the remarks heard lately, so a seeded run reads the same whatever ran before.</summary>
    internal static void ForgetRecent()
    {
        lastFiller = -1;
        NewsCommentators.ForgetRecent();
    }

    /// <summary>The kinds of quiet-turn report, in the order Filler numbers them.</summary>
    public static readonly string[] FillerDesks = { "ENN home front:", "ENN economy:", "ENN front line:", "ENN markets:", "ENN defence desk:" };

    /// <summary>
    /// A report for a quiet turn, from real numbers: what the human's cities and bases delivered
    /// this round, income against upkeep, sieges and supply lines, market prices, or the forces
    /// under arms. Only the human's own state and the market, which anyone can see: nothing that
    /// the fog of war hides. Never the same kind twice running. Null only when none applies.
    /// </summary>
    public static string? Filler(Game game, int humanId, Random random)
    {
        Player? human = game.Players.FirstOrDefault(p => p.PlayerId == humanId);
        var order = Enumerable.Range(0, FillerDesks.Length).OrderBy(_ => random.Next()).ToList();
        // The one run last goes to the back: used only when nothing else applies
        if (order.Remove(lastFiller)) order.Add(lastFiller);
        foreach (int kind in order)
        {
            string? item = kind == 3 ? MarketFiller(game) : human == null ? null : Filler(game, human, kind);
            if (item == null) continue;
            lastFiller = kind;
            return item;
        }
        return null;
    }

    // The market's prices are public, so this one needs no player
    private static string MarketFiller(Game game)
    {
        var prices = Market.Traded.Select(r => (Name: Market.Name(r), Price: Market.SellPrice(game, r))).ToList();
        string rest = string.Join(", ", prices.Skip(1).Select(p => $"{p.Name} at {p.Price:0.00}"));
        return $"{FillerDesks[3]} {prices[0].Name} trades at {prices[0].Price:0.00} gold a unit" + (rest.Length > 0 ? $", {rest}." : ".");
    }

    private static string? Filler(Game game, Player human, int kind)
    {
        string desk = FillerDesks[kind];
        string me = Name(game, human.PlayerId);
        var holdings = human.Structures.Where(s => s is City || s is Base).ToList();
        string held = Holdings(holdings.Count(s => s is City), holdings.Count(s => s is Base));
        // "Carthage, Emperor Alessi's only city," reads better than "Emperor Alessi's 1 city"
        string only = holdings.Count == 1 ? $"{holdings[0].GetName()}, {Possessive(me)} only {(holdings[0] is City ? "city" : "base")}," : "";
        switch (kind)
        {
            case 0:   // production
            {
                if (holdings.Count == 0) return null;
                List<string> delivered = game.DeliveredThisRound(human.PlayerId);
                if (delivered.Count > 0)
                    return $"{desk} {Possessive(me)} {(holdings.Count == 1 ? "only " + (holdings[0] is City ? "city" : "base") : "cities and bases")} delivered "
                         + $"{delivered.Count} new unit{(delivered.Count == 1 ? "" : "s")} this turn: {Count(delivered)}.";
                int queued = holdings.Sum(s => s is City c ? c.ProductionQueue.Count : s is Base b ? b.ProductionQueue.Count : 0);
                if (queued > 0)
                    return $"{desk} no new units were delivered to {me} this turn. {queued} order{(queued == 1 ? " is" : "s are")} in production"
                         + (holdings.Count == 1 ? $" at {holdings[0].GetName()}." : $" across {held}.");
                return holdings.Count == 1 ? $"{desk} nothing is in production at {only[..^1]}." : $"{desk} nothing is in production in any of {Possessive(me)} {held}.";
            }
            case 1:   // income and upkeep
            {
                double income = human.GetResourceIncome(game.Map).TryGetValue(ResourceType.Gold, out double g) ? g : 0;
                double upkeep = Upkeep.Assess(human).Gold;
                string trend = upkeep > income ? " Upkeep is running ahead of income, and reserves are falling."
                             : upkeep > 0 ? " Income covers the cost of the forces in the field." : "";
                return $"{desk} {Possessive(me)} treasury holds {human.Gold} gold. Income is {income:0.#} gold a turn against {upkeep:0.#} in upkeep.{trend}";
            }
            case 2:   // sieges and supply lines
            {
                if (holdings.Count == 0) return null;
                var besieged = holdings.Where(s => s.IsUnderFullSiege).Select(s => s.GetName()).ToList();
                string sieges = holdings.Count == 1 ? $"{only} is {(besieged.Count == 0 ? "not " : "")}under siege."
                    : besieged.Count == 0 ? $"none of {Possessive(me)} {held} is under siege."
                    : $"{besieged.Count} of {Possessive(me)} {held} {(besieged.Count == 1 ? "is" : "are")} under siege: {string.Join(", ", besieged)}.";
                var mines = human.Structures.OfType<Mine>().ToList();
                string lines = mines.Count == 0 ? ""
                    : $" {mines.Count(m => m.IsConnected)} of {mines.Count} supply line{(mines.Count == 1 ? " is" : "s are")} delivering.";
                return $"{desk} {sieges}{lines}";
            }
            case 3:
                return MarketFiller(game);
            default:   // forces under arms
            {
                var units = human.Units.Where(u => u.Life > 0).ToList();
                if (units.Count == 0 && holdings.Count == 0) return null;
                var types = units.GroupBy(u => u.GetName()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();
                string mix = string.Join(", ", types.Take(3).Select(g => $"{g.Count()} {Plural(g.Key.ToLowerInvariant(), g.Count())}"))
                           + (types.Count > 3 ? " and others" : "");
                return $"{desk} {me} holds {held}, with {units.Count} unit{(units.Count == 1 ? "" : "s")} under arms" + (mix.Length > 0 ? $": {mix}." : ".");
            }
        }
    }

    // "3 cities and 1 base"; "0 cities" when there is nothing, so a filler still carries a number
    private static string Holdings(int cities, int bases)
    {
        string c = $"{cities} cit{(cities == 1 ? "y" : "ies")}", b = $"{bases} base{(bases == 1 ? "" : "s")}";
        return bases == 0 ? c : cities == 0 ? b : $"{c} and {b}";
    }

    /// <summary>The first thing on the ticker in a new game. A scenario's power is welcomed by its own title
    /// ("Welcome Prime Minister Neville Chamberlain"), or by name alone when the file gives it none.</summary>
    public static string Welcome(string commanderName, string title = "Emperor")
    {
        string name = string.IsNullOrWhiteSpace(commanderName) ? "Commander" : commanderName.Trim();
        return $"Welcome {(string.IsNullOrWhiteSpace(title) ? name : $"{title.Trim()} {name}")}, your future is in your hands. This is ENN.";
    }

    private static string Pick(string[] lines, Random random) => lines[random.Next(lines.Length)];

    /// <summary>
    /// How ENN names a power: "Emperor Alessi", the player and the computer's powers alike, as the user asked.
    /// "Emperor Commander" for a player who kept the default name, as the welcome says it. A scenario's power goes by
    /// its own title instead (Player.Title, the plan's Part 3: "Fuhrer Adolf Hitler"), or by its name alone when the
    /// file gave it no leader and no title. A neutral country is its name alone ("Norway"): it has no ruler in the
    /// game, and needs no title.
    /// </summary>
    public static string Name(Game game, int playerId)
    {
        Player player = game.Players.FirstOrDefault(p => p.PlayerId == playerId);
        if (player == null) return "an unknown power";
        if (player.IsNeutral || string.IsNullOrWhiteSpace(player.Title)) return player.Name;
        return $"{player.Title} {player.Name}";
    }

    private static bool IsNeutral(Game game, int playerId) => game.Players.FirstOrDefault(p => p.PlayerId == playerId)?.IsNeutral == true;

    private static string Possessive(string name) => name.EndsWith("s", StringComparison.Ordinal) ? name + "'" : name + "'s";

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

    private static string Count(IEnumerable<string> units) =>
        string.Join(", ", units.Where(u => u != null).GroupBy(u => u).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => $"{g.Count()} {Plural(g.Key.ToLowerInvariant(), g.Count())}"));

    // "2 armies", not "2 armys": a report that misspells its own numbers does not read as a real one
    private static string Plural(string noun, int count) =>
        count == 1 ? noun : noun.EndsWith("y") && noun.Length > 1 && "aeiou".IndexOf(noun[^2]) < 0 ? noun[..^1] + "ies" : noun + "s";

    private static string Near(string place) => place != null ? $"near {place}" : "in open country";

    /// <summary>
    /// Whether the human may hear of it. A fight is news only to those who were in it:
    /// reporting two other powers' battles would give away what the fog of war hides.
    /// A city changing hands, a power eliminated and a hydrogen bomb are known to all.
    /// A siege, a deficit and a lost aircraft are the human's own business only.
    /// </summary>
    public static bool Reportable(NewsEvent item, int humanId) =>
        !item.Retracted && item.Kind switch
        {
            NewsKind.Battle => item.ActorId == humanId || item.SubjectId == humanId || item.OtherId == humanId,
            // A capital ship sunk is told, like the battle that sank it, only to the two sides
            NewsKind.CapitalShipLost => item.ActorId == humanId || item.SubjectId == humanId,
            // A landing from orbit is news, like a battle, only to the lander and to whoever could see where it came
            // down: telling everyone would give away what the fog of war hides
            NewsKind.OrbitalDrop => item.ActorId == humanId || item.SeenBy?.Contains(humanId) == true,
            // Two powers meeting: news to either of them, and to a third only if it saw where
            NewsKind.FirstContact => item.ActorId == humanId || item.SubjectId == humanId || item.SeenBy?.Contains(humanId) == true,
            // A base or bridge built: the builder's own news, or seen being finished
            NewsKind.BaseFounded or NewsKind.BridgeCompleted => item.SubjectId == humanId || item.SeenBy?.Contains(humanId) == true,
            NewsKind.StructureCaptured or NewsKind.StructureDestroyed or NewsKind.PlayerEliminated or NewsKind.HydrogenBomb
                or NewsKind.MarketWatch or NewsKind.FirstSatellite or NewsKind.SatelliteDown or NewsKind.StationLost => true,   // the sky is seen by everyone
            // A missile's flight is seen round the world, whether it lands or is stopped
            NewsKind.NuclearStrike or NewsKind.MissileIntercepted => true,
            // The war report counts only what the human could know (Game.GatherNews); another power's technology is
            // told as an intelligence report, which the plan allows: it says what they have, not where anything is
            NewsKind.WarReport or NewsKind.TechnologyGained => true,
            // A change of sides is world news between powers the human knows of: its own, or two it has met
            NewsKind.WarDeclared or NewsKind.PactSigned or NewsKind.Betrayal => item.KnownTo?.Contains(humanId) == true,
            _ => item.SubjectId == humanId
        };

    /// <summary>
    /// The stories for everything in the queue, which it empties. Battles between the
    /// same two sides with the same winner are told as one story. With nothing on the
    /// ticker for QuietGap turns, one quiet-turn item. Each story's ToString is its one-line
    /// headline, as the message log and the ticker show it.
    /// </summary>
    public static List<NewsStory> Compose(Game game, int humanId, Random? random = null)
    {
        random ??= Random.Shared;
        var events = new List<NewsEvent>();
        while (game.News.Count > 0)
        {
            NewsEvent item = game.News.Dequeue();
            if (Reportable(item, humanId)) events.Add(item);
        }

        var headlines = new List<NewsStory>();
        int comments = 0;

        // After a headline, sometimes, one of the commentators: always for a hydrogen
        // bomb, otherwise about one headline in two, and no more than MostComments a turn
        void Add(string headline, NewsCommentators.Topic? topic)
        {
            if (headline == null) return;
            var story = NewsStory.Read(headline);
            bool must = topic == NewsCommentators.Topic.HydrogenBomb || topic == NewsCommentators.Topic.Space
                        || topic == NewsCommentators.Topic.Reentry || topic == NewsCommentators.Topic.Interception
                        || topic == NewsCommentators.Topic.WarDeclared || topic == NewsCommentators.Topic.PactSigned
                        || topic == NewsCommentators.Topic.Betrayal;   // the plan: a change of sides always has a commentator
            if (topic.HasValue && (must || (comments < MostComments && random.Next(2) == 0)))
            {
                story.Remark = NewsCommentators.Speak(topic.Value, random);
                if (story.Remark != null) comments++;
            }
            headlines.Add(story);
        }

        foreach (var story in events.Where(e => e.Kind == NewsKind.Battle).GroupBy(e => (e.ActorId, e.SubjectId, e.OtherId)))
        {
            NewsEvent first = story.First();
            NewsCommentators.Topic? topic = first.ActorId < 0 ? (NewsCommentators.Topic?)null
                : first.SubjectId == humanId ? NewsCommentators.Topic.BattleLost : NewsCommentators.Topic.BattleWon;
            Add(Battle(game, humanId, story.ToList(), random), topic);
        }

        foreach (NewsEvent item in events.Where(e => e.Kind != NewsKind.Battle))
            Add(Other(game, humanId, item, random), TopicOf(item.Kind));

        // Real news restarts the count. With none for QuietGap turns, one quiet-turn item,
        // which restarts it too: one every QuietGap turns of quiet, never beside real news.
        if (headlines.Count > 0)
            game.LastNewsTurn = game.TurnNumber;
        else if (game.TurnNumber - game.LastNewsTurn >= QuietGap)
        {
            game.LastNewsTurn = game.TurnNumber;
            headlines.Add(Fluff(game, humanId, random));
        }
        return headlines;
    }

    private static NewsCommentators.Topic? TopicOf(NewsKind kind) => kind switch
    {
        NewsKind.StructureCaptured => NewsCommentators.Topic.CityFallen,
        NewsKind.StructureDestroyed => NewsCommentators.Topic.CityDestroyed,
        NewsKind.PlayerEliminated => NewsCommentators.Topic.PowerEliminated,
        NewsKind.HydrogenBomb => NewsCommentators.Topic.HydrogenBomb,
        NewsKind.SiegeDeclared => NewsCommentators.Topic.SiegeDeclared,
        NewsKind.SiegeLifted => NewsCommentators.Topic.SiegeLifted,
        NewsKind.Deficit => NewsCommentators.Topic.Deficit,
        NewsKind.Recovered => NewsCommentators.Topic.Recovered,
        NewsKind.AircraftLost => NewsCommentators.Topic.AircraftLost,
        NewsKind.FirstSatellite => NewsCommentators.Topic.Space,
        NewsKind.SatelliteDown => NewsCommentators.Topic.Reentry,
        NewsKind.StationLost => NewsCommentators.Topic.Space,
        NewsKind.NuclearStrike => NewsCommentators.Topic.HydrogenBomb,   // a warhead is a warhead, however it arrives
        NewsKind.MissileIntercepted => NewsCommentators.Topic.Interception,
        NewsKind.WarReport => NewsCommentators.Topic.WarReport,
        NewsKind.FirstContact => NewsCommentators.Topic.FirstContact,
        NewsKind.CapitalShipLost => NewsCommentators.Topic.ShipSunk,
        NewsKind.SupplyCut => NewsCommentators.Topic.SupplyCut,
        NewsKind.TechnologyGained => NewsCommentators.Topic.Technology,
        NewsKind.LossesMilestone or NewsKind.KillsMilestone => NewsCommentators.Topic.Casualties,
        NewsKind.WarDeclared => NewsCommentators.Topic.WarDeclared,
        NewsKind.PactSigned => NewsCommentators.Topic.PactSigned,
        NewsKind.Betrayal => NewsCommentators.Topic.Betrayal,
        _ => null
    };

    private static string Battle(Game game, int humanId, List<NewsEvent> fights, Random random)
    {
        NewsEvent first = fights[0];
        string opener = Pick(Openers, random);
        string battles = fights.Count == 1 ? "a battle" : $"{fights.Count} battles";

        if (first.ActorId < 0)   // both units lost
        {
            string units = Count(fights.SelectMany(f => new[] { f.ActorUnit, f.SubjectUnit }));
            string sides = first.OtherId >= 0
                ? $"{Name(game, first.SubjectId)} and {Name(game, first.OtherId)} have fought {(fights.Count == 1 ? "an engagement" : $"{fights.Count} engagements")} that left no survivors on either side"
                : $"an engagement involving {Name(game, first.SubjectId)} has left no survivors on either side";
            // The attacker is Subject's; the defender, ActorUnit, is Other's (or of no known power)
            var fallen = fights.SelectMany(f => new[]
            {
                Named(f.SubjectDesignation) ? Designated(Name(game, f.SubjectId), f.SubjectDesignation) : null,
                Named(f.ActorDesignation) ? (f.OtherId >= 0 ? Designated(Name(game, f.OtherId), f.ActorDesignation) : $"the unit designated {f.ActorDesignation}") : null
            }).Where(n => n != null).Select(n => n!).ToList();
            string among = fallen.Count > 0 ? $" Among them, {And(fallen)}." : "";
            return $"{opener} {sides}: {units} lost.{among}";
        }

        string winner = Name(game, first.ActorId), loser = Name(game, first.SubjectId);
        bool humanLost = first.SubjectId == humanId;
        string lost = Count(fights.Select(f => f.SubjectUnit)) + " lost";

        // One fight: the sides are the units themselves when they have names, in the user's own words: "Emperor
        // Alessi's unit designated The Fighting Parrots". Several fights merged into one story name theirs after.
        bool single = fights.Count == 1;
        string winnerSide = single && Named(first.ActorDesignation) ? Designated(winner, first.ActorDesignation) : winner;
        string loserSide = single && Named(first.SubjectDesignation) ? Designated(loser, first.SubjectDesignation) : loser;

        string body = humanLost
            ? $"{opener} {loserSide} has lost {battles} to {winnerSide}. {Capital(lost)}."
            : $"{opener} {winnerSide} has won {battles} against {loserSide}. {Capital(lost)}.";

        if (!single)
        {
            var namedLosses = fights.Where(f => Named(f.SubjectDesignation)).Select(f => f.SubjectDesignation!).Distinct().ToList();
            if (namedLosses.Count > 0)
                body += $" {Capital(Possessive(loser))} losses include the unit{(namedLosses.Count == 1 ? "" : "s")} designated {And(namedLosses)}.";
            // A promoted winner is named in its promotion below
            var namedWinners = fights.Where(f => Named(f.ActorDesignation) && f.Promotion == null).Select(f => f.ActorDesignation!)
                .Distinct().Where(n => !fights.Any(f => f.Promotion != null && f.ActorDesignation == n)).ToList();
            if (namedWinners.Count > 0)
                body += $" {Capital(Possessive(winner))} forces included the unit{(namedWinners.Count == 1 ? "" : "s")} designated {And(namedWinners)}.";
        }

        string promoted = string.Join(" ", fights.Where(f => f.Promotion != null).Select(f =>
            !Named(f.ActorDesignation) ? $"{Capital(Possessive(winner))} {f.ActorUnit.ToLowerInvariant()} has been promoted to {f.Promotion}."
            : single ? $"The unit has been promoted to {f.Promotion}."
            : $"{Capital(Designated(winner, f.ActorDesignation))} has been promoted to {f.Promotion}."));
        if (promoted.Length > 0) body += " " + promoted;
        return body;
    }

    private static bool Named(string? designation) => !string.IsNullOrWhiteSpace(designation);

    /// <summary>"Emperor Alessi's unit designated The Fighting Parrots": how ENN names a unit that has a name.</summary>
    private static string Designated(string power, string? designation) => $"{Possessive(power)} unit designated {designation}";

    // "A", "A and B", "A, B and C"
    private static string And(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];

    /// <summary>"ENN Market Watch: steel 0.62 gold, up 24%. Oil 0.75, steady. Uranium 3.10, down 22%."</summary>
    public static string MarketWatch(NewsEvent item)
    {
        var parts = new List<string>();
        foreach (var (resource, now, before) in item.Prices ?? new List<(ResourceType, double, double)>())
        {
            double change = before > 0 ? (now - before) / before : 0;
            string move = Math.Abs(change) < 0.05 ? "steady" : $"{(change > 0 ? "up" : "down")} {Math.Abs(change):P0}";
            string name = Capital(Market.Name(resource));
            parts.Add(parts.Count == 0 ? $"{name.ToLowerInvariant()} {now:0.00} gold a unit, {move}" : $"{name} {now:0.00}, {move}");
        }
        return "ENN Market Watch: " + string.Join(". ", parts) + ".";
    }

    /// <summary>
    /// "ENN war report, turn 30. Emperor Alessi holds 6 cities and 2 bases; Emperor Napoleon, 4 cities. Emperor Alessi
    /// leads. Since turn 20, Emperor Alessi has gained 1 city; Emperor Napoleon has lost 1 city."
    /// </summary>
    public static string WarReport(Game game, NewsEvent item)
    {
        var standings = (item.Standings ?? new List<(int, int, int, int, int)>()).OrderByDescending(s => s.Cities + s.Bases).ThenByDescending(s => s.Cities).ToList();
        if (standings.Count == 0) return $"ENN war report, turn {item.Turn}. No power remains in the field.";

        string holds = string.Join("; ", standings.Select((s, i) => (i == 0 ? $"{Name(game, s.PlayerId)} holds " : $"{Name(game, s.PlayerId)}, ") + Holdings(s.Cities, s.Bases)));
        int top = standings[0].Cities + standings[0].Bases;
        var leaders = standings.Where(s => s.Cities + s.Bases == top).Select(s => Name(game, s.PlayerId)).ToList();
        // "A, B and C", and with everyone level, just that: a playthrough's turn-30 report named five emperors in a row
        string lead = leaders.Count == 1 ? $"{leaders[0]} leads."
                    : leaders.Count == standings.Count ? $"All {standings.Count} powers are level."
                    : $"{string.Join(", ", leaders.Take(leaders.Count - 1))} and {leaders[^1]} are level at the top.";

        string since = "";
        if (item.Since > 0)
        {
            var changes = new List<string>();
            foreach (var s in standings.Where(s => s.CitiesBefore >= 0))
            {
                int cities = s.Cities - s.CitiesBefore, bases = s.Bases - s.BasesBefore;
                var gained = new List<string>();
                var lost = new List<string>();
                if (cities != 0) (cities > 0 ? gained : lost).Add($"{Math.Abs(cities)} cit{(Math.Abs(cities) == 1 ? "y" : "ies")}");
                if (bases != 0) (bases > 0 ? gained : lost).Add($"{Math.Abs(bases)} base{(Math.Abs(bases) == 1 ? "" : "s")}");
                string change = string.Join(" and ", new[]
                {
                    gained.Count > 0 ? "gained " + string.Join(" and ", gained) : null,
                    lost.Count > 0 ? "lost " + string.Join(" and ", lost) : null
                }.Where(c => c != null));
                if (change.Length > 0) changes.Add($"{Name(game, s.PlayerId)} has {change}");
            }
            since = changes.Count == 0 ? $" No territory has changed hands since turn {item.Since}."
                                       : $" Since turn {item.Since}, {string.Join("; ", changes)}.";
        }
        return $"ENN war report, turn {item.Turn}. {holds}. {lead}{since}";
    }

    // What a technology does, as told to its owner, and as an intelligence report on someone else
    private static string Technology(string name, bool own, string who) => (name, own) switch
    {
        ("High Technology", true) => $"{who} has completed High Technology. Uranium deposits can now be located and mined, and satellites and missiles can be built.",
        ("High Technology", false) => $"{who} has acquired High Technology, and with it access to uranium and the means to reach orbit.",
        ("High Technology 2", true) => $"{who} has completed High Technology 2. Satellite repair missions now last longer, and a failing satellite can be brought down on a chosen target.",
        ("High Technology 2", false) => $"{who} has acquired High Technology 2, which allows a failing satellite to be brought down on a chosen target.",
        ("Roads", _) => $"{who} has completed roads between their cities and bases.",
        ("Highways", _) => $"{who} has upgraded their longer roads to highways.",
        _ => $"{who} has acquired {name}."
    };

    private static string Other(Game game, int humanId, NewsEvent item, Random random)
    {
        string opener = Pick(Openers, random);
        string actor = Name(game, item.ActorId), subject = Name(game, item.SubjectId);
        switch (item.Kind)
        {
            case NewsKind.StructureCaptured:
                // Taking a neutral's city is an occupation, the user's own example: "Germany has occupied Oslo"
                return IsNeutral(game, item.SubjectId)
                    ? $"{opener} {actor} has occupied {item.Place}, until now held by neutral {subject}."
                    : $"{opener} {item.Place} has fallen. {Capital(actor)} has taken it from {subject}.";
            case NewsKind.StructureDestroyed:
                return $"{opener} {item.Place}, held by {subject}, has been destroyed.";
            case NewsKind.PlayerEliminated:
                return $"{opener} {subject} has been defeated. No cities, bases or forces remain under their command.";
            case NewsKind.HydrogenBomb:
            {
                // An open square's place is its coordinates: say so, rather than read them as a name
                string over = item.Place == null ? "the front" : item.Place.StartsWith("(") ? $"open country at {item.Place}" : item.Place;
                return $"ENN SPECIAL REPORT. {Capital(actor)} has detonated a hydrogen bomb over {over}."
                       + (item.SubjectId >= 0 ? $" It was held by {subject}. Every enemy unit at the site was destroyed." : " Every enemy unit at the site was destroyed.");
            }
            case NewsKind.SiegeDeclared:
                return $"{opener} {item.Place} is surrounded. Nothing can get in or out until the siege is broken.";
            case NewsKind.SiegeLifted:
                return $"{opener} the siege of {item.Place} has been lifted. Supplies are reaching the garrison again.";
            case NewsKind.Deficit:
                return $"{opener} {Possessive(subject)} treasury is empty. Troops are going unpaid and production has stopped.";
            case NewsKind.Recovered:
                return $"{opener} {subject} is paying the troops again. Production has resumed.";
            case NewsKind.MarketWatch:
                return MarketWatch(item);
            case NewsKind.AircraftLost:
                return $"{opener} {Possessive(subject)} {item.SubjectUnit?.ToLowerInvariant() ?? "aircraft"} has run out of fuel and crashed. The aircraft and its crew are lost.";
            case NewsKind.RoadsOpened:
                return $"{opener} {subject} has completed roads between every city and base. Land units move faster along them, and vehicles can cross mountains by road.";
            case NewsKind.HighwaysOpened:
                return $"{opener} {Possessive(subject)} longer roads have been upgraded to highways. Movement along them is faster still.";
            case NewsKind.SatelliteDown:
            {
                string satellite = item.SubjectUnit?.ToLowerInvariant() ?? "satellite";
                string toll = item.Casualties == 0 ? "No losses are reported on the ground."
                            : item.Casualties == 1 ? "One unit on the ground was lost."
                            : $"{item.Casualties} units on the ground were lost.";
                if (item.Aboard > 0) toll += item.Aboard == 1 ? " One soldier aboard was lost with it." : $" {item.Aboard} troops aboard were lost with it.";
                return item.Steered
                    ? $"ENN SPECIAL REPORT. {Capital(Possessive(subject))} {satellite} has been deliberately brought down out of orbit {Near(item.Place)}. {toll}"
                    : $"ENN SPECIAL REPORT. {Capital(Possessive(subject))} {satellite} has fallen out of orbit and come down {Near(item.Place)}. {toll}";
            }
            case NewsKind.StationLost:
                return $"ENN SPECIAL REPORT. {Capital(Possessive(subject))} orbital station has been destroyed by {Possessive(actor)} anti-satellite weapon."
                     + (item.Aboard == 0 ? " No troops were aboard." : item.Aboard == 1 ? " One soldier aboard was lost with it." : $" {item.Aboard} troops aboard were lost with it.");
            case NewsKind.OrbitalDrop:
                return $"{opener} {actor} has landed troops from orbit {Near(item.Place)}: "
                     + $"{Count((item.SubjectUnit ?? "army").Split(','))}, brought down by shuttle.";
            case NewsKind.NuclearStrike:
            {
                string where = item.SubjectUnit != null ? $"has struck {item.SubjectUnit}" + (item.SubjectId >= 0 ? $", held by {subject}" : "")
                             : item.Place != null ? $"has come down near {item.Place}" : "has come down in open country";
                string toll = item.Casualties == 0 ? "No units are reported lost."
                            : item.Casualties == 1 ? "One unit was lost in the blast."
                            : $"{item.Casualties} units were lost in the blast.";
                return $"ENN SPECIAL REPORT. A nuclear missile fired by {actor} {where}. {toll}";
            }
            case NewsKind.MissileIntercepted:
                return $"ENN SPECIAL REPORT. A nuclear missile fired by {actor} {(item.Place != null ? $"at {item.Place}" : "into open country")} was shot down in flight by "
                     + $"{Possessive(subject)} {item.SubjectUnit ?? "missile defences"}. Nothing on the ground was hit.";
            case NewsKind.FirstSatellite:
                return $"ENN SPECIAL REPORT. {Capital(subject)} has put the world's first satellite into orbit. For the first time, a power can watch from above.";
            case NewsKind.WarReport:
                return WarReport(game, item);
            case NewsKind.FirstContact:
            {
                bool involved = item.ActorId == humanId || item.SubjectId == humanId;
                if (!involved)
                    return $"{opener} the forces of {actor} and {subject} have met for the first time, {Near(item.Place)}.";
                string other = Name(game, item.ActorId == humanId ? item.SubjectId : item.ActorId);
                return $"{opener} {Possessive(Name(game, humanId))} forces have made first contact with those of {other}, {Near(item.Place)}.";
            }
            case NewsKind.BaseFounded:
                return $"{opener} {Possessive(subject)} engineers have completed a new base {Near(item.Place)}.";
            case NewsKind.BridgeCompleted:
                return $"{opener} {Possessive(subject)} engineers have completed a bridge {Near(item.Place)}.";
            case NewsKind.SupplyCut:
                return $"{opener} an enemy sapper has cut the supply line from {Possessive(subject)} {item.Place}"
                     + (item.Destination != null ? $" to {item.Destination}" : "") + ". Deliveries from the mine have stopped.";
            case NewsKind.SupplyRestored:
                return $"{opener} the supply line from {Possessive(subject)} {item.Place}"
                     + (item.Destination != null ? $" to {item.Destination}" : "") + " is open again. Deliveries have resumed.";
            case NewsKind.CapitalShipLost:
                return $"ENN naval report: {subject} has lost a {item.SubjectUnit?.ToLowerInvariant() ?? "capital ship"}"
                     + (Named(item.SubjectDesignation) ? $", the unit designated {item.SubjectDesignation}" : "")
                     + (Named(item.ActorDesignation) ? $", sunk by {Designated(actor, item.ActorDesignation)}."
                                                     : $", sunk by {Possessive(actor)} {item.ActorUnit?.ToLowerInvariant() ?? "forces"}.");
            case NewsKind.TechnologyGained:
                return item.SubjectId == humanId
                    ? $"{opener} {Technology(item.Technology ?? "a new technology", true, subject)}"
                    : $"Intelligence reports reaching ENN say {Technology(item.Technology ?? "a new technology", false, subject)}";
            case NewsKind.LossesMilestone:
                return $"ENN casualty report: {subject} has now lost {item.Casualties} units in battle since the war began.";
            case NewsKind.KillsMilestone:
                return $"ENN casualty report: {Possessive(subject)} forces have now destroyed {item.Casualties} enemy units in battle.";
            case NewsKind.WarDeclared:
                // A neutral never attacks, so "may now attack each other" would be untrue of a war on one
                return IsNeutral(game, item.SubjectId)
                    ? $"{opener} {actor} has declared war on neutral {subject}. {subject} will defend itself, but a neutral country does not strike back."
                    : $"{opener} {actor} has declared war on {subject}. Their forces may now attack each other.";
            case NewsKind.PactSigned:
                return $"{opener} {actor} and {subject} have signed a pact. Their forces will not attack each other, and they will share what they see.";
            case NewsKind.Betrayal:
                return $"ENN SPECIAL REPORT. {Capital(actor)} has broken the pact with {subject} and turned against a former ally.";
            default:
                return null;
        }
    }
}
