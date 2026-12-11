/// <summary>
/// A rocket that carries a repair crew to one of its owner's satellites and adds rounds to its life in orbit
/// (Game.RepairRoundsFor: 5, or 7 with High Technology 2). It is built like a unit so that it can sit in a
/// production queue and be saved with it, but it never becomes one: Game.ProcessProduction hands a finished
/// mission to Game.CompleteRepairMission instead of putting a unit on the map.
/// </summary>
public sealed class SatelliteRepairMission : Unit
{
    public SatelliteRepairMission()
    {
        MaxMovementPoints = 0;
        MovementPoints = 0;
        MaxLife = 1;
        Life = 1;
    }

    public override bool CanMoveOn(TerrainType terrain) => false;
}
