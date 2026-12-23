using EmpireGame;

public class Player
{
    public int PlayerId { get; set; }
    public string Name { get; set; }
    public bool IsAI { get; set; }
    public List<Unit> Units { get; set; }
    public List<Structure> Structures { get; set; }
    public Dictionary<TilePosition, VisibilityLevel> FogOfWar { get; set; }
    public AIPersonality Personality { get; set; }
    public GameStatistics Statistics { get; set; }

    // Dynamic resource stockpile keyed by ResourceType (single source of truth).
    public Dictionary<ResourceType, int> Stockpile { get; } = new Dictionary<ResourceType, int>();

    public int GetResource(ResourceType type) => Stockpile.TryGetValue(type, out var v) ? v : 0;
    public void SetResource(ResourceType type, int value) => Stockpile[type] = value;
    public void AddResource(ResourceType type, int amount) => Stockpile[type] = GetResource(type) + amount;

    // Convenience facades over the stockpile so existing call sites keep working.
    public int Gold { get => GetResource(ResourceType.Gold); set => SetResource(ResourceType.Gold, value); }
    public int Steel { get => GetResource(ResourceType.Steel); set => SetResource(ResourceType.Steel, value); }
    public int Oil { get => GetResource(ResourceType.Oil); set => SetResource(ResourceType.Oil, value); }

    public bool HasBeenEliminated { get; set; }

    /// <summary>
    /// A neutral country (the plan's Part 2; the user's decision: neutrals are "neutral cities" that sit on the map,
    /// defend themselves, never attack and can be captured). It takes no turn, builds and earns nothing, pays no
    /// upkeep, is allied with nobody, never wins and never counts towards the end of the game; it is drawn in grey
    /// (MapRenderer.NeutralColor), not in one of the eight colours. Made by Game.AddNeutral, which a scenario uses;
    /// random games have none. A plain property, so the save keeps it by reflection.
    /// </summary>
    public bool IsNeutral { get; set; }

    /// <summary>
    /// What ENN calls this power's ruler, before its name (NewsDesk.Name): "Emperor" in every random game, as the user
    /// asked, and whatever a scenario's "title:" line says (the plan's Part 3: historical leaders with real titles, so
    /// "Prime Minister Neville Chamberlain"). Empty for a scenario power with neither leader nor title, which ENN names
    /// by its country alone. A plain string, so the save keeps it by reflection; a save from before titles has none in
    /// it and keeps this default.
    /// </summary>
    public string Title { get; set; } = "Emperor";

    /// <summary>The country a scenario power is ("United Kingdom"), when <see cref="Name"/> is its leader's; empty in a
    /// random game, where a power is only its commander. The Diplomacy window and the start form show it.</summary>
    public string Country { get; set; } = "";

    /// <summary>
    /// Which of the eight colours this power is drawn in (MapRenderer.Paint), or -1 for the colour of its place in the
    /// list, as random games have always done. A scenario sets it from its "colour:" line, because the human's choice
    /// of power moves that power to place 0: without this the power a file calls red would be blue whenever the human
    /// took it. An int, not an int?, because the save keeps only plain values by reflection.
    /// </summary>
    public int Colour { get; set; } = -1;

    // Player-wide military upgrades (bought with populace at a city/base).
    public int ArmyHealthBonus { get; set; }
    public int TankHealthBonus { get; set; }
    public bool HasMilitary1 { get; set; }
    public bool HasMilitary2 { get; set; }
    public bool HasHighTechnology { get; set; }

    // The Market civic upgrade (Services/Market.cs). MarketCeiling: for each resource the
    // player has set one for, the most they keep; anything above it is sold at the start
    // of each of their turns. No entry means that resource is never sold automatically.
    public bool HasMarket { get; set; }
    public bool HasRoads { get; set; }      // civic upgrade: roads join the empire's cities and bases (Services/Roads.cs)
    public bool HasHighTechnology2 { get; set; }   // civic upgrade after High Technology: longer satellite repairs, steered crashes
    public int SatellitesLaunched { get; set; }    // ever, by this player: Mission Control appears after the first
    public bool HasHighways { get; set; }// civic upgrade after Roads: long road links become highways
    public Dictionary<ResourceType, int> MarketCeiling { get; } = new Dictionary<ResourceType, int>();

