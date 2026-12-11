using System;
using System.Collections.Generic;
using System.Linq;

namespace EmpireGame
{
    /// <summary>
    /// The AI's space programme: it builds and uses satellites as the player can. It used to build none: no unit
    /// type in its production lists was a satellite, so the orbiting, geosynchronous and ASAT satellites, repair
    /// missions and High Technology 2 were the player's alone.
    ///
    /// What it builds (DecideSpaceOrder, asked before its playstyle's own list):
    ///   a repair mission when a satellite of its own is near its end (Satellite.LowWarning) and none is coming;
    ///   once it has an army of two land units per city or base, and from round SpaceStartRound:
    ///   an ASAT when it can see an enemy satellite overhead and has none, one orbiting satellite (two with four
    ///   or more cities and bases) on an orbit it has not used, and with three or more a geosynchronous one.
    /// Satellites cost uranium, which only High Technology lets anyone mine, so every playstyle now has High
    /// Technology, and then High Technology 2, at the end of its civic upgrade list.
    ///
    /// How it uses them (HandleSatellites, at the start of its turn): a geosynchronous satellite is stationed over
    /// the enemy city or base nearest its own capital, or the middle of the map if it knows of none; and with High
    /// Technology 2 a satellite about to fall with no repair coming is steered onto the square of its flight path
    /// that does the most harm to what the AI can see of its enemies, and none to its own.
    ///
    /// The orbital station (the plan's Part 1): with High Technology, StationMinHoldings cities and bases and past
    /// round StationStartRound it orders one, on a random orbit; then a shuttle for each free dock, at its city nearest
    /// the front. A shuttle in a city's motor pool goes up with that city's two strongest land units (tanks, then
    /// armies), and a loaded shuttle lands them beside the enemy city or base it knows of with the fewest visible
    /// defenders, when that place is worn down or thinly held and the troops would take it on (ShouldCaptureStructure's
    /// test, against the landing party's life).
    /// </summary>
    public partial class AIController
    {
        /// <summary>The first round the AI spends on satellites, other than repairs: armies and mines come first.</summary>
        public const int SpaceStartRound = 15;

        /// <summary>The orbital station waits for an empire worth defending and a war well under way: four cities and
        /// bases, and round 30. The plan's numbers.</summary>
        public const int StationStartRound = 30, StationMinHoldings = 4;

        private static readonly OrbitType[] FourOrbits = { OrbitType.Horizontal, OrbitType.Vertical, OrbitType.RightDiagonal, OrbitType.LeftDiagonal };

        private static IEnumerable<UnitProductionOrder> QueuedOrders(Player ai) =>
            ai.Structures.SelectMany(s => (IEnumerable<UnitProductionOrder>?)(s as Base)?.ProductionQueue
                                          ?? (s as City)?.ProductionQueue ?? Enumerable.Empty<UnitProductionOrder>());

