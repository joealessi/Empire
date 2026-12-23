using System;

// Single source of truth for civic upgrade costs and effects. Used by both the player
// UI (MainWindow) and the AI (AIController) so costs/effects never drift.
public static class CivicUpgrades
{
    // Housing was 30 for +0.5 populace a turn: sixty rounds before it had paid for itself,
    // so for most of a game buying it left the structure with fewer people, not more. At 15
    // it breaks even after thirty rounds.
    public const int CostIndustry = 15, CostFortify = 15, CostWatchtower = 12, CostHousing = 15,
                     CostTreasury = 30, CostMilitary1 = 40, CostMilitary2 = 40, CostConscript = 8,
                     CostRepair = 12, SteelCostMilitary2 = 10,
                     CostHighTechnology = 50, OilCostHighTechnology = 3,
                     // High Technology 2: starting prices, to be tuned by play
                     CostHighTechnology2 = 30, OilCostHighTechnology2 = 5, UraniumCostHighTechnology2 = 2,
                     CostHydrogenBomb = 15, UraniumCostHydrogenBomb = 4,
                     // Missile Defence: per city or base, like Fortify. Starting prices from the plan.
                     CostMissileDefence = 15, SteelCostMissileDefence = 8,
                     CostMarket = 20,
                     // Roads and Highways: empire-wide, like the Market. Starting prices, to be tuned by play.
                     CostRoads = 10, SteelCostRoads = 6,
                     CostHighways = 15, SteelCostHighways = 12, OilCostHighways = 4,
                     // Walls, towers and repairs are built of something: steel, as well as hands
                     SteelCostFortify = 5, SteelCostWatchtower = 3, SteelCostRepair = 4;

    /// <summary>Steel to repair one point of a unit's life in a hangar or shipyard. It used to be free.</summary>
    public const int SteelPerLifeRepaired = 1;

    // What each upgrade does, in the words the player is shown: on its button, in its
    // tooltip and in the help screen. Kept here, beside the code that does it, and
    // checked against that code in --self-test, so the two cannot drift apart. The
    // buttons used to show a name and a price and nothing else.
    public const double IndustryProduction = 0.125, HousingGrowth = 0.5;
    public const int FortifyLife = 5, WatchtowerVision = 1, TreasuryGold = 1, MilitaryLife = 1;

    /// <summary>Missile Defence at a city or base rolls once against every enemy ICBM aimed within this many
    /// squares of it, and stops it with this chance (Game.FireICBM). Below the satellite's 70%: it is bought with
    /// people and steel, not uranium, and covers only its own neighbourhood. The plan's numbers.</summary>
    public const int MissileDefenceRange = 3;
    public const double MissileDefenceChance = 0.5;

    public static string EffectIndustry => $"+{IndustryProduction * 100:0.#}% production at this structure";
    public static string EffectFortify => $"+{FortifyLife} maximum life for this structure";
    public static string EffectWatchtower => $"This structure sees {WatchtowerVision} tile further";
    public static string EffectHousing => $"+{HousingGrowth:0.#} populace a turn here";
    public static string EffectTreasury => $"+{TreasuryGold} gold a turn from this structure";
    public static string EffectMilitary1 => $"+{MilitaryLife} life for every Army you have or build";
    public static string EffectMilitary2 => $"+{MilitaryLife} life for every Tank you have or build";
    public static string EffectHighTechnology => "Shows uranium on the map and lets you mine it";
    public static string EffectHighTechnology2 => $"Satellite repair missions add {Game.RepairRoundsAdvanced} rounds, not {Game.RepairRounds}; steer a falling satellite onto a target";
    public static string EffectHydrogenBomb => $"One bombing run that cannot miss: {Game.HydrogenBombDamage} damage";
    public static string EffectMissileDefence => $"Stops {MissileDefenceChance * 100:0}% of enemy ICBMs aimed within {MissileDefenceRange} tiles";
    public static string EffectConscript => "Raises an Army beside this structure at once";
    public static string EffectRepair => $"Restores up to {RepairAmount} life to this structure";
    public static string EffectMarket => "Trade steel, oil and uranium for gold; sell surplus by rule";
    public static string EffectRoads => $"Roads join your cities and bases: your land units pay {Roads.RoadCost:0.##} a square on them, vehicles cross mountains";
    public static string EffectHighways => $"Road links over {Roads.HighwayDistance} squares long become highways: {Roads.HighwayCost:0.##} a square";