    // Hydrogen bombs bought (CivicUpgrades.BuyHydrogenBomb) and not yet loaded onto a
    // bombing run. One at a time: it must be used before another can be bought.
    public int HydrogenBombs { get; set; }

    // ICBMs this player has fired, ever (Game.FireICBM). The strike queue is drained every round, so an AI deciding
    // whether an enemy has used one needs a count that lasts; saved with the other plain values.
    public int ICBMsFired { get; set; }

    // This player's supply lines found cut by a sapper at a round's start (Game.UpdateSupplyLines), one for each line
    // each round, ever. The AI hunts a blocker down within a round or two, so "has a line been cut" asked of the
    // present would almost never be true when it chooses what to build; a comms satellite is ordered on the memory of
    // it. Saved with the plain values.
    public int SupplyLinesCut { get; set; }

    // Upkeep (Services/Upkeep.cs). UpkeepCredit holds the part of a unit of gold or oil
    // already taken from the stockpile and not yet used, the counterpart of
    // ResourceAccumulators for income. InDeficit: some unit went unpaid this turn, and
    // nothing is being built. UpkeepWarned: the one-turn warning has been given.
    public Dictionary<ResourceType, double> UpkeepCredit { get; } = new Dictionary<ResourceType, double>();
    public bool InDeficit { get; set; }
    public bool UpkeepWarned { get; set; }

    // Fractional resource accumulators — resources with fractional YieldPerTurn
    // (e.g. uranium at 0.25/turn) accumulate here until >= 1, then commit to the stockpile.
    public Dictionary<ResourceType, double> ResourceAccumulators { get; } = new Dictionary<ResourceType, double>();

    // AI behavior tracking
    public Dictionary<int, int> UnitsLostToPlayer { get; set; } = new Dictionary<int, int>();
    public List<Structure> LostStructures { get; set; } = new List<Structure>();

    /// <summary>
    /// This power's feeling towards each other power, by id, 0 to 100 (Services/Relations.cs, the one place that reads
    /// and changes it): 50 and up is on that power's side, below is hostile. It replaced AggressionLevelTowardsPlayer,
    /// a revenge counter only a computer power's losses raised; losses now lower the feeling. A dictionary, so the
    /// save writes it explicitly (SaveGame "feelings"), as it does the stockpile.
    /// </summary>
    public Dictionary<int, int> Feelings { get; } = new Dictionary<int, int>();

    /// <summary>A slow change a scenario sets on this power's feeling towards another, by id (Relations.RoundPassed).
    /// Random games have none. Saved explicitly with the feelings.</summary>
    public Dictionary<int, FeelingDrift> Drift { get; } = new Dictionary<int, FeelingDrift>();

    /// <summary>The game's players, so UpdateVision can find its allies (set by Game, which owns the list). A field,
    /// not a property: the save and the self-test's GraphDump read properties, and neither should walk the game
    /// again from here.</summary>
    internal List<Player>? Peers;

    // ENN's casualty reports (Game.GatherNews): units lost and enemy units destroyed in battle, counted from the
    // battles the engine reports, a report at every Game.MilestoneStep. Not Statistics.UnitsLost: that is counted
    // only where the window resolves a fight, so the computer's fights and the playthrough would never reach one.
    // Plain ints, so saved: a load must not bring a milestone round again.
    public int BattleLosses { get; set; }
    public int BattleKills { get; set; }

    /// <summary>
    /// The powers whose forces this one's have met, for ENN's first contact (Game.GatherNews): their ids, comma
    /// separated. A string, not a set, because a plain property is saved by reflection (SaveGame) and a set would need
    /// its own code there; without saving, a load would turn an old meeting into a new "first contact".
    /// </summary>
    public string ContactedPowers { get; set; } = "";

    public bool HasContacted(int playerId) => ContactedPowers.Split(',').Contains(playerId.ToString());

