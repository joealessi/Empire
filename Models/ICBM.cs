/// <summary>
/// A nuclear intercontinental missile (the plan's Part 2): built at a city or base with High Technology, kept in its
/// motor pool and fired from there at any square within Range (Game.FireICBM). It never moves over the ground, so it
/// can stand on no terrain, and it is no garrison. Unarmed in the ordinary sense (Attack 0): it strikes through its
/// own rule, the hydrogen bomb's hit on the target square and a crash's blast round it, not through combat.
/// </summary>
public class ICBM : Unit
{
    /// <summary>How far it reaches from the structure that fires it: the larger of the x and y gaps. The plan's
    /// number; most of a 50-square map from the middle, so where it is kept still matters.</summary>
    public const int Range = 30;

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