    /// <summary>
    /// Life one Repair restores. It used to restore everything at once: sixty life on a
    /// city, which heals one a round by itself, and could be bought in the middle of a
    /// siege, so a structure with people to spare could not be worn down.
    /// </summary>
    public const int RepairAmount = 20;

    // Spend populace if it can stay >= 1.
    private static bool SpendPop(Structure s, int cost)
    {
        if (s.Population - cost < 1) return false;
        s.Population -= cost;
        return true;
    }

    public static bool BuyIndustry(Structure s)
    {
        if (s.HasIndustry || !SpendPop(s, CostIndustry)) return false;
        GrantIndustry(s);
        return true;
    }

    public static void GrantIndustry(Structure s)
    {
        s.HasIndustry = true;
        // +12.5% production. The previous 0.0125 (+1.25%) never changed any unit's
        // build time, since costs are multiples of 10 — the upgrade was a no-op.
        s.ProductionBonus += IndustryProduction;
    }

    public static bool BuyFortify(Player owner, Structure s)
    {
        if (s.HasFortifications) return false;
        if (owner.GetResource(ResourceType.Steel) < SteelCostFortify) return false;
        if (!SpendPop(s, CostFortify)) return false;
        owner.AddResource(ResourceType.Steel, -SteelCostFortify);
        GrantFortify(s);
        return true;
    }

    public static void GrantFortify(Structure s)
    {
        s.HasFortifications = true;
        s.MaxLife += FortifyLife;
        s.Heal(FortifyLife);
    }

    public static bool BuyWatchtower(Player owner, Structure s)
    {
        if (s.HasWatchtower) return false;
        if (owner.GetResource(ResourceType.Steel) < SteelCostWatchtower) return false;
        if (!SpendPop(s, CostWatchtower)) return false;
        owner.AddResource(ResourceType.Steel, -SteelCostWatchtower);
        GrantWatchtower(s);
        return true;
    }

    public static void GrantWatchtower(Structure s)
    {
        s.HasWatchtower = true;
        s.VisionRange += WatchtowerVision;
    }

    public static bool BuyHousing(Structure s)
    {
        if (s.HasHousing || !SpendPop(s, CostHousing)) return false;
        GrantHousing(s);
        return true;
    }

    public static void GrantHousing(Structure s)
    {
        s.HasHousing = true;
        s.GrowthBonus += HousingGrowth;
    }

    public static bool BuyTreasury(Structure s)
    {
        if (s.HasTreasury || !SpendPop(s, CostTreasury)) return false;
        GrantTreasury(s);
        return true;
    }

    public static void GrantTreasury(Structure s)
    {
        s.HasTreasury = true;
        s.GoldBonus += TreasuryGold;
    }

    public static bool BuyMilitary1(Player p, Structure s)
    {
        if (p.HasMilitary1 || !SpendPop(s, CostMilitary1)) return false;
        GrantMilitary1(p);
        return true;
    }

    public static void GrantMilitary1(Player p)
    {
        p.HasMilitary1 = true;
        p.ArmyHealthBonus += MilitaryLife;
        foreach (var u in p.Units)
            if (u is Army) { u.MaxLife += 1; u.Life = Math.Min(u.Life + 1, u.MaxLife); }
    }

    public static bool BuyMilitary2(Player p, Structure s)
    {
        if (p.HasMilitary2 || !p.HasMilitary1) return false;
        if (p.GetResource(ResourceType.Steel) < SteelCostMilitary2) return false;
        if (!SpendPop(s, CostMilitary2)) return false;
        p.AddResource(ResourceType.Steel, -SteelCostMilitary2);
        GrantMilitary2(p);
        return true;
    }

    public static void GrantMilitary2(Player p)
    {
        p.HasMilitary2 = true;
        p.TankHealthBonus += MilitaryLife;
        foreach (var u in p.Units)
            if (u is Tank) { u.MaxLife += 1; u.Life = Math.Min(u.Life + 1, u.MaxLife); }
    }

    /// <summary>
    /// A damaged structure can be repaired once it is no longer under fire: the same
    /// "not attacked this round or last" rule its natural healing follows.
    /// </summary>
    public static bool CanRepair(Structure s, int currentTurn) =>
        s.Life < s.MaxLife && currentTurn - s.LastAttackedTurn > 1;

