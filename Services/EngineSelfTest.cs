using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace EmpireGame
{
    /// <summary>
    /// Developer aid behind <c>Empire.exe --self-test &lt;folder&gt;</c>: checks engine rules on
    /// small hand-built maps, with no window, and writes the results to selftest.txt. The
    /// process exit code is 0 only if every check passed.
    /// </summary>
    /// <remarks>
    /// The project has no test framework; this is the place for a rule that can be checked
    /// without playing. Each check builds its own tiny game, so checks do not affect each other.
    /// </remarks>
    public static class EngineSelfTest
    {
        private static readonly StringBuilder report = new StringBuilder();
        private static int failures;
        private static string outputFolder;

        public static bool Run(string folder)
        {
            Directory.CreateDirectory(folder);
            outputFolder = folder;
            report.Clear();
            failures = 0;

            Section("Boarding a transport", Boarding);
            Section("Putting passengers ashore", Unloading);
            Section("Cargo is lost with the ship", Sinking);
            Section("Launching from a carrier", CarrierLaunch);
            Section("Land masses", Landmasses);
            Section("AI carries troops across water", AiCrossing);
            Section("Combat odds and fight length", CombatOdds);
            Section("AI moves are recorded for replay", AiMoveRecording);
            Section("Attack odds match real fights", OddsEstimate);
            Section("Message log", MessageLogRules);
            Section("Production carries its leftover forward", ProductionCarryOver);
            Section("Each piece moves where its type should", PieceMovement);
            Section("Vehicles keep off mountains", VehiclesKeepOffMountains);
            Section("Who may attack whom", AttackRules);
            Section("Submarines: diving, air and detection", SubmarineRules);
            Section("Patrol boats in deep water", PatrolBoatDeepWater);
            Section("Next Unit leaves units on a route until last", RoutedUnitsComeLast);
            Section("A building sapper stands sentry", BuildingSapperStandsSentry);
            Section("Civic upgrades do what they say, and no more", CivicUpgradeEffects);
            Section("The AI buys civic upgrades", AiCivicUpgrades);
            Section("Civic upgrades say what they do", CivicUpgradesSayWhatTheyDo);
            Section("Every civic upgrade has a description and an offer", CivicUpgradeCatalogue);
            Section("Buying a civic upgrade does what its old button did", CivicPurchaseMatchesOldButtons);
            Section("A unit on a route uses its whole move", RouteProgress);
            Section("Patrolling aircraft refuel", PatrolRefuelling);
            Section("A patrol visits each waypoint in turn", PatrolVisitsEachWaypoint);
            Section("Bombs hit by the size of the target", BombsHitByTargetSize);
            Section("Guns against walls", GunsAgainstWalls);
            Section("Suicide missions are spotted before take-off", MissionFuelWarnings);
            Section("A bombing run is refuelled only by a tanker that really flies", MissionTanker);
            Section("The hydrogen bomb", HydrogenBombRules);
            Section("Upkeep and homes", UpkeepAndHomes);
            Section("The AI lives within its means", AiLivesWithinItsMeans);
            Section("Enterprise News Network", NewsNetwork);
            Section("ENN commentators", NewsCommentatorsSpeak);
            Section("ENN reports what happens in the game", NewsReportsTheGame);
            Section("ENN television: stories, speakers and portraits", EnnTelevisionStories);
            Section("Steel, oil and the market", SteelOilAndTheMarket);
            Section("The Start form remembers its choices", StartFormRemembers);
            Section("The title board", TitleBoardLooksLikeTheGame);
            Section("Art style and pixel zoom", ArtStyleRules);
            Section("Classic unit sprites", ClassicUnitSprites);
            Section("Pixel art pictures", PixelArtPictures);
            Section("The map animates a tile at a time", MapAnimation);
            Section("City and base scenes", StructureScenes);
            Section("Pieces face the way they move", PieceFacing);
            Section("A resource under a city or base is the owner's", ResourceUnderStructure);
            Section("A route stops once for each new contact", SpottedOncePerContact);
            Section("Roads and highways", RoadsAndHighways);
            Section("The AI clears sappers off its supply lines", AiClearsBlockedSupplyLines);
            Section("The Resources toggle", ResourcesToggle);
            Section("The Economy window adds up", EconomyAddsUp);
            Section("Resource icons follow the art style", ResourceIconsFollowStyle);
            Section("The combat window's Focus button", CombatFocus);
            Section("Satellites: ten squares a round, launches and the first-launch report", SatelliteLaunches);
            Section("Satellites: time to live, falls, repair missions and steered crashes", SatelliteLifetimes);
            Section("The AI builds and uses satellites", AiSatellites);
            Section("The orbital station and its shuttles", OrbitalStationAndShuttles);
            Section("The AI builds and uses an orbital station", AiOrbitalStation);
            Section("Nuclear missiles and missile defence", NuclearMissiles);
            Section("The AI builds and fires ICBMs, and defends against them", AiNuclearMissiles);
            Section("Comms satellites: supply lines kept open and one more square of sight", CommsSatellites);
            Section("The AI builds and stations a comms satellite", AiCommsSatellite);
            Section("AI sappers do not sit on lines a comms satellite protects", AiSappersAndComms);
            Section("Aircraft fly in a straight line", AirPaths);
            Section("Experience, veterans and elites", ExperienceRules);
            Section("Named units: promotions recorded, the computer's named, ENN uses the names", NamedUnits);
            Section("Supply lines through a tile", SupplyLineInfoOnTiles);
            Section("A destroyed mine is gone at once", DestroyedMineIsGoneAtOnce);
            Section("A ruined city falls to whoever fights their way in", RuinedCityFallsToTheWinner);
            Section("An eliminated power leaves nothing behind", EliminatedPowerLeavesNothing);
            Section("A map seed gives the same map again", SeededMaps);
            Section("Feelings between powers", FeelingsBetweenPowers);
            Section("Neutral countries", NeutralCountries);
            Section("Scenarios (.scene files)", Scenarios);
            Section("The WWII Europe scenario", WwiiEurope);
            Section("Save and load", SaveRoundTrip);

            report.AppendLine();
            report.AppendLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
            File.WriteAllText(Path.Combine(folder, "selftest.txt"), report.ToString());
            return failures == 0;
        }

        // ───────────────────────── plumbing ─────────────────────────

        private static void Section(string title, Action body)
        {
            report.AppendLine(title);
            try { body(); }
            catch (Exception ex) { failures++; report.AppendLine($"  FAIL  threw {ex.GetType().Name}: {ex.Message}"); }
        }

        private static void Check(bool condition, string what)
        {
            if (!condition) failures++;
            report.AppendLine($"  {(condition ? "ok  " : "FAIL")}  {what}");
        }

        // Two islands, three tiles of water between them:  LLLL~~~~LLLL  (x 0-3 land, 4-7 water, 8-11 land)
        private static Game TwoIslands(int height = 6)
        {
            var game = new Game(12, height, 2, 0, 0, 0);
            for (int x = 0; x < 12; x++)
                for (int y = 0; y < height; y++)
                    game.Map.GetTile(new TilePosition(x, y)).Terrain = x <= 3 || x >= 8 ? TerrainType.Plains : TerrainType.Ocean;
            return game;
        }

        // ENN's stories as the one-line headlines the log and the ticker show. Most news checks are about the
        // wording, which ToString keeps exactly as it was before the stories were split up for the television.
        private static List<string> Headlines(Game game, int humanId, Random? random = null) =>
            NewsDesk.Compose(game, humanId, random).Select(story => story.ToString()).ToList();

        private static T Place<T>(Game game, T unit, int owner, int x, int y) where T : Unit
        {
            unit.UnitId = game.NextUnitId();
            unit.OwnerId = owner;
            unit.Position = new TilePosition(x, y);
            game.Players[owner].Units.Add(unit);
            game.Map.GetTile(unit.Position).Units.Add(unit);
            return unit;
        }

        private static Structure AddCity(Game game, int owner, int x, int y)
        {
            var position = new TilePosition(x, y);
            Structure city = game.CreateStructure(typeof(City), position, owner);
            game.Players[owner].Structures.Add(city);
            game.Map.GetTile(position).Structure = city;
            game.Map.GetTile(position).OwnerId = owner;
            return city;
        }

        private static void MoveTo(Game game, Unit unit, int x, int y)
        {
            game.Map.GetTile(unit.Position).Units.Remove(unit);
            unit.Position = new TilePosition(x, y);
            game.Map.GetTile(unit.Position).Units.Add(unit);
        }

        // ───────────────────────── checks ─────────────────────────

        private static void Boarding()
        {
            Game game = TwoIslands();
            var ship = Place(game, new Transport(), 0, 4, 2);
            var army = Place(game, new Army(), 0, 3, 2);
            var far = Place(game, new Army(), 0, 1, 2);
            var tired = Place(game, new Tank(), 0, 3, 3);
            tired.MovementPoints = 0;
            var enemy = Place(game, new Army(), 1, 3, 1);
            var plane = Place(game, new Fighter(), 0, 3, 4);

            Check(game.CanBoard(army, ship, out _), "a land unit beside its own transport may board");
            Check(!game.CanBoard(far, ship, out _), "a unit two tiles away may not");
            Check(!game.CanBoard(tired, ship, out _), "a unit with no movement left may not");
            Check(!game.CanBoard(enemy, ship, out _), "another player's unit may not");
            Check(!game.CanBoard(plane, ship, out _), "an aircraft may not");

            Check(game.BoardTransport(army, ship), "boarding succeeds");
            Check(ship.LoadedUnits.Contains(army) && army.CarriedBy == ship, "the unit is aboard and knows its ship");
            Check(army.Position.X == -1 && !game.Map.GetTile(new TilePosition(3, 2)).Units.Contains(army), "it has left the map");
            Check(army.MovementPoints == 0, "boarding ends its move");
            Check(game.Players[0].Units.Contains(army), "it is still in its owner's unit list");

            for (int i = 0; i < Transport.MAX_CAPACITY - 1; i++)
                game.BoardTransport(Place(game, new Army(), 0, 3, 2), ship);
            Check(ship.LoadedUnits.Count == Transport.MAX_CAPACITY, $"it holds {Transport.MAX_CAPACITY}");
            Check(!game.CanBoard(Place(game, new Army(), 0, 3, 2), ship, out _), "and no more than that");
        }

        private static void Unloading()
        {
            Game game = TwoIslands();
            var ship = Place(game, new Transport(), 0, 4, 2);
            var army = Place(game, new Army(), 0, 3, 2);
            var tank = Place(game, new Tank(), 0, 3, 3);
            game.BoardTransport(army, ship);
            game.BoardTransport(tank, ship);

            MoveTo(game, ship, 7, 2);
            Place(game, new Army(), 1, 8, 1);            // enemy unit on one shore tile
            AddCity(game, 1, 8, 3);                      // enemy city on another

            List<TilePosition> tiles = game.GetUnloadTiles(ship, army);
            Check(tiles.Count == 1 && tiles[0].Equals(new TilePosition(8, 2)), "only the free shore tile is offered (not the enemy unit's, not the enemy city's, not water)");
            Check(!game.UnloadFromTransport(ship, army, new TilePosition(8, 1)), "landing on an enemy unit is refused");
            Check(!game.UnloadFromTransport(ship, army, new TilePosition(6, 2)), "landing on water is refused");

            Check(game.UnloadFromTransport(ship, army, new TilePosition(8, 2)), "landing on the free tile succeeds");
            Check(army.Position.Equals(new TilePosition(8, 2)) && game.Map.GetTile(army.Position).Units.Contains(army), "the unit is on that tile");
            Check(army.CarriedBy == null && !ship.LoadedUnits.Contains(army), "and no longer aboard");
            Check(army.MovementPoints == 0, "it cannot move again this turn");
            Check(game.Map.GetTile(new TilePosition(8, 2)).OwnerId == 0, "the tile is claimed");
            Check(ship.LoadedUnits.Count == 1, "the other passenger is still aboard");
        }

        private static void Sinking()
        {
            Game game = TwoIslands();
            var ship = Place(game, new Transport(), 0, 4, 2);
            var a = Place(game, new Army(), 0, 3, 2);
            var b = Place(game, new Tank(), 0, 3, 3);
            var ashore = Place(game, new Army(), 0, 2, 2);
            game.BoardTransport(a, ship);
            game.BoardTransport(b, ship);

            // What combat does when a ship is destroyed
            ship.Life = 0;
            game.Map.GetTile(ship.Position).Units.Remove(ship);
            game.Players[0].Units.Remove(ship);
            game.PurgeLostCargo();

            Check(!game.Players[0].Units.Contains(a) && !game.Players[0].Units.Contains(b), "both passengers are removed from their owner");
            Check(a.Life == 0 && b.Life == 0, "and are dead");
            Check(game.Players[0].Units.Contains(ashore), "a unit that was not aboard is untouched");
            Check(game.ProductionMessages.Count == 2, "each loss is reported");

            game.PurgeLostCargo();
            Check(game.Players[0].Units.Count == 1, "running the purge again changes nothing");
        }

        private static void CarrierLaunch()
        {
            Game game = TwoIslands();
            var carrier = Place(game, new Carrier(), 0, 5, 2);
            var fighter = new Fighter { UnitId = game.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), HomeBaseId = -2, Fuel = 1, CarriedBy = carrier };
            game.Players[0].Units.Add(fighter);
            carrier.DockedAircraft.Add(fighter);

            Check(game.LaunchFromCarrier(carrier, fighter), "a docked aircraft can be launched");
            Check(fighter.Position.X >= 0 && Math.Max(Math.Abs(fighter.Position.X - 5), Math.Abs(fighter.Position.Y - 2)) == 1, "it appears on a tile beside the carrier");
            Check(fighter.HomeBaseId == -1 && fighter.CarriedBy == null && !carrier.DockedAircraft.Contains(fighter), "it is airborne and off the carrier");
            Check(fighter.Fuel == fighter.MaxFuel, "it is refuelled");

            var bomber = new Bomber { UnitId = game.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), HomeBaseId = -2, CarriedBy = carrier };
            game.Players[0].Units.Add(bomber);
            carrier.DockedAircraft.Add(bomber);
            carrier.Life = 0;
            game.Map.GetTile(carrier.Position).Units.Remove(carrier);
            game.Players[0].Units.Remove(carrier);
            game.PurgeLostCargo();
            Check(!game.Players[0].Units.Contains(bomber), "an aircraft still docked is lost with a sunk carrier");
            Check(game.Players[0].Units.Contains(fighter), "the one already launched is not");
        }

        private static void Landmasses()
        {
            Game game = TwoIslands();
            int[,] ids = game.ComputeLandmasses();
            Check(ids[0, 0] != 0 && ids[11, 0] != 0 && ids[0, 0] != ids[11, 0], "two islands are two land masses");
            Check(ids[5, 2] == 0, "water belongs to none");

            for (int x = 4; x <= 7; x++)
                game.Map.GetTile(new TilePosition(x, 0)).HasBridge = true;
            ids = game.ComputeLandmasses();
            Check(ids[0, 0] == ids[11, 0], "a bridge across joins them into one");
        }

        private static void AiCrossing()
        {
            Game game = TwoIslands();
            game.Players[1].Name = "AI";
            AddCity(game, 1, 1, 2);                 // the AI's island (left)
            AddCity(game, 0, 10, 2);                // the human's island (right)
            Place(game, new Army(), 1, 2, 1);
            Place(game, new Army(), 1, 2, 2);
            Place(game, new Tank(), 1, 2, 3);
            var ship = Place(game, new Transport(), 1, 4, 3);
            foreach (Player p in game.Players) p.UpdateVision(game.Map);

            int rightIsland = game.ComputeLandmasses()[10, 2];
            var ai = new AIController(game, AIPlaystyle.Balanced);

            int boardedOnTurn = 0, landedOnTurn = 0;
            for (int turn = 1; turn <= 14 && landedOnTurn == 0; turn++)
            {
                game.CurrentPlayerIndex = 1;
                ai.ExecuteAITurn(game.Players[1]);

                if (boardedOnTurn == 0 && ship.LoadedUnits.Count > 0) boardedOnTurn = turn;
                int[,] ids = game.ComputeLandmasses();
                if (game.Players[1].Units.Any(u => u is LandUnit && u.Position.X >= 0 && ids[u.Position.X, u.Position.Y] == rightIsland))
                    landedOnTurn = turn;

                game.NextTurn();    // wraps to player 0 and runs the end-of-round mechanics
                game.NextTurn();    // back to the AI
            }

            Check(boardedOnTurn > 0, boardedOnTurn > 0 ? $"its troops boarded the transport (turn {boardedOnTurn})" : "its troops boarded the transport");
            Check(landedOnTurn > 0, landedOnTurn > 0 ? $"and were put ashore on the enemy island (turn {landedOnTurn})" : "and were put ashore on the enemy island within 14 turns");
            Check(game.Players[1].Units.All(u => u.Position.X >= 0 || u.CarriedBy != null || IsStored(game.Players[1], u)),
                "no AI unit is left off the map without being aboard or in storage");
        }

        // Fights are random, so these are measured over many fights and checked against a
        // band around the expected value. Bands are wide enough that a correct build does
        // not fail by chance, and narrow enough that the old odds (about 60% and 64% for
        // the first and last below) fall outside them.
        private static void CombatOdds()
        {
            const int fights = 4000;

            (double firstRound, int longest, int unresolved, int flaggedWhileAlive, int promotedWithoutKill) Measure(
                Func<Unit> attackerOf, Func<Unit> defenderOf, bool atSea)
            {
                int won = 0, longest = 0, unresolved = 0, flagged = 0, promoted = 0;
                for (int i = 0; i < fights; i++)
                {
                    Game game = TwoIslands();
                    Unit attacker = Place(game, attackerOf(), 0, atSea ? 5 : 2, 2);
                    Unit defender = Place(game, defenderOf(), 1, atSea ? 6 : 3, 2);
                    CombatResult result = game.CalculateCombat(attacker, defender, attacker.Position);

                    if (result.Rounds[0].AttackerWon && !result.Rounds[0].Tie) won++;
                    longest = Math.Max(longest, result.Rounds.Count);
                    if (attacker.Life > 0 && defender.Life > 0)
                    {
                        unresolved++;
                        if (result.AttackerWon || result.DefenderWon) flagged++;
                        if (attacker.IsVeteran || defender.IsVeteran) promoted++;
                    }
                }
                return (won / (double)fights, longest, unresolved, flagged, promoted);
            }

            void Band(string what, double value, double low, double high) =>
                Check(value >= low && value <= high, $"{what}: {value:P0} of first rounds (expected {low:P0} to {high:P0})");

            var tankArmy = Measure(() => new Tank(), () => new Army(), false);
            Band("Tank attacking Army", tankArmy.firstRound, 0.74, 0.83);
            // Expected about 21%: the Tank also gets its +5 matchup bonus when it strikes back
            Band("Army attacking Tank", Measure(() => new Army(), () => new Tank(), false).firstRound, 0.16, 0.26);
            Band("Army attacking Army", Measure(() => new Army(), () => new Army(), false).firstRound, 0.44, 0.55);
            Band("Battleship attacking Patrol Boat", Measure(() => new Battleship(), () => new PatrolBoat(), true).firstRound, 0.86, 0.93);

            var slog = Measure(() => new Battleship(), () => new Battleship(), true);
            Check(slog.longest <= Game.MaxRoundsPerAttack && tankArmy.longest <= Game.MaxRoundsPerAttack,
                $"no fight runs past {Game.MaxRoundsPerAttack} rounds");
            Check(slog.unresolved > 0, $"evenly matched 3-life ships often break off with both afloat ({slog.unresolved} of {fights})");
            Check(slog.flaggedWhileAlive == 0, "a fight that breaks off names no winner");
            Check(slog.promotedWithoutKill == 0, "and promotes nobody to veteran");
        }

        // The replay can only be as good as the record: every change of position an AI unit
        // makes in a turn must appear in MovesThisTurn, in order, with no gaps.
        private static void AiMoveRecording()
        {
            Game game = TwoIslands();
            AddCity(game, 1, 1, 2);
            AddCity(game, 0, 10, 2);
            Place(game, new Army(), 1, 2, 1);
            Place(game, new Army(), 1, 2, 2);
            Place(game, new Tank(), 1, 2, 3);
            Place(game, new Transport(), 1, 4, 3);
            foreach (Player p in game.Players) p.UpdateVision(game.Map);

            var ai = new AIController(game, AIPlaystyle.Balanced);
            int turnsChecked = 0, totalMoves = 0;
            bool everyChangeRecorded = true, everyChainUnbroken = true, everyStepAdjacent = true;

            for (int turn = 1; turn <= 8; turn++)
            {
                var before = game.Players[1].Units.ToDictionary(u => u, u => u.Position);

                game.CurrentPlayerIndex = 1;
                ai.ExecuteAITurn(game.Players[1]);
                turnsChecked++;
                totalMoves += ai.MovesThisTurn.Count;

                foreach (var unit in before.Keys)
                {
                    var mine = ai.MovesThisTurn.Where(m => ReferenceEquals(m.Unit, unit)).ToList();
                    TilePosition start = before[unit], end = unit.Position;

                    // A unit that was on the map and is now somewhere else on it must have a record
                    if (start.X >= 0 && end.X >= 0 && !start.Equals(end) && mine.Count == 0)
                        everyChangeRecorded = false;

                    for (int i = 0; i < mine.Count; i++)
                    {
                        if (i > 0 && !mine[i].From.Equals(mine[i - 1].To)) everyChainUnbroken = false;
                        if (Math.Max(Math.Abs(mine[i].From.X - mine[i].To.X), Math.Abs(mine[i].From.Y - mine[i].To.Y)) != 1)
                            everyStepAdjacent = false;
                    }
                    if (mine.Count > 0 && start.X >= 0 && !mine[0].From.Equals(start)) everyChainUnbroken = false;
                    if (mine.Count > 0 && end.X >= 0 && !mine[mine.Count - 1].To.Equals(end)) everyChainUnbroken = false;
                }

                game.NextTurn();
                game.NextTurn();
            }

            Check(totalMoves > 0, $"moves were recorded ({totalMoves} over {turnsChecked} AI turns, including boarding, sailing and landing)");
            Check(everyChangeRecorded, "every unit that changed tile has a record");
            Check(everyChainUnbroken, "each unit's records run from where it started to where it ended, with no gap");
            Check(everyStepAdjacent, "every recorded step is to a neighbouring tile");
        }

        // The preview is only worth showing if it is right. For several matchups, fight the
        // real thing thousands of times and compare how often each ending happens with what
        // EstimateCombat said beforehand.
        private static void OddsEstimate()
        {
            const int fights = 6000;
            const double tolerance = 0.03;

            void Compare(string what, Func<Game, (Unit attacker, Unit defender)> setup)
            {
                Game first = TwoIslands();
                var (a0, d0) = setup(first);
                int lifeA = a0.Life, lifeD = d0.Life;
                bool veteranA = a0.IsVeteran, veteranD = d0.IsVeteran;
                Game.CombatOdds odds = first.EstimateCombat(a0, d0, a0.Position);
                Check(a0.Life == lifeA && d0.Life == lifeD && a0.IsVeteran == veteranA && d0.IsVeteran == veteranD,
                    $"{what}: estimating changes nothing");
                Check(Math.Abs(odds.DefenderDestroyed + odds.AttackerDestroyed + odds.BothDestroyed + odds.BrokenOff - 1) < 1e-9,
                    $"{what}: the four endings add up to 100%");

                int destroyed = 0, lost = 0, both = 0, brokenOff = 0;
                for (int i = 0; i < fights; i++)
                {
                    Game game = TwoIslands();
                    var (attacker, defender) = setup(game);
                    game.CalculateCombat(attacker, defender, attacker.Position);
                    if (attacker.Life <= 0 && defender.Life <= 0) both++;
                    else if (defender.Life <= 0) destroyed++;
                    else if (attacker.Life <= 0) lost++;
                    else brokenOff++;
                }

                bool close = Math.Abs(destroyed / (double)fights - odds.DefenderDestroyed) <= tolerance
                          && Math.Abs(lost / (double)fights - odds.AttackerDestroyed) <= tolerance
                          && Math.Abs(both / (double)fights - odds.BothDestroyed) <= tolerance
                          && Math.Abs(brokenOff / (double)fights - odds.BrokenOff) <= tolerance;
                Check(close, $"{what}: predicted destroy {odds.DefenderDestroyed:P0} / lose {odds.AttackerDestroyed:P0} / break off {odds.BrokenOff:P0}; "
                           + $"fought destroy {destroyed / (double)fights:P0} / lose {lost / (double)fights:P0} / break off {brokenOff / (double)fights:P0}");
            }

            Compare("Tank on Army", g => (Place(g, new Tank(), 0, 2, 2), Place(g, new Army(), 1, 3, 2)));
            Compare("Army on Tank", g => (Place(g, new Army(), 0, 2, 2), Place(g, new Tank(), 1, 3, 2)));
            Compare("Battleship on Battleship", g => (Place(g, new Battleship(), 0, 5, 2), Place(g, new Battleship(), 1, 6, 2)));
            Compare("Veteran Tank on Army in a city", g =>
            {
                Unit tank = Place(g, new Tank(), 0, 2, 2);
                tank.IsVeteran = true;
                AddCity(g, 1, 3, 2);
                return (tank, Place(g, new Army(), 1, 3, 2));
            });
            Compare("Artillery volley from three tiles", g => (Place(g, new Artillery(), 0, 0, 2), Place(g, new Army(), 1, 3, 2)));

            // Structures: the estimate against repeated real attacks on a fresh city
            Game cityGame = TwoIslands();
            Structure city = AddCity(cityGame, 1, 3, 2);
            Unit bomber = Place(cityGame, new Bomber(), 0, 2, 2);
            var (hitChance, average, _) = cityGame.EstimateStructureAttack(bomber, city);
            int hits = 0;
            long damageTotal = 0;
            for (int i = 0; i < fights; i++)
            {
                city.Life = city.MaxLife;
                int before = city.Life;
                cityGame.AttackStructure(bomber, city);
                if (city.Life < before) { hits++; damageTotal += before - city.Life; }
            }
            double foughtHit = hits / (double)fights;
            double foughtAverage = hits == 0 ? 0 : damageTotal / (double)hits;
            Check(Math.Abs(foughtHit - hitChance) <= tolerance && Math.Abs(foughtAverage - average) <= 0.25,
                $"Bomber on a full-strength city: predicted hit {hitChance:P0}, {average:0.0} damage; fought hit {foughtHit:P0}, {foughtAverage:0.0} damage");
        }

        private static void MessageLogRules()
        {
            var log = new MessageLog();
            log.AddMessage("\U0001F4A5 Enemy mine destroyed!", MessageType.Success);
            GameMessage blast = log.Items[0];
            Check(blast.Text == "Enemy mine destroyed!" && blast.IconKey == "Blast", "a leading emoji becomes an icon and leaves the text");
            Check(!blast.HasLocation, "a message with no coordinates has no location");

            log.AddMessage("\U0001F4CD Waypoint set \u2192 (41,18). Tank will advance over multiple turns.", MessageType.Info);
            GameMessage waypoint = log.Items[1];
            Check(waypoint.HasLocation && waypoint.Location.Value.Equals(new TilePosition(41, 18)), "coordinates written as (x,y) are picked up as the message's place");

            log.AddMessage("You captured Port Royal! (2 connected mine(s) also transferred)", MessageType.Success);
            Check(!log.Items[2].HasLocation, "other brackets are not mistaken for coordinates");

            log.AddMessage("=== Turn 7 begins ===", MessageType.Success);
            Check(log.Items[3].IsDivider && log.Items[3].Text == "Turn 7 begins", "a turn banner becomes a divider");

            log.AddMessage("\U0001F480 Fighter lost with the carrier.", MessageType.Production, inferType: true);
            log.AddMessage("\u26A0 Airport at Aldershot full.", MessageType.Production, inferType: true);
            log.AddMessage("Tank completed at Aldershot.", MessageType.Production, inferType: true);
            Check(log.Items[4].Type == MessageType.Error && log.Items[5].Type == MessageType.Warning && log.Items[6].Type == MessageType.Production,
                "engine messages take their kind from their emoji: a loss, a warning, and plain production");
        }

        // A city makes 8 points a turn and an Army costs 20: three turns make 24, so 4 are
        // left over. Two Armies in a row should take 3 + 2 turns, not 3 + 3.
        private static void ProductionCarryOver()
        {
            int RoundsToBuild(int armies, out double progressAfter, out City builtBy)
            {
                Game game = TwoIslands();
                var city = (City)AddCity(game, 0, 1, 2);
                AddCity(game, 1, 10, 2);
                for (int i = 0; i < armies; i++)
                    city.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Army), "Army"));

                int rounds = 0;
                while (city.Barracks.Count < armies && rounds < 20)
                {
                    game.NextTurn();   // to player 1
                    game.NextTurn();   // back to player 0: the round's production runs
                    rounds++;
                }
                progressAfter = city.CurrentProductionProgress;
                builtBy = city;
                return rounds;
            }

            int one = RoundsToBuild(1, out double afterOne, out City cityOne);
            Check(cityOne.ProductionPointsPerTurn == 8 && new UnitProductionOrder(typeof(Army), "Army").TotalCost == 20,
                "the figures this check assumes still hold (city 8 a turn, Army 20)");
            Check(one == 3, $"one Army takes 3 rounds (took {one})");
            Check(afterOne == 0, "with nothing else queued the leftover is dropped, not banked");

            int two = RoundsToBuild(2, out _, out _);
            Check(two == 5, $"two Armies take 5 rounds, the second starting 4 points ahead (took {two}; 6 means the leftover was lost)");

            int five = RoundsToBuild(5, out _, out _);
            Check(five == 13, $"five Armies take 13 rounds: 100 points at 8 a turn (took {five}; 15 without carry-over)");

            // Capture wipes the half-built unit
            Game captured = TwoIslands();
            var taken = (City)AddCity(captured, 1, 3, 2);
            taken.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Tank), "Tank"));
            taken.CurrentProductionProgress = 17;
            captured.ClearGarrisonOnCapture(taken, captured.Players[1]);
            Check(taken.CurrentProductionProgress == 0 && taken.ProductionQueue.Count == 0, "a captured city keeps none of the old owner's production");
        }

        // ───────────────────────── the pieces ─────────────────────────

        private static Game OpenSea(int width = 14, int height = 8) => new Game(width, height, 2, 0, 0, 0);   // all Ocean

        private static void Round(Game game)
        {
            game.NextTurn();
            game.NextTurn();   // back to player 0: the round's mechanics run
            game.ProductionMessages.Clear();
        }

        // Every unit type in the game appears in exactly one row, so a new type that is
        // not given a row fails the first check.
        private static void PieceMovement()
        {
            TerrainType[] land = { TerrainType.Land, TerrainType.Plains, TerrainType.Forest, TerrainType.Hills };
            TerrainType[] water = { TerrainType.Ocean, TerrainType.CoastalWater };
            var foot = new[] { typeof(Army), typeof(Spy), typeof(Miner), typeof(Sapper) };
            var wheeled = new[] { typeof(Tank), typeof(Artillery), typeof(AntiAircraft) };
            var ships = new[] { typeof(Carrier), typeof(Battleship), typeof(Destroyer), typeof(Submarine), typeof(PatrolBoat), typeof(Transport) };
            var aircraft = new[] { typeof(Fighter), typeof(Bomber), typeof(Tanker) };
            var orbit = new[] { typeof(OrbitingSatellite), typeof(GeosynchronousSatellite), typeof(ASATSatellite),
                                typeof(OrbitalStation), typeof(CommsSatellite), typeof(MissileDefenceSatellite) };
            var launched = new[] { typeof(Shuttle), typeof(ICBM) };   // kept in a structure, then launched or fired: never on the ground

            var every = typeof(Unit).Assembly.GetTypes().Where(t => typeof(Unit).IsAssignableFrom(t) && !t.IsAbstract && t != typeof(SatelliteRepairMission)).ToList();   // a repair mission is never a piece on the map
            var covered = foot.Concat(wheeled).Concat(ships).Concat(aircraft).Concat(orbit).Concat(launched).ToList();
            Check(every.All(covered.Contains) && covered.Count == every.Count,
                $"all {every.Count} unit types are accounted for below" + (every.Except(covered).Any() ? ": missing " + string.Join(", ", every.Except(covered).Select(t => t.Name)) : ""));

            bool Enters(Type type, TerrainType terrain, bool bridge = false)
            {
                var unit = (Unit)Activator.CreateInstance(type);
                var tile = new Tile(new TilePosition(0, 0), terrain) { HasBridge = bridge };
                return unit.CanMoveOn(terrain) | bridge && tile.GetMovementCost(unit) < 1000;
            }

            Check(foot.All(t => land.All(x => Enters(t, x)) && Enters(t, TerrainType.Mountain) && !water.Any(x => Enters(t, x))),
                "Army, Spy, Miner and Sapper cross all land including mountains, and no water");
            Check(wheeled.All(t => land.All(x => Enters(t, x)) && !Enters(t, TerrainType.Mountain) && !water.Any(x => Enters(t, x))),
                "Tank, Artillery and Anti-Aircraft cross land but not mountains, and no water");
            Check(foot.Concat(wheeled).All(t => Enters(t, TerrainType.Ocean, bridge: true)), "every land unit can cross a bridge");
            Check(ships.All(t => water.All(x => Enters(t, x)) && !land.Any(x => Enters(t, x)) && !Enters(t, TerrainType.Mountain)),
                "every ship sails ocean and coastal water, and no land");
            Check(aircraft.All(t => land.Concat(water).Append(TerrainType.Mountain).All(x => Enters(t, x)
                    && new Tile(new TilePosition(0, 0), x).GetMovementCost((Unit)Activator.CreateInstance(t)) == 1.0)),
                "aircraft fly over everything at one movement point a tile");
            Check(orbit.All(t => ((Unit)Activator.CreateInstance(t)).MaxMovementPoints == 0),
                "satellites have no movement of their own: they follow their orbit");
            Check(launched.All(t => !land.Concat(water).Append(TerrainType.Mountain).Any(x => Enters(t, x)) && ((Unit)Activator.CreateInstance(t)!).MaxMovementPoints == 0),
                "a shuttle and an ICBM enter no ground and have no movement: they leave a structure only by launch");
            Check(new Satellite[] { new GeosynchronousSatellite(), new CommsSatellite(), new MissileDefenceSatellite() }.All(s => s.HoldsStation)
                  && !new Satellite[] { new OrbitingSatellite(), new ASATSatellite(), new OrbitalStation() }.Any(s => s.HoldsStation),
                "the geosynchronous, comms and missile defence satellites hold station; the orbiting ones and the station do not");

            var slowOnHills = new Tile(new TilePosition(0, 0), TerrainType.Hills).GetMovementCost(new Army());
            Check(slowOnHills == 2.0 && new Tile(new TilePosition(0, 0), TerrainType.Forest).GetMovementCost(new Tank()) == 1.5,
                "rough ground costs land units more (hills 2, forest 1.5)");
        }

        private static void AttackRules()
        {
            Game game = OpenSea();
            bool May(Unit attacker, Unit defender) => game.CanAttack(attacker, defender, out _);

            var unarmed = new Unit[] { new Transport(), new Tanker(), new Sapper(), new Miner(), new OrbitingSatellite(), new GeosynchronousSatellite(), new ASATSatellite(),
                                       new OrbitalStation(), new CommsSatellite(), new MissileDefenceSatellite(), new Shuttle(), new ICBM() };
            Check(unarmed.All(u => u.Attack == 0 && !May(u, new Army()) && !game.CanAttackStructure(u, out _)),
                "Transport, Tanker, Sapper, Miner and the satellites are unarmed: they attack neither units nor structures");

            var armed = new Unit[] { new Army(), new Tank(), new Artillery(), new AntiAircraft(), new Spy(), new Fighter(), new Bomber(),
                                     new Carrier(), new Battleship(), new Destroyer(), new PatrolBoat() };
            Check(armed.All(u => May(u, new Army()) && May(u, new Fighter()) && May(u, new Destroyer()) && game.CanAttackStructure(u, out _)),
                "every armed piece except the submarine may attack land units, aircraft, ships and structures");
            Check(armed.Append(new Submarine()).All(u => !May(u, new OrbitingSatellite())), "nothing but an ASAT touches a satellite");

            var sub = new Submarine();
            Check(May(sub, new Battleship()) && May(sub, new Transport()) && May(sub, new Submarine()), "a submarine attacks ships");
            Check(!May(sub, new Fighter()) && !May(sub, new Army()) && !game.CanAttackStructure(sub, out _),
                "a submarine cannot attack aircraft, troops on a bridge, or anything ashore");

            var under = new Submarine { IsSubmerged = true };
            Check(new Unit[] { new Destroyer(), new Battleship(), new PatrolBoat(), new Carrier(), new Submarine() }.All(u => May(u, under)),
                "ships can attack a submerged submarine");
            Check(new Unit[] { new Fighter(), new Bomber(), new Artillery(), new Army(), new AntiAircraft() }.All(u => !May(u, under) && May(u, new Submarine())),
                "aircraft and land units cannot, though they can attack one on the surface");
        }

        private static void SubmarineRules()
        {
            Game game = OpenSea();
            var sub = Place(game, new Submarine(), 0, 6, 4);

            Check(game.Submerge(sub, out _) && sub.IsSubmerged && sub.AirLeft == Submarine.MaxAir, "a submarine dives with a full tank of air");
            Check(!game.IsHiddenFrom(sub, 0), "its owner always sees it");
            Check(game.IsHiddenFrom(sub, 1), "the enemy does not, with nothing near it");

            var battleship = Place(game, new Battleship(), 1, 8, 4);       // two tiles away
            Check(game.IsHiddenFrom(sub, 1), "a battleship two tiles off does not find it");
            MoveTo(game, battleship, 7, 4);
            Check(!game.IsHiddenFrom(sub, 1), "anything alongside does");
            MoveTo(game, battleship, 11, 4);

            var destroyer = Place(game, new Destroyer(), 1, 9, 4);         // three tiles away
            Check(game.IsHiddenFrom(sub, 1), "a destroyer three tiles off is out of sonar range");
            MoveTo(game, destroyer, 8, 6);
            Check(!game.IsHiddenFrom(sub, 1), $"a destroyer within {Game.SonarRange} tiles hears it");
            MoveTo(game, destroyer, 13, 7);

            game.Surface(sub);
            Check(!game.IsHiddenFrom(sub, 1), "on the surface it is seen like any ship");
            game.Submerge(sub, out _);

            // A sentry is not woken by what it cannot see
            battleship.IsOnSentry = true;   // 5 tiles off, inside a battleship's view
            MoveTo(game, battleship, 10, 4);
            Round(game);
            Check(battleship.IsOnSentry, "an enemy on sentry is not woken by an undetected submarine in view");

            // Air: one round used above
            Check(sub.IsSubmerged && sub.AirLeft == Submarine.MaxAir - 1, "each round under water uses one round of air");
            Round(game); Round(game);
            Check(sub.IsSubmerged && sub.AirLeft == 1, "after three rounds it is still under, with one round left");
            Round(game);
            Check(!sub.IsSubmerged && sub.AirLeft == 0, $"after {Submarine.MaxAir} rounds it is out of air and comes up by itself");
            Check(!battleship.IsOnSentry, "and the sentry that can now see it wakes");
            Check(!game.Submerge(sub, out string why) && !sub.IsSubmerged && why != null, "it cannot dive again straight away");
            Round(game);
            Check(sub.AirLeft == Submarine.MaxAir && game.Submerge(sub, out _), "a round begun on the surface refills the air, and it can dive");

            // Coming up early keeps what is left, with no refill inside the round
            Round(game);
            game.Surface(sub);
            int kept = sub.AirLeft;
            game.Submerge(sub, out _);
            Check(kept == Submarine.MaxAir - 1 && sub.AirLeft == kept, "surfacing and diving in the same round does not refill the air");

            // Firing gives it away
            var target = Place(game, new Transport(), 1, 7, 5);
            Check(sub.IsSubmerged, "(still submerged before it fires)");
            game.CalculateCombat(sub, target, sub.Position);
            Check(!sub.IsSubmerged, "attacking brings a submarine to the surface");

            // In port
            Game port = TwoIslands();
            var yard = (Base)port.CreateStructure(typeof(Base), new TilePosition(3, 2), 0);
            port.Players[0].Structures.Add(yard);
            port.Map.GetTile(yard.Position).Structure = yard;
            var docked = new Submarine { UnitId = port.NextUnitId(), OwnerId = 0, Position = yard.Position, IsSubmerged = true, AirLeft = 1 };
            port.Players[0].Units.Add(docked);
            yard.Shipyard.Add(docked);
            Check(!port.Submerge(new Submarine { Position = new TilePosition(-1, -1) }, out _), "a submarine that is not at sea cannot dive");
            Round(port);
            Check(!docked.IsSubmerged && docked.AirLeft == Submarine.MaxAir, "a submarine in a shipyard is on the surface with full air");

            // The AI uses it
            Game ai = OpenSea();
            ai.Players[1].Personality = new AIPersonality("Test", AIPlaystyle.Balanced);
            var aiSub = Place(ai, new Submarine(), 1, 3, 3);
            foreach (Player p in ai.Players) p.UpdateVision(ai.Map);
            ai.CurrentPlayerIndex = 1;
            new AIController(ai).ExecuteAITurn(ai.Players[1]);
            Check(aiSub.IsSubmerged, "an AI submarine with full air travels submerged");

            // And does not act on a boat it has not found
            Game hunt = OpenSea();
            hunt.Players[1].Personality = new AIPersonality("Test", AIPlaystyle.Aggressive);
            var quarry = Place(hunt, new Submarine(), 0, 6, 4);
            hunt.Submerge(quarry, out _);
            var hunter = Place(hunt, new Battleship(), 1, 9, 4);   // in view, not alongside, no sonar
            foreach (Player p in hunt.Players) p.UpdateVision(hunt.Map);
            int before = quarry.Life;
            for (int turn = 0; turn < 3 && hunt.IsHiddenFrom(quarry, 1); turn++)
            {
                hunt.CurrentPlayerIndex = 1;
                new AIController(hunt).ExecuteAITurn(hunt.Players[1]);
                hunter.MovementPoints = hunter.MaxMovementPoints;
                if (hunt.IsHiddenFrom(quarry, 1))
                    Check(quarry.Life == before, $"AI turn {turn + 1}: the undetected submarine is not attacked");
            }
        }

        private static void PatrolBoatDeepWater()
        {
            var deep = new Tile(new TilePosition(0, 0), TerrainType.Ocean);
            var coast = new Tile(new TilePosition(0, 0), TerrainType.CoastalWater);
            Check(coast.GetMovementCost(new PatrolBoat()) == 1.0 && deep.GetMovementCost(new PatrolBoat()) == PatrolBoat.DeepWaterMoveCost,
                $"a patrol boat pays 1 a tile in coastal water and {PatrolBoat.DeepWaterMoveCost} in open ocean");
            Check(deep.GetMovementCost(new Destroyer()) == 1.0 && deep.GetMovementCost(new Submarine()) == 1.0, "other ships are not slowed");

            double RoundWin(TerrainType under)
            {
                Game game = OpenSea();
                game.Map.GetTile(new TilePosition(5, 3)).Terrain = under;
                var boat = Place(game, new PatrolBoat(), 1, 5, 3);
                var attacker = Place(game, new Destroyer(), 0, 4, 3);
                return game.EstimateCombat(attacker, boat, attacker.Position).RoundWin;
            }
            double atCoast = RoundWin(TerrainType.CoastalWater), inDeep = RoundWin(TerrainType.Ocean);
            Check(inDeep > atCoast + 0.02, $"a destroyer wins a round against it more often in open ocean ({inDeep:P0}) than at the coast ({atCoast:P0})");
        }

        private static void RoutedUnitsComeLast()
        {
            Game game = TwoIslands();
            Player me = game.Players[0];
            var routed = Place(game, new Tank(), 0, 1, 1);
            var free = Place(game, new Army(), 0, 2, 2);
            var asleep = Place(game, new Army(), 0, 1, 3);
            asleep.Sleep();

            Check(!game.HasPlannedRoute(routed), "a unit with no orders has no planned route");
            game.AddAutomaticOrder(routed, new TilePosition(3, 4), AutomaticOrderType.MoveTo);
            routed.MovementPoints = 0.5;   // moved as far as it could; not enough left for another tile
            Check(game.HasPlannedRoute(routed) && !game.HasPlannedRoute(free), "a waypoint gives it one");

            List<Unit> visit = game.UnitsToVisit(me);
            Check(visit.Count == 1 && visit[0] == free, "Next Unit offers the unit still waiting for an order, not the one on a route");

            free.SkipThisTurn();
            visit = game.UnitsToVisit(me);
            Check(visit.Count == 1 && visit[0] == routed, "with no other active unit left, it goes to the one on a route");

            game.CancelAutomaticOrders(routed);
            free.IsSkippedThisTurn = false;
            visit = game.UnitsToVisit(me);
            Check(!game.HasPlannedRoute(routed) && visit.Count == 2 && visit.Contains(routed) && visit.Contains(free),
                "cancelling the route puts it back among the units waiting for an order");

            free.CurrentOrders.Type = OrderType.Patrol;
            free.CurrentOrders.PatrolWaypoints.Add(new TilePosition(3, 3));
            free.CurrentOrders.PatrolWaypoints.Add(new TilePosition(0, 0));
            visit = game.UnitsToVisit(me);
            Check(game.HasPlannedRoute(free) && visit.Count == 1 && visit[0] == routed, "a unit on patrol counts as on a route too");
            free.CurrentOrders.Type = OrderType.None;
            free.CurrentOrders.PatrolWaypoints.Clear();

            game.AddAutomaticOrder(routed, new TilePosition(3, 4), AutomaticOrderType.MoveTo);
            routed.MovementPoints = 0;
            free.SkipThisTurn();
            Check(game.UnitsToVisit(me).Count == 0, "a unit with no movement at all is never offered, and neither is one asleep");
        }

        // Runs the automatic orders for one round, reporting every tile a unit steps onto
        private static void RunOrdersWatched(Game game, Func<System.Threading.Tasks.Task> step)
        {
            var orders = game.AutomaticOrdersQueue.ToList();
            game.AutomaticOrdersQueue.Clear();
            foreach (AutomaticOrder order in orders)
            {
                var (again, spotted) = game.ProcessAutomaticOrder(order, null, step).GetAwaiter().GetResult();
                if (again && !spotted) game.AutomaticOrdersQueue.Enqueue(order);
            }
        }

        private static void PatrolVisitsEachWaypoint()
        {
            string Visits(Unit unit, Game game, TilePosition start, TilePosition[] waypoints, int rounds)
            {
                var names = new Dictionary<TilePosition, string> { [start] = "S" };
                for (int i = 0; i < waypoints.Length; i++) names[waypoints[i]] = ((char)('A' + i)).ToString();
                var seen = new List<string>();

                var order = new AutomaticOrder(unit, start, AutomaticOrderType.Patrol) { CurrentWaypointIndex = 1 };
                order.PatrolWaypoints = Game.PatrolCircuit(start, waypoints);
                game.AddAutomaticOrder(order);

                System.Threading.Tasks.Task Step()
                {
                    if (names.TryGetValue(unit.Position, out string name) && (seen.Count == 0 || seen[seen.Count - 1] != name))
                        seen.Add(name);
                    return System.Threading.Tasks.Task.CompletedTask;
                }
                for (int round = 0; round < rounds && unit.Life > 0; round++)
                {
                    RunOrdersWatched(game, Step);
                    game.NextTurn(); game.NextTurn();
                    game.ProductionMessages.Clear();
                }
                return string.Join(" ", seen);
            }

            Check(Game.PatrolCircuit(new TilePosition(1, 1), new[] { new TilePosition(2, 2), new TilePosition(3, 3), new TilePosition(4, 4) }).Count == 4,
                "a patrol route is the start and each waypoint once, not out and back along itself");

            Game ground = Plain(40, 12);
            var army = Place(ground, new Army(), 0, 2, 2);
            string walked = Visits(army, ground, new TilePosition(2, 2),
                new[] { new TilePosition(6, 2), new TilePosition(6, 6), new TilePosition(2, 6) }, 18);
            Check(walked.StartsWith("A B C S A B C S"), $"an army given three waypoints visits each in turn and goes round again: {walked}");

            Game air = Plain(60, 12);
            var city = AddCity(air, 0, 2, 2);
            AddCity(air, 1, 59, 11);
            var fighter = Place(air, new Fighter(), 0, 3, 2);
            string flown = Visits(fighter, air, city.Position,
                new[] { new TilePosition(12, 2), new TilePosition(12, 9), new TilePosition(3, 9) }, 10);
            Check(flown.StartsWith("A B C S A B C S") && fighter.Life > 0,
                $"a fighter does the same, through its base each lap, and does not bounce between the first two: {flown}");

            Game far = Plain(60, 12);
            var home = AddCity(far, 0, 2, 2);
            AddCity(far, 1, 59, 11);
            var six = Place(far, new Fighter(), 0, 3, 2);
            var many = Enumerable.Range(0, 6).Select(i => new TilePosition(6 + 2 * i, i % 2 == 0 ? 2 : 6)).ToArray();
            string all = Visits(six, far, home.Position, many, 8);
            Check(all.StartsWith("A B C D E F S A"), $"six waypoints are flown in the order they were set: {all}");
        }

        private static void BombsHitByTargetSize()
        {
            Game game = Plain(30, 8);
            var city = AddCity(game, 1, 20, 3);
            var fort = game.CreateStructure(typeof(Base), new TilePosition(22, 3), 1);
            var mine = new Mine(ResourceType.Steel) { OwnerId = 1, Position = new TilePosition(24, 3) };
            var bomber = Place(game, new Bomber(), 0, 19, 3);
            var tank = Place(game, new Tank(), 0, 19, 4);

            Check(Game.BombHitChance(city) == 0.95 && Game.BombHitChance(fort) == 0.80 && Game.BombHitChance(mine) == 0.70,
                "a bomber hits a city 95% of the time, a base 80%, a mine 70%");

            const int drops = 6000;
            foreach (Structure target in new[] { city, fort, mine })
            {
                int hits = 0, least = int.MaxValue, most = 0;
                for (int i = 0; i < drops; i++)
                {
                    target.Life = target.MaxLife = 60;
                    game.AttackStructure(bomber, target);
                    int dealt = 60 - target.Life;
                    if (dealt > 0) { hits++; least = Math.Min(least, dealt); most = Math.Max(most, dealt); }
                }
                double rate = hits / (double)drops, want = Game.BombHitChance(target);
                Check(Math.Abs(rate - want) < 0.035 && least == 6 && most == 14,
                    $"{target.GetType().Name}: {drops} drops hit {rate:P1} (rule {want:P0}), each for {least} to {most}");
            }

            city.Life = city.MaxLife;
            var (bombHit, bombAverage, _) = game.EstimateStructureAttack(bomber, city);
            var (tankHit, _, _) = game.EstimateStructureAttack(tank, city);
            Check(bombHit == 0.95 && bombAverage > 9.5 && bombAverage < 10.5, $"the bomb sight quotes the same rule: hit {bombHit:P0}, about {bombAverage:0.0} damage");

            // One scale for everything that hits a structure: damage goes with Power, whatever carries it
            var armed = new Unit[] { new Army(), new AntiAircraft(), new Fighter(), new Destroyer(), new Tank(), new Artillery(), new Battleship(), new Bomber() };
            var averages = armed.Select(u => { city.Life = city.MaxLife; return (Unit: u, Average: game.EstimateStructureAttack(u, city).AverageDamage); }).ToList();
            bool inOrder = true;
            for (int i = 1; i < averages.Count; i++)
                inOrder &= averages[i].Unit.Attack < averages[i - 1].Unit.Attack || averages[i].Average >= averages[i - 1].Average;
            Check(inOrder && armed.All(u => Game.StructureDamage(50, u) == Math.Max(1, (int)Math.Round(u.Attack * 1.0)))
                  && Math.Abs(averages.Last().Average - averages.First(a => a.Unit is Battleship).Average) < 1e-9,
                "a hit's damage follows Power for every unit, bombs included: " + string.Join(", ", averages.Select(a => $"{a.Unit.GetName()} {a.Average:0.#}")));
            double bomberPerRun = 0.95 * averages.Last().Average, tankPerAttack = Game.StructureHitChance(new Tank(), city) * averages.First(a => a.Unit is Tank).Average;
            Check(bomberPerRun > 3 * tankPerAttack, $"a bombing run on a city is now worth {bomberPerRun:0.0} life on average, against a tank attack's {tankPerAttack:0.0}");
            Check(tankHit < 0.5, $"a tank driving at the same city still fights its defences ({tankHit:P0})");
        }

        private static void MissionFuelWarnings()
        {
            Game game = Plain(120, 8);
            Player me = game.Players[0];
            var city = AddCity(game, 0, 2, 3);
            AddCity(game, 1, 119, 7);
            var bomber = Place(game, new Bomber(), 0, 3, 3);
            var escort = Place(game, new Fighter(), 0, 3, 4);
            var near = new TilePosition(35, 3);   // 32 tiles: 4 rounds out, 5 back
            var far = new TilePosition(59, 3);    // 56 tiles: 7 rounds out, 8 back

            Game.MissionFuel check = game.BomberMissionFuel(bomber, near, me, false);
            Check(check.Returns && check.RoundsNeeded == 9 && check.Fuel == 16 && check.Home == city,
                $"a full bomber 32 tiles from its target comes back: needs {check.RoundsNeeded} rounds of fuel, has {check.Fuel}");

            bomber.Fuel = 6;
            check = game.BomberMissionFuel(bomber, near, me, false);
            Check(!check.Returns && check.RoundsNeeded == 9 && check.Fuel == 6, "the same run on 6 rounds of fuel is a suicide mission");
            Check(game.BomberMissionFuel(bomber, near, me, true).Returns, "with a tanker it is not");
            bomber.Fuel = bomber.MaxFuel;

            Game.MissionFuel bomberFar = game.BomberMissionFuel(bomber, far, me, false);
            Game.MissionFuel escortFar = game.EscortMissionFuel(escort, bomber, far, me, false);
            Check(bomberFar.Returns && !escortFar.Returns && escortFar.RoundsNeeded == 7 && escortFar.Fuel == 6,
                $"escorts are judged separately: at 56 tiles the bomber returns but a fighter with {escortFar.Fuel} rounds cannot fly the {escortFar.RoundsNeeded} out");
            Check(game.EscortMissionFuel(escort, bomber, near, me, false).Returns && game.EscortMissionFuel(escort, bomber, far, me, true).Returns,
                "the fighter is fine on the short run, and on the long one beside a tanker");

            Game nowhere = Plain(40, 6);
            var lost = Place(nowhere, new Bomber(), 0, 3, 3);
            Check(!nowhere.BomberMissionFuel(lost, new TilePosition(10, 3), nowhere.Players[0], false).Returns, "with no base or city to land at, no bomber comes back");

            // The warning against what the engine then does
            bool Flies(int fuel, out int left)
            {
                Game sky = Plain(120, 8);
                var base0 = AddCity(sky, 0, 2, 3);
                AddCity(sky, 1, 119, 7);
                var plane = Place(sky, new Bomber(), 0, 3, 3);
                plane.Fuel = fuel;
                bool predicted = sky.BomberMissionFuel(plane, far, sky.Players[0], false).Returns;
                plane.CurrentOrders.Type = OrderType.BombingRun;
                sky.AddAutomaticOrder(new AutomaticOrder(plane, far, AutomaticOrderType.BombingRun));
                for (int round = 0; round < 30 && plane.Life > 0 && plane.HomeBaseId == -1; round++)
                {
                    RunOrders(sky);
                    if (plane.HomeBaseId != -1) break;
                    sky.NextTurn(); sky.NextTurn();
                    sky.ProductionMessages.Clear();
                }
                left = plane.Fuel;
                bool home = plane.Life > 0 && plane.HomeBaseId == base0.StructureId;
                return predicted == home && home == (fuel >= 15);
            }
            Check(Flies(16, out _) && Flies(15, out _), "flown for real, a bomber the check passes (15 or 16 rounds for a 15-round trip) lands at home");
            Check(Flies(14, out _) && Flies(10, out _), "and one it warns about (14, 10) is lost on the way back");

            // A tanker keeps the formation fuelled
            Game tanked = Plain(120, 8);
            AddCity(tanked, 0, 2, 3);
            var thirsty = Place(tanked, new Bomber(), 0, 3, 3);
            thirsty.Fuel = 2;
            var wing = new Fighter { UnitId = tanked.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), HomeBaseId = -1, Fuel = 1 };
            tanked.Players[0].Units.Add(wing);
            // A real tanker in formation, off the map as the launch leaves it. This check used to set HasTanker with no
            // tanker at all, which is the free-refuelling bug Game.TankerAloft now refuses.
            var fuelTanker = new Tanker { UnitId = tanked.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), HomeBaseId = -1 };
            tanked.Players[0].Units.Add(fuelTanker);
            var run = new AutomaticOrder(thirsty, far, AutomaticOrderType.BombingRun) { HasTanker = true, TankerUnit = fuelTanker };
            run.Escorts.Add(wing);
            tanked.AddAutomaticOrder(run);
            RunOrders(tanked);
            Check(thirsty.Fuel == thirsty.MaxFuel && wing.Fuel == wing.MaxFuel, "a tanker on the mission tops up the bomber and its escorts each round");
        }

        private static void HydrogenBombRules()
        {
            Game game = Plain(30, 8);
            Player me = game.Players[0];
            var home = AddCity(game, 0, 2, 3);
            home.Population = 40;

            bool Refused(string because) =>
                !CivicUpgrades.CanBuyHydrogenBomb(me, home, out string why) && why.Contains(because) && !CivicUpgrades.BuyHydrogenBomb(me, home);

            me.AddResource(ResourceType.Uranium, CivicUpgrades.UraniumCostHydrogenBomb + 1);
            Check(Refused("High Technology"), "the hydrogen bomb cannot be bought without High Technology");
            me.HasHighTechnology = true;
            Check(Refused("Industry"), "nor without Industry at the structure");
            home.HasIndustry = true;
            me.SetResource(ResourceType.Uranium, CivicUpgrades.UraniumCostHydrogenBomb - 1);
            Check(Refused("uranium"), "nor without the uranium");
            me.SetResource(ResourceType.Uranium, CivicUpgrades.UraniumCostHydrogenBomb + 1);
            home.Population = CivicUpgrades.CostHydrogenBomb;
            Check(Refused("populace"), $"nor by a structure that would be emptied ({CivicUpgrades.CostHydrogenBomb} citizens, one must stay)");

            home.Population = 40;
            Check(CivicUpgrades.BuyHydrogenBomb(me, home) && me.HydrogenBombs == 1 && home.Population == 40 - CivicUpgrades.CostHydrogenBomb
                  && me.GetResource(ResourceType.Uranium) == 1,
                $"with all four it is bought for {CivicUpgrades.CostHydrogenBomb} citizens and {CivicUpgrades.UraniumCostHydrogenBomb} uranium");
            me.SetResource(ResourceType.Uranium, 20);
            Check(Refused("already hold"), "a second cannot be bought while the first is unused");

            // Dropped
            var target = AddCity(game, 1, 20, 3);
            var bomber = Place(game, new Bomber(), 0, 19, 3);
            bool always = true;
            for (int i = 0; i < 300; i++)
            {
                target.Life = target.MaxLife = 250;
                always &= game.DropHydrogenBomb(bomber, target).DamageDealt == Game.HydrogenBombDamage;
            }
            Check(always && Game.HydrogenBombDamage == 100, "dropped 300 times it never misses and always does 100 damage");

            target.MaxLife = 60; target.Life = 60;
            var garrison = Place(game, new Army(), 1, 20, 3);
            var order = new AutomaticOrder(bomber, target.Position, AutomaticOrderType.BombingRun) { HydrogenBomb = true };
            me.HydrogenBombs--;   // the window takes it at take-off
            game.AddAutomaticOrder(order);
            RunOrders(game);
            Check(target.Life == 0 && garrison.Life <= 0 && !game.Players[1].Units.Contains(garrison) && bomber.Life > 0,
                "on a bombing run it levels a full-strength city and destroys the unit defending it, with no fight");
            Check(me.HydrogenBombs == 0 && CivicUpgrades.CanBuyHydrogenBomb(me, home, out _), "once it is used the upgrade can be bought again");
        }


        private static void UpkeepAndHomes()
        {
            // A world with one city each, far apart, and a helper that places a unit with a home
            (Game game, Player me, City city) World()
            {
                Game game = Plain(40, 12);
                var city = (City)AddCity(game, 0, 5, 5);
                AddCity(game, 1, 38, 10);
                return (game, game.Players[0], city);
            }
            T Homed<T>(Game game, T unit, int x, int y, Structure home) where T : Unit
            {
                Place(game, unit, 0, x, y);
                unit.HomeStructureId = home?.StructureId ?? -1;
                return unit;
            }
            void Round(Game game) { game.NextTurn(); game.NextTurn(); }

            var (start, me, city) = World();
            var a1 = Homed(start, new Army(), 4, 5, city);
            Homed(start, new Army(), 4, 6, city);
            var tank = Homed(start, new Tank(), 6, 5, city);
            Upkeep.Report report = Upkeep.Assess(me);
            Check(report.Gold == 0 && report.Oil == 0 && report.Units.All(s => s.Supported && s.Home == city),
                "a fresh start (a city, two armies and a tank) costs nothing");

            Homed(start, new Army(), 4, 4, city);
            Check(Upkeep.Assess(me).Gold == 0, "a third army is still kept by the city");
            var fourth = Homed(start, new Army(), 5, 4, city);
            report = Upkeep.Assess(me);
            Check(report.Gold == Upkeep.ArmyGold && !report.For(fourth).Supported, $"a fourth pays {Upkeep.ArmyGold} gold a turn");

            var tank2 = Homed(start, new Tank(), 6, 6, city);
            report = Upkeep.Assess(me);
            Check(report.For(tank).Supported && report.For(tank2).Gold == Upkeep.MechanizedGold && report.For(tank2).Oil == 0,
                $"a second tank pays {Upkeep.MechanizedGold} gold and no oil (a tank takes no oil to build)");

            var fighter = Homed(start, new Fighter(), 7, 5, city);
            var bomber = Homed(start, new Bomber(), 7, 6, city);
            report = Upkeep.Assess(me);
            Check(report.For(fighter).Gold == Upkeep.MechanizedGold && report.For(fighter).Oil == Upkeep.MechanizedOil,
                $"a fighter pays {Upkeep.MechanizedGold} gold and {Upkeep.MechanizedOil} oil");
            Check(report.For(bomber).Supported && !report.For(tank).Supported && Upkeep.CostOf(typeof(Bomber)) == (Upkeep.HeavyGold, Upkeep.HeavyOil),
                $"the city's one machine place goes to the dearest to keep: the bomber ({Upkeep.HeavyGold} gold, {Upkeep.HeavyOil} oil) takes it from the tank");
            Check(Upkeep.ArmyGold < Upkeep.MechanizedGold && Upkeep.MechanizedGold < Upkeep.HeavyGold && Upkeep.MechanizedOil < Upkeep.HeavyOil,
                "foot units cost least to keep, heavy machines most");
            Check(report.Used[city] == (Upkeep.CityArmySlots, Upkeep.CityMechanizedSlots), "the city reports 3 of 3 armies and 1 of 1 machines kept");

            // A base, a mine-built miner, a lost home, a siege
            var fort = start.CreateStructure(typeof(Base), new TilePosition(12, 5), 0);
            me.Structures.Add(fort);
            start.Map.GetTile(fort.Position).Structure = fort;
            var kept = Homed(start, new Army(), 11, 5, fort);
            Homed(start, new Army(), 11, 6, fort);
            var third = Homed(start, new Army(), 13, 5, fort);
            var gun = Homed(start, new Artillery(), 13, 6, fort);
            var miner = Homed(start, new Miner(), 20, 5, null);
            report = Upkeep.Assess(me);
            Check(report.Used[fort] == (2, 0) && !report.For(third).Supported && !report.For(gun).Supported,
                "a base keeps two armies and no machine");
            Check(report.For(miner).Home == null && report.For(miner).Gold == Upkeep.ArmyGold, "a miner built at a mine has no home and pays");

            // Rehoming
            var mover = Homed(start, new Army(), 11, 4, city);       // homed at the full city, standing by the base
            start.DisbandUnit(third);
            Check(start.DisbandUnit(kept) && !me.Units.Contains(kept) && !start.Map.GetTile(new TilePosition(11, 5)).Units.Contains(kept)
                  && Upkeep.Assess(me).Used[fort] == (1, 0),
                "a disbanded unit is gone from the map and its place at home is free");
            bool paysBefore = !Upkeep.Assess(me).For(mover).Supported;
            bool can = start.CanSetHome(mover, out Structure offered, out _);
            start.SetHome(mover);
            Check(paysBefore && can && offered == fort && mover.HomeStructureId == fort.StructureId && Upkeep.Assess(me).For(mover).Supported,
                "a paying unit that rehomes to a base with a free place is kept for nothing");
            Check(!start.CanSetHome(miner, out _, out string farReason) && farReason != null, "a unit away from any city or base cannot rehome there");

            fort.IsUnderFullSiege = true;
            Check(!Upkeep.Assess(me).For(mover).Supported, "a structure under full siege keeps no one");
            fort.IsUnderFullSiege = false;

            me.Structures.Remove(city); start.Players[1].Structures.Add(city); city.OwnerId = 1;
            report = Upkeep.Assess(me);
            Check(report.For(a1).Home == null && !report.For(a1).Supported && report.For(a1).Gold == Upkeep.ArmyGold,
                "units whose home is captured have no home and pay until rehomed");

            // Paying, turn by turn
            var (pay, payer, bank) = World();
            int perGold = (int)Math.Round(1 / Upkeep.ArmyGold);    // how many unsupported armies one gold a turn keeps
            for (int i = 0; i < 3; i++) Homed(pay, new Army(), 3 + i, 3, bank);
            for (int i = 0; i < perGold; i++) Homed(pay, new Army(), 3 + i, 7, bank);
            payer.Gold = 10;
            Round(pay);
            Check(payer.Gold == 10 + 3 - 1, $"{perGold} unsupported armies cost exactly 1 gold a turn (10 + 3 income - 1 = {payer.Gold})");

            var (half, halfPayer, halfBank) = World();
            for (int i = 0; i < 4; i++) Homed(half, new Army(), 3 + i, 3, halfBank);   // one unsupported
            halfPayer.Gold = 10;
            Round(half);
            int afterOne = halfPayer.Gold;
            for (int i = 1; i < perGold; i++) Round(half);
            Check(afterOne == 12 && halfPayer.Gold == 10 + 3 * perGold - 1,
                $"one costs 1 gold every {perGold} turns, taken at the start (10, +3 a turn): {afterOne} after one, {halfPayer.Gold} after {perGold}");

            // Out of gold
            var (broke, poor, town) = World();
            const int horde = 30;                                   // far more than a city's 3 gold can keep
            var tanks = Enumerable.Range(0, horde).Select(i => Homed(broke, new Tank(), 8 + i % 15, 1 + i / 15, null)).ToList();
            foreach (Tank t in tanks) t.MaxLife = t.Life = 3;
            town.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Army), "Army"));
            poor.Gold = 0;
            Round(broke);
            int affordable = (int)Math.Floor(3 / Upkeep.MechanizedGold + 1e-9), short_ = horde - affordable;
            int unpaid = tanks.Count(t => t.UnpaidGold), hurt = tanks.Count(t => t.Life == 2);
            Check(poor.InDeficit && poor.Gold == 0 && unpaid == short_ && hurt == short_,
                $"{horde} homeless tanks on 3 gold of income: {affordable} are paid, {unpaid} go unpaid and each loses 1 life ({hurt} hurt)");
            Check(town.CurrentProductionProgress == 0, "nothing is built while upkeep goes unpaid");
            int warnings = broke.ProductionMessages.Count(m => m.Contains("Upkeep cannot be paid"));
            for (int i = 0; i < 4; i++) Round(broke);
            Check(tanks.All(t => t.Life >= 1) && tanks.Count(t => t.Life == 1) == short_,
                "an unpaid unit is worn down to 1 life and no further");
            Check(warnings == 1 && broke.ProductionMessages.Count(m => m.Contains("Upkeep cannot be paid")) == 1, "the player is told once, when the deficit begins");

            poor.Gold = 200;
            Round(broke);
            Check(!poor.InDeficit && tanks.All(t => !t.IsUnpaid) && town.CurrentProductionProgress > 0
                  && broke.ProductionMessages.Any(m => m.Contains("paid again")),
                "with the bill met again nobody goes unpaid and production resumes");

            // Out of oil
            var (dry, driver, port) = World();
            var ship = Homed(dry, new Destroyer(), 20, 2, null);
            var jet = Homed(dry, new Fighter(), 21, 2, null);
            var armour = Homed(dry, new Tank(), 22, 2, null);
            jet.MaxLife = jet.Life = 2;
            driver.Gold = 200; driver.Oil = 0;
            Round(dry);
            Check(ship.UnpaidOil && ship.MovementPoints == 0, "with no oil a ship cannot move");
            Check(jet.UnpaidOil && jet.MovementPoints == jet.MaxMovementPoints && jet.Life == 1,
                "an aircraft in the air keeps its movement and is worn down instead");
            Check(!armour.IsUnpaid && armour.MovementPoints == armour.MaxMovementPoints, "a tank, which burns no oil, is unaffected");

            // The warning the turn before
            var (tight, saver, vault) = World();
            for (int i = 0; i < horde; i++) Homed(tight, new Tank(), 8 + i % 15, 1 + i / 15, null);
            saver.Gold = (int)Math.Ceiling(horde * Upkeep.MechanizedGold) - 3;
            Round(tight);     // just enough with this turn's income: paid, but next turn cannot be
            bool warned = tight.ProductionMessages.Any(m => m.Contains("will outrun"));
            Round(tight);
            Check(warned && !saver.UpkeepWarned && saver.InDeficit && tight.ProductionMessages.Count(m => m.Contains("will outrun")) == 1,
                "the turn before the stockpile runs out the player is warned, once");

            // Homes for a game saved before there were any
            var (old, veteran, capital) = World();
            var far = old.CreateStructure(typeof(Base), new TilePosition(30, 5), 0);
            veteran.Structures.Add(far);
            var nearCapital = Place(old, new Army(), 0, 6, 6);
            var nearBase = Place(old, new Army(), 0, 29, 6);
            var parked = new Tank { UnitId = old.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1) };
            veteran.Units.Add(parked);
            ((Base)far).MotorPool.Add(parked);
            Upkeep.AssignMissingHomes(old);
            Check(nearCapital.HomeStructureId == capital.StructureId && nearBase.HomeStructureId == far.StructureId && parked.HomeStructureId == far.StructureId,
                "a save from before homes existed gives each unit the structure it is stored in, or its nearest");
            nearBase.HomeStructureId = capital.StructureId;
            Upkeep.AssignMissingHomes(old);
            Check(nearBase.HomeStructureId == capital.StructureId, "and a game that already has homes is left alone");

            // The AI does not build what it cannot keep
            var (lean, _, _) = World();
            Player rival = lean.Players[1];
            Structure rivalCity = rival.Structures[0];
            Check(Upkeep.AiCanSustain(lean, rival, rivalCity, typeof(Army)), "an AI city with free places builds an army");
            // It keeps a share of its income back: with places full, it adds armies only while
            // upkeep leaves AiSavingShare of its 3 gold unspent
            for (int i = 0; i < Upkeep.CityArmySlots; i++) Place(lean, new Army(), 1, 20 + i, 7).HomeStructureId = rivalCity.StructureId;
            rival.Gold = 3;   // enough to build one, no war chest
            int added = 0;
            while (added < 100 && Upkeep.AiCanSustain(lean, rival, rivalCity, typeof(Army)))
            {
                Place(lean, new Army(), 1, 20 + added % 18, 8).HomeStructureId = rivalCity.StructureId;
                added++;
            }
            double spent = Upkeep.Assess(rival).Gold;
            Check(added > 0 && spent <= 3 * (1 - Upkeep.AiSavingShare) + 1e-9 && spent + Upkeep.ArmyGold > 3 * (1 - Upkeep.AiSavingShare) + 1e-9,
                $"an AI with no war chest stops adding armies when upkeep reaches {1 - Upkeep.AiSavingShare:P0} of its income ({added} extra, {spent:0.#} of 3 gold)");

            for (int i = 0; i < 60; i++) { var extra = Place(lean, new Army(), 1, 20 + i % 18, 8 + i / 18); extra.HomeStructureId = rivalCity.StructureId; }
            Place(lean, new Tank(), 1, 36, 8).HomeStructureId = rivalCity.StructureId;   // its one machine place is taken
            rival.Gold = 5;
            Check(!Upkeep.AiCanSustain(lean, rival, rivalCity, typeof(Tank)), "an AI already paying more than it earns, with no reserve, does not add a tank");
            rival.Gold = 1000;
            Check(Upkeep.AiCanSustain(lean, rival, rivalCity, typeof(Tank)), "with a long reserve it does");

            // ...and sheds what it cannot pay for
            rival.Gold = 0;
            var outpost = lean.CreateStructure(typeof(Base), new TilePosition(30, 3), 1);
            rival.Structures.Add(outpost);
            int before = rival.Units.Count;
            int gone = Upkeep.AiBalanceBooks(lean, rival);
            Upkeep.Report books = Upkeep.Assess(rival);
            Check(books.Used[outpost] == (2, 0), "an AI short of money first rehomes paying units to a base with places free");
            Check(gone > 0 && rival.Units.Count == before - gone && Upkeep.TurnsUntilShort(lean, rival) > 1,
                $"then disbands until it can pay next turn's bill ({gone} of {before} units, bill now {books.Gold:0.#} on 4 income)");
        }

        private static void AiLivesWithinItsMeans()
        {
            var settings = new GameSettings { MapType = MapType.Continents, MapSize = 50, NumberOfOpponents = 3, InitialTileSize = 16, Seed = 4711 };
            Game game = Generated(settings);
            Check(game.Players.All(p => p.Units.Count > 0 && p.Units.All(u => u.HomeStructureId == p.Structures[0].StructureId) && Upkeep.Assess(p).Gold == 0),
                "in a generated game every player's starting units are homed at their city and cost nothing");

            int deficitTurns = 0, aiTurns = 0;
            for (int round = 0; round < 60; round++)
            {
                PlayRounds(game, 1);
                foreach (Player p in game.Players.Where(p => p.IsAI && p.Structures.Count > 0))
                {
                    aiTurns++;
                    if (p.InDeficit) deficitTurns++;
                }
            }
            var standing = game.Players.Where(p => p.IsAI && p.Structures.Count > 0).ToList();
            string state = string.Join("; ", standing.Select(p => $"{p.Name}: {p.Units.Count} units, {p.Gold} gold, bill {Upkeep.Assess(p).Gold:0.#}"));
            Check(standing.Count > 0 && deficitTurns <= aiTurns / 10 && standing.All(p => !p.InDeficit),
                $"after 60 rounds the AI players still build and are not stuck in deficit ({deficitTurns} of {aiTurns} AI turns short). {state}");
            Check(standing.Any(p => p.Units.Count > 4), "and they have grown beyond their starting force");
        }


        private static void NewsNetwork()
        {
            Game World()
            {
                var game = new Game(24, 8, 3, 0, 0, 0);
                for (int x = 0; x < 24; x++)
                    for (int y = 0; y < 8; y++)
                        game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Plains;
                game.Players[0].Name = "Commander";
                game.Players[1].Name = "Napoleon";
                game.Players[2].Name = "Caesar";
                return game;
            }
            var random = new Random(11);
            List<string> Read(Game game) => Headlines(game, 0, random);

            // A battle lost, with the winner promoted
            Game game = World();
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Army", SubjectUnit = "Tank", Promotion = "Elite" });
            List<string> news = Read(game);
            Check(news.Count == 1 && news[0].Contains("Emperor Commander has lost a battle to Emperor Napoleon") && news[0].Contains("1 tank lost")
                  && news[0].Contains("Emperor Napoleon's army has been promoted to Elite"),
                $"a lost battle makes one headline naming loser, winner, the unit lost and the promotion: \"{(news.Count > 0 ? news[0] : "")}\"");
            Check(game.News.Count == 0 && Read(game).Count == 0, "and it is read once");

            // The same from a real fight
            CombatResult fight = null;
            Battleship ship = null;
            for (int attempt = 0; attempt < 50 && (fight == null || !fight.AttackerWon); attempt++)
            {
                game = World();
                ship = Place(game, new Battleship(), 0, 3, 3);
                var prey = Place(game, new Sapper(), 1, 4, 3);
                prey.Life = 1;
                fight = game.CalculateCombat(ship, prey, ship.Position);
            }
            news = Read(game);
            Check(fight != null && fight.AttackerWon && fight.News != null && news.Count == 1 && news[0].Contains("Emperor Commander has won a battle against Emperor Napoleon")
                  && news[0].Contains("1 sapper lost"),
                $"a fight the engine resolves reports itself: \"{(news.Count > 0 ? news[0] : "")}\"");

            game = World();
            var loser = Place(game, new Sapper(), 1, 4, 3);
            loser.Life = 1;
            CombatResult broken = null;
            for (int attempt = 0; attempt < 50 && (broken == null || !broken.AttackerWon); attempt++)
            {
                loser.Life = 1;
                game.News.Clear();
                broken = game.CalculateCombat(Place(game, new Battleship(), 0, 3, 3), loser, new TilePosition(3, 3));
            }
            broken.News.Retracted = true;   // what the combat window does when the player breaks off
            Check(Read(game).Count == 0, "a fight the player broke off makes no headline");

            // Several fights between the same two are one story
            game = World();
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Tank" });
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Army" });
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Tank" });
            news = Read(game);
            Check(news.Count == 1 && news[0].Contains("3 battles") && news[0].Contains("2 tanks, 1 army lost"),
                $"three defeats by the same enemy in a turn are told as one: \"{(news.Count > 0 ? news[0] : "")}\"");

            // Fog of war
            game = World();
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 2, ActorUnit = "Tank", SubjectUnit = "Army" });
            Check(Read(game).Count == 0, "a battle between two other powers is not reported");

            // World news, found by comparing with last time
            game = World();
            var mine = AddCity(game, 0, 3, 3);
            var theirs = AddCity(game, 2, 20, 5);
            theirs.CustomName = "Rome";
            var doomed = AddCity(game, 1, 12, 2);
            doomed.CustomName = "Paris";
            game.GatherNews(0);
            Check(Read(game).Count == 0, "the first look only takes stock");

            game.Players[2].Structures.Remove(theirs); game.Players[1].Structures.Add(theirs); theirs.OwnerId = 1;
            game.GatherNews(0);
            news = Read(game);
            Check(news.Count == 1 && news[0].Contains("Rome has fallen") && news[0].Contains("Napoleon") && news[0].Contains("Caesar"),
                $"one power taking another's city is world news: \"{(news.Count > 0 ? news[0] : "")}\"");

            game.Players[1].Structures.Remove(doomed);
            game.Players[2].HasBeenEliminated = true;
            game.GatherNews(0);
            news = Read(game);
            Check(news.Count == 2 && news.Any(n => n.Contains("Paris, held by Emperor Napoleon, has been destroyed")) && news.Any(n => n.Contains("Emperor Caesar has been defeated")),
                "so are a city destroyed and a power eliminated: " + string.Join(" | ", news));
            game.GatherNews(0);
            Check(Read(game).Count == 0, "none of it is reported twice");

            // The human's own troubles
            mine.CustomName = "Carthage";
            mine.IsUnderFullSiege = true;
            game.Players[0].InDeficit = true;
            game.GatherNews(0);
            news = Read(game);
            Check(news.Count == 2 && news.Any(n => n.Contains("Carthage is surrounded")) && news.Any(n => n.Contains("treasury is empty")),
                "a siege of the player's city and an empty treasury are reported: " + string.Join(" | ", news));
            mine.IsUnderFullSiege = false;
            game.Players[0].InDeficit = false;
            game.GatherNews(0);
            news = Read(game);
            Check(news.Count == 2 && news.Any(n => n.Contains("siege of Carthage has been lifted")) && news.Any(n => n.Contains("paying the troops again")),
                "and so is the end of each");

            // A hydrogen bomb, through the engine
            game = World();
            AddCity(game, 0, 2, 3);
            var target = AddCity(game, 1, 20, 3);
            target.CustomName = "Paris";
            var bomber = Place(game, new Bomber(), 0, 19, 3);
            game.AddAutomaticOrder(new AutomaticOrder(bomber, target.Position, AutomaticOrderType.BombingRun) { HydrogenBomb = true });
            RunOrders(game);
            news = Read(game);
            Check(news.Any(n => n.Contains("hydrogen bomb") && n.Contains("Paris") && n.Contains("Emperor Commander")),
                "a hydrogen bomb is a special bulletin: " + string.Join(" | ", news));

            // An aircraft out of fuel
            game = World();
            AddCity(game, 0, 2, 3);
            AddCity(game, 1, 20, 3);
            var jet = Place(game, new Fighter(), 0, 10, 3);
            jet.Fuel = 1;
            game.NextTurn(); game.NextTurn(); game.NextTurn();
            news = Read(game);
            Check(jet.Life <= 0 && news.Any(n => n.Contains("out of fuel")), "an aircraft lost to fuel is reported: " + string.Join(" | ", news));

            // Fluff: after three turns with nothing on the ticker, and not before
            game = World();
            game.TurnNumber = 20;
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Army", SubjectUnit = "Army" });
            bool real = Read(game).Count == 1 && game.LastNewsTurn == 20;
            var quiet = new List<int>();
            for (int turn = 21; turn <= 32; turn++)
            {
                game.TurnNumber = turn;
                List<string> items = Read(game);
                if (items.Count > 0) quiet.Add(turn);
                if (Read(game).Count != 0) quiet.Add(-turn);   // a second look in the same turn must find nothing
            }
            Check(NewsDesk.QuietGap == 3 && real && quiet.SequenceEqual(new[] { 23, 26, 29, 32 }),
                $"after real news on turn 20, fluff runs once three turns have passed with none, and every three after: turns {string.Join(", ", quiet)}");

            game.TurnNumber = 34;
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Army", SubjectUnit = "Army" });
            news = Read(game);
            game.TurnNumber = 35;
            bool heldOff = Read(game).Count == 0;
            game.TurnNumber = 36;
            heldOff &= Read(game).Count == 0;
            game.TurnNumber = 37;
            Check(news.Count == 1 && heldOff && Read(game).Count == 1, "real news restarts the count: no fluff beside it, nor for three turns after");

            Game fresh = World();
            var early = new List<int>();
            for (int turn = 1; turn <= 4; turn++) { fresh.TurnNumber = turn; if (Read(fresh).Count > 0) early.Add(turn); }
            Check(early.SequenceEqual(new[] { 3 }), "a new game's first three turns are quiet before the first item");

            // Quiet turns are reported from the player's own numbers. The user asked for ENN to stop joking: the
            // network's old joke items (QuietItems) are gone, and none of their lines is heard from anyone.
            Check(typeof(NewsDesk).GetMember("QuietItems").Length == 0, "the network's old joke items (QuietItems) are gone");
            Game home = World();
            var carthage = AddCity(home, 0, 3, 3);
            carthage.CustomName = "Carthage";
            Place(home, new Army(), 0, 4, 4);
            Place(home, new Army(), 0, 2, 2);
            Place(home, new Tank(), 0, 4, 2);
            home.Players[0].Gold = 137;
            var fillers = new List<string?>();
            for (int i = 0; i < 300; i++) fillers.Add(NewsDesk.Filler(home, 0, random));
            string Desk(string? f) => NewsDesk.FillerDesks.FirstOrDefault(d => f != null && f.StartsWith(d)) ?? "";
            bool desked = fillers.All(f => f != null && Desk(f).Length > 0);
            bool rotated = fillers.Zip(fillers.Skip(1)).All(p => Desk(p.First) != Desk(p.Second));
            Check(desked && rotated && NewsDesk.FillerDesks.All(d => fillers.Any(f => Desk(f) == d)),
                "a quiet turn's report comes from all five desks (home front, economy, front line, markets, defence), never the same desk twice running");
            Check(fillers.Any(f => f!.StartsWith("ENN economy:") && f.Contains("137 gold")) && fillers.Any(f => f!.Contains("3 units under arms: 2 armies, 1 tank"))
                  && fillers.Any(f => f!.Contains("Carthage, Emperor Commander's only city, is not under siege"))
                  && fillers.Any(f => f!.StartsWith("ENN markets:") && f.Any(char.IsDigit)),
                "and the numbers are the game's own: " + string.Join(" / ", fillers.Distinct().Take(5)));
            string[] jokes = { "chance of artillery", "probably fine", "Left boots", "suspicious", "soup", "pollen count", "badgers", "star stuff", "more tanks", "otters" };
            var heard = new List<string>();
            for (int i = 0; i < 400; i++) heard.Add(NewsDesk.Fluff(home, 0, random).ToString());
            var everyLine = NewsCommentators.All.SelectMany(c => c.Lines.Values.SelectMany(l => l)).ToList();
            Check(heard.All(h => !string.IsNullOrEmpty(h)) && !heard.Concat(everyLine).Any(h => jokes.Any(j => h.Contains(j))),
                "no quiet-turn item, and no commentator's line, is one of the old jokes");
        }


        private static void StartFormRemembers()
        {
            string path = Path.Combine(outputFolder, "start-choices-test.json");
            if (File.Exists(path)) File.Delete(path);

            var plain = StartChoices.Load(path);
            Check(plain.CommanderName == "Commander" && plain.MapSize == 100 && plain.Opponents == 3 && plain.StartingGold == 10,
                "with no file the form's defaults are used");

            var personalities = AIPersonality.LoadPersonalities();
            string second = personalities[1].Name, last = personalities[personalities.Count - 1].Name;
            var chosen = new StartChoices
            {
                CommanderName = "Hannibal", MapType = (int)MapType.Pangea, MapSize = 50, Opponents = 2,
                Difficulty = (int)Difficulty.Hard, Resources = (int)ResourceAbundance.Scarce,
                StartingGold = 25, StartingSteel = 4, StartingOil = 2, TileSize = 16, AnimationDelay = 300,
                Opponent = new List<string> { last, second }
            };
            Check(chosen.Save(path) && File.Exists(path), "the choices are written to their file");
            StartChoices back = StartChoices.Load(path);
            Check(back.ToJson() == chosen.ToJson() && back.CommanderName == "Hannibal" && back.Opponent.SequenceEqual(new[] { last, second }),
                "and read back the same");

            // Through the real form: shown, then read out of the controls again
            var form = new StartGameForm(back, rememberTo: null);
            StartChoices shown = form.CurrentChoices();
            form.Close();
            Check(shown.CommanderName == "Hannibal" && shown.MapType == (int)MapType.Pangea && shown.MapSize == 50 && shown.Opponents == 2
                  && shown.Difficulty == (int)Difficulty.Hard && shown.Resources == (int)ResourceAbundance.Scarce
                  && shown.StartingGold == 25 && shown.StartingSteel == 4 && shown.StartingOil == 2 && shown.TileSize == 16,
                $"the Start form opens showing them: {shown.CommanderName}, map type {shown.MapType}, size {shown.MapSize}, {shown.Opponents} opponents, gold {shown.StartingGold}");
            Check(shown.Opponent[0] == last && shown.Opponent[1] == second, $"including which opponent is in which place ({shown.Opponent[0]}, {shown.Opponent[1]})");

            // From the settings a started game carries
            var settings = new GameSettings { CommanderName = "Scipio", MapSize = 75, NumberOfOpponents = 4, Seed = 99 };
            Check(StartChoices.From(settings).CommanderName == "Scipio" && StartChoices.From(settings).MapSize == 75
                  && !StartChoices.From(settings).ToJson().Contains("99"),
                "a game's settings can be remembered, and the map seed is not among them");

            // A file that cannot be trusted
            File.WriteAllText(path, "{ this is not json");
            Check(StartChoices.Load(path).CommanderName == "Commander", "a damaged file gives the defaults and no error");
            File.WriteAllText(path, "{ \"commanderName\": \"Cato\", \"mapSize\": \"huge\", \"opponents\": 5, \"opponent\": [\"Nobody\", 7] }");
            StartChoices partial = StartChoices.Load(path);
            Check(partial.CommanderName == "Cato" && partial.MapSize == 100 && partial.Opponents == 5,
                "a file with a wrong value keeps what is good and defaults the rest");
            var odd = new StartGameForm(new StartChoices { MapSize = 12345, Opponents = 40, MapType = 99, Opponent = new List<string> { "Nobody", "Nobody" } }, rememberTo: null);
            StartChoices fallback = odd.CurrentChoices();
            odd.Close();
            Check(fallback.MapSize == 100 && fallback.Opponents >= 1 && fallback.Opponents <= 7 && fallback.MapType >= 0 && fallback.Opponent[0] != null,
                "choices the form no longer offers leave its own defaults in place");
            File.Delete(path);
        }


        private static void NewsCommentatorsSpeak()
        {
            var all = NewsCommentators.All;
            Check(all.Count == 4 && all.Select(c => c.Name).SequenceEqual(new[] { "Biff Upton", "Carly Feeble", "Albert Sagen and Mindy Curie", "Gen. George Pattoff (Ret.)" }),
                "ENN has four commentators: " + string.Join("; ", all.Select(c => $"{c.Name}, {c.Title}")));

            var topics = Enum.GetValues(typeof(NewsCommentators.Topic)).Cast<NewsCommentators.Topic>().ToList();
            var random = new Random(5);
            Check(topics.All(t => NewsCommentators.Comment(t, random) != null), "somebody has something to say on every kind of story");
            Check(all.All(c => c.Lines.Count >= 8 && c.Lines.Values.All(lines => lines.Length > 0 && lines.All(l => !string.IsNullOrWhiteSpace(l)))
                              && c.Lines.ContainsKey(NewsCommentators.Topic.HydrogenBomb) && c.Lines.ContainsKey(NewsCommentators.Topic.QuietTurn)),
                "each covers at least eight kinds of story, the hydrogen bomb and the quiet turn among them");

            // Each line is credited to the one who said it
            bool credited = true;
            foreach (var who in all)
                foreach (var pair in who.Lines)
                    foreach (string line in pair.Value)
                    {
                        string remark = null;
                        for (int tries = 0; tries < 400 && (remark == null || !remark.Contains(line)); tries++)
                            remark = NewsCommentators.Comment(pair.Key, random);
                        credited &= remark != null && remark.Contains(line) && remark.StartsWith($"ENN {who.Title} {who.Name}");
                    }
            Check(credited, "every line they have can come up, and comes up credited to its speaker by name and beat");

            string again = null;
            bool repeated = false;
            for (int i = 0; i < 40; i++)
            {
                string remark = NewsCommentators.Comment(NewsCommentators.Topic.BattleLost, random);
                repeated |= remark == again;
                again = remark;
            }
            Check(!repeated, "the same remark is not heard twice running");

            // On air
            Game World()
            {
                var game = new Game(8, 8, 2, 0, 0, 0);
                game.Players[0].Name = "Commander";
                game.Players[1].Name = "Napoleon";
                return game;
            }
            bool Spoke(string headline) => all.Any(c => headline.Contains($"ENN {c.Title} {c.Name}"));
            int Voices(string headline) => all.Count(c => headline.Contains($"ENN {c.Title} {c.Name}"));

            var heard = new HashSet<string>();
            int withComment = 0, most = 0, bombs = 0, bombsCommented = 0;
            bool factsKept = true, oneEach = true;
            for (int turn = 0; turn < 400; turn++)
            {
                Game game = World();
                game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Army", SubjectUnit = "Tank" });
                game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 0, SubjectId = 1, ActorUnit = "Tank", SubjectUnit = "Army" });
                game.Report(new NewsEvent { Kind = NewsKind.SiegeDeclared, SubjectId = 0, Place = "Carthage" });
                game.Report(new NewsEvent { Kind = NewsKind.Deficit, SubjectId = 0 });
                game.Report(new NewsEvent { Kind = NewsKind.AircraftLost, SubjectId = 0, SubjectUnit = "Fighter" });
                List<string> news = Headlines(game, 0, random);
                int spoken = news.Count(Spoke);
                most = Math.Max(most, spoken);
                withComment += spoken;
                oneEach &= news.All(n => Voices(n) <= 1);
                factsKept &= news.Count == 5 && news[0].Contains("Emperor Commander has lost a battle to Emperor Napoleon") && news[0].Contains("1 tank lost")
                             && news.Any(n => n.Contains("Carthage is surrounded"));
                foreach (string n in news)
                    foreach (var c in all)
                        if (n.Contains($"ENN {c.Title} {c.Name}")) heard.Add(c.Name);

                Game blast = World();
                blast.Report(new NewsEvent { Kind = NewsKind.HydrogenBomb, ActorId = 0, SubjectId = 1, Place = "Paris" });
                foreach (string n in Headlines(blast, 0, random)) { bombs++; if (Spoke(n)) bombsCommented++; }
            }
            Check(factsKept, "a comment is added after the headline, which still says what happened");
            Check(most == NewsDesk.MostComments && oneEach, $"no more than {NewsDesk.MostComments} commentators are heard in one turn's news, and one to a headline");
            Check(withComment > 300 && withComment < 800, $"they are heard often but not always ({withComment} comments on 2000 headlines over 400 turns)");
            Check(heard.Count == 4, "over time all four are heard: " + string.Join(", ", heard.OrderBy(n => n)));
            Check(bombs == 400 && bombsCommented == 400, "a hydrogen bomb always brings one of them on");

            // Quiet turns
            int quietVoices = 0, quietFiller = 0;
            for (int i = 0; i < 400; i++)
            {
                Game game = World();
                game.TurnNumber = 30;
                List<string> news = Headlines(game, 0, random);
                if (news.Count == 1 && Spoke(news[0])) quietVoices++; else if (news.Count == 1) quietFiller++;
            }
            Check(quietVoices > 50 && quietFiller > 200 && quietVoices + quietFiller == 400,
                $"a quiet stretch's item is sometimes a commentator's ({quietVoices}) and more often the network's own ({quietFiller})");
        }


        // What ENN said at the commit before the television (75cb364), for the events and seed below, captured from that
        // build. The stories must still print exactly this: the log and the ticker show ToString.
        private static readonly string[] NewsBeforeTelevision =
        {
                "ENN can confirm Emperor Alessi has lost a battle to Emperor Napoleon. 1 tank lost. Emperor Napoleon's army has been promoted to Elite.",
                "ENN has learned Emperor Alessi's unit designated The Old Guard has won a battle against Emperor Napoleon. 1 army lost. ENN humanitarian affairs correspondent Carly Feeble: \"A victory still has a cost. The wounded on both sides need care now.\"",
                "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed. ENN environment correspondent Biff Upton: \"Fallout does not stay where the bomb fell. The wind will carry it over farmland for weeks.\"",
                "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost. ENN military analyst Gen. George Pattoff (Ret.): \"Gravity remains undefeated. It has a perfect record.\"",
                "Reports reaching ENN say Carthage is surrounded. Nothing can get in or out until the siege is broken.",
                "ENN correspondents report Emperor Alessi has lost a battle to Emperor Napoleon. 1 tank lost. Emperor Napoleon's army has been promoted to Elite.",
                "ENN correspondents report Emperor Alessi's unit designated The Old Guard has won a battle against Emperor Napoleon. 1 army lost. ENN military analyst Gen. George Pattoff (Ret.): \"Concentrate your force, hit hard, go home. It is not complicated, which is why so few people manage it.\"",
                "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed. ENN military analyst Gen. George Pattoff (Ret.): \"There is nothing clever to say about that, and I am not going to try.\"",
                "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost. ENN military analyst Gen. George Pattoff (Ret.): \"An expensive way to make a crater. Effective, I will give it that.\"",
                "ENN reports Carthage is surrounded. Nothing can get in or out until the siege is broken.",
                "ENN has learned Emperor Alessi has lost a battle to Emperor Napoleon. 1 tank lost. Emperor Napoleon's army has been promoted to Elite.",
                "ENN reports Emperor Alessi's unit designated The Old Guard has won a battle against Emperor Napoleon. 1 army lost. ENN environment correspondent Biff Upton: \"Shell craters fill with water and spoil good farmland. That ground will need work before it can be planted again.\"",
                "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed. ENN military analyst Gen. George Pattoff (Ret.): \"That is not a military victory. That is the end of the argument for everyone in range.\"",
                "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost. ENN humanitarian affairs correspondent Carly Feeble: \"Anyone near the impact site should be checked for injuries. Debris can fall over a wide area.\"",
                "ENN has learned Carthage is surrounded. Nothing can get in or out until the siege is broken.",
                "ENN has learned Emperor Alessi has lost a battle to Emperor Napoleon. 1 tank lost. Emperor Napoleon's army has been promoted to Elite. ENN environment correspondent Biff Upton: \"The fighting crossed farmland and wetland. Both will take years to recover from the fuel and munitions left behind.\"",
                "ENN reports Emperor Alessi's unit designated The Old Guard has won a battle against Emperor Napoleon. 1 army lost. ENN environment correspondent Biff Upton: \"Whoever holds the field now also holds the clean-up. I hope it is planned for.\"",
                "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed. ENN environment correspondent Biff Upton: \"Nothing living near that site will have survived, and the ground will stay contaminated for decades.\"",
                "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost. ENN science correspondents Albert Sagen and Mindy Curie: Curie: \"A satellite's orbit decays unless it is maintained.\" Sagen: \"This one was not, and gravity did the rest.\"",
                "Reports reaching ENN say Carthage is surrounded. Nothing can get in or out until the siege is broken.",
                "ENN has learned Emperor Alessi has lost a battle to Emperor Napoleon. 1 tank lost. Emperor Napoleon's army has been promoted to Elite. ENN environment correspondent Biff Upton: \"Wrecked vehicles leak oil into the ground where they stand. Those sites will need clearing once it is safe.\"",
                "ENN correspondents report Emperor Alessi's unit designated The Old Guard has won a battle against Emperor Napoleon. 1 army lost.",
                "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed. ENN humanitarian affairs correspondent Carly Feeble: \"This is the worst outcome there is for the people of that area. There is nothing else to say about it.\"",
                "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost. ENN environment correspondent Biff Upton: \"Debris from a fallen satellite can contaminate a wide area. The site should be surveyed before anyone returns to it.\"",
                "ENN can confirm Carthage is surrounded. Nothing can get in or out until the siege is broken.",
                "Reports reaching ENN say Emperor Alessi has lost a battle to Emperor Napoleon. 1 tank lost. Emperor Napoleon's army has been promoted to Elite.",
                "Reports reaching ENN say Emperor Alessi's unit designated The Old Guard has won a battle against Emperor Napoleon. 1 army lost.",
                "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed. ENN science correspondents Albert Sagen and Mindy Curie: Sagen: \"A fusion weapon releases more energy than any conventional explosive.\" Curie: \"The blast is only the start. Fallout follows.\"",
                "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost. ENN science correspondents Albert Sagen and Mindy Curie: Sagen: \"Most of a satellite burns up on reentry.\" Curie: \"Not all of it. What survives strikes the ground at high speed.\"",
                "ENN can confirm Carthage is surrounded. Nothing can get in or out until the siege is broken.",
                "ENN home front: nothing is in production at Carthage, Emperor Alessi's only city.",
                "ENN economy: Emperor Alessi's treasury holds 42 gold. Income is 3 gold a turn against 0.6 in upkeep. Income covers the cost of the forces in the field.",
                "ENN front line: Carthage, Emperor Alessi's only city, is not under siege.",
                "ENN markets: steel trades at 0.67 gold a unit, oil at 1.00, uranium at 5.33.",
                "ENN front line: Carthage, Emperor Alessi's only city, is not under siege.",
                "ENN markets: steel trades at 0.67 gold a unit, oil at 1.00, uranium at 5.33.",
                "ENN military analyst Gen. George Pattoff (Ret.) observes that no shots were fired on the main front today. He suspects a clerical error.",
                "ENN defence desk: Emperor Alessi holds 1 city, with 2 units under arms: 1 army, 1 tank.",
                "ENN economy: Emperor Alessi's treasury holds 42 gold. Income is 3 gold a turn against 0.6 in upkeep. Income covers the cost of the forces in the field.",
                "ENN markets: steel trades at 0.67 gold a unit, oil at 1.00, uranium at 5.33.",
                "ENN home front: nothing is in production at Carthage, Emperor Alessi's only city.",
                "ENN markets: steel trades at 0.67 gold a unit, oil at 1.00, uranium at 5.33.",
                "ENN home front: nothing is in production at Carthage, Emperor Alessi's only city.",
                "ENN front line: Carthage, Emperor Alessi's only city, is not under siege.",
        };

        private static void EnnTelevisionStories()
        {
            // The same game, events and seed as the capture above, and the commentators' and fillers' memory of what
            // they said lately emptied first, since earlier sections fill it
            NewsDesk.ForgetRecent();
            Game World()
            {
                var game = new Game(24, 8, 3, 0, 0, 0);
                for (int x = 0; x < 24; x++)
                    for (int y = 0; y < 8; y++)
                        game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Plains;
                game.Players[0].Name = "Alessi";
                game.Players[1].Name = "Napoleon";
                game.Players[2].Name = "Caesar";
                var home = AddCity(game, 0, 3, 3);
                home.CustomName = "Carthage";
                Place(game, new Army(), 0, 4, 4);
                Place(game, new Tank(), 0, 4, 2);
                game.Players[0].Gold = 42;
                return game;
            }
            var random = new Random(7);
            var stories = new List<NewsStory>();
            for (int round = 0; round < 6; round++)
            {
                Game game = World();
                game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Army", SubjectUnit = "Tank", Promotion = "Elite" });
                game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 0, SubjectId = 1, ActorUnit = "Tank", SubjectUnit = "Army", ActorDesignation = "The Old Guard" });
                game.Report(new NewsEvent { Kind = NewsKind.HydrogenBomb, ActorId = 0, SubjectId = 1, Place = "Paris" });
                game.Report(new NewsEvent { Kind = NewsKind.SatelliteDown, SubjectId = 1, SubjectUnit = "Orbiting Satellite", Place = "Rome", Casualties = 2 });
                game.Report(new NewsEvent { Kind = NewsKind.SiegeDeclared, SubjectId = 0, Place = "Carthage" });
                stories.AddRange(NewsDesk.Compose(game, 0, random));
            }
            for (int quiet = 0; quiet < 14; quiet++)
            {
                Game game = World();
                game.TurnNumber = 30;
                stories.AddRange(NewsDesk.Compose(game, 0, random));
            }
            var said = stories.Select(s => s.ToString()).ToList();
            int differ = Enumerable.Range(0, Math.Min(said.Count, NewsBeforeTelevision.Length)).FirstOrDefault(i => said[i] != NewsBeforeTelevision[i], -1);
            Check(said.Count == NewsBeforeTelevision.Length && differ < 0,
                $"a story's ToString is the one line ENN printed before the television, word for word ({said.Count} stories"
                + (differ >= 0 ? $"; the first to differ, number {differ}: \"{said[differ]}\"" : "") + ")");
            Check(stories.Any(s => s.Remark == null) && stories.Any(s => s.Remark != null && s.Headline.Length == 0) && stories.Any(s => s.Special)
                  && stories.Any(s => s.Remark?.Who == NewsCommentators.Science),
                "and those stories include a headline alone, a quiet turn's commentator with no headline, a special report and the science desk");

            // Who says what
            bool anchorFirst = stories.Where(s => s.Headline.Length > 0).All(s =>
                s.Segments()[0].Speaker == NewsSpeaker.Anchor && s.Segments()[0].Text == (s.Special ? s.Headline.Substring(NewsStory.SpecialMark.Length + 1) : s.Headline));
            Check(anchorFirst, "the anchor reads every headline first, a special report without its \"ENN SPECIAL REPORT.\", which the banner shows");
            var doubleActs = stories.Where(s => s.Remark?.Who == NewsCommentators.Science && s.Remark.Topic != NewsCommentators.Topic.QuietTurn).ToList();
            bool split = doubleActs.Count > 0 && doubleActs.All(s =>
            {
                var turns = s.Segments().Skip(s.Headline.Length > 0 ? 1 : 0).ToList();
                string line = s.Remark!.Line;
                return turns.Count == 2 && turns.Select(t => t.Speaker).OrderBy(t => t).SequenceEqual(new[] { NewsSpeaker.Sagen, NewsSpeaker.Curie })
                       && turns.All(t => line.Contains($"{t.Speaker}: \"{t.Text}\""))
                       && line.IndexOf(turns[0].Speaker + ":", StringComparison.Ordinal) < line.IndexOf(turns[1].Speaker + ":", StringComparison.Ordinal);
            });
            Check(split, $"Sagen and Curie's lines are two segments, one each, in the order they speak ({doubleActs.Count} of their remarks): "
                  + string.Join(" | ", doubleActs.FirstOrDefault()?.Segments().Select(g => $"{g.Speaker}: {g.Text}") ?? Array.Empty<string>()));
            var quoted = stories.Where(s => s.Remark != null && s.Remark.Who != NewsCommentators.Science && s.Remark.Topic != NewsCommentators.Topic.QuietTurn).ToList();
            Check(quoted.Count > 0 && quoted.All(s => s.Segments().Count == 2 && s.Segments()[1].Speaker == s.Remark!.Who.Speaker
                                                     && "\"" + s.Segments()[1].Text + "\"" == s.Remark.Line),
                "any other commentator is one segment in their own voice, the quotation marks taken off for the caption");
            var aside = stories.Where(s => s.Remark?.Topic == NewsCommentators.Topic.QuietTurn && s.Remark.Who != NewsCommentators.Science).ToList();
            Check(aside.Count > 0 && aside.All(s => s.Segments().Count == 1 && s.Segments()[0].Speaker == NewsSpeaker.Anchor && s.Segments()[0].Text == s.ToString()),
                "a quiet turn's line about a commentator (\"... reports that ...\") is read by the anchor, as printed");
            Check(NewsPortraits.OnScreen(NewsSpeaker.Sagen).Length == 2 && NewsPortraits.OnScreen(NewsSpeaker.Curie).Length == 2
                  && new[] { NewsSpeaker.Anchor, NewsSpeaker.Biff, NewsSpeaker.Carly, NewsSpeaker.Pattoff }.All(p => NewsPortraits.OnScreen(p).Length == 1),
                "the science desk is on screen as a pair, everyone else alone");

            // A story put together by hand, printed as the log has always shown it
            var made = new NewsStory
            {
                Headline = "ENN reports Rome has fallen.",
                Remark = new NewsCommentators.Remark { Who = NewsCommentators.Science, Topic = NewsCommentators.Topic.CityFallen, Line = "Sagen: \"One.\" Curie: \"Two.\"" }
            };
            var alone = new NewsStory { Remark = new NewsCommentators.Remark { Who = NewsCommentators.Biff, Topic = NewsCommentators.Topic.QuietTurn, Line = "reports that it rained." } };
            Check(made.ToString() == "ENN reports Rome has fallen. ENN science correspondents Albert Sagen and Mindy Curie: Sagen: \"One.\" Curie: \"Two.\""
                  && alone.ToString() == "ENN environment correspondent Biff Upton reports that it rained."
                  && NewsStory.Read("ENN markets: steady.").ToString() == "ENN markets: steady.",
                $"ToString by hand: \"{made}\" / \"{alone}\"");

            // Captions
            NewsSegment longest = stories.SelectMany(s => s.Segments()).OrderByDescending(g => g.Text.Length).First();
            bool paged = stories.SelectMany(s => s.Segments()).All(g =>
            {
                var pages = EnnTelevision.CaptionPages(g.Text, EnnTelevision.PageRoom(g.Speaker));
                return pages.Count > 0 && pages.All(p => p.Length <= EnnTelevision.PageRoom(g.Speaker) && p.Length > 0) && string.Join(" ", pages) == g.Text;
            });
            var lastWords = EnnTelevision.CaptionPages("No relief effort can match what has happened there. Any survivors will need care for the rest of their lives.", 85);
            Check(paged && EnnTelevision.CaptionPages(longest.Text, EnnTelevision.PageRoom(longest.Speaker)).Count > 1
                  && lastWords.SequenceEqual(new[] { "No relief effort can match what has happened there.", "Any survivors will need care for the rest of their lives." }),
                $"each segment's caption is cut into pages that fit beside the speaker's name and put back together make the words; the longest, {longest.Text.Length} characters, takes "
                + EnnTelevision.CaptionPages(longest.Text, EnnTelevision.PageRoom(longest.Speaker)).Count + " pages; a page ends at the end of a sentence, not one word before it");

            // The cast's portraits
            var cast = Enum.GetValues(typeof(NewsSpeaker)).Cast<NewsSpeaker>().ToList();
            var faults = new List<string>();
            foreach (NewsSpeaker who in cast)
            {
                try
                {
                    var (closed, open) = NewsPortraits.Frames(who);
                    var changed = Enumerable.Range(0, closed.Length).Where(i => closed[i] != open[i]).Select(i => i / NewsPortraits.Size).Distinct().ToList();
                    if (closed.Length != NewsPortraits.Size * NewsPortraits.Size || open.Length != closed.Length) faults.Add($"{who}: not {NewsPortraits.Size}x{NewsPortraits.Size}");
                    else if (changed.Count == 0) faults.Add($"{who}: the two frames are the same");
                    else if (changed.Any(row => row < 14 || row > 20)) faults.Add($"{who}: the open frame changes row {changed.First(r => r < 14 || r > 20)}, away from the mouth");
                    if (closed.Count(p => p >> 24 != 0) < 300) faults.Add($"{who}: hardly anything drawn");
                }
                catch (Exception ex) { faults.Add($"{who}: {ex.Message}"); }
            }
            Check(cast.Count == 6 && faults.Count == 0,
                $"every one of the cast ({string.Join(", ", cast)}) has two whole 32x32 portrait frames that differ only at the mouth"
                + (faults.Count > 0 ? ": " + string.Join("; ", faults) : ""));
            var sets = cast.Select(NewsPortraits.Backdrop).ToList();
            Check(sets.All(b => b.Length == NewsPortraits.SceneWidth * NewsPortraits.SceneHeight && b.All(p => p >> 24 == 0xFF))
                  && Enumerable.Range(0, sets.Count).All(i => Enumerable.Range(0, i).All(j => !sets[i].SequenceEqual(sets[j]))),
                "each speaker has a set of their own behind them, solid edge to edge");
            Check(cast.All(p => !NewsPortraits.Scene(p, true).SequenceEqual(NewsPortraits.Scene(p, false))) && NewsPortraits.Scene(null, false).Length == sets[0].Length,
                "and a shot of each speaking moves the mouth");

            // The setting is kept with the other remembered choices, and the Start form does not lose it
            string path = Path.Combine(outputFolder, "start-choices-television.json");
            var off = new StartChoices { EnnTelevision = false };
            off.Save(path);
            var form = new StartGameForm(StartChoices.Load(path), rememberTo: null!);   // null: remember nothing, as the other form checks do
            bool kept = !StartChoices.Load(path).EnnTelevision && !form.CurrentChoices().EnnTelevision && new StartChoices().EnnTelevision;
            form.Close();
            File.WriteAllText(path, "{ \"ennTelevision\": \"perhaps\" }");
            Check(kept && StartChoices.Load(path).EnnTelevision, "the ENN television setting is remembered (on unless switched off), survives the Start form, and a bad value leaves it on");
        }

        private static void NewsReportsTheGame()
        {
            Game World()
            {
                var game = new Game(24, 8, 3, 0, 0, 0);
                for (int x = 0; x < 24; x++)
                    for (int y = 0; y < 8; y++)
                        game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Plains;
                game.Players[0].Name = "Commander";
                game.Players[1].Name = "Napoleon";
                game.Players[2].Name = "Caesar";
                return game;
            }
            var random = new Random(21);
            // Round() is for two players; these worlds have three
            void FullRound(Game g) { for (int i = 0; i < g.Players.Count; i++) g.NextTurn(); }

            // "Emperor", for every power
            Game game = World();
            game.Players[0].Name = "Alessi";
            Check(NewsDesk.Name(game, 0) == "Emperor Alessi" && NewsDesk.Name(game, 1) == "Emperor Napoleon",
                $"ENN calls every power's leader Emperor: \"{NewsDesk.Name(game, 0)}\", \"{NewsDesk.Name(game, 1)}\"");
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Army" });
            List<string> news = Headlines(game, 0, random);
            Check(news.Count == 1 && news[0].Contains("Emperor Alessi has lost a battle to Emperor Napoleon") && !news[0].Contains("the Commander"),
                "and says it in the headlines: " + string.Join(" / ", news));

            // Every new kind of report makes a headline for the one it is meant for, and is kept from the one who could
            // not know of it. Who hears: human 0; who must not: player 2, apart from the world news.
            var cases = new (NewsEvent Item, bool World, string Says)[]
            {
                (new NewsEvent { Kind = NewsKind.WarReport, Standings = new List<(int, int, int, int, int)> { (0, 3, 1, 2, 1), (1, 2, 0, 3, 0) }, Since = 0 },
                    true, "Emperor Commander holds 3 cities and 1 base; Emperor Napoleon, 2 cities. Emperor Commander leads."),
                (new NewsEvent { Kind = NewsKind.FirstContact, ActorId = 0, SubjectId = 1, Place = "Rome", SeenBy = new List<int>() }, false, "first contact with those of Emperor Napoleon, near Rome"),
                (new NewsEvent { Kind = NewsKind.BaseFounded, SubjectId = 0, Place = "Rome", SeenBy = new List<int>() }, false, "completed a new base near Rome"),
                (new NewsEvent { Kind = NewsKind.BridgeCompleted, SubjectId = 0, SeenBy = new List<int>() }, false, "completed a bridge in open country"),
                (new NewsEvent { Kind = NewsKind.SupplyCut, SubjectId = 0, Place = "Oil Mine", Destination = "Carthage" }, false, "cut the supply line from Emperor Commander's Oil Mine to Carthage"),
                (new NewsEvent { Kind = NewsKind.SupplyRestored, SubjectId = 0, Place = "Oil Mine", Destination = "Carthage" }, false, "Oil Mine to Carthage is open again"),
                (new NewsEvent { Kind = NewsKind.CapitalShipLost, ActorId = 1, SubjectId = 0, ActorUnit = "Submarine", SubjectUnit = "Battleship" }, false, "Emperor Commander has lost a battleship, sunk by Emperor Napoleon's submarine"),
                (new NewsEvent { Kind = NewsKind.TechnologyGained, SubjectId = 1, Technology = "High Technology" }, true, "Intelligence reports reaching ENN say Emperor Napoleon has acquired High Technology"),
                (new NewsEvent { Kind = NewsKind.LossesMilestone, SubjectId = 0, Casualties = 50 }, false, "Emperor Commander has now lost 50 units in battle"),
                (new NewsEvent { Kind = NewsKind.KillsMilestone, SubjectId = 0, Casualties = 100 }, false, "have now destroyed 100 enemy units in battle"),
            };
            foreach (var (item, world, says) in cases)
            {
                Game g = World();
                g.Report(item);
                List<string> told = Headlines(g, 0, random);
                Check(NewsDesk.Reportable(item, 0) && told.Count == 1 && told[0].Contains(says) && NewsDesk.Reportable(item, 2) == world,
                      $"{item.Kind}: {(world ? "news to every power" : "news only to those who could know")}: \"{(told.Count > 0 ? told[0] : "")}\"");
            }
            var newKinds = new[] { NewsKind.WarReport, NewsKind.FirstContact, NewsKind.BaseFounded, NewsKind.BridgeCompleted, NewsKind.SupplyCut, NewsKind.SupplyRestored,
                                   NewsKind.CapitalShipLost, NewsKind.TechnologyGained, NewsKind.LossesMilestone, NewsKind.KillsMilestone };
            Check(newKinds.All(k => cases.Any(c => c.Item.Kind == k)) && Enum.GetValues<NewsKind>().Except(new[] { NewsKind.Battle }).All(k =>
                  {
                      Game g = World();
                      g.Report(new NewsEvent { Kind = k, ActorId = 1, SubjectId = 0, Place = "Rome", SubjectUnit = "Fighter", Technology = "Roads", SeenBy = new List<int> { 0 }, KnownTo = new List<int> { 0 },
                                               Prices = new List<(ResourceType, double, double)> { (ResourceType.Steel, 1, 1) } });
                      return Headlines(g, 0, random).Count == 1;
                  }), "every kind of news, old and new, makes a headline");
            Check(NewsDesk.Reportable(new NewsEvent { Kind = NewsKind.FirstContact, ActorId = 1, SubjectId = 2, SeenBy = new List<int> { 0 } }, 0)
                  && NewsDesk.Reportable(new NewsEvent { Kind = NewsKind.BaseFounded, SubjectId = 1, SeenBy = new List<int> { 0 } }, 0)
                  && !NewsDesk.Reportable(new NewsEvent { Kind = NewsKind.SupplyCut, SubjectId = 1 }, 0)
                  && !NewsDesk.Reportable(new NewsEvent { Kind = NewsKind.LossesMilestone, SubjectId = 1 }, 0),
                "a meeting, or another power's new base, is news to whoever saw it; another power's supply lines and casualties are not");
            Game own = World();
            own.Report(new NewsEvent { Kind = NewsKind.TechnologyGained, SubjectId = 0, Technology = "High Technology" });
            news = Headlines(own, 0, random);
            Check(news.Count == 1 && news[0].Contains("Emperor Commander has completed High Technology") && !news[0].Contains("Intelligence"),
                "the player's own technology is told as theirs, not as intelligence: " + string.Join(" / ", news));

            // Casualties and capital ships, counted from the battles reported, every 50; a fight broken off is not counted
            game = World();
            for (int i = 0; i < Game.MilestoneStep - 1; i++)
                game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Army" });
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Army", Retracted = true });
            game.GatherNews(0);
            bool notYet = !game.News.Any(n => n.Kind == NewsKind.LossesMilestone) && game.Players[0].BattleLosses == Game.MilestoneStep - 1;
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Submarine", SubjectUnit = "Battleship" });
            game.GatherNews(0);
            game.GatherNews(0);
            Check(notYet && game.Players[0].BattleLosses == Game.MilestoneStep && game.Players[1].BattleKills == Game.MilestoneStep
                  && game.News.Count(n => n.Kind == NewsKind.LossesMilestone && n.SubjectId == 0 && n.Casualties == 50) == 1
                  && game.News.Count(n => n.Kind == NewsKind.KillsMilestone && n.SubjectId == 1) == 1,
                $"the {Game.MilestoneStep}th unit lost in battle is a casualty report, and the {Game.MilestoneStep}th destroyed a kills report, each once; a fight broken off does not count");
            Check(game.News.Count(n => n.Kind == NewsKind.CapitalShipLost && n.SubjectId == 0 && n.ActorId == 1 && n.SubjectUnit == "Battleship") == 1,
                "a battleship sunk is its own report");
            game = World();
            game.Report(new NewsEvent { Kind = NewsKind.Battle, SubjectId = 1, OtherId = 0, ActorUnit = "Carrier", SubjectUnit = "Destroyer" });
            game.GatherNews(0);
            news = Headlines(game, 0, random);
            Check(game.Players[0].BattleLosses == 1 && game.Players[1].BattleLosses == 1 && game.Players[0].BattleKills == 1
                  && news.Any(n => n.Contains("Emperor Napoleon and Emperor Commander have fought an engagement")) && news.Any(n => n.Contains("lost a carrier")),
                "a fight both units lost counts for both sides, and the defender hears of it and of its carrier: " + string.Join(" / ", news));

            // First contact, found on the map
            game = World();
            Place(game, new Army(), 0, 5, 3);
            var stranger = Place(game, new Tank(), 1, 9, 3);
            var hidden = Place(game, new Spy(), 2, 4, 3);
            var rome = AddCity(game, 1, 14, 3);
            rome.CustomName = "Rome";
            game.GatherNews(0);
            bool apart = !game.News.Any(n => n.Kind == NewsKind.FirstContact);
            MoveTo(game, stranger, 6, 4);
            game.GatherNews(0);
            NewsEvent? met = game.News.FirstOrDefault(n => n.Kind == NewsKind.FirstContact);
            MoveTo(game, stranger, 9, 3);
            game.GatherNews(0);
            MoveTo(game, stranger, 6, 3);
            game.GatherNews(0);
            Check(apart && met != null && new[] { met.ActorId, met.SubjectId }.OrderBy(i => i).SequenceEqual(new[] { 0, 1 }) && met.Place == null
                  && game.Players[0].HasContacted(1) && game.Players[1].HasContacted(0) && !game.Players[0].HasContacted(2)
                  && game.News.Count(n => n.Kind == NewsKind.FirstContact) == 1,
                "two powers' forces a square apart for the first time is first contact, once; a spy beside them makes none");
            Check(NewsDesk.Reportable(met!, 0) && !NewsDesk.Reportable(met!, 2), "and it is news to those two, not to a third that did not see it");

            // The war report: every ten turns, the cities and bases each power is known to hold, and what has changed
            game = World();
            AddCity(game, 0, 2, 2);
            var paris = AddCity(game, 1, 12, 2);
            paris.CustomName = "Paris";
            AddCity(game, 1, 12, 6);
            AddCity(game, 2, 20, 2);
            var unseen = game.CreateStructure(typeof(Base), new TilePosition(22, 6), 2);
            game.Players[2].Structures.Add(unseen);
            game.Map.GetTile(unseen.Position).Structure = unseen;
            game.TurnNumber = 9;
            game.GatherNews(0);
            bool early = !game.News.Any(n => n.Kind == NewsKind.WarReport);
            game.TurnNumber = 10;
            game.GatherNews(0);
            game.GatherNews(0);
            news = Headlines(game, 0, random);
            string first = news.FirstOrDefault(n => n.StartsWith("ENN war report")) ?? "";
            Check(early && news.Count(n => n.StartsWith("ENN war report")) == 1 && first.Contains("turn 10") && first.Contains("Emperor Napoleon holds 2 cities")
                  && first.Contains("Emperor Caesar, 1 city") && !first.Contains("base") && !first.Contains("Since"),
                $"the war report comes every {Game.WarReportGap} turns, once, and counts no base the player has never seen: \"{first}\"");
            game.Players[1].Structures.Remove(paris); game.Players[0].Structures.Add(paris); paris.OwnerId = 0;
            game.TurnNumber = 20;
            game.GatherNews(0);
            string second = Headlines(game, 0, random).FirstOrDefault(n => n.StartsWith("ENN war report")) ?? "";
            Check(second.Contains("Since turn 10") && second.Contains("Emperor Commander has gained 1 city") && second.Contains("Emperor Napoleon has lost 1 city")
                  && game.LastWarReportTurn == 20 && game.WarReportStandings.Length > 0,
                $"the next says what has changed since: \"{second}\"");

            // Technology: another power's, told as intelligence; the player's own Roads, told at purchase, not twice; and
            // what a power already had at the first look is not news
            game = World();
            game.Players[2].HasRoads = true;
            game.GatherNews(0);
            game.Players[1].HasHighTechnology = true;
            game.Players[0].HasRoads = true;
            game.Report(new NewsEvent { Kind = NewsKind.RoadsOpened, SubjectId = 0 });
            game.GatherNews(0);
            game.GatherNews(0);
            Check(game.News.Count(n => n.Kind == NewsKind.TechnologyGained) == 1 && game.News.Any(n => n.Kind == NewsKind.TechnologyGained && n.SubjectId == 1 && n.Technology == "High Technology"),
                "a power first holding High Technology is reported once; the player's own Roads are not told twice, nor what was held at the first look");

            // A base and a bridge, built by sappers
            game = World();
            var home = AddCity(game, 0, 2, 2);
            home.CustomName = "Carthage";
            var builder = Place(game, new Sapper(), 0, 5, 2);
            builder.StartBuildingBase(builder.Position);
            var engineer = Place(game, new Sapper(), 2, 18, 5);
            engineer.IsBuildingBridge = true; engineer.BuildTarget = new TilePosition(19, 5);
            for (int i = 0; i < 20 && (game.Players[0].Units.Contains(builder) || game.Players[2].Units.Contains(engineer)); i++)
            {
                game.ProcessSapperBuilding(game.Players[0]);
                game.ProcessSapperBuilding(game.Players[2]);
            }
            NewsEvent? founded = game.News.FirstOrDefault(n => n.Kind == NewsKind.BaseFounded);
            NewsEvent? bridged = game.News.FirstOrDefault(n => n.Kind == NewsKind.BridgeCompleted);
            news = Headlines(game, 0, random);
            Check(founded != null && founded.SubjectId == 0 && founded.Place == "Carthage" && bridged != null && bridged.SubjectId == 2
                  && news.Count == 1 && news[0].Contains("Emperor Commander's engineers have completed a new base near Carthage"),
                "a base built is the builder's news, told by the nearest city; another power's bridge out of sight is not: " + string.Join(" / ", news));

            // A supply line cut by a sapper, and open again
            game = World();
            var city = AddCity(game, 0, 2, 2);
            city.CustomName = "Carthage";
            game.Map.GetTile(new TilePosition(9, 2)).Resource = ResourceType.Steel;
            Mine mine = game.BuildMine(Place(game, new Miner(), 0, 9, 2), game.Players[0]);
            AddCity(game, 1, 20, 6);
            FullRound(game);
            TilePosition onLine = mine.SupplyPath[mine.SupplyPath.Count / 2];
            var cutter = Place(game, new Sapper(), 1, onLine.X, onLine.Y);
            cutter.IsDisruptingSupply = true;
            FullRound(game);
            NewsEvent? cutNews = game.News.FirstOrDefault(n => n.Kind == NewsKind.SupplyCut);
            FullRound(game);
            bool once = game.News.Count(n => n.Kind == NewsKind.SupplyCut) == 1;
            cutter.IsDisruptingSupply = false;
            FullRound(game);
            NewsEvent? restored = game.News.FirstOrDefault(n => n.Kind == NewsKind.SupplyRestored);
            Check(cutNews != null && cutNews.SubjectId == 0 && cutNews.Destination == "Carthage" && once && restored != null,
                "a line cut by a sapper is reported at the next round, once, and so is its reopening");

            // Production delivered, for the quiet-turn report
            game = World();
            var works = (City)AddCity(game, 0, 2, 2);
            works.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Army), "Army"));
            works.CurrentProductionProgress = 100000;
            FullRound(game);
            Check(game.DeliveredThisRound(0).Count == 1 && game.DeliveredThisRound(1).Count == 0, "the round's deliveries are recorded for the home front report");
        }


        private static void CivicUpgradesSayWhatTheyDo()
        {
            Game game = Plain(20, 8);
            Player me = game.Players[0];
            var city = (City)AddCity(game, 0, 5, 4);
            AddCity(game, 1, 18, 6);
            city.Population = 400;
            var army = Place(game, new Army(), 0, 4, 4);
            var tank = Place(game, new Tank(), 0, 6, 4);

            double production = city.ProductionBonus, growth = city.GrowthBonus;
            int life = city.MaxLife, vision = city.VisionRange, gold = city.GoldBonus, armyLife = army.MaxLife, tankLife = tank.MaxLife;
            me.AddResource(ResourceType.Steel, 50);

            bool bought = CivicUpgrades.BuyIndustry(city) && CivicUpgrades.BuyFortify(me, city) && CivicUpgrades.BuyWatchtower(me, city)
                          && CivicUpgrades.BuyHousing(city) && CivicUpgrades.BuyTreasury(city)
                          && CivicUpgrades.BuyMilitary1(me, city) && CivicUpgrades.BuyMilitary2(me, city);
            Check(bought, "(set-up) every one-time upgrade can be bought by a rich city");

            Check(CivicUpgrades.EffectIndustry.Contains("12.5%") && Math.Abs(city.ProductionBonus - production - 0.125) < 1e-9,
                $"Industry says \"{CivicUpgrades.EffectIndustry}\" and adds exactly that");
            Check(CivicUpgrades.EffectFortify.Contains("+5") && city.MaxLife == life + 5, $"Fortify says \"{CivicUpgrades.EffectFortify}\" and does");
            Check(CivicUpgrades.EffectWatchtower.Contains("1 tile") && city.VisionRange == vision + 1, $"Watchtower says \"{CivicUpgrades.EffectWatchtower}\" and does");
            Check(CivicUpgrades.EffectHousing.Contains("+0.5") && Math.Abs(city.GrowthBonus - growth - 0.5) < 1e-9, $"Housing says \"{CivicUpgrades.EffectHousing}\" and does");
            Check(CivicUpgrades.EffectTreasury.Contains("+1 gold") && city.GoldBonus == gold + 1, $"Treasury says \"{CivicUpgrades.EffectTreasury}\" and does");
            Check(CivicUpgrades.EffectMilitary1.Contains("+1 life") && CivicUpgrades.EffectMilitary1.Contains("Army") && army.MaxLife == armyLife + 1,
                $"Military I says \"{CivicUpgrades.EffectMilitary1}\" and does");
            Check(CivicUpgrades.EffectMilitary2.Contains("+1 life") && CivicUpgrades.EffectMilitary2.Contains("Tank") && tank.MaxLife == tankLife + 1,
                $"Military II says \"{CivicUpgrades.EffectMilitary2}\" and does");
            Check(CivicUpgrades.EffectRepair.Contains(CivicUpgrades.RepairAmount.ToString()) && CivicUpgrades.EffectHydrogenBomb.Contains(Game.HydrogenBombDamage.ToString()),
                $"Repair and the hydrogen bomb quote the engine's own figures: \"{CivicUpgrades.EffectRepair}\"; \"{CivicUpgrades.EffectHydrogenBomb}\"");

            var every = new[]
            {
                CivicUpgrades.EffectIndustry, CivicUpgrades.EffectFortify, CivicUpgrades.EffectWatchtower, CivicUpgrades.EffectHousing,
                CivicUpgrades.EffectTreasury, CivicUpgrades.EffectMilitary1, CivicUpgrades.EffectMilitary2, CivicUpgrades.EffectHighTechnology,
                CivicUpgrades.EffectHydrogenBomb, CivicUpgrades.EffectConscript, CivicUpgrades.EffectRepair, CivicUpgrades.EffectMissileDefence
            };
            Check(every.All(e => !string.IsNullOrWhiteSpace(e)) && every.Distinct().Count() == 12 && every.All(e => e.Length <= 60),
                "all twelve upgrades have a description, each different and short enough for its button");

            Check(NewsDesk.Welcome("Hannibal") == "Welcome Emperor Hannibal, your future is in your hands. This is ENN."
                  && NewsDesk.Welcome("  ").Contains("Emperor Commander"),
                "ENN's first words in a new game: \"" + NewsDesk.Welcome("Hannibal") + "\"");
        }


        // A city with every prerequisite for the upgrade met (rich) or with nothing to spare (poor), a second
        // city of the same player so Roads has something to join, and an enemy city
        private static (Game game, Player me, City city) CivicWorld(string key, bool rich)
        {
            Game game = Plain(20, 8);
            Player me = game.Players[0];
            var city = (City)AddCity(game, 0, 3, 4);
            AddCity(game, 0, 12, 4);
            AddCity(game, 1, 18, 6);
            Place(game, new Army(), 0, 3, 3);
            Place(game, new Tank(), 0, 4, 3);
            if (!rich) { city.Population = 4; return (game, me, city); }
            city.Population = 400;
            me.AddResource(ResourceType.Steel, 100);
            me.AddResource(ResourceType.Oil, 100);
            me.AddResource(ResourceType.Uranium, 100);
            me.HasMilitary1 = key == "mil2";
            me.HasHighTechnology = key is "hightech2" or "hbomb" or "missiledefence";
            city.HasIndustry = key == "hbomb";
            me.HasRoads = key == "highways";
            if (key == "repair") { city.Life = city.MaxLife - 25; city.LastAttackedTurn = game.TurnNumber - 5; }
            return (game, me, city);
        }

        private static void CivicUpgradeCatalogue()
        {
            string[] all = CivicUpgrades.AllKeys;
            var expected = new[] { "industry", "fortify", "watchtower", "housing", "treasury", "conscript", "repair", "hbomb", "missiledefence",
                                   "mil1", "mil2", "hightech", "hightech2", "market", "roads", "highways" };
            Check(all.Length == 16 && all.Distinct().Count() == 16 && expected.All(all.Contains)
                  && !CivicUpgrades.StructureKeys.Intersect(CivicUpgrades.EmpireKeys).Any(),
                "sixteen upgrades, each listed once, either for a city or base or for the whole empire");
            Check(new[] { "industry", "fortify", "watchtower", "housing", "treasury", "conscript", "repair", "hbomb", "missiledefence" }
                      .All(CivicUpgrades.StructureKeys.Contains),
                "Missile Defence and the hydrogen bomb are with the city or base's own upgrades");

            var texts = all.Select(CivicUpgrades.Describe).ToList();
            Check(texts.All(t => !string.IsNullOrWhiteSpace(t) && t.Length >= 40) && texts.Distinct().Count() == all.Length,
                "every upgrade the window and the Codex show has a paragraph of its own (CivicUpgrades.Describe)");
            Check(all.All(k => !string.IsNullOrWhiteSpace(CivicUpgrades.Name(k)) && !string.IsNullOrWhiteSpace(CivicUpgrades.Icon(k))
                               && !string.IsNullOrWhiteSpace(CivicUpgrades.Effect(k))),
                "and a name, an icon and a one-line effect");
            Check(CivicUpgrades.Describe("fortify").Contains($"{CivicUpgrades.FortifyLife} more")
                  && CivicUpgrades.Describe("industry").Contains($"{CivicUpgrades.IndustryProduction * 100:0.#}%")
                  && CivicUpgrades.Describe("repair").Contains(CivicUpgrades.RepairAmount.ToString()),
                "the paragraphs quote the constants the purchases apply");

            bool offers = true, agree = true, refusedQuietly = true, ownedAfter = true;
            var disagreements = new List<string>();
            foreach (string key in all)
            {
                var (game, me, city) = CivicWorld(key, rich: true);
                CivicUpgrades.CivicOffer offer = CivicUpgrades.Offer(key, me, city, game.TurnNumber);
                offers &= offer.Costs.Length > 0 && offer.Costs[0].Icon == "People"
                          && offer.Costs.SequenceEqual(CivicUpgrades.Costs(key));
                bool bought = CivicUpgrades.Purchase(key, game, me, city).Bought;
                if (offer.CanBuy != bought) { agree = false; disagreements.Add($"{key} rich: offered {offer.CanBuy}, bought {bought}"); }
                bool again = key is "conscript" or "repair";
                if (!again && !CivicUpgrades.Offer(key, me, city, game.TurnNumber).Owned) { ownedAfter = false; disagreements.Add($"{key} not owned after buying"); }

                var poor = CivicWorld(key, rich: false);
                string before = GraphDump.Of(poor.game);
                CivicUpgrades.CivicOffer refused = CivicUpgrades.Offer(key, poor.me, poor.city, poor.game.TurnNumber);
                bool poorBought = CivicUpgrades.Purchase(key, poor.game, poor.me, poor.city).Bought;
                if (refused.CanBuy || refused.Blocked == null || poorBought) { agree = false; disagreements.Add($"{key} poor: offered {refused.CanBuy}, bought {poorBought}"); }
                refusedQuietly &= GraphDump.Of(poor.game) == before;
            }
            Check(offers, "every upgrade has an offer, priced in populace first, as the cost chips show it");
            Check(agree, "an offer is open exactly when the purchase goes through, and gives a reason when it is not"
                         + (disagreements.Count > 0 ? ": " + string.Join("; ", disagreements) : ""));
            Check(ownedAfter, "a one-time upgrade shows as owned once bought");
            Check(refusedQuietly, "a refused purchase changes nothing");

            var (g, p, c) = CivicWorld("industry", rich: true);
            var enemy = g.Players[1].Structures[0];
            Check(CivicUpgrades.Offer("industry", p, enemy, g.TurnNumber).Blocked == "Not your city or base", "another power's city is not for sale");
            Check(CivicUpgrades.Offer("repair", p, c, g.TurnNumber).Blocked == "Not damaged"
                  && CivicUpgrades.Offer("mil2", p, c, g.TurnNumber).Blocked == "Needs Military I first"
                  && CivicUpgrades.Offer("highways", p, c, g.TurnNumber).Blocked == "Needs Roads",
                "the reasons are the structure panel's: \"Not damaged\", \"Needs Military I first\", \"Needs Roads\"");
        }

        // The structure panel's Upg*_Click handlers as they were before the Civic Upgrades window, less the
        // window's own part (AfterUpgrade, ShowNews): the engine calls in order, and the log line
        private static string? OldButton(string key, Game game, Player p, Structure s)
        {
            switch (key)
            {
                case "industry": return CivicUpgrades.BuyIndustry(s) ? $"🏭 Industry built (+{CivicUpgrades.IndustryProduction * 100:0.#}% production)." : null;
                case "fortify": return CivicUpgrades.BuyFortify(p, s) ? "🧱 Fortifications built (+5 max life)." : null;
                case "watchtower": return CivicUpgrades.BuyWatchtower(p, s) ? "🗼 Watchtower built (+1 vision)." : null;
                case "housing": return CivicUpgrades.BuyHousing(s) ? "🏘️ Housing built (+0.5 populace/turn)." : null;
                case "treasury": return CivicUpgrades.BuyTreasury(s) ? "🏦 Treasury built (+1 gold/turn)." : null;
                case "mil1": return CivicUpgrades.BuyMilitary1(p, s) ? "🎖️ Military I researched (+1 Army health, all armies)." : null;
                case "mil2": return CivicUpgrades.BuyMilitary2(p, s) ? "🎖️ Military II researched (+1 Tank health, all tanks)." : null;
                case "hightech": return CivicUpgrades.BuyHighTechnology(p, s) ? "☢️ High Technology researched — uranium deposits are now visible on the map and can be mined." : null;
                case "hightech2": return CivicUpgrades.BuyHighTechnology2(p, s) ? $"🛰️ High Technology 2 researched: repair missions add {Game.RepairRoundsAdvanced} rounds, and Mission Control can bring a satellite down where you choose." : null;
                case "hbomb": return CivicUpgrades.BuyHydrogenBomb(p, s) ? $"☢️ Hydrogen bomb built. Arm it on a bomber's next bombing run: a certain hit for {Game.HydrogenBombDamage} damage." : null;
                case "missiledefence": return CivicUpgrades.BuyMissileDefence(p, s) ? $"🛡 Missile Defence built at {s.GetName()}: it stops {CivicUpgrades.MissileDefenceChance * 100:0}% of enemy ICBMs aimed within {CivicUpgrades.MissileDefenceRange} squares." : null;
                case "market": return CivicUpgrades.BuyMarket(p, s) ? "🏦 Market opened. Use the Market button above the map to trade, or to set what is sold automatically." : null;
                case "roads":
                    if (!CivicUpgrades.BuyRoads(p, s)) return null;
                    Roads.Update(game);
                    game.Report(new NewsEvent { Kind = NewsKind.RoadsOpened, SubjectId = p.PlayerId });
                    return $"🚛 Roads laid between your cities and bases. Your land units pay {Roads.RoadCost:0.##} a square on them, and vehicles can cross mountains by road.";
                case "highways":
                    if (!CivicUpgrades.BuyHighways(p, s)) return null;
                    Roads.Update(game);
                    game.Report(new NewsEvent { Kind = NewsKind.HighwaysOpened, SubjectId = p.PlayerId });
                    return $"🚛 Highways built: road links over {Roads.HighwayDistance} squares long now cost {Roads.HighwayCost:0.##} a square.";
                case "conscript": return CivicUpgrades.Conscript(game, p, s) != null ? "🪖 Conscripted an Army." : null;
                case "repair":
                    int before = s.Life;
                    return CivicUpgrades.Repair(p, s, game.TurnNumber) ? $"🔧 Repairs made: +{s.Life - before} life ({s.Life}/{s.MaxLife})." : null;
            }
            throw new ArgumentException(key);
        }

        private static void CivicPurchaseMatchesOldButtons()
        {
            Check(GraphDump.Of(CivicWorld("roads", true).game) == GraphDump.Of(CivicWorld("roads", true).game),
                "(set-up) two worlds built alike are alike");
            var different = new List<string>();
            bool messages = true, news = true, changed = true;
            foreach (string key in CivicUpgrades.AllKeys)
            {
                var old = CivicWorld(key, rich: true);
                var now = CivicWorld(key, rich: true);
                string fresh = GraphDump.Of(now.game);
                string? said = OldButton(key, old.game, old.me, old.city);
                CivicUpgrades.CivicPurchase result = CivicUpgrades.Purchase(key, now.game, now.me, now.city);
                if (GraphDump.Of(old.game) != GraphDump.Of(now.game)) different.Add(key);
                changed &= GraphDump.Of(now.game) != fresh;
                messages &= said != null && result.Bought && result.Message == said;
                news &= result.ShowNews == (key is "roads" or "highways");
            }
            Check(different.Count == 0, "each of the sixteen leaves the game exactly as its old button did: units, structures, players, tiles (roads) and the news queue"
                                        + (different.Count > 0 ? ": not " + string.Join(", ", different) : ""));
            Check(changed, "and each one changes something (so the comparison is not of two untouched games)");
            Check(messages, "with the old button's log line, word for word");
            Check(news, "and the ticker at once for Roads and Highways only, as before");

            var roads = CivicWorld("roads", rich: true);
            CivicUpgrades.Purchase("roads", roads.game, roads.me, roads.city);
            int laid = 0;
            for (int x = 0; x < roads.game.Map.Width; x++)
                for (int y = 0; y < roads.game.Map.Height; y++)
                    if (roads.game.Map.GetTile(new TilePosition(x, y)).RoadOwnerId == 0) laid++;
            Check(laid > 0 && roads.game.News.Any(n => n.Kind == NewsKind.RoadsOpened),
                $"Roads are laid at once ({laid} squares) and reported to ENN");

            var fire = CivicWorld("repair", rich: true);
            fire.city.LastAttackedTurn = fire.game.TurnNumber;
            string untouched = GraphDump.Of(fire.game);
            CivicUpgrades.CivicPurchase refused = CivicUpgrades.Purchase("repair", fire.game, fire.me, fire.city);
            Check(!refused.Bought && refused.Message == "Repairs cannot be made while the structure is under attack. Wait a round after the last hit."
                  && GraphDump.Of(fire.game) == untouched,
                "a repair under fire is refused with the old warning, and costs nothing");
        }

        private static void VehiclesKeepOffMountains()
        {
            // A ridge of mountains from top to bottom with one pass through it
            Game Ridge(out TilePosition pass)
            {
                Game game = Plain(21, 9);
                for (int y = 0; y < 9; y++)
                    if (y != 7) game.Map.GetTile(new TilePosition(10, y)).Terrain = TerrainType.Mountain;
                pass = new TilePosition(10, 7);
                return game;
            }
            bool Mountain(Game game, TilePosition at) => game.Map.GetTile(at).Terrain == TerrainType.Mountain;

            Game game = Ridge(out TilePosition gap);
            var peak = new TilePosition(10, 2);
            foreach (Unit vehicle in new Unit[] { new Tank(), new Artillery(), new AntiAircraft() })
            {
                Tile mountain = game.Map.GetTile(peak);
                Check(!mountain.CanUnitEnter(vehicle) && mountain.GetMovementCost(vehicle) == double.MaxValue,
                    $"a {vehicle.GetName()} cannot enter a mountain tile, whatever movement it has");
            }
            foreach (Unit walker in new Unit[] { new Army(), new Spy(), new Sapper(), new Miner() })
                Check(game.Map.GetTile(peak).CanUnitEnter(walker) && game.Map.GetTile(peak).GetMovementCost(walker) == 3,
                    $"a {walker.GetName()} still can, for 3 movement");

            Check(game.Map.GetTile(peak).GetAttackCost(new Tank()) == 3 && game.Map.GetTile(peak).GetAttackCost(new Army()) == 3
                  && game.Map.GetTile(new TilePosition(3, 3)).GetAttackCost(new Tank()) == 1,
                "a tank can still attack an enemy on a mountain, for the 3 movement the ground costs");
            game.Map.GetTile(new TilePosition(0, 0)).Terrain = TerrainType.Ocean;
            Check(game.Map.GetTile(new TilePosition(0, 0)).GetAttackCost(new Tank()) == double.MaxValue, "attacking out onto water is no easier than it was");
            game.Map.GetTile(new TilePosition(0, 0)).Terrain = TerrainType.Plains;

            // Routes go round
            var tank = Place(game, new Tank(), 0, 8, 2);
            List<TilePosition> route = game.Map.FindPath(tank.Position, new TilePosition(12, 2), tank);
            Check(route.Count > 0 && !route.Any(p => Mountain(game, p)) && route.Contains(gap),
                $"a tank's route across the ridge goes through the pass, {route.Count - 1} tiles, and touches no mountain");
            var army = Place(game, new Army(), 0, 8, 3);
            List<TilePosition> over = game.Map.FindPath(army.Position, new TilePosition(12, 3), army);
            Check(over.Count - 1 < route.Count - 1 && over.Any(p => Mountain(game, p)), $"an army's goes straight over it, {over.Count - 1} tiles");
            Check(game.Map.FindPath(tank.Position, peak, tank).Count == 0, "a tank has no route onto a mountain at all");

            game.AddAutomaticOrder(tank, new TilePosition(12, 2), AutomaticOrderType.MoveTo);
            bool onMountain = false;
            for (int round = 0; round < 12 && !tank.Position.Equals(new TilePosition(12, 2)); round++)
            {
                RunOrders(game);
                onMountain |= Mountain(game, tank.Position);
                game.NextTurn(); game.NextTurn();
            }
            Check(tank.Position.Equals(new TilePosition(12, 2)) && !onMountain, "sent across, it arrives without ever standing on one");

            // A route planned before the rule, straight over the top
            Game old = Ridge(out _);
            var stale = Place(old, new Tank(), 0, 9, 2);
            var order = new AutomaticOrder(stale, new TilePosition(11, 2), AutomaticOrderType.MoveTo) { PathIndex = 1 };
            order.CurrentPath.AddRange(new[] { new TilePosition(9, 2), new TilePosition(10, 2), new TilePosition(11, 2) });
            old.AddAutomaticOrder(order);
            bool climbed = false;
            for (int round = 0; round < 12 && !stale.Position.Equals(new TilePosition(11, 2)); round++)
            {
                RunOrders(old);
                climbed |= Mountain(old, stale.Position);
                old.NextTurn(); old.NextTurn();
            }
            Check(stale.Position.Equals(new TilePosition(11, 2)) && !climbed,
                "a tank holding an old route over a mountain plans another and still gets there");

            // Placed beside a structure
            Game walled = Plain(9, 9);
            var city = AddCity(walled, 0, 4, 4);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if ((dx != 0 || dy != 0) && !(dx == 1 && dy == 1))
                        walled.Map.GetTile(new TilePosition(4 + dx, 4 + dy)).Terrain = TerrainType.Mountain;
            Check(walled.FindAdjacentEmptyTile(city.Position, new Tank()).Equals(new TilePosition(5, 5)),
                "a tank leaving a city ringed by mountains is put on the one open tile beside it");
            walled.Map.GetTile(new TilePosition(5, 5)).Terrain = TerrainType.Mountain;
            Check(walled.FindAdjacentEmptyTile(city.Position, new Tank()).X == -1 && walled.FindAdjacentEmptyTile(city.Position, new Army()).X != -1,
                "with no open tile it is not put out at all, though an army is");

            // A structure on a mountain has a road in
            Game high = Plain(9, 9);
            high.Map.GetTile(new TilePosition(4, 4)).Terrain = TerrainType.Mountain;
            AddCity(high, 0, 4, 4);
            Check(high.Map.GetTile(new TilePosition(4, 4)).CanUnitEnter(new Tank()), "a city standing on a mountain can still be entered by a tank");
        }


        private static void DestroyedMineIsGoneAtOnce()
        {
            // A bomber beside an enemy mine with 1 life left. The bombs land 70% of the time,
            // so try until they do.
            bool hit = false, cleared = false, unlisted = false;
            for (int attempt = 0; attempt < 60 && !hit; attempt++)
            {
                Game game = Plain(12, 6);
                AddCity(game, 0, 1, 2);
                AddCity(game, 1, 10, 4);
                var site = new TilePosition(6, 2);
                var mine = new Mine(ResourceType.Steel) { StructureId = 900 + attempt, OwnerId = 1, Position = site, Life = 1 };
                game.Players[1].Structures.Add(mine);
                game.Map.GetTile(site).Structure = mine;

                var bomber = Place(game, new Bomber(), 0, 5, 2);
                game.AddAutomaticOrder(new AutomaticOrder(bomber, site, AutomaticOrderType.BombingRun));
                RunOrders(game);
                if (mine.Life > 0) continue;

                hit = true;
                cleared = game.Map.GetTile(site).Structure == null;
                unlisted = !game.Players[1].Structures.Contains(mine);
            }
            Check(hit && cleared && unlisted, "a mine bombed to nothing is off the map and out of its owner's list straight away");

            // The same through a computer player's own turn: whatever it destroys is gone by the end of it
            Game war = Plain(12, 6);
            AddCity(war, 0, 1, 2);
            AddCity(war, 1, 10, 4);
            var dead = new Mine(ResourceType.Oil) { StructureId = 990, OwnerId = 0, Position = new TilePosition(4, 4), Life = 0 };
            war.Players[0].Structures.Add(dead);
            war.Map.GetTile(dead.Position).Structure = dead;
            foreach (Player p in war.Players) p.UpdateVision(war.Map);
            war.CurrentPlayerIndex = 1;
            new AIController(war).ExecuteAITurn(war.Players[1]);
            Check(!war.Players[0].Structures.Contains(dead) && war.Map.GetTile(dead.Position).Structure == null,
                "a mine at 0 life does not outlast a computer player's turn");
        }


        // The computer's attacks are private to AIController; call the one it uses
        private static void AiAttack(Game game, Unit attacker, Unit defender) =>
            typeof(AIController).GetMethod("ExecuteCombat", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .Invoke(new AIController(game), new object[] { attacker, defender, game.Players[attacker.OwnerId] });

        private static Game ThreePowers()
        {
            var game = new Game(12, 6, 3, 0, 0, 0);
            for (int x = 0; x < 12; x++)
                for (int y = 0; y < 6; y++)
                    game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Plains;
            game.TurnNumber = 10;   // past the first rounds, when nobody can be eliminated
            return game;
        }

        private static void RuinedCityFallsToTheWinner()
        {
            // Player 0's city is in ruins, a revealed spy of player 2 stands in it, and player
            // 1's tank attacks the spy. The tank used to move in without taking the city,
            // because the city was not the spy's. Combat is a dice roll, so try until it wins.
            bool won = false, taken = false, unlisted = false, standing = false;
            for (int attempt = 0; attempt < 40 && !won; attempt++)
            {
                Game game = ThreePowers();
                AddCity(game, 0, 1, 1);
                AddCity(game, 2, 10, 4);
                Structure ruin = AddCity(game, 0, 6, 2);
                ruin.Life = 0;
                var spy = Place(game, new Spy { IsRevealed = true }, 2, 6, 2);
                var tank = Place(game, new Tank(), 1, 5, 2);
                AiAttack(game, tank, spy);
                if (game.Players[2].Units.Contains(spy) || !game.Players[1].Units.Contains(tank)) continue;

                won = true;
                taken = ruin.OwnerId == 1 && game.Players[1].Structures.Contains(ruin) && ruin.Life == ruin.MaxLife;
                unlisted = !game.Players[0].Structures.Contains(ruin);
                standing = tank.Position.Equals(ruin.Position);
            }
            Check(won && taken && unlisted && standing,
                "a tank that beats another power's spy in a ruined city moves in and takes the city from its owner");

            // A winner that cannot enter the tile does not take it from where it stands
            bool sank = false, kept = false;
            for (int attempt = 0; attempt < 40 && !sank; attempt++)
            {
                Game game = ThreePowers();
                for (int y = 0; y < 6; y++)
                    for (int x = 7; x < 12; x++) game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Ocean;
                AddCity(game, 0, 1, 1);
                Structure ruin = AddCity(game, 0, 6, 2);
                ruin.Life = 0;
                var army = Place(game, new Army(), 0, 6, 2);
                var battleship = Place(game, new Battleship(), 1, 7, 2);
                AiAttack(game, battleship, army);
                if (game.Players[0].Units.Contains(army)) continue;

                sank = true;
                kept = ruin.OwnerId == 0 && battleship.Position.Equals(new TilePosition(7, 2));
            }
            Check(sank && kept, "a battleship that shells the defender out of a ruined coastal city does not capture it from the sea");
        }

        private static void EliminatedPowerLeavesNothing()
        {
            // Player 2's last army dies to player 1's tank while player 2 still owns a mine.
            // It was marked eliminated with the mine left on the map and in its list.
            bool won = false, gone = false;
            for (int attempt = 0; attempt < 40 && !won; attempt++)
            {
                Game game = ThreePowers();
                AddCity(game, 0, 1, 1);
                AddCity(game, 1, 1, 4);
                var mine = new Mine(ResourceType.Steel) { StructureId = 950 + attempt, OwnerId = 2, Position = new TilePosition(10, 1) };
                game.Players[2].Structures.Add(mine);
                game.Map.GetTile(mine.Position).Structure = mine;
                var army = Place(game, new Army(), 2, 6, 3);
                var tank = Place(game, new Tank(), 1, 5, 3);
                AiAttack(game, tank, army);
                if (game.Players[2].Units.Contains(army)) continue;

                won = true;
                Player out2 = game.Players[2];
                gone = out2.HasBeenEliminated && out2.Structures.Count == 0 && game.Map.GetTile(mine.Position).Structure == null;
            }
            Check(won && gone, "a power whose last unit dies in battle is eliminated, and its mines go with it");

            // The end-of-round sweep follows the same rule
            Game swept = ThreePowers();
            AddCity(swept, 0, 1, 1);
            AddCity(swept, 1, 1, 4);
            var lone = new Mine(ResourceType.Oil) { StructureId = 999, OwnerId = 2, Position = new TilePosition(10, 1) };
            swept.Players[2].Structures.Add(lone);
            swept.Map.GetTile(lone.Position).Structure = lone;
            swept.CheckForEliminatedPlayers();
            Check(swept.Players[2].HasBeenEliminated && swept.Players[2].Structures.Count == 0 && swept.Map.GetTile(lone.Position).Structure == null,
                "a power left with only a mine is eliminated at the end of the round, and the mine is abandoned");
        }

        private static void SteelOilAndTheMarket()
        {
            // ── what things cost ──
            var foot = new[] { typeof(Army), typeof(Miner), typeof(Spy) };
            var machines = UnitProductionOrder.Costs.Keys.Where(t => !foot.Contains(t) && t != typeof(Sapper)).ToList();
            int Cost(Type t, ResourceType r) => UnitProductionOrder.GetCost(t).TryGetValue(r, out int v) ? v : 0;
            Check(foot.All(t => Cost(t, ResourceType.Steel) == 0 && Cost(t, ResourceType.Oil) == 0 && Cost(t, ResourceType.Gold) >= 2),
                "Army, Miner and Spy are paid for in gold alone");
            // The orbital station alone may cost 4 gold: one a player, and the plan's price for the dearest piece
            Check(machines.Count == 21 && machines.All(t => Cost(t, ResourceType.Gold) <= (t == typeof(OrbitalStation) ? 4 : 3) && Cost(t, ResourceType.Steel) >= 3 && Cost(t, ResourceType.Steel) > Cost(t, ResourceType.Gold)),
                "every machine costs more steel than gold, and at most 3 gold (the orbital station 4): " +
                string.Join(", ", new[] { typeof(Tank), typeof(Bomber), typeof(Battleship) }.Select(t => $"{t.Name} {Cost(t, ResourceType.Gold)}g {Cost(t, ResourceType.Steel)}s {Cost(t, ResourceType.Oil)}o")));
            Check(UnitProductionOrder.PointsToBuild(typeof(Army)) == 20 && UnitProductionOrder.PointsToBuild(typeof(Tank)) == 30
                  && UnitProductionOrder.PointsToBuild(typeof(Battleship)) == 90 && new UnitProductionOrder(typeof(Battleship), "Battleship").TotalCost == 90
                  && UnitProductionOrder.Effort.Count == UnitProductionOrder.Costs.Count,
                "build times are what they were (an army 20 points, a tank 30, a battleship 90), not read off the new gold prices");
            Check(!Upkeep.BurnsOil(typeof(Tank)) && !Upkeep.BurnsOil(typeof(Artillery)) && !Upkeep.BurnsOil(typeof(PatrolBoat))
                  && Upkeep.BurnsOil(typeof(Fighter)) && Upkeep.BurnsOil(typeof(Destroyer)) && Upkeep.BurnsOil(typeof(Battleship)),
                "tanks, guns and patrol boats still take no oil to build or to keep; aircraft and warships do");

            // ── steel for walls, towers and repairs ──
            (Game game, Player me, City city) World()
            {
                Game game = Plain(30, 10);
                var city = (City)AddCity(game, 0, 4, 4);
                AddCity(game, 1, 26, 6);
                city.Population = 200;
                return (game, game.Players[0], city);
            }
            var (g, me, home) = World();
            Check(!CivicUpgrades.BuyFortify(me, home) && !CivicUpgrades.BuyWatchtower(me, home) && home.Population == 200,
                "Fortify and Watchtower are refused without steel, and take no populace when they are");
            me.Steel = 20;
            home.Life = 10;
            bool built = CivicUpgrades.BuyFortify(me, home) && CivicUpgrades.BuyWatchtower(me, home) && CivicUpgrades.Repair(me, home, g.TurnNumber + 5);
            Check(built && me.Steel == 20 - CivicUpgrades.SteelCostFortify - CivicUpgrades.SteelCostWatchtower - CivicUpgrades.SteelCostRepair,
                $"with it they cost {CivicUpgrades.SteelCostFortify} and {CivicUpgrades.SteelCostWatchtower} steel, and a repair {CivicUpgrades.SteelCostRepair}");
            me.Steel = 0;
            home.Life = 10;
            Check(!CivicUpgrades.Repair(me, home, g.TurnNumber + 5) && home.Life == 10, "a repair is refused without steel");

            // ── the market ──
            (g, me, home) = World();
            Player rival = g.Players[1];
            me.Steel = 200;
            Check(!Market.CanSell(g, me, ResourceType.Steel, 10, out string why) && why.Contains("no Market") && Market.Sell(g, me, ResourceType.Steel, 10) == 0 && me.Steel == 200,
                "nothing can be sold without the Market upgrade");
            Check(CivicUpgrades.BuyMarket(me, home) && me.HasMarket && home.Population == 200 - CivicUpgrades.CostMarket && !CivicUpgrades.BuyMarket(me, home),
                $"the Market is bought once, for {CivicUpgrades.CostMarket} populace");

            // Scarcity. Two players; the market opens with 20 steel.
            double Supply() => Market.Supply(g, ResourceType.Steel);
            double plenty = Market.SellPrice(g, ResourceType.Steel);
            Check(Supply() == (200 + Market.OpeningStock) / 2.0 && Math.Abs(plenty - 0.5 * 80 / (40 + 110)) < 1e-9,
                $"a price follows what the world holds per player: 110 steel each makes it {plenty:0.000} gold");
            me.Steel = 20;
            double normal = Market.SellPrice(g, ResourceType.Steel);
            me.Steel = 0; g.MarketPool[ResourceType.Steel] = 0;
            double none = Market.SellPrice(g, ResourceType.Steel);
            me.Steel = 1000000;
            double glut = Market.SellPrice(g, ResourceType.Steel);
            Check(none > normal && normal > plenty && plenty > glut && none == 0.5 * Market.MostScarce && Math.Abs(glut - 0.5 * Market.LeastScarce) < 1e-9,
                $"scarcer is dearer: {none:0.00} with none in the world, {normal:0.00} with a little, {plenty:0.00} with plenty, never under {glut:0.00}");
            Check(Market.SellPrice(g, ResourceType.Uranium) > Market.SellPrice(g, ResourceType.Oil) && Market.SellPrice(g, ResourceType.Gold) == 0,
                "uranium is worth far more than oil, and gold is not traded");

            // Selling
            me.Steel = 200; g.MarketPool[ResourceType.Steel] = Market.OpeningStock; me.Gold = 0;
            double before = Market.SellPrice(g, ResourceType.Steel);
            double value = Market.Sell(g, me, ResourceType.Steel, 100);
            Check(me.Steel == 100 && g.MarketStock(ResourceType.Steel) == Market.OpeningStock + 100 && Math.Abs(value - before * 100) < 1e-9
                  && me.Gold == (int)Math.Floor(value) && Market.SellPrice(g, ResourceType.Steel) == before,
                $"selling 100 steel moves it to the market for {value:0.##} gold; the price does not move, since nothing left the world");
            double carried = value - Math.Floor(value);
            Market.Sell(g, me, ResourceType.Steel, 4);
            Check(me.Gold == (int)Math.Floor(value + before * 4 + 1e-9) && carried > 0, "fractions of a gold from small sales add up and are not lost");
            Check(!Market.CanSell(g, me, ResourceType.Steel, 5000, out _), "you cannot sell what you have not got");

            // Buying
            me.Gold = 50; me.Oil = 0;
            int price = Market.CostToBuy(g, ResourceType.Oil, 10);
            Check(price == (int)Math.Ceiling(Market.BuyPrice(g, ResourceType.Oil) * 10 - 1e-9) && Market.BuyPrice(g, ResourceType.Oil) == Market.SellPrice(g, ResourceType.Oil) * Market.BuySpread,
                $"buying costs {Market.BuySpread:0.#} times the selling price, in whole gold: 10 oil for {price}");
            Check(Market.Buy(g, me, ResourceType.Oil, 10) && me.Oil == 10 && me.Gold == 50 - price && g.MarketStock(ResourceType.Oil) == Market.OpeningStock - 10,
                "bought oil comes out of the market's stock");
            Check(!Market.CanBuy(g, me, ResourceType.Oil, 11, out string noStock) && noStock.Contains("holds only"), "the market cannot sell more than it holds");
            me.Gold = 0;
            Check(!Market.CanBuy(g, me, ResourceType.Oil, 1, out string noGold) && noGold.Contains("gold"), "nor to a player without the gold");

            double held = Market.SellPrice(g, ResourceType.Steel);
            me.Steel -= 80;   // built into tanks
            Check(Market.SellPrice(g, ResourceType.Steel) > held, "using a resource up is what makes it scarcer and dearer");

            // The market sells on
            (g, me, home) = World();
            g.MarketPool[ResourceType.Steel] = 1020;
            g.MarketPool[ResourceType.Oil] = Market.OpeningStock;
            Market.Settle(g);
            Check(g.MarketStock(ResourceType.Steel) == 1020 - 100 && g.MarketStock(ResourceType.Oil) == Market.OpeningStock,
                $"each round the market sells on {Market.SoldOnEachRound:P0} of what it holds above its opening stock, so a glut does not last for ever");
            for (int i = 0; i < 200; i++) Market.Settle(g);
            Check(g.MarketStock(ResourceType.Steel) == Market.OpeningStock, "and it never runs itself below what it opened with");

            // ── the automatic rule ──
            (g, me, home) = World();
            me.HasMarket = true;
            me.Steel = 100; me.Oil = 100; me.Gold = 0;
            me.MarketCeiling[ResourceType.Steel] = 40;
            double expected = Market.SellPrice(g, ResourceType.Steel) * 60;
            g.NextTurn(); g.NextTurn();
            Check(me.Steel == 40 && me.Oil == 100 && me.Gold == 3 + (int)Math.Floor(expected + 1e-9),
                $"with a ceiling of 40, the 60 steel over it is sold at the start of the turn (for {expected:0.#} gold); oil, with no ceiling, is left alone");
            Check(g.ProductionMessages.Any(m => m.Contains("Market: sold 60 steel for")), "and the player is told what was sold");
            g.NextTurn(); g.NextTurn();
            Check(me.Steel == 40 && g.ProductionMessages.Count(m => m.Contains("Market: sold")) == 1, "with nothing over the ceiling nothing is sold and nothing is said");

            var (h, broke, _) = World();
            broke.HasMarket = true;
            for (int i = 0; i < 30; i++) Place(h, new Tank(), 0, 6 + i % 15, 1 + i / 15);   // homeless: far more upkeep than a city's gold
            broke.Gold = 0; broke.Steel = 600;
            broke.MarketCeiling[ResourceType.Steel] = 0;
            h.NextTurn(); h.NextTurn();
            Check(!broke.InDeficit && broke.Steel == 0, "the surplus is sold before the troops are paid, so it can meet the bill");

            // ── the computer players ──
            (g, me, home) = World();
            rival = g.Players[1];
            rival.HasMarket = true;
            Market.AiSetCeilings(rival);
            Check(rival.MarketCeiling[ResourceType.Steel] == Market.AiCeiling(ResourceType.Steel) && rival.MarketCeiling.Count == Market.Traded.Length,
                "a computer player with a market sets a ceiling for each resource");
            rival.Gold = 100; rival.Steel = 0; rival.Oil = 50;
            Market.AiBuyShortfalls(g, rival);
            Check(rival.Steel > 0 && rival.Oil == 50 && rival.Gold < 100, $"short of steel with gold to spare, it buys some ({rival.Steel}) and leaves the oil it has enough of");
            rival.Gold = 20; rival.Steel = 0;
            Market.AiBuyShortfalls(g, rival);
            Check(rival.Steel == 0 && rival.Gold == 20, "it does not spend its last gold on it");

            // ── Market Watch ──
            (g, me, home) = World();
            g.TurnNumber = 10;
            g.GatherNews(0);
            List<string> news = Headlines(g, 0, new Random(2));
            bool quietAtFirst = !news.Any(n => n.Contains("Market Watch"));
            g.Players[1].Steel = 600;                    // a glut
            g.TurnNumber = 12;
            g.GatherNews(0);
            bool tooSoon = !Headlines(g, 0, new Random(2)).Any(n => n.Contains("Market Watch"));
            g.TurnNumber = 10 + Game.MarketWatchGap;
            g.GatherNews(0);
            news = Headlines(g, 0, new Random(2));
            string watch = news.FirstOrDefault(n => n.Contains("Market Watch")) ?? "";
            Check(quietAtFirst && tooSoon && watch.StartsWith("ENN Market Watch: steel ") && watch.Contains("down") && watch.Contains("Oil") && watch.Contains("steady") && watch.Contains("Uranium"),
                $"ENN reports when a price has moved, and no sooner than {Game.MarketWatchGap} turns after the last: \"{watch}\"");
            g.TurnNumber += Game.MarketWatchGap;
            g.GatherNews(0);
            Check(!Headlines(g, 0, new Random(2)).Any(n => n.Contains("Market Watch")), "with prices unmoved since, it says nothing more");
        }


        private static void GunsAgainstWalls()
        {
            Game game = Plain(30, 8);
            var city = AddCity(game, 0, 15, 4);
            AddCity(game, 1, 28, 6);
            var fort = game.CreateStructure(typeof(Base), new TilePosition(20, 4), 0);
            game.Players[0].Structures.Add(fort);

            double tankOnCity = Game.StructureHitChance(new Tank(), city), gunOnCity = Game.StructureHitChance(new Artillery(), city);
            double shipOnCity = Game.StructureHitChance(new Battleship(), city), armyOnCity = Game.StructureHitChance(new Army(), city);
            Check(armyOnCity < tankOnCity && tankOnCity < gunOnCity && gunOnCity < shipOnCity && tankOnCity > 0.4 && tankOnCity < 0.5 && armyOnCity < 0.2,
                $"more Power lands more often on a full-strength city: Army {armyOnCity:P0}, Tank {tankOnCity:P0}, Artillery {gunOnCity:P0}, Battleship {shipOnCity:P0}");
            Check(Game.StructureHitChance(new Tank(), fort) > tankOnCity, "a base's lower walls are easier to hit than a city's");
            city.Life = city.MaxLife / 4;
            Check(Game.StructureHitChance(new Tank(), city) > tankOnCity, "and a battered city easier than a whole one");
            city.Life = city.MaxLife;
            Check(Game.StructureHitChance(new Sapper(), city) == 0 && Game.StructureHitChance(new Transport(), city) == 0, "an unarmed unit cannot hit at all");

            Check(Game.StructureDamage(1, new Tank()) == 3 && Game.StructureDamage(100, new Tank()) == 7
                  && Game.StructureDamage(1, new Artillery()) == 5 && Game.StructureDamage(100, new Artillery()) == 11
                  && Game.StructureDamage(100, new Battleship()) == 14 && Game.StructureDamage(1, new Army()) == 1 && Game.StructureDamage(100, new Army()) == 1,
                "a hit does 0.6 to 1.4 times the attacker's Power: a Tank 3 to 7, Artillery 5 to 11, a Battleship up to 14, an Army 1");

            // Fought for real
            const int attacks = 6000;
            var enemyTank = Place(game, new Tank(), 1, 14, 4);
            int hits = 0, least = int.MaxValue, most = 0;
            long total = 0;
            for (int i = 0; i < attacks; i++)
            {
                city.Life = city.MaxLife;
                int dealt = city.MaxLife - (game.AttackStructure(enemyTank, city).DamageDealt > 0 ? city.Life : city.MaxLife);
                if (dealt > 0) { hits++; total += dealt; least = Math.Min(least, dealt); most = Math.Max(most, dealt); }
            }
            double rate = hits / (double)attacks, each = total / (double)Math.Max(1, hits);
            city.Life = city.MaxLife;   // the last attack may have landed; the odds wanted are for a whole city
            var (predicted, average, top) = game.EstimateStructureAttack(enemyTank, city);
            // 6000 trials at 45% vary by about 0.6 of a point (one standard deviation); 0.035 is over five of those
            Check(Math.Abs(rate - tankOnCity) < 0.035 && least == 3 && most == 7 && Math.Abs(each - average) < 0.15 && predicted == tankOnCity && top == 7,
                $"{attacks} tank attacks on a full city: {rate:P1} landed (rule {tankOnCity:P0}), for {least} to {most}, {each:0.0} on average; the odds shown before an attack say the same");
            Check(rate * each > 1.8, $"which is {rate * each:0.0} life an attack on average (it was about 0.2), enough to bring a city of {city.MaxLife} down");

            // The player is told as it goes
            game.ProductionMessages.Clear();
            city.Life = city.MaxLife;
            int rounds = 0;
            while (city.Life > 0 && rounds < 400) { game.AttackStructure(enemyTank, city); rounds++; }
            var said = game.ProductionMessages.ToList();
            Check(said.Count(m => m.Contains("has lost half its defences")) == 1 && said.Count(m => m.Contains("is close to falling")) <= 1
                  && said.Count(m => m.Contains("has no defences left")) == 1,
                $"worn down to nothing in {rounds} attacks, the owner is warned at half, at a quarter and at none, once each");
            int order = said.FindIndex(m => m.Contains("half its defences")), last = said.FindIndex(m => m.Contains("no defences left"));
            Check(order >= 0 && last > order, "in that order");

            game.ProductionMessages.Clear();
            Structure theirs = game.Players[1].Structures[0];
            var myTank = Place(game, new Tank(), 0, 27, 6);
            while (theirs.Life > 0) game.AttackStructure(myTank, theirs);
            Check(game.ProductionMessages.Count == 0, "a computer player's city falling says nothing to the human by this route");
        }


        private static void ArtStyleRules()
        {
            // Every size the player can reach in Pixel style is a whole multiple of the 16-pixel source,
            // whether it comes from a zoom step, the Start form or an old save
            var reachable = new HashSet<int>();
            foreach (int start in new[] { 8, 16, 20, 24, 32, 40, 48, 56, 64, 72 })
            {
                int size = Art.Snap(start, ArtStyle.Pixel);
                reachable.Add(size);
                for (int i = 0; i < 6; i++) { size = Art.Snap(size + Art.ZoomStep(ArtStyle.Pixel), ArtStyle.Pixel); reachable.Add(size); }
                for (int i = 0; i < 6; i++) { size = Art.Snap(size - Art.ZoomStep(ArtStyle.Pixel), ArtStyle.Pixel); reachable.Add(size); }
            }
            Check(reachable.SetEquals(new[] { 16, 32, 48, 64 }), "in Pixel style the only zoom levels are 16, 32, 48 and 64");
            Check(Art.Snap(24, ArtStyle.Pixel) == 32 && Art.Snap(40, ArtStyle.Pixel) == 48 && Art.Snap(56, ArtStyle.Pixel) == 64,
                "a size between two pixel levels goes to the nearer, halfway going up");
            Check(Art.Snap(24, ArtStyle.Classic) == 24 && Art.Snap(40, ArtStyle.Classic) == 40, "Classic style keeps every size it had");

            // The style is remembered with the Start form, and a number it does not know is Classic
            var choices = new StartChoices { ArtStyle = (int)ArtStyle.Pixel };
            Check(StartChoices.FromJson(choices.ToJson()).ArtStyle == (int)ArtStyle.Pixel, "the art style is remembered");
            Check(StartChoices.FromJson("{ \"artStyle\": 9 }").ArtStyle == (int)ArtStyle.Pixel
                  && StartChoices.FromJson("{ }").ArtStyle == (int)ArtStyle.Pixel
                  && new StartChoices().ArtStyle == (int)ArtStyle.Pixel,
                "Pixel is the default: a first run, a file from before art styles, or an unknown style");
            Check(StartChoices.FromJson(new StartChoices { ArtStyle = (int)ArtStyle.Classic }.ToJson()).ArtStyle == (int)ArtStyle.Classic,
                "a player who chose Classic keeps it");
        }

        // A picture the check needs; its absence is reported by the check that every piece has one
        private static System.Windows.Media.Imaging.BitmapSource Needed(System.Windows.Media.Imaging.BitmapSource? picture) =>
            picture ?? throw new InvalidOperationException("a pixel picture is missing");

        private static void ClassicUnitSprites()
        {
            string iconsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Empire_Icons");
            string unitsFolder = Path.Combine(iconsFolder, "Units");
            string veteranFolder = Path.Combine(iconsFolder, "Veteran");

            var unitTypes = typeof(Unit).Assembly.GetTypes()
                .Where(t => typeof(Unit).IsAssignableFrom(t) && !t.IsAbstract && t != typeof(SatelliteRepairMission))
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .ToList();

            var unmapped = new List<string>();
            var missingNormal = new List<string>();
            var missingVeteran = new List<string>();

            foreach (Type type in unitTypes)
            {
                string? fileName;
                if (typeof(Satellite).IsAssignableFrom(type))
                {
                    var sample = (Satellite)Activator.CreateInstance(type)!;
                    fileName = sample.HoldsStation ? "GeosynchronousSatellite" : "OrbitingSatellite";
                }
                else if (!MapRenderer.IconFileNameMap.TryGetValue(type.Name, out fileName) || string.IsNullOrWhiteSpace(fileName))
                {
                    unmapped.Add(type.Name);
                    continue;
                }

                if (!File.Exists(Path.Combine(unitsFolder, $"{fileName}.png")))
                    missingNormal.Add($"{type.Name} (Units/{fileName}.png)");

                if (!File.Exists(Path.Combine(veteranFolder, $"{fileName}.png")))
                    missingVeteran.Add($"{type.Name} (Veteran/{fileName}.png)");
            }

            Check(unmapped.Count == 0,
                "every non-satellite unit type is mapped in MapRenderer.IconFileNameMap"
                + (unmapped.Count > 0 ? ": missing " + string.Join(", ", unmapped) : ""));
            Check(missingNormal.Count == 0,
                "every unit type has a normal picture in the output folder"
                + (missingNormal.Count > 0 ? ": missing " + string.Join(", ", missingNormal) : ""));
            Check(missingVeteran.Count == 0,
                "every unit type has a veteran picture in the output folder"
                + (missingVeteran.Count > 0 ? ": missing " + string.Join(", ", missingVeteran) : ""));
        }

        private static void PixelArtPictures()
        {
            List<string> problems = PixelArt.Problems();
            Check(PixelArt.Available && problems.Count == 0,
                "sprites.json and its sheets are read, and every frame is a picture inside its sheet" + (problems.Count > 0 ? ": " + problems[0] : ""));

            // Every kind of piece has a picture, so a new unit type cannot quietly draw blank
            var pieceTypes = typeof(Unit).Assembly.GetTypes()
                .Where(t => typeof(Unit).IsAssignableFrom(t) && !t.IsAbstract && t != typeof(SatelliteRepairMission)).Select(t => t.Name).ToList();
            var missing = pieceTypes.Where(name => PixelArt.Unit(name, 0) == null)
                .Concat(new[] { "City", "Base", "Mine" }.Where(name => PixelArt.Structure(name, 0) == null)).ToList();
            Check(missing.Count == 0, "every unit type and every structure has a pixel picture" + (missing.Count > 0 ? ": none for " + string.Join(", ", missing) : ""));

            // Owner colour: two owners differ on the paint and nowhere else
            uint[] Pixels(System.Windows.Media.Imaging.BitmapSource picture)
            {
                var pixels = new uint[picture.PixelWidth * picture.PixelHeight];
                picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
                return pixels;
            }
            uint[] blue = Pixels(Needed(PixelArt.Unit("Tank", 0))), red = Pixels(Needed(PixelArt.Unit("Tank", 1))), blueAgain = Pixels(Needed(PixelArt.Unit("Tank", 0)));
            int differ = blue.Zip(red).Count(p => p.First != p.Second);
            Check(differ > 10 && differ < blue.Count(p => (p >> 24) != 0), "a tank is painted in its owner's colour, its outline and tracks are not");
            Check(blue.SequenceEqual(blueAgain), "the same owner always gets the same picture");
            Check(blue.Zip(red).All(p => (p.First >> 24) == (p.Second >> 24)), "recolouring never changes the shape");

            // The made-up idle frame is the picture one source pixel higher
            uint[] still = Pixels(Needed(PixelArt.Unit("Army", 0, 0))), raised = Pixels(Needed(PixelArt.Unit("Army", 0, 1)));
            Check(Enumerable.Range(0, 15 * 16).All(i => raised[i] == still[i + 16]), "an idle frame lifts the piece by one pixel");
            Check(Pixels(Needed(PixelArt.Unit("Army", 0, 2))).SequenceEqual(still), "frames wrap round");

            // Pixel scaling enlarges by whole numbers only
            var cache = new SpriteCache(pixel: true);
            var doubled = cache.Get(Needed(PixelArt.Unit("Tank", 0)), 32, 32);
            bool blocks = doubled.Width == 32 && doubled.Height == 32;
            for (int y = 0; blocks && y < 32; y += 2)
                for (int x = 0; blocks && x < 32; x += 2)
                {
                    int at = (y * 32 + x) * 4;
                    for (int k = 0; k < 4; k++)
                        blocks &= doubled.Pixels[at + k] == doubled.Pixels[at + 4 + k] && doubled.Pixels[at + k] == doubled.Pixels[at + 32 * 4 + k];
                }
            Check(blocks, "a 16-pixel piece in a 32-pixel tile is drawn as 2x2 blocks of its pixels");
            var bomber = cache.Get(Needed(PixelArt.Unit("Bomber", 0)), 48, 48);
            Check(bomber.Width == 32 && bomber.Height == 32, "a 32-pixel picture in a 48-pixel tile stays 32, not stretched by 1.5");
        }

        private static void MapAnimation()
        {
            Game game = TitleBoard.Build(5);
            Player viewer = game.Players[0];
            // A ranged unit of the viewer's selected, so the range circle that crosses tiles is drawn too
            var gunner = new Artillery { UnitId = game.NextUnitId(), OwnerId = 0 };
            TilePosition spot = Enumerable.Range(0, game.Map.Width * game.Map.Height)
                .Select(i => new TilePosition(i % game.Map.Width, i / game.Map.Width))
                .First(p => game.Map.GetTile(p).Units.Count == 0 && game.Map.GetTile(p).Structure == null && game.Map.GetTile(p).CanUnitEnter(gunner));
            gunner.Position = spot;
            viewer.Units.Add(gunner);
            game.Map.GetTile(spot).Units.Add(gunner);
            var sleeper = viewer.Units.First(u => u != gunner && !(u is Satellite));
            sleeper.Sleep();

            byte[] Pixels(System.Windows.Media.Imaging.WriteableBitmap bitmap)
            {
                var pixels = new byte[bitmap.BackBufferStride * bitmap.PixelHeight];
                bitmap.CopyPixels(pixels, bitmap.BackBufferStride, 0);
                return pixels;
            }

            var animated = new MapRenderer(game, 32, ArtStyle.Pixel);
            byte[] still = Pixels(animated.RenderMap(viewer, gunner)).ToArray();
            List<TilePosition> moving = animated.AnimatedTiles(0, 0, game.Map.Width - 1, game.Map.Height - 1);

            // Compare against a fresh renderer that draws the whole map in frame 1
            var whole = new MapRenderer(game, 32, ArtStyle.Pixel) { AnimationFrame = 1 };
            byte[] full = Pixels(whole.RenderMap(viewer, gunner));

            var redrawnOnly = new MapRenderer(game, 32, ArtStyle.Pixel);
            redrawnOnly.RenderMap(viewer, gunner);
            redrawnOnly.AnimationFrame = 1;
            redrawnOnly.RedrawTiles(redrawnOnly.AnimatedTiles(0, 0, game.Map.Width - 1, game.Map.Height - 1));
            byte[] partial = Pixels(GetBitmap(redrawnOnly));

            Check(moving.Count > 0 && !still.SequenceEqual(full), "frame 1 of a pixel map differs from frame 0 (water and pieces move)");
            Check(partial.SequenceEqual(full), "redrawing only the moving tiles gives exactly the picture a full render of that frame gives");
            Check(!moving.Contains(sleeper.Position) || game.Map.GetTile(sleeper.Position).Terrain == TerrainType.Ocean
                  || game.Map.GetTile(sleeper.Position).Terrain == TerrainType.CoastalWater
                  || game.Map.GetTile(sleeper.Position).Units.Any(u => u != sleeper && !u.IsSleeping && !u.IsOnSentry),
                "a sleeping unit's tile is not redrawn for it");
            List<TilePosition> window = animated.AnimatedTiles(3, 4, 12, 9);
            Check(window.All(p => p.X >= 3 && p.X <= 12 && p.Y >= 4 && p.Y <= 9), "only tiles inside the view are redrawn");
            Check(new MapRenderer(game, 32, ArtStyle.Classic).AnimatedTiles(0, 0, 47, 29).Count == 0, "Classic style does not animate");
        }

        private static void ResourceUnderStructure()
        {
            Game g = TwoIslands();
            Player me = g.Players[0];
            var home = (City)AddCity(g, 0, 1, 2);
            double Income(ResourceType type) => me.GetResourceIncome(g.Map)[type];

            double oilBefore = Income(ResourceType.Oil), goldBefore = Income(ResourceType.Gold);
            g.Map.GetTile(home.Position).Resource = ResourceType.Oil;
            Check(Income(ResourceType.Oil) == oilBefore + ResourceRegistry.Get(ResourceType.Oil).YieldPerTurn
                  && Income(ResourceType.Gold) == goldBefore,
                "oil under a city is paid to its owner each turn, as a mine there would be, on top of the city's gold");
            Check(me.StructureYields(home, g.Map).Select(y => y.Resource).SequenceEqual(new[] { ResourceType.Gold, ResourceType.Oil }),
                "the city lists its gold and the oil it stands on");

            int oil = me.GetResource(ResourceType.Oil);
            me.CalculateResourceIncome(g.Map);
            Check(me.GetResource(ResourceType.Oil) == oil + 1, "the oil reaches the stockpile at the start of a turn");

            home.IsUnderFullSiege = true;
            Check(Income(ResourceType.Oil) == oilBefore && me.StructureYields(home, g.Map).All(y => y.Stopped == "under full siege"),
                "a city under full siege pays neither its gold nor the resource under it, and says why");
            home.IsUnderFullSiege = false;

            g.Map.GetTile(home.Position).Resource = ResourceType.Uranium;
            Check(Income(ResourceType.Uranium) == 0 && me.StructureYields(home, g.Map).All(y => y.Resource != ResourceType.Uranium),
                "uranium under a city is neither paid nor shown without High Technology, as it cannot be mined or seen");
            me.HasHighTechnology = true;
            Check(Income(ResourceType.Uranium) == ResourceRegistry.Get(ResourceType.Uranium).YieldPerTurn,
                "with High Technology it is paid");

            // A captured city's resource goes to the new owner: it follows the structure, not the tile
            Player them = g.Players[1];
            g.Map.GetTile(home.Position).Resource = ResourceType.Steel;
            me.Structures.Remove(home);
            home.OwnerId = 1;
            them.Structures.Add(home);
            Check(them.StructureYields(home, g.Map).Any(y => y.Resource == ResourceType.Steel && y.Stopped == null)
                  && me.GetResourceIncome(g.Map)[ResourceType.Steel] == 0,
                "when the city changes hands, so does the resource under it");
        }

        private static void PieceFacing()
        {
            Facing start = Facing.Default;
            Facing left = start.After(new TilePosition(5, 5), new TilePosition(4, 5));
            Check(left.Left && left.Heading == Heading.Left, "a step left faces left");
            Facing upAfterLeft = left.After(new TilePosition(4, 5), new TilePosition(4, 4));
            Check(upAfterLeft.Left && upAfterLeft.Heading == Heading.Up,
                "a straight step up keeps a side view facing left, and heads up");
            Facing diagonal = upAfterLeft.After(new TilePosition(4, 4), new TilePosition(5, 5));
            Check(!diagonal.Left && diagonal.Heading == Heading.Right, "a diagonal step heads along its sideways part");

            var tank = new Tank { Position = new TilePosition(7, 7) };
            Check(!tank.FacingLeft && tank.Heading == Heading.Right, "a unit put on the map does not turn");
            tank.Position = new TilePosition(6, 8);
            Check(tank.FacingLeft, "moving a unit left turns it left");
            tank.Position = new TilePosition(-1, -1);
            tank.Position = new TilePosition(9, 9);
            Check(tank.FacingLeft, "going into cargo or storage and out again does not turn it");

            uint[] Pixels(System.Windows.Media.Imaging.BitmapSource picture)
            {
                var pixels = new uint[picture.PixelWidth * picture.PixelHeight];
                picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
                return pixels;
            }
            int size = 16;
            uint[] right = Pixels(Needed(PixelArt.Unit("Tank", 0, 0, new Facing(false, Heading.Right))));
            uint[] mirrored = Pixels(Needed(PixelArt.Unit("Tank", 0, 0, new Facing(true, Heading.Left))));
            Check(Enumerable.Range(0, size * size).All(i => mirrored[i] == right[i / size * size + size - 1 - i % size]) && !mirrored.SequenceEqual(right),
                "a side-view piece facing left is its picture mirrored");
            Check(Pixels(Needed(PixelArt.Unit("Tank", 0, 0, new Facing(false, Heading.Up)))).SequenceEqual(right),
                "a side-view piece is never turned upside down or on end");

            size = 32;
            uint[] up = Pixels(Needed(PixelArt.Unit("Bomber", 0, 0, new Facing(false, Heading.Up))));
            uint[] east = Pixels(Needed(PixelArt.Unit("Bomber", 0, 0, new Facing(false, Heading.Right))));
            // a quarter turn clockwise moves (x, y) to (size-1-y, x)
            Check(Enumerable.Range(0, size * size).All(i => east[(i % size) * size + size - 1 - i / size] == up[i]) && !east.SequenceEqual(up),
                "a top-view bomber heading right is its picture turned a quarter clockwise");
            Check(Pixels(Needed(PixelArt.Unit("OrbitingSatellite", 0, 0, new Facing(true, Heading.Left))))
                  .SequenceEqual(Pixels(Needed(PixelArt.Unit("OrbitingSatellite", 0, 0)))), "a satellite has no direction and never turns");
        }

        private static void StructureScenes()
        {
            Game game = TitleBoard.Build(9);
            City city = game.Players[0].Structures.OfType<City>().First();
            uint[] Scene(int frame = 0)
            {
                var picture = Needed(SceneComposer.Compose(game, city, frame));
                var pixels = new uint[picture.PixelWidth * picture.PixelHeight];
                picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
                return pixels;
            }

            var first = SceneComposer.Compose(game, city, 0);
            Check(first != null && first.PixelWidth == SceneComposer.Width && first.PixelHeight == SceneComposer.Height,
                "a city has a scene of 128 by 64 pixels");
            uint[] plain = Scene();
            Check(plain.SequenceEqual(Scene()), "the same city in the same frame gives the same scene");

            city.IsUnderFullSiege = true;
            uint[] besieged = Scene();
            city.IsUnderFullSiege = false;
            Check(!besieged.SequenceEqual(plain), "a city under full siege looks different");

            city.HasIndustry = true;
            uint[] industrial = Scene();
            city.HasIndustry = false;
            Check(!industrial.SequenceEqual(plain), "an upgrade shows in the scene");

            double people = city.Population;
            city.Population = 40;
            uint[] crowded = Scene();
            city.Population = people;
            Check(!crowded.SequenceEqual(plain), "a city with more people has more buildings");

            var tank = new Tank { UnitId = game.NextUnitId(), OwnerId = 0 };
            city.MotorPool.Add(tank);
            uint[] garrisoned = Scene();
            city.MotorPool.Remove(tank);
            Check(!garrisoned.SequenceEqual(plain), "a unit kept in the city appears in its scene");

            var mine = new Mine(ResourceType.Oil) { OwnerId = 0, Position = city.Position };
            Check(SceneComposer.Compose(game, mine, 0) == null, "a mine has no scene");
        }

        private static System.Windows.Media.Imaging.WriteableBitmap GetBitmap(MapRenderer renderer) =>
            (System.Windows.Media.Imaging.WriteableBitmap)typeof(MapRenderer)
                .GetField("bitmap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(renderer)!;

        private static void TitleBoardLooksLikeTheGame()
        {
            string Terrain(Game g) => string.Join("", Enumerable.Range(0, g.Map.Width * g.Map.Height)
                .Select(i => (int)g.Map.GetTile(new TilePosition(i % g.Map.Width, i / g.Map.Width)).Terrain));
            for (int seed = 1; seed <= 6; seed++)
            {
                Game board = TitleBoard.Build(seed);
                var tiles = Enumerable.Range(0, board.Map.Width * board.Map.Height)
                    .Select(i => board.Map.GetTile(new TilePosition(i % board.Map.Width, i / board.Map.Width))).ToList();
                double water = tiles.Count(t => t.Terrain == TerrainType.Ocean || t.Terrain == TerrainType.CoastalWater) / (double)tiles.Count;
                int kinds = tiles.Select(t => t.Terrain).Distinct().Count();
                int cities = board.Players.Sum(p => p.Structures.Count(s => s is City));
                int units = board.Players.Sum(p => p.Units.Count);
                bool allInView = tiles.All(t => board.Players[0].FogOfWar.TryGetValue(t.Position, out VisibilityLevel v) && v == VisibilityLevel.Visible);
                bool unitsWhereTheyMay = board.Players.SelectMany(p => p.Units).All(u => board.Map.GetTile(u.Position).CanUnitEnter(u) && board.Map.GetTile(u.Position).Units.Contains(u));
                Check(water > 0.1 && water < 0.75 && kinds >= 5 && cities >= 3 && units >= 8 && allInView && unitsWhereTheyMay,
                    $"title board {seed}: {water:P0} water, {kinds} kinds of ground, {cities} cities, {units} units, all in view and on ground they may stand on");
            }
            Check(Terrain(TitleBoard.Build(42)) == Terrain(TitleBoard.Build(42)) && Terrain(TitleBoard.Build(42)) != Terrain(TitleBoard.Build(43)),
                "the same seed gives the same board, another seed another");

            var picture = TitleBoard.Draw(7);
            Check(picture.PixelWidth == TitleBoard.Width * TitleBoard.TileSize && picture.PixelHeight == TitleBoard.Height * TitleBoard.TileSize && picture.IsFrozen,
                $"drawn by the game's renderer to {picture.PixelWidth}x{picture.PixelHeight}, and frozen so the splash and the form can share it");
            Check(TitleBoard.Picture != null && ReferenceEquals(TitleBoard.Picture, TitleBoard.Picture), "it is drawn once a run and kept");
        }

        private static void BuildingSapperStandsSentry()
        {
            Game game = TwoIslands();
            Player me = game.Players[0];
            var sapper = Place(game, new Sapper(), 0, 1, 1);
            var free = Place(game, new Army(), 0, 2, 2);

            Check(!sapper.IsOnSentry && game.UnitsToVisit(me).Contains(sapper), "an idle sapper is awake and offered by Next Unit");

            sapper.StartBuildingBase(sapper.Position);
            List<Unit> visit = game.UnitsToVisit(me);
            Check(sapper.IsOnSentry, "a sapper that starts building a base goes on sentry");
            Check(visit.Count == 1 && visit[0] == free, "Next Unit passes the building sapper by");

            sapper.WakeUp();
            Check(sapper.IsBuildingBase, "waking it (an enemy in view, or the Wake button) does not stop the build");

            sapper.ResetBuild();
            Check(!sapper.IsBuildingBase && !sapper.IsAsleep && game.UnitsToVisit(me).Contains(sapper),
                "cancelling the build wakes it and puts it back in the cycle");

            sapper.StartBuildingBridge(new TilePosition(1, 2));
            Check(sapper.IsOnSentry, "building a bridge puts it on sentry too");
            sapper.ResetBuild();

            sapper.StartBuildingBase(sapper.Position);
            TilePosition site = sapper.Position;
            game.ProcessSapperBuilding(me);
            Check(sapper.IsOnSentry && game.Map.GetTile(site).Structure == null, "it stays on sentry while the base is unfinished");
            game.ProcessSapperBuilding(me);
            Check(game.Map.GetTile(site).Structure is Base && !me.Units.Contains(sapper), "the base is still finished after two rounds, and the sapper is used up");
        }

        private static void CivicUpgradeEffects()
        {
            // Industry: +12.5%. One unit is rarely quicker; a queue is.
            int RoundsForTanks(bool industry)
            {
                Game game = TwoIslands();
                var city = (City)AddCity(game, 0, 1, 2);
                AddCity(game, 1, 10, 2);
                city.Population = 100;
                if (industry) CivicUpgrades.BuyIndustry(city);
                for (int i = 0; i < 5; i++) city.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Tank), "Tank"));
                game.Players[0].AddResource(ResourceType.Gold, 100);
                game.Players[0].AddResource(ResourceType.Steel, 100);
                int rounds = 0;
                while (city.MotorPool.Count < 5 && rounds < 40) { Round(game); rounds++; }
                return rounds;
            }
            int plain = RoundsForTanks(false), boosted = RoundsForTanks(true);
            Check(boosted < plain && boosted >= plain * 0.8, $"Industry: five Tanks take {boosted} rounds instead of {plain} (faster, by no more than a fifth)");

            Game g = TwoIslands();
            Player me = g.Players[0];
            var home = (City)AddCity(g, 0, 1, 2);
            AddCity(g, 1, 10, 2);
            home.Population = 200;

            int life = home.MaxLife, sight = home.VisionRange;
            me.AddResource(ResourceType.Steel, 60);   // walls, a tower and two repairs below all take steel
            CivicUpgrades.BuyFortify(me, home);
            CivicUpgrades.BuyWatchtower(me, home);
            Check(home.MaxLife == life + 5 && home.VisionRange == sight + 1, "Fortify adds 5 life and Watchtower 1 tile of sight");

            double gold = me.GetResourceIncome(g.Map)[ResourceType.Gold];
            CivicUpgrades.BuyTreasury(home);
            Check(me.GetResourceIncome(g.Map)[ResourceType.Gold] == gold + 1, "Treasury adds 1 gold a round");
            Check(!CivicUpgrades.BuyTreasury(home) && !CivicUpgrades.BuyFortify(me, home), "an upgrade cannot be bought twice at one structure");

            // Housing has to pay for itself in a reasonable time
            Game a = TwoIslands(), b = TwoIslands();
            var without = (City)AddCity(a, 0, 1, 2); AddCity(a, 1, 10, 2);
            var with = (City)AddCity(b, 0, 1, 2); AddCity(b, 1, 10, 2);
            without.Population = with.Population = 40;
            CivicUpgrades.BuyHousing(with);
            int even = 0;
            while (with.Population < without.Population && even < 200) { Round(a); Round(b); even++; }
            Check(even > 0 && even <= 30, $"Housing has paid for itself after {even} rounds (it was 60)");

            // Military I and II
            var army = Place(g, new Army(), 0, 2, 2);
            var tank = Place(g, new Tank(), 0, 2, 3);
            me.AddResource(ResourceType.Steel, 20);
            Check(!CivicUpgrades.BuyMilitary2(me, home), "Military II needs Military I first");
            CivicUpgrades.BuyMilitary1(me, home);
            CivicUpgrades.BuyMilitary2(me, home);
            Army drafted = CivicUpgrades.Conscript(g, me, home);
            Check(army.MaxLife == 3 && tank.MaxLife == 3 && drafted != null && drafted.MaxLife == 3 && new Army().MaxLife == 2,
                "Military I and II give existing and new Armies and Tanks one more life, and nothing else");
            Check(drafted.MovementPoints == 0, "a conscript cannot move on the round it is raised");

            // Nothing takes the last of the populace
            home.Population = CivicUpgrades.CostConscript;
            Check(CivicUpgrades.Conscript(g, me, home) == null && home.Population == CivicUpgrades.CostConscript, "no purchase may take a structure below 1 populace");

            // Repair
            home.Population = 100;
            home.Life = 10;
            home.LastAttackedTurn = g.TurnNumber;
            Check(!CivicUpgrades.Repair(me, home, g.TurnNumber) && home.Life == 10 && home.Population == 100, "Repair is refused while the structure is under attack, and costs nothing");
            Check(!CivicUpgrades.Repair(me, home, g.TurnNumber + 1), "and on the round after the hit");
            Check(CivicUpgrades.Repair(me, home, g.TurnNumber + 2) && home.Life == 10 + CivicUpgrades.RepairAmount,
                $"after that it restores {CivicUpgrades.RepairAmount} life, not all of it");
            home.Life = home.MaxLife - 3;
            CivicUpgrades.Repair(me, home, g.TurnNumber + 2);
            Check(home.Life == home.MaxLife, "and never past full");
        }

        private static void AiCivicUpgrades()
        {
            (Game game, Player ai, City city) Setup(AIPlaystyle style, double populace)
            {
                Game game = TwoIslands();
                AddCity(game, 0, 1, 2);
                var city = (City)AddCity(game, 1, 10, 2);
                city.Population = populace;
                Player ai = game.Players[1];
                ai.Personality = new AIPersonality("Test", style);
                ai.Steel = 20;   // walls and towers take steel as well as hands
                foreach (Player p in game.Players) p.UpdateVision(game.Map);
                game.CurrentPlayerIndex = 1;
                new AIController(game).ExecuteAITurn(ai);
                return (game, ai, city);
            }

            // 15: one short of Roads (10 and a buffer), the cheapest upgrade on its list
            var saving = Setup(AIPlaystyle.Aggressive, 15);
            Check(saving.ai.Units.Count == 0 && saving.city.Population >= 12,
                "an Aggressive player short of its first upgrade saves its populace (it used to conscript it all away)");
            var roads = Setup(AIPlaystyle.Aggressive, 16);
            Check(roads.ai.HasRoads && roads.ai.Units.Count == 0, "with a little more it buys Roads, and still does not conscript");

            var rich = Setup(AIPlaystyle.Aggressive, 60);
            Check(rich.ai.HasMilitary1, "with enough populace it buys Military I");

            var builder = Setup(AIPlaystyle.Buildup, 60);
            Check(builder.city.HasHousing, "a Buildup player buys Housing");

            var defender = Setup(AIPlaystyle.Defensive, 60);
            Check(defender.city.HasFortifications, "a Defensive player fortifies");

            var done = Setup(AIPlaystyle.Aggressive, 30);
            done.ai.HasMilitary1 = done.ai.HasMilitary2 = done.ai.HasRoads = done.ai.HasHighways = true;
            done.city.HasIndustry = true;
            done.city.Population = 30;
            int before = done.ai.Units.Count;
            done.game.CurrentPlayerIndex = 1;
            new AIController(done.game).ExecuteAITurn(done.ai);
            Check(done.ai.Units.Count > before, "once it has its upgrades it spends spare populace on conscripts");
        }

        private static Game Plain(int width, int height)
        {
            var game = new Game(width, height, 2, 0, 0, 0);
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Plains;
            return game;
        }

        // Runs the human's automatic orders the way the window does at the start of a turn
        private static void RunOrders(Game game)
        {
            var orders = game.AutomaticOrdersQueue.ToList();
            game.AutomaticOrdersQueue.Clear();
            foreach (AutomaticOrder order in orders)
            {
                var (again, spotted) = game.ProcessAutomaticOrder(order, null, null).GetAwaiter().GetResult();
                if (again && !spotted) game.AutomaticOrdersQueue.Enqueue(order);
            }
        }

        // Three cities near each other west of a strait, one more far to the east over a bridge, a mine
        private static Game RoadCountry(out City west, out City middle, out City south, out City east, out Mine mine)
        {
            Game game = Plain(40, 12);
            for (int y = 0; y < 12; y++)
                game.Map.GetTile(new TilePosition(20, y)).Terrain = TerrainType.Ocean;   // a strait...
            game.Map.GetTile(new TilePosition(20, 3)).HasBridge = true;                  // ...with one bridge
            game.Map.GetTile(new TilePosition(14, 3)).Terrain = TerrainType.Hills;
            west = (City)AddCity(game, 0, 2, 3);
            middle = (City)AddCity(game, 0, 9, 3);
            south = (City)AddCity(game, 0, 5, 9);
            east = (City)AddCity(game, 0, 30, 3);
            mine = new Mine(ResourceType.Oil) { OwnerId = 0, Position = new TilePosition(36, 10), StructureId = 99 };   // off every route
            game.Players[0].Structures.Add(mine);
            game.Map.GetTile(mine.Position).Structure = mine;
            return game;
        }

        private static void RoadsAndHighways()
        {
            Game game = RoadCountry(out City west, out City middle, out City south, out City east, out Mine mine);
            Player me = game.Players[0];
            var tiles = Enumerable.Range(0, game.Map.Width * game.Map.Height)
                .Select(i => game.Map.GetTile(new TilePosition(i % game.Map.Width, i / game.Map.Width))).ToList();

            Roads.Update(game);
            Check(tiles.All(t => t.RoadOwnerId < 0), "without the upgrade there are no roads");

            west.Population = 30;
            me.Steel = 20;
            Check(CivicUpgrades.BuyRoads(me, west), "Roads can be bought at a city with the people and steel");
            Roads.Update(game);
            var road = tiles.Where(t => t.RoadOwnerId == 0).Select(t => t.Position).ToHashSet();

            // Every city reachable from every other along road tiles
            var reached = new HashSet<TilePosition> { west.Position };
            var frontier = new Queue<TilePosition>(reached);
            while (frontier.Count > 0)
            {
                TilePosition at = frontier.Dequeue();
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var next = new TilePosition(at.X + dx, at.Y + dy);
                        if (road.Contains(next) && reached.Add(next)) frontier.Enqueue(next);
                    }
            }
            Check(new[] { middle, south, east }.All(c => reached.Contains(c.Position)), "roads join every city into one network");
            Check(!road.Contains(mine.Position), "a mine gets no road of its own");
            Check(road.Contains(new TilePosition(20, 3)) && !tiles.Any(t => t.RoadOwnerId >= 0 && t.Terrain == TerrainType.Ocean && !t.HasBridge),
                "the road crosses the strait by its bridge and nowhere else");
            Check(road.Count < 60, $"it is a network, not a road between every pair ({road.Count} tiles)");
            Check(tiles.All(t => !t.IsHighway), "no highways before the Highways upgrade");

            // Moving on it: the owner's land units only
            var mine0 = new Tank { OwnerId = 0 };
            var theirs = new Tank { OwnerId = 1 };
            Tile hills = game.Map.GetTile(new TilePosition(14, 3));
            Check(!road.Contains(hills.Position) || (hills.GetMovementCost(mine0) == Roads.RoadCost && hills.GetMovementCost(theirs) == 2),
                "on a road over hills your tank pays 1, an enemy tank the ground's 2");
            TilePosition onRoad = road.First(p => game.Map.GetTile(p).Structure == null && game.Map.GetTile(p).Terrain == TerrainType.Plains);
            Tile peak = game.Map.GetTile(onRoad);
            peak.Terrain = TerrainType.Mountain;
            Check(peak.CanUnitEnter(mine0) && peak.GetMovementCost(mine0) == Roads.RoadCost && !peak.CanUnitEnter(theirs),
                "a road over a mountain lets your tanks cross it; an enemy's tanks still cannot");
            peak.Terrain = TerrainType.Plains;

            // Highways: only the long link
            me.Steel = 20; me.Oil = 10; west.Population = 30;
            Check(CivicUpgrades.BuyHighways(me, west), "Highways can be bought once you have Roads");
            Roads.Update(game);
            var eastward = tiles.Where(t => t.RoadOwnerId == 0 && t.Position.X > 20 && t.Position.X < 30).ToList();
            Check(eastward.Count > 0 && eastward.All(t => t.IsHighway) && game.Map.GetTile(new TilePosition(20, 3)).IsHighway,
                "the link to the city 21 squares away is a highway, bridge included");
            Check(tiles.Where(t => t.RoadOwnerId == 0 && t.Position.X < 9 && t.Position.Y <= 4).All(t => !t.IsHighway),
                "the short link between the two western cities stays a road");
            Tile fast = eastward.First(t => t.Terrain == TerrainType.Plains && t.Structure == null);
            Check(fast.GetMovementCost(mine0) == Roads.HighwayCost && fast.GetMovementCost(theirs) == 1,
                "a highway costs your units 0.75 a square and an enemy the ground's price");

            // Path finding uses them, and its cost is what the moves will cost
            var path = game.Map.FindPath(new TilePosition(22, 3), new TilePosition(29, 3), mine0);
            double cost = path.Skip(1).Sum(p => game.Map.GetTile(p).GetMovementCost(mine0));
            Check(path.Count > 0 && path.Skip(1).All(p => game.Map.GetTile(p).IsHighway) && Math.Abs(cost - 0.75 * (path.Count - 1)) < 1e-9,
                $"a tank's path along the highway keeps to it ({cost} for {path.Count - 1} steps)");

            // Saved and loaded
            var settings = new GameSettings { MapSize = 40 };
            SaveGame.Loaded loaded = SaveGame.FromJson(SaveGame.ToJson(game, settings, new List<GameMessage>(), 24));
            var after = Enumerable.Range(0, game.Map.Width * game.Map.Height)
                .Select(i => loaded.Game.Map.GetTile(new TilePosition(i % game.Map.Width, i / game.Map.Width))).ToList();
            Check(tiles.Zip(after).All(p => p.First.RoadOwnerId == p.Second.RoadOwnerId && p.First.IsHighway == p.Second.IsHighway)
                  && loaded.Game.Players[0].HasRoads && loaded.Game.Players[0].HasHighways, "roads, highways and the upgrades survive a save and load");

            // A captured city: its roads go with it, and the new owner has none. Before the roads are laid again
            // the old road over the city must not count for its old owner.
            me.Structures.Remove(east);
            east.OwnerId = 1;
            game.Players[1].Structures.Add(east);
            Check(!game.Map.GetTile(east.Position).HasRoadFor(mine0), "the moment a city is lost, its road no longer serves its old owner there");
            Roads.Update(game);
            Check(game.Map.GetTile(east.Position).RoadOwnerId < 0 && !game.Map.GetTile(new TilePosition(25, 3)).IsHighway,
                "when a city is captured by an empire without roads, its road and highway go");

            // Drawn on the map without breaking the tile-at-a-time redraw
            foreach (Player p in game.Players) p.UpdateVision(game.Map);
            foreach (var t in tiles) me.FogOfWar[t.Position] = VisibilityLevel.Visible;
            var drawn = new MapRenderer(game, 32, ArtStyle.Pixel);
            drawn.RenderMap(me);
            drawn.AnimationFrame = 1;
            drawn.RedrawTiles(drawn.AnimatedTiles(0, 0, 39, 11));
            var whole = new MapRenderer(game, 32, ArtStyle.Pixel) { AnimationFrame = 1 };
            whole.RenderMap(me);
            byte[] Bytes(System.Windows.Media.Imaging.WriteableBitmap b) { var a = new byte[b.BackBufferStride * b.PixelHeight]; b.CopyPixels(a, b.BackBufferStride, 0); return a; }
            Check(Bytes(GetBitmap(drawn)).SequenceEqual(Bytes(GetBitmap(whole))), "with roads on the map a partial redraw still equals a full render");
        }

        // Runs one routed unit's order as the window does, with sight updated after every step, and says
        // whether it stopped for an enemy
        private static bool RunRoute(Game game, AutomaticOrder order)
        {
            var (_, spotted) = game.ProcessAutomaticOrder(order, _ => game.Players[0].UpdateVision(game.Map), () => Task.CompletedTask).GetAwaiter().GetResult();
            return spotted;
        }

        private static void SpottedOncePerContact()
        {
            // An enemy already in view when the route is given does not stop it, turn after turn
            Game known = Plain(30, 6);
            var army = Place(known, new Army(), 0, 1, 2);
            Place(known, new Army(), 1, 2, 3);
            foreach (Player p in known.Players) p.UpdateVision(known.Map);
            var order = new AutomaticOrder(army, new TilePosition(9, 2), AutomaticOrderType.MoveTo);
            bool stopped = false;
            for (int round = 0; round < 4 && !army.Position.Equals(new TilePosition(9, 2)); round++)
            {
                stopped |= RunRoute(known, order);
                Round(known);
            }
            Check(!stopped && army.Position.Equals(new TilePosition(9, 2)),
                $"an enemy already in sight does not stop a route over and over (it stopped every step; now at x={army.Position.X})");

            // One that comes into sight during the move does, once
            // Water above the road and forest below, so the path runs straight along y=2: on open ground A* may
            // wander diagonally, and the enemy has to be beside the route, not on it
            Game fresh = Plain(30, 6);
            for (int x = 0; x < 30; x++)
            {
                fresh.Map.GetTile(new TilePosition(x, 1)).Terrain = TerrainType.Ocean;
                fresh.Map.GetTile(new TilePosition(x, 3)).Terrain = TerrainType.Forest;
            }
            var scout = Place(fresh, new Army(), 0, 1, 2);
            foreach (Player p in fresh.Players) p.UpdateVision(fresh.Map);
            Place(fresh, new Army(), 1, 3, 3);   // beside the route: out of the Army's one-tile sight until it reaches x=2
            var route = new AutomaticOrder(scout, new TilePosition(20, 2), AutomaticOrderType.MoveTo);
            bool first = RunRoute(fresh, route);
            Check(first && scout.Position.X == 2, $"an enemy coming into sight stops the route at once (at x={scout.Position.X})");
            Round(fresh);
            bool again = RunRoute(fresh, new AutomaticOrder(scout, new TilePosition(20, 2), AutomaticOrderType.MoveTo));
            Check(!again && scout.Position.X == 4, $"ordered on, the unit does not stop again for the same enemy (at x={scout.Position.X})");

            // What does not count: an enemy city, an undetected submarine, a disguised spy, a satellite
            Game quiet = Plain(30, 8);
            var tank = Place(quiet, new Tank(), 0, 5, 2);
            AddCity(quiet, 1, 7, 2);
            quiet.Map.GetTile(new TilePosition(5, 4)).Terrain = TerrainType.Ocean;
            var sub = Place(quiet, new Submarine(), 1, 5, 4);
            quiet.Submerge(sub, out _);
            var spy = Place(quiet, new Spy(), 1, 4, 3);
            Place(quiet, new OrbitingSatellite(), 1, 6, 3);
            foreach (Player p in quiet.Players) p.UpdateVision(quiet.Map);
            var visible = quiet.EnemiesInVision(tank, quiet.Players[0]);
            Check(visible.Count == 0, "an enemy city, a submarine nobody has detected, a spy in disguise and a satellite are not contacts: "
                + string.Join(", ", visible.Select(u => u.GetType().Name)));
            spy.IsRevealed = true;
            Check(quiet.EnemiesInVision(tank, quiet.Players[0]).Contains(spy), "an unmasked spy is");
        }

        private static void RouteProgress()
        {
            Game game = Plain(30, 6);
            var army = Place(game, new Army(), 0, 1, 2);
            foreach (Player p in game.Players) p.UpdateVision(game.Map);
            game.AddAutomaticOrder(army, new TilePosition(20, 2), AutomaticOrderType.MoveTo);
            RunOrders(game);
            Check(army.Position.X == 3 && army.MovementPoints == 0, $"on open ground an Army goes 2 tiles on the turn its route is set (at x={army.Position.X}, {army.MovementPoints} left)");
            var log = new List<string>();
            for (int round = 0; round < 4; round++)
            {
                int before = army.Position.X;
                Round(game);
                RunOrders(game);
                log.Add($"{army.Position.X - before} tiles, {army.MovementPoints} left");
            }
            Check(army.Position.X == 11, "and 2 tiles every round after: " + string.Join("; ", log));
            Check(game.RouteHoldReason(army) == null, "with nothing in its way there is no reason to report");

            // Friendly units on the road ahead
            Game road = Plain(30, 6);
            var walker = Place(road, new Army(), 0, 1, 2);
            Place(road, new Army(), 0, 2, 2).IsOnSentry = true;          // one of your own, standing on the route
            Place(road, new OrbitingSatellite(), 0, 3, 2);               // your satellite passing over it
            road.AddAutomaticOrder(walker, new TilePosition(20, 2), AutomaticOrderType.MoveTo);
            RunOrders(road);
            Check(walker.Position.X == 3 && walker.MovementPoints == 0,
                $"your own unit on the route, or your satellite over it, does not stop a routed unit (it used to; now at x={walker.Position.X} with {walker.MovementPoints} left)");

            Game full = Plain(30, 1);   // one tile wide: no way round
            var held = Place(full, new Army(), 0, 1, 0);
            for (int i = 0; i < Game.MaxUnitsPerTile; i++) Place(full, new Army(), 0, 3, 0);
            full.AddAutomaticOrder(held, new TilePosition(20, 0), AutomaticOrderType.MoveTo);
            RunOrders(full);
            string why = full.RouteHoldReason(held);
            Check(held.Position.X == 2 && held.MovementPoints == 1 && why != null && why.Contains("already holds"),
                $"a tile already holding {Game.MaxUnitsPerTile} of your units does, and the unit says so: \"{why}\"");

            // Ground it cannot afford this turn
            Game rough = Plain(30, 1);
            for (int x = 3; x < 30; x += 2) rough.Map.GetTile(new TilePosition(x, 0)).Terrain = TerrainType.Forest;
            var slow = Place(rough, new Army(), 0, 1, 0);
            rough.AddAutomaticOrder(slow, new TilePosition(20, 0), AutomaticOrderType.MoveTo);
            RunOrders(rough);
            why = rough.RouteHoldReason(slow);
            Check(slow.Position.X == 2 && slow.MovementPoints == 1 && why != null && why.Contains("Forest") && why.Contains("1.5"),
                $"stopped by ground it cannot afford this turn, it says which and what it costs: \"{why}\"");
        }

        private static void PatrolRefuelling()
        {
            (Game game, City city, Fighter fighter) Patrol(int farthestX, bool fullAirport)
            {
                Game game = Plain(70, 8);
                var city = (City)AddCity(game, 0, 2, 3);
                AddCity(game, 1, 69, 7);
                if (fullAirport)
                    for (int i = 0; i < City.MAX_AIRPORT_CAPACITY; i++)
                    {
                        var parked = new Fighter { UnitId = game.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), HomeBaseId = city.StructureId };
                        game.Players[0].Units.Add(parked);
                        city.Airport.Add(parked);
                    }
                var fighter = Place(game, new Fighter(), 0, 3, 3);
                var order = new AutomaticOrder(fighter, city.Position, AutomaticOrderType.Patrol) { CurrentWaypointIndex = 1 };
                order.PatrolWaypoints = new List<TilePosition> { city.Position, new TilePosition(farthestX, 3), city.Position };
                game.AddAutomaticOrder(order);
                RunOrders(game);
                return (game, city, fighter);
            }

            int Fly(Game game, Fighter fighter, int rounds, out int lowest, out int refuels)
            {
                lowest = fighter.Fuel; refuels = 0;
                int flown = 0;
                for (; flown < rounds && fighter.Life > 0; flown++)
                {
                    game.NextTurn(); game.NextTurn();
                    game.ProductionMessages.Clear();
                    int before = fighter.Fuel;
                    lowest = Math.Min(lowest, before);
                    if (fighter.Life > 0) RunOrders(game);
                    if (fighter.Fuel > before) refuels++;
                }
                return flown;
            }

            var normal = Patrol(18, fullAirport: false);
            Fly(normal.game, normal.fighter, 20, out int low, out int topUps);
            Check(normal.fighter.Life > 0 && topUps >= 3 && normal.game.HasPlannedRoute(normal.fighter),
                $"a Fighter patrolling out and back to a city refuels there each time round ({topUps} times in 20 rounds, lowest fuel {low}) and keeps patrolling");

            var crowded = Patrol(18, fullAirport: true);
            Fly(crowded.game, crowded.fighter, 20, out low, out topUps);
            Check(crowded.fighter.Life > 0 && topUps >= 3 && crowded.city.Airport.Count == City.MAX_AIRPORT_CAPACITY,
                $"it does so even when the city's airport is full ({topUps} refuels): that used to end the patrol silently and the Fighter then ran dry");

            var tooFar = Patrol(55, fullAirport: false);
            Fly(tooFar.game, tooFar.fighter, 30, out low, out topUps);
            Check(tooFar.fighter.Life > 0 && low >= 1 && topUps >= 2,
                $"given a patrol longer than its fuel, it turns back to refuel instead of crashing (lowest fuel {low}, {topUps} refuels in 30 rounds)");

            // An aircraft with no orders does run dry, and now says so
            Game lost = Plain(20, 6);
            AddCity(lost, 0, 1, 1); AddCity(lost, 1, 18, 4);
            var stray = Place(lost, new Fighter(), 0, 10, 3);
            var said = new List<string>();
            for (int round = 0; round < 8 && stray.Life > 0; round++)
            {
                lost.NextTurn(); lost.NextTurn();
                said.AddRange(lost.ProductionMessages);
                lost.ProductionMessages.Clear();
            }
            Check(stray.Life <= 0 && !lost.Players[0].Units.Contains(stray), "(a Fighter left in the air with no orders still runs out of fuel)");
            Check(said.Any(m => m.Contains("fuel for this round only") && m.Contains("(10,3)")), "the player is warned the round before, with where it is");
            Check(said.Any(m => m.Contains("ran out of fuel and crashed") && m.Contains("(10,3)")), "and is told when it crashes (it used to vanish without a word)");
        }

        private static void MissionTanker()
        {
            Game game = Plain(20, 12);
            var bomber = Place(game, new Bomber(), 0, 5, 5);
            var order = new AutomaticOrder(bomber, new TilePosition(15, 5), AutomaticOrderType.BombingRun) { HasTanker = true };
            Check(!Game.TankerAloft(order), "a run that asked for a tanker but went without one is not refuelled (it used to be, every round)");
            var tanker = Place(game, new Tanker(), 0, 6, 6);
            order.TankerUnit = tanker;
            Check(Game.TankerAloft(order), "with a live tanker flying it is");
            tanker.Life = 0;
            Check(!Game.TankerAloft(order), "and not once the tanker is lost");

            // The tanker the launch takes is the one the screen offered: beside the bomber on the map, or in the airport
            // of the owner's city or base beside it
            Game near = Plain(20, 12);
            var flier = Place(near, new Bomber(), 0, 5, 5);
            Check(near.FindMissionTanker(flier) == null, "no tanker near the bomber: none is offered");
            var far = Place(near, new Tanker(), 0, 8, 5);
            var foreign = Place(near, new Tanker(), 1, 4, 4);
            Check(near.FindMissionTanker(flier) == null, "a tanker three squares off, or another player's beside it, is not offered");
            var city = (City)AddCity(near, 0, 6, 5);
            var stored = new Tanker { UnitId = near.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), HomeBaseId = city.StructureId };
            near.Players[0].Units.Add(stored);
            city.Airport.Add(stored);
            Check(near.FindMissionTanker(flier) == stored,
                "a tanker in the airport of the owner's city beside the bomber is found, so the launch takes it (it was left in the hangar)");
            var beside = Place(near, new Tanker(), 0, 5, 6);
            Check(near.FindMissionTanker(flier) == beside, "one on the map beside the bomber is taken first");
        }

        private static void AirPaths()
        {
            // Mountains and water in the way make no difference to an aircraft
            var map = new Map(40, 30);
            for (int x = 0; x < 40; x++)
                for (int y = 0; y < 30; y++)
                    map.GetTile(new TilePosition(x, y)).Terrain = (x + y) % 3 == 0 ? TerrainType.Mountain : (x * 7 + y) % 4 == 0 ? TerrainType.Ocean : TerrainType.Plains;

            var cases = new[]
            {
                (new TilePosition(2, 3), new TilePosition(30, 3)), (new TilePosition(5, 2), new TilePosition(5, 27)),
                (new TilePosition(1, 1), new TilePosition(25, 25)), (new TilePosition(3, 20), new TilePosition(36, 8)),
                (new TilePosition(30, 28), new TilePosition(4, 17)), (new TilePosition(10, 10), new TilePosition(11, 22)),
                (new TilePosition(7, 7), new TilePosition(7, 7))
            };
            bool shortest = true, connected = true, straight = true, ends = true;
            foreach (var (from, to) in cases)
                foreach (Unit plane in new Unit[] { new Fighter(), new Bomber(), new Tanker() })
                {
                    List<TilePosition> path = map.FindPath(from, to, plane);
                    int dx = to.X - from.X, dy = to.Y - from.Y, gap = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    shortest &= path.Count == gap + 1;
                    ends &= path.Count > 0 && path[0].Equals(from) && path[path.Count - 1].Equals(to);
                    for (int i = 1; i < path.Count; i++)
                        connected &= Math.Max(Math.Abs(path[i].X - path[i - 1].X), Math.Abs(path[i].Y - path[i - 1].Y)) == 1;
                    // Distance of every tile from the true line through the two ends: never more than half a tile
                    double length = Math.Sqrt(dx * dx + dy * dy);
                    foreach (TilePosition tile in path)
                        if (length > 0)
                            straight &= Math.Abs(dy * (tile.X - from.X) - dx * (tile.Y - from.Y)) / length <= 0.5 + 1e-9;
                }
            Check(ends, "an aircraft's path starts where it is and ends on the target");
            Check(shortest, "it is as short as a path can be: one step for each tile of the larger gap");
            Check(connected, "every step is to a neighbouring tile");
            Check(straight, "no tile on it is more than half a tile off the straight line between the ends");

            List<TilePosition> tank = map.FindPath(new TilePosition(1, 1), new TilePosition(25, 25), new Tank());
            Check(tank.Count == 0 || tank.All(t => map.GetTile(t).Terrain == TerrainType.Plains || t.Equals(new TilePosition(1, 1))),
                "a ground unit still searches around what it cannot cross");
        }

        private static void ExperienceRules()
        {
            int Worth(Unit winner, Unit loser) => Game.ExperienceFor(winner, loser);

            var unarmed = new Unit[] { new Transport(), new Tanker(), new Sapper(), new Miner(), new OrbitingSatellite() };
            Check(unarmed.All(u => Worth(new Tank(), u) == 0 && Worth(new Army(), u) == 0), "destroying an unarmed unit is worth nothing");
            Check(Worth(new Tank(), new Tank()) == 1 && Worth(new Army(), new Army()) == 1, "an equal is worth 1");
            Check(Worth(new Tank(), new Army()) == 1 && Worth(new Battleship(), new PatrolBoat()) == 1, "a weaker armed unit is still worth 1");
            Check(Worth(new Army(), new Tank()) == 3 && Worth(new Destroyer(), new Battleship()) == 3, "a much stronger one is worth the most, 3");
            Check(Worth(new Tank(), new Artillery()) == 2 && Worth(new Fighter(), new Bomber()) == 3 && Worth(new Battleship(), new Bomber()) == 1,
                "strength is Power plus Toughness: Tank on Artillery 2, Fighter on Bomber 3, Battleship on Bomber 1");

            // Three kills of weaker units to veteran, six to elite
            var tank = new Tank();
            Game.AwardExperience(tank, new Army());
            Game.AwardExperience(tank, new Army());
            Check(tank.Experience == 2 && !tank.IsVeteran, "after two kills a unit is not yet a veteran (one kill used to be enough)");
            Game.AwardExperience(tank, new Sapper());
            Check(tank.Experience == 2, "an unarmed kill in between adds nothing");
            Game.AwardExperience(tank, new Army());
            Check(tank.Experience == Unit.VeteranAt && tank.IsVeteran && !tank.IsElite && tank.Attack == 5 && tank.Defense == 3, "the third makes it a veteran, with its stats unchanged");
            Game.AwardExperience(tank, new Army());
            Game.AwardExperience(tank, new Army());
            Check(!tank.IsElite, "five is not yet elite");
            Game.AwardExperience(tank, new Army());
            Check(tank.IsElite && tank.IsVeteran && tank.Attack == 6 && tank.Defense == 4 && tank.MaxLife == 2, "the sixth makes it elite: +1 Power and +1 Toughness, life unchanged");
            for (int i = 0; i < 5; i++) Game.AwardExperience(tank, new Battleship());
            Check(tank.Experience == Unit.EliteAt && tank.Attack == 6 && tank.Defense == 4, "experience stops at elite and the bonus is given once");

            var army = new Army();
            Game.AwardExperience(army, new Tank());
            Check(army.IsVeteran && army.Experience == 3, "one upset win can make a veteran at once");

            var old = new Army { IsVeteran = true };   // from a save made before experience existed
            Game.AwardExperience(old, new Army());
            Check(old.Experience == 4 && old.IsVeteran, "a veteran from an older save counts on from the veteran mark");

            // Through a real fight: only a kill counts, and both sides can earn
            int kills = 0, credited = 0, drawn = 0, creditedOnDraw = 0;
            for (int i = 0; i < 400; i++)
            {
                Game game = TwoIslands();
                Unit a = Place(game, new Tank(), 0, 2, 2), d = Place(game, new Tank(), 1, 3, 2);
                game.CalculateCombat(a, d, a.Position);
                if (a.Life > 0 && d.Life > 0) { drawn++; if (a.Experience + d.Experience > 0) creditedOnDraw++; }
                else if (a.Life > 0 || d.Life > 0) { kills++; if ((a.Life > 0 ? a : d).Experience == 1 && (a.Life > 0 ? d : a).Experience == 0) credited++; }
            }
            Check(kills > 50 && credited == kills, $"in {kills} Tank duels that ended in a kill, the survivor - attacker or defender - got 1 and the loser nothing");
            for (int i = 0; i < 200; i++)
            {
                Game game = OpenSea();
                Unit a = Place(game, new Battleship(), 0, 2, 2), d = Place(game, new Battleship(), 1, 3, 2);
                game.CalculateCombat(a, d, a.Position);
                if (a.Life > 0 && d.Life > 0) { drawn++; if (a.Experience + d.Experience > 0) creditedOnDraw++; }
            }
            Check(drawn > 20 && creditedOnDraw == 0, $"in {drawn} fights that ended with both alive, nobody got anything");

            // A fight the player breaks off takes back what its ending awarded
            Game undo = TwoIslands();
            Unit winner = Place(undo, new Tank { Experience = 5, IsVeteran = true }, 0, 2, 2);
            Unit loser = Place(undo, new Army { Life = 1 }, 1, 3, 2);
            CombatResult fight = null;
            for (int i = 0; i < 50 && !winner.IsElite; i++)
            {
                loser.Life = 1; winner.Life = winner.MaxLife; winner.Experience = 5;
                fight = undo.CalculateCombat(winner, loser, winner.Position);
            }
            Check(winner.IsElite && winner.Attack == 6, "(a veteran Tank at 5 goes elite on its next kill)");
            fight.UndoPromotions();
            Check(!winner.IsElite && winner.IsVeteran && winner.Experience == 5 && winner.Attack == 5 && winner.Defense == 3,
                "breaking the fight off puts its experience, rank and stats back");
        }

        private static void NamedUnits()
        {
            Game World()
            {
                Game game = TwoIslands();
                game.Players[0].Name = "Alessi";
                game.Players[1].Name = "Napoleon";
                return game;
            }
            // Fights until the attacker wins (the loser has one life, so it rarely takes more than one)
            CombatResult Win(Game game, Unit attacker, Unit defender)
            {
                CombatResult? fight = null;
                for (int i = 0; i < 60 && (fight == null || !fight.AttackerWon); i++)
                {
                    defender.Life = 1; attacker.Life = attacker.MaxLife;
                    game.News.Clear();
                    // A try the defender won can promote the defender: only the winning try's promotions are asked about
                    game.Promotions.Clear();
                    fight = game.CalculateCombat(attacker, defender, attacker.Position);
                }
                return fight!;
            }

            // The name is not the type: rules and pictures still look units up by GetName
            var boat = new PatrolBoat();
            Check(boat.Title == "Patrol Boat" && boat.Designation == null, "an unnamed unit is called by its type, spaced (\"Patrol Boat\")");
            boat.Designation = "The Sea Wolves";
            Check(boat.Title == "The Sea Wolves" && boat.GetName() == "PatrolBoat", "a named one by its name, and GetName is still the type");

            // Promotions are recorded, Veteran then Elite, with the fight's report
            Game game = World();
            Unit tank = Place(game, new Tank { Experience = Unit.VeteranAt - 1 }, 0, 2, 2);
            Unit prey = Place(game, new Army(), 1, 3, 2);
            CombatResult fight = Win(game, tank, prey);
            Check(fight.AttackerWon && game.Promotions.Count == 1 && game.Promotions[0].Unit == tank && game.Promotions[0].Rank == "Veteran"
                  && game.Promotions[0].News == fight.News,
                $"a kill that makes a veteran is recorded as (unit, \"Veteran\", its report): {string.Join(", ", game.Promotions.Select(p => p.Rank))}");
            Check(tank.Designation == null, "the player's unit is not named by the engine: the window asks");
            game.Promotions.Clear();
            tank.Experience = Unit.EliteAt - 1;
            fight = Win(game, tank, prey);
            Check(fight.AttackerWon && game.Promotions.Count == 1 && game.Promotions[0].Rank == "Elite" && tank.IsElite,
                "the kill that makes it elite is recorded as \"Elite\"");
            game.Promotions.Clear();
            tank.Experience = 1; tank.IsVeteran = false; tank.IsElite = false;
            fight = Win(game, tank, prey);
            Check(fight.AttackerWon && game.Promotions.Count == 0, "a kill that promotes nobody records nothing");

            // A computer power names its unit at promotion, from its commander's list, before the report is written
            game = World();
            game.Players[1].CommanderName = "Napoleon";
            Unit guard = Place(game, new Tank { Experience = Unit.VeteranAt - 1 }, 1, 9, 2);
            fight = Win(game, guard, Place(game, new Army(), 0, 10, 2));
            Check(fight.AttackerWon && guard.Designation == "The Old Guard" && fight.News.ActorDesignation == "The Old Guard"
                  && game.Promotions.Count == 1 && game.Promotions[0].Unit == guard,
                $"Napoleon's tank, made a veteran, is designated The Old Guard at once, and its report says so ({guard.Designation ?? "no name"})");
            Unit second = Place(game, new Tank { Experience = Unit.VeteranAt - 1 }, 1, 9, 3);
            Win(game, second, Place(game, new Army(), 0, 10, 3));
            Check(second.Designation == "The Young Guard", $"the next is The Young Guard: no two of a power's units share a name ({second.Designation ?? "no name"})");
            guard.Experience = Unit.EliteAt - 1;
            Win(game, guard, Place(game, new Army(), 0, 10, 4));
            Check(guard.IsElite && guard.Designation == "The Old Guard", "made elite, it keeps the name it was given as a veteran");
            game = World();   // no commander: a hand-built game
            Unit plain = Place(game, new Army { Experience = Unit.VeteranAt - 1 }, 1, 9, 2);
            Win(game, plain, Place(game, new Sapper { Attack = 1 }, 0, 10, 2));
            Check(plain.Designation == EmpireGame.Services.UnitNames.Fallback[0], $"a power with no commander names from the general list ({plain.Designation ?? "no name"})");
            Check(EmpireGame.Services.UnitNames.Suggest(game.Players[0], new Army()) == "1st Iron Battalion" && EmpireGame.Services.UnitNames.Suggest(game.Players[0], new Destroyer()) == "The Sea Wolves",
                "the dialog suggests a themed name by where the unit fights: 1st Iron Battalion, The Sea Wolves");

            // A fight the player breaks off takes the computer's new name back with the promotion
            game = World();
            Unit defender = Place(game, new Tank { Experience = Unit.VeteranAt - 1 }, 1, 9, 2);
            Unit attacker = Place(game, new Army(), 0, 8, 2);
            CombatResult? lost = null;
            for (int i = 0; i < 80 && (lost == null || !lost.DefenderWon); i++)
            {
                attacker.Life = 1; defender.Life = defender.MaxLife; defender.Experience = Unit.VeteranAt - 1;
                defender.IsVeteran = false; defender.Designation = null;
                lost = game.CalculateCombat(attacker, defender, attacker.Position);
            }
            Check(lost!.DefenderWon && defender.Designation != null, "(a computer's defender promoted by beating the player's attack is named)");
            lost.UndoPromotions();
            Check(defender.Designation == null && !defender.IsVeteran, "breaking the fight off takes the name back with the promotion");

            // ENN names the units, in the user's words
            var random = new Random(7);
            game = World();
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 0, SubjectId = 1, ActorUnit = "Army", SubjectUnit = "Tank",
                                        ActorDesignation = "The Fighting Parrots", Promotion = "Veteran" });
            List<string> news = Headlines(game, 0, random);
            Check(news.Count == 1 && news[0].Contains("Emperor Alessi's unit designated The Fighting Parrots has won a battle against Emperor Napoleon")
                  && news[0].Contains("1 tank lost") && news[0].Contains("The unit has been promoted to Veteran"),
                $"a named winner is the headline's subject: \"{(news.Count > 0 ? news[0] : "")}\"");
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Army",
                                        ActorDesignation = "The Old Guard", SubjectDesignation = "The Fighting Parrots" });
            news = Headlines(game, 0, random);
            Check(news.Count == 1 && news[0].Contains("Emperor Alessi's unit designated The Fighting Parrots has lost a battle to Emperor Napoleon's unit designated The Old Guard"),
                $"a named loser too, and the winner's name: \"{(news.Count > 0 ? news[0] : "")}\"");
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 0, SubjectId = 1, ActorUnit = "Tank", SubjectUnit = "Tank", SubjectDesignation = "The Old Guard" });
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 0, SubjectId = 1, ActorUnit = "Army", SubjectUnit = "Army", ActorDesignation = "The Fighting Parrots", Promotion = "Elite" });
            news = Headlines(game, 0, random);
            Check(news.Count == 1 && news[0].Contains("2 battles") && news[0].Contains("Emperor Napoleon's losses include the unit designated The Old Guard")
                  && news[0].Contains("Emperor Alessi's unit designated The Fighting Parrots has been promoted to Elite"),
                $"two fights told as one still name both: \"{(news.Count > 0 ? news[0] : "")}\"");
            game.Report(new NewsEvent { Kind = NewsKind.Battle, SubjectId = 0, OtherId = 1, ActorUnit = "Tank", SubjectUnit = "Army", ActorDesignation = "The Old Guard" });
            news = Headlines(game, 0, random);
            Check(news.Count == 1 && news[0].Contains("Among them, Emperor Napoleon's unit designated The Old Guard"),
                $"and a fight neither side survived: \"{(news.Count > 0 ? news[0] : "")}\"");
            game.Report(new NewsEvent { Kind = NewsKind.Battle, ActorId = 1, SubjectId = 0, ActorUnit = "Tank", SubjectUnit = "Army" });
            news = Headlines(game, 0, random);
            Check(news.Count == 1 && !news[0].Contains("designated"), "an unnamed fight reads as before");

            // From a real fight: the computer's promoted winner is named in the report of the fight that made it
            game = World();
            game.Players[1].CommanderName = "Napoleon";
            Unit victor = Place(game, new Tank { Experience = Unit.VeteranAt - 1 }, 1, 9, 2);
            Win(game, victor, Place(game, new Army(), 0, 10, 2));
            news = Headlines(game, 0, random);
            Check(news.Count == 1 && news[0].Contains("Emperor Alessi has lost a battle to Emperor Napoleon's unit designated The Old Guard")
                  && news[0].Contains("The unit has been promoted to Veteran"),
                $"a real fight's report carries the name: \"{(news.Count > 0 ? news[0] : "")}\"");
        }

        private static void SupplyLineInfoOnTiles()
        {
            // The left island (x 0-3): a city at (0,2) and a steel mine at (3,2)
            Game game = TwoIslands();
            Player me = game.Players[0], foe = game.Players[1];
            Structure city = AddCity(game, 0, 0, 2);
            AddCity(game, 1, 10, 2);
            game.Map.GetTile(new TilePosition(3, 2)).Resource = ResourceType.Steel;
            var miner = Place(game, new Miner(), 0, 3, 2);
            Mine mine = game.BuildMine(miner, me);
            foreach (Player p in game.Players) p.UpdateVision(game.Map);

            Check(mine != null && mine.IsConnected && mine.SupplyPath.Count >= 3, "a mine with a land route to a city has a supply line");
            TilePosition onLine = mine.SupplyPath[1];
            var lines = game.SupplyLinesThrough(onLine, me);
            Check(lines.Count == 1 && lines[0].Mine == mine && lines[0].Destination == city && lines[0].Delivering && lines[0].YieldPerTurn == 1,
                "a tile on it reports the line: whose mine, steel at 1 a round, to which city, delivering");
            Check(game.SupplyLinesThrough(new TilePosition(9, 4), me).Count == 0, "a tile off it reports none");
            Check(game.SupplyLinesThrough(mine.Position, me).Count == 1 && game.SupplyLinesThrough(city.Position, me).Count == 1,
                "the mine's own tile and the city's are both ends of the line");

            Check(game.SupplyLinesThrough(onLine, foe).Count == 0, "an enemy who cannot see the mine is told nothing about the line");
            foe.FogOfWar[mine.Position] = VisibilityLevel.Visible;
            Check(game.SupplyLinesThrough(onLine, foe).Count == 1, "one who can see the mine is");

            var sapper = Place(game, new Sapper(), 1, onLine.X, onLine.Y);
            sapper.IsDisruptingSupply = true;
            game.UpdateSupplyLines();
            var cut = game.SupplyLinesThrough(onLine, me)[0];
            Check(!cut.Delivering && cut.CutBy == sapper, "a disrupting enemy sapper on the line cuts it, and is named as the cause");

            sapper.IsDisruptingSupply = false;
            var bystander = Place(game, new Army(), 1, onLine.X, onLine.Y);
            game.UpdateSupplyLines();
            Check(game.SupplyLinesThrough(onLine, me)[0].Delivering && game.SupplyBlocker(mine) == null,
                "an enemy unit merely standing on the line does not cut it: only a sapper sent to disrupt it does");

            city.IsUnderFullSiege = true;
            var besieged = game.SupplyLinesThrough(onLine, me)[0];
            Check(!besieged.Delivering && besieged.DestinationBesieged && besieged.CutBy == null, "a siege of the city at the far end stops delivery without cutting the line");
        }

        private static void AiClearsBlockedSupplyLines()
        {
            // An AI city at (2,2) and its steel mine at (9,2), the line between them along y=2. A Buildup AI
            // would rather walk to an unclaimed resource (17,5) than fight; a blocked line comes first.
            Game game = Plain(20, 7);
            Player human = game.Players[0], ai = game.Players[1];
            AddCity(game, 0, 18, 6);
            AddCity(game, 1, 2, 2);
            game.Map.GetTile(new TilePosition(9, 2)).Resource = ResourceType.Steel;
            game.Map.GetTile(new TilePosition(17, 5)).Resource = ResourceType.Oil;
            Mine mine = game.BuildMine(Place(game, new Miner(), 1, 9, 2), ai);
            TilePosition onLine = mine.SupplyPath[mine.SupplyPath.Count / 2];
            var sapper = Place(game, new Sapper(), 0, onLine.X, onLine.Y);
            sapper.IsDisruptingSupply = true;
            game.UpdateSupplyLines();
            Check(game.SupplyBlocker(mine) == sapper && !mine.IsConnected, "a disrupting sapper blocks the AI's line");

            var armies = new List<Army>();
            for (int i = 0; i < 3; i++) armies.Add(Place(game, new Army(), 1, onLine.X - 1 + i, 6));
            ai.Personality = new AIPersonality("Builder", AIPlaystyle.Buildup);
            foreach (Player p in game.Players) p.UpdateVision(game.Map);
            var before = armies.Select(a => Math.Max(Math.Abs(a.Position.X - onLine.X), Math.Abs(a.Position.Y - onLine.Y))).ToList();
            game.CurrentPlayerIndex = 1;
            var controller = new AIController(game);
            controller.ExecuteAITurn(ai);

            int Gap(Unit a) => Math.Max(Math.Abs(a.Position.X - onLine.X), Math.Abs(a.Position.Y - onLine.Y));
            int closer = armies.Where((a, i) => a.Life > 0 && Gap(a) < before[i]).Count();
            int sent = controller.BlockerHunters.TryGetValue(sapper, out int n) ? n : 0;
            Check(sent >= 1 && (closer >= 1 || sapper.Life <= 0),
                "armies near a blocked line go for the sapper before anything their playstyle prefers");
            Check(sent <= AIController.HuntersPerBlocker,
                $"no more than {AIController.HuntersPerBlocker} are sent for one sapper ({sent} were)");

            // Out of sight, or without one, nobody goes
            Game calm = Plain(20, 7);
            AddCity(calm, 0, 18, 6);
            AddCity(calm, 1, 2, 2);
            calm.Map.GetTile(new TilePosition(9, 2)).Resource = ResourceType.Steel;
            Mine quiet = calm.BuildMine(Place(calm, new Miner(), 1, 9, 2), calm.Players[1]);
            Check(calm.SupplyBlocker(quiet) == null, "an unblocked line has no blocker to hunt");
        }

        /// <summary>A small empire with something on every line of the Economy window (shared with the preview).</summary>
        internal static Game EconomySample()
        {
            Game game = TwoIslands(8);
            Player me = game.Players[0];
            var city = AddCity(game, 0, 1, 2);
            game.Map.GetTile(city.Position).Resource = ResourceType.Oil;          // a city on oil
            game.Map.GetTile(new TilePosition(3, 2)).Resource = ResourceType.Steel;
            game.BuildMine(Place(game, new Miner(), 0, 3, 2), me);               // a connected steel mine
            AddCity(game, 1, 10, 2);
            foreach (var (unit, x) in new (Unit, int)[] { (new Army(), 0), (new Army(), 0), (new Army(), 1), (new Army(), 1), (new Tank(), 2), (new Tank(), 2), (new Bomber(), 3), (new Bomber(), 3) })
            {
                Place(game, unit, 0, x, 4);
                unit.HomeStructureId = city.StructureId;
            }
            me.Gold = 41; me.Steel = 12; me.Oil = 7;
            game.UpdateSupplyLines();
            return game;
        }

        private static void AiSatellites()
        {
            Game g = Plain(40, 30);
            g.TurnNumber = 20;
            Player ai = g.Players[1];
            ai.IsAI = true;
            AddCity(g, 1, 30, 20);
            for (int i = 0; i < 3; i++) Place(g, new Army(), 1, 29 + i, 22);
            var brain = new AIController(g);

            Check(brain.DecideSpaceOrder(ai, _ => true) is MainWindow.SatelliteProductionOrder first && first.UnitType == typeof(OrbitingSatellite),
                "with an army to defend it, from round 15 an AI builds an orbiting satellite");
            g.TurnNumber = 5;
            Check(brain.DecideSpaceOrder(ai, _ => true) == null, "but not before round 15");
            g.TurnNumber = 20;
            Check(brain.DecideSpaceOrder(ai, t => t != typeof(OrbitingSatellite)) == null, "and not when it cannot afford one");

            var own = Place(g, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 1, 5, 5);
            ai.RegisterOrbitingSatellite(OrbitType.Horizontal);
            own.TurnsToLive = Satellite.LowWarning;
            Check(brain.DecideSpaceOrder(ai, _ => true)?.UnitType == typeof(SatelliteRepairMission),
                "a satellite of its own near its end gets a repair mission");
            own.TurnsToLive = 20;

            var theirs = Place(g, new OrbitingSatellite { Orbit = OrbitType.Vertical }, 0, 31, 21);
            ai.UpdateVision(g.Map);
            Check(brain.DecideSpaceOrder(ai, _ => true)?.UnitType == typeof(ASATSatellite), "an enemy satellite overhead gets an ASAT");
            g.Players[0].Units.Remove(theirs);
            g.Map.GetTile(theirs.Position).Units.Remove(theirs);

            // A finished geosynchronous satellite is stationed over the nearest enemy city it knows of
            Structure target = AddCity(g, 0, 10, 10);
            ai.FogOfWar[target.Position] = VisibilityLevel.Explored;
            var geo = new GeosynchronousSatellite { UnitId = g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1) };
            ai.Units.Add(geo);
            brain.HandleSatellites(ai);
            Check(geo.Position.Equals(target.Position) && g.Map.GetTile(target.Position).Units.Contains(geo),
                "an AI stations its geosynchronous satellite over the nearest enemy city it knows of");

            // With High Technology 2, a satellite about to fall is steered onto the enemy, away from its own
            ai.HasHighTechnology2 = true;
            var falling = Place(g, new OrbitingSatellite { Orbit = OrbitType.RightDiagonal }, 1, 2, 15);
            falling.TurnsToLive = 2;
            // its path next round: (3,16) .. (12,25)
            var enemies = new Unit[] { Place(g, new Army(), 0, 9, 22), Place(g, new Army(), 0, 10, 23), Place(g, new Tank(), 0, 8, 21) };
            Place(g, new Army(), 1, 4, 17);
            foreach (Unit e in enemies) ai.FogOfWar[e.Position] = VisibilityLevel.Visible;   // what its scouts see
            Check(brain.CrashScore(new TilePosition(9, 22), ai) > 0 && brain.CrashScore(new TilePosition(4, 17), ai) < 0,
                "a fall is scored by what it would do: enemy units seen count for it, its own against");
            brain.HandleSatellites(ai);
            Check(falling.CrashTarget is TilePosition aim && Math.Abs(aim.X - 9) <= 2 && Math.Abs(aim.Y - 22) <= 2,
                $"so a satellite about to fall is brought down on the enemy it can see ({(falling.CrashTarget is TilePosition a ? $"{a.X},{a.Y}" : "none")})");
        }

        // The plan's Part 1: the station takes an orbit but no orbit slot, one per player; shuttles take troops up and
        // land them; losing the station loses everything docked; the AI's own use of it is in AiOrbitalStation
        private static void OrbitalStationAndShuttles()
        {
            Game game = Plain(30, 12);
            Player me = game.Players[0];
            me.HasHighTechnology = true;
            me.Gold = me.Oil = 100;   // upkeep for the troops and the shuttle kept here: in deficit, nothing is built
            var city = (City)AddCity(game, 0, 3, 3);
            T Stored<T>(T unit) where T : Unit   // owned, kept at the city, on no tile
            {
                unit.UnitId = game.NextUnitId();
                unit.OwnerId = 0;
                unit.Position = new TilePosition(-1, -1);
                me.Units.Add(unit);
                return unit;
            }

            // Troops older than their shuttle: a lost station must still take them (PurgeLostCargo's chain)
            var tank = Stored(new Tank()); city.MotorPool.Add(tank);
            var army = Stored(new Army()); city.Barracks.Add(army);
            var spare = Stored(new Army()); city.Barracks.Add(spare);
            var shuttle = Stored(new Shuttle()); city.MotorPool.Add(shuttle);
            Check(city.GetDefenseBonus() == City.WallDefense + 3 * 3, "a shuttle waiting in the motor pool is no garrison (three troops count, the shuttle does not)");
            Check(new City().CanBuildUnit(typeof(Shuttle)) && !new Base().CanBuildUnit(typeof(Shuttle)), "shuttles are built at cities only");
            Check(!game.LaunchShuttle(shuttle, city, new List<LandUnit> { tank, army }, out string? why) && why!.Contains("no orbital station"),
                "with no station up, a shuttle cannot launch: " + why);

            // Ordered on an orbit: one per player, counting the queue; up beside the city; no orbit slot taken
            Check(!game.HasOrQueuedStation(me), "a player with no station may order one");
            city.ProductionQueue.Enqueue(new MainWindow.SatelliteProductionOrder(typeof(OrbitalStation), "Orbital Station", OrbitType.Horizontal));
            Check(game.HasOrQueuedStation(me), "one on order counts, so a second cannot be paid for while the first is built");
            city.CurrentProductionProgress = 100000;
            Round(game);
            OrbitalStation? station = me.Units.OfType<OrbitalStation>().SingleOrDefault();
            Check(station != null && station.Position.X >= 0 && game.Map.GetTile(station.Position).Units.Contains(station)
                  && station.Orbit == OrbitType.Horizontal && game.Launches.Any(l => l.Satellite == station),
                "a station built at a city goes up beside it, on the orbit it was ordered on, and is a launch for the window");
            Check(me.DeployedOrbitTypes.Count == 0, "it takes none of the four orbit slots the orbiting satellites use");
            Check(game.HasOrQueuedStation(me) && game.StationOf(me) == station, "and while it is up, that is the player's one station");
            game.Launches.Clear();
            TilePosition launchedAt = station!.Position;
            Round(game);
            Check(station.Position.Equals(new TilePosition(launchedAt.X + OrbitingSatellite.StepsPerRound, launchedAt.Y))
                  && game.SatelliteMoves.Count(m => m.Unit == station) == OrbitingSatellite.StepsPerRound,
                $"from the next round it follows its orbit, {OrbitingSatellite.StepsPerRound} squares a round, every step recorded for the replay");
            Check(game.FlightPath(station).Count > 1 + OrbitingSatellite.StepsPerRound, "and it has a flight path to be steered along, as an orbiting satellite does");

            city.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Shuttle), "Shuttle"));
            city.CurrentProductionProgress = 100000;
            Round(game);
            Shuttle? built = me.Units.OfType<Shuttle>().FirstOrDefault(s => s != shuttle);
            Check(built != null && city.MotorPool.Contains(built) && built.Position.X < 0 && !me.Units.Any(u => u is Shuttle && u.Position.X >= 0),
                "a shuttle built at a city waits in its motor pool for its launch, off the map");

            // Launch: one or two land units from this city, docked at once
            Check(!game.LaunchShuttle(shuttle, city, new List<LandUnit> { tank, army, spare }, out why), "a shuttle refuses a third passenger: " + why);
            Check(game.LaunchShuttle(shuttle, city, new List<LandUnit> { tank, army }, out why), "a shuttle launches with two units" + (why == null ? "" : ": " + why));
            Check(!city.MotorPool.Contains(shuttle) && !city.MotorPool.Contains(tank) && !city.Barracks.Contains(army) && city.Barracks.Contains(spare)
                  && station.Docked.SequenceEqual(new[] { shuttle }) && shuttle.Cargo.SequenceEqual(new LandUnit[] { tank, army })
                  && shuttle.CarriedBy == station && tank.CarriedBy == shuttle && army.CarriedBy == shuttle
                  && tank.Position.X < 0 && shuttle.Position.X < 0 && me.Units.Contains(tank) && me.Units.Contains(shuttle),
                "it takes both from the city up to the station, docked at once, still the player's");
            for (int i = 0; i < OrbitalStation.DockCapacity - 1; i++) { var filler = Stored(new Shuttle()); filler.CarriedBy = station; station.Docked.Add(filler); }
            var late = Stored(new Shuttle()); city.MotorPool.Add(late);
            Check(!game.CanLaunchShuttle(late, city, new List<LandUnit> { spare }, out why) && why!.Contains("docks"), "with every dock taken, no more can go up: " + why);
            foreach (Shuttle filler in station.Docked.Skip(1).ToList()) { station.Docked.Remove(filler); me.Units.Remove(filler); }

            // Landing squares: anywhere empty it can stand, beside an enemy city but not on it
            Structure enemyCity = AddCity(game, 1, 20, 8);
            var water = new TilePosition(25, 2);
            game.Map.GetTile(water).Terrain = TerrainType.Ocean;
            var peak = new TilePosition(25, 5);
            game.Map.GetTile(peak).Terrain = TerrainType.Mountain;
            var guard = Place(game, new Army(), 1, 15, 6);
            var squares = new HashSet<TilePosition>(game.ShuttleLandingSquares(shuttle));
            Check(squares.Contains(new TilePosition(19, 8)) && !squares.Contains(enemyCity.Position) && !squares.Contains(water)
                  && !squares.Contains(peak) && !squares.Contains(guard.Position) && squares.Contains(new TilePosition(1, 10)),
                "a shuttle may land anywhere on empty ground its troops can stand on: beside an enemy city, not on it, nor on water, a tank on a mountain, or anyone");
            // The window marks squares as the player knows them: an enemy in fog does not show as a hole
            var lurker = Place(game, new Army(), 1, 10, 10);
            me.UpdateVision(game.Map);
            for (int dx = -1; dx <= 1; dx++)   // ground the player has explored, but cannot see now
                for (int dy = -1; dy <= 1; dy++)
                    me.FogOfWar[new TilePosition(lurker.Position.X + dx, lurker.Position.Y + dy)] = VisibilityLevel.Explored;
            foreach (var p in new[] { new TilePosition(19, 8), new TilePosition(18, 8), enemyCity.Position, water, peak, guard.Position })
                me.FogOfWar[p] = VisibilityLevel.Visible;
            var known = new HashSet<TilePosition>(game.ShuttleLandingSquares(shuttle, me));
            Check(known.Contains(lurker.Position) && !game.ShuttleLandingSquares(shuttle).Contains(lurker.Position) && !known.Contains(guard.Position) && !known.Contains(enemyCity.Position),
                "the squares marked for the player leave out only what the player can see: an enemy in fog is not given away");
            Check(!game.DropShuttle(station, shuttle, lurker.Position, out why) && why!.Contains("not clear"), "landing on it is still refused, as the landing zone not clear: " + why);
            game.Players[1].Units.Remove(lurker); game.Map.GetTile(lurker.Position).Units.Remove(lurker);

            Check(!game.DropShuttle(station, shuttle, enemyCity.Position, out why) && why!.Contains("cannot land on")
                  && station.Docked.Contains(shuttle) && shuttle.Cargo.Count == 2 && tank.Position.X < 0,
                "an illegal square is refused, and nothing changes: " + why);
            Check(!game.DropShuttle(station, shuttle, water, out _) && !game.DropShuttle(station, shuttle, guard.Position, out _),
                "and so are water and an occupied square");

            game.Players[1].FogOfWar[new TilePosition(19, 8)] = VisibilityLevel.Visible;   // the city's lookouts see the landing
            game.News.Clear();
            Check(game.DropShuttle(station, shuttle, new TilePosition(19, 8), out why), "a drop beside the enemy city is allowed" + (why == null ? "" : ": " + why));
            Check(tank.Position.Equals(new TilePosition(19, 8)) && game.Map.GetTile(tank.Position).Units.Contains(tank)
                  && Math.Max(Math.Abs(army.Position.X - 19), Math.Abs(army.Position.Y - 8)) == 1 && game.Map.GetTile(army.Position).Units.Contains(army)
                  && tank.CarriedBy == null && army.CarriedBy == null && tank.MovementPoints == 0 && army.MovementPoints == 0,
                "the troops land there and beside it, on their own feet, with no movement left this turn");
            Check(shuttle.Life <= 0 && !me.Units.Contains(shuttle) && !station.Docked.Contains(shuttle), "and the shuttle is lost");
            NewsEvent? dropNews = game.News.FirstOrDefault(n => n.Kind == NewsKind.OrbitalDrop);
            Check(game.ShuttleDrops.Count == 1 && game.ShuttleDrops.Peek().Landed.Count == 2 && dropNews != null
                  && NewsDesk.Reportable(dropNews, 0) && NewsDesk.Reportable(dropNews, 1)
                  && !NewsDesk.Reportable(new NewsEvent { Kind = NewsKind.OrbitalDrop, ActorId = 0, SeenBy = new List<int>() }, 1),
                "the landing is recorded for the window, and is news to the lander and to whoever saw the square, no one else");
            var headlines = Headlines(game, 1, new Random(2));
            Check(headlines.Any(h => h.Contains("landed troops from orbit") && h.Contains("1 tank")), "it makes a headline: " + string.Join(" / ", headlines));

            // The station falls with a loaded shuttle docked: the shuttle and its troops are lost with it
            var a1 = Stored(new Army()); city.Barracks.Add(a1);
            var a2 = Stored(new Army()); city.Barracks.Add(a2);
            var second = Stored(new Shuttle()); city.MotorPool.Add(second);
            Check(game.LaunchShuttle(second, city, new List<LandUnit> { a1, a2 }, out why), "a second shuttle goes up" + (why == null ? "" : ": " + why));
            game.News.Clear();
            station.TurnsToLive = 1;
            Round(game);
            Check(station.Life <= 0 && !me.Units.Contains(station) && !me.Units.Contains(second) && !me.Units.Contains(a1) && !me.Units.Contains(a2)
                  && me.Units.All(u => u.CarriedBy == null || (u.CarriedBy.Life > 0 && me.Units.Contains(u.CarriedBy))),
                "when the station falls, its docked shuttle and the troops aboard are lost with it");
            Check(game.Crashes.Any(c => c.Satellite == station && c.Aboard == 2) && game.News.Any(n => n.Kind == NewsKind.SatelliteDown && n.Aboard == 2),
                "and the fall's report counts the troops lost aboard");
            Check(!game.HasOrQueuedStation(me), "with it gone, the player may order another");

            // Shot down by an ASAT: the same, and a special report for everyone
            Game sky = Plain(12, 14);
            Player owner = sky.Players[0];
            var target = Place(sky, new OrbitalStation { Orbit = OrbitType.Vertical }, 0, 5, 0);
            var hunter = Place(sky, new ASATSatellite(), 1, 5, 9);
            var up = new Shuttle { UnitId = sky.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = target };
            var r1 = new Army { UnitId = sky.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = up };
            var r2 = new Tank { UnitId = sky.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = up };
            owner.Units.Insert(0, r1); owner.Units.Insert(0, r2); owner.Units.Add(up);   // troops listed before their shuttle
            up.Cargo.AddRange(new LandUnit[] { r1, r2 });
            target.Docked.Add(up);
            Check(!sky.IsPlayerEliminated(owner), "a power whose only forces are a station and troops aboard it is not eliminated");
            Round(sky);
            Check(target.Life <= 0 && hunter.Life <= 0 && owner.Units.Count == 0, "an ASAT kill destroys the station, its shuttle and everyone aboard");
            NewsEvent? lost = sky.News.FirstOrDefault(n => n.Kind == NewsKind.StationLost);
            Check(lost != null && lost.Aboard == 2 && lost.ActorId == 1 && lost.SubjectId == 0 && NewsDesk.Reportable(lost, 0) && NewsDesk.Reportable(lost, 1),
                "and is a report for every player");
            var report = Headlines(sky, 1, new Random(4));
            Check(report.Any(h => h.Contains("SPECIAL REPORT") && h.Contains("orbital station") && h.Contains("2 troops")), "a special report: " + string.Join(" / ", report));
            Check(sky.IsPlayerEliminated(owner), "with the station gone and nothing else, that power is out");

            // Disbanded (one clean-up, not one per player as a blast or an ASAT runs): troops listed before their
            // shuttle must still go with it
            Game spare2 = Plain(8, 8);
            Player keeper = spare2.Players[0];
            var home = Place(spare2, new OrbitalStation(), 0, 2, 2);
            var ferry = new Shuttle { UnitId = spare2.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = home };
            var passenger = new Army { UnitId = spare2.NextUnitId(), OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = ferry };
            keeper.Units.Insert(0, passenger); keeper.Units.Add(ferry);
            ferry.Cargo.Add(passenger); home.Docked.Add(ferry);
            spare2.DisbandUnit(home);
            Check(keeper.Units.Count == 0 && passenger.Life <= 0, "a station disbanded takes its shuttles and their troops with it, however they are listed");
        }

        private static void AiOrbitalStation()
        {
            Game g = Plain(40, 30);
            g.TurnNumber = AIController.StationStartRound + 5;
            Player ai = g.Players[1];
            ai.IsAI = true;
            ai.HasHighTechnology = true;
            var front = (City)AddCity(g, 1, 20, 15);
            var rear = (City)AddCity(g, 1, 36, 26);
            AddCity(g, 1, 36, 4);
            AddCity(g, 1, 30, 28);
            for (int i = 0; i < 8; i++) Place(g, new Army(), 1, 30 + i % 4, 10 + i / 4);
            var brain = new AIController(g);
            Func<Type, bool> stationOnly = t => t == typeof(OrbitalStation) || t == typeof(Shuttle);

            Check(brain.DecideSpaceOrder(ai, stationOnly) is MainWindow.SatelliteProductionOrder order && order.UnitType == typeof(OrbitalStation)
                  && order.OrbitType != OrbitType.Polar,
                "with High Technology, four cities and bases and past round 30, an AI orders an orbital station on one of the four orbits");
            g.TurnNumber = AIController.StationStartRound - 5;
            Check(brain.DecideSpaceOrder(ai, stationOnly) == null, "but not before round 30");
            g.TurnNumber = AIController.StationStartRound + 5;
            ai.HasHighTechnology = false;
            Check(brain.DecideSpaceOrder(ai, stationOnly) == null, "nor without High Technology");
            ai.HasHighTechnology = true;
            Structure fourth = ai.Structures.Last();
            ai.Structures.Remove(fourth);
            Check(brain.DecideSpaceOrder(ai, stationOnly) == null, "nor with three cities and bases");
            ai.Structures.Add(fourth);
            rear.ProductionQueue.Enqueue(new MainWindow.SatelliteProductionOrder(typeof(OrbitalStation), "Orbital Station", OrbitType.Horizontal));
            Check(brain.DecideSpaceOrder(ai, stationOnly) == null, "and only one: the one on order counts");

            // A queued station on an orbit does not take that orbit from its satellites
            foreach (OrbitType o in new[] { OrbitType.Vertical, OrbitType.RightDiagonal, OrbitType.LeftDiagonal }) ai.RegisterOrbitingSatellite(o);
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(OrbitingSatellite)) is MainWindow.SatelliteProductionOrder sat
                  && sat.UnitType == typeof(OrbitingSatellite) && sat.OrbitType == OrbitType.Horizontal,
                "a station on order on the Horizontal orbit leaves that orbit free for an orbiting satellite");
            foreach (OrbitType o in new[] { OrbitType.Vertical, OrbitType.RightDiagonal, OrbitType.LeftDiagonal }) ai.UnregisterOrbitingSatellite(o);
            rear.ProductionQueue.Clear();

            // With the station up: a shuttle per free dock, at the city nearest the front
            var station = Place(g, new OrbitalStation { Orbit = OrbitType.Vertical }, 1, 2, 2);
            Structure near = AddCity(g, 0, 26, 15);
            Structure far = AddCity(g, 0, 6, 26);
            ai.FogOfWar[near.Position] = VisibilityLevel.Explored;
            ai.FogOfWar[far.Position] = VisibilityLevel.Explored;
            Check(brain.FrontCity(ai) == front, "its city nearest a known enemy city is its front");
            Check(brain.DecideSpaceOrder(ai, stationOnly, front)?.UnitType == typeof(Shuttle), "a station up with docks free gets a shuttle, built at the front city");
            Check(brain.DecideSpaceOrder(ai, stationOnly, rear) == null, "and not at its other cities");

            // Launch: the city's two strongest troops, tanks then armies, go up
            T Kept<T>(T unit, bool vehicle) where T : LandUnit
            {
                unit.UnitId = g.NextUnitId(); unit.OwnerId = 1; unit.Position = new TilePosition(-1, -1);
                ai.Units.Add(unit);
                if (vehicle) front.MotorPool.Add(unit); else front.Barracks.Add(unit);
                return unit;
            }
            var sapper = Kept(new Sapper(), false);
            var foot = Kept(new Army(), false);
            var gun = Kept(new Artillery(), true);
            var armour = Kept(new Tank(), true);
            var shuttle = new Shuttle { UnitId = g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1) };
            ai.Units.Add(shuttle);
            front.MotorPool.Add(shuttle);
            brain.LaunchShuttles(ai);
            Check(station.Docked.Contains(shuttle) && shuttle.Cargo.Contains(armour) && shuttle.Cargo.Contains(foot) && shuttle.Cargo.Count == 2
                  && front.Barracks.Contains(sapper) && front.MotorPool.Contains(gun),
                "a shuttle in the motor pool goes up with the tank and the army, the strongest troops kept there");
            Check(brain.DecideSpaceOrder(ai, stationOnly, front)?.UnitType == typeof(Shuttle), "and while docks are still free, it orders another");

            // Drop: beside the enemy city with the fewest visible defenders, when the troops would take it on
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    ai.FogOfWar[new TilePosition(near.Position.X + dx, near.Position.Y + dy)] = VisibilityLevel.Visible;
                    ai.FogOfWar[new TilePosition(far.Position.X + dx, far.Position.Y + dy)] = VisibilityLevel.Visible;
                }
            Place(g, new Army(), 0, near.Position.X - 1, near.Position.Y);   // one defender: thinly held, so a candidate too
            Check(brain.ChooseDrop(ai, shuttle) is TilePosition aim && Math.Max(Math.Abs(aim.X - far.Position.X), Math.Abs(aim.Y - far.Position.Y)) == 1,
                "it picks a landing square beside the enemy city with the fewest visible defenders (none), not the one held by one nearer its front");
            brain.DropFromOrbit(ai);
            Check(!ai.Units.Contains(shuttle) && Math.Max(Math.Abs(armour.Position.X - far.Position.X), Math.Abs(armour.Position.Y - far.Position.Y)) == 1
                  && foot.Position.X >= 0 && foot.CarriedBy == null,
                "and lands there, losing the shuttle");

            // A strongly held, unworn city is left alone
            Place(g, new Tank(), 0, near.Position.X + 1, near.Position.Y);
            var again = new Shuttle { UnitId = g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1), CarriedBy = station };
            var lone = new Army { UnitId = g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1), CarriedBy = again };
            ai.Units.Add(again); ai.Units.Add(lone);
            again.Cargo.Add(lone);
            station.Docked.Add(again);
            g.Players[0].Structures.Remove(far);
            g.Map.GetTile(far.Position).Structure = null!;   // Tile.Structure predates nullable; null is an empty square
            for (int dx = -1; dx <= 1; dx++)   // the landing redrew the AI's sight from its own units; its scouts still watch this one
                for (int dy = -1; dy <= 1; dy++)
                    ai.FogOfWar[new TilePosition(near.Position.X + dx, near.Position.Y + dy)] = VisibilityLevel.Visible;
            brain.SetPlaystyle(AIPlaystyle.Aggressive);   // it would take on anything: only the worn-or-thinly-held rule keeps it up
            Check(brain.ChooseDrop(ai, again) == null, "against a full-strength city with two defenders in sight, it stays up, however aggressive");
        }

        // The plan's Part 2: what an ICBM does where it lands, its range, each defence stopping it on a fixed roll and
        // letting it through on a miss, the news, the Missile Defence upgrade and where the two new pieces go when
        // built. The AI's own use of them is in AiNuclearMissiles.
        private static Game PlainWorld(int width, int height, int players)
        {
            var game = new Game(width, height, players, 0, 0, 0);
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    game.Map.GetTile(new TilePosition(x, y)).Terrain = TerrainType.Plains;
            return game;
        }

        // A missile in the city's motor pool, owned and off the map, as production leaves one
        private static ICBM Stock(Game game, City at)
        {
            var missile = new ICBM { UnitId = game.NextUnitId(), OwnerId = at.OwnerId, Position = new TilePosition(-1, -1) };
            game.Players[at.OwnerId].Units.Add(missile);
            at.MotorPool.Add(missile);
            return missile;
        }

        // Round() is two turns, which is a round only with two players
        private static void FullRound(Game game)
        {
            do game.NextTurn(); while (game.CurrentPlayerIndex != 0);
            game.ProductionMessages.Clear();
        }

        private static void NuclearMissiles()
        {
            Game game = PlainWorld(60, 40, 3);
            Player me = game.Players[0];
            me.Gold = me.Oil = 100;   // upkeep for what is built here: in deficit, nothing is built
            var home = (City)AddCity(game, 0, 5, 20);

            // Built: the missile waits in the motor pool; the missile defence satellite waits off the map for its station
            home.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(ICBM), "ICBM"));
            home.CurrentProductionProgress = 100000;
            FullRound(game);
            ICBM? missile = me.Units.OfType<ICBM>().SingleOrDefault();
            Check(missile != null && home.MotorPool.Contains(missile) && missile.Position.X < 0 && home.GetDefenseBonus() == City.WallDefense,
                "an ICBM built at a city waits in its motor pool, off the map, and is no garrison");
            home.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(MissileDefenceSatellite), "Missile Defence Satellite"));
            home.CurrentProductionProgress = 100000;
            game.Launches.Clear();
            FullRound(game);
            MissileDefenceSatellite? shield = me.Units.OfType<MissileDefenceSatellite>().SingleOrDefault();
            Check(shield != null && shield.Position.X < 0 && shield.HoldsStation && game.Launches.Any(l => l.Satellite == shield)
                  && !game.MissileDefencesCovering(home.Position, 1).Any(),
                "a missile defence satellite goes up and waits off the map for its station, as a geosynchronous one does, covering nothing until placed");
            me.Units.Remove(shield!);
            var fort = (Base)game.CreateStructure(typeof(Base), new TilePosition(5, 30), 0);
            me.Structures.Add(fort);
            game.Map.GetTile(fort.Position).Structure = fort;
            fort.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(ICBM), "ICBM"));
            fort.CurrentProductionProgress = 100000;
            FullRound(game);
            ICBM? fortMissile = me.Units.OfType<ICBM>().FirstOrDefault(m => m != missile);
            Check(fortMissile != null && fort.MotorPool.Contains(fortMissile) && fortMissile.Position.X < 0, "and one built at a base waits in the base's motor pool");

            // Range: 30 squares, the larger of the gaps, from the structure that keeps it
            var target = (City)AddCity(game, 1, 30, 20);
            target.MaxLife = target.Life = 250;
            Check(!game.CanFireICBM(missile!, home, new TilePosition(5 + ICBM.Range + 1, 21), out string? why) && why!.Contains("out of range")
                  && game.FireICBM(missile!, home, new TilePosition(5 + ICBM.Range + 1, 21), out _) == null
                  && home.MotorPool.Contains(missile!) && me.Units.Contains(missile!) && me.ICBMsFired == 0,
                $"a square {ICBM.Range + 1} away is out of range: refused, and the missile stays where it is ({why})");
            Check(game.CanFireICBM(missile!, home, new TilePosition(5 + ICBM.Range, 20 - ICBM.Range + 11), out _), $"one {ICBM.Range} away is in range");
            Check(!game.CanFireICBM(missile!, fort, target.Position, out why), "a missile is fired only from the structure that keeps it: " + why);

            // The hit: everyone on the square, 100 to what stands there, 3 across the 5 by 5 round it
            var onSquare = new Unit[] { Place(game, new Tank(), 1, 30, 20), Place(game, new Army(), 1, 30, 20) };
            var ring = Place(game, new Tank(), 1, 32, 21); ring.MaxLife = ring.Life = 5;
            var bystander = Place(game, new Army(), 2, 28, 18); bystander.MaxLife = bystander.Life = 5;
            var outside = Place(game, new Tank(), 1, 33, 20); outside.MaxLife = outside.Life = 5;
            var overhead = Place(game, new GeosynchronousSatellite(), 1, 30, 20);
            var kept = new Army { UnitId = game.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1) };
            game.Players[1].Units.Add(kept); target.Barracks.Add(kept);
            var neighbour = (City)AddCity(game, 2, 31, 22);
            neighbour.MaxLife = neighbour.Life = 40;
            int rolls = 0;
            game.Roll = () => { rolls++; return 0.0; };   // any defence would stop it: none covers this square
            game.News.Clear();
            Game.MissileStrike? strike = game.FireICBM(missile!, home, target.Position, out why);
            Check(strike != null && !strike.Intercepted && rolls == 0 && target.Life == 250 - Game.HydrogenBombDamage && strike.StructureDamage == Game.HydrogenBombDamage
                  && Game.HydrogenBombDamage == 100,
                $"with no defence covering it, it lands: 100 to the city on the square and no more, the ring adding nothing to it ({target.Life}/250)" + (why == null ? "" : ": " + why));
            Check(onSquare.All(u => u.Life <= 0 && !game.Players[1].Units.Contains(u)) && game.Map.GetTile(target.Position).Units.All(u => u is Satellite),
                "every unit on the square is destroyed");
            Check(ring.Life == 2 && bystander.Life == 2 && neighbour.Life == 37 && outside.Life == 5 && overhead.Life > 0 && kept.Life > 0,
                $"and {Game.ICBMBlastDamage} to every unit and structure within {Game.ICBMBlastRadius} squares, whoever owns them; three squares off, a satellite overhead and troops inside the city are untouched");
            Check(missile!.Life <= 0 && !me.Units.Contains(missile) && !home.MotorPool.Contains(missile) && me.ICBMsFired == 1,
                "the missile is spent, and its owner's count of missiles fired goes up");
            Check(game.MissileStrikes.Count == 1 && strike!.UnitsLost.Count == 2 && strike.UnitsDamaged == 2 && strike.StructuresHit.Contains(target)
                  && strike.StructuresHit.Contains(neighbour) && strike.Place == target.GetName() && strike.From.Equals(home.Position),
                "the strike is recorded for the window: from where, at what, what was lost, damaged and hit");
            NewsEvent? boom = game.News.FirstOrDefault(n => n.Kind == NewsKind.NuclearStrike);
            Check(boom != null && boom.ActorId == 0 && boom.SubjectId == 1 && boom.Casualties == 2
                  && NewsDesk.Reportable(boom, 0) && NewsDesk.Reportable(boom, 1) && NewsDesk.Reportable(boom, 2),
                "it is news to every power");
            var headlines = Headlines(game, 2, new Random(3));
            Check(headlines.Any(h => h.Contains("SPECIAL REPORT") && h.Contains("nuclear missile") && h.Contains(target.GetName()) && h.Contains("2 units")
                                     && NewsCommentators.All.Any(c => h.Contains(c.Credit))),
                "a special report, with a commentator always brought on: " + string.Join(" / ", headlines));

            // Interception: each defence covering the target rolls once, in turn; the first success stops it in the air
            (Game g, City from, City aim, ICBM shot) Duel(int aimX = 25, int aimY = 20)
            {
                Game g = PlainWorld(60, 40, 3);
                var from = (City)AddCity(g, 0, 5, 20);
                var aim = (City)AddCity(g, 1, aimX, aimY);
                aim.MaxLife = aim.Life = 250;
                return (g, from, aim, Stock(g, from));
            }
            int asked = 0;
            Func<double> Scripted(List<double> values) => () => values[asked++];

            var duel = Duel();
            var guard = Place(duel.g, new MissileDefenceSatellite(), 1, 25 + MissileDefenceSatellite.FootprintRadius, 20 - 5);   // at the edge of its footprint
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.69 });
            duel.g.News.Clear();
            var caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && caught.InterceptedBy?.Satellite == guard && asked == 1 && duel.aim.Life == 250 && caught.UnitsLost.Count == 0
                  && duel.shot.Life <= 0 && duel.g.MissileStrikes.Count == 1,
                $"an enemy missile defence satellite {MissileDefenceSatellite.FootprintRadius} squares off stops it on a roll under {MissileDefenceSatellite.InterceptChance:0.00} (0.69): nothing on the ground is hit, and the missile is spent");
            NewsEvent? stopped = duel.g.News.FirstOrDefault(n => n.Kind == NewsKind.MissileIntercepted);
            var report = Headlines(duel.g, 2, new Random(8));
            Check(stopped != null && stopped.ActorId == 0 && stopped.SubjectId == 1 && NewsDesk.Reportable(stopped, 2)
                  && report.Any(h => h.Contains("shot down") && h.Contains("missile defence satellite") && NewsCommentators.All.Any(c => h.Contains(c.Credit))),
                "the interception is world news, with a commentator on it: " + string.Join(" / ", report));
            Check(NewsCommentators.All.All(c => c.Lines.ContainsKey(NewsCommentators.Topic.Interception)), "and every one of the four regulars has something to say about one");
            bool alwaysVoiced = true;
            for (int i = 0; i < 40; i++)   // one seeded turn could bring a commentator on by chance; "always" needs many
            {
                Game world = PlainWorld(10, 10, 2);
                world.Report(new NewsEvent { Kind = NewsKind.MissileIntercepted, ActorId = 0, SubjectId = 1, SubjectUnit = "missile defence satellite", Place = "Carthage" });
                world.Report(new NewsEvent { Kind = NewsKind.NuclearStrike, ActorId = 1, SubjectId = 0, SubjectUnit = "Rome", Place = "Rome", Casualties = 1 });
                List<string> said = Headlines(world, 0, new Random(100 + i));
                alwaysVoiced &= said.Count == 2 && said.All(h => NewsCommentators.All.Any(c => h.Contains(c.Credit)));
            }
            Check(alwaysVoiced, "a strike and an interception bring a commentator on every time, not one headline in two (40 turns of both)");

            duel = Duel();
            Place(duel.g, new MissileDefenceSatellite(), 1, 25, 20);
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.70 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && !caught.Intercepted && asked == 1 && duel.aim.Life == 150, "on a roll of 0.70 the satellite misses, and the missile lands");

            // Aimed near the corner, so that a satellite still waiting at (-1,-1) for its station would be "in range" if
            // its being off the map were not checked
            duel = Duel(4, 4);
            Place(duel.g, new MissileDefenceSatellite(), 1, 4 + MissileDefenceSatellite.FootprintRadius + 1, 4);   // just outside
            Place(duel.g, new MissileDefenceSatellite(), 0, 4, 5);   // the firer's own
            var waiting = new MissileDefenceSatellite { UnitId = duel.g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1) };
            duel.g.Players[1].Units.Add(waiting);   // built, not yet stationed
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.0, 0.0, 0.0 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && !caught.Intercepted && asked == 0 && duel.aim.Life == 150,
                "a satellite whose footprint stops a square short, the firer's own, and one still waiting for its station do not roll at all");

            duel = Duel();
            duel.aim.HasMissileDefence = true;
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.49 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && caught.InterceptedBy?.Structure == duel.aim && asked == 1 && duel.aim.Life == 250,
                $"a city with Missile Defence stops a missile aimed at it on a roll under {CivicUpgrades.MissileDefenceChance:0.00} (0.49)");
            duel = Duel();
            duel.aim.HasMissileDefence = true;
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.50 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && !caught.Intercepted && asked == 1 && duel.aim.Life == 150, "and misses on 0.50");

            duel = Duel();
            var tooFar = (City)AddCity(duel.g, 2, 25, 20 + CivicUpgrades.MissileDefenceRange + 1);   // first by id: it would roll first
            tooFar.HasMissileDefence = true;
            var cover = (City)AddCity(duel.g, 2, 25 + CivicUpgrades.MissileDefenceRange, 20 + 1);
            cover.HasMissileDefence = true;
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.10 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && caught.InterceptedBy?.Structure == cover && asked == 1,
                $"a third power's city {CivicUpgrades.MissileDefenceRange} squares from the target covers it too; one {CivicUpgrades.MissileDefenceRange + 1} off does not roll");

            duel = Duel();
            Place(duel.g, new MissileDefenceSatellite(), 1, 20, 22);
            duel.aim.HasMissileDefence = true;
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.95, 0.20 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && caught.InterceptedBy?.Structure == duel.aim && asked == 2,
                "with both, the satellite rolls first; when it misses, the city's own defences roll, and any success stops it");
            duel = Duel();
            var first = Place(duel.g, new MissileDefenceSatellite(), 1, 20, 22);
            duel.aim.HasMissileDefence = true;
            asked = 0; duel.g.Roll = Scripted(new List<double> { 0.10 });
            caught = duel.g.FireICBM(duel.shot, duel.from, duel.aim.Position, out _);
            Check(caught != null && caught.InterceptedBy?.Satellite == first && asked == 1, "and once one has stopped it, nobody else rolls");

            // The Missile Defence upgrade: High Technology, steel and people, at one city or base
            Game shop = PlainWorld(10, 10, 2);
            Player buyer = shop.Players[0];
            Structure town = AddCity(shop, 0, 3, 3);
            town.Population = 40;
            buyer.Steel = 20;
            bool Refused(string because) =>
                !CivicUpgrades.CanBuyMissileDefence(buyer, town, out string? reason) && reason!.Contains(because) && !CivicUpgrades.BuyMissileDefence(buyer, town);
            Check(Refused("High Technology"), "Missile Defence cannot be bought without High Technology");
            buyer.HasHighTechnology = true;
            buyer.Steel = CivicUpgrades.SteelCostMissileDefence - 1;
            Check(Refused("steel"), "nor without the steel");
            buyer.Steel = 20;
            town.Population = CivicUpgrades.CostMissileDefence;
            Check(Refused("populace"), "nor by a structure it would empty");
            town.Population = 40;
            Check(CivicUpgrades.BuyMissileDefence(buyer, town) && town.HasMissileDefence && town.Population == 40 - CivicUpgrades.CostMissileDefence
                  && buyer.Steel == 20 - CivicUpgrades.SteelCostMissileDefence && CivicUpgrades.CostMissileDefence == 15 && CivicUpgrades.SteelCostMissileDefence == 8,
                "with all three it is bought for 15 populace and 8 steel, at that structure");
            Check(Refused("already"), "and only once there");
            Check(CivicUpgrades.EffectMissileDefence.Contains("50%") && CivicUpgrades.EffectMissileDefence.Contains($"{CivicUpgrades.MissileDefenceRange} tiles"),
                $"it says what it does, in the engine's own figures: \"{CivicUpgrades.EffectMissileDefence}\"");

            // Mission Control names orbits as the player reads them, and says what a missile defence satellite does
            string diagonal = MissionControlWindow.Describe(new OrbitingSatellite { Orbit = OrbitType.RightDiagonal });
            string station = MissionControlWindow.Describe(new OrbitalStation { Orbit = OrbitType.LeftDiagonal });
            string guardian = MissionControlWindow.Describe(new MissileDefenceSatellite());
            Check(diagonal.StartsWith("Right Diagonal orbit") && station.StartsWith("Left Diagonal orbit") && guardian.Contains("70%") && guardian.Contains("12 squares"),
                $"Mission Control reads \"{diagonal}\", \"{station.Split(';')[0]}\" and \"{guardian}\"");
        }

        private static void AiNuclearMissiles()
        {
            Game g = PlainWorld(60, 40, 3);
            g.TurnNumber = AIController.SpaceStartRound + 10;
            Player ai = g.Players[1];
            ai.IsAI = true;
            var front = (City)AddCity(g, 1, 30, 20);
            var farCity = (City)AddCity(g, 1, 50, 35);
            farCity.Population = 10;
            for (int i = 0; i < 6; i++) Place(g, new Army(), 1, 40 + i, 5);
            var brain = new AIController(g);
            Func<Type, bool> nuclearOnly = t => t == typeof(ICBM) || t == typeof(MissileDefenceSatellite);

            // Missile defence: once an enemy has High Technology, or has fired
            Check(brain.DecideSpaceOrder(ai, nuclearOnly, front) == null, "with no enemy able to fire one, an AI builds no missile defence");
            g.Players[2].HasHighTechnology = true;
            Check(brain.DecideSpaceOrder(ai, nuclearOnly, front)?.UnitType == typeof(MissileDefenceSatellite), "once an enemy has High Technology, it orders a missile defence satellite");
            g.Players[2].HasHighTechnology = false;
            g.Players[0].ICBMsFired = 1;
            Check(brain.DecideSpaceOrder(ai, nuclearOnly, front)?.UnitType == typeof(MissileDefenceSatellite), "and once an enemy has fired an ICBM");
            front.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(MissileDefenceSatellite), "Missile Defence Satellite"));
            Check(brain.DecideSpaceOrder(ai, nuclearOnly, front)?.UnitType != typeof(MissileDefenceSatellite), "but only one: the one on order counts");
            front.ProductionQueue.Clear();
            g.Players[0].ICBMsFired = 0;

            // Its station: over its most valuable city, not a base, not one another of its own covers
            var bigBase = (Base)g.CreateStructure(typeof(Base), new TilePosition(10, 35), 1);
            ai.Structures.Add(bigBase); g.Map.GetTile(bigBase.Position).Structure = bigBase;
            bigBase.Population = 90;
            front.Population = 30;
            var shield = new MissileDefenceSatellite { UnitId = g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1) };
            ai.Units.Add(shield);
            brain.HandleSatellites(ai);
            Check(shield.Position.Equals(front.Position), $"a missile defence satellite is stationed over its largest city ({shield.Position.X},{shield.Position.Y})");

            // An ICBM: High Technology, uranium to spare, an enemy city it knows of in range of where it is built
            var near = (City)AddCity(g, 0, 45, 20);
            var big = (City)AddCity(g, 0, 15, 20);
            g.Players[0].Structures.Remove(near); g.Map.GetTile(near.Position).Structure = null!;   // Tile.Structure predates nullable
            ai.HasHighTechnology = true;
            int price = UnitProductionOrder.GetCost(typeof(ICBM))[ResourceType.Uranium];
            ai.SetResource(ResourceType.Uranium, price + AIController.ICBMUraniumSpare);
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(ICBM), front) == null, "it builds no ICBM with no enemy city it knows of");
            ai.FogOfWar[big.Position] = VisibilityLevel.Explored;
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(ICBM), front)?.UnitType == typeof(ICBM),
                "with High Technology, uranium to spare and a known enemy city in range of the city building it, it orders an ICBM");
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(ICBM), farCity) == null, $"but not at a city with nothing in range ({ICBM.Range} squares)");
            ai.SetResource(ResourceType.Uranium, price + AIController.ICBMUraniumSpare - 1);
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(ICBM), front) == null, "nor without uranium to spare");
            ai.SetResource(ResourceType.Uranium, price + AIController.ICBMUraniumSpare);
            ai.HasHighTechnology = false;
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(ICBM), front) == null, "nor without High Technology");
            ai.HasHighTechnology = true;
            ICBM held = Stock(g, front);
            Check(brain.DecideSpaceOrder(ai, t => t == typeof(ICBM), front) == null, "and never a second while it holds one");
            ai.Units.Remove(held); front.MotorPool.Remove(held);

            // Firing: the target worth the most, unless a defence it can see covers it
            g.Players[0].Structures.Add(near); g.Map.GetTile(near.Position).Structure = near;
            near.Population = 5;
            big.Population = 60;
            ai.FogOfWar[near.Position] = VisibilityLevel.Explored;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    ai.FogOfWar[new TilePosition(big.Position.X + dx, big.Position.Y + dy)] = VisibilityLevel.Visible;
            Place(g, new Tank(), 0, big.Position.X, big.Position.Y);
            Check(brain.ChooseMissileTarget(ai, front) == big && brain.MissileValue(ai, big) > brain.MissileValue(ai, near),
                "of two enemy cities in range, the larger and better defended is worth the missile");
            var umbrella = Place(g, new MissileDefenceSatellite(), 0, big.Position.X + 4, big.Position.Y + 2);
            ai.FogOfWar[umbrella.Position] = VisibilityLevel.Visible;
            Check(brain.ChooseMissileTarget(ai, front) == near && brain.MissileValue(ai, big) == 0,
                "with an enemy missile defence satellite it can see covering it, that one is passed over for the other");
            ai.FogOfWar[umbrella.Position] = VisibilityLevel.Explored;
            Check(brain.ChooseMissileTarget(ai, front) == big, "a satellite it cannot see does not put it off");
            ai.FogOfWar[umbrella.Position] = VisibilityLevel.Visible;
            var own = Place(g, new Army(), 1, near.Position.X + 2, near.Position.Y);
            Check(brain.MissileValue(ai, near) == 0 && brain.ChooseMissileTarget(ai, front) == null, "nor does it fire where its own units would be caught in the blast");
            ai.Units.Remove(own); g.Map.GetTile(own.Position).Units.Remove(own);

            ICBM ready = Stock(g, front);
            g.Roll = () => 0.99;
            brain.FireMissiles(ai);
            Check(ready.Life <= 0 && !front.MotorPool.Contains(ready) && ai.ICBMsFired == 1 && g.MissileStrikes.Any(s => s.Target.Equals(near.Position)),
                "a missile in its motor pool is fired at once, at the best target it may");

            // Missile Defence: after High Technology, on its two largest cities and bases only
            Game civ = PlainWorld(30, 10, 2);
            Player builder = civ.Players[1];
            builder.IsAI = true;
            builder.Personality = new AIPersonality("Test", AIPlaystyle.Aerial);
            builder.HasHighTechnology = true;
            builder.HasMarket = builder.HasRoads = builder.HasHighways = true;
            builder.Steel = 100;
            var cities = new[] { (City)AddCity(civ, 1, 5, 5), (City)AddCity(civ, 1, 12, 5), (City)AddCity(civ, 1, 20, 5) };
            cities[0].Population = 60; cities[1].Population = 50; cities[2].Population = 40;
            foreach (City c in cities) c.HasIndustry = true;
            AddCity(civ, 0, 28, 8);
            civ.CurrentPlayerIndex = 1;
            new AIController(civ).ExecuteAITurn(builder);
            Check(cities[0].HasMissileDefence && cities[1].HasMissileDefence && !cities[2].HasMissileDefence,
                "with High Technology an AI buys Missile Defence for its two largest cities, and not its third");
        }

        private static void CommsSatellites()
        {
            int Gap(TilePosition a, TilePosition b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

            // A city at (2,3) and a steel mine at (32,3): the shortest line steps one column a move, so it has a square
            // in every column between, and a comms satellite over (17,3) covers columns 7 to 27 of it. The line is
            // walked from the mine, so the covered sapper at 27 is met before the uncovered one at 6, beyond the far edge.
            Game game = Plain(40, 7);
            Player me = game.Players[0], foe = game.Players[1];
            me.Gold = me.Oil = 100;   // upkeep for what is built here: in deficit, nothing is built
            var home = (City)AddCity(game, 0, 2, 3);
            AddCity(game, 1, 38, 6);
            game.Map.GetTile(new TilePosition(32, 3)).Resource = ResourceType.Steel;
            Mine mine = game.BuildMine(Place(game, new Miner(), 0, 32, 3), me);
            var over = new TilePosition(17, 3);
            TilePosition rim = mine.SupplyPath.First(p => Gap(p, over) == CommsSatellite.FootprintRadius);
            TilePosition beyond = mine.SupplyPath.Last(p => Gap(p, over) == CommsSatellite.FootprintRadius + 1);

            // Built: it waits off the map for its station like the other station-holders, covering nothing
            home.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(CommsSatellite), "Comms Satellite"));
            home.CurrentProductionProgress = 100000;
            game.Launches.Clear();
            FullRound(game);
            CommsSatellite? comms = me.Units.OfType<CommsSatellite>().SingleOrDefault();
            Check(comms != null && comms.Position.X < 0 && comms.HoldsStation && game.Launches.Any(l => l.Satellite == comms)
                  && !me.CommsCovers(rim) && !me.CommsCovers(home.Position),
                "a comms satellite goes up and waits off the map for its station, covering nothing until placed");

            var inside = Place(game, new Sapper(), 1, rim.X, rim.Y);
            inside.IsDisruptingSupply = true;
            game.UpdateSupplyLines();
            Check(game.SupplyBlocker(mine) == inside && !mine.IsConnected, "with it still waiting, a disrupting sapper on the line cuts it");

            comms!.Position = over;
            game.Map.GetTile(over).Units.Add(comms);
            game.UpdateSupplyLines();
            Check(game.SupplyBlocker(mine) == null && mine.IsConnected && game.SupplyLinesThrough(rim, me)[0].Delivering,
                $"stationed {CommsSatellite.FootprintRadius} squares from the sapper, at the edge of its footprint, it keeps the line open");
            Check(inside.IsDisruptingSupply, "the sapper is not stopped: it still stands on an enemy line, so nothing tells its owner a satellite is there");

            var outside = Place(game, new Sapper(), 1, beyond.X, beyond.Y);
            outside.IsDisruptingSupply = true;
            game.UpdateSupplyLines();
            Check(game.SupplyBlocker(mine) == outside && !mine.IsConnected,
                "a second sapper one square beyond the footprint's far edge still cuts it, and is the one named");
            outside.IsDisruptingSupply = false;

            // The round's pass counts what it saved, and a cut it did not save
            game.LinesKeptOpenByComms = 0;
            int cutBefore = me.SupplyLinesCut;
            game.UpdateSupplyLines(roundStart: true);
            Check(game.LinesKeptOpenByComms == 1 && me.SupplyLinesCut == cutBefore, "the round's pass counts the line it kept open, and no cut");
            game.UpdateSupplyLines();
            Check(game.LinesKeptOpenByComms == 1, "a pass in the middle of a turn counts nothing again");

            // Only its owner's lines: an enemy's satellite over the same square protects nothing of mine
            me.Units.Remove(comms); game.Map.GetTile(over).Units.Remove(comms);
            var theirs = Place(game, new CommsSatellite(), 1, over.X, over.Y);
            game.UpdateSupplyLines(roundStart: true);
            Check(game.SupplyBlocker(mine) == inside && me.SupplyLinesCut == cutBefore + 1,
                "an enemy's comms satellite does not protect my line; the cut is counted against me");
            foe.Units.Remove(theirs); game.Map.GetTile(over).Units.Remove(theirs);
            Check(!me.CommsCovers(over) && !foe.CommsCovers(over), "nor is there any cover once both are gone");

            // Vision: one more square for a unit inside its owner's footprint, and only there. The satellite itself sees
            // its whole footprint, so the extra square only shows at the rim: an army ten squares off sees eleven or
            // twelve squares from the satellite, beyond the satellite's own sight.
            Game sight = PlainWorld(50, 12, 2);
            Player a = sight.Players[0], b = sight.Players[1];
            var station = new TilePosition(10, 5);
            var soldier = Place(sight, new Army(), 0, 20, 5);
            var far = Place(sight, new Army(), 0, 35, 5);
            var look = new TilePosition(22, 5);   // two squares from the army, twelve from the satellite
            int Base(Unit u) => Player.GetUnitVisionRange(u);
            a.UpdateVision(sight.Map);
            Check(a.VisionRangeOf(soldier) == Base(soldier) && a.FogOfWar.GetValueOrDefault(look) != VisibilityLevel.Visible,
                "with no comms satellite an army sees its table's range");
            var up = Place(sight, new CommsSatellite(), 0, station.X, station.Y);
            a.UpdateVision(sight.Map);
            Check(a.VisionRangeOf(soldier) == Base(soldier) + 1 && a.FogOfWar.GetValueOrDefault(look) == VisibilityLevel.Visible,
                $"inside its owner's footprint it sees one square more ({Base(soldier)} + 1), past what the satellite sees");
            Check(a.VisionRangeOf(far) == Base(far) && a.VisionRangeOf(up) == up.VisionRadius,
                "outside the footprint nothing changes, nor for the satellite itself");
            var intruder = Place(sight, new Tank(), 1, look.X, look.Y);
            Check(sight.EnemiesInVision(soldier, a).Contains(intruder), "a moving unit stops for a contact in its extra square too, so fog and contacts agree");
            sight.Map.GetTile(look).Units.Remove(intruder); b.Units.Remove(intruder);
            a.Units.Remove(up); sight.Map.GetTile(station).Units.Remove(up);
            Place(sight, new CommsSatellite(), 1, station.X, station.Y);
            a.UpdateVision(sight.Map);
            Check(a.VisionRangeOf(soldier) == Base(soldier) && a.FogOfWar.GetValueOrDefault(look) != VisibilityLevel.Visible,
                "an enemy's comms satellite overhead gives my units nothing");
            var enemyArmy = Place(sight, new Army(), 1, 20, 7);
            Check(b.VisionRangeOf(enemyArmy) == Base(enemyArmy) + 1, "while its owner's units there do get the square");

            Check(MissionControlWindow.Describe(new CommsSatellite()).Contains($"Protects your supply lines within {CommsSatellite.FootprintRadius} squares", StringComparison.OrdinalIgnoreCase),
                "Mission Control's card says what it does");
        }

        private static void AiSappersAndComms()
        {
            int Gap(TilePosition a, TilePosition b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

            // The line of the comms checks: a city at (2,3), a steel mine at (32,3), one square of line in every
            // column between, and the line owner's comms satellite over (17,3) covering columns 7 to 27. The AI
            // (player 1) has a sapper at (20,5), three squares from the nearest covered square of the line.
            Game Setting(out Player owner, out Player ai, out Mine mine, out CommsSatellite comms)
            {
                Game game = Plain(40, 7);
                owner = game.Players[0];
                ai = game.Players[1];
                ai.IsAI = true;
                AddCity(game, 0, 2, 3);
                AddCity(game, 1, 38, 6);
                game.Map.GetTile(new TilePosition(32, 3)).Resource = ResourceType.Steel;
                mine = game.BuildMine(Place(game, new Miner(), 0, 32, 3), owner);
                comms = Place(game, new CommsSatellite(), 0, 17, 3);
                game.UpdateSupplyLines();
                return game;
            }
            var over = new TilePosition(17, 3);

            // The satellite in sight: no covered square is chosen
            Game seen = Setting(out Player seenOwner, out Player seenAi, out Mine seenMine, out _);
            var seenSapper = Place(seen, new Sapper(), 1, 20, 5);
            seenAi.FogOfWar[over] = VisibilityLevel.Visible;
            var seenBrain = new AIController(seen);
            TilePosition? aim = seenBrain.DisruptionTarget(seenSapper, seenAi, out bool seenOnLine);
            Check(aim is TilePosition a1 && Gap(a1, over) > CommsSatellite.FootprintRadius && !seenOnLine,
                $"with the comms satellite in sight, an AI sapper heads for a square outside its footprint ({(aim is TilePosition x1 ? $"{x1.X},{x1.Y}" : "none")})");

            // Not in sight and nothing learned: the AI cannot know, and takes the nearest square as before
            Game blind = Setting(out _, out Player blindAi, out Mine blindMine, out _);
            var blindSapper = Place(blind, new Sapper(), 1, 20, 5);
            var blindBrain = new AIController(blind);
            TilePosition? guess = blindBrain.DisruptionTarget(blindSapper, blindAi, out _);
            Check(guess is TilePosition g1 && Gap(g1, over) <= CommsSatellite.FootprintRadius,
                "with the satellite out of sight the AI is not told of it: it takes the nearest square, a covered one");

            // Its sapper sits on that covered square, disrupting, and the line still delivers: it stands down, and
            // its next choice is clear of the footprint's reach round that square
            TilePosition covered = blindMine.SupplyPath.First(p => p.X == 20);
            var sitting = Place(blind, new Sapper(), 1, covered.X, covered.Y);
            sitting.IsDisruptingSupply = true;
            blind.UpdateSupplyLines();
            Check(blind.SupplyBlocker(blindMine) == null && blindMine.IsConnected, "(the covered sapper does not cut the line)");
            blind.Players[1].Units.Remove(blindSapper);
            blind.Map.GetTile(blindSapper.Position).Units.Remove(blindSapper);
            blindBrain.HandleSapperDisruption(blindAi);
            TilePosition? next = blindBrain.DisruptionTarget(sitting, blindAi, out bool stillOn);
            Check(!sitting.IsDisruptingSupply,
                "an AI sapper whose line keeps delivering stands down and moves on");
            Check(next is TilePosition n1 && Gap(n1, covered) > CommsSatellite.FootprintRadius && !stillOn,
                $"and the AI then looks for a square beyond a footprint's reach of it ({(next is TilePosition x2 ? $"{x2.X},{x2.Y}" : "none")})");

            // A sapper on an uncovered square of the same line still disrupts, and cuts it
            Game open = Setting(out _, out Player openAi, out Mine openMine, out _);
            TilePosition clear = openMine.SupplyPath.First(p => Gap(p, over) > CommsSatellite.FootprintRadius && p.X > 17);
            var cutter = Place(open, new Sapper(), 1, clear.X, clear.Y);
            new AIController(open).HandleSapperDisruption(openAi);
            open.UpdateSupplyLines();
            Check(cutter.IsDisruptingSupply && open.SupplyBlocker(openMine) == cutter,
                "an AI sapper on a square outside the footprint still sets to work and cuts the line");

            // What is learned is forgotten after CoverMemory rounds: a satellite may have fallen by then
            blind.TurnNumber += AIController.CoverMemory + 1;
            TilePosition? later = blindBrain.DisruptionTarget(sitting, blindAi, out _);
            Check(later is TilePosition l1 && Gap(l1, covered) <= CommsSatellite.FootprintRadius,
                $"after {AIController.CoverMemory} rounds the AI tries the covered stretch again");
        }

        private static void AiCommsSatellite()
        {
            // An AI with two groups of mines: three east of its city at (5,5), whose lines run x 5-15, and one beside a
            // second city at (55,15). The middle of the four mines, near (24,8), covers barely any line.
            Game g = PlainWorld(60, 20, 2);
            g.TurnNumber = AIController.SpaceStartRound + 10;
            Player ai = g.Players[1];
            ai.IsAI = true;
            var west = (City)AddCity(g, 1, 5, 5);
            AddCity(g, 1, 55, 15);
            AddCity(g, 0, 30, 1);
            for (int i = 0; i < 6; i++) Place(g, new Army(), 1, 40 + i, 2);
            var brain = new AIController(g);
            Func<Type, bool> commsOnly = t => t == typeof(CommsSatellite);
            Mine Dig(int x, int y)
            {
                g.Map.GetTile(new TilePosition(x, y)).Resource = ResourceType.Steel;
                return g.BuildMine(Place(g, new Miner(), 1, x, y), ai);
            }
            var group = new List<Mine> { Dig(15, 5), Dig(15, 7), Dig(15, 3) };
            Mine lone = Dig(50, 15);

            Check(brain.DecideSpaceOrder(ai, commsOnly, west) == null, "with four mines and no line ever cut, an AI builds no comms satellite");

            // A sapper cuts a line for a round, and is gone: the memory of it is enough
            TilePosition onLine = group[0].SupplyPath[group[0].SupplyPath.Count / 2];
            var sapper = Place(g, new Sapper(), 0, onLine.X, onLine.Y);
            sapper.IsDisruptingSupply = true;
            g.UpdateSupplyLines(roundStart: true);
            g.Map.GetTile(onLine).Units.Remove(sapper); g.Players[0].Units.Remove(sapper);
            g.UpdateSupplyLines(roundStart: true);
            Check(ai.SupplyLinesCut > 0 && group[0].IsConnected && brain.DecideSpaceOrder(ai, commsOnly, west)?.UnitType == typeof(CommsSatellite),
                "once a sapper has cut one of its lines, even one since cleared, it orders a comms satellite");
            west.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(CommsSatellite), "Comms Satellite"));
            Check(brain.DecideSpaceOrder(ai, commsOnly, west)?.UnitType != typeof(CommsSatellite), "but only one: the one on order counts");
            west.ProductionQueue.Clear();
            Check(brain.DecideSpaceOrder(ai, t => false, west) == null, "nor one it cannot afford");

            ai.SupplyLinesCut = 0;
            Dig(14, 9);
            Check(ai.Structures.OfType<Mine>().Count() == AIController.CommsMinMines - 1 && brain.DecideSpaceOrder(ai, commsOnly, west) == null,
                $"with {AIController.CommsMinMines - 1} mines and no cut, still none");
            Dig(13, 1);
            Check(brain.DecideSpaceOrder(ai, commsOnly, west)?.UnitType == typeof(CommsSatellite), $"with {AIController.CommsMinMines} mines it orders one before any cut");
            foreach (Mine extra in ai.Structures.OfType<Mine>().Except(group.Append(lone)).ToList())
            {
                ai.Structures.Remove(extra); g.Map.GetTile(extra.Position).Structure = null!;   // Tile.Structure predates nullable
            }
            g.UpdateSupplyLines();

            // Its station: over the group's lines, not the middle of its mines; and stationing it reopens a held line now
            var groupLines = group.SelectMany(m => m.SupplyPath).Distinct().ToList();
            var holder = Place(g, new Sapper(), 0, onLine.X, onLine.Y);
            holder.IsDisruptingSupply = true;
            g.UpdateSupplyLines();
            Check(!group[0].IsConnected, "(a sapper holds that line again)");
            var comms = new CommsSatellite { UnitId = g.NextUnitId(), OwnerId = 1, Position = new TilePosition(-1, -1) };
            ai.Units.Add(comms);
            brain.HandleSatellites(ai);
            Check(comms.Position.X >= 0 && groupLines.All(p => Math.Max(Math.Abs(p.X - comms.Position.X), Math.Abs(p.Y - comms.Position.Y)) <= CommsSatellite.FootprintRadius),
                $"a comms satellite is stationed where it covers every square of the larger group's lines ({comms.Position.X},{comms.Position.Y})");
            Check(group[0].IsConnected && g.SupplyBlocker(group[0]) == null, "and the line the sapper held is open at once, not at the round's end");
        }

        private static void SatelliteLifetimes()
        {
            Check(new OrbitingSatellite().TurnsToLive == Satellite.LifetimeOrbiting && Satellite.LifetimeOrbiting == 25
                  && new ASATSatellite().TurnsToLive == 15 && new GeosynchronousSatellite().TurnsToLive == 40,
                "a satellite goes up with 25 rounds to live (orbiting), 15 (ASAT) or 40 (geosynchronous)");

            // A round less each round, and a warning to its owner with three left
            Game clock = Plain(40, 10);
            clock.Players[0].IsAI = false;
            var ticking = Place(clock, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 0, 1, 1);
            ticking.TurnsToLive = Satellite.LowWarning + 1;
            clock.NextTurn(); clock.NextTurn();
            Check(ticking.TurnsToLive == Satellite.LowWarning && clock.ProductionMessages.Any(m => m.Contains($"{Satellite.LowWarning} rounds of orbit left"))
                  && Satellite.LowWarning * 8 >= UnitProductionOrder.PointsToBuild(typeof(SatelliteRepairMission)),
                $"its time goes down a round each round, and its owner is warned with {Satellite.LowWarning} left: time enough to build a repair mission at a city");
            clock.ProductionMessages.Clear();

            // Time up: it falls where it is. 3 damage to everything in the 5 by 5 around it, the owner's own too
            Game fall = Plain(30, 20);
            fall.Players[0].IsAI = false;
            var dying = Place(fall, new GeosynchronousSatellite(), 0, 10, 10);
            dying.TurnsToLive = 1;
            var army = Place(fall, new Army(), 1, 11, 11);
            var tough = Place(fall, new Tank(), 1, 12, 8);
            tough.MaxLife = tough.Life = 5;
            var own = Place(fall, new Army(), 0, 8, 12);
            var outside = Place(fall, new Army(), 1, 13, 10);
            var neighbour = Place(fall, new OrbitingSatellite { Orbit = OrbitType.Vertical }, 0, 10, 11);
            Structure town = AddCity(fall, 1, 10, 12);
            int townBefore = town.Life;
            Round(fall);
            Check(dying.Life == 0 && !fall.Players[0].Units.Contains(dying) && !fall.Map.GetTile(new TilePosition(10, 10)).Units.Contains(dying),
                "with its time run out a satellite falls out of orbit");
            Check(army.Life == 0 && !fall.Players[1].Units.Contains(army) && own.Life == 0 && tough.Life == 2 && town.Life == townBefore - Game.CrashDamage,
                $"it does {Game.CrashDamage} damage to every unit and structure within {Game.CrashRadius} squares, its owner's own included (tank {tough.Life}, city {town.Life}/{townBefore})");
            Check(outside.Life == 2 && neighbour.Life > 0, "a unit three squares away is untouched, and so is a satellite overhead");
            Game.SatelliteCrash crash = fall.Crashes.Last();
            Check(crash.At.Equals(new TilePosition(10, 10)) && !crash.Steered && crash.UnitsLost.Count == 2 && crash.UnitsDamaged == 1 && crash.StructuresHit.Contains(town),
                "the fall is recorded for the window: where, what was lost, damaged and hit");
            var report = Headlines(fall, humanId: 1, new Random(5));
            Check(report.Any(h => h.Contains("ENN SPECIAL REPORT") && h.Contains("fallen out of orbit") && h.Contains("2 units")),
                "every fall is an ENN special report, heard by every player: " + string.Join(" / ", report));

            // A repair mission: no unit on the map, the player chooses the satellite at liftoff; +5, or +7 with High Technology 2
            Game repair = Plain(20, 10);
            repair.Players[0].IsAI = false;
            Structure works = AddCity(repair, 0, 3, 3);
            var up = Place(repair, new OrbitingSatellite { Orbit = OrbitType.Vertical }, 0, 10, 2);
            ((City)works).ProductionQueue.Enqueue(new UnitProductionOrder(typeof(SatelliteRepairMission), "Satellite Repair Mission"));
            ((City)works).CurrentProductionProgress = 100000;
            repair.Players[0].AddResource(ResourceType.Gold, 100);   // the satellite has upkeep: in deficit nothing is built
            repair.Players[0].AddResource(ResourceType.Oil, 100);
            int unitsBefore = repair.Players[0].Units.Count;
            Round(repair);
            Check(repair.RepairLaunches.Count == 1 && repair.RepairLaunches.Peek().Site == works && repair.Players[0].Units.Count == unitsBefore
                  && ((City)works).ProductionQueue.Count == 0,
                $"a finished repair mission puts no unit on the map: it waits for the player to choose its satellite (launches {repair.RepairLaunches.Count}, deficit {repair.Players[0].InDeficit}, units {repair.Players[0].Units.Count} was {unitsBefore}, queue {((City)works).ProductionQueue.Count})");
            Player owner = repair.Players[0];

            // A repair lifting off in the round its satellite runs out holds it up for the crew
            Game rescue = Plain(20, 10);
            rescue.Players[0].IsAI = false;
            rescue.Players[0].AddResource(ResourceType.Gold, 100);
            rescue.Players[0].AddResource(ResourceType.Oil, 100);
            Structure pad = AddCity(rescue, 0, 3, 3);
            var lastRound = Place(rescue, new OrbitingSatellite { Orbit = OrbitType.Vertical }, 0, 10, 2);
            lastRound.TurnsToLive = 1;
            ((City)pad).ProductionQueue.Enqueue(new UnitProductionOrder(typeof(SatelliteRepairMission), "Satellite Repair Mission"));
            ((City)pad).CurrentProductionProgress = 100000;
            Round(rescue);
            Check(lastRound.Life > 0 && lastRound.TurnsToLive == 1 && rescue.RepairLaunches.Count == 1 && rescue.Crashes.Count == 0,
                "a satellite whose time runs out in the round its owner's repair mission lifts off is held up for the crew");
            rescue.RepairLaunches.Clear();
            Round(rescue);
            Check(lastRound.Life == 0 && rescue.Crashes.Count == 1, "and falls the round after if the crew went to another");

            int ttl = up.TurnsToLive;
            Check(repair.RepairSatellite(up, owner) == Game.RepairRounds && up.TurnsToLive == ttl + 5, "a repair adds 5 rounds");
            owner.HasHighTechnology2 = true;
            Check(repair.RepairSatellite(up, owner) == Game.RepairRoundsAdvanced && up.TurnsToLive == ttl + 12, "with High Technology 2, 7");

            owner.HasHighTechnology2 = false;
            owner.HasHighTechnology = false;
            owner.AddResource(ResourceType.Oil, 50);
            owner.AddResource(ResourceType.Uranium, 50);
            works.Population = 200;
            Check(!CivicUpgrades.CanBuyHighTechnology2(owner, works, out string? why) && why!.Contains("High Technology"), "High Technology 2 needs High Technology");
            owner.HasHighTechnology = true;
            Check(CivicUpgrades.BuyHighTechnology2(owner, works) && owner.HasHighTechnology2, "and can be bought once it is had");

            // Steering: any square on its flight path before its time runs out, with High Technology 2
            Game aim = Plain(60, 10);
            aim.Players[0].IsAI = false;
            var steered = Place(aim, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 0, 1, 5);
            steered.TurnsToLive = 3;
            var path = aim.FlightPath(steered);
            Check(path.Count == 1 + 2 * OrbitingSatellite.StepsPerRound && path[0].At.Equals(new TilePosition(1, 5)) && path[0].Round == 1
                  && path.Last().At.Equals(new TilePosition(21, 5)) && path.Last().Round == 2,
                $"its flight path is where it is, then 10 squares for each round it still moves; in its last round it falls first ({path.Count} squares)");
            Player pilot = aim.Players[0];
            Check(!aim.SetCrashTarget(steered, pilot, new TilePosition(15, 5), out _), "steering it down needs High Technology 2");
            pilot.HasHighTechnology2 = true;
            Check(!aim.SetCrashTarget(steered, pilot, new TilePosition(30, 5), out _) && !aim.SetCrashTarget(steered, pilot, new TilePosition(15, 6), out _),
                "a square past its time, or off its path, cannot be chosen");
            Check(aim.SetCrashTarget(steered, pilot, new TilePosition(15, 5), out _) && steered.CrashTarget.Equals(new TilePosition(15, 5)), "a square on its path can");
            var underneath = Place(aim, new Army(), 1, 16, 6);
            Round(aim);
            Check(steered.Life > 0 && steered.Position.Equals(new TilePosition(11, 5)), "it keeps flying until its path reaches the target");
            Round(aim);
            Check(steered.Life == 0 && aim.Crashes.Last().At.Equals(new TilePosition(15, 5)) && aim.Crashes.Last().Steered && underneath.Life == 0,
                "and comes down on it in that round, with the same blast");
            Check(Headlines(aim, humanId: 1, new Random(2)).Any(h => h.Contains("deliberately brought down")), "the news says it was brought down on purpose");
            Check(aim.FlightPath(Place(aim, new GeosynchronousSatellite(), 0, 40, 2)).Count == 1, "a geosynchronous satellite's path is the square it holds");
        }

        private static void SatelliteLaunches()
        {
            // Ten squares a round, every step recorded for the replay, wrapping at the edge of the world
            Game sky = Plain(30, 8);
            var sat = Place(sky, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 0, 2, 2);
            Round(sky);
            Check(sat.Position.Equals(new TilePosition(2 + OrbitingSatellite.StepsPerRound, 2)), $"an orbiting satellite moves {OrbitingSatellite.StepsPerRound} squares a round (at x={sat.Position.X})");
            var steps = sky.SatelliteMoves.Where(m => m.Unit == sat).ToList();
            Check(steps.Count == OrbitingSatellite.StepsPerRound && steps.All(m => Math.Max(Math.Abs(m.To.X - m.From.X), Math.Abs(m.To.Y - m.From.Y)) == 1)
                  && steps.Zip(steps.Skip(1)).All(p => p.First.To.Equals(p.Second.From)),
                "and every step is recorded, one square at a time, for the window to animate");
            sat.Position = new TilePosition(25, 2);
            sky.Map.GetTile(new TilePosition(12, 2)).Units.Remove(sat);
            sky.Map.GetTile(sat.Position).Units.Add(sat);
            Round(sky);
            Check(sat.Position.Equals(new TilePosition(5, 2)) && sky.Map.GetTile(sat.Position).Units.Contains(sat),
                "it wraps round the edge of the world and ends on the right tile");

            // A satellite finished at a city is a launch; the game's first is ENN news for everyone
            Game game = Plain(12, 8);
            var mine = AddCity(game, 0, 2, 2);
            var theirs = AddCity(game, 1, 9, 5);
            ((City)mine).ProductionQueue.Enqueue(new MainWindow.SatelliteProductionOrder(typeof(OrbitingSatellite), "Orbiting Satellite", OrbitType.Vertical));
            ((City)mine).CurrentProductionProgress = 100000;
            Round(game);
            Check(game.Launches.Count == 1 && game.Launches.Peek().Satellite is OrbitingSatellite && game.Launches.Peek().Site == mine,
                "a satellite built at a city is recorded as a launch from that city, for the window to show");
            Check(game.SatellitesLaunched == 1 && game.News.Any(n => n.Kind == NewsKind.FirstSatellite && n.SubjectId == 0),
                "the game's first satellite is news");
            Unit launched = game.Launches.Peek().Satellite;
            TilePosition launchedAt = launched.Position;
            Check(game.LaunchedThisRound.Contains(launched) && !game.SatelliteMoves.Any(m => m.Unit == launched),
                "a satellite stays where it was launched on its launch round, so the window can show it arriving last");
            game.Launches.Clear();
            var headlines = Headlines(game, humanId: 1, new Random(3));
            Check(headlines.Any(h => h.Contains("SPECIAL REPORT") && h.Contains("first satellite") && h.Contains("Curie") || h.Contains("SPECIAL REPORT") && h.Length > 160),
                "it is an ENN special report, heard by every player, with a commentator on it: " + string.Join(" / ", headlines));

            ((City)theirs).ProductionQueue.Enqueue(new MainWindow.SatelliteProductionOrder(typeof(OrbitingSatellite), "Orbiting Satellite", OrbitType.Horizontal));
            ((City)theirs).CurrentProductionProgress = 100000;
            Round(game);
            Check(!game.LaunchedThisRound.Contains(launched) && game.SatelliteMoves.Count(m => m.Unit == launched) == OrbitingSatellite.StepsPerRound
                  && !launched.Position.Equals(launchedAt),
                "and starts its orbit the round after");
            Check(game.SatellitesLaunched == 2 && !game.News.Any(n => n.Kind == NewsKind.FirstSatellite), "the second launch is not a special report");
        }

        private static void CombatFocus()
        {
            Game game = Plain(10, 6);
            var attacker = Place(game, new Tank(), 0, 2, 2);
            var defender = Place(game, new Army(), 1, 3, 2);
            CombatResult Fight(Unit? against, Structure? structure)
            {
                var result = new CombatResult { Attacker = attacker, AttackerInitialLife = attacker.Life, AttackerOriginalPosition = attacker.Position };
                if (against != null) { result.Defender = against; result.DefenderInitialLife = against.Life; }
                if (structure != null) result.DefendingStructure = structure;
                return result;
            }

            var fight = new CombatWindow(Fight(defender, null), game.Players);
            Check(fight.BattleTile.Equals(defender.Position), "the battle is where the defender stands");
            Check(fight.FocusButton.Visibility != System.Windows.Visibility.Visible, "with nobody to show it, there is no Focus button");
            TilePosition? asked = null;
            fight.FocusRequested = at => asked = at;
            Check(fight.FocusButton.Visibility == System.Windows.Visibility.Visible, "once the map can show it, the button appears");
            fight.FocusButton.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check(asked.HasValue && asked.Value.Equals(defender.Position), "pressing it asks the map to show the battle's tile");
            fight.Close();
            // (Attacks on a city or base never open the combat window: they are shown on the map.)
        }

        private static void ResourceIconsFollowStyle()
        {
            ArtStyle before = Art.Current;
            try
            {
                Art.Current = ArtStyle.Pixel;
                Check(ResourceRegistry.Currencies.All(r => PixelArt.ResourceIcon(r) is System.Windows.Media.Imaging.BitmapSource icon
                                                           && icon.PixelWidth == Art.PixelSource && ReferenceEquals(ResourceArt.Icon(r), icon)),
                    "in Pixel style every resource has a 16-pixel icon, and that is the one shown");
                Check(ResourceRegistry.Currencies.Select(r => ResourceArt.Icon(r)).Distinct().Count() == ResourceRegistry.Currencies.Count(),
                    "no two resources share a picture");
                Art.Current = ArtStyle.Classic;
                Check(ResourceRegistry.Currencies.All(r => ReferenceEquals(ResourceArt.Icon(r), ResourceArt.Classic(r)) && ResourceArt.Classic(r) != null),
                    "in Classic style the classic icons are shown");
            }
            finally { Art.Current = before; }
        }

        private static void EconomyAddsUp()
        {
            Game game = EconomySample();
            Player me = game.Players[0];
            var income = me.GetResourceIncome(game.Map);
            Upkeep.Report upkeep = Upkeep.Assess(me);
            var accounts = Economy.Accounts(game, me);
            Check(accounts.Select(a => a.Resource).SequenceEqual(ResourceRegistry.Currencies), "one card for each resource, in the top bar's order");
            Check(accounts.All(a => Math.Abs(a.IncomeTotal - income[a.Resource]) < 1e-9 && Math.Abs(a.UpkeepTotal - upkeep.Of(a.Resource)) < 1e-9),
                "every card's income and upkeep are exactly the top bar's: " + string.Join("; ", accounts.Select(a => $"{a.Resource} {a.IncomeTotal}/{income[a.Resource]} {a.UpkeepTotal}/{upkeep.Of(a.Resource)}")));

            var gold = accounts.First(a => a.Resource == ResourceType.Gold);
            Check(gold.Income.Any(l => l.What == "City" && l.Count == 1 && l.PerTurn == 3), "gold lists the city's 3");
            Check(gold.Upkeep.Any(l => l.Free && l.What == "Armies" && l.Count == 3) && gold.Upkeep.Any(l => l.Free && l.What == "Bomber" && l.Count == 1),
                "the three armies and one machine the city keeps are listed as Free (the machine place goes to the dearest, a bomber)");
            Check(gold.Upkeep.Any(l => !l.Free && l.What == "Army" && l.Count == 1) && gold.Upkeep.Any(l => !l.Free && l.What == "Tanks" && l.Count == 2)
                  && gold.Upkeep.Any(l => !l.Free && l.What == "Bomber" && l.Count == 1),
                "the army, the two tanks and the second bomber it cannot keep are charged");
            var oil = accounts.First(a => a.Resource == ResourceType.Oil);
            Check(oil.Income.Any(l => l.What == "City on oil") && oil.Upkeep.Any(l => l.What == "Bomber" && l.PerTurn == Upkeep.HeavyOil),
                "oil lists the city standing on it, and the bomber's fuel");
            Check(accounts.First(a => a.Resource == ResourceType.Steel).Income.Any(l => l.What == "Mine" && l.Stopped == null), "steel lists the mine");

            game.Map.GetTile(new TilePosition(1, 2)).Structure!.IsUnderFullSiege = true;
            var besieged = Economy.Accounts(game, me).First(a => a.Resource == ResourceType.Gold);
            Check(besieged.Income.Any(l => l.Stopped != null) && besieged.IncomeTotal == me.GetResourceIncome(game.Map)[ResourceType.Gold],
                "a besieged city's gold is listed as stopped, and the total still matches");
        }

        private static void ResourcesToggle()
        {
            Game game = Plain(8, 6);
            Player me = game.Players[0];
            game.Map.GetTile(new TilePosition(2, 2)).Resource = ResourceType.Oil;       // in view
            game.Map.GetTile(new TilePosition(5, 2)).Resource = ResourceType.Steel;     // seen before, not in view
            game.Map.GetTile(new TilePosition(6, 4)).Resource = ResourceType.Uranium;   // in view, but needs High Technology
            game.Map.GetTile(new TilePosition(7, 0)).Resource = ResourceType.Oil;       // never seen
            Place(game, new Army(), 0, 2, 3);   // standing on nothing, beside the oil
            Place(game, new Tank(), 0, 2, 2);   // standing on the oil
            for (int x = 0; x < 8; x++)
                for (int y = 0; y < 6; y++)
                    me.FogOfWar[new TilePosition(x, y)] = VisibilityLevel.Visible;
            me.FogOfWar[new TilePosition(5, 2)] = VisibilityLevel.Explored;
            me.FogOfWar.Remove(new TilePosition(7, 0));

            byte[] Bytes(System.Windows.Media.Imaging.WriteableBitmap b) { var a = new byte[b.BackBufferStride * b.PixelHeight]; b.CopyPixels(a, b.BackBufferStride, 0); return a; }
            bool TileDiffers(byte[] one, byte[] two, int tx, int ty, int ts, int stride)
            {
                for (int y = ty * ts; y < (ty + 1) * ts; y++)
                    for (int x = tx * ts * 4; x < (tx + 1) * ts * 4; x++)
                        if (one[y * stride + x] != two[y * stride + x]) return true;
                return false;
            }

            foreach (ArtStyle style in new[] { ArtStyle.Classic, ArtStyle.Pixel })
            {
                var plain = new MapRenderer(game, 32, style);
                var marked = new MapRenderer(game, 32, style) { ShowResources = true };
                var a = plain.RenderMap(me); byte[] off = Bytes(a);
                var b = marked.RenderMap(me); byte[] on = Bytes(b);
                int stride = a.BackBufferStride;
                Check(TileDiffers(off, on, 2, 2, 32, stride) && TileDiffers(off, on, 5, 2, 32, stride),
                    $"{style}: the toggle marks oil under a tank and steel seen earlier");
                Check(!TileDiffers(off, on, 6, 4, 32, stride) && !TileDiffers(off, on, 7, 0, 32, stride) && !TileDiffers(off, on, 2, 3, 32, stride),
                    $"{style}: but not uranium without High Technology, a resource never seen, or a tile with none");
            }

            me.HasHighTechnology = true;
            var withTech = new MapRenderer(game, 32, ArtStyle.Classic) { ShowResources = true };
            var noTech = new MapRenderer(game, 32, ArtStyle.Classic);
            Check(TileDiffers(Bytes(noTech.RenderMap(me)), Bytes(withTech.RenderMap(me)), 6, 4, 32, withTech.RenderMap(me).BackBufferStride),
                "with High Technology uranium is marked too");

            // The badge stays inside its tile: a partial redraw equals a full render
            var redrawn = new MapRenderer(game, 32, ArtStyle.Pixel) { ShowResources = true };
            redrawn.RenderMap(me);
            redrawn.AnimationFrame = 1;
            redrawn.RedrawTiles(redrawn.AnimatedTiles(0, 0, 7, 5));
            var whole = new MapRenderer(game, 32, ArtStyle.Pixel) { ShowResources = true, AnimationFrame = 1 };
            whole.RenderMap(me);
            Check(Bytes(GetBitmap(redrawn)).SequenceEqual(Bytes(GetBitmap(whole))), "with resources marked a partial redraw still equals a full render");
        }

        // ───────────────────────── map seed, save and load ─────────────────────────

        // These two build real generated games through the window's own start-up path.
        private static Game Generated(GameSettings settings) => new MainWindow(settings).PreviewGame;

        private static string MapFingerprint(Game game)
        {
            var text = new StringBuilder();
            for (int y = 0; y < game.Map.Height; y++)
                for (int x = 0; x < game.Map.Width; x++)
                {
                    Tile tile = game.Map.GetTile(new TilePosition(x, y));
                    text.Append((int)tile.Terrain).Append((int)tile.Resource);
                    if (tile.Structure != null) text.Append('s').Append(tile.Structure.OwnerId);
                    if (tile.Units.Count > 0) text.Append('u').Append(tile.Units[0].OwnerId);
                }
            return text.ToString();
        }

        private static void SeededMaps()
        {
            foreach (MapType mapType in Enum.GetValues(typeof(MapType)))
            {
                GameSettings Settings(int seed) => new GameSettings { MapType = mapType, MapSize = 50, NumberOfOpponents = 3, InitialTileSize = 16, Seed = seed };
                string first = MapFingerprint(Generated(Settings(4711)));
                string again = MapFingerprint(Generated(Settings(4711)));
                string other = MapFingerprint(Generated(Settings(4712)));
                Check(first == again, $"{mapType}: seed 4711 twice gives the same terrain, resources and starting places");
                Check(first != other, $"{mapType}: seed 4712 gives a different map");
            }

            var unseeded = new GameSettings { MapSize = 50, NumberOfOpponents = 2, InitialTileSize = 16 };
            string random = MapFingerprint(Generated(unseeded));
            Check(unseeded.Seed > 0, $"a game started without a seed records the one it chose ({unseeded.Seed})");
            var replay = new GameSettings { MapSize = 50, NumberOfOpponents = 2, InitialTileSize = 16, Seed = unseeded.Seed };
            Check(MapFingerprint(Generated(replay)) == random, "and that seed gives the same map back");
        }

        private static void PlayRounds(Game game, int rounds)
        {
            var ai = new AIController(game);
            for (int round = 0; round < rounds; round++)
            {
                game.NextTurn();
                while (game.CurrentPlayer.IsAI)
                {
                    ai.ExecuteAITurn(game.CurrentPlayer);
                    game.NextTurn();
                }
                // What the window drains at the end of every round
                game.ProductionMessages.Clear();
                game.PendingCombatReplays.Clear();
                game.News.Clear();          // read by the ticker (ShowNews); it is passing news and is not saved
                game.PendingASATKills.Clear();
                game.CompletedBases.Clear();
                game.CompletedBridges.Clear();
                game.Promotions.Clear();    // the window asks for names (NamePromotedUnits); passing work, not saved
            }
        }

        // ───────────────────────── feelings between powers (Relations) ─────────────────────────

        // A private method of the AI's, for a check on what it would choose; null when it returns nothing
        private static object? CallPrivate(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(target, args);

        private static void FeelingsBetweenPowers()
        {
            // ── The AI never attacks or targets a power it feels 50 or more towards ──
            // An Aggressive AI's two tanks beside the player's army, the player's city in reach and in sight. Each case is
            // run hostile too, so a check cannot pass because nothing would have happened anyway.
            Game Front(int feeling)
            {
                Game g = Plain(12, 6);
                AddCity(g, 0, 6, 2);
                AddCity(g, 1, 0, 0);
                Place(g, new Army(), 0, 4, 2);
                Place(g, new Tank(), 1, 3, 2);
                Place(g, new Tank(), 1, 3, 3);
                g.Players[1].Personality = new AIPersonality("Hammer", AIPlaystyle.Aggressive);
                g.Players[1].Feelings[0] = feeling;
                g.Players[0].Feelings[1] = 30;
                foreach (Player p in g.Players) p.UpdateVision(g.Map);
                g.CurrentPlayerIndex = 1;
                new AIController(g).ExecuteAITurn(g.Players[1]);
                return g;
            }
            bool Attacked(Game g) => Relations.Feeling(g.Players[0], g.Players[1]) < 30
                                     || g.Players[0].Units.Any(u => u.Life < u.MaxLife) || g.Players[0].Units.Count == 0
                                     || g.Players[0].Structures.Any(s => s.Life < s.MaxLife) || g.Players[0].Structures.Count == 0;
            Check(!Attacked(Front(Relations.Friendly)), "an Aggressive AI beside the player's army and city attacks neither when it feels 50 towards the player");
            Check(Attacked(Front(Relations.Friendly - 1)), "and attacks at 49");

            // Its target choices: bombing, missiles and the front (which drops and missile builds go by), crash steering,
            // sappers, spies, and its ASATs
            Game t = PlainWorld(40, 10, 2);
            Player you = t.Players[0], ai = t.Players[1];
            var site = (City)AddCity(t, 1, 2, 5);
            Structure aim = AddCity(t, 0, 12, 5);
            t.Map.GetTile(new TilePosition(16, 2)).Resource = ResourceType.Steel;
            Mine line = t.BuildMine(Place(t, new Miner(), 0, 16, 2), you);
            var sapper = Place(t, new Sapper(), 1, 14, 8);
            var bomber = Place(t, new Bomber(), 1, 6, 5);
            var spy = Place(t, new Spy(), 1, 9, 5);
            Place(t, new Army(), 0, 20, 7);
            var near = Place(t, new Army(), 0, 8, 8);
            var watching = Place(t, new GeosynchronousSatellite(), 1, 12, 5);   // the AI sees everything round the target
            var theirs = Place(t, new GeosynchronousSatellite(), 0, 30, 5);
            var hunter = Place(t, new ASATSatellite(), 1, 31, 5);
            ai.UpdateVision(t.Map);
            var brain = new AIController(t);
            object? Bombs() => CallPrivate(brain, "FindBestStructureTarget", bomber, ai);
            object? Spies() => CallPrivate(brain, "FindNearbyEnemyStructure", spy, ai);
            void Feel(int feeling) { ai.Feelings[0] = feeling; }
            bool Asat()
            {
                theirs.Life = theirs.MaxLife; hunter.Life = hunter.MaxLife;
                if (!you.Units.Contains(theirs)) { you.Units.Add(theirs); t.Map.GetTile(theirs.Position).Units.Add(theirs); }
                if (!ai.Units.Contains(hunter)) { ai.Units.Add(hunter); t.Map.GetTile(hunter.Position).Units.Add(hunter); }
                typeof(Game).GetMethod("CheckASATIntercepts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(t, null);
                return !you.Units.Contains(theirs);
            }

            Feel(Relations.Friendly);
            Check(Bombs() == null && Spies() == null, "a power it feels friendly towards is no bombing target and no place for a spy");
            Check(CallPrivate(brain, "FindNearbyEnemy", spy, ai) == null, "and its units are nobody's enemy to go for");
            Check(brain.ChooseMissileTarget(ai, site) == null && brain.FrontCity(ai) == null, "nor a missile target, nor the front its drops and missiles are aimed from");
            Check(brain.CrashScore(new TilePosition(20, 7), ai) < 0, "a friend's army under a falling satellite counts against the square, as its own would");
            Check(brain.DisruptionTarget(sapper, ai, out _) == null, "its sappers leave a friend's supply line alone");
            Check(!Asat(), "its ASAT passes over a friend's satellite");
            Feel(Relations.Friendly - 1);
            Check(Bombs() is TilePosition b && b.Equals(aim.Position) && ReferenceEquals(Spies(), aim), "at 49 the city is its bombers' target and its spy's");
            Check(ReferenceEquals(CallPrivate(brain, "FindNearbyEnemy", spy, ai), near), "and its army an enemy to go for");
            Check(brain.ChooseMissileTarget(ai, site) == aim && brain.FrontCity(ai) == site, "and its missiles', and the front");
            Check(brain.CrashScore(new TilePosition(20, 7), ai) > 0, "and the army is worth a fall");
            Check(brain.DisruptionTarget(sapper, ai, out _) is TilePosition, "and the line is worth a sapper");
            Check(Asat(), "and the ASAT takes the satellite");
            Check(Relations.Feeling(you, ai) == Relations.Unset - Relations.AttackedFall, "an ASAT's kill is an attack: the owner's feeling falls by the same 10");
            Check(new AIController(t).IsFoe(ai, ai.PlayerId) == false, "a power is never its own foe");

            // ── Attacks and captures lower feelings by the set amounts, clamped at 0 ──
            Game f = PlainWorld(12, 6, 3);
            Player p0 = f.Players[0], p1 = f.Players[1], p2 = f.Players[2];
            p0.Feelings[1] = 40; p1.Feelings[0] = 40;
            Relations.Attacked(f, 1, 0);
            Check(Relations.Feeling(p0, p1) == 30 && Relations.Feeling(p1, p0) == 37,
                  $"an attack lowers the victim's feeling towards the attacker by {Relations.AttackedFall} and the attacker's by {Relations.AttackerFall} (40 to {Relations.Feeling(p0, p1)} and {Relations.Feeling(p1, p0)})");
            Structure taken = AddCity(f, 0, 5, 3);
            p0.Structures.Remove(taken); taken.OwnerId = 1; p1.Structures.Add(taken);
            f.TransferConnectedMines(taken, p0, p1);
            Check(Relations.Feeling(p0, p1) == 0, $"a captured city lowers the loser's feeling by {Relations.CaptureFall}: 30 to 0");
            Relations.Attacked(f, 1, 0);
            Check(Relations.Feeling(p0, p1) == 0 && p0.Feelings.Values.All(v => v >= 0), "and nothing goes below 0");
            var raider = Place(f, new Tank(), 1, 1, 1);
            var victim = Place(f, new Army(), 2, 2, 1);
            f.CalculateCombat(raider, victim, raider.Position);
            Check(Relations.Feeling(p2, p1) == Relations.Unset - Relations.AttackedFall, "a fight (Game.CalculateCombat) is an attack");
            Structure struck = AddCity(f, 2, 9, 4);
            f.AttackStructure(Place(f, new Artillery(), 1, 8, 4), struck);
            Check(Relations.Feeling(p2, p1) == Relations.Unset - 2 * Relations.AttackedFall, "so is a strike on a city");
            p0.Feelings[1] = 40; p2.Feelings[1] = 60;
            Relations.Nuclear(f, 1, new[] { 2 });
            Check(Relations.Feeling(p2, p1) == 10 && Relations.Feeling(p0, p1) == 30,
                  $"a nuclear strike: the target's owner falls {Relations.NuclearTargetFall}, everyone else {Relations.NuclearWitnessFall}");

            // ── Crossing 50 is news: a war, a pact, a betrayal ──
            Game w = PlainWorld(12, 6, 3);
            Player w0 = w.Players[0], w1 = w.Players[1], w2 = w.Players[2];
            w0.RecordContact(1); w0.RecordContact(2);
            w1.Feelings[2] = 50; w2.Feelings[1] = 30;
            Relations.Adjust(w, w1, w2, -1, Relations.Cause.Drift);
            NewsEvent? war = w.News.LastOrDefault();
            Check(war?.Kind == NewsKind.WarDeclared && war.ActorId == 1 && war.SubjectId == 2 && Relations.Feeling(w2, w1) == Relations.BetrayedFeeling,
                  "falling below 50 is a declaration of war, and the other's feeling back drops to 20");
            w1.Feelings[2] = 49; w2.Feelings[1] = 60;
            Relations.Adjust(w, w1, w2, 1, Relations.Cause.CommonEnemy);
            NewsEvent? pact = w.News.LastOrDefault();
            Check(pact?.Kind == NewsKind.PactSigned && Relations.Allied(w1, w2), "rising to 50 when the other already is makes a pact");
            Relations.Attacked(w, 2, 1);
            NewsEvent? betrayal = w.News.LastOrDefault(e => e.Kind == NewsKind.Betrayal);
            Check(betrayal != null && betrayal.ActorId == 2 && betrayal.SubjectId == 1 && !Relations.Allied(w1, w2)
                  && Relations.Feeling(w2, w1) == Relations.BetrayedFeeling - Relations.AttackerFall,
                  "an ally that attacks breaks the pact: a betrayal, blamed on the attacker");
            List<string> said = Headlines(w, 0, new Random(5));
            Check(said.Any(h => h.Contains("Emperor Player 1 has declared war on Emperor Player 2."))
                  && said.Any(h => h.Contains("Emperor Player 1 and Emperor Player 2 have signed a pact."))
                  && said.Any(h => h.StartsWith(NewsStory.SpecialMark) && h.Contains("Emperor Player 2 has broken the pact with Emperor Player 1")),
                  "ENN reports the war, the pact and, as a special report, the betrayal: " + string.Join(" / ", said));
            w.News.Clear();
            Game stranger = PlainWorld(12, 6, 3);
            stranger.Players[1].Feelings[2] = 50;
            Relations.Adjust(stranger, stranger.Players[1], stranger.Players[2], -1, Relations.Cause.Drift);
            Check(stranger.News.Count == 1 && !NewsDesk.Reportable(stranger.News.Peek(), 0) && NewsDesk.Reportable(stranger.News.Peek(), 1),
                  "between two powers the player has not met, it is not the player's news");
            w1.Feelings[0] = 70; w0.Feelings[1] = 55;
            Relations.Betray(w, 0, 1);
            Check(Relations.Feeling(w1, w0) == Relations.BetrayedFeeling && w.News.Any(e => e.Kind == NewsKind.Betrayal && e.ActorId == 0),
                  "the player's choice to turn on an ally drops that power's feeling towards them to 20, and is a betrayal");

            // ── Allies share sight, and only their own ──
            Game v = PlainWorld(40, 5, 3);
            Player v0 = v.Players[0], v1 = v.Players[1], v2 = v.Players[2];
            Place(v, new Army(), 0, 2, 2); Place(v, new Army(), 1, 20, 2); Place(v, new Army(), 2, 37, 2);
            v0.Feelings[1] = v1.Feelings[0] = v1.Feelings[2] = v2.Feelings[1] = 60;
            bool Sees(Player p, int x) => p.FogOfWar.TryGetValue(new TilePosition(x, 2), out var seen) && seen == VisibilityLevel.Visible;
            foreach (Player p in v.Players) p.UpdateVision(v.Map);
            Check(Sees(v0, 20) && Sees(v1, 2) && Sees(v1, 37), "allies see what each other's units see");
            Check(!Sees(v0, 37) && !Sees(v2, 2), "but not what an ally's other ally sees: no sight is passed on");
            v1.Feelings[0] = 49;
            v0.UpdateVision(v.Map);
            Check(!Sees(v0, 20), "one side cooling below 50 ends it");

            // ── A common enemy draws powers together; drift moves them apart ──
            Game c = PlainWorld(10, 5, 3);
            Player c0 = c.Players[0], c1 = c.Players[1], c2 = c.Players[2];
            c0.Feelings[2] = 20; c1.Feelings[2] = 25; c0.Feelings[1] = 40; c1.Feelings[0] = 45;
            c2.Feelings[0] = c2.Feelings[1] = 40;
            c.TurnNumber = 2;
            FullRound(c);   // round 3: the round's mechanics run the common enemy
            Check(Relations.Feeling(c0, c1) == 41 && Relations.Feeling(c1, c0) == 46 && Relations.Feeling(c2, c0) == 40,
                  "every 3 rounds, two powers below 30 towards the same third each gain 1 towards the other");

            // ── An idle army does not stroll into somebody else's city ──
            Game idle = PlainWorld(9, 9, 3);
            idle.Players[0].Feelings[1] = idle.Players[1].Feelings[0] = 80;   // player 1 is an ally, player 2 is not
            AddCity(idle, 1, 3, 4); AddCity(idle, 1, 5, 4); AddCity(idle, 2, 4, 3); Structure own = AddCity(idle, 2, 4, 5);
            var stroller = Place(idle, new Army(), 0, 4, 4);
            var idler = new AIController(idle, AIPlaystyle.Balanced);
            void Stroll()
            {
                stroller.MovementPoints = stroller.MaxMovementPoints;
                typeof(AIController).GetMethod("RandomMove", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(idler, new object[] { stroller });
            }
            for (int i = 0; i < 60; i++) Stroll();
            bool stayed = stroller.Position.Equals(new TilePosition(4, 4));
            idle.Players[2].Structures.Remove(own);
            own.OwnerId = 0;
            idle.Players[0].Structures.Add(own);
            for (int i = 0; i < 60 && stroller.Position.Equals(new TilePosition(4, 4)); i++) Stroll();
            Check(stayed && stroller.Position.Equals(own.Position), "an idle computer army walks into its own city, never an ally's or an enemy's");
            FullRound(c);
            Check(Relations.Feeling(c0, c1) == 41, "and not in between");
            c0.Feelings[1] = Relations.CommonEnemyCap;
            c.TurnNumber = 6;
            Relations.RoundPassed(c);
            Check(Relations.Feeling(c0, c1) == Relations.CommonEnemyCap, $"up to {Relations.CommonEnemyCap}, no further");
            c0.Drift[2] = new FeelingDrift(-1, 4);
            c.TurnNumber = 8;
            Relations.RoundPassed(c);
            int drifted = Relations.Feeling(c0, c2);
            c.TurnNumber = 9;
            Relations.RoundPassed(c);
            Check(drifted == 19 && Relations.Feeling(c0, c2) == 19, "a drift of -1 every 4 rounds takes 1 off on the fourth round only");

            // ── The game is over when only allies remain ──
            Game e = PlainWorld(20, 5, 3);
            AddCity(e, 0, 2, 2); AddCity(e, 1, 10, 2); Structure last = AddCity(e, 2, 17, 2);
            e.Players[0].Feelings[1] = e.Players[1].Feelings[0] = 60;
            Check(!Relations.OnlyAlliesRemain(e), "not over while a hostile power holds a city");
            e.Players[2].Structures.Remove(last);
            e.Map.GetTile(last.Position).Structure = null!;
            e.TurnNumber = 10;
            e.CheckForEliminatedPlayers();
            Check(Relations.OnlyAlliesRemain(e) && e.ProductionMessages.Any(m => m.Contains("Only allies remain")),
                  "over once every power holding a city or base is allied with every other, and the engine says so");
            e.Players[1].Feelings[0] = 49;
            Check(!Relations.OnlyAlliesRemain(e), "not if one side of the pair is not");
            Game alone = PlainWorld(20, 5, 2);
            AddCity(alone, 0, 2, 2);
            Check(!Relations.OnlyAlliesRemain(alone), "a lone holder is left to the old rule, which waits for the others' last units");

            // ── Random games: everyone hostile at the start, the same on the same seed ──
            GameSettings Settings(int seed) => new GameSettings
            {
                CommanderName = "Tester", MapType = MapType.Continents, MapSize = 50, NumberOfOpponents = 3, InitialTileSize = 16, Seed = seed,
                AIPersonalities = new List<AIPersonality>
                {
                    new AIPersonality("Hammer", AIPlaystyle.Aggressive), new AIPersonality("Wall", AIPlaystyle.Defensive), new AIPersonality("Even", AIPlaystyle.Balanced)
                }
            };
            string Table(Game g) => string.Join(";", g.Players.Select(a => string.Join(",", g.Players.Where(b => b != a).Select(b => Relations.Feeling(a, b)))));
            Game r1 = Generated(Settings(77)), r2 = Generated(Settings(77)), r3 = Generated(Settings(78));
            Check(r1.Players.All(a => a.Feelings.Count == r1.Players.Count - 1 && a.Feelings.Values.All(x => x < Relations.Friendly)),
                  "a random game starts with every power's feeling towards every other set, and all below 50: " + Table(r1));
            Check(Table(r1) == Table(r2) && Table(r1) != Table(r3), "the same seed gives the same feelings; another seed, others");
            // Many seeds, straight through SeedRandomGame: one game's twelve draws could all fall low by chance
            bool allHostile = true;
            for (int seed = 1; seed <= 200; seed++)
            {
                Game s = PlainWorld(4, 4, 4);
                s.Players[1].Personality = new AIPersonality("Wall", AIPlaystyle.Defensive);
                Relations.SeedRandomGame(s, seed);
                allHostile &= s.Players.All(a => a.Feelings.Count == 3 && a.Feelings.Values.All(x => x >= Relations.Lowest && x < Relations.Friendly));
            }
            Check(allHostile, "over 200 seeds, no starting feeling reaches 50, a Defensive power's included");
            Check(r1.Players[1].Feelings.Values.All(x => x <= Relations.RandomHighest - Relations.PersonalityShift)
                  && r1.Players[2].Feelings.Values.All(x => x >= Relations.RandomLowest + Relations.PersonalityShift),
                  "an Aggressive power starts 10 cooler, a Defensive one 10 warmer");
        }

        // ───────────────────────── neutral countries (the plan's Part 2) ─────────────────────────

        // A neutral country, Helvetia, beside a human (0) and a computer power (1) on open ground: its city Bern at (6,2)
        // held by the given number of armies. The neutral is id 2, below 8, so a colour still taken by id would be the
        // third player's green and the colour checks below would see it.
        private static (Game Game, Player Neutral, City Bern) NeutralWorld(int armies = 1, int width = 12, int height = 6)
        {
            Game game = Plain(width, height);
            AddCity(game, 0, 0, 0);
            AddCity(game, 1, width - 1, height - 1);
            Player neutral = game.AddNeutral("Helvetia");
            City bern = game.AddNeutralCity(neutral, new TilePosition(6, 2), "Bern", armies);
            foreach (Player p in game.Players) p.UpdateVision(game.Map);
            return (game, neutral, bern);
        }

        private static void NeutralCountries()
        {
            // ── Made by AddNeutral, after the powers ──
            var (game, neutral, bern) = NeutralWorld(armies: 5);
            Check(neutral.PlayerId == 2 && game.Players[2] == neutral && neutral.IsNeutral && neutral.IsAI && neutral.Personality == null
                  && ResourceRegistry.Currencies.All(r => neutral.GetResource(r) == 0),
                  "a neutral is added after the powers, its id its place in the list, a computer player with no personality and no stores");
            Check(bern.OwnerId == 2 && bern.GetName() == "Bern" && game.Map.GetTile(bern.Position).OwnerId == 2 && neutral.Structures.Contains(bern),
                  "its city is on the map, its own, under the name given");
            Check(game.Map.GetTile(bern.Position).Units.Count == Game.MaxUnitsPerTile && bern.Barracks.Count == 2
                  && neutral.Units.Count == 5 && neutral.Units.All(u => u.HomeStructureId == bern.StructureId),
                  "a garrison of five: three stand on the city's square, where they fight, and two are kept in the barracks");
            Check(bern.GetDefenseBonus() > City.WallDefense, "and those kept inside add to the walls");
            bool refused = false;
            try { game.AddNeutralCity(neutral, new TilePosition(0, 0), "Zurich"); } catch (ArgumentException) { refused = true; }
            Check(refused && neutral.Structures.Count == 1, "a neutral city is refused on a square already taken");

            // ── It takes no turn ──
            var seen = new List<int>();
            game.CurrentPlayerIndex = 0;
            int turn = game.TurnNumber;
            for (int i = 0; i < 6; i++) { game.NextTurn(); seen.Add(game.CurrentPlayerIndex); }
            Check(seen.SequenceEqual(new[] { 1, 0, 1, 0, 1, 0 }) && game.TurnNumber == turn + 3,
                  "Game.NextTurn steps over a neutral at the end of the list: two seats a round, and the round still ends: " + string.Join(",", seen));
            Game middle = Plain(8, 4);
            middle.Players.Add(new Player(2, "Player 2", true) { Peers = middle.Players });
            middle.Players[1].IsNeutral = true;
            middle.CurrentPlayerIndex = 0;
            middle.NextTurn();
            Check(middle.CurrentPlayerIndex == 2 && middle.TurnNumber == 1, "and one in the middle of it");

            // The window's loop (MainWindow's End Turn), with the AI's turns run in full: the neutral is never asked to play
            var (looped, loopNeutral, _) = NeutralWorld();
            var asked = new List<Player>();
            var loopBrain = new AIController(looped);
            for (int round = 0; round < 4; round++)
            {
                looped.NextTurn();
                while (looped.CurrentPlayer.IsAI) { asked.Add(looped.CurrentPlayer); loopBrain.ExecuteAITurn(looped.CurrentPlayer); looped.NextTurn(); }
            }
            Check(asked.Count == 4 && !asked.Contains(loopNeutral), "the window's AI loop never reaches it");

            // A caller that drives the seats itself and hands the neutral to the AI anyway: nothing happens
            var (driven, drivenNeutral, _) = NeutralWorld();
            Place(driven, new Army(), 1, 5, 2);
            driven.Players[1].Feelings[2] = 0;
            drivenNeutral.Feelings[1] = 0;
            string before = GraphDump.Of(driven);
            new AIController(driven).ExecuteAITurn(drivenNeutral);
            Check(GraphDump.Of(driven) == before, "AIController.ExecuteAITurn does nothing for a neutral, hostile and beside an enemy as it is");

            // ── No production, income, upkeep or growth; its cities heal ──
            var (still, stillNeutral, stillBern) = NeutralWorld(armies: 3);
            foreach (var (x, y) in new[] { (7, 1), (7, 3), (8, 1), (8, 2), (8, 3), (9, 2) })
                Place(still, new Tank(), 2, x, y);   // homeless tanks: a power would pay upkeep for every one
            stillBern.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Army), "Army"));
            still.Map.GetTile(stillBern.Position).Resource = ResourceType.Gold;   // a city on gold is paid its yield
            stillBern.Life = stillBern.MaxLife - 10;
            stillBern.LastAttackedTurn = -10;
            int units = stillNeutral.Units.Count;
            double populace = stillBern.Population;
            for (int i = 0; i < 6 * still.Players.Count(p => !p.IsNeutral); i++) still.NextTurn();
            Check(ResourceRegistry.Currencies.All(r => stillNeutral.GetResource(r) == 0) && stillNeutral.UpkeepCredit.Values.All(v => v == 0),
                  "six rounds on: a neutral has earned nothing and paid no upkeep");
            Check(stillNeutral.Units.Count == units && stillBern.CurrentProductionProgress == 0 && stillBern.ProductionQueue.Count == 1
                  && stillNeutral.Units.All(u => !u.IsUnpaid), "built nothing, and no unit went unpaid");
            Check(stillBern.Population == populace, "and its populace has not grown");
            Check(stillBern.Life > stillBern.MaxLife - 10, $"its city has healed ({stillBern.Life}/{stillBern.MaxLife})");

            // ── It never attacks ──
            // An Aggressive neutral with a tank beside the player's army, which it hates and which has one life left, through
            // five rounds of the window's loop. Run first with the neutral flag off, as the computer power it would otherwise
            // be: that one attacks, so the neutral's not attacking is the flag's doing, not a quiet board's.
            (Game Game, Unit Victim, Player Neutral, City Bern) Calm(bool neutralFlag)
            {
                var (g, n, b) = NeutralWorld();
                n.IsNeutral = neutralFlag;
                n.Personality = new AIPersonality("Hammer", AIPlaystyle.Aggressive);
                n.Feelings[0] = 0;
                n.Feelings[1] = 0;
                Place(g, new Tank(), 2, 5, 3);
                var victim = Place(g, new Army(), 0, 5, 2);
                victim.Life = 1;
                g.Players[1].Feelings[0] = 60;   // the other computer power leaves the player's army alone
                g.Players[1].Feelings[2] = 60;   // and the neutral
                foreach (Player p in g.Players) p.Gold = 500;   // nobody's units lose life to unpaid upkeep
                var brain = new AIController(g);
                for (int round = 0; round < 5; round++)
                {
                    g.NextTurn();
                    while (g.CurrentPlayer.IsAI) { brain.ExecuteAITurn(g.CurrentPlayer); g.NextTurn(); }
                }
                return (g, victim, n, b);
            }
            var control = Calm(neutralFlag: false);
            Check(!control.Game.Players[0].Units.Contains(control.Victim) || control.Victim.Life < 1,
                  "the same power, not neutral, attacks the player's weakened army beside it within five rounds");
            var calm = Calm(neutralFlag: true);
            Check(calm.Game.Players[0].Units.Contains(calm.Victim) && calm.Victim.Life == 1 && calm.Game.Players[1].Units.All(u => u.Life == u.MaxLife),
                  "a neutral, Aggressive and hating both its neighbours, attacks neither in five rounds");
            Check(calm.Neutral.Units.All(u => u.Position.Equals(calm.Bern.Position) || u.Position.Equals(new TilePosition(5, 3))), "and its units never move");

            // ── The AI leaves it alone at 50 or more, and goes for it below ──
            // An Aggressive AI's two tanks beside a neutral army in the open and a ruined, empty neutral city, as Part 1's
            // front. Both are there for the taking, so that at 49 the AI acts every time: a garrison inside full walls was
            // tried first and at 49 the AI went for it in only about half the runs, which proved nothing either way.
            Game Border(int? feeling)
            {
                var (g, n, city) = NeutralWorld(armies: 0);
                city.Life = 0;
                Place(g, new Army(), 2, 4, 2);
                Place(g, new Tank(), 1, 5, 2);
                Place(g, new Tank(), 1, 5, 3);
                g.Players[1].Personality = new AIPersonality("Hammer", AIPlaystyle.Aggressive);
                g.Players[1].Feelings[0] = 60;   // the player is no target, so the neutral is the only one there could be
                if (feeling is int f) g.Players[1].Feelings[n.PlayerId] = f;
                foreach (Player p in g.Players) p.UpdateVision(g.Map);
                g.CurrentPlayerIndex = 1;
                new AIController(g).ExecuteAITurn(g.Players[1]);
                return g;
            }
            bool Harmed(Game g) => g.Players[2].Units.Count < 1 || g.Players[2].Units.Any(u => u.Life < u.MaxLife) || g.Players[2].Structures.Count == 0;
            Game left = Border(null);
            Check(!left.Players[1].Feelings.ContainsKey(2) && Relations.Feeling(left.Players[1], left.Players[2]) == Relations.NeutralDefault
                  && Relations.NeutralDefault == 50, "a feeling towards a neutral nothing has set is 50");
            Check(!Harmed(left), "and at it an Aggressive AI beside a neutral's army and its ruined, empty city touches neither");
            Check(!Harmed(Border(Relations.Friendly)), "nor when the feeling is set to 50");
            Check(Harmed(Border(Relations.Friendly - 1)), "at 49 it attacks");
            Check(!Relations.Allied(left.Players[1], left.Players[2]), "50 both ways is no alliance: a neutral is nobody's ally");
            left.Players[1].Feelings[2] = 90; left.Players[2].Feelings[1] = 90;
            Check(!Relations.Allied(left, 1, 2) && !Relations.Allied(left.Players[2], left.Players[1]), "not even at 90");

            // ── It defends ──
            // Its army on Bern's square hits back: of forty fights, some cost the attacker life
            int hurt = 0;
            for (int i = 0; i < 40; i++)
            {
                var (fight, _, fightBern) = NeutralWorld();
                var attacker = Place(fight, new Army(), 1, 5, 2);
                fight.CalculateCombat(attacker, fight.Map.GetTile(fightBern.Position).Units[0], attacker.Position);
                if (attacker.Life < attacker.MaxLife) hurt++;
            }
            Check(hurt > 0, $"a neutral's garrison fights back: {hurt} of 40 attacking armies were hurt");

            // ── It can be taken: an ordinary capture, told as an occupation ──
            var (taken, takenNeutral, takenBern) = NeutralWorld(armies: 0);
            takenBern.Life = 0;
            Place(taken, new Tank(), 1, 5, 2);
            taken.Players[1].Personality = new AIPersonality("Hammer", AIPlaystyle.Aggressive);
            taken.Players[1].Feelings[2] = 20;
            foreach (Player p in taken.Players) p.UpdateVision(taken.Map);
            taken.Players[0].RecordContact(1);   // the player has met the taker, and so may hear of its war on a neutral
            taken.TurnNumber = 5;
            taken.LastWarReportTurn = 5;
            taken.GatherNews(1);   // the first gathering only takes stock
            taken.News.Clear();
            taken.CurrentPlayerIndex = 1;
            new AIController(taken).ExecuteAITurn(taken.Players[1]);
            Check(takenBern.OwnerId == 1 && taken.Players[1].Structures.Contains(takenBern) && !takenNeutral.Structures.Contains(takenBern),
                  "a computer power that feels 20 towards a neutral takes its ruined, empty city");
            taken.GatherNews(1);
            Check(taken.News.Any(e => e.Kind == NewsKind.WarDeclared && e.SubjectId == 2 && e.KnownTo?.Contains(0) == true),
                  "a war on a neutral is news to anyone who has met the other side: a neutral is known to all");
            var told = Headlines(taken, 1);
            Check(told.Any(h => h.Contains("Emperor Player 1 has occupied Bern, until now held by neutral Helvetia.")),
                  "ENN reports it as an occupation: " + string.Join(" | ", told));
            Check(told.Any(h => h.Contains("Emperor Player 1 has declared war on neutral Helvetia.")) && !told.Any(h => h.Contains("Emperor Helvetia")),
                  "and the neutral's turning against the taker as a war on a neutral; a neutral is named without a title");
            Check(!takenNeutral.HasBeenEliminated && !taken.IsPlayerEliminated(takenNeutral) && !told.Any(h => h.Contains("defeated")),
                  "a neutral left with nothing is not eliminated, and there is no news of it");
            taken.CheckForEliminatedPlayers();
            Check(!takenNeutral.HasBeenEliminated, "CheckForEliminatedPlayers leaves it alone too");

            // ── It doesn't count for game over ──
            var (over, overNeutral, _) = NeutralWorld();
            Player rival = over.Players[1];
            foreach (Structure s in rival.Structures.ToList()) { over.Map.GetTile(s.Position).Structure = null!; rival.Structures.Remove(s); }
            over.MarkEliminated(rival);
            Check(over.AllRivalsEliminated(over.Players[0]) && overNeutral.Structures.Count > 0,
                  "with every rival out, the player has won, though a neutral city still stands");
            Check(!Relations.Holders(over).Contains(overNeutral) && !Relations.OnlyAlliesRemain(over),
                  "a neutral holds nothing that counts, and is no ally to end the game with");
            over.MarkEliminated(overNeutral);
            Check(!overNeutral.HasBeenEliminated && overNeutral.Structures.Count > 0, "Game.MarkEliminated will not take a neutral out either");

            // ── Drawn in grey, never in the colour of its place in the list ──
            Check(MapRenderer.PlayerColor(game, 2) == MapRenderer.NeutralColor && MapRenderer.PlayerColor(2) != MapRenderer.NeutralColor
                  && MapRenderer.Paint(game.Players, 2) == MapRenderer.NeutralPaint && MapRenderer.PlayerColor(game, 1) == MapRenderer.PlayerColor(1),
                  "a neutral at id 2 is grey, not the third player's colour, and a power keeps its own");
            Game crowded = new Game(10, 4, 9, 0, 0, 0);
            Player ninth = crowded.AddNeutral("Thule");
            bool threw = false;
            try { threw = MapRenderer.PlayerColor(crowded, ninth.PlayerId) != MapRenderer.NeutralColor; } catch (IndexOutOfRangeException) { threw = true; }
            Check(ninth.PlayerId == 9 && !threw, "a neutral past the end of the eight colours is grey too, and nothing reads past the table");
            Check(MapRenderer.NeutralColor != System.Windows.Media.Color.FromRgb(140, 140, 140), "a neutral is not the mountains' grey");
            {
                for (int x = 0; x < game.Map.Width; x++)
                    for (int y = 0; y < game.Map.Height; y++)
                        game.Players[0].FogOfWar[new TilePosition(x, y)] = VisibilityLevel.Visible;
                var minimap = new MapRenderer(game, 16, ArtStyle.Classic).RenderMinimap(game.Players[0]);
                var pixels = new byte[minimap.BackBufferStride * minimap.PixelHeight];
                minimap.CopyPixels(pixels, minimap.BackBufferStride, 0);
                int at = bern.Position.Y * 2 * minimap.BackBufferStride + bern.Position.X * 2 * 4;
                var shown = System.Windows.Media.Color.FromRgb(pixels[at + 2], pixels[at + 1], pixels[at]);
                Check(shown == MapRenderer.NeutralColor, $"the renderer draws Bern grey on the minimap ({shown})");
            }
            if (PixelArt.Available)
            {
                uint[] Pixels(System.Windows.Media.Imaging.BitmapSource picture)
                {
                    var pixels = new uint[picture.PixelWidth * picture.PixelHeight];
                    picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
                    return pixels;
                }
                uint[] grey = Pixels(Needed(PixelArt.Unit("Army", MapRenderer.Paint(game.Players, 2)))), green = Pixels(Needed(PixelArt.Unit("Army", 2)));
                Check(!grey.SequenceEqual(green), "and its pixel pieces are painted grey, not green");
                // Its city's scene (the structure panel's picture): an empty city, so only the buildings and flag can differ
                var (scene, sceneNeutral, sceneBern) = NeutralWorld(armies: 0);
                uint[] asNeutral = Pixels(Needed(SceneComposer.Compose(scene, sceneBern, 0)));
                sceneNeutral.IsNeutral = false;
                uint[] asThird = Pixels(Needed(SceneComposer.Compose(scene, sceneBern, 0)));
                Check(!asNeutral.SequenceEqual(asThird), "and its city's scene is painted grey, not in the third player's colour");
            }

            // ── Kept apart from the rest ──
            var (quiet, quietNeutral, quietBern) = NeutralWorld();
            var walker = Place(quiet, new Army(), 0, 5, 3);
            quiet.Players[0].UpdateVision(quiet.Map);
            Check(quiet.EnemiesInVision(walker, quiet.Players[0]).Count == 0, "a neutral's garrison is no reason for a route to stop: it never moves or attacks");
            double price = Market.SellPrice(quiet, ResourceType.Steel);
            Game bare = Plain(12, 6);
            AddCity(bare, 0, 0, 0);
            AddCity(bare, 1, 11, 5);
            Check(Math.Abs(Market.SellPrice(bare, ResourceType.Steel) - price) < 1e-9, "the market does not count a neutral among those trading");
            quiet.Players[0].Feelings[2] = 10; quiet.Players[1].Feelings[2] = 10;
            quiet.TurnNumber = Relations.CommonEnemyEvery * 4;
            Relations.RoundPassed(quiet);
            Check(Relations.Feeling(quiet.Players[0], quiet.Players[1]) == Relations.Unset && Relations.Feeling(quiet.Players[1], quiet.Players[0]) == Relations.Unset
                  && !quietNeutral.Feelings.Any(), "a neutral both powers dislike is no common enemy, and makes no friends itself");
            Check(NewsDesk.Name(quiet, 2) == "Helvetia" && NewsDesk.Name(quiet, 1) == "Emperor Player 1", "ENN names a neutral without a title");
            quiet.TurnNumber = 40;
            quiet.GatherNews(0);
            var report = quiet.News.FirstOrDefault(e => e.Kind == NewsKind.WarReport);
            Check(report?.Standings != null && report.Standings.Count == 2 && report.Standings.All(s => s.PlayerId != 2), "the war report leaves neutrals out");
            quiet.News.Clear();
            walker.SetSentry();
            quiet.CurrentPlayerIndex = 1;
            quiet.NextTurn();   // the round's mechanics check the sentries
            Check(walker.IsOnSentry, "a sentry beside a neutral's garrison does not wake for it");
            Relations.Nuclear(quiet, 1, new[] { 0 });
            Check(!quietNeutral.Feelings.ContainsKey(1) && !quiet.News.Any(e => e.Kind == NewsKind.WarDeclared && e.ActorId == 2),
                  "a nuclear strike on someone else leaves a neutral unmoved: it does not turn on the firer");

            // ── Saved and loaded ──
            var (kept, keptNeutral, keptBern) = NeutralWorld(armies: 4);
            kept.Players[1].Feelings[2] = 35;
            keptBern.Life = keptBern.MaxLife - 7;
            string dump = GraphDump.Of(kept);
            SaveGame.Loaded loaded = SaveGame.FromJson(SaveGame.ToJson(kept, new GameSettings { MapSize = 12 }, new List<GameMessage>(), 24));
            Player back = loaded.Game.Players[2];
            Check(back.IsNeutral && back.Name == "Helvetia" && back.Structures.OfType<City>().Single().GetName() == "Bern"
                  && back.Units.Count == 4 && Relations.Feeling(loaded.Game.Players[1], back) == 35,
                  "a neutral survives a save and load: still neutral, its city, garrison and the feelings towards it");
            Check(GraphDump.Of(loaded.Game) == dump, "and the whole game is the same after it");
            loaded.Game.CurrentPlayerIndex = 1;
            loaded.Game.NextTurn();
            Check(loaded.Game.CurrentPlayerIndex == 0, "and a loaded game still steps over it");
        }

        // ───────────────────────── scenarios: .scene files (ScenarioFile, ScenarioBuilder) ─────────────────────────

        // A small scenario with one of everything the format has: a power with a two-word name, a leader, a title, a
        // colour, stores, upgrades for the empire and for a city, a capital, a base with a shipyard and ships kept in
        // it, a mine on a deposit, units spilling off a full square, aircraft and foot units kept in a city, a ship at
        // sea; a power with no leader or title; one that starts at random in a region, with a named capital and units
        // kept in it; a neutral with a mixed garrison; and feelings one way, both ways, with drift, towards a neutral and
        // by default. Not square, as no random map ever is not: a swapped x and y would show.
        private static readonly string SampleScene = string.Join("\n", new[]
        {
            "# A sample for the self-test",                       //  1
            "scenario: Test Straits",                             //  2
            "description: A sample for the self-test.",           //  3
            "size: 16 x 10",                                      //  4
            "turn-limit: 50",                                     //  5
            "legend: ~ sea  . plains  , land  f forest  h hills  ^ mountains", // 6
            "map:",                                               //  7
            "  ,,,,,,~~~~,,,,,,",                                 //  8  y0
            "  ,,,,,,~~~~,,,,,,",                                 //  9  y1
            "  ,,h,,,~~~~,,^,,,",                                 // 10  y2
            "  ,,,,,,~~~~,,^,,,",                                 // 11  y3
            "  ,,,,,,~~~~,,,,,,",                                 // 12  y4
            "  ,,,,,,~~~~,,,,,,",                                 // 13  y5
            "  ~~~~~~~~~~~~~~~~",                                 // 14  y6
            "  ~~,,,,,,,,,,,,~~",                                 // 15  y7
            "  ~~,,,,,,,,,,,,~~",                                 // 16  y8
            "  ~~,,,,,,,,,,,,~~",                                 // 17  y9
            "resource oil 1,4 Black Fen",                         // 18
            "power Red Kingdom",                                  // 19
            "  leader: Ada Stone",                                // 20
            "  title: Queen",                                     // 21
            "  colour: yellow",                                   // 22
            "  ai: Aggressive",                                   // 23
            "  stores: gold 40, steel 30, oil 15",                // 24
            "  upgrades: Roads, Military I",                      // 25
            "  city Redhold 1,1 capital with Industry",           // 26
            "  base Redport 5,2 shipyard",                        // 27
            "  mine steel 2,2 Grey Hill",                         // 28
            "  units at Redhold: 4 army",                         // 29
            "  units at 3,4: 2 tanks",                            // 30
            "  units in Redport: 2 destroyer",                    // 31
            "  units in Redhold: fighter, 2 army",                // 32
            "  units at 7,3: submarine",                          // 33
            "power Blue",                                         // 34
            "  colour: cyan",                                     // 35
            "  ai: Naval",                                        // 36
            "  city Bluetown 14,1 capital",                       // 37
            "  units at 13,1: army",                              // 38
            "power Green Cape",                                   // 39
            "  leader: Odo",                                      // 40
            "  start: random region 3,7 12,9",                    // 41
            "  capital: Capetown",                                // 42
            "  units in Capetown: artillery",                     // 43
            "neutral Freeport",                                   // 44
            "  city Freeport 10,4 garrison 2 army, tank",         // 45
            "feelings:",                                          // 46
            "  Red Kingdom -> Blue 10",                           // 47
            "  Blue <-> Green Cape 70 drift -1/4",                // 48
            "  Red Kingdom -> Freeport 20",                       // 49
            "  default 33",                                       // 50
        });

        private static Scenario SampleScenario()
        {
            var (scenario, errors) = ScenarioFile.Parse(SampleScene);
            if (scenario == null) throw new InvalidOperationException("the sample scenario does not parse: " + string.Join("; ", errors));
            return scenario;
        }

        private static Game BuildSample(string power, int seed = 7) =>
            ScenarioBuilder.Build(SampleScenario(), new GameSettings { ScenarioPower = power, Seed = seed });

        // The sample with one line replaced (by its number), or with lines added after it
        private static string SampleWith(int line, string replacement) =>
            string.Join("\n", SampleScene.Split('\n').Select((text, i) => i + 1 == line ? replacement : text));

        // Parses the text and checks one error names the line and says what is wrong
        private static void ErrorAt(string text, int line, string says, string what)
        {
            var (scenario, errors) = ScenarioFile.Parse(text);
            if (scenario != null) errors.AddRange(ScenarioFile.Check(scenario));
            ScenarioError? found = errors.FirstOrDefault(e => e.Line == line && e.Message.Contains(says, StringComparison.OrdinalIgnoreCase));
            Check(found != null && found.ToString().StartsWith($"Line {line}: "),
                  $"{what}: {(found != null ? found.ToString() : "not found; got " + (errors.Count == 0 ? "no errors" : string.Join(" | ", errors)))}");
        }

        private static void Scenarios()
        {
            // ── The sample parses, and builds exactly ──
            var (parsed, parseErrors) = ScenarioFile.Parse(SampleScene);
            Check(parsed != null && parseErrors.Count == 0, "the sample scene parses with no errors" + (parseErrors.Count > 0 ? ": " + string.Join(" | ", parseErrors) : ""));
            Check(parsed != null && ScenarioFile.Check(parsed).Count == 0, "and builds with no errors");
            Game game = BuildSample("Blue");
            Player blue = game.Players[0], red = game.Players[1], green = game.Players[2], freeport = game.Players[3];
            Check(game.Map.Width == 16 && game.Map.Height == 10 && game.Players.Count == 4,
                  "the map is the file's size, 16 x 10, with three powers and a neutral");
            Check(blue.Country == "Blue" && !blue.IsAI && red.Country == "Red Kingdom" && red.IsAI && green.Country == "Green Cape" && green.IsAI
                  && freeport.IsNeutral && freeport.Name == "Freeport",
                  "the power the human picked is player 0; the others follow in file order and are the computer's; the neutral comes last");
            Check(game.Map.GetTile(new TilePosition(2, 2)).Terrain == TerrainType.Hills && game.Map.GetTile(new TilePosition(12, 3)).Terrain == TerrainType.Mountain
                  && game.Map.GetTile(new TilePosition(0, 9)).Terrain == TerrainType.Ocean && game.Map.GetTile(new TilePosition(15, 1)).Terrain == TerrainType.Land
                  && game.Map.GetTile(new TilePosition(6, 0)).Terrain == TerrainType.CoastalWater && game.Map.GetTile(new TilePosition(7, 0)).Terrain == TerrainType.Ocean,
                  "terrain comes from the rows, x across and y down, and sea beside land becomes coastal water");
            Check(game.Map.GetTile(new TilePosition(1, 4)).Resource == ResourceType.Oil, "a resource line puts the deposit on its square");

            // Names, titles and what ENN calls them
            Check(red.Name == "Ada Stone" && red.Title == "Queen" && NewsDesk.Name(game, red.PlayerId) == "Queen Ada Stone",
                  $"a leader and a title: ENN says \"{NewsDesk.Name(game, red.PlayerId)}\"");
            Check(NewsDesk.Name(game, blue.PlayerId) == "Blue" && NewsDesk.Name(game, green.PlayerId) == "Odo" && NewsDesk.Name(game, freeport.PlayerId) == "Freeport",
                  "no title: ENN names the leader alone, or the country when there is no leader either; a neutral by its name");
            Check(NewsDesk.Welcome(red.Name, red.Title).StartsWith("Welcome Queen Ada Stone,") && NewsDesk.Welcome("Alessi").StartsWith("Welcome Emperor Alessi,"),
                  "the welcome uses the title, and a random game's is still \"Welcome Emperor ...\"");
            Check(NewsDesk.Name(ThreePowers(), 1) == "Emperor Player 1", "a game without a scenario still says \"Emperor\"");
            Check(red.Personality?.Playstyle == AIPlaystyle.Aggressive && blue.Personality?.Playstyle == AIPlaystyle.Naval && green.Personality?.Playstyle == AIPlaystyle.Balanced,
                  "each power plays as its \"ai:\" line says, Balanced when it has none");

            // Stores
            Check(red.Gold == 40 && red.Steel == 30 && red.Oil == 15 && red.GetResource(ResourceType.Uranium) == 0,
                  "stores: gold 40, steel 30, oil 15, and nothing not listed");
            Check(blue.Gold == ScenarioFile.StandardGold && blue.Steel == 0 && blue.Oil == 0, $"a power with no stores line starts as a new game does: {ScenarioFile.StandardGold} gold");

            // Holdings
            var redhold = red.Structures[0] as City;
            var redport = red.Structures.OfType<Base>().SingleOrDefault();
            var mine = red.Structures.OfType<Mine>().SingleOrDefault();
            Check(redhold != null && redhold.GetName() == "Redhold" && redhold.Position.Equals(new TilePosition(1, 1)) && game.Map.GetTile(redhold.Position).Structure == redhold
                  && game.Map.GetTile(redhold.Position).OwnerId == red.PlayerId,
                  "the capital is its owner's first holding, on its square, under the file's name");
            Check(redhold != null && redhold.HasIndustry && !blue.Structures[0].HasIndustry, "a city's \"with Industry\" is granted to that city alone");
            Check(redport != null && redport.GetName() == "Redport" && redport.HasShipyard && redport.CanProduceNaval, "a base with \"shipyard\" can build and keep ships");
            Check(mine != null && mine.Resource == ResourceType.Steel && mine.GetName() == "Grey Hill" && game.Map.GetTile(new TilePosition(2, 2)).Resource == ResourceType.Steel
                  && mine.IsConnected,
                  "a mine is on a steel deposit of its own, named, and connected to its owner's city by a supply line");
            var bluetown = blue.Structures.Single();
            Check(bluetown.GetName() == "Bluetown" && bluetown.Position.Equals(new TilePosition(14, 1)), "the other power's city is where its line says");

            // Upgrades: granted, not bought; Military I is on every army exactly once
            int armyLife = new Army().MaxLife;
            Check(red.HasRoads && red.HasMilitary1 && !red.HasHighways && !blue.HasRoads && !blue.HasMilitary1, "upgrades: Roads and Military I, for that power alone");
            Check(red.Units.OfType<Army>().All(a => a.MaxLife == armyLife + CivicUpgrades.MilitaryLife && a.Life == a.MaxLife)
                  && blue.Units.OfType<Army>().All(a => a.MaxLife == armyLife),
                  $"Military I gives every one of the power's armies {CivicUpgrades.MilitaryLife} more life, once ({armyLife} to {armyLife + CivicUpgrades.MilitaryLife}), and no one else's");
            Check(Enumerable.Range(0, 16).Any(x => Enumerable.Range(0, 10).Any(y => game.Map.GetTile(new TilePosition(x, y)).RoadOwnerId == red.PlayerId)),
                  "its roads are laid at once between its city and its base");
            Check(redhold != null && redhold.Population == new City().Population && red.Gold == 40, "and granting them cost no populace and no stores");

            // Units
            int OnSquare(Player p, int x, int y, Type type) => game.Map.GetTile(new TilePosition(x, y)).Units.Count(u => u.OwnerId == p.PlayerId && u.GetType() == type);
            Check(OnSquare(red, 1, 1, typeof(Army)) == 3 && OnSquare(red, 0, 0, typeof(Army)) == 1,
                  "4 armies at the capital: 3 on its square (a square holds 3), and the fourth on the first square around it, the same one every time");
            Check(OnSquare(red, 3, 4, typeof(Tank)) == 2, "2 tanks at 3,4, on that square");
            Check(redport != null && redport.Shipyard.Count == 2 && redport.Shipyard.All(s => s is Destroyer && s.Position.X == -1),
                  "2 destroyers kept in the base's shipyard, off the map");
            Check(redhold != null && redhold.Airport.Count == 1 && redhold.Airport[0] is Fighter fighter && fighter.HomeBaseId == redhold.StructureId
                  && redhold.Barracks.Count == 2 && redhold.Barracks.All(a => a is Army),
                  "a fighter in the capital's airport, homed there, and 2 armies in its barracks");
            Check(OnSquare(red, 7, 3, typeof(Submarine)) == 1, "a submarine at sea, at 7,3");
            Check(red.Units.Count == 4 + 2 + 2 + 1 + 2 + 1 && blue.Units.Count == 1 && OnSquare(blue, 13, 1, typeof(Army)) == 1,
                  $"every unit the lines list, and no others: {red.Units.Count} for the Red Kingdom, {blue.Units.Count} for Blue");
            Check(game.Players.Where(p => !p.IsNeutral).SelectMany(p => p.Units).All(u => u.HomeStructureId >= 0 && game.Players[u.OwnerId].Structures.Any(s => s.StructureId == u.HomeStructureId)),
                  "every unit has a home among its owner's cities and bases, so upkeep finds it one");
            Check(game.Map.GetTile(new TilePosition(0, 0)).Units.All(u => u.HomeStructureId == redhold?.StructureId), "a unit placed at a city is homed in that city");

            // The neutral
            City? freeportCity = freeport.Structures.OfType<City>().SingleOrDefault();
            Check(freeportCity != null && freeportCity.GetName() == "Freeport" && freeportCity.Position.Equals(new TilePosition(10, 4))
                  && game.Map.GetTile(freeportCity.Position).Units.Count(u => u.OwnerId == freeport.PlayerId) == 3
                  && freeport.Units.OfType<Army>().Count() == 2 && freeport.Units.OfType<Tank>().Count() == 1,
                  "the neutral's city with its garrison of 2 armies and a tank, all three on its square");

            // Feelings and drift
            Check(Relations.Feeling(red, blue) == 10 && Relations.Feeling(blue, red) == 33, "Red Kingdom -> Blue 10 is one way; Blue's towards Red is the default, 33");
            Check(Relations.Feeling(blue, green) == 70 && Relations.Feeling(green, blue) == 70 && Relations.Allied(blue, green),
                  "Blue <-> Green Cape 70 sets both ways: they start allied");
            Check(blue.Drift.TryGetValue(green.PlayerId, out FeelingDrift drift) && drift == new FeelingDrift(-1, 4)
                  && green.Drift.TryGetValue(blue.PlayerId, out FeelingDrift back) && back == new FeelingDrift(-1, 4) && !red.Drift.Any(),
                  "drift -1/4 is set both ways on that pair, and on no other");
            Check(Relations.Feeling(red, green) == 33 && Relations.Feeling(green, red) == 33, "a pair the file does not list starts at the default");
            Check(Relations.Feeling(red, freeport) == 20 && Relations.Feeling(blue, freeport) == Relations.NeutralDefault && Relations.Feeling(freeport, red) == Relations.NeutralDefault,
                  "a feeling towards a neutral is the file's (20), and one it does not list stays at 50, not the default: a neutral is nobody's target unless the file says so");
            var noDefault = ScenarioFile.Parse(SampleWith(50, "  # no default")).Scenario!;
            Check(noDefault.Feeling("Red Kingdom", "Green Cape") == Relations.Unset, $"with no default line, an unlisted pair of powers starts at {Relations.Unset}");
            var neutralDefault = ScenarioFile.Parse(SampleWith(50, "  default neutral 40")).Scenario!;
            Game cooler = ScenarioBuilder.Build(neutralDefault, new GameSettings { Seed = 7 });
            Check(Relations.Feeling(cooler.Players[1], cooler.Players[3]) == 40 && Relations.Feeling(cooler.Players[0], cooler.Players[3]) == 20,
                  "\"default neutral 40\" sets every unlisted feeling with a neutral; a listed one keeps its number");

            // Colours follow the power, not its place
            Check(red.Colour == 3 && blue.Colour == 6 && green.Colour == 0 && MapRenderer.Paint(game.Players, blue.PlayerId) == 6
                  && MapRenderer.Paint(game.Players, red.PlayerId) == 3 && MapRenderer.PlayerColor(game, blue.PlayerId) == MapRenderer.PlayerColor(6)
                  && MapRenderer.Paint(game.Players, freeport.PlayerId) == MapRenderer.NeutralPaint,
                  "colours: yellow and cyan as their lines say, the first free one (blue) for the power with none, even for player 0; the neutral grey");
            Check(MapRenderer.Paint(ThreePowers().Players, 2) == 2, "a random game's power is still the colour of its place");

            // The Diplomacy window's swatch for a power is that power's colour, wherever it is in the list
            var diplomacy = new DiplomacyWindow(game, blue);
            var swatches = diplomacy.CardsPanel.Children.OfType<System.Windows.Controls.Border>()
                .Select(card => ((((card.Child as System.Windows.Controls.StackPanel)?.Children[0] as System.Windows.Controls.StackPanel)?.Children[0] as System.Windows.Controls.Border)?.Background
                                 as System.Windows.Media.SolidColorBrush)?.Color).ToList();
            Check(swatches.SequenceEqual(new System.Windows.Media.Color?[] { MapRenderer.PlayerColor(3), MapRenderer.PlayerColor(0) }),
                  "the Diplomacy window shows each power in its own colour: the Red Kingdom yellow, Green Cape blue");
            diplomacy.Close();

            // Scenario-wide rules
            Check(game.KeepCityNames && game.TurnLimit == 50 && !Generated(new GameSettings { MapSize = 50, NumberOfOpponents = 1, InitialTileSize = 16, Seed = 5 }).KeepCityNames,
                  "a scenario game keeps captured cities' names and has its turn limit; a random game does neither");

            // ── The human's choice moves no holding and no feeling ──
            Game asRed = BuildSample("Red Kingdom");
            Player red0 = asRed.Players[0], blue1 = asRed.Players.Single(p => p.Country == "Blue");
            Check(red0.Country == "Red Kingdom" && !red0.IsAI && red0.Structures[0].Position.Equals(new TilePosition(1, 1)) && Relations.Feeling(red0, blue1) == 10
                  && Relations.Feeling(blue1, red0) == 33 && red0.Colour == 3 && blue1.Colour == 6,
                  "played as the Red Kingdom instead, it is player 0, with the same capital, the same feelings and the same colour");
            string Layout(Game g) => string.Join(";", g.Players.OrderBy(p => p.Country).SelectMany(p => p.Structures.Select(s => $"{p.Country}:{s.GetName()}@{s.Position.X},{s.Position.Y}")
                .Concat(p.Units.Select(u => $"{p.Country}:{u.GetType().Name}@{u.Position.X},{u.Position.Y}").OrderBy(s => s, StringComparer.Ordinal))));
            Check(Layout(asRed) == Layout(game), "and every holding and unit, the random start's too, is where it was when Blue was picked");

            // ── Random starts ──
            City? capetown = green.Structures.OfType<City>().SingleOrDefault();
            Check(capetown != null && capetown.GetName() == "Capetown" && capetown.Position.X >= 3 && capetown.Position.X <= 12 && capetown.Position.Y >= 7 && capetown.Position.Y <= 9,
                  $"a random start is a city inside its region, named by \"capital:\" ({capetown?.Position.X},{capetown?.Position.Y})");
            Check(green.Units.OfType<Army>().Count() == 2 && green.Units.OfType<Tank>().Count() == 1 && green.Units.Where(u => !(u is Artillery)).All(u => u.Position.X >= 0)
                  && capetown != null && capetown.MotorPool.Count == 1 && capetown.MotorPool[0] is Artillery,
                  "with the standard start's 2 armies and a tank around it, and the artillery its line keeps inside");
            Check(green.Units.All(u => u.HomeStructureId == capetown?.StructureId), "all homed in its city");
            Check(Layout(BuildSample("Blue", seed: 7)) == Layout(game), "the same seed gives the same random start");
            var places = Enumerable.Range(1, 8).Select(seed => BuildSample("Blue", seed).Players[2].Structures[0].Position).Distinct().Count();
            Check(places > 1, $"and other seeds other places: {places} different squares from 8 seeds");
            Check(Layout(BuildSample("Blue", seed: 7)).Split(';').Where(s => !s.StartsWith("Green Cape")).SequenceEqual(Layout(BuildSample("Blue", seed: 3)).Split(';').Where(s => !s.StartsWith("Green Cape"))),
                  "the seed moves only the random start: every fixed holding and unit stays put");
            // A narrow region, two squares wide at the east end of the southern land: every seed keeps inside it
            Scenario narrow = ScenarioFile.Parse(SampleWith(41, "  start: random region 12,7 13,9")).Scenario!;
            var narrowStarts = Enumerable.Range(1, 8).Select(seed => ScenarioBuilder.Build(narrow, new GameSettings { Seed = seed }).Players[2].Structures[0].Position).ToList();
            Check(narrowStarts.All(p => p.X >= 12 && p.X <= 13 && p.Y >= 7 && p.Y <= 9),
                  $"a random start keeps inside its region, however small, on every seed: {string.Join(" ", narrowStarts.Select(p => $"{p.X},{p.Y}"))}");

            // ── A captured scenario city keeps its name ──
            Check(game.NameOnCapture(bluetown, red) == "Bluetown", "a scenario's captured city keeps its name");
            for (int keep = 0; keep < 2; keep++)
            {
                bool renamedKept = false, won = false;
                for (int attempt = 0; attempt < 40 && !won; attempt++)
                {
                    Game fight = ThreePowers();
                    fight.KeepCityNames = keep == 1;
                    AddCity(fight, 0, 1, 1);
                    AddCity(fight, 2, 10, 4);
                    Structure ruin = AddCity(fight, 0, 6, 2);
                    ruin.CustomName = "Warsaw";
                    ruin.Life = 0;
                    var spy = Place(fight, new Spy { IsRevealed = true }, 2, 6, 2);
                    var tank = Place(fight, new Tank(), 1, 5, 2);
                    AiAttack(fight, tank, spy);
                    if (ruin.OwnerId != 1) continue;
                    won = true;
                    renamedKept = keep == 1 ? ruin.GetName() == "Warsaw" : ruin.GetName() != "Warsaw";
                }
                Check(won && renamedKept, keep == 1 ? "a city the computer takes after a fight keeps its scenario name (Warsaw stays Warsaw)"
                                                    : "in a random game the same capture still renames it after the captor's commander");
            }
            // The third capture site: a unit standing in an enemy city breaches the last of its walls
            for (int keep = 0; keep < 2; keep++)
            {
                bool breached = false, named = false;
                for (int attempt = 0; attempt < 40 && !breached; attempt++)
                {
                    var (siege, _, bern) = NeutralWorld(armies: 0);
                    siege.KeepCityNames = keep == 1;
                    bern.Life = 1;
                    Place(siege, new Tank(), 1, bern.Position.X, bern.Position.Y);
                    siege.Players[1].Personality = new AIPersonality("Hammer", AIPlaystyle.Aggressive);
                    siege.Players[1].Feelings[2] = 20;
                    foreach (Player p in siege.Players) p.UpdateVision(siege.Map);
                    siege.CurrentPlayerIndex = 1;
                    new AIController(siege).ExecuteAITurn(siege.Players[1]);
                    if (bern.OwnerId != 1) continue;
                    breached = true;
                    named = keep == 1 ? bern.GetName() == "Bern" : bern.GetName() != "Bern";
                }
                Check(breached && named, keep == 1 ? "and one whose walls the computer breaches from inside (Bern stays Bern)" : "which a random game renames too");
            }
            for (int keep = 0; keep < 2; keep++)
            {
                var (taken, _, bern) = NeutralWorld(armies: 0);
                taken.KeepCityNames = keep == 1;
                bern.Life = 0;
                Place(taken, new Tank(), 1, 5, 2);
                taken.Players[1].Personality = new AIPersonality("Hammer", AIPlaystyle.Aggressive);
                taken.Players[1].Feelings[2] = 20;
                foreach (Player p in taken.Players) p.UpdateVision(taken.Map);
                taken.CurrentPlayerIndex = 1;
                new AIController(taken).ExecuteAITurn(taken.Players[1]);
                Check(bern.OwnerId == 1 && (keep == 1 ? bern.GetName() == "Bern" : bern.GetName() != "Bern"),
                      keep == 1 ? "so does an empty city the computer walks into (Bern stays Bern)" : $"which a random game renames ({bern.GetName()})");
            }

            // ── The turn limit ──
            Game limited = BuildSample("Blue");
            limited.TurnNumber = 50;
            Check(!limited.TurnLimitReached, "the game goes on through the last round, 50");
            limited.TurnNumber = 51;
            Check(limited.TurnLimitReached && limited.TurnLimitLeaders().SequenceEqual(new[] { limited.Players[1] }),
                  "after it, the power with the most cities and bases wins: the Red Kingdom, with 2");
            limited.Players[0].Structures.Add(limited.CreateStructure(typeof(Base), new TilePosition(14, 4), 0));
            Check(limited.TurnLimitLeaders().Count == 2, "a tie is shared");
            for (int i = 0; i < 3; i++) limited.Players[3].Structures.Add(limited.CreateStructure(typeof(City), new TilePosition(-1, -1), 3));
            Check(!limited.TurnLimitLeaders().Contains(limited.Players[3]), "and a neutral never wins, however many cities it holds");
            Check(!ThreePowers().TurnLimitReached, "a game with no turn limit never reaches one");

            // ── Saved and loaded ──
            var loaded = SaveGame.FromJson(SaveGame.ToJson(game, new GameSettings { ScenarioPath = "x.scene", ScenarioPower = "Blue", Seed = 7 }, new List<GameMessage>(), 32));
            Game again = loaded.Game;
            Check(again.Players[1].Title == "Queen" && again.Players[1].Country == "Red Kingdom" && again.Players[0].Title == "" && again.Players[1].Colour == 3
                  && again.Players[0].Colour == 6 && again.Players[3].IsNeutral && again.KeepCityNames && again.TurnLimit == 50,
                  "a saved scenario game keeps titles, countries, colours, neutrals, kept names and the turn limit");
            Check(Relations.Feeling(again.Players[1], again.Players[0]) == 10 && again.Players[0].Drift.TryGetValue(2, out FeelingDrift kept) && kept == new FeelingDrift(-1, 4)
                  && again.Players[1].Structures[0].GetName() == "Redhold" && loaded.Settings.ScenarioPath == "x.scene" && loaded.Settings.ScenarioPower == "Blue",
                  "and its feelings, drift, city names and where it came from");
            Check(NewsDesk.Name(again, 1) == "Queen Ada Stone", "ENN still calls her Queen after loading");

            // ── Every error names its line and says how to fix it ──
            ErrorAt(SampleWith(10, "  ,,h,,,~~~~,,^,,"), 10, "is 15 squares wide", "a short map row");
            ErrorAt(SampleWith(17, "  # a row taken out"), 7, "has 9 rows", "a row missing: the error is at the map line");
            ErrorAt(SampleWith(9, "  ,,,,,,~~x~,,,,,,"), 9, "'x' at column 8 of map row 1 is not in the legend", "an unknown terrain letter");
            ErrorAt(SampleWith(37, "  city Bluetown 8,1 capital"), 37, "which is sea", "a city in the sea");
            ErrorAt(SampleWith(37, "  city Bluetown 40,1 capital"), 37, "off the map", "a city off the map");
            ErrorAt(SampleWith(37, "  city Bluetown 1,1 capital"), 37, "same square", "two holdings on one square");
            ErrorAt(SampleWith(47, "  Red Kingdom -> Bleu 10"), 47, "\"Bleu\" is not a power or neutral country", "an unknown power in the feelings");
            ErrorAt(SampleWith(30, "  units at 3,4: 2 tanc"), 30, "\"tanc\" is not a unit", "an unknown unit type");
            ErrorAt(SampleWith(30, "  units in Bluetown: 2 tank"), 30, "Bluetown belongs to Blue", "units in another power's city");
            ErrorAt(SampleWith(30, "  units at Redcastle: 2 tank"), 30, "has no city or base called \"Redcastle\"", "units at a city the power does not have");
            string nine = SampleScene + "\n" + string.Join("\n", Enumerable.Range(0, 6).Select(i => $"power Extra {i}\n  city Extra Town {i} {4 + i},8"));
            ErrorAt(nine, 61, "at most 8 powers", "a ninth power, at its own line");
            ErrorAt(SampleWith(25, "  upgrades: Roads, Militery I"), 25, "\"Militery I\" is not an upgrade", "an unknown upgrade");
            ErrorAt(SampleWith(25, "  upgrades: Roads, Industry"), 25, "is bought for one city or base", "a city's upgrade on the power's line");
            ErrorAt(SampleWith(25, "  upgrades: Military II"), 25, "needs Military I first", "an upgrade without the one it needs");
            ErrorAt(SampleWith(47, "  Red Kingdom -> Blue 120"), 47, "goes from 0 to 100", "a feeling over 100");
            ErrorAt(SampleWith(47, "  Red Kingdom -> Blue -5"), 47, "goes from 0 to 100", "a feeling below 0");
            ErrorAt(SampleWith(27, "  base Redport 3,2 shipyard"), 27, "does not touch the sea", "a shipyard away from the coast");
            ErrorAt(SampleWith(33, "  units at 7,3: army"), 33, "cannot stand at 7,3", "an army at sea");
            ErrorAt(SampleWith(38, "  units at 12,2: tank"), 38, "cannot cross mountains", "a tank on a mountain");
            ErrorAt(SampleWith(31, "  units at Redport: 2 destroyer"), 31, "cannot stand on Redport's square", "ships at a base's land square");
            ErrorAt(SampleWith(32, "  units at 3,3: fighter"), 32, "Aircraft start in an airport", "an aircraft on open ground");
            ErrorAt(SampleWith(32, "  units in Redhold: 11 army"), 32, "barracks hold 10", "more armies than a barracks holds");
            ErrorAt(SampleWith(31, "  units in Redhold: destroyer"), 31, "Ships are kept only in a base with a shipyard", "a ship kept in a city");
            ErrorAt(SampleWith(35, "  colour: yellow"), 35, "both yellow", "two powers of one colour");
            ErrorAt(SampleWith(35, "  colour: grey-blue"), 35, "is not one of the game's colours", "a colour the game does not have");
            ErrorAt(SampleWith(37, "  # Bluetown taken out"), 34, "has no city or base", "a fixed power with nothing");
            ErrorAt(SampleWith(42, "  city Capetown 5,8"), 42, "starts at random", "a random power with a fixed city");
            ErrorAt(SampleWith(43, "  units in Capetown: orbiting satellite"), 43, "Orbiting Satellite cannot be placed by a scenario", "a space piece");
            ErrorAt(SampleWith(23, "  ai: Sneaky"), 23, "is not a way the computer plays", "an unknown playstyle");
            ErrorAt(SampleWith(29, "units at Redhold: 4 army"), 29, "not something a scenario file understands at the left margin", "a power's line that lost its indentation");
            ErrorAt(SampleWith(41, "  start: random region 3,7 40,9"), 41, "region runs off the map", "a region off the map");
            ErrorAt(SampleWith(48, "  Blue <-> Green Cape 70 drift 0/4"), 48, "does not move anything", "a drift of nothing");
            ErrorAt(SampleWith(49, "  Red Kingdom -> Blue 30"), 49, "already set on line 47", "a pair given twice");
            ErrorAt(SampleWith(2, "# no name"), 1, "no \"scenario:\" line", "a file with no name");
            string alone = "scenario: Alone\nmap:\n" + string.Concat(Enumerable.Repeat("  ,,,,,,,,,,\n", 10)) + "power Solo\n  city Solo 1,1\n";
            ErrorAt(alone, 13, "at least 2 powers", "a single power");
            // Typos of too many digits reach the range checks, with their lines, instead of stopping the file from loading
            ErrorAt(SampleWith(37, "  city Bluetown 99999999999,1 capital"), 37, "off the map", "a coordinate too long for any number");
            ErrorAt(SampleWith(47, "  Red Kingdom -> Blue 99999999999"), 47, "goes from 0 to 100", "a feeling too long for any number");
            ErrorAt(SampleWith(30, "  units at 3,4: 99999999999 tank"), 30, "give 1 to 99 of each", "a unit count too long for any number");
            ErrorAt(SampleWith(24, "  stores: gold 99999999999, steel 30, oil 15"), 24, $"at most {ScenarioFile.MaxStore}", "a store too large to keep");
            var huge = ScenarioFile.Parse(SampleWith(4, "size: 100000 x 100000")).Errors;
            Check(huge.Count == 1 && huge[0].Line == 4 && huge[0].Message.Contains($"from {ScenarioFile.MinSize} to {ScenarioFile.MaxSize}"),
                  $"a size out of range is one error on its own line, not one for every row: {string.Join(" | ", huge)}");
            string garbled = Path.Combine(outputFolder, "garbled.scene");
            File.WriteAllText(garbled, SampleWith(4, "size: 99999999999999999999999 x 5"));
            var (_, garbledErrors) = ScenarioFile.Load(garbled);
            Check(garbledErrors.Count == 1 && garbledErrors[0].Line == 4, $"and a size too long for any number is the same: {string.Join(" | ", garbledErrors)}");
            // What only a build can find: no room left within reach of the square
            ErrorAt(SampleWith(33, "  units at 7,3: 99 destroyer, 99 battleship"), 33, "There is no room for every Battleship near 7,3", "more ships than the sea around a square holds, found by building");
            var several = ScenarioFile.Parse(SampleWith(30, "  units at 3,4: 2 tanc").Replace("Red Kingdom -> Blue 10", "Red Kingdom -> Blue 500").Replace("colour: cyan", "colour: mauve")).Errors;
            Check(several.Count == 3 && several.Select(e => e.Line).SequenceEqual(new[] { 30, 35, 47 }),
                  $"all the errors in a file at once, in line order: {string.Join(" | ", several)}");
            Check(ScenarioFile.Parse("\uFEFF" + SampleScene.Replace("\n", "\r\n").Replace("  ", "\t")).Errors.Count == 0,
                  "a file saved with a byte-order mark, Windows line ends and tabs for indentation reads the same");

            // ── The shipped example ──
            string example = Path.Combine(ScenarioFile.Folder, "Example.scene");
            var (exampleScenario, exampleErrors) = ScenarioFile.Load(example);
            Check(File.Exists(example) && exampleScenario != null && exampleErrors.Count == 0,
                  "Scenarios\\Example.scene is beside the game and reads with no errors" + (exampleErrors.Count > 0 ? ": " + string.Join(" | ", exampleErrors) : ""));
            if (exampleScenario != null)
            {
                bool all = exampleScenario.Powers.All(p =>
                {
                    Game built = ScenarioBuilder.Build(exampleScenario, new GameSettings { ScenarioPower = p.Name, Seed = 11 });
                    return built.Players[0].Country == p.Name && built.Players.Where(q => !q.IsNeutral).All(q => q.Structures.Any(s => s is City));
                });
                Check(all && exampleScenario.Powers.Count == 3 && exampleScenario.Neutrals.Count == 2 && exampleScenario.Powers.Any(p => p.RandomStart),
                      "and builds as each of its 3 powers, every one with a city, beside its 2 neutral countries");
            }

            // ── The start form ──
            var form = new StartGameForm(new StartChoices(), rememberTo: null!);
            form.LoadScenario(example, "Borsk Union");
            Check(form.ScenarioErrors.Count == 0 && form.ChosenPower == "Borsk Union" && form.PowerList.Items.Count == 3 && !form.MapTypeCombo.IsEnabled
                  && !form.OpponentsCombo.IsEnabled && form.DifficultyCombo.IsEnabled && form.TileSizeCombo.IsEnabled && form.ArtStyleCombo.IsEnabled && form.SeedTextBox.IsEnabled,
                  "the start form lists the example's 3 powers to play as, greys out the map, size and opponents, and keeps difficulty, zoom, art style and, for its random start, the seed");
            StartChoices remembered = form.CurrentChoices();
            Check(remembered.Scenario == example && remembered.ScenarioPower == "Borsk Union"
                  && StartChoices.FromJson(remembered.ToJson()).Scenario == example && StartChoices.FromJson(remembered.ToJson()).ScenarioPower == "Borsk Union",
                  "it remembers the scenario and the power for next time");
            string broken = Path.Combine(outputFolder, "broken.scene");
            File.WriteAllText(broken, SampleWith(30, "  units at 3,4: 2 tanc"));
            form.LoadScenario(broken, null);
            Check(form.ScenarioErrors.Count == 1 && form.ScenarioErrorList.Items.Count == 1 && !form.StartButton.IsEnabled,
                  "a file with errors shows them, each with its line, and cannot be started");
            form.ClearScenario();
            Check(form.MapTypeCombo.IsEnabled && form.StartButton.IsEnabled && form.CurrentChoices().Scenario == null, "back to a random map, the form's own choices return");
            form.Close();

            // ── The window builds a scenario game ──
            var settings = new GameSettings { ScenarioPath = example, ScenarioPower = "Kestrel League", InitialTileSize = 16, Seed = 21 };
            Game windowGame = Generated(settings);
            Check(windowGame.Players[0].Country == "Kestrel League" && windowGame.Map.Width == 44 && windowGame.Map.Height == 26 && settings.CommanderName == "Ilsa Marrow",
                  "MainWindow builds the game from the scenario: the human leads the power chosen, on the file's map");
        }

        // ───────────────────────── the WWII Europe scenario (the plan's Part 4) ─────────────────────────

        // Places are looked up by name, never by square: the file may be corrected, but Britain must stay an island and
        // Paris, Berlin and Moscow must stay joined, or the war cannot be fought. Land and sea are asked of the game's own
        // rules (ComputeLandmasses, Map.FindPath), which step diagonally, not of the picture.
        private static void WwiiEurope()
        {
            string path = Path.Combine(ScenarioFile.Folder, ScenarioFile.WwiiEurope);
            var (scenario, errors) = ScenarioFile.Load(path);
            Check(scenario != null && errors.Count == 0, $"{ScenarioFile.WwiiEurope} is beside the game and reads with no errors" + (errors.Count > 0 ? ": " + string.Join(" | ", errors) : ""));
            if (scenario == null) return;

            // ── The powers ──
            var expected = new (string Power, string Leader, string Title, AIPlaystyle Style, string Capital)[]
            {
                ("Germany", "Adolf Hitler", "Führer", AIPlaystyle.Aggressive, "Berlin"),
                ("Italy", "Benito Mussolini", "Duce", AIPlaystyle.Naval, "Rome"),
                ("United Kingdom", "Neville Chamberlain", "Prime Minister", AIPlaystyle.Naval, "London"),
                ("France", "Édouard Daladier", "Premier", AIPlaystyle.Defensive, "Paris"),
                ("USSR", "Joseph Stalin", "General Secretary", AIPlaystyle.Buildup, "Moscow"),
                ("Poland", "Ignacy Mościcki", "President", AIPlaystyle.Defensive, "Warsaw"),
            };
            Check(scenario.Width == 120 && scenario.Height == 80 && scenario.Powers.Select(p => p.Name).SequenceEqual(expected.Select(e => e.Power)),
                  $"it is 120 x 80, with six powers: {string.Join(", ", scenario.Powers.Select(p => p.Name))}");
            string firstMap = "";
            foreach (var (power, leader, title, style, capital) in expected)
            {
                Game built = ScenarioBuilder.Build(scenario, new GameSettings { ScenarioPower = power, Seed = 5 });
                Player you = built.Players[0];
                string map = string.Join("|", built.Players.SelectMany(p => p.Units).Where(u => u.Position.X >= 0)
                    .Select(u => $"{u.Position.X},{u.Position.Y}{u.GetType().Name}").OrderBy(s => s, StringComparer.Ordinal));
                if (firstMap.Length == 0) firstMap = map;
                Check(you.Country == power && !you.IsAI && you.Name == leader && you.Title == title && you.Personality.Playstyle == style
                      && you.Structures[0] is City && you.Structures[0].GetName() == capital && NewsDesk.Name(built, 0) == $"{title} {leader}"
                      && you.Units.Count >= 20 && map == firstMap && built.Players.Count(p => !p.IsNeutral) == 6,
                      $"it builds with the human as {power}: {title} {leader}, {style}, in {capital}, and the armies stand where they always do");
            }

            Game game = ScenarioBuilder.Build(scenario, new GameSettings { ScenarioPower = "Germany", Seed = 5 });
            Player Of(string country) => game.Players.First(p => p.Country == country || p.IsNeutral && p.Name == country);
            Structure Place(string name) => game.Players.SelectMany(p => p.Structures).First(s => s is not Mine && s.GetName() == name);

            // ── Units stand where the file puts them, and every mine and army can be kept ──
            var strays = new List<string>();
            foreach (ScenarioPower power in scenario.Powers)
                foreach (ScenarioUnits line in power.Units.Where(u => !u.Inside))
                {
                    TilePosition at = line.At ?? Place(line.Holding!).Position;
                    string wanted = string.Join(",", line.Units.SelectMany(u => Enumerable.Repeat(u.Type.Name, u.Count)).OrderBy(n => n, StringComparer.Ordinal));
                    string there = string.Join(",", game.Map.GetTile(at).Units.Where(u => u.OwnerId == Of(power.Name).PlayerId).Select(u => u.GetType().Name).OrderBy(n => n, StringComparer.Ordinal));
                    if (wanted != there) strays.Add($"line {line.Line}: {wanted} but {there} at {at.X},{at.Y}");
                }
            Check(strays.Count == 0, "every \"units at\" line's units stand on the square it names: none spilled over a strait or a border" + (strays.Count > 0 ? ": " + string.Join("; ", strays) : ""));
            var broke = game.Players.Where(p => !p.IsNeutral).Where(p => p.GetResourceIncome(game.Map)[ResourceType.Gold] < Upkeep.Assess(p).Gold
                                                                        || p.Structures.OfType<Mine>().Any(m => !m.IsConnected)).Select(p => p.Country).ToList();
            Check(broke.Count == 0, "every power earns the gold its army costs, and every mine is connected" + (broke.Count > 0 ? ", except: " + string.Join(", ", broke) : ""));

            // ── The neutral countries ──
            string[] capitals = { "Spain:Madrid", "Portugal:Lisbon", "Ireland:Dublin", "Switzerland:Bern", "Sweden:Stockholm", "Norway:Oslo", "Denmark:Copenhagen",
                                  "Low Countries:Amsterdam", "Low Countries:Brussels", "Finland:Helsinki", "Baltic States:Tallinn", "Baltic States:Riga", "Baltic States:Kaunas",
                                  "Romania:Bucharest", "Hungary:Budapest", "Yugoslavia:Belgrade", "Greece:Athens", "Bulgaria:Sofia", "Turkey:Ankara" };
            var neutrals = game.Players.Where(p => p.IsNeutral).ToList();
            var found = neutrals.SelectMany(n => n.Structures.Select(s => $"{n.Name}:{s.GetName()}")).ToList();
            Check(neutrals.Count == 16 && found.OrderBy(s => s).SequenceEqual(capitals.OrderBy(s => s)) && neutrals.All(n => n.Units.Count > 0)
                  && neutrals.All(n => n.Structures.All(s => game.Map.GetTile(s.Position).Units.Any(u => u is Army))),
                  $"the sixteen neutral countries hold their capitals, each with a garrison: {string.Join(", ", neutrals.Select(n => n.Name))}");
            Check(Place("Tirana").OwnerId == Of("Italy").PlayerId, "Albania is Italian");

            // ── Feelings ──
            int Feels(string a, string b) => Relations.Feeling(Of(a), Of(b));
            Check(Feels("Germany", "Poland") == 5 && Feels("Poland", "Germany") == 5 && Feels("United Kingdom", "Germany") == 20 && Feels("France", "Germany") == 20
                  && Feels("Germany", "United Kingdom") == 25 && Feels("Germany", "France") == 25 && Feels("USSR", "Poland") == 25, "who is at war in September 1939");
            Check(new[] { ("United Kingdom", "France"), ("France", "Poland"), ("United Kingdom", "Poland"), ("Germany", "Italy"), ("Germany", "USSR") }
                      .All(p => Relations.Allied(Of(p.Item1), Of(p.Item2)))
                  && !Relations.Allied(Of("USSR"), Of("United Kingdom"))
                  && Feels("United Kingdom", "France") == 90 && Feels("Germany", "Italy") == 80 && Feels("Germany", "USSR") == 55 && Feels("USSR", "Germany") == 55,
                  "who is on whose side: Britain, France and Poland; Germany and Italy; Germany and the USSR, for now");
            // Exactly 50, both ways: a point lower on either side is war from the first round, which is how it shipped at 45
            Check(new[] { "United Kingdom", "France", "Poland" }.All(p => Feels("Italy", p) == 50 && Feels(p, "Italy") == 50),
                  "Italy waits: it is at war with none of the three countries Germany is fighting, nor they with it");
            var targets = game.Players.Where(p => !p.IsNeutral).SelectMany(p => neutrals.Where(n => !Relations.IsFriendly(p, n)).Select(n => $"{p.Country}>{n.Name}")).OrderBy(s => s, StringComparer.Ordinal).ToList();
            Check(string.Join(" ", targets) == "Germany>Denmark Germany>Low Countries Germany>Norway Germany>Yugoslavia Italy>Greece USSR>Baltic States USSR>Finland"
                  && Feels("Germany", "Switzerland") == 60 && Feels("Germany", "Sweden") == 60, $"which neutrals a computer power may attack unasked, and no others: {string.Join(", ", targets)}");

            // The pact wears out by itself, in time, and stays broken. While both hate Poland the common enemy pulls the other
            // way (Relations.RoundPassed), which at a slow drift kept the pact alive for a whole 200-round game.
            (int Broke, int Stories, string Teller) Pact(bool poland)
            {
                Game g = ScenarioBuilder.Build(scenario, new GameSettings { ScenarioPower = "Germany", Seed = 5 });
                Player germany = g.Players.First(p => p.Country == "Germany"), ussr = g.Players.First(p => p.Country == "USSR");
                if (!poland) g.Players.First(p => p.Country == "Poland").HasBeenEliminated = true;
                int broke = 0, stories = 0;
                string teller = "";
                for (int round = 1; round <= 100; round++)
                {
                    g.TurnNumber = round;
                    g.News.Clear();
                    Relations.RoundPassed(g);
                    if (broke == 0 && !Relations.Allied(germany, ussr)) broke = round;
                    foreach (NewsEvent e in g.News.Where(e => e.Kind is NewsKind.Betrayal or NewsKind.WarDeclared or NewsKind.PactSigned
                                                         && (e.ActorId, e.SubjectId) is var pair && (pair == (germany.PlayerId, ussr.PlayerId) || pair == (ussr.PlayerId, germany.PlayerId))))
                    {
                        stories++;
                        teller += $"{e.Kind} by {g.Players[e.ActorId].Country} ";
                    }
                }
                return (broke, stories, teller.Trim());
            }
            var withPoland = Pact(poland: true);
            var without = Pact(poland: false);
            Check(withPoland.Broke is >= 24 and <= 50 && without.Broke is >= 10 && without.Broke < withPoland.Broke,
                  $"left alone, the German-Soviet pact breaks in round {withPoland.Broke} while Poland fights on, and in round {without.Broke} without it");
            Check(withPoland.Stories == 1 && withPoland.Teller == "Betrayal by Germany" && without.Teller == "Betrayal by Germany",
                  $"it is Germany that breaks it, once: it does not mend and break again ({withPoland.Teller})");

            // ── The land ──
            int[,] masses = game.ComputeLandmasses();
            int Mass(string place) => masses[Place(place).Position.X, Place(place).Position.Y];
            string[] continent = { "Paris", "Berlin", "Warsaw", "Moscow", "Madrid", "Gibraltar", "Rome", "Athens", "Ankara", "Stockholm", "Oslo", "Helsinki", "Copenhagen", "Tirana" };
            Check(continent.All(c => Mass(c) == Mass("Berlin")), "the continent is one land: " + string.Join(", ", continent));
            string[] apart = { "Berlin", "London", "Dublin", "Scapa Flow", "Palermo", "Cagliari", "Malta", "Algiers" };
            Check(apart.Select(Mass).Distinct().Count() == apart.Length && Mass("London") == Mass("Glasgow") && Mass("Belfast") == Mass("Dublin") && Mass("Algiers") == Mass("Tunis"),
                  "Britain, Ireland, Orkney, Sicily, Sardinia, Malta and North Africa are each across the water from it and from each other");
            int Drive(string from, string to) => game.Map.FindPath(Place(from).Position, Place(to).Position, new Tank()).Count;
            Check(Drive("Paris", "Berlin") > 0 && Drive("Berlin", "Moscow") > 0 && Drive("Berlin", "Rome") > 0 && Drive("Paris", "Madrid") > 0 && Drive("Berlin", "Athens") > 0,
                  "tanks can drive from Paris to Berlin and Moscow, and through the Alps, the Pyrenees and the Balkans: every range has a pass");
            // About 20 squares across the Bosporus, were it land; the way on foot is round the Black Sea
            Check(Drive("Sofia", "Ankara") > 45, $"the Turkish straits cannot be walked across: Sofia to Ankara is {Drive("Sofia", "Ankara")} squares, by the Caucasus");

            // ── The sea ──
            TilePosition? Berth(string port) => game.Map.GetNeighbors(Place(port).Position).Where(t => t.Terrain is TerrainType.Ocean or TerrainType.CoastalWater)
                .Select(t => (TilePosition?)t.Position).FirstOrDefault(p => game.Map.FindPath(new TilePosition(0, 40), p!.Value, new Destroyer()).Count > 0);
            string[] ports = { "Kiel", "Wilhelmshaven", "Scapa Flow", "Portsmouth", "Gibraltar", "Malta", "Brest", "Toulon", "Taranto", "La Spezia", "Kronstadt", "Sevastopol", "Gdynia" };
            var landlocked = ports.Where(p => !(Place(p) is Base { HasShipyard: true }) || Berth(p) == null).ToList();
            Check(landlocked.Count == 0 && game.Players.SelectMany(p => p.Structures).OfType<Base>().Count(b => b.HasShipyard) == ports.Length,
                  "every naval base has a shipyard on water open to the Atlantic, so the Danish straits, Gibraltar and the Dardanelles can be sailed" + (landlocked.Count > 0 ? ", except: " + string.Join(", ", landlocked) : ""));

            // ── The windows it is played from: six powers and long titles were the first to outgrow them ──
            static IEnumerable<T> Within<T>(System.Windows.DependencyObject root) where T : System.Windows.DependencyObject
            {
                for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
                {
                    var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                    if (child is T match) yield return match;
                    foreach (T deeper in Within<T>(child)) yield return deeper;
                }
            }
            static void LayOut(System.Windows.Window window)
            {
                var content = (System.Windows.FrameworkElement)window.Content;
                // The Diplomacy window has no height of its own: it is as tall as its cards
                content.Measure(new System.Windows.Size(window.Width - 16, double.IsNaN(window.Height) ? double.PositiveInfinity : window.Height - 39));
                var size = new System.Windows.Size(window.Width - 16, double.IsNaN(window.Height) ? content.DesiredSize.Height : window.Height - 39);
                content.Arrange(new System.Windows.Rect(size));
                content.UpdateLayout();
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);   // ScrollIntoView waits for the dispatcher
                content.UpdateLayout();
            }
            var form = new StartGameForm(new StartChoices { Scenario = path, ScenarioPower = "Poland" }, rememberTo: null!);
            LayOut(form);
            var row = (System.Windows.FrameworkElement)form.PowerList.SelectedItem;
            double top = row.TranslatePoint(new System.Windows.Point(0, 0), form.PowerList).Y;
            Check(form.ChosenPower == "Poland" && top >= 0 && top + row.ActualHeight <= form.PowerList.ActualHeight + 1,
                  $"the start form's list is scrolled to the power chosen last time, though Poland is the sixth (row at {top:0} of {form.PowerList.ActualHeight:0})");
            form.Close();

            foreach (Player other in game.Players.Skip(1)) game.Players[0].RecordContact(other.PlayerId);
            var diplomacy = new DiplomacyWindow(game, game.Players[0]);
            LayOut(diplomacy);
            var heading = Within<System.Windows.Controls.TextBlock>((System.Windows.DependencyObject)diplomacy.Content).FirstOrDefault(t => t.Text.Contains("Neville Chamberlain") && t.FontWeight == System.Windows.FontWeights.Bold);
            var card = heading == null ? null : (System.Windows.FrameworkElement)System.Windows.Media.VisualTreeHelper.GetParent(System.Windows.Media.VisualTreeHelper.GetParent(heading));
            double right = heading?.TranslatePoint(new System.Windows.Point(heading.ActualWidth, 0), card).X ?? 0;
            Check(heading != null && right <= card!.ActualWidth + 0.5, $"the Diplomacy window shows \"{heading?.Text}\" whole, inside its card ({right:0} of {card?.ActualWidth:0} across)");
            diplomacy.Close();

            // ── Letters outside plain ASCII, through a save ──
            Player poland = ScenarioBuilder.Build(scenario, new GameSettings { ScenarioPower = "Poland", Seed = 5 }).Players[0];
            var saved = SaveGame.FromJson(SaveGame.ToJson(game, new GameSettings { ScenarioPath = path, ScenarioPower = "Germany" }, new List<GameMessage>(), 32));
            Player back = saved.Game.Players.First(p => p.Country == "Poland");
            Check(back.Name == "Ignacy Mościcki" && saved.Game.Players[0].Title == "Führer" && back.Structures.Select(s => s.GetName()).SequenceEqual(poland.Structures.Select(s => s.GetName()))
                  && new[] { "Kraków", "Łódź", "Poznań", "Lwów" }.All(c => back.Structures.Any(s => s.GetName() == c)), "accented names of leaders, titles and cities survive the file and a save");
        }

        private static void SaveRoundTrip()
        {
            var settings = new GameSettings
            {
                CommanderName = "Tester", MapType = MapType.Continents, MapSize = 50, NumberOfOpponents = 2,
                InitialTileSize = 16, Seed = 2026, Difficulty = Difficulty.Hard, StartingGold = 40
            };
            // The AI builds, moves and queues things for 40 rounds: a real game in progress.
            // The human seat is idle through them, and fights are not seeded, so now and then
            // the human's city is taken before the 40 are up. This test is about saving, not
            // about that; it needs the city, so it plays the opening again until it has one.
            Game game = Generated(settings);
            PlayRounds(game, 40);
            for (int again = 0; again < 12 && !game.Players[0].Structures.OfType<City>().Any(); again++)
            {
                game = Generated(settings);
                PlayRounds(game, 40);
            }

            // Then one of everything the AI may not have got round to, on the human's side
            var land = new List<TilePosition>();
            var sea = new List<TilePosition>();
            for (int y = 0; y < game.Map.Height; y++)
                for (int x = 0; x < game.Map.Width; x++)
                {
                    Tile tile = game.Map.GetTile(new TilePosition(x, y));
                    if (tile.Structure != null || tile.Units.Count > 0) continue;
                    if (tile.Terrain == TerrainType.Plains) land.Add(tile.Position);
                    if (tile.Terrain == TerrainType.Ocean) sea.Add(tile.Position);
                }
            Player human = game.Players[0];
            City home = human.Structures.OfType<City>().First();

            T Stored<T>(T unit) where T : Unit   // owned, but on no tile
            {
                unit.UnitId = game.NextUnitId();
                unit.OwnerId = 0;
                human.Units.Add(unit);
                return unit;
            }

            var ship = Place(game, new Transport(), 0, sea[0].X, sea[0].Y);
            var passenger = Stored(new Army { IsVeteran = true });
            passenger.CarriedBy = ship; passenger.Position = ship.Position; ship.LoadedUnits.Add(passenger);

            var carrier = Place(game, new Carrier(), 0, sea[1].X, sea[1].Y);
            var aboard = Stored(new Fighter());
            aboard.CarriedBy = carrier; aboard.Position = carrier.Position; carrier.DockedAircraft.Add(aboard);

            var inRepair = Stored(new Fighter()); inRepair.Position = home.Position; inRepair.Life = 1;
            home.Airport.Add(inRepair);
            home.UnitsBeingRepaired[inRepair] = 2;
            home.ProductionQueue.Clear();
            home.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Tank), "Tank"));
            home.ProductionQueue.Enqueue(new MainWindow.SatelliteProductionOrder(typeof(OrbitingSatellite), "Polar Satellite", OrbitType.Polar));
            home.CurrentProductionProgress = 7.5;

            var tank = Place(game, new Tank(), 0, land[0].X, land[0].Y);
            tank.Designation = "The Fighting Parrots";   // a promoted unit's name (B3), saved by reflection
            var escort = Place(game, new Army(), 0, land[0].X, land[0].Y);   // two on one tile: stacking order
            tank.CurrentOrders = new Orders { Type = OrderType.Patrol, TargetPosition = land[3], TargetUnit = escort };
            tank.CurrentOrders.PatrolWaypoints.Add(land[1]);
            tank.CurrentOrders.PatrolWaypoints.Add(land[2]);

            var sapper = Place(game, new Sapper(), 0, land[4].X, land[4].Y);
            sapper.IsBuildingBridge = true; sapper.BuildProgress = 2; sapper.BuildTarget = land[5];
            var sub = Place(game, new Submarine(), 0, sea[2].X, sea[2].Y);
            sub.IsSubmerged = true;
            var spy = Place(game, new Spy(), 0, land[6].X, land[6].Y);
            spy.IsRevealed = true;

            var bomber = Place(game, new Bomber(), 0, land[7].X, land[7].Y);
            var tanker = Place(game, new Tanker(), 0, land[8].X, land[8].Y);
            var order = new AutomaticOrder(bomber, land[9], AutomaticOrderType.BombingRun) { PathIndex = 1, HasTanker = true, TankerUnit = tanker, HydrogenBomb = true };
            order.CurrentPath.AddRange(new[] { land[7], land[8], land[9] });
            order.Escorts.Add(tanker);
            game.AutomaticOrdersQueue.Enqueue(order);

            // An orbital station with a shuttle docked and two troops aboard: the "docked" and "cargo" links
            var station = Place(game, new OrbitalStation { Orbit = OrbitType.Vertical }, 0, land[13].X, land[13].Y);
            var shuttle = Stored(new Shuttle());
            shuttle.CarriedBy = station; shuttle.Position = new TilePosition(-1, -1); station.Docked.Add(shuttle);
            foreach (LandUnit rider in new LandUnit[] { Stored(new Army()), Stored(new Tank()) })
            {
                rider.CarriedBy = shuttle; rider.Position = new TilePosition(-1, -1); shuttle.Cargo.Add(rider);
            }

            var inTransit = Stored(new Army());
            human.RehomeTransitOrders.Add(new RehomeTransitOrder(new List<Unit> { inTransit }, home, home, 3) { TurnsRemaining = 2 });

            // A base with a ship in its yard, and a mine with a supply line back to the city
            var fort = (Base)game.CreateStructure(typeof(Base), land[10], 0);
            human.Structures.Add(fort);
            game.Map.GetTile(land[10]).Structure = fort;
            game.Map.GetTile(land[10]).OwnerId = 0;
            var docked = Stored(new Destroyer()); docked.Position = fort.Position;
            fort.Shipyard.Add(docked);
            fort.MotorPool.Add(Stored(new Tank { Position = fort.Position }));
            fort.ProductionQueue.Enqueue(new UnitProductionOrder(typeof(Destroyer), "Destroyer"));

            // The nuclear pieces: a missile in the motor pool, a city's Missile Defence, a missile defence satellite
            // still waiting for its station, and the count of missiles fired that the AI reads
            fort.MotorPool.Add(Stored(new ICBM { Position = new TilePosition(-1, -1) }));
            home.HasMissileDefence = true;
            Stored(new MissileDefenceSatellite { Position = new TilePosition(-1, -1) });
            human.ICBMsFired = 2;

            var mine = new Mine(ResourceType.Steel) { StructureId = game.IdCounters.NextStructure, OwnerId = 0, Position = land[11], IsConnected = true };
            game.IdCounters = (game.IdCounters.NextUnit, game.IdCounters.NextStructure + 1);
            mine.SupplyPath = new List<TilePosition> { land[11], land[12], home.Position };
            human.Structures.Add(mine);
            game.Map.GetTile(land[11]).Structure = mine;

            Tile bridge = game.Map.GetTile(sea[3]);
            bridge.HasBridge = true; bridge.BridgeName = "Test Bridge";

            human.LostStructures.Add(game.Players[1].Structures[0]);
            human.DeployedOrbitTypes.Add(OrbitType.Polar);
            human.UnitsLostToPlayer[1] = 3;
            // Feelings (Relations): seeded by the map's seed when the game was made; a scenario's drift is set by hand
            human.Feelings[2] = 63;
            human.Drift[1] = new FeelingDrift(-1, 4);
            human.ResourceAccumulators[ResourceType.Steel] = 0.75;
            human.HasMarket = true;
            human.MarketCeiling[ResourceType.Steel] = 40;
            human.MarketCeiling[ResourceType.Uranium] = 3;
            game.MarketPool[ResourceType.Oil] = 77;
            // ENN's saved memory (B2): a load must not bring a milestone, a first contact or a war report round again
            human.BattleLosses = 49; human.BattleKills = 12;
            human.RecordContact(1); game.Players[1].RecordContact(0);
            game.LastWarReportTurn = 10; game.WarReportStandings = "0:2:1;1:1:0";
            foreach (Player player in game.Players) player.UpdateVision(game.Map);

            var log = new MessageLog();
            log.AddMessage("=== Turn 12 begins ===", MessageType.Success);
            log.AddMessage("\U0001F4CD Waypoint set → (41,18).", MessageType.Info);

            // ── save, load, compare ──
            string before = GraphDump.Of(game);
            string json = SaveGame.ToJson(game, settings, log.Items, 24);
            string path = Path.Combine(outputFolder, "roundtrip.empire.json");
            File.WriteAllText(path, json);
            SaveGame.Loaded loaded = SaveGame.Load(path);
            string after = GraphDump.Of(loaded.Game);

            if (before != after)   // the report line is cut short; the whole of both goes beside it
            {
                File.WriteAllText(Path.Combine(outputFolder, "roundtrip_saved.txt"), before);
                File.WriteAllText(Path.Combine(outputFolder, "roundtrip_loaded.txt"), after);
            }

            int units = game.Players.Sum(p => p.Units.Count), structures = game.Players.Sum(p => p.Structures.Count);
            Check(units > 20 && structures >= 5, $"the game saved is a busy one ({units} units, {structures} structures, file {json.Length / 1024} KB)");
            Check(before == after, "every public property of every object reachable from the game is the same after loading" + FirstDifference(before, after));
            Check(loaded.Game.IdCounters == game.IdCounters, "unit and structure numbering carries on where it stopped");
            Check(loaded.Game.Players[0].Units.Count(u => u.Designation == "The Fighting Parrots") == 1, "a promoted unit's name comes back with it");
            Check(game.Players.All(p => p.Feelings.Count == game.Players.Count - 1)
                  && loaded.Game.Players.All(p => p.Feelings.SequenceEqual(game.Players[p.PlayerId].Feelings))
                  && loaded.Game.Players[0].Drift.Count == 1 && loaded.Game.Players[0].Drift[1] == new FeelingDrift(-1, 4),
                  "every power's feelings towards the others, and a scenario's drift, come back as they were");
            Check(SaveGame.ToJson(loaded.Game, loaded.Settings, loaded.Messages, loaded.TileSize) == json, "saving the loaded game gives the same file, character for character");

            Check(loaded.Settings.Seed == 2026 && loaded.Settings.CommanderName == "Tester" && loaded.Settings.Difficulty == Difficulty.Hard
                  && loaded.Settings.MapSize == 50 && loaded.TileSize == 24, "the settings, the seed and the zoom come back");
            Check(loaded.Messages.Count == 2 && loaded.Messages[0].IsDivider && loaded.Messages[1].IconKey == log.Items[1].IconKey
                  && loaded.Messages[1].Location.Equals(new TilePosition(41, 18)), "the message log comes back with its icons, dividers and places");

            // One object per unit, not a copy in each list that mentions it
            Game g = loaded.Game;
            bool shared = true;
            for (int y = 0; y < g.Map.Height; y++)
                for (int x = 0; x < g.Map.Width; x++)
                    foreach (Unit unit in g.Map.GetTile(new TilePosition(x, y)).Units)
                        shared &= g.Players[unit.OwnerId].Units.Any(u => ReferenceEquals(u, unit));
            Transport loadedShip = g.Players[0].Units.OfType<Transport>().First(t => t.LoadedUnits.Count > 0);
            shared &= ReferenceEquals(loadedShip.LoadedUnits[0].CarriedBy, loadedShip)
                      && g.Players[0].Units.Any(u => ReferenceEquals(u, loadedShip.LoadedUnits[0]));
            Check(shared, "a unit on the map, in its owner's list and aboard a ship is one object in all three");
            OrbitalStation loadedStation = g.Players[0].Units.OfType<OrbitalStation>().First(s => s.Docked.Count > 0);
            Shuttle loadedShuttle = loadedStation.Docked[0];
            Check(ReferenceEquals(loadedShuttle.CarriedBy, loadedStation) && loadedShuttle.Cargo.Count == 2
                  && loadedShuttle.Cargo.All(r => ReferenceEquals(r.CarriedBy, loadedShuttle) && g.Players[0].Units.Any(u => ReferenceEquals(u, r))),
                "a station's docked shuttle and the troops aboard it come back as the same objects, linked both ways");
            Check(g.Players[0].Structures.OfType<Base>().Any(b => b.MotorPool.OfType<ICBM>().Any(m => g.Players[0].Units.Any(u => ReferenceEquals(u, m))))
                  && g.Players[0].Structures.OfType<City>().First().HasMissileDefence && g.Players[0].ICBMsFired == 2
                  && g.Players[0].Units.OfType<MissileDefenceSatellite>().Any(s => s.Position.X < 0),
                "an ICBM in a motor pool, a city's Missile Defence, a missile defence satellite awaiting its station and the missiles fired come back");

            int newId = g.NextUnitId();
            Check(!g.Players.SelectMany(p => p.Units).Any(u => u.UnitId == newId), "a unit built after loading gets an id nothing else has");

            int turn = g.TurnNumber;
            PlayRounds(g, 3);
            Check(g.TurnNumber == turn + 3, "the loaded game plays on: three more rounds with the AI, no errors");

            bool refused = false;
            try { SaveGame.FromJson("{ \"format\": 99 }"); } catch (InvalidDataException) { refused = true; }
            Check(refused, "a file in a format this version does not know is refused with a message, not half-loaded");
        }

        private static string FirstDifference(string a, string b)
        {
            if (a == b) return "";
            string[] x = a.Split('\n'), y = b.Split('\n');
            for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
                if (x[i] != y[i])
                {
                    string Cut(string line) => line.Length > 300 ? line.Substring(0, 300) + "..." : line;
                    return $"\n        line {i}\n        saved:  {Cut(x[i])}\n        loaded: {Cut(y[i])}";
                }
            return $" (lengths differ: {x.Length} lines against {y.Length})";
        }

        /// <summary>
        /// Writes out every public property and field of every object reachable from a game,
        /// by reflection, knowing nothing about how a save file is laid out. Two games whose
        /// dumps match are the same as far as any code outside the classes can tell. Units,
        /// structures and players are written once each and referred to elsewhere by the
        /// order they were first met, so the dump also shows which object a link points at.
        /// </summary>
        private sealed class GraphDump
        {
            private readonly StringBuilder text = new StringBuilder();
            private readonly Dictionary<object, string> tokens = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
            private readonly Queue<object> pending = new Queue<object>();

            public static string Of(Game game)
            {
                var dump = new GraphDump();
                dump.text.Append("game ").AppendLine(dump.Members(game, 0));
                for (int y = 0; y < game.Map.Height; y++)
                    for (int x = 0; x < game.Map.Width; x++)
                        dump.text.Append("tile ").AppendLine(dump.Members(game.Map.GetTile(new TilePosition(x, y)), 0));
                while (dump.pending.Count > 0)
                {
                    object next = dump.pending.Dequeue();
                    dump.text.Append(dump.tokens[next]).Append(' ').AppendLine(dump.Members(next, 0));
                }
                return dump.text.ToString();
            }

            private string Token(object item)
            {
                if (!tokens.TryGetValue(item, out string token))
                {
                    tokens[item] = token = $"<{item.GetType().Name} {tokens.Count}>";
                    pending.Enqueue(item);
                }
                return token;
            }

            private string Members(object target, int depth)
            {
                if (depth > 6) return "{too deep}";
                var parts = new List<string>();
                Type type = target.GetType();
                foreach (var property in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                             .Where(p => p.CanRead && p.GetIndexParameters().Length == 0).OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    object value;
                    try { value = property.GetValue(target); }
                    catch (Exception ex) { parts.Add($"{property.Name}=!{(ex.InnerException ?? ex).GetType().Name}"); continue; }
                    parts.Add($"{property.Name}={Value(value, depth + 1)}");
                }
                foreach (var field in type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal))
                    parts.Add($"{field.Name}={Value(field.GetValue(target), depth + 1)}");
                return "{" + string.Join("; ", parts) + "}";
            }

            private string Value(object value, int depth)
            {
                switch (value)
                {
                    case null: return "null";
                    case string s: return "\"" + s + "\"";
                    case double d: return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                    case TilePosition p: return $"({p.X},{p.Y})";
                    case Type t: return t.Name;
                    case Delegate: return "delegate";
                    case Map: return "map";
                    case Unit or Structure or Player: return Token(value);
                    case System.Runtime.CompilerServices.ITuple tuple:
                        return "(" + string.Join(",", Enumerable.Range(0, tuple.Length).Select(i => Value(tuple[i], depth))) + ")";
                    case System.Collections.IDictionary dictionary:
                    {
                        var entries = new List<string>();
                        bool ordered = false;
                        foreach (System.Collections.DictionaryEntry entry in dictionary)
                        {
                            ordered |= entry.Key is Unit or Structure or Player;   // keep the order they were added in
                            entries.Add(Value(entry.Key, depth) + ":" + Value(entry.Value, depth));
                        }
                        if (!ordered) entries.Sort(StringComparer.Ordinal);
                        return "{" + string.Join(", ", entries) + "}";
                    }
                    case System.Collections.IEnumerable sequence:
                    {
                        var items = new List<string>();
                        foreach (object item in sequence) items.Add(Value(item, depth));
                        Type type = value.GetType();
                        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(HashSet<>)) items.Sort(StringComparer.Ordinal);
                        return "[" + string.Join(", ", items) + "]";
                    }
                }
                Type kind = value.GetType();
                if (kind.IsPrimitive || kind.IsEnum || value is IFormattable)
                    return Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
                return Members(value, depth);
            }
        }

        private static bool IsStored(Player player, Unit unit) =>
            player.Structures.OfType<City>().Any(c => c.Barracks.Contains(unit) || c.MotorPool.Contains(unit) || c.Airport.Contains(unit))
            || player.Structures.OfType<Base>().Any(b => b.Barracks.Contains(unit) || b.MotorPool.Contains(unit) || b.Airport.Contains(unit) || b.Shipyard.Contains(unit));
    }
}
