using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

/// <summary>
/// Roads and highways, the network an empire gets with the Roads civic upgrade (and Highways after it).
///
/// What is laid: the player's cities and bases (not mines) are joined by the cheapest set of links that
/// reaches them all, a minimum spanning tree over the cost of the cheapest land path between each pair.
/// Joining every pair was considered and refused: on a large empire it criss-crosses the map with dozens of
/// overlapping roads. The path cost is the terrain's own (plains 1 up to mountains 3), so roads follow easy
/// ground; they cross bridges, never open water, and never an enemy's structure. Links that run together
/// share tiles. A link whose ends are more than <see cref="HighwayDistance"/> squares apart (the larger of the
/// x and y gaps) is a highway once the owner has Highways.
///
/// Who uses it: only the owner's land units. On their own road they pay <see cref="RoadCost"/> whatever the
/// terrain, <see cref="HighwayCost"/> on a highway, and vehicles may cross mountains (Tile.GetMovementCost,
/// Tile.CanUnitEnter). An invader crosses the same ground at the terrain's price, so roads never speed an
/// attack on the empire that built them.
///
/// A tile carries one empire's road (Tile.RoadOwnerId). Where two networks would cross, the player first in
/// turn order keeps the tile and the other's road passes over it unmarked.
///
/// When it is laid: <see cref="Update"/>, once a round in Game.ProcessTurnMechanics (the one place that sees
/// every new base, capture and loss) and straight after either upgrade is bought. It relays the roads only
/// when some player's cities and bases or upgrades have changed, and then relays every player's, in turn order,
/// so a captured city's roads pass to the new owner if they have Roads and vanish if not.
/// </summary>
public static class Roads
{
    public const int HighwayDistance = 15;
    public const double RoadCost = 1.0, HighwayCost = 0.75;

    /// <summary>The cheapest a land step can cost anywhere: what path finding may assume per tile.</summary>
    public const double CheapestStep = HighwayCost;

    // What the roads were last laid for, per game: changing nothing changes no road
    private static readonly ConditionalWeakTable<Game, string> laidFor = new ConditionalWeakTable<Game, string>();

    private static string Signature(Game game) => string.Join("|", game.Players.Select(p =>
        $"{p.PlayerId}:{(p.HasRoads ? 1 : 0)}{(p.HasHighways ? 1 : 0)}:" +
        string.Join(",", Nodes(p).Select(s => $"{s.Position.X}.{s.Position.Y}").OrderBy(k => k, StringComparer.Ordinal))));

    private static List<Structure> Nodes(Player player) =>
        player.Structures.Where(s => (s is City || s is Base) && s.Position.X >= 0).ToList();

    /// <summary>Lays every player's roads again if anything they depend on has changed since last time.</summary>
    public static void Update(Game game, bool force = false)
    {
        string now = Signature(game);
        if (!force && laidFor.TryGetValue(game, out string? before) && before == now) return;
        laidFor.AddOrUpdate(game, now);

        Map map = game.Map;
        for (int x = 0; x < map.Width; x++)
            for (int y = 0; y < map.Height; y++)
            {
                Tile tile = map.GetTile(new TilePosition(x, y));
                tile.RoadOwnerId = -1;
                tile.IsHighway = false;
            }
        foreach (Player player in game.Players)
            if (player.HasRoads && !player.HasBeenEliminated)
                Lay(game, player);
        map.RefreshRoadSummary();
    }

    private sealed class Link
    {
        public int A, B;
        public double Cost;
        public List<TilePosition> Path = new List<TilePosition>();
    }

    private static void Lay(Game game, Player player)
    {
        List<Structure> nodes = Nodes(player);
        if (nodes.Count < 2) return;

        // The cheapest land path from each city or base to every other (Dijkstra from each)
        var links = new List<Link>();
        for (int i = 0; i < nodes.Count; i++)
        {
            var (cost, previous) = Cheapest(game.Map, nodes[i].Position, player.PlayerId);
            for (int j = i + 1; j < nodes.Count; j++)
            {
                TilePosition goal = nodes[j].Position;
                if (!cost.TryGetValue(goal, out double total)) continue;   // another land mass: no road
                var path = new List<TilePosition> { goal };
                while (!path[^1].Equals(nodes[i].Position)) path.Add(previous[path[^1]]);
                path.Reverse();
                links.Add(new Link { A = i, B = j, Cost = total, Path = path });
            }
        }

        // Kruskal: cheapest links first, each kept only if it joins two parts not yet joined
        var part = Enumerable.Range(0, nodes.Count).ToArray();
        int Root(int n) { while (part[n] != n) n = part[n] = part[part[n]]; return n; }
        foreach (Link link in links.OrderBy(l => l.Cost).ThenBy(l => l.A).ThenBy(l => l.B))
        {
            int a = Root(link.A), b = Root(link.B);
            if (a == b) continue;
            part[a] = b;

            TilePosition from = nodes[link.A].Position, to = nodes[link.B].Position;
            bool highway = player.HasHighways && Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y)) > HighwayDistance;
            foreach (TilePosition step in link.Path)
            {
                Tile tile = game.Map.GetTile(step);
                if (tile.RoadOwnerId >= 0 && tile.RoadOwnerId != player.PlayerId) continue;   // another empire's first
                tile.RoadOwnerId = player.PlayerId;
                tile.IsHighway |= highway;
            }
        }
    }

    /// <summary>Whether a road for this player may be laid across the tile, and what crossing it costs to plan.</summary>
    private static double LayingCost(Tile tile, int ownerId)
    {
        if (tile.Structure != null && tile.Structure.OwnerId != ownerId) return double.MaxValue;
        bool water = tile.Terrain == TerrainType.Ocean || tile.Terrain == TerrainType.CoastalWater;
        if (water) return tile.HasBridge ? 1.0 : double.MaxValue;
        return tile.TerrainCost;
    }

    private static (Dictionary<TilePosition, double> cost, Dictionary<TilePosition, TilePosition> previous)
        Cheapest(Map map, TilePosition start, int ownerId)
    {
        var cost = new Dictionary<TilePosition, double> { [start] = 0 };
        var previous = new Dictionary<TilePosition, TilePosition>();
        var queue = new PriorityQueue<TilePosition, double>();
        queue.Enqueue(start, 0);
        var done = new HashSet<TilePosition>();
        while (queue.TryDequeue(out TilePosition at, out double so))
        {
            if (!done.Add(at)) continue;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    var next = new TilePosition(at.X + dx, at.Y + dy);
                    if (!map.IsValidPosition(next) || done.Contains(next)) continue;
                    double step = LayingCost(map.GetTile(next), ownerId);
                    if (step == double.MaxValue) continue;
                    double total = so + step;
                    if (cost.TryGetValue(next, out double known) && known <= total) continue;
                    cost[next] = total;
                    previous[next] = at;
                    queue.Enqueue(next, total);
                }
        }
        return (cost, previous);
    }
}