    public static bool Repair(Player owner, Structure s, int currentTurn)
    {
        if (!CanRepair(s, currentTurn)) return false;
        if (owner.GetResource(ResourceType.Steel) < SteelCostRepair) return false;
        if (!SpendPop(s, CostRepair)) return false;
        owner.AddResource(ResourceType.Steel, -SteelCostRepair);
        s.Heal(RepairAmount);
        return true;
    }

    /// <summary>
    /// The Market: once bought, the player may trade steel, oil and uranium for gold
    /// (Services/Market.cs) and set ceilings above which a resource is sold automatically.
    /// One for the whole empire.
    /// </summary>
    public static bool BuyMarket(Player p, Structure s)
    {
        if (p.HasMarket || !SpendPop(s, CostMarket)) return false;
        GrantMarket(p);
        return true;
    }

    /// <summary>Roads for the whole empire. The caller lays them (Roads.Update) so they appear at once.</summary>
    public static bool CanBuyRoads(Player p, Structure s, out string? reason)
    {
        reason = p.HasRoads ? "You already have roads."
               : p.GetResource(ResourceType.Steel) < SteelCostRoads ? $"Needs {SteelCostRoads} steel."
               : s.Population - CostRoads < 1 ? $"Needs {CostRoads + 1} populace here."
               : null;
        return reason == null;
    }

    public static bool BuyRoads(Player p, Structure s)
    {
        if (!CanBuyRoads(p, s, out _) || !SpendPop(s, CostRoads)) return false;
        p.AddResource(ResourceType.Steel, -SteelCostRoads);
        GrantRoads(p);
        return true;
    }

    public static bool CanBuyHighways(Player p, Structure s, out string? reason)
    {
        reason = p.HasHighways ? "You already have highways."
               : !p.HasRoads ? "Needs Roads."
               : p.GetResource(ResourceType.Steel) < SteelCostHighways ? $"Needs {SteelCostHighways} steel."
               : p.GetResource(ResourceType.Oil) < OilCostHighways ? $"Needs {OilCostHighways} oil."
               : s.Population - CostHighways < 1 ? $"Needs {CostHighways + 1} populace here."
               : null;
        return reason == null;
    }

    public static bool BuyHighways(Player p, Structure s)
    {
        if (!CanBuyHighways(p, s, out _) || !SpendPop(s, CostHighways)) return false;
        p.AddResource(ResourceType.Steel, -SteelCostHighways);
        p.AddResource(ResourceType.Oil, -OilCostHighways);
        GrantHighways(p);
        return true;
    }

    // Unlocks uranium visibility and mining empire-wide.
    public static bool BuyHighTechnology(Player p, Structure s)
    {
        if (p.HasHighTechnology) return false;
        if (p.GetResource(ResourceType.Oil) < OilCostHighTechnology) return false;
        if (!SpendPop(s, CostHighTechnology)) return false;
        p.AddResource(ResourceType.Oil, -OilCostHighTechnology);
        GrantHighTechnology(p);
        return true;
    }

    /// <summary>High Technology 2, for the whole empire: needs High Technology.</summary>
    public static bool CanBuyHighTechnology2(Player p, Structure s, out string? reason)
    {
        reason = p.HasHighTechnology2 ? "You already have it."
               : !p.HasHighTechnology ? "Needs High Technology."
               : p.GetResource(ResourceType.Oil) < OilCostHighTechnology2 ? $"Needs {OilCostHighTechnology2} oil."
               : p.GetResource(ResourceType.Uranium) < UraniumCostHighTechnology2 ? $"Needs {UraniumCostHighTechnology2} uranium."
               : s.Population - CostHighTechnology2 < 1 ? $"Needs {CostHighTechnology2 + 1} populace here."
               : null;
        return reason == null;
    }

    public static bool BuyHighTechnology2(Player p, Structure s)
    {
        if (!CanBuyHighTechnology2(p, s, out _) || !SpendPop(s, CostHighTechnology2)) return false;
        p.AddResource(ResourceType.Oil, -OilCostHighTechnology2);
        p.AddResource(ResourceType.Uranium, -UraniumCostHighTechnology2);
        GrantHighTechnology2(p);
        return true;
    }

