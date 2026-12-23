using System;
using System.Collections.Generic;
using System.Linq;

namespace EmpireGame
{
    /// <summary>
    /// Makes a Game from a Scenario (the plan's Part 3): the map from the file's rows, the powers with their leaders,
    /// titles, colours, stores and upgrades, their holdings and units, the neutral countries, and the feelings between
    /// them all. MainWindow.InitializeGame calls this instead of its random generator when GameSettings.ScenarioPath is
    /// set, and ScenarioFile.Check calls it once to find what only a build can (no room around a square for a line's
    /// units), which it reports by line like a parse error.
    ///
    /// The order matters, and is the advisor-reviewed one: terrain, coast and resources; the players (the human's power
    /// first, as player 0, then the others in file order; then the neutrals, after every power, as Game.AddNeutral
    /// requires); every fixed holding; the upgrades, before any unit, so that a unit gets Military I and II's extra life
    /// exactly once, when it is made (Game.ApplyMilitaryUpgrades), as one built in play does; the units; the random
    /// starts, last, so they keep off everything fixed; then roads, supply lines and feelings. Holdings, units and random
    /// starts go in file order, never player order: the same file and seed give the same map whichever power the human
    /// takes, and only the ids of the players differ.
    /// </summary>
    public static class ScenarioBuilder
    {
        public static Game Build(Scenario scenario, GameSettings settings)
        {
            ScenarioPower chosen = scenario.Power(settings.ScenarioPower) ?? scenario.Powers[0];
            var order = new List<ScenarioPower> { chosen };
            order.AddRange(scenario.Powers.Where(p => p != chosen));

            var game = new Game(scenario.Width, scenario.Height, order.Count, 0, 0, 0);
            for (int x = 0; x < scenario.Width; x++)
                for (int y = 0; y < scenario.Height; y++)
                    game.Map.GetTile(new TilePosition(x, y)).Terrain = scenario.Terrain[x, y];
            StartPlacement.MarkCoastalWater(game.Map);
            foreach (ScenarioResource resource in scenario.Resources)
                game.Map.GetTile(resource.At).Resource = resource.Type;

            // ── The players ──
            var players = new Dictionary<ScenarioPower, Player>();
            Dictionary<ScenarioPower, int> colours = scenario.Colours();
            for (int i = 0; i < order.Count; i++)
            {
                ScenarioPower power = order[i];
                Player player = game.Players[i];
                players[power] = player;
                player.Name = power.Leader ?? power.Name;
                player.Statistics.PlayerName = player.Name;
                player.Country = power.Name;
                player.Title = power.Title ?? "";   // no title line: ENN names the leader, or the country, alone
                player.Colour = colours[power];
                // The human's power keeps its personality too: the playthrough plays that seat by the computer's rules,
                // and should play it as the file says
                player.Personality = new AIPersonality(player.Name, power.Style);
                foreach (ResourceType resource in ResourceRegistry.Currencies)
                    player.SetResource(resource, power.Stores.TryGetValue(resource, out int amount) ? amount
                                                 : resource == ResourceType.Gold ? ScenarioFile.StandardGold : 0);
            }
            var neutrals = scenario.Neutrals.ToDictionary(n => n, n => game.AddNeutral(n.Name));

            // ── Fixed holdings, the capital first in its owner's list (the window opens on it, and Next City starts there) ──
            var holdings = new Dictionary<ScenarioHolding, Structure>();
            foreach (ScenarioPower power in scenario.Powers)
                foreach (ScenarioHolding holding in power.Holdings.OrderBy(h => h.Capital ? 0 : 1))
                    holdings[holding] = AddHolding(game, players[power], holding);
            foreach (ScenarioNeutral neutral in scenario.Neutrals)
                foreach (ScenarioHolding city in neutral.Cities)
                {
                    City place = game.AddNeutralCity(neutrals[neutral], city.At, city.Name);
                    foreach (var (type, count) in city.Garrison)
                        for (int n = 0; n < count; n++)
                            if (!game.Garrison(place, (Unit)Activator.CreateInstance(type)!))
                                throw new ScenarioException(city.Line, $"{city.Name} has no room for its whole garrison: {Game.MaxUnitsPerTile} units stand on its square and "
                                                                       + $"{City.MAX_BARRACKS_CAPACITY} foot units fit in its barracks. Give it fewer.");
                    holdings[city] = place;
                }

            // ── Upgrades, before any unit is made ──
            foreach (ScenarioPower power in scenario.Powers)
            {
                foreach (string key in CivicUpgrades.EmpireKeys.Where(power.Upgrades.Contains))   // in the order they are bought
                    CivicUpgrades.Grant(key, players[power], null);
                foreach (ScenarioHolding holding in power.Holdings)
                    foreach (string key in holding.Upgrades)
                        CivicUpgrades.Grant(key, players[power], holdings[holding]);
            }

            // ── Units ──
            foreach (ScenarioPower power in scenario.Powers.Where(p => !p.RandomStart))
                foreach (ScenarioUnits line in power.Units)
                    PlaceUnits(game, players[power], power, line, holdings, randomCapital: null);

            // ── Random starts: the random game's standard start, in the power's region, by the seed ──
            var rand = new Random(settings.Seed > 0 ? settings.Seed : 1);
            int spacing = StartPlacement.WantedSpacing(game.Map, order.Count);
            foreach (ScenarioPower power in scenario.Powers.Where(p => p.RandomStart))
            {
                Player player = players[power];
                var taken = game.Players.SelectMany(p => p.Structures).Select(s => s.Position).ToList();
                TilePosition? at = StartPlacement.ChooseScenarioStart(game, taken, spacing, rand,
                    p => power.InRegion(p) && game.Map.GetTile(p).Units.Count == 0);
                if (at == null)
                    throw new ScenarioException(power.StartLine, $"There is no free land {(power.RegionFrom != null ? "in its region" : "on the map")} for {power.Name}'s random start: "
                                                               + "every square there is sea, or taken. Make the region larger, or move it.");
                int before = player.Units.Count;
                City capital = StartPlacement.FoundStart(game, player.PlayerId, at.Value, rand);
                capital.CustomName = power.RandomCapital;
                foreach (Unit starter in player.Units.Skip(before))
                    game.ApplyMilitaryUpgrades(starter, player.PlayerId);
                foreach (ScenarioUnits line in power.Units)
                    PlaceUnits(game, player, power, line, holdings, capital);
            }

            // ── Roads, supply lines, feelings ──
            Roads.Update(game, force: true);
            game.UpdateSupplyLines();
            foreach (ScenarioPower from in scenario.Powers)
            {
                Player a = players[from];
                foreach (ScenarioPower to in scenario.Powers.Where(p => p != from))
                    SetFeeling(scenario, a, players[to], from.Name, to.Name);
                foreach (ScenarioNeutral to in scenario.Neutrals)
                {
                    SetFeeling(scenario, a, neutrals[to], from.Name, to.Name);
                    SetFeeling(scenario, neutrals[to], a, to.Name, from.Name);
                }
            }

            game.KeepCityNames = true;
            game.TurnLimit = scenario.TurnLimit;
            game.News.Clear();   // nothing that happened while the board was laid out is news
            return game;
        }