    public void RecordContact(int playerId)
    {
        if (!HasContacted(playerId)) ContactedPowers = ContactedPowers.Length == 0 ? playerId.ToString() : ContactedPowers + "," + playerId;
    }


    public HashSet<OrbitType> DeployedOrbitTypes { get; set; }

    // Commander-themed city naming
    public string CommanderName { get; set; }
    public int CityNameIndex { get; set; }

    // In-transit rehome orders (units removed from source, not yet at destination)
    public List<RehomeTransitOrder> RehomeTransitOrders { get; set; } = new List<RehomeTransitOrder>();

    public Player(int id, string name, bool isAI, int startingGold = 10, int startingSteel = 0, int startingOil = 0)
    {
        PlayerId = id;
        Name = name;
        IsAI = isAI;
        Units = new List<Unit>();
        Structures = new List<Structure>();
        FogOfWar = new Dictionary<TilePosition, VisibilityLevel>();
        DeployedOrbitTypes = new HashSet<OrbitType>();
        UnitsLostToPlayer = new Dictionary<int, int>();
        LostStructures = new List<Structure>();
        HasBeenEliminated = false;
        Statistics = new GameStatistics();
        Statistics.PlayerName = name;

        // Seed every currency so the HUD/iteration always has an entry.
        foreach (var rt in ResourceRegistry.Currencies)
            Stockpile[rt] = 0;

        // Starting resources from parameters
        Gold = startingGold;
        Steel = startingSteel;
        Oil = startingOil;
    }

    public void UpdateStatistics(Map map)
    {
        int currentBases = Structures.Count(s => s is Base);
        int currentCities = Structures.Count(s => s is City);
    
        Statistics.MaxBasesOwned = Math.Max(Statistics.MaxBasesOwned, currentBases);
        Statistics.MaxCitiesOwned = Math.Max(Statistics.MaxCitiesOwned, currentCities);
    }

    public void UpdateVision(Map map)
    {
        // Reset all tiles to explored (if previously visible)
        var keysToUpdate = FogOfWar.Keys.ToList();
        foreach (var pos in keysToUpdate)
        {
            if (FogOfWar[pos] == VisibilityLevel.Visible)
                FogOfWar[pos] = VisibilityLevel.Explored;
        }

        MarkSight(map, this);

        // Allies share sight (Relations.Allied: both ways at 50 or more). What each ally sees from its own units and
        // structures, worked out afresh, never read from its fog of war: that also holds what the ally's own allies
        // show it, and passing it on would show this power the sight of a third it is not allied with.
        if (Peers != null)
            foreach (Player ally in Peers)
                if (ally != this && !ally.HasBeenEliminated && Relations.Allied(this, ally))
                    ally.MarkSight(map, this);
    }

    /// <summary>Marks visible, in <paramref name="viewer"/>'s fog of war, everything this power's own units and
    /// structures see.</summary>
    private void MarkSight(Map map, Player viewer)
    {
        // Update vision from all units
        foreach (var unit in Units)
        {
            // Skip units stored inside a structure (not deployed on the map):
            // - air units in hangars have Position (-1,-1)
            // - land/motor-pool units have a position but are not in the tile's unit list
            if (unit.Position.X < 0 || unit.Position.Y < 0)
                continue;
            if (!map.GetTile(unit.Position).Units.Contains(unit))
                continue;

            // All satellites see from orbit: no line-of-sight blocking, radius per type
            if (unit is Satellite)
                viewer.UpdateSatelliteVision(map, unit.Position, GetUnitVisionRange(unit));
            else
                viewer.UpdateVisionFromPosition(map, unit.Position, VisionRangeOf(unit));
        }

        // Update vision from all structures
        foreach (var structure in Structures)
        {
            viewer.UpdateVisionFromPosition(map, structure.Position, structure.VisionRange);
        }
    }