    /// <summary>
    /// One hydrogen bomb, for one bombing run(Game.DropHydrogenBomb). It needs High
    /// Technology, Industry at the structure that builds it, uranium and people, and is
    /// spent when a bomber takes off with it: the player holds one at most, and buys again.
    /// Uranium comes in at a quarter a round from each mine, so four is sixteen mine-rounds.
    /// </summary>
    public static bool CanBuyHydrogenBomb(Player p, Structure s, out string reason)
    {
        reason = p.HydrogenBombs > 0 ? "You already hold one. Use it before buying another."
               : !p.HasHighTechnology ? "Needs High Technology."
               : !s.HasIndustry ? "Needs Industry at this structure."
               : p.GetResource(ResourceType.Uranium) < UraniumCostHydrogenBomb ? $"Needs {UraniumCostHydrogenBomb} uranium."
               : s.Population - CostHydrogenBomb < 1 ? $"Needs {CostHydrogenBomb + 1} populace here."
               : null;
        return reason == null;
    }

    public static bool BuyHydrogenBomb(Player p, Structure s)
    {
        if (!CanBuyHydrogenBomb(p, s, out _) || !SpendPop(s, CostHydrogenBomb)) return false;
        p.AddResource(ResourceType.Uranium, -UraniumCostHydrogenBomb);
        p.HydrogenBombs = 1;
        return true;
    }

    /// <summary>
    /// Missile Defence at one city or base: needs High Technology, steel and people. Kept by the structure, so it
    /// changes hands with it, as walls and a watchtower do.
    /// </summary>
    public static bool CanBuyMissileDefence(Player p, Structure s, out string? reason)
    {
        reason = s.HasMissileDefence ? "This structure already has it."
               : !p.HasHighTechnology ? "Needs High Technology."
               : p.GetResource(ResourceType.Steel) < SteelCostMissileDefence ? $"Needs {SteelCostMissileDefence} steel."
               : s.Population - CostMissileDefence < 1 ? $"Needs {CostMissileDefence + 1} populace here."
               : null;
        return reason == null;
    }

    public static bool BuyMissileDefence(Player p, Structure s)
    {
        if (!CanBuyMissileDefence(p, s, out _) || !SpendPop(s, CostMissileDefence)) return false;
        p.AddResource(ResourceType.Steel, -SteelCostMissileDefence);
        GrantMissileDefence(s);
        return true;
    }

    // The empire-wide upgrades' effects, without their price: what the Buy methods above do once they are paid for
    public static void GrantMarket(Player p) => p.HasMarket = true;
    public static void GrantRoads(Player p) => p.HasRoads = true;   // the caller lays them (Roads.Update)
    public static void GrantHighways(Player p) => p.HasHighways = true;
    public static void GrantHighTechnology(Player p) => p.HasHighTechnology = true;
    public static void GrantHighTechnology2(Player p) => p.HasHighTechnology2 = true;
    public static void GrantMissileDefence(Structure s) => s.HasMissileDefence = true;

    /// <summary>
    /// An upgrade a scenario starts a power with (ScenarioBuilder, the plan's Part 3): the effect a purchase has, and none
    /// of its price, populace or news. Each Buy method above pays and then calls the same Grant method, so the two cannot
    /// drift apart. <paramref name="s"/> is the city or base for a per-structure upgrade, and is not read for one for
    /// the whole empire. Actions that are not kept (Conscript, Repair) and the hydrogen bomb, which is spent, cannot be
    /// granted. Roads and highways are laid by the caller (Roads.Update), once every holding is in place.
    /// </summary>
    public static void Grant(string key, Player p, Structure? s)
    {
        switch (key)
        {
            case "industry": GrantIndustry(s!); break;
            case "fortify": GrantFortify(s!); break;
            case "watchtower": GrantWatchtower(s!); break;
            case "housing": GrantHousing(s!); break;
            case "treasury": GrantTreasury(s!); break;
            case "missiledefence": GrantMissileDefence(s!); break;
            case "mil1": GrantMilitary1(p); break;
            case "mil2": GrantMilitary2(p); break;
            case "hightech": GrantHighTechnology(p); break;
            case "hightech2": GrantHighTechnology2(p); break;
            case "market": GrantMarket(p); break;
            case "roads": GrantRoads(p); break;
            case "highways": GrantHighways(p); break;
            default: throw new ArgumentException($"\"{key}\" cannot be granted", nameof(key));
        }
    }

    /// <summary>The upgrades a scenario may grant: everything kept, so not Conscript, Repair or the hydrogen bomb.</summary>
    public static bool CanGrant(string key) => key is not ("conscript" or "repair" or "hbomb");

