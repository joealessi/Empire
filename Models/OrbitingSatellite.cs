public class OrbitingSatellite : Satellite
{
    /// <summary>Tiles an orbiting satellite moves each round. It was 1: a satellite took a hundred rounds to
    /// cross a large map and looked parked. The window replays the steps (Game.SatelliteMoves).</summary>
    public const int StepsPerRound = 10;

    public OrbitType Orbit { get; set; }

    public OrbitingSatellite()
    {
        MaxMovementPoints = 0; // Moves automatically
        MovementPoints = MaxMovementPoints;
        MaxLife = 1;
        Life = MaxLife;
        Attack = 0;
        Defense = 0;
        VisionRadius = 10;
        TurnsToLive = LifetimeOrbiting;
        Orbit = OrbitType.Polar;
    }

    public TilePosition GetNextOrbitPosition(Map map) => NextOnOrbit(Orbit, Position, map);

    /// <summary>The square after <paramref name="at"/> on <paramref name="orbit"/>. Static, so that the orbital
    /// station, which follows an orbit without being an OrbitingSatellite (it must not take one of the four orbit
    /// slots), moves by the same rule.</summary>
    public static TilePosition NextOnOrbit(OrbitType orbit, TilePosition at, Map map)
    {
        int nextX = at.X;
        int nextY = at.Y;

        switch (orbit)
        {
            case OrbitType.Horizontal:
                nextX++;
                if (nextX >= map.Width)
                    nextX = 0;
                break;

            case OrbitType.Vertical:
                nextY++;
                if (nextY >= map.Height)
                    nextY = 0;
                break;

            case OrbitType.RightDiagonal:
                nextX++;
                nextY++;
                if (nextX >= map.Width)
                    nextX = 0;
                if (nextY >= map.Height)
                    nextY = 0;
                break;

            case OrbitType.LeftDiagonal:
                nextX--;
                nextY++;
                if (nextX < 0)
                    nextX = map.Width - 1;
                if (nextY >= map.Height)
                    nextY = 0;
                break;

            case OrbitType.Polar:
                // Polar orbit goes vertically
                nextY++;
                if (nextY >= map.Height)
                {
                    nextY = 0;
                    nextX++;
                    if (nextX >= map.Width)
                        nextX = 0;
                }
                break;
        }

        return new TilePosition(nextX, nextY);
    }
}