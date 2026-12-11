/// <summary>
/// A communications satellite (the plan's Part 3): held over one square, it will keep its owner's supply lines
/// beneath it from being cut by sappers and give its owner's units there one more square of sight. For now a
/// stub, so the shared pieces can know it; it is not buildable until Part 3 gives it its rules.
/// </summary>
public class CommsSatellite : Satellite
{
    /// <summary>The squares round its station that it covers (the larger of the x and y gaps). The plan's number.</summary>
    public const int FootprintRadius = 10;

    public CommsSatellite()
    {
        MaxMovementPoints = 0; // stationary
        MovementPoints = MaxMovementPoints;
        MaxLife = 1;
        Life = MaxLife;
        Attack = 0;
        Defense = 0;
        VisionRadius = 10;
        TurnsToLive = LifetimeComms;
    }

    public override bool HoldsStation => true;
}