    // Satellites reveal a square of the given half-width centered on their position,
    // ignoring LoS. Radius comes from the satellite's VisionRadius (orbiter 10, geosync
    // 15) — previously hardcoded to 10, so the pricier geosync saw no farther.
    private void UpdateSatelliteVision(Map map, TilePosition center, int half)
    {
        for (int dx = -half; dx <= half; dx++)
            for (int dy = -half; dy <= half; dy++)
            {
                var pos = new TilePosition(center.X + dx, center.Y + dy);
                if (map.IsValidPosition(pos))
                    FogOfWar[pos] = VisibilityLevel.Visible;
            }
    }

    private void UpdateVisionFromPosition(Map map, TilePosition position, int range)
    {
        var tiles = map.GetTilesInRadius(position, range);
        foreach (var tile in tiles)
        {
            // Mountains block line of sight - only reveal tiles the viewer can actually see
            if (!map.HasLineOfSight(position, tile.Position))
                continue;

            FogOfWar[tile.Position] = VisibilityLevel.Visible;
        }
    }

    // Canonical unit vision table — used for fog of war AND for sentry/vision checks
    // in Game.cs, so a sentry can only wake on enemies the player can actually see.
    public static int GetUnitVisionRange(Unit unit)
    {
        return unit switch
        {
            Fighter => 6,
            Bomber => 6,
            Tanker => 6,
            Carrier => 5,
            Battleship => 5,
            Destroyer => 4,
            Submarine => 3,
            PatrolBoat => 4,
            Transport => 3,
            Tank => 2,
            Artillery => 2,
            AntiAircraft => 2,
            Spy => 3,
            Army => 1,
            Satellite sat => sat.VisionRadius,   // every kind carries its own; naming each left new kinds at 2
            _ => 2
        };
    }

    /// <summary>
    /// What one of this player's units sees from where it stands: the table's range, and one more for a unit on the
    /// ground, at sea or in the air inside one of its owner's comms footprints (the plan's Part 3). Fog of war, sentry
    /// wake-ups and a moving unit's stop-on-contact all ask this, so the bonus never shows a contact a sentry then
    /// ignores. A satellite gets nothing: it sees from orbit by its own radius.
    /// </summary>
    public int VisionRangeOf(Unit unit)
    {
        int range = GetUnitVisionRange(unit);
        if (unit is not Satellite && unit.OwnerId == PlayerId && CommsCovers(unit.Position)) range++;
        return range;
    }

    /// <summary>Whether <paramref name="at"/> lies within the footprint of one of this player's comms satellites that
    /// is up and on its station (the larger of the x and y gaps, as every footprint is measured). One still waiting
    /// off the map covers nothing, as a missile defence satellite there defends nothing.</summary>
    public bool CommsCovers(TilePosition at) =>
        at.X >= 0 && Units.OfType<CommsSatellite>().Any(s => s.Life > 0 && s.Position.X >= 0
            && Math.Max(Math.Abs(s.Position.X - at.X), Math.Abs(s.Position.Y - at.Y)) <= CommsSatellite.FootprintRadius);

    public void CalculateResourceIncome(Map map, double multiplier = 1.0)
    {
        var rates = GetResourceIncome(map);
        foreach (var kv in rates)
        {
            double earned = kv.Value * multiplier;
            if (earned == 0) continue;

            // Accumulate fractional amounts; commit whole units to the stockpile each turn.
            double acc = (ResourceAccumulators.TryGetValue(kv.Key, out var prev) ? prev : 0) + earned;
            int toAdd = (int)Math.Floor(acc);
            ResourceAccumulators[kv.Key] = acc - toAdd;
            if (toAdd > 0) AddResource(kv.Key, toAdd);
        }
    }

    // Income rates per resource this turn (may be fractional for resources like Uranium): the sum of
    // what each of the player's structures yields (StructureYields), counting only what is not stopped.
    public Dictionary<ResourceType, double> GetResourceIncome(Map map)
    {
        var income = new Dictionary<ResourceType, double>();
        foreach (var rt in ResourceRegistry.Currencies)
            income[rt] = 0;

        foreach (var structure in Structures)
            foreach (StructureYield yield in StructureYields(structure, map))
                if (yield.Stopped == null)
                    income[yield.Resource] += yield.PerTurn;

        return income;
    }

