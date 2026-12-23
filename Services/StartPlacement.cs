using System;
using System.Collections.Generic;
using System.Linq;

namespace EmpireGame
{
    /// <summary>
    /// Where powers start, and the coast: the parts of map setup that the random generator (MainWindow.GenerateMap) and
    /// the scenario importer (ScenarioBuilder) share. They were private to MainWindow until scenarios needed them (the
    /// plan's Part 3): a scenario's map comes from its file, but its coastal water is worked out by the same rule, and a
    /// power with "start: random" is given the same start as a random game's (a city, two armies and a tank) by the same
    /// spacing logic.
    ///
    /// The code is MainWindow's, moved unchanged, with the same draws from the generator in the same order: every seed
    /// must still give the map it always gave (the self-test's "A map seed gives the same map again" and the preview
    /// stills check it). Anything only a scenario needs (a region to start in, keeping off squares that already hold
    /// units) comes in through an optional <c>allowed</c> test that random games never pass, rather than by changing
    /// what the shared filters accept: one more condition there changes how many candidates there are, and so which
    /// one the seed picks, on every map.
    /// </summary>
    public static class StartPlacement
    {
        /// <summary>Ocean touching land, sideways or corner to corner, becomes coastal water.</summary>
        public static void MarkCoastalWater(Map map)
        {
            for (int x = 0; x < map.Width; x++)
            {
                for (int y = 0; y < map.Height; y++)
                {
                    TilePosition pos = new TilePosition(x, y);
                    Tile tile = map.GetTile(pos);

                    if (tile.Terrain == TerrainType.Ocean)
                    {
                        // Check if adjacent to land
                        bool adjacentToLand = false;

                        for (int dx = -1; dx <= 1; dx++)
                        {
                            for (int dy = -1; dy <= 1; dy++)
                            {
                                if (dx == 0 && dy == 0) continue;

                                TilePosition neighborPos = new TilePosition(x + dx, y + dy);
                                if (map.IsValidPosition(neighborPos))
                                {
                                    Tile neighbor = map.GetTile(neighborPos);
                                    if (neighbor.Terrain != TerrainType.Ocean &&
                                        neighbor.Terrain != TerrainType.CoastalWater)
                                    {
                                        adjacentToLand = true;
                                        break;
                                    }
                                }
                            }
                            if (adjacentToLand) break;
                        }

                        if (adjacentToLand)
                            tile.Terrain = TerrainType.CoastalWater;
                    }
                }
            }
        }

        /// <summary>A random game's starts: every player, near the largest land-mass centres that keep their distance.</summary>
        public static void PlacePlayerStartingPositions(Game game, List<TilePosition> continentCenters, Random rand)
        {
            // Find the largest continents for player placement
            List<(TilePosition center, int size)> continentSizes = new List<(TilePosition, int)>();

            foreach (TilePosition center in continentCenters)
            {
                int size = MeasureContinentSize(game.Map, center);
                continentSizes.Add((center, size));
            }

            // Sort by size, largest first
            continentSizes.Sort((a, b) => b.size.CompareTo(a.size));

            // Place each player on a different large continent if possible
            // How far apart starts should be, in tiles (the larger of the x and y gaps). The
            // land-mass centres are only a first choice: on a small map they can sit next to
            // each other, or on one merged land mass, and placing a player at each put
            // starting cities side by side - sometimes on the same tile, where the second
            // replaced the first on the map.
            int wantedSpacing = WantedSpacing(game.Map, game.Players.Count);
            var starts = new List<TilePosition>();
            var unusedCentres = continentSizes.Select(c => c.center).ToList();

            for (int i = 0; i < game.Players.Count; i++)
            {
                TilePosition? chosen = null;

                // First choice: a spot near the largest land-mass centre not yet used that
                // keeps its distance from the players already placed.
                foreach (TilePosition centre in unusedCentres.ToList())
                {
                    TilePosition candidate = FindSuitableStartingPosition(game, centre, rand);
                    if (IsFreeStart(game.Map, candidate) && DistanceToNearest(candidate, starts) >= wantedSpacing)
                    {
                        chosen = candidate;
                        unusedCentres.Remove(centre);
                        break;
                    }
                }

                // Otherwise: the free land tile farthest from everyone already placed.
                TilePosition startPos = chosen ?? FindFarthestLandPosition(game, starts, rand);
                starts.Add(startPos);

                FoundStart(game, i, startPos, rand);
            }
        }