        /// <param name="at">Where it would be built. Only a shuttle cares: it is built at the city nearest the front.</param>
        internal UnitProductionOrder? DecideSpaceOrder(Player ai, Func<Type, bool> canAfford, Structure? at = null)
        {
            var queued = QueuedOrders(ai).ToList();
            int Have(Type type) => ai.Units.Count(u => u.GetType() == type && u.Life > 0) + queued.Count(o => o.UnitType == type);

            // A satellite near its end with no repair on the way
            bool repairComing = queued.Any(o => o.UnitType == typeof(SatelliteRepairMission));
            if (!repairComing && game.SatellitesInOrbit(ai).Any(s => s.TurnsToLive <= Satellite.LowWarning && s.CrashTarget == null)
                && canAfford(typeof(SatelliteRepairMission)))
                return new UnitProductionOrder(typeof(SatelliteRepairMission), "Satellite Repair Mission");

            // The rest waits for an army to defend what it has
            int structures = ai.Structures.Count(s => s is Base || s is City);
            int land = ai.Units.Count(u => u is Army || u is Tank || u is Artillery || u is AntiAircraft);
            if (game.TurnNumber < SpaceStartRound || land < Math.Max(1, structures) * 2) return null;

            bool enemyOverhead = game.Players.Where(p => p.PlayerId != ai.PlayerId)
                .SelectMany(p => game.SatellitesInOrbit(p)).Any(s => IsVisible(s.Position, ai));
            if (enemyOverhead && Have(typeof(ASATSatellite)) == 0 && canAfford(typeof(ASATSatellite)))
                return new UnitProductionOrder(typeof(ASATSatellite), "ASAT Satellite");

            if (Have(typeof(OrbitingSatellite)) < (structures >= 4 ? 2 : 1) && canAfford(typeof(OrbitingSatellite)))
            {
                // A queued station has an orbit too, but not one of these slots: only orbiting satellites' orders count
                var free = FourOrbits
                    .Where(o => !ai.DeployedOrbitTypes.Contains(o)
                                && !queued.OfType<MainWindow.SatelliteProductionOrder>().Any(q => q.OrbitType == o && q.UnitType == typeof(OrbitingSatellite))).ToList();
                if (free.Count > 0)
                    return new MainWindow.SatelliteProductionOrder(typeof(OrbitingSatellite), "Orbiting Satellite", free[rand.Next(free.Count)]);
            }

            if (structures >= 3 && Have(typeof(GeosynchronousSatellite)) == 0 && canAfford(typeof(GeosynchronousSatellite)))
                return new UnitProductionOrder(typeof(GeosynchronousSatellite), "Geosync Satellite");

            // The station: one per player, whatever is queued (Game.HasOrQueuedStation)
            if (ai.HasHighTechnology && structures >= StationMinHoldings && game.TurnNumber > StationStartRound
                && !game.HasOrQueuedStation(ai) && canAfford(typeof(OrbitalStation)))
                return new MainWindow.SatelliteProductionOrder(typeof(OrbitalStation), "Orbital Station", FourOrbits[rand.Next(FourOrbits.Length)]);

            // A shuttle for each dock nobody is coming for, built where the troops it takes up are nearest the fighting
            if (at is City && game.StationOf(ai) is OrbitalStation station && ReferenceEquals(at, FrontCity(ai))
                && station.FreeDocks - ai.Units.OfType<Shuttle>().Count(s => s.CarriedBy == null) - queued.Count(o => o.UnitType == typeof(Shuttle)) > 0
                && canAfford(typeof(Shuttle)))
                return new UnitProductionOrder(typeof(Shuttle), "Shuttle");
            return null;
        }

        // Enemy cities and bases the AI knows of: it has seen the square at some time
        private List<Structure> KnownEnemyHoldings(Player ai) =>
            game.Players.Where(p => p.PlayerId != ai.PlayerId).SelectMany(p => p.Structures)
                .Where(s => (s is City || s is Base) && ai.FogOfWar.TryGetValue(s.Position, out var seen) && seen != VisibilityLevel.Hidden)
                .ToList();

        /// <summary>The AI's city nearest an enemy city or base it knows of; null when it knows of none.</summary>
        internal City? FrontCity(Player ai)
        {
            var enemies = KnownEnemyHoldings(ai);
            if (enemies.Count == 0) return null;
            return ai.Structures.OfType<City>()
                .OrderBy(c => enemies.Min(e => Math.Max(Math.Abs(e.Position.X - c.Position.X), Math.Abs(e.Position.Y - c.Position.Y))))
                .FirstOrDefault();
        }

        // Fighting troops for a shuttle, strongest first: tanks, then armies. Nothing else goes up.
        private static int TroopRank(LandUnit unit) => unit is Tank ? 2 : unit is Army ? 1 : 0;

        /// <summary>Each shuttle waiting in a motor pool goes up with that city's two strongest troops, while the
        /// station has a dock free. A shuttle waits for a full load rather than take one unit.</summary>
        internal void LaunchShuttles(Player ai)
        {
            OrbitalStation? station = game.StationOf(ai);
            if (station == null) return;
            foreach (Structure site in ai.Structures.Where(s => s is City || s is Base).ToList())
            {
                List<Unit> motorPool = ((site as City)?.MotorPool ?? (site as Base)?.MotorPool)!;
                List<LandUnit> barracks = ((site as City)?.Barracks ?? (site as Base)?.Barracks)!;
                Dictionary<Unit, int> repairs = ((site as City)?.UnitsBeingRepaired ?? (site as Base)?.UnitsBeingRepaired)!;
                foreach (Shuttle shuttle in motorPool.OfType<Shuttle>().ToList())
                {
                    if (station.FreeDocks <= 0) return;
                    var troops = barracks.Concat(motorPool.OfType<LandUnit>())
                        .Where(u => TroopRank(u) > 0 && !repairs.ContainsKey(u))
                        .OrderByDescending(TroopRank).ThenByDescending(u => u.Life).ThenBy(u => u.UnitId)
                        .Take(Shuttle.Capacity).ToList();
                    if (troops.Count < Shuttle.Capacity) break;
                    game.LaunchShuttle(shuttle, site, troops, out _);
                }
            }
        }