        // Written directly, not through Relations.Adjust, which would report wars and pacts that nobody declared. A
        // pair the file leaves alone between a power and a neutral is not written at all, so it reads as
        // Relations.NeutralDefault, the same 50 a neutral has in any game, unless "default neutral" says otherwise.
        private static void SetFeeling(Scenario scenario, Player a, Player b, string from, string to)
        {
            bool listed = scenario.Feelings.Any(f => Same(f.From, from) && Same(f.To, to) || f.BothWays && Same(f.From, to) && Same(f.To, from));
            bool neutralPair = a.IsNeutral || b.IsNeutral;
            if (listed || !neutralPair || scenario.DefaultNeutralFeeling != null)
                a.Feelings[b.PlayerId] = scenario.Feeling(from, to);
            if (scenario.Drift(from, to) is FeelingDrift drift)
                a.Drift[b.PlayerId] = drift;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static Structure AddHolding(Game game, Player owner, ScenarioHolding holding)
        {
            Tile tile = game.Map.GetTile(holding.At);
            if (holding.Kind == HoldingKind.Mine)
                return game.AddMine(owner, holding.At, holding.Resource, holding.Name);

            Structure structure = game.CreateStructure(holding.Kind == HoldingKind.City ? typeof(City) : typeof(Base), holding.At, owner.PlayerId);
            structure.CustomName = holding.Name;
            if (structure is Base fort && holding.Shipyard)
            {
                fort.HasShipyard = true;
                fort.CanProduceNaval = true;
            }
            owner.Structures.Add(structure);
            tile.Structure = structure;
            tile.OwnerId = owner.PlayerId;
            return structure;
        }

        private static Unit Make(Game game, Player owner, Type type)
        {
            var unit = (Unit)Activator.CreateInstance(type)!;
            unit.UnitId = game.NextUnitId();
            unit.OwnerId = owner.PlayerId;
            game.ApplyMilitaryUpgrades(unit, owner.PlayerId);
            return unit;
        }

        private static void PlaceUnits(Game game, Player owner, ScenarioPower power, ScenarioUnits line,
                                       Dictionary<ScenarioHolding, Structure> holdings, City? randomCapital)
        {
            Structure? named = null;
            if (line.Holding != null)
            {
                ScenarioHolding? holding = power.Holdings.FirstOrDefault(h => h.Kind != HoldingKind.Mine && Same(h.Name, line.Holding));
                named = holding != null ? holdings[holding] : randomCapital;
                if (named == null) return;   // the parser has already refused a name that is not the power's
            }

            foreach (var (type, count) in line.Units)
                for (int n = 0; n < count; n++)
                {
                    Unit unit = Make(game, owner, type);
                    if (line.Inside) Store(game, owner, named!, unit, line.Line);
                    else
                    {
                        TilePosition at = named?.Position ?? line.At!.Value;
                        Spread(game, owner, at, unit, line.Line);
                        // Its home keeps it for nothing while there is room (Upkeep): the holding it was put at, or the
                        // nearest of its owner's cities and bases
                        unit.HomeStructureId = (named ?? Nearest(owner, unit.Position))?.StructureId ?? -1;
                    }
                }
        }

        private static Structure? Nearest(Player owner, TilePosition p) =>
            owner.Structures.Where(s => s is City || s is Base)
                .OrderBy(s => Math.Max(Math.Abs(s.Position.X - p.X), Math.Abs(s.Position.Y - p.Y))).ThenBy(s => s.StructureId).FirstOrDefault();

        /// <summary>
        /// Puts a unit on the map at <paramref name="at"/>, or, when that square already holds MaxUnitsPerTile of its
        /// owner's units, on the nearest square around it that it can stand on (ring by ring, the same order every
        /// time), never on a square another power holds or stands on. The plan's own example puts six units "at 60,34";
        /// a square holds three.
        /// </summary>
        private static void Spread(Game game, Player owner, TilePosition at, Unit unit, int line)
        {
            for (int r = 0; r <= ScenarioFile.SpreadRadius; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        var p = new TilePosition(at.X + dx, at.Y + dy);
                        Tile tile = game.Map.GetTile(p);
                        if (tile == null) continue;
                        if (tile.Structure != null && tile.Structure.OwnerId != owner.PlayerId) continue;
                        if (tile.Units.Any(u => u.OwnerId != owner.PlayerId)) continue;
                        if (tile.Units.Count(u => !(u is Satellite)) >= Game.MaxUnitsPerTile) continue;
                        if (!tile.CanUnitEnter(unit)) continue;
                        unit.Position = p;
                        tile.Units.Add(unit);
                        owner.Units.Add(unit);
                        return;
                    }
            throw new ScenarioException(line, $"There is no room for every {ScenarioFile.UnitName(unit.GetType())} near {at.X},{at.Y}: each square within {ScenarioFile.SpreadRadius} "
                                            + $"that it can stand on already holds {Game.MaxUnitsPerTile} units, or another power's. Place some of them elsewhere, or keep them in a city with \"units in\".");
        }

        /// <summary>Keeps a unit inside a city or base, where a unit built there would wait: an aircraft in the airport,
        /// a ship in the shipyard, a vehicle in the motor pool, anyone else in the barracks. Off the map at (-1,-1).</summary>
        private static void Store(Game game, Player owner, Structure home, Unit unit, int line)
        {
            bool stored = (home, unit) switch
            {
                (City city, AirUnit plane) => Add(city.Airport, plane, City.MAX_AIRPORT_CAPACITY),
                (Base fort, AirUnit plane) => Add(fort.Airport, plane, Base.MAX_AIRPORT_CAPACITY),
                (Base { HasShipyard: true } fort, SeaUnit ship) => Add(fort.Shipyard, ship, Base.MAX_SHIPYARD_CAPACITY),
                (City city, LandUnit vehicle) when Game.IsMotorPoolUnit(vehicle) => Add(city.MotorPool, vehicle, int.MaxValue),
                (Base fort, LandUnit vehicle) when Game.IsMotorPoolUnit(vehicle) => Add(fort.MotorPool, vehicle, int.MaxValue),
                (City city, LandUnit foot) => Add(city.Barracks, foot, City.MAX_BARRACKS_CAPACITY),
                (Base fort, LandUnit foot) => Add(fort.Barracks, foot, Base.MAX_BARRACKS_CAPACITY),
                _ => false
            };
            if (!stored)
                throw new ScenarioException(line, $"{home.GetName()} has no room for the {ScenarioFile.UnitName(unit.GetType())}. Keep fewer units in it.");
            if (unit is AirUnit air) air.HomeBaseId = home.StructureId;
            unit.Position = new TilePosition(-1, -1);
            unit.HomeStructureId = home.StructureId;
            owner.Units.Add(unit);
        }

        private static bool Add<T>(List<T> list, T unit, int room)
        {
            if (list.Count >= room) return false;
            list.Add(unit);
            return true;
        }
    }
}