        /// <summary>How far apart starts should be, in tiles (the larger of the x and y gaps), for this many powers.</summary>
        public static int WantedSpacing(Map map, int powers)
        {
            int playersPerSide = (int)Math.Ceiling(Math.Sqrt(powers));
            return Math.Max(6, Math.Min(map.Width, map.Height) / (playersPerSide * 2));
        }

        /// <summary>
        /// The standard start at <paramref name="startPos"/>: a city, and two armies and a tank around it, whose home it
        /// is. Returns the city.
        /// </summary>
        public static City FoundStart(Game game, int playerId, TilePosition startPos, Random rand)
        {
            // Create starting City
            City cityStructure = (City)game.CreateStructure(typeof(City), startPos, playerId);

            game.Players[playerId].Structures.Add(cityStructure);
            game.Map.GetTile(startPos).Structure = cityStructure;
            game.Map.GetTile(startPos).OwnerId = playerId;

            // Add starting units around the base
            PlaceStartingUnits(game, playerId, startPos, rand);

            // The starting city is their home: it keeps 3 armies and a machine for
            // nothing (Upkeep), which is exactly the force a player starts with
            foreach (Unit starter in game.Players[playerId].Units)
                starter.HomeStructureId = cityStructure.StructureId;
            return cityStructure;
        }

        private static int MeasureContinentSize(Map map, TilePosition start)
        {
            // Flood fill to measure continent size
            Queue<TilePosition> queue = new Queue<TilePosition>();
            HashSet<TilePosition> visited = new HashSet<TilePosition>();

            queue.Enqueue(start);
            visited.Add(start);
            int size = 0;

            while (queue.Count > 0)
            {
                TilePosition current = queue.Dequeue();
                Tile? tile = map.GetTile(current);

                if (tile != null && tile.Terrain != TerrainType.Ocean &&
                    tile.Terrain != TerrainType.CoastalWater)
                {
                    size++;

                    // Add neighbors
                    int[] dx = { -1, 0, 1, 0 };
                    int[] dy = { 0, 1, 0, -1 };

                    for (int i = 0; i < 4; i++)
                    {
                        TilePosition neighborPos = new TilePosition(current.X + dx[i], current.Y + dy[i]);
                        if (map.IsValidPosition(neighborPos) && !visited.Contains(neighborPos))
                        {
                            visited.Add(neighborPos);
                            queue.Enqueue(neighborPos);
                        }
                    }
                }
            }

            return size;
        }

        /// <summary>Dry land with no structure on it.</summary>
        public static bool IsFreeStart(Map map, TilePosition position)
        {
            Tile tile = map.GetTile(position);
            return tile != null && tile.Structure == null
                && tile.Terrain != TerrainType.Ocean && tile.Terrain != TerrainType.CoastalWater;
        }

        /// <summary>Tiles to the nearest of the given positions (larger of the x and y gaps); int.MaxValue when there are none yet.</summary>
        public static int DistanceToNearest(TilePosition position, List<TilePosition> others)
        {
            int nearest = int.MaxValue;
            foreach (TilePosition other in others)
                nearest = Math.Min(nearest, Math.Max(Math.Abs(position.X - other.X), Math.Abs(position.Y - other.Y)));
            return nearest;
        }