        /// <summary>Where a loaded shuttle should land, or null to stay up: beside the enemy city or base the AI knows
        /// of with the fewest visible defenders, among those worn below half their life or held by one defender at
        /// most, and only if the troops aboard would take it on by ShouldCaptureStructure's measure.</summary>
        internal TilePosition? ChooseDrop(Player ai, Shuttle shuttle)
        {
            if (shuttle.Cargo.Count == 0) return null;
            var landing = new HashSet<TilePosition>(game.ShuttleLandingSquares(shuttle));
            if (landing.Count == 0) return null;
            int party = shuttle.Cargo.Sum(u => u.Life);

            var targets = KnownEnemyHoldings(ai)
                .Select(s => (Place: s, Defenders: VisibleDefenders(ai, s)))
                .Where(t => t.Place.Life * 2 <= t.Place.MaxLife || t.Defenders.Count <= 1)
                .Where(t => WouldLandAgainst(party, t.Defenders.Sum(d => d.Life), ai, t.Place.OwnerId))
                .OrderBy(t => t.Defenders.Count).ThenBy(t => t.Place.Life).ThenBy(t => t.Place.StructureId);
            foreach (var (place, _) in targets)
            {
                var beside = game.Map.GetTilesInRadius(place.Position, 1).Select(t => t.Position)
                    .Where(p => !p.Equals(place.Position) && landing.Contains(p))
                    .OrderBy(p => p.Y).ThenBy(p => p.X).ToList();
                if (beside.Count > 0) return beside[0];
            }
            return null;
        }

        // The structure's owner's units the AI can see on it and around it
        private List<Unit> VisibleDefenders(Player ai, Structure place) =>
            game.Map.GetTilesInRadius(place.Position, 1)
                .Where(t => IsVisible(t.Position, ai))
                .SelectMany(t => t.Units)
                .Where(u => u.OwnerId == place.OwnerId && !(u is Satellite) && u.Life > 0 && !game.IsHiddenFrom(u, ai.PlayerId))
                .ToList();

        // ShouldCaptureStructure's measure, for the landing party's life against the defenders'
        private bool WouldLandAgainst(int party, int defenders, Player ai, int ownerId)
        {
            int aggression = ai.GetAggressionTowardsPlayer(ownerId);
            return playstyle switch
            {
                AIPlaystyle.Aggressive => true,
                AIPlaystyle.Balanced   => aggression > 0 ? party >= defenders * 0.7f : party >= defenders * 0.9f,
                AIPlaystyle.Defensive  => party >= defenders * 1.5f,
                _                      => party >= defenders,
            };
        }

        /// <summary>Every loaded shuttle docked at the AI's station lands where ChooseDrop says, if anywhere.</summary>
        internal void DropFromOrbit(Player ai)
        {
            OrbitalStation? station = game.StationOf(ai);
            if (station == null) return;
            foreach (Shuttle shuttle in station.Docked.Where(s => s.Cargo.Count > 0).ToList())
                if (ChooseDrop(ai, shuttle) is TilePosition at)
                    game.DropShuttle(station, shuttle, at, out _);
        }

