/// <summary>
/// A missile defence satellite (the plan's Part 2): held over one square, it rolls to stop every enemy ICBM aimed
/// inside its footprint (Game.FireICBM). Like the geosynchronous satellite it waits off the map once built until its
/// owner chooses its station. ASATs can kill it like any satellite.
/// </summary>
public class MissileDefenceSatellite : Satellite
{
    /// <summary>The squares round its station that it covers (the larger of the x and y gaps). The plan's number.</summary>
    public const int FootprintRadius = 12;

    /// <summary>The chance it stops a missile aimed inside its footprint. Higher than a city's own defences (50%)
    /// because it costs uranium, lives 40 rounds and covers a 25-square box; a starting number from the plan.</summary>
    public const double InterceptChance = 0.70;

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
