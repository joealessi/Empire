/// <summary>
/// A communications satellite (the plan's Part 3): held over one square, it keeps its owner's supply lines within
/// its footprint from being cut by sappers (Game.SupplyBlocker) and gives its owner's units standing there one more
/// square of sight (Player.VisionRangeOf). Both ask Player.CommsCovers. Like the geosynchronous satellite it waits off
/// the map once built until its owner chooses its station, and covers nothing until then.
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
