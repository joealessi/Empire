using System.Collections.Generic;

/// <summary>
/// A crewed station in orbit, the space-based base of the plan's Part 1. It goes round an orbit chosen when it is
/// ordered (OrbitingSatellite.StepsPerRound squares a round, by the same step: Game.MoveAlongOrbit), but it is not an
/// OrbitingSatellite: those four orbit slots are the satellites' (Player.DeployedOrbitTypes), and a station on one must
/// not stop its owner putting a satellite there. One per player (Game.HasOrQueuedStation).
///
/// Cities build shuttles that carry troops up and dock here (Game.LaunchShuttle); the troops wait aboard until the
/// player drops them anywhere on the map (Game.DropShuttle). A docked shuttle has CarriedBy = this station and its
/// cargo CarriedBy = the shuttle, all off the map at (-1,-1) and still in their owner's Units. When the station is
/// lost (a fall or an ASAT), everything docked goes with it (Game.PurgeLostCargo).
/// </summary>
public class OrbitalStation : Satellite
{
    /// <summary>Shuttles that can be docked at once: three, so six troops. The plan's number.</summary>
    public const int DockCapacity = 3;

    public OrbitType Orbit { get; set; }

    /// <summary>Shuttles docked here, each with its cargo aboard. Saved as references (SaveGame "docked").</summary>
    public List<Shuttle> Docked { get; set; } = new List<Shuttle>();

    public int FreeDocks => DockCapacity - Docked.Count;

    public OrbitalStation()
    {
        MaxMovementPoints = 0; // it follows its orbit, as an orbiting satellite does
        MovementPoints = MaxMovementPoints;
        MaxLife = 1;
        Life = MaxLife;
        Attack = 0;
        Defense = 0;
        VisionRadius = 8;
        TurnsToLive = LifetimeOrbitalStation;
        Orbit = OrbitType.Polar;
    }

    public TilePosition GetNextOrbitPosition(Map map) => OrbitingSatellite.NextOnOrbit(Orbit, Position, map);
}
