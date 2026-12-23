using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace EmpireGame
{
    /// <summary>
    /// Developer aid: plays whole games from the first turn to the last without the window
    /// and audits the state of the game after every player's turn, to find inconsistencies
    /// a single rule check does not: a unit in two places, a structure two players both
    /// list, an aircraft flying on no fuel, a message with a hole in it.
    ///
    ///   Empire.exe --playthrough &lt;folder&gt;
    ///
    /// The human seat is played here by the same decision code the computer players use,
    /// with a few things only a human can do added on top (buying and dropping a hydrogen
    /// bomb). Everything goes through the engine, so this exercises the rules, the upkeep,
    /// the news and the engine's messages for a human player. It does NOT exercise the
    /// window: clicks, the panels, the combat dialog, and the move, attack and capture code
    /// that lives in MainWindow are not run.
    ///
    /// Each anomaly is reported once, with the turn it was first seen and how often it
    /// recurred. An anomaly is a question, not a verdict: read the code before believing it.
    /// </summary>
    public static class Playthrough
    {
        private sealed class Finding
        {
            public string Text;
            public int FirstRound, Count;
            public string Example;
        }

        private sealed class GameLog
        {
            public readonly StringBuilder Text = new StringBuilder();
            public readonly Dictionary<string, Finding> Findings = new Dictionary<string, Finding>();
            public readonly List<string> Messages = new List<string>();
            /// <summary>A scenario game's history, by country: wars, pacts and betrayals, and places changing hands.</summary>
            public readonly List<string> Chronicle = new List<string>();
            public readonly Dictionary<string, int> Tally = new Dictionary<string, int>();
            public readonly Dictionary<Unit, (TilePosition At, string When)> LastSeen = new Dictionary<Unit, (TilePosition, string)>();
            // Each neutral's life (its cities' and units') and whether every power felt 50 or more towards it, as of the
            // last round: harm done to one nobody was hostile to is the AI breaking the feelings rule
            public readonly Dictionary<Player, (int Life, bool Safe)> NeutralLastRound = new Dictionary<Player, (int, bool)>();
            public int Round;

            public void Count(string what, int by = 1) => Tally[what] = (Tally.TryGetValue(what, out int n) ? n : 0) + by;

            public void Flag(string kind, string detail)
            {
                if (!Findings.TryGetValue(kind, out Finding finding))
                    Findings[kind] = finding = new Finding { Text = kind, FirstRound = Round, Example = detail };
                finding.Count++;
            }
        }

        public static void Run(string folder)
        {
            Directory.CreateDirectory(folder);
            var summary = new StringBuilder();
            // Games 6 and 7 repeat the first two with upkeep switched off, to tell what
            // upkeep changed about how a game goes from what was already so. Game 8 is the
            // first again with neutral countries added (AddSampleNeutrals): random games have
            // none, so this is the one place a whole game is played with them. Game 9 is the
            // shipped Example.scene (the plan's Part 3), every power played by the computer:
            // the one whole game on a map that is not square, with fixed holdings, units kept
            // in cities from the start, granted upgrades and kept city names. Game 10 is the shipped
            // WWII Europe scenario (Part 4) for 200 rounds: the largest map and the most units any game
            // here has, sixteen neutrals, and a pact set to wear out, so it also says who went to war
            // with whom, which places changed hands and how long a round takes.
            var cases = new (MapType Map, int Size, int Opponents, int Seed, Difficulty Level, bool NoUpkeep, int Neutrals, string? Scenario)[]
            {
                (MapType.Continents, 50, 3, 1001, Difficulty.Normal, false, 0, null),
                (MapType.Pangea, 50, 3, 1002, Difficulty.Normal, false, 0, null),
                (MapType.Islands, 50, 2, 1003, Difficulty.Hard, false, 0, null),
                (MapType.Archipelago, 50, 2, 1004, Difficulty.Normal, false, 0, null),
                (MapType.PeninsulaAndIslands, 75, 4, 1005, Difficulty.Easy, false, 0, null),
                (MapType.Continents, 50, 3, 1001, Difficulty.Normal, true, 0, null),
                (MapType.Pangea, 50, 3, 1002, Difficulty.Normal, true, 0, null),
                (MapType.Continents, 50, 3, 1001, Difficulty.Normal, false, 4, null),
                (MapType.Continents, 0, 0, 1009, Difficulty.Normal, false, 0, "Example.scene"),
                (MapType.Continents, 0, 0, 1010, Difficulty.Normal, false, 0, ScenarioFile.WwiiEurope),
            };

            int number = 0;
            foreach (var one in cases)
            {
                number++;
                var settings = new GameSettings
                {
                    CommanderName = "Hannibal", MapType = one.Map, MapSize = one.Size, NumberOfOpponents = one.Opponents,
                    Seed = one.Seed, Difficulty = one.Level, InitialTileSize = 16,
                    ScenarioPath = one.Scenario == null ? null : Path.Combine(ScenarioFile.Folder, one.Scenario)
                };
                Upkeep.Suspended = one.NoUpkeep;
                GameLog log;
                try { log = Play(settings, one.Scenario == ScenarioFile.WwiiEurope ? 200 : 400, one.Neutrals); }
                finally { Upkeep.Suspended = false; }
                string kind = one.Scenario == null ? one.Map.ToString() : "Scenario";
                File.WriteAllText(Path.Combine(folder, $"game{number}_{kind}.txt"), log.Text.ToString());
                File.WriteAllLines(Path.Combine(folder, $"game{number}_{kind}_messages.txt"), log.Messages);

                summary.AppendLine(one.Scenario != null
                    ? $"GAME {number}: scenario {one.Scenario}, {settings.NumberOfOpponents + 1} powers all played by the computer, {one.Level}, seed {one.Seed}"
                    : $"GAME {number}: {one.Map} {one.Size}x{one.Size}, {one.Opponents} opponents, {one.Level}, seed {one.Seed}{(one.NoUpkeep ? "  ** UPKEEP OFF **" : "")}"
                      + (one.Neutrals > 0 ? $"  ** {one.Neutrals} NEUTRALS **" : ""));
                summary.AppendLine("  " + string.Join("  ", log.Tally.OrderBy(t => t.Key).Select(t => $"{t.Key}: {t.Value}")));
                summary.AppendLine(log.Text.ToString().Split('\n').LastOrDefault(l => l.StartsWith("RESULT")) ?? "RESULT: (none)");
                foreach (string line in log.Chronicle) summary.AppendLine("  " + line);
                if (log.Findings.Count == 0) summary.AppendLine("  no anomalies");
                foreach (Finding finding in log.Findings.Values.OrderBy(f => f.FirstRound))
                    summary.AppendLine($"  [{finding.Count,5}x, first round {finding.FirstRound,3}] {finding.Text}\n           e.g. {finding.Example}");
                summary.AppendLine();
            }
            File.WriteAllText(Path.Combine(folder, "playthrough.txt"), summary.ToString());
        }

        private static GameLog Play(GameSettings settings, int mostRounds, int neutrals = 0)
        {
            var log = new GameLog();
            Game game = new MainWindow(settings).PreviewGame;
            if (neutrals > 0) AddSampleNeutrals(game, neutrals, log);
            var neutralStart = game.Players.Where(p => p.IsNeutral).SelectMany(p => p.Units).ToDictionary(u => u, u => u.Position);
            Player human = game.Players[0];
            human.Personality ??= new AIPersonality(settings.CommanderName, AIPlaystyle.Balanced);
            var brain = new AIController(game);
            var random = new Random(settings.Seed);

            log.Text.AppendLine((settings.ScenarioPath != null ? $"Scenario {Path.GetFileName(settings.ScenarioPath)}, {game.Map.Width}x{game.Map.Height}"
                                                                : $"{settings.MapType} {settings.MapSize}x{settings.MapSize}") + $", seed {settings.Seed}. Players: " +
                                string.Join(", ", game.Players.Select(p => $"{NewsDesk.Name(game, p.PlayerId)}{(p.Country.Length > 0 ? $" of {p.Country}" : "")}{(p.IsAI ? "" : " (the human seat)")}")));
            log.Messages.Add(NewsDesk.Welcome(settings.CommanderName, human.Title));
            Audit(game, log, "at the start");
            // A scenario's cities keep their names when taken (Game.KeepCityNames): who held each at the start, and its
            // name, to flag a renaming and count the changes of hands
            var scenarioPlaces = game.KeepCityNames
                ? game.Players.SelectMany(p => p.Structures).Where(s => s is City || s is Base).ToDictionary(s => s, s => (Name: s.GetName(), Owner: s.OwnerId))
                : null;
            var holder = scenarioPlaces?.ToDictionary(pair => pair.Key, pair => pair.Value.Owner);
            if (scenarioPlaces != null)
                foreach (Player p in game.Players.Where(p => !p.IsNeutral)) log.Text.AppendLine(Books(game, p));
            var thinking = new System.Diagnostics.Stopwatch();
            double slowest = 0;
            int slowestRound = 0;

            string result = null;
            try
            {
                for (log.Round = 1; log.Round <= mostRounds && result == null; log.Round++)
                {
                    // One full round: every seat in turn. NextTurn runs the round's mechanics
                    // when it wraps back to the first seat. A neutral has no seat: NextTurn steps
                    // over it, so counting it would play part of the next round as well.
                    int seats = game.Players.Count(p => !p.IsNeutral);
                    double before = thinking.Elapsed.TotalMilliseconds;
                    for (int seat = 0; seat < seats; seat++)
                    {
                        Player player = game.CurrentPlayer;
                        if (player.IsNeutral) log.Flag("A neutral country was given a turn", player.Name);
                        bool alive = player.Structures.Count > 0 || player.Units.Count > 0;
                        if (alive)
                        {
                            if (!player.IsAI) HumanOnly(game, player, log, random);
                            thinking.Start();
                            brain.ExecuteAITurn(player);
                            thinking.Stop();
                            if (!player.IsAI) RunOrders(game, log);
                        }
                        Drain(game, log, player);
                        Audit(game, log, $"after {player.Name}'s turn");
                        // After every turn, not every round: a place can fall and be retaken within one
                        if (holder != null) ChronicleCaptures(game, log, holder);
                        thinking.Start();
                        game.NextTurn();
                        thinking.Stop();
                    }
                    double took = thinking.Elapsed.TotalMilliseconds - before;   // the turns themselves, not this audit
                    if (took > slowest) (slowest, slowestRound) = (took, log.Round);
                    Drain(game, log, human);
                    Audit(game, log, "after the round's mechanics");

                    if (log.Round % 10 == 0) log.Text.AppendLine(Standing(game, log.Round));

                    AuditNeutrals(game, log, neutralStart);
                    if (scenarioPlaces != null)
                        foreach (var (place, was) in scenarioPlaces)
                            if (place.GetName() != was.Name) log.Flag("A scenario city or base was renamed", $"round {log.Round}: {was.Name} is now {place.GetName()}");
                    // A neutral city left standing does not keep a won war going
                    var standing = game.Players.Where(p => !p.IsNeutral && p.Structures.Any(s => s is City || s is Base)).ToList();
                    if (standing.Count <= 1)
                        result = $"RESULT: over in round {log.Round}. " + (standing.Count == 1 ? $"{standing[0].Name} holds the last cities." : "Nobody holds a city.");
                    else if (Relations.OnlyAlliesRemain(game))   // the window ends the game here too (CheckForGameOver)
                    {
                        result = $"RESULT: over in round {log.Round}. Only allies remain: {string.Join(", ", standing.Select(p => p.Name))}.";
                        log.Count("games ended with only allies left");
                    }
                    else if (game.TurnLimitReached)   // a scenario's last round: the window ends the game here too
                        result = $"RESULT: the turn limit ({game.TurnLimit}) passed after round {log.Round}. Most cities and bases: "
                                 + string.Join(", ", game.TurnLimitLeaders().Select(p => p.Name)) + ".";
                }
            }
            catch (Exception ex)
            {
                log.Flag("EXCEPTION: " + ex.GetType().Name + ": " + ex.Message, ex.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains(".cs:"))?.Trim() ?? "(no source line)");
                log.Text.AppendLine(ex.ToString());
                result = $"RESULT: stopped by an exception in round {log.Round}.";
            }

            log.Text.AppendLine(Standing(game, Math.Min(log.Round, mostRounds)));
            log.Text.AppendLine("feelings at the end (row towards column): " + Feelings(game));
            int alliances = 0;
            for (int i = 0; i < game.Players.Count; i++)
                for (int j = i + 1; j < game.Players.Count; j++)
                    if (!game.Players[i].HasBeenEliminated && !game.Players[j].HasBeenEliminated && Relations.Allied(game.Players[i], game.Players[j])) alliances++;
            if (alliances > 0) log.Count("alliances standing at the end", alliances);
            // Missile Defence is bought by the shared civic code, which nothing here sees: count it where it stands
            int shielded = game.Players.Sum(p => p.Structures.Count(s => s.HasMissileDefence));
            if (shielded > 0) log.Count("structures with Missile Defence at the end", shielded);
            if (scenarioPlaces != null)
            {
                int played = Math.Min(log.Round, mostRounds);
                string time = $"time: {thinking.Elapsed.TotalMilliseconds / Math.Max(1, played):0} ms a round for every power's turn, the slowest {slowest:0} ms in round {slowestRound}";
                log.Text.AppendLine(time);
                log.Chronicle.Add(time);
                log.Count("scenario cities and bases in other hands at the end", scenarioPlaces.Count(pair => pair.Key.OwnerId != pair.Value.Owner));
            }
            log.Text.AppendLine(result ?? $"RESULT: not over after {mostRounds} rounds. " + Standing(game, mostRounds));
            return log;
        }

        // A power's books on the first round of a scenario: what it earns and what its army costs, so an author can see an
        // order of battle its cities cannot keep
        private static string Books(Game game, Player player)
        {
            Upkeep.Report bill = Upkeep.Assess(player);
            var income = player.GetResourceIncome(game.Map);
            double Of(ResourceType type) => income.TryGetValue(type, out double amount) ? amount : 0;
            return $"{player.Country} at the start: {player.Units.Count} units; gold +{Of(ResourceType.Gold):0.#} -{bill.Gold:0.#} (has {player.Gold}), "
                 + $"oil +{Of(ResourceType.Oil):0.#} -{bill.Oil:0.#} (has {player.Oil}), steel +{Of(ResourceType.Steel):0.#}, "
                 + $"mines not connected: {player.Structures.OfType<Mine>().Count(m => !m.IsConnected)}";
        }

        // Which of a scenario's cities and bases have changed hands since the last turn
        private static void ChronicleCaptures(Game game, GameLog log, Dictionary<Structure, int> holder)
        {
            string Country(int id) => game.Players.FirstOrDefault(p => p.PlayerId == id)?.Country is { Length: > 0 } country ? country : game.Players.FirstOrDefault(p => p.PlayerId == id)?.Name ?? "nobody";
            foreach (Structure place in holder.Keys.ToList())
            {
                int was = holder[place];
                if (place.OwnerId == was) continue;
                bool neutral = game.IsNeutralOwner(was);
                log.Chronicle.Add($"round {log.Round,3}: {Country(place.OwnerId)} takes {place.GetName()} from {(neutral ? "neutral " : "")}{Country(was)}");
                if (neutral) log.Count("neutral places taken, by anyone");
                holder[place] = place.OwnerId;
            }
        }

        // Every directed feeling, "Hannibal: 34/12/-" style rows, so a game's diplomacy can be read after it
        private static string Feelings(Game game) =>
            string.Join(" | ", game.Players.Select(a => $"{a.Name}: " + string.Join("/", game.Players.Select(b => a == b ? "-" : Relations.Feeling(a, b).ToString()))));

        private static string Standing(Game game, int round) =>
            $"round {round,3}: " + string.Join(" | ", game.Players.Select(p =>
                $"{p.Name}: {p.Structures.Count(s => s is City)}c {p.Structures.Count(s => s is Base)}b {p.Structures.Count(s => s is Mine)}m, " +
                $"{p.Units.Count}u, gold {p.Gold} steel {p.Steel} oil {p.Oil}{(p.HasMarket ? " M" : "")}{(p.HasHighways ? " RH" : p.HasRoads ? " R" : "")}{(p.InDeficit ? " DEFICIT" : "")}{(p.HasBeenEliminated ? " (out)" : "")}"))
            + " || market: " + string.Join(", ", Market.Traded.Select(r => $"{Market.Name(r)} {game.MarketStock(r)} @ {Market.SellPrice(game, r):0.00}"));

        // ───────────────────────── neutral countries ─────────────────────────

        private static readonly string[] NeutralNames = { "Helvetia", "Lusitania", "Batavia", "Nordmark", "Dalmatia", "Thule" };

        // Game 8's neutral countries, until Part 3's scenarios make real ones: each a city with two armies on free land
        // at least 6 squares from every other city and base (so no start is crowded), the squares taken in a fixed order
        // so a seed gives the same placing. Every power's feeling towards the first half is lowered to 30, making them
        // targets; the rest keep the default 50 and must be left alone for the whole game.
        private static void AddSampleNeutrals(Game game, int count, GameLog log)
        {
            var land = new[] { TerrainType.Land, TerrainType.Plains, TerrainType.Forest, TerrainType.Hills };
            var taken = game.Players.SelectMany(p => p.Structures).Where(s => s is City || s is Base).Select(s => s.Position).ToList();
            int Gap(TilePosition at) => taken.Count == 0 ? int.MaxValue : taken.Min(t => Math.Max(Math.Abs(t.X - at.X), Math.Abs(t.Y - at.Y)));
            var powers = game.Players.Where(p => !p.IsNeutral).ToList();
            for (int i = 0; i < count; i++)
            {
                // The nearest free square to the existing cities that keeps the gap: a neutral beside the war, not lost
                // in a corner nobody reaches
                TilePosition? spot = null;
                int best = int.MaxValue;
                for (int y = 1; y < game.Map.Height - 1; y++)
                    for (int x = 1; x < game.Map.Width - 1; x++)
                    {
                        var at = new TilePosition(x, y);
                        Tile tile = game.Map.GetTile(at);
                        if (Array.IndexOf(land, tile.Terrain) < 0 || tile.Structure != null || tile.Units.Count > 0) continue;
                        int gap = Gap(at);
                        if (gap >= 6 && gap < best) { best = gap; spot = at; }
                    }
                if (spot == null) break;
                Player neutral = game.AddNeutral(NeutralNames[i % NeutralNames.Length]);
                game.AddNeutralCity(neutral, spot.Value, neutral.Name + " City", armies: 2);
                taken.Add(spot.Value);
                bool target = i < (count + 1) / 2;
                if (target)
                    foreach (Player power in powers) power.Feelings[neutral.PlayerId] = 30;
                log.Text.AppendLine($"Neutral {neutral.Name}: a city at ({spot.Value.X},{spot.Value.Y}) with 2 armies; "
                                    + (target ? "every power feels 30 towards it (a target)." : "feelings left at the default 50 (to be left alone)."));
            }
        }

        // What a neutral must never do: take a turn (checked in the seat loop), move, attack, earn, build or be marked out;
        // and what must never be done to one: harm while every power felt 50 or more towards it.
        private static void AuditNeutrals(Game game, GameLog log, Dictionary<Unit, TilePosition> start)
        {
            void Flag(string kind, string detail) => log.Flag(kind, $"round {log.Round}: {detail}");
            foreach (Player neutral in game.Players.Where(p => p.IsNeutral))
            {
                foreach (Unit unit in neutral.Units)
                {
                    if (!start.TryGetValue(unit, out TilePosition was)) Flag("A neutral country has a unit it did not start with", $"{neutral.Name}'s {unit.GetName()}");
                    else if (!was.Equals(unit.Position)) Flag("A neutral country's unit moved", $"{neutral.Name}'s {unit.GetName()} from ({was.X},{was.Y}) to {Where(unit)}");
                }
                foreach (ResourceType resource in ResourceRegistry.Currencies)
                    if (neutral.GetResource(resource) != 0) Flag("A neutral country earned or was given resources", $"{neutral.Name}: {resource} {neutral.GetResource(resource)}");
                if (neutral.HasBeenEliminated) Flag("A neutral country was marked eliminated", neutral.Name);

                int life = neutral.Structures.Sum(s => s.Life) + neutral.Units.Sum(u => u.Life);
                bool safe = game.Players.Where(p => !p.IsNeutral && !p.HasBeenEliminated).All(p => Relations.IsFriendly(p, neutral));
                if (log.NeutralLastRound.TryGetValue(neutral, out var last) && last.Safe && life < last.Life)
                    Flag("A neutral country every power felt 50 or more towards was harmed", $"{neutral.Name}: life {last.Life} to {life}");
                log.NeutralLastRound[neutral] = (life, safe);
            }
        }

        // ───────────────────────── the human seat ─────────────────────────

        // What only a human does in the window: the hydrogen bomb. Bought when it can be,
        // and dropped by a bomber that can reach an enemy city or base this turn.
        private static void HumanOnly(Game game, Player human, GameLog log, Random random)
        {
            foreach (Structure maker in human.Structures.Where(s => s is City || s is Base).ToList())
                if (CivicUpgrades.BuyHydrogenBomb(human, maker))
                    log.Messages.Add($"[round {log.Round}] (human) bought a hydrogen bomb at {maker.GetName()}");

            if (human.HydrogenBombs <= 0) return;
            foreach (Bomber bomber in human.Units.OfType<Bomber>().Where(b => b.Position.X >= 0 && b.MovementPoints >= b.MaxMovementPoints).ToList())
            {
                // A foe's only, as the AI's own choices are (Relations): the human seat plays by the AI's rules
                Structure? target = game.Players.Where(p => p != human && Relations.Hostility(human, p) > 0).SelectMany(p => p.Structures.Where(s => s is City || s is Base))
                    .Where(s => Math.Max(Math.Abs(s.Position.X - bomber.Position.X), Math.Abs(s.Position.Y - bomber.Position.Y)) <= bomber.MaxMovementPoints)
                    .OrderByDescending(s => s.Life).FirstOrDefault();
                if (target == null) continue;

                human.HydrogenBombs--;
                bomber.CurrentOrders.Type = OrderType.BombingRun;
                game.AddAutomaticOrder(new AutomaticOrder(bomber, target.Position, AutomaticOrderType.BombingRun) { HydrogenBomb = true });
                log.Messages.Add($"[round {log.Round}] (human) hydrogen bomb run on {target.GetName()} ({target.Life}/{target.MaxLife})");
                RunOrders(game, log);
                return;
            }
        }

        // The automatic orders, as the window runs them at the start of the human's turn
        private static void RunOrders(Game game, GameLog log)
        {
            var orders = game.AutomaticOrdersQueue.ToList();
            game.AutomaticOrdersQueue.Clear();
            foreach (AutomaticOrder order in orders)
            {
                var (again, spotted) = game.ProcessAutomaticOrder(order, null, null).GetAwaiter().GetResult();
                if (again && !spotted) game.AutomaticOrdersQueue.Enqueue(order);
            }
        }

        // What the window drains: engine messages, the news, the replays and the naming queues
        private static void Drain(Game game, GameLog log, Player player)
        {
            while (game.ProductionMessages.Count > 0)
            {
                string message = game.ProductionMessages.Dequeue();
                log.Messages.Add($"[round {log.Round}] {message}");
                CheckText(message, log, "engine message");
            }
            // Promotions, named as the window would: the human seat takes the dialog's suggestion (or keeps its name),
            // the computer powers' units were named by the engine. The name goes into the fight's report before ENN
            // reads it, as NamePromotedUnits does.
            foreach (UnitPromotion promotion in game.Promotions)
            {
                Unit unit = promotion.Unit;
                Player? owner = game.Players.FirstOrDefault(p => p.PlayerId == unit.OwnerId);
                log.Count($"promotions to {promotion.Rank}");
                // Passed over, as the window does: a promotion taken back, or a unit lost before it could be named
                if (owner == null || unit.RankName != promotion.Rank || unit.Life <= 0 || !owner.Units.Contains(unit)) continue;
                if (!owner.IsAI && string.IsNullOrWhiteSpace(unit.Designation))
                {
                    unit.Designation = EmpireGame.Services.UnitNames.Suggest(owner, unit);
                    log.Count("human seat units named");
                }
                if (string.IsNullOrWhiteSpace(unit.Designation))
                    log.Flag("a promoted unit has no name", $"{owner.Name}'s {unit.GetName()}, {promotion.Rank}");
                if (promotion.News != null) promotion.News.ActorDesignation = unit.Designation;
            }
            game.Promotions.Clear();
            game.GatherNews(0);
            // Counted from what the human is told, by kind, before Compose empties the queue: not from a headline's
            // wording, which is ENN's to change and was all rewritten once already
            var told = game.News.Where(e => NewsDesk.Reportable(e, 0)).ToList();
            log.Count("cities/bases captured", told.Count(e => e.Kind == NewsKind.StructureCaptured));
            log.Count("cities/bases destroyed", told.Count(e => e.Kind == NewsKind.StructureDestroyed));
            log.Count("powers eliminated", told.Count(e => e.Kind == NewsKind.PlayerEliminated));
            log.Count("human deficits", told.Count(e => e.Kind == NewsKind.Deficit));
            // Neutral countries (game 8): their cities taken, and wars declared on them. Counted only when there are
            // any, so the games without neutrals keep their summary lines as they were
            int occupied = told.Count(e => e.Kind == NewsKind.StructureCaptured && game.IsNeutralOwner(e.SubjectId));
            if (occupied > 0) log.Count("neutral cities occupied", occupied);
            int neutralWars = game.News.Count(e => e.Kind == NewsKind.WarDeclared && game.IsNeutralOwner(e.SubjectId));
            if (neutralWars > 0) log.Count("wars declared on neutrals", neutralWars);
            // A war on a neutral every power felt 50 or more towards at the last round's audit: something struck it (a
            // missed strike, a blast's edge) that the life-based audit below cannot see
            foreach (NewsEvent e in game.News.Where(e => e.Kind == NewsKind.WarDeclared && game.IsNeutralOwner(e.SubjectId)))
                if (game.Players.FirstOrDefault(p => p.PlayerId == e.SubjectId) is Player struck
                    && log.NeutralLastRound.TryGetValue(struck, out var last) && last.Safe)
                    log.Flag("War was declared on a neutral country every power felt 50 or more towards",
                             $"round {log.Round}: {game.Players.FirstOrDefault(p => p.PlayerId == e.ActorId)?.Name} on {struck.Name}");
            // Compose tells each pair of sides' battles with a winner as one headline
            log.Count("human battle headlines", told.Where(e => e.Kind == NewsKind.Battle && e.ActorId >= 0).Select(e => (e.ActorId, e.SubjectId)).Distinct().Count());
            foreach (NewsEvent e in told.Where(e => e.Kind >= NewsKind.WarReport)) log.Count($"ENN {e.Kind}");
            // Feelings crossing 50, between any powers (an AI-only game has nobody whose fog of war should hide them)
            log.Count("wars declared", game.News.Count(e => e.Kind == NewsKind.WarDeclared));
            log.Count("pacts signed", game.News.Count(e => e.Kind == NewsKind.PactSigned));
            log.Count("betrayals", game.News.Count(e => e.Kind == NewsKind.Betrayal));
            if (game.KeepCityNames)
                foreach (NewsEvent e in game.News.Where(e => e.Kind is NewsKind.WarDeclared or NewsKind.PactSigned or NewsKind.Betrayal or NewsKind.PlayerEliminated))
                {
                    string Side(int id) => game.Players.FirstOrDefault(p => p.PlayerId == id) is not Player p ? "nobody" : p.Country.Length > 0 ? p.Country : p.Name;
                    log.Chronicle.Add($"round {log.Round,3}: " + e.Kind switch
                    {
                        NewsKind.WarDeclared => $"{Side(e.ActorId)} declares war on {Side(e.SubjectId)}",
                        NewsKind.PactSigned => $"{Side(e.ActorId)} and {Side(e.SubjectId)} sign a pact",
                        NewsKind.Betrayal => $"{Side(e.ActorId)} breaks its pact with {Side(e.SubjectId)}",
                        _ => $"{Side(e.SubjectId)} is out of the war"
                    });
                }
            foreach (NewsEvent e in game.News.Where(e => e.Kind is NewsKind.WarDeclared or NewsKind.PactSigned or NewsKind.Betrayal))
                log.Messages.Add($"[round {log.Round}] (feelings) {e.Kind}: {game.Players.FirstOrDefault(p => p.PlayerId == e.ActorId)?.Name} / "
                                 + $"{game.Players.FirstOrDefault(p => p.PlayerId == e.SubjectId)?.Name}");
            List<NewsStory> stories = NewsDesk.Compose(game, 0);
            if (told.Count == 0 && stories.Count == 1)
                log.Count(stories[0].Remark != null ? "ENN quiet turn: a commentator" : "ENN quiet turn: a report from the numbers");
            foreach (NewsStory story in stories)
            {
                string headline = story.ToString();
                log.Messages.Add($"[round {log.Round}] ENN> {headline}");
                CheckText(headline, log, "headline");
                // What the ENN television would show: every story has someone to say it, and nobody says nothing
                List<NewsSegment> segments = story.Segments();
                if (segments.Count == 0 || segments.Any(g => string.IsNullOrWhiteSpace(g.Text)))
                    log.Flag("An ENN story with an empty television segment", headline);
                if (segments.Any(g => g.Speaker == NewsSpeaker.Sagen) && segments.Any(g => g.Speaker == NewsSpeaker.Curie)) log.Count("ENN television two-shots");
                if (story.Special) log.Count("ENN television special reports");
            }
            game.PendingCombatReplays.Clear();
            game.PendingASATKills.Clear();

            // Satellites: what the window would show. A human repair mission goes where the window sends it when
            // the player closes the question without choosing: the satellite with the least time left.
            while (game.Launches.Count > 0)
            {
                Unit up = game.Launches.Dequeue().Satellite;
                log.Count("satellites launched");
                if (up is OrbitalStation) log.Count("stations launched");
                if (up is MissileDefenceSatellite) log.Count("missile defence satellites launched");
                if (up is CommsSatellite) log.Count("comms satellites launched");
            }
            // Counted by the round's supply-line pass: a line a disrupting sapper would have cut, once for each round
            if (game.LinesKeptOpenByComms > 0) log.Count("supply line-rounds kept open by a comms satellite", game.LinesKeptOpenByComms);
            game.LinesKeptOpenByComms = 0;
            while (game.ShuttleLaunches.Count > 0) { game.ShuttleLaunches.Dequeue(); log.Count("shuttles launched"); }
            while (game.ShuttleDrops.Count > 0) { game.ShuttleDrops.Dequeue(); log.Count("shuttle drops"); }
            while (game.RepairLaunches.Count > 0)
            {
                var (_, owner) = game.RepairLaunches.Dequeue();
                Satellite? neediest = game.SatellitesInOrbit(owner).OrderBy(s => s.TurnsToLive).FirstOrDefault();
                if (neediest != null) { game.RepairSatellite(neediest, owner); log.Count("human satellite repairs"); }
            }
            while (game.Crashes.Count > 0)
                log.Count(game.Crashes.Dequeue().Steered ? "satellites steered down" : "satellites fallen");
            while (game.MissileStrikes.Count > 0)
            {
                Game.MissileStrike strike = game.MissileStrikes.Dequeue();
                log.Count("ICBMs fired");
                if (strike.Intercepted) log.Count("ICBMs intercepted");
                else if (strike.StructureStruck != null) log.Count("ICBMs on a city, base or mine");
            }
            game.CompletedBases.Clear();
            game.CompletedBridges.Clear();

            // A satellite that holds station waits off the map for its owner to station it. The AI stations its own
            // (AIController.HandleSatellites); this stands in for the player's click.
            foreach (Player owner in game.Players.Where(p => !p.IsAI))
                foreach (Satellite waiting in owner.Units.OfType<Satellite>().Where(s => s.HoldsStation && s.Position.X < 0 && s.Life > 0).ToList())
                {
                    Structure near = owner.Structures.FirstOrDefault();
                    if (near == null) continue;
                    waiting.Position = near.Position;
                    game.Map.GetTile(near.Position).Units.Add(waiting);
                }
        }

        private static void CheckText(string text, GameLog log, string what)
        {
            if (string.IsNullOrWhiteSpace(text)) { log.Flag($"An empty {what}", "(empty)"); return; }
            foreach (string bad in new[] { "{", "}", "(-1,-1)", "(-1, -1)", "System.", "null", "NaN", "  " })
                if (text.Contains(bad))
                    log.Flag($"A {what} containing \"{bad}\"", text);
            if (text.Contains("an unknown power")) log.Flag($"A {what} about \"an unknown power\"", text);
            if (text.Contains("City (")) log.Flag($"A {what} naming a city by its coordinates, not a name", text);
        }

        // ───────────────────────── the audit ─────────────────────────

        private static string Where(Unit unit) => unit.Position.X < 0 ? "off the map" : $"({unit.Position.X},{unit.Position.Y})";

        private static void Audit(Game game, GameLog log, string when)
        {
            void Flag(string kind, string detail) => log.Flag(kind, $"round {log.Round}, {when}: {detail}");

            var unitIds = new HashSet<int>();
            var structureIds = new HashSet<int>();
            var seenUnits = new HashSet<Unit>();
            var missionUnits = new HashSet<Unit>(game.AutomaticOrdersQueue.SelectMany(o => o.Escorts.Concat(new[] { o.TankerUnit })).Where(u => u != null));

            // Structures
            foreach (Player player in game.Players)
                foreach (Structure s in player.Structures)
                {
                    string name = $"{player.Name}'s {s.GetType().Name} {s.GetName()}";
                    if (!structureIds.Add(s.StructureId)) Flag("Two structures share an id, or one is in two players' lists", name);
                    if (s.OwnerId != player.PlayerId) Flag("A structure is listed by a player who is not its owner", name);
                    // A city or base at 0 life is not gone: it has been beaten down and stands
                    // open until someone walks in and takes it. A mine at 0 is destroyed, and
                    // should have been removed the moment it was.
                    if (s.Life <= 0 && s is Mine) Flag("A destroyed mine is still on the map and in its owner's list", name);
                    if (s.Life > s.MaxLife) Flag("A structure has more life than its maximum", $"{name} {s.Life}/{s.MaxLife}");
                    Tile tile = game.Map.GetTile(s.Position);
                    if (tile == null || !ReferenceEquals(tile.Structure, s)) Flag("A structure is not on the tile it says it is on", name);
                    else if (tile.OwnerId != s.OwnerId && !(s is Mine)) Flag("A city or base stands on a tile owned by someone else", $"{name}, tile owner {tile.OwnerId}");
                    if (s.Population < 1) Flag("A structure's populace is below 1", $"{name}: {s.Population}");

                    if (s is City city)
                    {
                        if (city.Airport.Count > City.MAX_AIRPORT_CAPACITY) Flag("An airport holds more than its capacity", $"{name}: {city.Airport.Count}");
                        if (city.Barracks.Count > City.MAX_BARRACKS_CAPACITY) Flag("A barracks holds more than its capacity", $"{name}: {city.Barracks.Count}");
                        Stored(city.Airport.Cast<Unit>().Concat(city.MotorPool).Concat(city.Barracks), s, player, name);
                        foreach (AirUnit parked in city.Airport)
                            if (parked.HomeBaseId != s.StructureId) Flag("An aircraft in a hangar does not record that hangar", $"{parked.GetName()} in {name}, HomeBaseId {parked.HomeBaseId}");
                    }
                    else if (s is Base fort)
                    {
                        if (fort.Airport.Count > Base.MAX_AIRPORT_CAPACITY) Flag("An airport holds more than its capacity", $"{name}: {fort.Airport.Count}");
                        if (fort.Barracks.Count > Base.MAX_BARRACKS_CAPACITY) Flag("A barracks holds more than its capacity", $"{name}: {fort.Barracks.Count}");
                        if (fort.Shipyard.Count > Base.MAX_SHIPYARD_CAPACITY) Flag("A shipyard holds more than its capacity", $"{name}: {fort.Shipyard.Count}");
                        if (fort.Shipyard.Count > 0 && !fort.HasShipyard) Flag("Ships are stored at a base with no shipyard", name);
                        Stored(fort.Airport.Cast<Unit>().Concat(fort.MotorPool).Concat(fort.Barracks).Concat(fort.Shipyard), s, player, name);
                        foreach (AirUnit parked in fort.Airport)
                            if (parked.HomeBaseId != s.StructureId) Flag("An aircraft in a hangar does not record that hangar", $"{parked.GetName()} in {name}, HomeBaseId {parked.HomeBaseId}");
                    }
                }

            void Stored(IEnumerable<Unit> units, Structure s, Player player, string name)
            {
                foreach (Unit unit in units)
                {
                    if (!player.Units.Contains(unit)) Flag("A stored unit is not in its owner's unit list", $"{unit.GetName()} in {name}");
                    if (unit.OwnerId != player.PlayerId) Flag("A structure stores another player's unit", $"{unit.GetName()} (owner {unit.OwnerId}) in {name}");
                    if (unit.Position.X >= 0) Flag("A stored unit also has a position on the map", $"{unit.GetName()} in {name} at {Where(unit)}");
                    if (!seenUnits.Add(unit)) Flag("A unit is stored in two places", $"{unit.GetName()} in {name}");
                }
            }

            var storedSomewhere = new HashSet<Unit>(seenUnits);

            // Units
            foreach (Player player in game.Players)
            {
                var transit = new HashSet<Unit>(player.RehomeTransitOrders.SelectMany(o => o.Units));
                foreach (Unit unit in player.Units)
                {
                    string name = $"{player.Name}'s {unit.GetName()} #{unit.UnitId}";
                    if (!unitIds.Add(unit.UnitId)) Flag("Two units share an id, or one is in two players' lists", name);
                    if (unit.OwnerId != player.PlayerId) Flag("A unit is listed by a player who is not its owner", name);
                    if (unit.Life <= 0) Flag("A dead unit is still in its owner's list", $"{name} at {Where(unit)}");
                    if (unit.Life > unit.MaxLife) Flag("A unit has more life than its maximum", $"{name} {unit.Life}/{unit.MaxLife}");
                    if (unit.MovementPoints > unit.MaxMovementPoints + 1e-9 || unit.MovementPoints < -1e-9)
                        Flag("A unit's movement is outside 0 to its maximum", $"{name}: {unit.MovementPoints}/{unit.MaxMovementPoints}");
                    if (unit.Experience > Unit.EliteAt || (unit.IsElite && !unit.IsVeteran)) Flag("A unit's experience and rank disagree", $"{name}: {unit.Experience}, veteran {unit.IsVeteran}, elite {unit.IsElite}");
                    if (unit.IsUnpaid && !player.InDeficit) Flag("A unit is marked unpaid while its owner is not in deficit", name);

                    if (unit.Position.X >= 0)
                    {
                        Tile tile = game.Map.GetTile(unit.Position);
                        if (tile == null) { Flag("A unit is at a position off the edge of the map", $"{name} at {Where(unit)}"); continue; }
                        if (!tile.Units.Contains(unit)) Flag("A unit has a map position but is not on that tile", $"{name} at {Where(unit)}");
                        if (storedSomewhere.Contains(unit)) continue;   // reported above
                        if (unit.CarriedBy != null) Flag("A unit aboard a vessel also has a position on the map", $"{name} at {Where(unit)}");
                        if (!(unit is AirUnit) && !(unit is Satellite) && !unit.CanMoveOn(tile.Terrain) && !tile.HasBridge && tile.Structure == null
                            && !tile.HasRoadFor(unit))   // its own road opens a mountain to a vehicle
                        {
                            string before = log.LastSeen.TryGetValue(unit, out var seen)
                                ? (seen.At.X < 0 ? $"off the map {seen.When}" : $"at ({seen.At.X},{seen.At.Y}) on {game.Map.GetTile(seen.At).Terrain} {seen.When}")
                                : "not seen before";
                            bool moved = !log.LastSeen.TryGetValue(unit, out var prior) || !prior.At.Equals(unit.Position);
                            if (moved)
                                Flag($"A {unit.GetName()} stands on {tile.Terrain}, which its own CanMoveOn rule says it cannot enter", $"{name} at {Where(unit)}; it was {before}");
                        }
                        // An unrevealed spy is meant to stand in enemy cities (see "Known and meant" in
                        // CLAUDE.md). Once the AI's combat capture was fixed, every remaining hit of this
                        // check in a full set of games (1,422 of them) was a hidden spy, so they are left out.
                        if (unit is LandUnit && !(unit is Spy { IsRevealed: false })
                            && tile.Structure != null && tile.Structure.OwnerId != unit.OwnerId && !(tile.Structure is Mine))
                            Flag("A land unit stands on an enemy city or base that still belongs to the enemy", $"{name} on {tile.Structure.GetName()} at {Where(unit)}");
                        if (unit is AirUnit flier)
                        {
                            if (flier.HomeBaseId >= 0) Flag("An aircraft on the map still records a hangar", $"{name} at {Where(unit)}, HomeBaseId {flier.HomeBaseId}");
                            if (flier.Fuel <= 0) Flag("An aircraft is in the air with no fuel", $"{name} at {Where(unit)}");
                            if (flier.Fuel > flier.MaxFuel) Flag("An aircraft has more fuel than its tanks hold", $"{name}: {flier.Fuel}/{flier.MaxFuel}");
                        }
                    }
                    else
                    {
                        bool carried = unit.CarriedBy != null;
                        bool waiting = unit is Satellite { HoldsStation: true };   // built, waiting off the map for its station
                        if (!storedSomewhere.Contains(unit) && !carried && !transit.Contains(unit) && !missionUnits.Contains(unit) && !waiting)
                            Flag("A unit is off the map and in no hangar, barracks, vessel, convoy or mission", name);
                        if (carried)
                        {
                            Unit vessel = unit.CarriedBy;
                            // Troops wait aboard a shuttle, and a shuttle docked at an orbital station, off the map
                            bool aboard = vessel switch
                            {
                                Transport ship => ship.LoadedUnits.Contains(unit),
                                Carrier carrier => carrier.DockedAircraft.Contains(unit),
                                Shuttle shuttle => unit is LandUnit rider && shuttle.Cargo.Contains(rider),
                                OrbitalStation station => unit is Shuttle docked && station.Docked.Contains(docked),
                                _ => false
                            };
                            if (!aboard) Flag("A unit says it is aboard a vessel that does not list it", $"{name} aboard {vessel.GetName()} #{vessel.UnitId}");
                            if (vessel.Life <= 0 || !player.Units.Contains(vessel)) Flag("A unit is aboard a vessel that no longer exists", name);
                        }
                    }

                    if (unit is Submarine sub && (sub.AirLeft < 0 || sub.AirLeft > Submarine.MaxAir)) Flag("A submarine's air is outside 0 to its maximum", $"{name}: {sub.AirLeft}");
                    if (unit is Sapper sapper && (sapper.IsBuildingBase || sapper.IsBuildingBridge) &&
                        Math.Max(Math.Abs(sapper.Position.X - sapper.BuildTarget.X), Math.Abs(sapper.Position.Y - sapper.BuildTarget.Y)) > 1)
                        Flag("A sapper is building something it is no longer next to", $"{name} at {Where(unit)}, building at ({sapper.BuildTarget.X},{sapper.BuildTarget.Y})");
                }

                foreach (ResourceType resource in ResourceRegistry.Currencies)
                    if (player.GetResource(resource) < 0) Flag("A stockpile is below zero", $"{player.Name}: {resource} {player.GetResource(resource)}");

                var orbits = player.Units.OfType<OrbitingSatellite>().Where(s => s.Life > 0).Select(s => s.Orbit).ToList();
                if (orbits.Count != orbits.Distinct().Count()) Flag("Two orbiting satellites share an orbit", player.Name);
                if (!new HashSet<OrbitType>(orbits).SetEquals(player.DeployedOrbitTypes))
                    Flag("The orbits a player has registered do not match the satellites it has", $"{player.Name}: registered {string.Join("/", player.DeployedOrbitTypes)}, flying {string.Join("/", orbits)}");

                bool hasAnything = player.Structures.Count > 0 || player.Units.Count > 0;
                if (player.HasBeenEliminated && hasAnything)
                    Flag("A player marked eliminated still has units or structures", $"{player.Name}: {player.Structures.Count} structures, {player.Units.Count} units");
                if (player.IsAI && !player.IsNeutral && !player.HasBeenEliminated && !hasAnything && game.TurnNumber > 3)   // a neutral is never out
                    Flag("A computer player with nothing left is not marked eliminated", player.Name);
            }

            // Tiles
            for (int x = 0; x < game.Map.Width; x++)
                for (int y = 0; y < game.Map.Height; y++)
                {
                    Tile tile = game.Map.GetTile(new TilePosition(x, y));
                    if (tile.Structure != null && !game.Players.Any(p => p.Structures.Contains(tile.Structure)))
                        Flag("A tile holds a structure that no player lists", $"{tile.Structure.GetType().Name} {tile.Structure.GetName()} at ({x},{y})");
                    if (tile.Units.Count == 0) continue;

                    foreach (Unit unit in tile.Units)
                    {
                        Player owner = game.Players.FirstOrDefault(p => p.PlayerId == unit.OwnerId);
                        if (owner == null || !owner.Units.Contains(unit)) Flag("A tile holds a unit that its owner does not list", $"{unit.GetName()} #{unit.UnitId} (owner {unit.OwnerId}) at ({x},{y})");
                        if (unit.Position.X != x || unit.Position.Y != y) Flag("A tile holds a unit whose own position is elsewhere", $"{unit.GetName()} #{unit.UnitId} on ({x},{y}) says {Where(unit)}");
                    }
                    if (tile.Units.Count != tile.Units.Distinct().Count()) Flag("A tile lists the same unit twice", $"({x},{y})");

                    var ground = tile.Units.Where(u => !(u is Satellite) && !(u is AirUnit)).ToList();
                    var tileOwners = ground.Select(u => u.OwnerId).Distinct().ToList();
                    // Allies may share a square (Relations), but not a city or base
                    bool allies = tileOwners.Count > 1 && tileOwners.All(a => tileOwners.All(b => a == b || Relations.Allied(game, a, b)));
                    if (allies && tile.Structure != null && !(tile.Structure is Mine))
                        Flag("Allied units share a city or base", $"({x},{y}): {tile.Structure.GetName()}");
                    if (allies) log.Count("allied unit-squares shared (audits)");
                    else if (tileOwners.Count > 1)
                    {
                        // Tell apart the cases a spy explains (it walks among the enemy) from the ones nothing explains
                        var owners = ground.GroupBy(u => u.OwnerId).ToList();
                        // Two allies may share a square, and a third power's spy may walk in among them (the WWII game's
                        // Soviet spy between a German army and Italian guns)
                        var openly = owners.Where(g => g.Any(u => !(u is Spy))).Select(g => g.Key).ToList();
                        bool spyExplains = openly.All(a => openly.All(b => a == b || Relations.Allied(game, a, b)));
                        string who = string.Join(", ", ground.Select(u => $"{u.GetName()} of player {u.OwnerId}"));
                        Flag(spyExplains ? "A spy shares a tile with another player's units (is that meant?)"
                                         : "Units of two players, neither side all spies, stand on one tile", $"({x},{y}): {who}");
                    }
                    foreach (var group in tile.Units.Where(u => !(u is Satellite)).GroupBy(u => u.OwnerId))
                        if (group.Count() > Game.MaxUnitsPerTile)
                            Flag($"More than {Game.MaxUnitsPerTile} of one player's units share a tile", $"({x},{y}): {group.Count()} of player {group.Key}: " + string.Join(", ", group.Select(u => u.GetName())));
                }

            foreach (Player player in game.Players)
                foreach (Unit unit in player.Units)
                    log.LastSeen[unit] = (unit.Position, when);

            // Orders
            foreach (AutomaticOrder order in game.AutomaticOrdersQueue)
            {
                Player owner = game.Players.FirstOrDefault(p => p.PlayerId == order.Unit.OwnerId);
                if (order.Unit.Life <= 0 || owner == null || !owner.Units.Contains(order.Unit))
                    Flag("An order is queued for a unit that no longer exists", $"{order.OrderType} for {order.Unit.GetName()} #{order.Unit.UnitId}");
            }
        }
    }
}