        /// <summary>
        /// A scenario's random start (ScenarioBuilder): a free square <paramref name="allowed"/> accepts (inside the
        /// power's region, with no units on it) at least <paramref name="spacing"/> from every holding already on the
        /// map, picked by the seed among all such squares; open ground (plains, land) first, as a random game prefers.
        /// Only when nothing keeps that distance, the square farthest from them all. Null when no square is allowed.
        /// Not the random game's FindFarthestLandPosition alone: on a fixed map the farthest square is nearly always the
        /// same one, so every seed would give the same start.
        /// </summary>
        public static TilePosition? ChooseScenarioStart(Game game, List<TilePosition> taken, int spacing, Random rand, Func<TilePosition, bool> allowed)
        {
            foreach (bool openGroundOnly in new[] { true, false })
            {
                var spaced = new List<TilePosition>();
                for (int y = 0; y < game.Map.Height; y++)
                    for (int x = 0; x < game.Map.Width; x++)
                    {
                        var position = new TilePosition(x, y);
                        if (!IsFreeStart(game.Map, position) || !allowed(position)) continue;
                        TerrainType terrain = game.Map.GetTile(position).Terrain;
                        if (openGroundOnly && terrain != TerrainType.Plains && terrain != TerrainType.Land) continue;
                        if (DistanceToNearest(position, taken) >= spacing) spaced.Add(position);
                    }
                if (spaced.Count > 0) return spaced[rand.Next(spaced.Count)];
            }

            var best = new List<TilePosition>();
            int bestDistance = -1;
            for (int y = 0; y < game.Map.Height; y++)
                for (int x = 0; x < game.Map.Width; x++)
                {
                    var position = new TilePosition(x, y);
                    if (!IsFreeStart(game.Map, position) || !allowed(position)) continue;
                    int distance = DistanceToNearest(position, taken);
                    if (distance > bestDistance) { bestDistance = distance; best.Clear(); }
                    if (distance == bestDistance) best.Add(position);
                }
            return best.Count > 0 ? best[rand.Next(best.Count)] : null;
        }

        // The free tile that is farthest from every start already placed. Open ground
        // (plains, land) is preferred; forest, hills and mountain are used only if there is
        // no open ground at all.
        private static TilePosition FindFarthestLandPosition(Game game, List<TilePosition> starts, Random rand)
        {
            if (starts.Count == 0)
                return FindAnyLandPosition(game, rand);

            var best = new List<TilePosition>();
            int bestDistance = -1;
            foreach (bool openGroundOnly in new[] { true, false })
            {
                for (int x = 1; x < game.Map.Width - 1; x++)
                {
                    for (int y = 1; y < game.Map.Height - 1; y++)
                    {
                        var position = new TilePosition(x, y);
                        if (!IsFreeStart(game.Map, position)) continue;

                        TerrainType terrain = game.Map.GetTile(position).Terrain;
                        if (openGroundOnly && terrain != TerrainType.Plains && terrain != TerrainType.Land) continue;

                        int distance = DistanceToNearest(position, starts);
                        if (distance > bestDistance) { bestDistance = distance; best.Clear(); }
                        if (distance == bestDistance) best.Add(position);
                    }
                }
                if (best.Count > 0) break;
            }

            return best.Count > 0 ? best[rand.Next(best.Count)] : FindAnyLandPosition(game, rand);
        }

        private static TilePosition FindSuitableStartingPosition(Game game, TilePosition nearCenter, Random rand)
        {
            // Try to find plains or land near the continent center
            for (int radius = 0; radius < 30; radius++)
            {
                List<TilePosition> candidates = new List<TilePosition>();

                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        int x = nearCenter.X + dx;
                        int y = nearCenter.Y + dy;
                        TilePosition pos = new TilePosition(x, y);

                        if (game.Map.IsValidPosition(pos))
                        {
                            Tile tile = game.Map.GetTile(pos);
                            // Only accept plains or land (not forest, hills, mountains, or water),
                            // and never a tile that already holds a city
                            if (tile.Structure == null && (tile.Terrain == TerrainType.Plains || tile.Terrain == TerrainType.Land))
                            {
                                candidates.Add(pos);
                            }
                        }
                    }
                }

