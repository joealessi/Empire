/// <summary>
/// A nuclear intercontinental missile (the plan's Part 2): kept in a city or base's motor pool and fired at a
/// square in range, never moved over the ground, so it can stand on no terrain. Unarmed in the ordinary sense
/// (Attack 0): it strikes through its own rule, not through combat. For now a stub, so the shared pieces can know
/// it; it is not buildable until Part 2.
/// </summary>
public class ICBM : Unit
{
    public ICBM()
    {
        MaxMovementPoints = 0; // it is fired, not moved
        MovementPoints = 0;
        MaxLife = 1;
        Life = 1;
        Attack = 0;
        Defense = 0;
    }

    public override bool CanMoveOn(TerrainType terrain) => false;
}
