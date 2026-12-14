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
    ///
    /// Nuclear missiles and missile defence (the plan's Part 2): once any enemy has High Technology or has fired an
    /// ICBM, one missile defence satellite, stationed over its most valuable city or base. With High Technology,
    /// uranium to spare and an enemy city or base it knows of in range of where it would be built, one ICBM (never
    /// two in stock), fired at once at the enemy city or base in range worth the most: size and visible garrison, by
    /// the chance the missile gets through the defences it can see covering the target; one a satellite covers is
    /// passed over. Missile Defence comes after High Technology in every playstyle's civic list, on its two largest
    /// cities and bases only (HandleCivicUpgrades).
    ///
    /// The comms satellite (the plan's Part 3): one, once a sapper has ever cut one of its supply lines
    /// (Player.SupplyLinesCut) or it has CommsMinMines mines, stationed where its footprint covers the most squares of
    /// its own supply lines, nearest the middle of its mines among equals.
    /// </summary>
    public partial class AIController
    {
        /// <summary>The first round the AI spends on satellites, other than repairs: armies and mines come first.</summary>
        public const int SpaceStartRound = 15;

        /// <summary>The orbital station waits for an empire worth defending and a war well under way: four cities and
        /// bases, and round 30. The plan's numbers.</summary>
        public const int StationStartRound = 30, StationMinHoldings = 4;

        /// <summary>Uranium the AI keeps after paying for an ICBM: enough that a satellite near its end can still be
        /// repaired or replaced. "Uranium to spare", in the plan's words.</summary>
        public const int ICBMUraniumSpare = 2;

        /// <summary>The AI does not fire at a target whose known defences give the missile less than this chance of
        /// getting through: a city's own Missile Defence (50%) still leaves a fair shot, a satellite overhead (30%) does not.</summary>
        public const double ICBMLeastChanceThrough = 0.5;

        /// <summary>Mines enough that their lines are worth a comms satellite before any has been cut. The plan's number.</summary>
        public const int CommsMinMines = 6;

        private static int Squares(TilePosition a, TilePosition b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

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

            bool enemyOverhead = game.Players.Where(p => IsFoe(ai, p.PlayerId))
                .SelectMany(p => game.SatellitesInOrbit(p)).Any(s => IsVisible(s.Position, ai));
            if (enemyOverhead && Have(typeof(ASATSatellite)) == 0 && canAfford(typeof(ASATSatellite)))
                return new UnitProductionOrder(typeof(ASATSatellite), "ASAT Satellite");

            // A shield before its own satellites once someone could fire at it: an enemy with High Technology can build an
            // ICBM, and one that has fired has shown it will
            // A power is a threat unless allied: one the AI feels friendly towards may not feel the same about it
            bool threatened = game.Players.Any(p => p.PlayerId != ai.PlayerId && !Relations.Allied(ai, p) && !p.HasBeenEliminated
                                                    && (p.HasHighTechnology || p.ICBMsFired > 0));
            if (threatened && Have(typeof(MissileDefenceSatellite)) == 0 && canAfford(typeof(MissileDefenceSatellite)))
                return new UnitProductionOrder(typeof(MissileDefenceSatellite), "Missile Defence Satellite");

            // Its supply lines' cover comes next: a cut line is income lost every round until the sapper is caught, which
            // the satellites below do not earn back. Only one: a second would be placed over the same mines.
            if ((ai.SupplyLinesCut > 0 || ai.Structures.OfType<Mine>().Count() >= CommsMinMines)
                && Have(typeof(CommsSatellite)) == 0 && canAfford(typeof(CommsSatellite)))
                return new UnitProductionOrder(typeof(CommsSatellite), "Comms Satellite");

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

            // One ICBM at a time, built where an enemy city or base it knows of is in range, since it is fired from there
            Structure? launchSite = at ?? ai.Structures.FirstOrDefault(s => s is City || s is Base);
            if (ai.HasHighTechnology && launchSite != null && Have(typeof(ICBM)) == 0 && canAfford(typeof(ICBM))
                && ai.GetResource(ResourceType.Uranium) >= UnitProductionOrder.GetCost(typeof(ICBM))[ResourceType.Uranium] + ICBMUraniumSpare
                && KnownEnemyHoldings(ai).Any(e => Squares(e.Position, launchSite.Position) <= ICBM.Range))
                return new UnitProductionOrder(typeof(ICBM), "ICBM");

            // A shuttle for each dock nobody is coming for, built where the troops it takes up are nearest the fighting
            if (at is City && game.StationOf(ai) is OrbitalStation station && ReferenceEquals(at, FrontCity(ai))
                && station.FreeDocks - ai.Units.OfType<Shuttle>().Count(s => s.CarriedBy == null) - queued.Count(o => o.UnitType == typeof(Shuttle)) > 0
                && canAfford(typeof(Shuttle)))
                return new UnitProductionOrder(typeof(Shuttle), "Shuttle");
            return null;
        }

        // Enemy cities and bases the AI knows of: it has seen the square at some time. Only a foe's (IsFoe), so missiles,
        // shuttle drops and the front never aim at a power the AI feels friendly towards.
        private List<Structure> KnownEnemyHoldings(Player ai) =>
            game.Players.Where(p => IsFoe(ai, p.PlayerId)).SelectMany(p => p.Structures)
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
            bool grudge = Relations.Hostility(game, ai.PlayerId, ownerId) >= Grudge;
            return playstyle switch
            {
                AIPlaystyle.Aggressive => true,
                AIPlaystyle.Balanced   => grudge ? party >= defenders * 0.7f : party >= defenders * 0.9f,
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
            bool commsStationed = false;
            foreach (Satellite waiting in ai.Units.OfType<Satellite>().Where(s => s.HoldsStation && s.Position.X < 0 && s.Life > 0).ToList())
            {
                TilePosition station = ChooseStation(ai, waiting);
                waiting.Position = station;
                game.Map.GetTile(station).Units.Add(waiting);
                commsStationed |= waiting is CommsSatellite;
            }
            // A comms satellite just stationed may reopen a line a sapper holds; IsConnected, which the tile panel reads,
            // is otherwise only refreshed at the round's start
            if (commsStationed) game.UpdateSupplyLines();

            // The station's troops: land those with somewhere worth going, then send up more. Before the steering
            // below, so a station about to be brought down lands what it can first.
            DropFromOrbit(ai);
            LaunchShuttles(ai);
            FireMissiles(ai);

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
                // Over its most valuable city or base, the one an enemy missile is likeliest to be aimed at: a city before
                // a base, then the most people. One another of its own already covers is passed over.
                case MissileDefenceSatellite:
                    var shields = ai.Units.OfType<MissileDefenceSatellite>().Where(s => s != satellite && s.Life > 0 && s.Position.X >= 0)
                        .Select(s => s.Position).ToList();
                    return ai.Structures.Where(s => (s is City || s is Base) && !taken.Contains(s.Position)
                                                    && !shields.Any(at => Squares(at, s.Position) <= MissileDefenceSatellite.FootprintRadius))
                        .OrderByDescending(s => s is City).ThenByDescending(s => s.Population).ThenBy(s => s.StructureId)
                        .Select(s => (TilePosition?)s.Position).FirstOrDefault()
                        ?? home?.Position ?? middle;
                case CommsSatellite:
                    return CommsStation(ai, satellite) ?? home?.Position ?? middle;
            }

            // Geosynchronous: over the nearest enemy city or base it knows of, from its own first city or base; else the middle
            var known = game.Players.Where(p => IsFoe(ai, p.PlayerId)).SelectMany(p => p.Structures)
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

        /// <summary>
        /// Where a comms satellite of the AI's does most good: the square whose footprint covers the most squares of its
        /// own supply lines not already covered by another of its comms satellites, since a sapper can only cut a line
        /// on a square of it. Among equals, the one nearest the middle of its mines, then the lowest x and y, so the same
        /// state always gives the same square. The middle alone (the placeholder) fell between two groups of mines and
        /// covered neither. Candidates are the squares of its lines and its mines, where a best square always lies;
        /// null when it has no line at all.
        /// </summary>
        internal TilePosition? CommsStation(Player ai, Satellite satellite)
        {
            var mines = ai.Structures.OfType<Mine>().ToList();
            var path = new HashSet<TilePosition>(mines.Where(m => m.SupplyPath != null).SelectMany(m => m.SupplyPath));
            if (path.Count == 0) return null;
            var others = ai.Units.OfType<CommsSatellite>().Where(s => s != satellite && s.Life > 0 && s.Position.X >= 0)
                .Select(s => s.Position).ToList();
            path.RemoveWhere(p => others.Any(o => Squares(o, p) <= CommsSatellite.FootprintRadius));
            if (path.Count == 0) return null;

            double midX = mines.Average(m => m.Position.X), midY = mines.Average(m => m.Position.Y);
            return path.Concat(mines.Select(m => m.Position)).Distinct()
                .Where(c => !others.Contains(c))
                .Select(c => (At: c, Covered: path.Count(p => Squares(c, p) <= CommsSatellite.FootprintRadius),
                              Off: Math.Max(Math.Abs(c.X - midX), Math.Abs(c.Y - midY))))
                .OrderByDescending(c => c.Covered).ThenBy(c => c.Off).ThenBy(c => c.At.X).ThenBy(c => c.At.Y)
                .Select(c => (TilePosition?)c.At).FirstOrDefault();
        }

        /// <summary>Every ICBM in its motor pools is fired at once at the best target in range (ChooseMissileTarget), if
        /// there is one. Kept, it is lost with its city; fired, it is spent either way.</summary>
        internal void FireMissiles(Player ai)
        {
            foreach (Structure site in ai.Structures.Where(s => s is City || s is Base).ToList())
            {
                List<Unit> motorPool = ((site as City)?.MotorPool ?? (site as Base)?.MotorPool)!;
                foreach (ICBM missile in motorPool.OfType<ICBM>().ToList())
                    if (ChooseMissileTarget(ai, site) is Structure target)
                        game.FireICBM(missile, site, target.Position, out _);
            }
        }

        /// <summary>The enemy city or base in range of <paramref name="site"/> worth a missile most (MissileValue), or
        /// null when none is worth one.</summary>
        internal Structure? ChooseMissileTarget(Player ai, Structure site) =>
            KnownEnemyHoldings(ai)
                .Where(s => s.Life > 0 && Squares(s.Position, site.Position) <= ICBM.Range)
                .Select(s => (Place: s, Value: MissileValue(ai, s)))
                .Where(t => t.Value > 0)
                .OrderByDescending(t => t.Value).ThenBy(t => t.Place.StructureId)
                .Select(t => t.Place).FirstOrDefault();

        /// <summary>What a strike on <paramref name="place"/> is worth to the AI: its size (a city more than a base, and
        /// its people) and the garrison it can see round it, times the chance the missile gets through the defences it
        /// knows cover it (Game.KnownMissileDefences). Nothing when that chance is below ICBMLeastChanceThrough, or when
        /// anything of its own is inside the blast.</summary>
        internal double MissileValue(Player ai, Structure place)
        {
            // Nothing of its own in the blast, nor anything of a power it feels friendly towards: a warhead does not
            // choose whom it burns, and the AI never attacks a friend
            if (game.OwnersIn(game.BlastZone(place.Position, Game.ICBMBlastRadius)).Any(owner => !IsFoe(ai, owner)))
                return 0;
            double through = game.KnownMissileDefences(place.Position, ai).Aggregate(1.0, (left, d) => left * (1 - d.Chance));
            if (through < ICBMLeastChanceThrough) return 0;
            double size = (place is City ? 10 : 6) + place.Population / 5.0;
            return (size + 3 * VisibleDefenders(ai, place).Count) * through;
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
                // A friend's pieces count against, as its own do: the AI never attacks a power it feels friendly towards
                foreach (Unit unit in tile.Units.Where(u => !(u is Satellite) && u.Life > 0))
                {
                    if (!IsFoe(ai, unit.OwnerId)) score -= 5;
                    else if (seen && !game.IsHiddenFrom(unit, ai.PlayerId)) score += unit.Life <= Game.CrashDamage ? 3 : 1;
                }
                if (tile.Structure is Structure structure && structure.Life > 0)
                    score += !IsFoe(ai, structure.OwnerId) ? -20 : seen ? 4 : 0;
            }
            return score;
        }
    }
}