                if (candidates.Count > 0)
                {
                    return candidates[rand.Next(candidates.Count)];
                }
            }
            // Fallback - find ANY land position
            return FindAnyLandPosition(game, rand);
        }

        private static TilePosition FindAnyLandPosition(Game game, Random rand)
        {
            List<TilePosition> landPositions = new List<TilePosition>();

            for (int x = 10; x < game.Map.Width - 10; x += 5)
            {
                for (int y = 10; y < game.Map.Height - 10; y += 5)
                {
                    TilePosition pos = new TilePosition(x, y);
                    Tile tile = game.Map.GetTile(pos);

                    // Never hand out a tile that already holds a structure: a second
                    // starting city there overwrote the first on the map, leaving its
                    // owner with a city nobody could see, attack or capture.
                    if (tile.Structure == null &&
                        (tile.Terrain == TerrainType.Plains ||
                         tile.Terrain == TerrainType.Land ||
                         tile.Terrain == TerrainType.Forest))
                    {
                        landPositions.Add(pos);
                    }
                }
            }

            if (landPositions.Count > 0)
            {
                // Prefer tiles with some room from the cities already placed.
                var existing = game.Players.SelectMany(p => p.Structures).Select(s => s.Position).ToList();
                var spaced = landPositions
                    .Where(p => existing.All(e => Math.Max(Math.Abs(e.X - p.X), Math.Abs(e.Y - p.Y)) >= 8))
                    .ToList();
                var pool = spaced.Count > 0 ? spaced : landPositions;
                return pool[rand.Next(pool.Count)];
            }

            // Last resort: any free dry tile at all, then the map centre.
            for (int x = 0; x < game.Map.Width; x++)
            {
                for (int y = 0; y < game.Map.Height; y++)
                {
                    Tile tile = game.Map.GetTile(new TilePosition(x, y));
                    if (tile.Structure == null &&
                        tile.Terrain != TerrainType.Ocean && tile.Terrain != TerrainType.CoastalWater)
                    {
                        return tile.Position;
                    }
                }
            }
            return new TilePosition(game.Map.Width / 2, game.Map.Height / 2);
        }

        /// <summary>Two armies and a tank on walkable land within three squares of the start, shuffled by the seed.</summary>
        public static void PlaceStartingUnits(Game game, int playerId, TilePosition basePos, Random rand)
        {
            // Place 2 armies and 1 tank near the base
            List<TilePosition> positions = new List<TilePosition>();

            for (int dx = -3; dx <= 3; dx++)
            {
                for (int dy = -3; dy <= 3; dy++)
                {
                    if (dx == 0 && dy == 0) continue; // Skip base position

                    TilePosition pos = new TilePosition(basePos.X + dx, basePos.Y + dy);
                    if (game.Map.IsValidPosition(pos))
                    {
                        Tile tile = game.Map.GetTile(pos);
                        // Only place units on walkable land
                        if ((tile.Terrain == TerrainType.Land ||
                             tile.Terrain == TerrainType.Plains ||
                             tile.Terrain == TerrainType.Forest ||
                             tile.Terrain == TerrainType.Hills) &&
                            tile.Structure == null &&
                            tile.Units.Count == 0)
                        {
                            positions.Add(pos);
                        }
                    }
                }
            }

            if (positions.Count >= 3)
            {
                // Shuffle positions
                for (int i = positions.Count - 1; i > 0; i--)
                {
                    int j = rand.Next(i + 1);
                    TilePosition temp = positions[i];
                    positions[i] = positions[j];
                    positions[j] = temp;
                }

                // Place 2 armies
                for (int i = 0; i < 2 && i < positions.Count; i++)
                {
                    Army army = new Army { UnitId = game.NextUnitId(), Position = positions[i], OwnerId = playerId };
                    game.Players[playerId].Units.Add(army);
                    game.Map.GetTile(positions[i]).Units.Add(army);
                }

                // Place 1 tank
                if (positions.Count > 2)
                {
                    Tank tank = new Tank { UnitId = game.NextUnitId(), Position = positions[2], OwnerId = playerId };
                    game.Players[playerId].Units.Add(tank);
                    game.Map.GetTile(positions[2]).Units.Add(tank);
                }
            }
        }
    }
}
