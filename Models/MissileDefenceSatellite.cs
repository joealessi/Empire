/// <summary>
/// A missile defence satellite (the plan's Part 2): held over one square, it will try to stop enemy ICBMs aimed
/// inside its footprint. ASATs can kill it like any satellite. For now a stub, so the shared pieces can know it;
/// it is not buildable until Part 2 gives it its rules.
/// </summary>
public class MissileDefenceSatellite : Satellite
{
    /// <summary>The squares round its station that it covers (the larger of the x and y gaps). The plan's number.</summary>
    public const int FootprintRadius = 12;

    public MissileDefenceSatellite()
    {
        MaxMovementPoints = 0; // stationary
        MovementPoints = MaxMovementPoints;
        MaxLife = 1;
        Life = MaxLife;
        Attack = 0;
        Defense = 0;
        VisionRadius = 6;
        TurnsToLive = LifetimeMissileDefence;
    }

    public override bool HoldsStation => true;
}
