using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace EmpireGame
{
    public partial class GameInfoWindow : Window
    {
        public GameInfoWindow()
        {
            InitializeComponent();
            BuildTerrainTab();
            BuildUnitsTab();
            BuildResourcesTab();
            BuildCivicsTab();
        }

        public static void Show(Window owner)
        {
            new GameInfoWindow { Owner = owner }.ShowDialog();
        }

        // ── Terrain tab ──────────────────────────────────────────────────────

        private void BuildTerrainTab()
        {
            TerrainPanel.Children.Add(MakeTableHeader(TerrainCols,
                "Terrain", "Land Move", "Sea Move", "Air Move", "Defense Bonus", "Notes"));

            var landProxy = new Army();
            var seaProxy  = new Destroyer();
            var airProxy  = new Fighter();

            var terrains = new[]
            {
                (TerrainType.Plains,       "🌾", "Plains"),
                (TerrainType.Land,         "🟫", "Land"),
                (TerrainType.Forest,       "🌲", "Forest"),
                (TerrainType.Hills,        "⛰",  "Hills"),
                (TerrainType.Mountain,     "🏔",  "Mountain"),
                (TerrainType.CoastalWater, "🌊", "Coastal Water"),
                (TerrainType.Ocean,        "🔵", "Ocean"),
            };

            bool alt = false;
            foreach (var (type, icon, name) in terrains)
            {
                var tile = new Tile(new TilePosition(0, 0), type);
                string land = MoveCostStr(tile.GetMovementCost(landProxy));
                string sea  = MoveCostStr(tile.GetMovementCost(seaProxy));
                string air  = MoveCostStr(tile.GetMovementCost(airProxy));
                string def  = DefBonusStr(type);
                string note = type switch
                {
                    TerrainType.CoastalWater => "Sea & air only (bridges allow land)",
                    TerrainType.Ocean        => "Sea & air only",
                    TerrainType.Mountain     => "Blocks line of sight",
                    _                        => ""
                };
                TerrainPanel.Children.Add(MakeTableRow(TerrainCols, alt, $"{icon}  {name}", land, sea, air, def, note));
                alt = !alt;
            }
            TerrainPanel.Children.Add(MakeNote("🌉  A Bridge over water costs land units 1 movement point to cross."));
        }

        private static string MoveCostStr(double cost)
            => cost >= double.MaxValue / 2 ? "✗" : cost.ToString("0.#");

        private static string DefBonusStr(TerrainType t) => t switch
        {
            TerrainType.Mountain     => "+10",
            TerrainType.Hills        => "+5",
            TerrainType.Forest       => "+3",
            TerrainType.CoastalWater => "+2",
            _                        => "—"
        };

        // ── Units tab ────────────────────────────────────────────────────────

        private void BuildUnitsTab()
        {
            BuildUnitSection("🪖  Land Units", new Unit[]
            {
                new Army(), new Tank(), new Artillery(), new AntiAircraft(),
                new Spy(), new Sapper(), new Miner()
            });
            BuildUnitSection("⚓  Sea Units", new Unit[]
            {
                new PatrolBoat(), new Destroyer(), new Submarine(),
                new Battleship(), new Transport(), new Carrier()
            });
            BuildUnitSection("✈  Air Units", new Unit[]
            {
                new Fighter(), new Bomber(), new Tanker()
            });
            BuildUnitSection("🛰  Satellites", new Unit[]
            {
                new OrbitingSatellite(), new GeosynchronousSatellite(), new ASATSatellite(),
                new OrbitalStation(), new CommsSatellite(), new MissileDefenceSatellite()
            });
            BuildUnitSection("🚀  Rockets", new Unit[]
            {
                new Shuttle(), new ICBM()
            });
        }

        private void BuildUnitSection(string heading, Unit[] units)
        {
            UnitsPanel.Children.Add(MakeSectionHeader(heading));
            UnitsPanel.Children.Add(MakeTableHeader(UnitCols, "Unit", "HP", "Atk", "Def", "Move", "Special"));

            bool alt = false;
            foreach (var unit in units)
            {
                UnitsPanel.Children.Add(MakeTableRow(UnitCols, alt,
                    unit.GetType().Name,
                    unit.MaxLife.ToString(),
                    unit.Attack.ToString(),
                    unit.Defense.ToString(),
                    unit.MaxMovementPoints.ToString("0.#"),
                    GetUnitNotes(unit)));
                alt = !alt;
            }
        }

        // Each note states the rule as the engine applies it. Writing the wiki for v0.75 found ten that claimed more
        // than the code does ("intercepts air units", "can infiltrate", "invisible"); keep them to what is true.
        private static string GetUnitNotes(Unit unit) => unit switch
        {
            Artillery  a => $"Fires from up to {a.AttackRange} squares away with no return fire; next to its target it fights normally",
            Submarine  _  => $"Can submerge, hidden from enemies, but seen by any enemy unit, city or base beside it and by a destroyer within {Game.SonarRange} — requires 1 ☢️",
            Bomber     b => $"Bombing runs, fuel {b.MaxFuel} turns: reaches ~{Bomber.EffectiveRangeTiles(b, false)} tiles out, ~{Bomber.EffectiveRangeTiles(b, true)} with a tanker",
            Fighter    f => $"+5 against bombers; escorts a bomber's run; fuel {f.MaxFuel} turns",
            Tanker     t => $"Joins a bomber's run and refuels the bomber and its escorts each round; fuel {t.MaxFuel} turns",
            Transport  t => $"Carries up to {t.Capacity} land units",
            Carrier    c => $"Carries up to {c.Capacity} aircraft",
            Sapper     _ => "Builds bases & bridges, disrupts supply lines",
            Miner      _ => "Builds mines on resource tiles",
            Spy        _ => "Looks like an Army to other players until it attacks",
            AntiAircraft _ => "+8 against aircraft, attacking or attacked",
            OrbitingSatellite o   => $"Vision radius {o.VisionRadius}, orbiting — requires 1 ☢️",
            GeosynchronousSatellite g => $"Vision radius {g.VisionRadius}, fixed position — requires 1 ☢️",
            ASATSatellite a => $"Polar orbit; destroys an enemy satellite within {ASATSatellite.InterceptRange} — requires 2 ☢️",
            OrbitalStation s => $"Vision radius {s.VisionRadius}, orbiting; docks shuttles with troops aboard — High Technology, 2 ☢️",
            CommsSatellite c => $"Vision radius {c.VisionRadius}, fixed position; protects your supply lines within {CommsSatellite.FootprintRadius} from sappers and gives your units there +1 vision — requires 1 ☢️",
            MissileDefenceSatellite m => $"Vision radius {m.VisionRadius}, fixed position; intercepts {MissileDefenceSatellite.InterceptChance * 100:0}% of enemy ICBMs within {MissileDefenceSatellite.FootprintRadius} — requires 1 ☢️",
            Shuttle    _ => "Carries 2 land units to your orbital station, then lands them anywhere",
            ICBM       _ => $"Fired from a city or base at a square within {ICBM.Range}: {Game.HydrogenBombDamage} to a structure, all units on it lost, {Game.ICBMBlastDamage} round it — High Technology, 4 ☢️",
            _          => ""
        };

        // ── Resources tab ────────────────────────────────────────────────────

        private void BuildResourcesTab()
        {
            ResourcesPanel.Children.Add(MakeTableHeader(ResCols,
                "Resource", "Symbol", "Yield / Mine", "Spawns On", "Mine HP", "Notes"));

            // Gold first — special case (not mined)
            ResourcesPanel.Children.Add(MakeTableRow(ResCols, false,
                "💰  Gold", "💰", "—",
                "Cities (+3/turn), Bases (+1/turn)", "—",
                "Primary currency. Treasury upgrade adds +1/turn per structure."));

            bool alt = true;
            foreach (var def in ResourceRegistry.Definitions.Where(d => d.IsMineable))
            {
                string terrain = def.AllowedTerrain.Count > 0
                    ? string.Join(", ", def.AllowedTerrain.Select(t => t.ToString()))
                    : "—";
                string yield = def.YieldPerTurn == Math.Floor(def.YieldPerTurn)
                    ? $"+{(int)def.YieldPerTurn}/turn"
                    : $"+{def.YieldPerTurn:0.##}/turn";
                string note = def.Type == ResourceType.Uranium
                    ? "☢️ Hidden until High Technology civic. Needed for submarines, satellites, the orbital station, ICBMs, the hydrogen bomb and High Technology 2."
                    : def.Type == ResourceType.Oil
                        ? "Needed for most ships (not patrol boats), all aircraft, satellites, shuttles and ICBMs, and for High Technology. Machines built with oil also burn it as upkeep."
                        : "Required by armoured & industrial units.";

                ResourcesPanel.Children.Add(MakeTableRow(ResCols, alt,
                    $"{def.Symbol}  {def.DisplayName}",
                    def.Symbol,
                    yield,
                    terrain,
                    def.MineHp.ToString(),
                    note));
                alt = !alt;
            }

            ResourcesPanel.Children.Add(MakeNote("⛏️  A Miner unit builds mines. Mines must be connected by a supply line to a friendly Base or City to produce income."));
            ResourcesPanel.Children.Add(MakeNote("☢️  Uranium yields 0.25/turn — accumulates over 4 turns before adding 1 to your stockpile."));

            // The market
            ResourcesPanel.Children.Add(MakeSectionHeader("🏦  Market"));
            ResourcesPanel.Children.Add(MakeNote("People cost gold; machines cost mostly steel and oil, so mines decide how mechanised you can be. What you cannot use, sell: the Market civic upgrade lets you trade steel, oil and uranium for gold, by hand or automatically above an amount you choose to keep."));
            ResourcesPanel.Children.Add(MakeNote($"A price follows how much of the resource exists unspent in the world, in every player's stores and the market's own. At a normal supply steel sells for {Market.BaseValue(ResourceType.Steel)} gold, oil {Market.BaseValue(ResourceType.Oil)}, uranium {Market.BaseValue(ResourceType.Uranium)}; scarce, up to {Market.MostScarce:0.#} times that; in a glut, as little as a tenth. Buying costs {Market.BuySpread:0.#} times the selling price, and the market can sell only what players have sold to it. ENN's Market Watch reports when prices move."));
            ResourcesPanel.Children.Add(MakeNote($"Repairing a unit in a hangar or shipyard takes {CivicUpgrades.SteelPerLifeRepaired} steel for each point of life."));

            // Upkeep, from the one table the engine uses
            ResourcesPanel.Children.Add(MakeSectionHeader("💸  Upkeep"));
            ResourcesPanel.Children.Add(MakeNote($"Every unit has a home: the city or base that built it. A city keeps {Upkeep.CityArmySlots} army-type units (Army, Spy, Sapper, Miner) and {Upkeep.CityMechanizedSlots} machine for nothing; a base keeps {Upkeep.BaseArmySlots} army-type units; a mine keeps none. A structure under full siege keeps no one."));
            ResourcesPanel.Children.Add(MakeNote($"Every other unit pays each turn: army-type {Upkeep.ArmyGold} gold; a machine {Upkeep.MechanizedGold} gold; a bomber, carrier, battleship, submarine or satellite {Upkeep.HeavyGold} gold. Machines that take oil to build also burn it: {Upkeep.MechanizedOil} a turn, or {Upkeep.HeavyOil} for the heavy ones. Tanks, guns and patrol boats burn none."));
            ResourcesPanel.Children.Add(MakeNote("If the bill cannot be paid the cheapest units are paid first. A unit left unpaid loses 1 life a turn (never its last), a machine with no oil cannot move, and nothing is built until the bill is met. To cut the bill, move a unit onto or beside a city or base with a place free and use Set home here, or Disband it."));

            // Production costs summary
            ResourcesPanel.Children.Add(MakeSectionHeader("💸  Unit Production Costs"));
            ResourcesPanel.Children.Add(MakeTableHeader(CostCols, "Unit", "💰 Gold", "⚙️ Steel", "🛢️ Oil", "☢️ Uranium"));

            bool ca = false;
            foreach (var kv in UnitProductionOrder.Costs.OrderBy(k => k.Key.Name))
            {
                var cost = kv.Value;
                int gold    = cost.TryGetValue(ResourceType.Gold,    out var g) ? g : 0;
                int steel   = cost.TryGetValue(ResourceType.Steel,   out var s) ? s : 0;
                int oil     = cost.TryGetValue(ResourceType.Oil,     out var o) ? o : 0;
                int uranium = cost.TryGetValue(ResourceType.Uranium, out var u) ? u : 0;

                ResourcesPanel.Children.Add(MakeTableRow(CostCols, ca,
                    kv.Key.Name,
                    gold > 0    ? gold.ToString()    : "—",
                    steel > 0   ? steel.ToString()   : "—",
                    oil > 0     ? oil.ToString()     : "—",
                    uranium > 0 ? uranium.ToString() : "—"));
                ca = !ca;
            }
        }

        // ── Civics tab ───────────────────────────────────────────────────────

        private void BuildCivicsTab()
        {
            // Per-structure upgrades
            CivicsPanel.Children.Add(MakeSectionHeader("🏛️  Per-Structure Upgrades"));
            CivicsPanel.Children.Add(MakeNote("Bought with populace at any owned City or Base. Effects apply only to that structure; a hydrogen bomb, once built, is yours to drop anywhere."));
            CivicsPanel.Children.Add(MakeTableHeader(CivicCols, "Upgrade", "Cost", "Effect"));

            // Names, prices and texts come from CivicUpgrades, which the Civic Upgrades window reads too, so the
            // two cannot drift apart. This table had its own words, and had filed Missile Defence, kept by one
            // city or base, under the whole empire.
            void Rows(string[] keys)
            {
                bool alt = false;
                foreach (string key in keys)
                {
                    CivicsPanel.Children.Add(MakeTableRow(CivicCols, alt, $"{CivicEmoji(key)}  {CivicUpgrades.Name(key)}",
                        string.Join(" + ", CivicUpgrades.Costs(key).Select(c => $"{c.Amount} {CostEmoji(c.Icon)}")),
                        CivicUpgrades.Describe(key)));
                    alt = !alt;
                }
            }
            Rows(CivicUpgrades.StructureKeys);

            // Player-wide upgrades
            CivicsPanel.Children.Add(MakeSectionHeader("🌐  Player-Wide Upgrades"));
            CivicsPanel.Children.Add(MakeNote("Bought at any owned City or Base. Effect applies globally to all your units or structures."));
            CivicsPanel.Children.Add(MakeTableHeader(CivicCols, "Upgrade", "Cost", "Effect"));
            Rows(CivicUpgrades.EmpireKeys);

            CivicsPanel.Children.Add(MakeNote("👥  Populace grows naturally each turn (City +2/turn, Base +1/turn). Housing upgrade adds +0.5. Populace can never drop below 1."));
        }

        // The Codex writes in emoji (swapped for icons as it is shown); the window draws the icons themselves
        private static string CivicEmoji(string key) => key switch
        {
            "industry" => "🏭", "fortify" => "🧱", "watchtower" => "🗼", "housing" => "🏘️", "treasury" => "🏦",
            "conscript" => "🪖", "repair" => "🔧", "hbomb" or "hightech" => "☢️", "missiledefence" => "🛡",
            "mil1" or "mil2" => "🎖️", "hightech2" => "🛰️", "market" => "🏦", _ => "🚛"
        };

        private static string CostEmoji(string icon) => icon switch
        {
            "People" => "👥", "Gear" => "⚙️", "Drop" => "🛢️", "Atom" => "☢️", _ => icon
        };

        // ── Column width presets ─────────────────────────────────────────────

        private static readonly double[] TerrainCols = { 150, 72, 72, 72, 90, double.NaN };
        private static readonly double[] UnitCols    = { 160, 42, 42, 42, 48, double.NaN };
        private static readonly double[] ResCols     = { 120, 48, 90, 140, 60, double.NaN };
        private static readonly double[] CostCols    = { 180, 56, 60, 56, 70 };
        private static readonly double[] CivicCols   = { 160, 160, double.NaN };

        // ── UI helpers ───────────────────────────────────────────────────────

        private static UIElement MakeSectionHeader(string text)
        {
            return new TextBlock
            {
                Text       = text,
                FontSize   = 15,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(0x5B, 0xA0, 0xFF)),
                Margin     = new Thickness(0, 14, 0, 4)
            };
        }

        private static UIElement MakeTableHeader(double[] cols, params string[] labels)
        {
            var grid = MakeRowGrid(cols, labels, bold: true,
                bg: Color.FromRgb(0x1A, 0x2C, 0x44),
                fg: Color.FromRgb(0xA0, 0xCF, 0xFF));
            grid.Margin = new Thickness(0, 0, 0, 2);
            return grid;
        }

        private static UIElement MakeTableRow(double[] cols, bool alt, params string[] values)
        {
            return MakeRowGrid(cols, values, bold: false,
                bg: alt ? Color.FromRgb(0x12, 0x1A, 0x28) : Color.FromRgb(0x0E, 0x14, 0x22),
                fg: Color.FromRgb(0xE6, 0xED, 0xF5));
        }

        private static Grid MakeRowGrid(double[] colWidths, string[] cols, bool bold, Color bg, Color fg)
        {
            var grid = new Grid
            {
                Background = new SolidColorBrush(bg),
                Margin     = new Thickness(0, 1, 0, 0)
            };

            foreach (var w in colWidths)
            {
                grid.ColumnDefinitions.Add(double.IsNaN(w)
                    ? new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }
                    : new ColumnDefinition { Width = new GridLength(w) });
            }

            for (int i = 0; i < cols.Length && i < colWidths.Length; i++)
            {
                var tb = new TextBlock
                {
                    Text              = cols[i],
                    Foreground        = new SolidColorBrush(fg),
                    FontWeight        = bold ? FontWeights.Bold : FontWeights.Normal,
                    FontSize          = 12,
                    Padding           = new Thickness(6, 4, 4, 4),
                    TextWrapping      = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tb, i);
                grid.Children.Add(tb);
            }
            return grid;
        }

        private static UIElement MakeNote(string text)
        {
            return new TextBlock
            {
                Text         = text,
                Foreground   = new SolidColorBrush(Color.FromRgb(0x93, 0xA1, 0xB5)),
                FontSize     = 11,
                FontStyle    = FontStyles.Italic,
                Margin       = new Thickness(4, 8, 4, 0),
                TextWrapping = TextWrapping.Wrap
            };
        }

        // ── Window chrome ────────────────────────────────────────────────────

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
    }
}