    /// <summary>The upgrade a purchase of <paramref name="key"/> needs first, for the whole empire (Military II needs
    /// Military I, and so on), or null. The Can-buy checks above say the same in words.</summary>
    public static string? NeedsFirst(string key) => key switch
    {
        "mil2" => "mil1",
        "highways" => "roads",
        "hightech2" => "hightech",
        "missiledefence" or "hbomb" => "hightech",
        _ => null
    };

    public static Army Conscript(Game game, Player p, Structure s)
    {
        // Pass the unit so the terrain check applies — otherwise the conscript can be
        // placed on a water tile next to a coastal city
        var army = new Army { UnitId = game.NextUnitId(), OwnerId = p.PlayerId, MovementPoints = 0 };
        TilePosition pos = game.FindAdjacentEmptyTile(s.Position, army);
        if (pos.X == -1) return null;
        if (!SpendPop(s, CostConscript)) return null;
        army.Position = pos;
        army.HomeStructureId = s.StructureId;
        game.ApplyMilitaryUpgrades(army, p.PlayerId);
        game.Map.GetTile(pos).Units.Add(army);
        p.Units.Add(army);
        return army;
    }

    // ───────── One list of upgrades for the Civic Upgrades window, the Codex and the self-test ─────────
    // The keys are the AI's own (AIController.HasUpgrade / TryBuyUpgrade), so one name means one upgrade
    // everywhere; "hbomb" is new, because the AI neither buys nor uses the bomb. The window, the Codex and
    // the old structure-panel rows each kept their own list, wording and blocked-reason logic, and the
    // Codex had already filed Missile Defence, a per-structure upgrade, under the whole empire.

    /// <summary>Upgrades bought for one city or base and kept by it (the hydrogen bomb is held by the
    /// player, but needs Industry at the structure that builds it).</summary>
    public static readonly string[] StructureKeys =
        { "industry", "fortify", "watchtower", "housing", "treasury", "conscript", "repair", "hbomb", "missiledefence" };

    /// <summary>Upgrades for the whole empire, paid for with one city or base's populace.</summary>
    public static readonly string[] EmpireKeys =
        { "mil1", "mil2", "hightech", "hightech2", "market", "roads", "highways" };

    public static string[] AllKeys => [.. StructureKeys, .. EmpireKeys];

