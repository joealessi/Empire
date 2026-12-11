public abstract class Satellite : Unit
{
    /// <summary>Rounds a satellite stays up after its launch round, by kind; at 0 it falls out of orbit
    /// (Game.Crash). A Satellite Repair Mission adds to it. The user's numbers: re-launching is part of the game.</summary>
    public const int LifetimeOrbiting = 25, LifetimeASAT = 15, LifetimeGeosynchronous = 40;

    /// <summary>The owner is warned when this many rounds are left: enough to build a repair mission (40
    /// production points, five rounds at a city) before it falls. It was 3, too late to do anything about.</summary>
    public const int LowWarning = 6;

    public int VisionRadius { get; set; }

    /// <summary>Rounds left in orbit. Counted down at the start of each round's satellite step.</summary>
    public int TurnsToLive { get; set; }

    /// <summary>With High Technology 2, a tile on the satellite's flight path where it is brought down on
    /// purpose (Game.SetCrashTarget). Null: it falls wherever it is when its time runs out.</summary>
    public TilePosition? CrashTarget { get; set; }

    /// <summary>"Orbiting Satellite", not "OrbitingSatellite"; "ASAT Satellite", not "ASATSatellite".</summary>
    public string DisplayName => System.Text.RegularExpressions.Regex.Replace(GetName(), "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");

    public override bool CanMoveOn(TerrainType terrain)
    {
        return true; // Satellites can move anywhere
    }
}