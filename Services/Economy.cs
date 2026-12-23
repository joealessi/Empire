using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The Economy window's breakdown: for each resource, where this turn's income comes from and where its
/// upkeep goes, grouped into lines such as "2 Mines +2", "3 Armies Free", "1 Tank −0.4". It is built from the
/// same two sources the top bar adds up, Player.StructureYields (what each city, base and mine makes, and why
/// any of it is not being paid) and Upkeep.Assess (what each unit costs, and which are kept for nothing), so
/// the lines of a resource always total the "+income −upkeep" shown beside it. The self-test checks that.
/// </summary>
public static class Economy
{
    /// <summary>One line: how many of what, and what they make (+) or cost (−) a turn in this resource.
    /// <see cref="Free"/>: units kept for nothing by their home. <see cref="Stopped"/>: the reason a line
    /// that would pay is not paying (siege, a cut supply line).</summary>
    public sealed record Line(int Count, string What, double PerTurn, bool Free = false, string? Stopped = null);

    public sealed class Account
    {
        public ResourceType Resource;
        public List<Line> Income = new List<Line>();
        public List<Line> Upkeep = new List<Line>();
        public double IncomeTotal => Income.Where(l => l.Stopped == null).Sum(l => l.PerTurn);
        public double UpkeepTotal => Upkeep.Sum(l => l.PerTurn);
        public double Net => IncomeTotal - UpkeepTotal;
    }

    /// <summary>Every currency's account for the player this turn, in the order the top bar shows them.</summary>
    public static List<Account> Accounts(Game game, Player player)
    {
        var accounts = ResourceRegistry.Currencies.Select(r => new Account { Resource = r }).ToDictionary(a => a.Resource);

        // Income: one line per kind of source and resource, paying and stopped kept apart
        var income = new Dictionary<(ResourceType resource, string what, string? stopped), (int count, double amount)>();
        foreach (Structure structure in player.Structures)
            foreach (StructureYield yield in player.StructureYields(structure, game.Map))
            {
                string what = structure is Mine ? "Mine"
                            : yield.Resource == ResourceType.Gold ? (structure is City ? "City" : "Base")
                            : structure is City ? $"City on {ResourceRegistry.Get(yield.Resource).DisplayName.ToLowerInvariant()}"
                            : $"Base on {ResourceRegistry.Get(yield.Resource).DisplayName.ToLowerInvariant()}";
                var key = (yield.Resource, what, yield.Stopped);
                income[key] = income.TryGetValue(key, out var so) ? (so.count + 1, so.amount + yield.PerTurn) : (1, yield.PerTurn);
            }
        foreach (var ((resource, what, stopped), (count, amount)) in income.OrderBy(e => e.Key.stopped != null).ThenBy(e => e.Key.what, StringComparer.Ordinal))
            accounts[resource].Income.Add(new Line(count, Plural(what, count), amount, Stopped: stopped));

        // Upkeep: the units kept for nothing under gold (they would cost gold); paying units under each
        // resource they cost, by type
        Upkeep.Report report = global::Upkeep.Assess(player);
        foreach (var group in report.Units.Where(u => u.Supported).GroupBy(u => u.Unit.GetType().Name).OrderBy(g => g.Key, StringComparer.Ordinal))
            accounts[ResourceType.Gold].Upkeep.Add(new Line(group.Count(), Plural(Name(group.Key), group.Count()), 0, Free: true));
        foreach (var group in report.Units.Where(u => !u.Supported).GroupBy(u => u.Unit.GetType().Name).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            double gold = group.Sum(u => u.Gold), oil = group.Sum(u => u.Oil);
            if (gold > 0) accounts[ResourceType.Gold].Upkeep.Add(new Line(group.Count(), Plural(Name(group.Key), group.Count()), gold));
            if (oil > 0) accounts[ResourceType.Oil].Upkeep.Add(new Line(group.Count(), Plural(Name(group.Key), group.Count()), oil));
        }

        return ResourceRegistry.Currencies.Select(r => accounts[r]).ToList();
    }

    // "AntiAircraft" -> "Anti-Aircraft", "PatrolBoat" -> "Patrol Boat". A scenario file names units the same way
    // (ScenarioFile), so the names a player reads in the game are the ones an author writes.
    internal static string Name(string typeName) => typeName switch
    {
        "AntiAircraft" => "Anti-Aircraft",
        "OrbitingSatellite" => "Orbiting Satellite",
        "GeosynchronousSatellite" => "Geosynchronous Satellite",
        "ASATSatellite" => "ASAT Satellite",
        "OrbitalStation" => "Orbital Station",
        "CommsSatellite" => "Comms Satellite",
        "MissileDefenceSatellite" => "Missile Defence Satellite",
        "Shuttle" => "Shuttle",
        "ICBM" => "ICBM",   // all capitals: the split below would leave it whole anyway, but say so
        _ => System.Text.RegularExpressions.Regex.Replace(typeName, "(?<=[a-z])(?=[A-Z])", " ")
    };

    private static string Plural(string what, int count)
    {
        if (count == 1) return what;
        if (what.StartsWith("City")) return "Cities" + what.Substring(4);
        if (what.StartsWith("Base")) return "Bases" + what.Substring(4);
        if (what == "Artillery") return what;                                         // a battery of artillery, not artilleries
        if (what.EndsWith("y") && !what.EndsWith("ay")) return what[..^1] + "ies";   // Army -> Armies
        return what + "s";
    }
}
