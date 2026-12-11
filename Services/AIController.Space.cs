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
    /// </summary>
    public partial class AIController
    {
        /// <summary>The first round the AI spends on satellites, other than repairs: armies and mines come first.</summary>
        public const int SpaceStartRound = 15;

        private static IEnumerable<UnitProductionOrder> QueuedOrders(Player ai) =>
            ai.Structures.SelectMany(s => (IEnumerable<UnitProductionOrder>?)(s as Base)?.ProductionQueue
                                          ?? (s as City)?.ProductionQueue ?? Enumerable.Empty<UnitProductionOrder>());

        internal UnitProductionOrder? DecideSpaceOrder(Player ai, Func<Type, bool> canAfford)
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
                var free = new[] { OrbitType.Horizontal, OrbitType.Vertical, OrbitType.RightDiagonal, OrbitType.LeftDiagonal }
                    .Where(o => !ai.DeployedOrbitTypes.Contains(o)
                                && !queued.OfType<MainWindow.SatelliteProductionOrder>().Any(q => q.OrbitType == o)).ToList();
                if (free.Count > 0)
                    return new MainWindow.SatelliteProductionOrder(typeof(OrbitingSatellite), "Orbiting Satellite", free[rand.Next(free.Count)]);
            }

            if (structures >= 3 && Have(typeof(GeosynchronousSatellite)) == 0 && canAfford(typeof(GeosynchronousSatellite)))
                return new UnitProductionOrder(typeof(GeosynchronousSatellite), "Geosync Satellite");
            return null;
        }

        internal void HandleSatellites(Player ai)
        {
            // A geosynchronous satellite finished building waits off the map for a station
            foreach (GeosynchronousSatellite waiting in ai.Units.OfType<GeosynchronousSatellite>().Where(s => s.Position.X < 0 && s.Life > 0).ToList())
            {
                TilePosition station = ChooseStation(ai);
                waiting.Position = station;
                game.Map.GetTile(station).Units.Add(waiting);
            }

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

        // Over the nearest enemy city or base it knows of, from its own first city or base; else the middle
        private TilePosition ChooseStation(Player ai)
        {
            Structure? home = ai.Structures.FirstOrDefault(s => s is City) ?? ai.Structures.FirstOrDefault(s => s is Base);
            var taken = new HashSet<TilePosition>(ai.Units.OfType<GeosynchronousSatellite>().Where(s => s.Position.X >= 0).Select(s => s.Position));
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