        internal void HandleSatellites(Player ai)
        {
            // A satellite that holds station waits off the map, once built, for its square
            foreach (Satellite waiting in ai.Units.OfType<Satellite>().Where(s => s.HoldsStation && s.Position.X < 0 && s.Life > 0).ToList())
            {
                TilePosition station = ChooseStation(ai, waiting);
                waiting.Position = station;
                game.Map.GetTile(station).Units.Add(waiting);
            }

            // The station's troops: land those with somewhere worth going, then send up more. Before the steering
            // below, so a station about to be brought down lands what it can first.
            DropFromOrbit(ai);
            LaunchShuttles(ai);

            // About to fall with no rescue coming: bring it down where it hurts the enemy most
            if (ai.HasHighTechnology2 && !QueuedOrders(ai).Any(o => o.UnitType == typeof(SatelliteRepairMission)))
            {
                foreach (Satellite falling in game.SatellitesInOrbit(ai).Where(s => s.TurnsToLive <= 2 && s.CrashTarget == null))
                {
                    var best = game.FlightPath(falling)
                        .Select(p => (p.At, p.Round, Score: CrashScore(p.At, ai)))
                        .Where(c => c.Score > 0)
                        .OrderByDescending(c => c.Score).ThenBy(c => c.Round)
                        .FirstOrDefault();
                    if (best.Score > 0)
                        game.SetCrashTarget(falling, ai, best.At, out _);
                }
            }
            ai.UpdateVision(game.Map);
        }

        // Where a station-holding satellite goes depends on what it is for. Two of one kind never share a square;
        // different kinds may (a comms satellite over a mine field a geosynchronous one also watches).
        private TilePosition ChooseStation(Player ai, Satellite satellite)
        {
            Structure? home = ai.Structures.FirstOrDefault(s => s is City) ?? ai.Structures.FirstOrDefault(s => s is Base);
            var taken = new HashSet<TilePosition>(ai.Units.OfType<Satellite>()
                .Where(s => s.GetType() == satellite.GetType() && s.Position.X >= 0).Select(s => s.Position));
            TilePosition middle = new TilePosition(game.Map.Width / 2, game.Map.Height / 2);

            switch (satellite)
            {
                // Placeholder until Part 2: over its own largest city or base, the one most worth defending
                case MissileDefenceSatellite:
                    return ai.Structures.Where(s => (s is City || s is Base) && !taken.Contains(s.Position))
                        .OrderByDescending(s => s.Population).Select(s => (TilePosition?)s.Position).FirstOrDefault()
                        ?? home?.Position ?? middle;
                // Placeholder until Part 3: over the middle of its mines, whose supply lines it is to protect
                case CommsSatellite:
                    var mines = ai.Structures.OfType<Mine>().ToList();
                    if (mines.Count == 0) return home?.Position ?? middle;
                    return new TilePosition((int)Math.Round(mines.Average(m => m.Position.X)), (int)Math.Round(mines.Average(m => m.Position.Y)));
            }

            // Geosynchronous: over the nearest enemy city or base it knows of, from its own first city or base; else the middle
            var known = game.Players.Where(p => p.PlayerId != ai.PlayerId).SelectMany(p => p.Structures)
                .Where(s => (s is City || s is Base) && !taken.Contains(s.Position)
                            && ai.FogOfWar.TryGetValue(s.Position, out var seen) && seen != VisibilityLevel.Hidden)
                .ToList();
            if (known.Count > 0)
            {
                TilePosition from = home?.Position ?? known[0].Position;
                return known.OrderBy(s => Math.Abs(s.Position.X - from.X) + Math.Abs(s.Position.Y - from.Y)).First().Position;
            }
            return new TilePosition(game.Map.Width / 2, game.Map.Height / 2);
        }

        /// <summary>What a fall on <paramref name="at"/> is worth to the AI, from what it can see: enemy units and
        /// structures in the blast count for it, its own heavily against.</summary>
        internal int CrashScore(TilePosition at, Player ai)
        {
            int score = 0;
            foreach (TilePosition p in game.BlastZone(at))
            {
                Tile tile = game.Map.GetTile(p);
                bool seen = IsVisible(p, ai);
                foreach (Unit unit in tile.Units.Where(u => !(u is Satellite) && u.Life > 0))
                {
                    if (unit.OwnerId == ai.PlayerId) score -= 5;
                    else if (seen && !game.IsHiddenFrom(unit, ai.PlayerId)) score += unit.Life <= Game.CrashDamage ? 3 : 1;
                }
                if (tile.Structure is Structure structure && structure.Life > 0)
                    score += structure.OwnerId == ai.PlayerId ? -20 : seen ? 4 : 0;
            }
            return score;
        }
    }
}