    public static string Name(string key) => key switch
    {
        "industry" => "Industry", "fortify" => "Fortify", "watchtower" => "Watchtower", "housing" => "Housing",
        "treasury" => "Treasury", "conscript" => "Conscript", "repair" => "Repair", "hbomb" => "Hydrogen Bomb",
        "missiledefence" => "Missile Defence", "mil1" => "Military I", "mil2" => "Military II",
        "hightech" => "High Technology", "hightech2" => "High Technology 2", "market" => "Market",
        "roads" => "Roads", "highways" => "Highways",
        _ => throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key))
    };

    /// <summary>The upgrade's icon, an <c>Icon.*</c> key in Themes/Icons.xaml.</summary>
    public static string Icon(string key) => key switch
    {
        "industry" => "Factory", "fortify" => "Wall", "watchtower" => "Tower", "housing" => "House",
        "treasury" => "Bank", "conscript" => "Helmet", "repair" => "Wrench", "hbomb" => "Bomb",
        "missiledefence" => "Shield", "mil1" or "mil2" => "Medal", "hightech" => "Atom",
        "hightech2" => "Satellite", "market" => "Recycle", "roads" or "highways" => "Truck",
        _ => throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key))
    };

    /// <summary>The one-line effect, as the structure panel's rows used to show it.</summary>
    public static string Effect(string key) => key switch
    {
        "industry" => EffectIndustry, "fortify" => EffectFortify, "watchtower" => EffectWatchtower,
        "housing" => EffectHousing, "treasury" => EffectTreasury, "conscript" => EffectConscript,
        "repair" => EffectRepair, "hbomb" => EffectHydrogenBomb, "missiledefence" => EffectMissileDefence,
        "mil1" => EffectMilitary1, "mil2" => EffectMilitary2, "hightech" => EffectHighTechnology,
        "hightech2" => EffectHighTechnology2, "market" => EffectMarket, "roads" => EffectRoads,
        "highways" => EffectHighways,
        _ => throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key))
    };

    /// <summary>
    /// What the upgrade does, in full: the Civic Upgrades window's paragraph and the Codex's Effect column.
    /// The empire-wide texts are the Codex's own, moved here; the per-structure ones were a few words in the
    /// Codex and are written out now that a card has room. Built from the constants the Buy methods apply.
    /// </summary>
    public static string Describe(string key) => key switch
    {
        "industry" => $"Workshops at this city or base: its production rises by {IndustryProduction * 100:0.#}%. A single unit is seldom finished sooner, but a queue of several is. A hydrogen bomb can be built only where there is Industry.",
        "fortify" => $"Walls round this city or base: {FortifyLife} more maximum life, and those {FortifyLife} restored at once. The walls stay with the structure if it changes hands.",
        "watchtower" => $"This city or base sees {WatchtowerVision} tile further in every direction, so what comes at it is seen a turn sooner.",
        "housing" => $"This city or base grows {HousingGrowth:0.#} populace a turn faster. Bought for {CostHousing} populace, it has paid for itself after about {CostHousing / HousingGrowth:0} turns.",
        "treasury" => $"This city or base pays {TreasuryGold} more gold a turn.",
        "conscript" => "Raises an Army at once on a free square beside this city or base, with this structure as its home. It cannot move on the turn it is raised. Can be bought again and again while there are people to spare.",
        "repair" => $"Restores up to {RepairAmount} life to this city or base, never past full. Not while it is under attack: wait a round after the last hit. Can be bought again whenever it is damaged.",
        "hbomb" => $"One bombing run that cannot miss: {Game.HydrogenBombDamage} damage to the structure and every enemy unit on the tile destroyed. Requires High Technology, and Industry at the structure that builds it. Spent when the bomber takes off; buy it again for another.",
        "missiledefence" => $"Requires High Technology. For this city or base only, and kept with it if it changes hands. Every enemy ICBM aimed within {MissileDefenceRange} squares of it is stopped in the air {MissileDefenceChance * 100:0}% of the time. A Missile Defence Satellite does the same over {MissileDefenceSatellite.FootprintRadius} squares round its station, {MissileDefenceSatellite.InterceptChance * 100:0}% of the time; every defence covering the target rolls, and one success is enough.",
        "mil1" => $"+{MilitaryLife} life to every Army, those you have and those you build. Prerequisite for Military II.",
        "mil2" => $"+{MilitaryLife} life to every Tank, those you have and those you build. Requires Military I.",
        // Was "Required to build Submarines & Satellites": only the station and the ICBM need it; the rest need uranium
        "hightech" => "Reveals uranium deposits on the map and lets you mine them. Needed to build the orbital station and ICBMs, and to buy High Technology 2, the hydrogen bomb and Missile Defence. Submarines and the other satellites need uranium, not High Technology: uranium can also be bought at the Market.",
        "hightech2" => $"Requires High Technology. Satellite Repair Missions add {Game.RepairRoundsAdvanced} rounds to a satellite's time in orbit instead of {Game.RepairRounds}, and from Mission Control you can choose where a satellite comes down: any square on its flight path it reaches before its time runs out. Wherever a satellite falls, everything within {Game.CrashRadius} squares takes {Game.CrashDamage} damage.",
        "market" => "Trade steel, oil and uranium for gold from the Market button, by hand or by setting an amount to keep of each, above which it is sold every turn. Prices follow scarcity: the less of a resource the world holds, the more it is worth.",
        "roads" => $"Roads join all your cities and bases by the cheapest network that reaches them all (not mines), laid at once and kept up to date as you gain or lose them. Your land units pay {Roads.RoadCost:0.##} a square on them whatever the ground, and tanks, artillery and anti-aircraft can cross mountains by road. Enemy units pay the ground's own price.",
        "highways" => $"Requires Roads. Every road link between two cities or bases more than {Roads.HighwayDistance} squares apart becomes a highway: {Roads.HighwayCost:0.##} a square. On the map a road is a narrow brown track, a highway a wide grey road with a yellow centre line.",
        _ => throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key))
    };

    /// <summary>The price as cost chips: an <c>Icon.*</c> key (People, Gear for steel, Drop for oil, Atom for
    /// uranium) and an amount. The window and the Codex both show these.</summary>
    public static (string Icon, int Amount)[] Costs(string key) => key switch
    {
        "industry" => [("People", CostIndustry)],
        "fortify" => [("People", CostFortify), ("Gear", SteelCostFortify)],
        "watchtower" => [("People", CostWatchtower), ("Gear", SteelCostWatchtower)],
        "housing" => [("People", CostHousing)],
        "treasury" => [("People", CostTreasury)],
        "conscript" => [("People", CostConscript)],
        "repair" => [("People", CostRepair), ("Gear", SteelCostRepair)],
        "hbomb" => [("People", CostHydrogenBomb), ("Atom", UraniumCostHydrogenBomb)],
        "missiledefence" => [("People", CostMissileDefence), ("Gear", SteelCostMissileDefence)],
        "mil1" => [("People", CostMilitary1)],
        "mil2" => [("People", CostMilitary2), ("Gear", SteelCostMilitary2)],
        "hightech" => [("People", CostHighTechnology), ("Drop", OilCostHighTechnology)],
        "hightech2" => [("People", CostHighTechnology2), ("Drop", OilCostHighTechnology2), ("Atom", UraniumCostHighTechnology2)],
        "market" => [("People", CostMarket)],
        "roads" => [("People", CostRoads), ("Gear", SteelCostRoads)],
        "highways" => [("People", CostHighways), ("Gear", SteelCostHighways), ("Drop", OilCostHighways)],
        _ => throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key))
    };

    /// <summary>Where an upgrade stands for one player at one city or base: owned, or the reason it cannot be
    /// bought (null when it can), and its price.</summary>
    public sealed record CivicOffer(string Key, bool Owned, string? Blocked, (string Icon, int Amount)[] Costs)
    {
        public bool CanBuy => !Owned && Blocked == null;
    }

    /// <summary>
    /// The structure panel's blocked-reason logic (the old MainWindow.RefreshCivicUpgrades), moved here unchanged so the
    /// window and the self-test read one rule. Conscript and Repair are never "owned": they can be bought again.
    /// </summary>
    public static CivicOffer Offer(string key, Player p, Structure s, int turn)
    {
        double pop = s.Population;
        int steel = p.GetResource(ResourceType.Steel);
        string? People(int cost) => pop - cost >= 1 ? null : $"Needs {cost + 1} populace here (has {Math.Floor(pop)})";
        string? Steel(int cost) => steel >= cost ? null : $"Needs {cost} steel (have {steel})";
        string? Why(bool _, string? reason) => reason?.TrimEnd('.');

        (bool owned, string? blocked) = key switch
        {
            "industry" => (s.HasIndustry, People(CostIndustry)),
            "fortify" => (s.HasFortifications, Steel(SteelCostFortify) ?? People(CostFortify)),
            "watchtower" => (s.HasWatchtower, Steel(SteelCostWatchtower) ?? People(CostWatchtower)),
            "housing" => (s.HasHousing, People(CostHousing)),
            "treasury" => (s.HasTreasury, People(CostTreasury)),
            "conscript" => (false, People(CostConscript)),
            "repair" => (false, s.Life >= s.MaxLife ? "Not damaged"
                                : !CanRepair(s, turn) ? "Under attack: wait a round after the last hit"
                                : Steel(SteelCostRepair) ?? People(CostRepair)),
            "hbomb" => (p.HydrogenBombs > 0, Why(CanBuyHydrogenBomb(p, s, out string noBomb), noBomb)),
            "missiledefence" => (s.HasMissileDefence, Why(CanBuyMissileDefence(p, s, out string? noShield), noShield)),
            "mil1" => (p.HasMilitary1, People(CostMilitary1)),
            "mil2" => (p.HasMilitary2, !p.HasMilitary1 ? "Needs Military I first"
                                       : steel < SteelCostMilitary2 ? $"Needs {SteelCostMilitary2} steel (have {steel})"
                                       : People(CostMilitary2)),
            "hightech" => (p.HasHighTechnology, p.GetResource(ResourceType.Oil) < OilCostHighTechnology
                                                ? $"Needs {OilCostHighTechnology} oil (have {p.GetResource(ResourceType.Oil)})"
                                                : People(CostHighTechnology)),
            "hightech2" => (p.HasHighTechnology2, Why(CanBuyHighTechnology2(p, s, out string? noHighTech2), noHighTech2)),
            "market" => (p.HasMarket, People(CostMarket)),
            "roads" => (p.HasRoads, Why(CanBuyRoads(p, s, out string? noRoads), noRoads)),
            "highways" => (p.HasHighways, Why(CanBuyHighways(p, s, out string? noHighways), noHighways)),
            _ => throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key))
        };
        if (s.OwnerId != p.PlayerId) blocked = "Not your city or base";   // the old rows were disabled for these, whatever else held
        return new CivicOffer(key, owned, blocked, Costs(key));
    }

    /// <summary>What a purchase did, for the window to show: the log line (green when bought, orange when it
    /// was refused for a reason worth telling), and whether to put the news on the ticker straight away.</summary>
    public sealed record CivicPurchase(bool Bought, string? Message, bool ShowNews = false);

    /// <summary>
    /// Buys one upgrade with everything the engine side of the old structure-panel buttons did (Upg*_Click):
    /// the Buy method, and for Roads and Highways laying the network at once and the ENN report. The log line
    /// is each button's own, word for word. MainWindow.BuyCivicUpgrade adds the window's part (the message,
    /// AfterUpgrade and ShowNews); it is split so --self-test can check the state change without a window.
    /// </summary>
    public static CivicPurchase Purchase(string key, Game game, Player p, Structure s)
    {
        static CivicPurchase Done(string message, bool news = false) => new CivicPurchase(true, message, news);
        CivicPurchase none = new CivicPurchase(false, null);
        switch (key)
        {
            case "industry":
                return BuyIndustry(s) ? Done($"🏭 Industry built (+{IndustryProduction * 100:0.#}% production).") : none;
            case "fortify":
                return BuyFortify(p, s) ? Done("🧱 Fortifications built (+5 max life).") : none;
            case "watchtower":
                return BuyWatchtower(p, s) ? Done("🗼 Watchtower built (+1 vision).") : none;
            case "housing":
                return BuyHousing(s) ? Done("🏘️ Housing built (+0.5 populace/turn).") : none;
            case "treasury":
                return BuyTreasury(s) ? Done("🏦 Treasury built (+1 gold/turn).") : none;
            case "mil1":
                return BuyMilitary1(p, s) ? Done("🎖️ Military I researched (+1 Army health, all armies).") : none;
            case "mil2":
                return BuyMilitary2(p, s) ? Done("🎖️ Military II researched (+1 Tank health, all tanks).") : none;
            case "hightech":
                return BuyHighTechnology(p, s) ? Done("☢️ High Technology researched — uranium deposits are now visible on the map and can be mined.") : none;
            case "hightech2":
                return BuyHighTechnology2(p, s)
                    ? Done($"🛰️ High Technology 2 researched: repair missions add {Game.RepairRoundsAdvanced} rounds, and Mission Control can bring a satellite down where you choose.")
                    : none;
            case "hbomb":
                return BuyHydrogenBomb(p, s)
                    ? Done($"☢️ Hydrogen bomb built. Arm it on a bomber's next bombing run: a certain hit for {Game.HydrogenBombDamage} damage.")
                    : none;
            case "missiledefence":
                return BuyMissileDefence(p, s)
                    ? Done($"🛡 Missile Defence built at {s.GetName()}: it stops {MissileDefenceChance * 100:0}% of enemy ICBMs aimed within {MissileDefenceRange} squares.")
                    : none;
            case "market":
                return BuyMarket(p, s) ? Done("🏦 Market opened. Use the Market button above the map to trade, or to set what is sold automatically.") : none;
            case "roads":
                if (!BuyRoads(p, s)) return none;
                Roads.Update(game);   // laid at once, not at the end of the round
                game.Report(new NewsEvent { Kind = NewsKind.RoadsOpened, SubjectId = p.PlayerId });
                return Done($"🚛 Roads laid between your cities and bases. Your land units pay {Roads.RoadCost:0.##} a square on them, and vehicles can cross mountains by road.", news: true);
            case "highways":
                if (!BuyHighways(p, s)) return none;
                Roads.Update(game);
                game.Report(new NewsEvent { Kind = NewsKind.HighwaysOpened, SubjectId = p.PlayerId });
                return Done($"🚛 Highways built: road links over {Roads.HighwayDistance} squares long now cost {Roads.HighwayCost:0.##} a square.", news: true);
            case "conscript":
                return Conscript(game, p, s) != null ? Done("🪖 Conscripted an Army.") : none;
            case "repair":
                int before = s.Life;
                if (Repair(p, s, game.TurnNumber))
                    return Done($"🔧 Repairs made: +{s.Life - before} life ({s.Life}/{s.MaxLife}).");
                if (s.Life < s.MaxLife && !CanRepair(s, game.TurnNumber))
                    return new CivicPurchase(false, "Repairs cannot be made while the structure is under attack. Wait a round after the last hit.");
                return none;
            default:
                throw new ArgumentException($"No civic upgrade \"{key}\"", nameof(key));
        }
    }
}