    /// <summary>
    /// What one of this player's structures yields each turn, and why any of it is not being paid. The one
    /// place for these rules: income adds up the paying lines, and the structure panel shows every line.
    /// - A city makes 3 gold, a base 1, each plus its Treasury bonus.
    /// - A city or base standing on a steel, oil or uranium tile is paid that tile's yield, the same as a mine
    ///   there would be: the resource is under the walls, so there is no supply line to cut. Before this a
    ///   resource under a city or base was simply lost, because a mine cannot be built on an occupied tile.
    /// - A mine pays while its supply line is connected and the city or base at the end of it is not besieged.
    /// - Full siege stops everything a city or base makes, its own tile's resource included.
    /// - Uranium needs High Technology, as mining it does; until then it is not listed at all, because the
    ///   player cannot see uranium on the map either.
    /// </summary>
    public List<StructureYield> StructureYields(Structure structure, Map map)
    {
        var yields = new List<StructureYield>();
        string? sieged = structure.IsUnderFullSiege ? "under full siege" : null;

        if (structure is City || structure is Base)
        {
            yields.Add(new StructureYield(ResourceType.Gold, (structure is City ? 3 : 1) + structure.GoldBonus, sieged));

            Tile? ground = map.GetTile(structure.Position);
            ResourceType found = ground?.Resource ?? ResourceType.None;
            if (ResourceRegistry.IsMineable(found) && (found != ResourceType.Uranium || HasHighTechnology))
                yields.Add(new StructureYield(found, ResourceRegistry.Get(found).YieldPerTurn, sieged));
        }
        else if (structure is Mine mine)
        {
            string? stopped = !mine.IsConnected ? "supply line cut" : null;
            if (stopped == null && mine.SupplyPath != null && mine.SupplyPath.Count > 0)
            {
                var destTile = map.GetTile(mine.SupplyPath[mine.SupplyPath.Count - 1]);
                if (destTile?.Structure != null && destTile.Structure.IsUnderFullSiege)
                    stopped = "the city or base it supplies is under full siege";
            }
            yields.Add(new StructureYield(mine.Resource, ResourceRegistry.Get(mine.Resource).YieldPerTurn, stopped));
        }
        return yields;
    }

    public bool CanDeployOrbitingSatellite(OrbitType orbitType)
    {
        return !DeployedOrbitTypes.Contains(orbitType);
    }

    public void RegisterOrbitingSatellite(OrbitType orbitType)
    {
        DeployedOrbitTypes.Add(orbitType);
    }

    public void UnregisterOrbitingSatellite(OrbitType orbitType)
    {
        DeployedOrbitTypes.Remove(orbitType);
    }

    public void RecordUnitLoss(int killerPlayerId)
    {
        if (!UnitsLostToPlayer.ContainsKey(killerPlayerId))
        {
            UnitsLostToPlayer[killerPlayerId] = 0;
        }
        UnitsLostToPlayer[killerPlayerId]++;
    
        // Track statistics
        Statistics.UnitsLost++;
        // No revenge counter here any more: the fight that cost the unit has already lowered this power's feeling
        // towards the killer (Relations.Attacked, from Game.CalculateCombat)
    }

    public void RecordStructureLoss(Structure structure)
    {
        LostStructures.Add(structure);
        Statistics.StructuresLost++;
    }

    public void RecordEnemyKill()
    {
        Statistics.EnemyUnitsDestroyed++;
    }

    public void RecordStructureCapture()
    {
        Statistics.StructuresCaptured++;
    }

}

/// <summary>One resource a structure yields each turn. <see cref="Stopped"/> says why it is not being paid
/// (siege, a cut supply line), or is null when it is.</summary>
public record StructureYield(ResourceType Resource, double PerTurn, string? Stopped);

/// <summary>A drift a scenario sets on one feeling: <see cref="Amount"/> (negative to cool) every <see cref="Every"/>
/// rounds, "-1 every 4 rounds" (Relations.RoundPassed).</summary>
public record struct FeelingDrift(int Amount, int Every);
