using System.Collections.Generic;

/// <summary>
/// A shuttle (the plan's Part 1): built at a city and kept in its motor pool, it carries up to Capacity land units
/// up to its owner's orbital station (Game.LaunchShuttle) and later lands them anywhere on the map
/// (Game.DropShuttle), and is lost doing it. It never moves over the ground, so it can stand on no terrain, and it is
/// not a defender: a city's garrison bonus does not count it.
/// </summary>
public class Shuttle : Unit
{
    /// <summary>Land units a shuttle carries: two. The plan's number.</summary>
    public const int Capacity = 2;

    /// <summary>The troops aboard, each with CarriedBy = this shuttle. Saved as references (SaveGame "cargo").</summary>
    public List<LandUnit> Cargo { get; set; } = new List<LandUnit>();

    public Shuttle()
    {
        MaxMovementPoints = 0; // it flies only by launch and drop, never across the map
        MovementPoints = 0;
        MaxLife = 1;
        Life = 1;
        Attack = 0;
        Defense = 0;
    }

    public override bool CanMoveOn(TerrainType terrain) => false;
}
