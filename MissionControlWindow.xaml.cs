using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// The Mission Control button's window: a card for each of the player's satellites in orbit, least time left
    /// first, with what it is, where it is, its time to live (TTL, in rounds), its life, how far it sees and where
    /// it is set to come down. From a card the player can find it on the map and, with High Technology 2, choose
    /// where it crashes (the map then shows its flight path to pick from) or call that off.
    ///
    /// Opened with <c>pickFor</c>, it is the repair mission's question instead: which satellite the crew goes to.
    /// Each card then has one button, and the choice is <see cref="Chosen"/>.
    ///
    /// The orbital station's card also lists its docked shuttles and who is aboard each, with a Drop button per
    /// loaded shuttle: the window then asks for <see cref="Request.Drop"/> with <see cref="ChosenShuttle"/>, and the
    /// map picks the landing square.
    /// </summary>
    public partial class MissionControlWindow : Window
    {
        public enum Request { None, Show, Target, Drop }

        /// <summary>What the player asked for, and the satellite it is for.</summary>
        public Request Requested { get; private set; } = Request.None;
        public Satellite? Chosen { get; private set; }

        /// <summary>For a Drop: the docked shuttle to land.</summary>
        public Shuttle? ChosenShuttle { get; private set; }

        private readonly Game game;
        private readonly Player player;
        private readonly string? pickFor;

        public MissionControlWindow(Game game, Player player, string? pickFor = null)
        {
            InitializeComponent();
            this.game = game;
            this.player = player;
            this.pickFor = pickFor;
            Rect room = SystemParameters.WorkArea;
            if (room.Height > 0) RowsScroll.MaxHeight = Math.Max(240, room.Height - 240);

            if (pickFor != null)
            {
                HeadingText.Text = "REPAIR MISSION";
                IntroText.Text = $"The repair mission {pickFor} is on the pad. Choose the satellite its crew goes to: it gains "
                               + $"{game.RepairRoundsFor(player)} rounds in orbit. Closing this sends it to the one with the least time left.";
                CloseButton.Content = "Least time left";
            }
            else
            {
                IntroText.Text = "Your satellites in orbit. TTL is the rounds each has left: at 0 it falls out of orbit and does "
                               + $"{Game.CrashDamage} damage to everything in the {2 * Game.CrashRadius + 1}×{2 * Game.CrashRadius + 1} squares where it lands, yours included. "
                               + "A Satellite Repair Mission, built at a city or base, adds rounds.";
            }
            UpgradeText.Text = player.HasHighTechnology2
                ? $"High Technology 2: repair missions add {Game.RepairRoundsAdvanced} rounds, and you can choose where a satellite comes down, anywhere on its flight path before its time runs out."
                : $"With High Technology 2, repair missions add {Game.RepairRoundsAdvanced} rounds instead of {Game.RepairRounds}, and you can choose where a satellite comes down.";
            UpgradeText.Foreground = player.HasHighTechnology2 ? Hex("#8CE99A") : Hex("#AAB6C6");
            Fill();
        }

        private static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        private void Fill()
        {
            RowsPanel.Children.Clear();
            var satellites = game.SatellitesInOrbit(player).OrderBy(s => s.TurnsToLive).ThenBy(s => s.UnitId).ToList();
            if (satellites.Count == 0)
            {
                RowsPanel.Children.Add(new TextBlock
                {
                    Text = "No satellites in orbit. Build one at a city or base.", Foreground = Hex("#AAB6C6"),
                    FontSize = 13, Margin = new Thickness(0, 8, 0, 8)
                });
                return;
            }
            foreach (Satellite satellite in satellites)
                RowsPanel.Children.Add(MakeCard(satellite));
        }

        /// <summary>What kind of satellite it is and how it moves, in a line.</summary>
        internal static string Describe(Satellite satellite) => satellite switch
        {
            OrbitingSatellite o => $"{Game.OrbitName(o.Orbit)} orbit, {OrbitingSatellite.StepsPerRound} squares a round",
            OrbitalStation s => $"{Game.OrbitName(s.Orbit)} orbit, {OrbitingSatellite.StepsPerRound} squares a round; {s.Docked.Count} of {OrbitalStation.DockCapacity} shuttle docks in use",
            ASATSatellite => $"Polar orbit, 1 square a round; destroys an enemy satellite within {ASATSatellite.InterceptRange}",
            GeosynchronousSatellite => "Geosynchronous: holds station",
            MissileDefenceSatellite => $"Holds station; stops {MissileDefenceSatellite.InterceptChance * 100:0}% of enemy ICBMs aimed within {MissileDefenceSatellite.FootprintRadius} squares",
            CommsSatellite => $"Holds station; protects your supply lines within {CommsSatellite.FootprintRadius} squares",
            _ => "In orbit"
        };

        private FrameworkElement MakeCard(Satellite satellite)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // The satellite as the map draws it
            var icon = new Image
            {
                Width = 40, Height = 40, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top,
                Source = Art.IsPixel && PixelArt.Unit(satellite.GetType().Name, MapRenderer.Paint(game.Players, satellite.OwnerId)) is BitmapSource pixel
                    ? pixel : MapRenderer.GetIconSource(satellite.GetType().Name, false, MapRenderer.Paint(game.Players, satellite.OwnerId))
            };
            Art.ApplyScaling(icon);
            grid.Children.Add(icon);

            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = satellite.DisplayName, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
            text.Children.Add(new TextBlock { Text = Describe(satellite), FontSize = 12, Foreground = Hex("#AAB6C6"), Margin = new Thickness(0, 1, 0, 6) });

            var stats = new WrapPanel();
            Brush ttlColour = satellite.TurnsToLive <= Satellite.LowWarning ? Hex("#FF6B6B")
                            : satellite.TurnsToLive <= 2 * Satellite.LowWarning ? Hex("#FFA94D") : Hex("#8CE99A");
            stats.Children.Add(Chip("TTL", satellite.TurnsToLive == 1 ? "1 round" : $"{satellite.TurnsToLive} rounds", ttlColour));
            stats.Children.Add(Chip("Life", $"{satellite.Life}/{satellite.MaxLife}", Brushes.White));
            stats.Children.Add(Chip("Position", $"({satellite.Position.X}, {satellite.Position.Y})", Brushes.White));
            stats.Children.Add(Chip("Vision", $"{satellite.VisionRadius} squares", Brushes.White));
            text.Children.Add(stats);

            string crash;
            if (satellite.CrashTarget is TilePosition target)
            {
                int round = game.FlightPath(satellite).Where(p => p.At.Equals(target)).Select(p => p.Round).DefaultIfEmpty(0).First();
                crash = $"Set to come down at ({target.X}, {target.Y})" + (round > 0 ? (round == 1 ? ", next round." : $", in {round} rounds.") : ".");
            }
            else
                crash = "Falls wherever it is when its time runs out.";
            text.Children.Add(new TextBlock
            {
                Text = crash, FontSize = 12, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap,
                Foreground = satellite.CrashTarget != null ? Hex("#FFA94D") : Hex("#AAB6C6")
            });
            if (satellite is OrbitalStation station && pickFor == null)
                text.Children.Add(DockedShuttles(station));
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            var buttons = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            if (pickFor != null)
            {
                buttons.Children.Add(MakeButton($"Repair: +{game.RepairRoundsFor(player)}", "Send the repair crew to this satellite", () => Finish(Request.None, satellite)));
            }
            else
            {
                buttons.Children.Add(MakeButton("Show on map", "Centre the map on it", () => Finish(Request.Show, satellite)));
                var aim = MakeButton(satellite.CrashTarget == null ? "Target crash" : "Change target",
                    player.HasHighTechnology2 ? "Choose a square on its flight path where it will come down"
                                              : "Needs High Technology 2",
                    () => Finish(Request.Target, satellite));
                aim.IsEnabled = player.HasHighTechnology2;
                ToolTipService.SetShowOnDisabled(aim, true);
                buttons.Children.Add(aim);
                if (satellite.CrashTarget != null)
                    buttons.Children.Add(MakeButton("Cancel target", "Let it stay up until its time runs out", () => { satellite.CrashTarget = null; Fill(); }));
            }
            Grid.SetColumn(buttons, 2);
            grid.Children.Add(buttons);

            return new Border
            {
                Child = grid, Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(8),
                Background = Hex("#1C2538"), BorderBrush = Hex("#33415A"), BorderThickness = new Thickness(1)
            };
        }

        // The station's docks: each shuttle and its troops, with Drop to choose where they land. If the station
        // falls or is shot down, everything here is lost with it, so the card says so.
        private FrameworkElement DockedShuttles(OrbitalStation station)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            panel.Children.Add(new TextBlock
            {
                Text = station.Docked.Count == 0
                    ? "No shuttles docked. Build a Shuttle at a city, then launch it with troops from the city's motor pool."
                    : "Docked shuttles. If the station falls or is shot down, they and their troops are lost with it.",
                FontSize = 12, Foreground = Hex("#AAB6C6"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4)
            });
            int number = 0;
            foreach (Shuttle shuttle in station.Docked)
            {
                number++;
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2), LastChildFill = true };
                var drop = MakeButton("Drop", "Choose a square anywhere on the map to land these troops. The shuttle is lost.", () =>
                {
                    ChosenShuttle = shuttle;
                    Finish(Request.Drop, station);
                });
                drop.MinWidth = 80;
                drop.Height = 24;
                drop.IsEnabled = shuttle.Cargo.Count > 0;
                DockPanel.SetDock(drop, Dock.Right);
                row.Children.Add(drop);
                string aboard = shuttle.Cargo.Count == 0 ? "empty"
                    : string.Join(", ", shuttle.Cargo.Select(u => $"{u.GetName()} {u.Life}/{u.MaxLife}"));
                row.Children.Add(new TextBlock
                {
                    Text = $"Shuttle {number}: {aboard}", FontSize = 13, Foreground = Brushes.White,
                    VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
                });
                panel.Children.Add(row);
            }
            return panel;
        }

        private static FrameworkElement Chip(string label, string value, Brush colour)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 16, 0) };
            row.Children.Add(new TextBlock { Text = label + " ", FontSize = 12, Foreground = Hex("#7F8BA0"), VerticalAlignment = VerticalAlignment.Bottom });
            row.Children.Add(new TextBlock { Text = value, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = colour });
            return row;
        }

        private static Button MakeButton(string text, string tip, Action click)
        {
            var button = new Button { Content = text, ToolTip = tip, Height = 28, MinWidth = 120, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 2, 0, 2) };
            button.Click += (_, _) => click();
            return button;
        }

        private void Finish(Request request, Satellite satellite)
        {
            Requested = request;
            Chosen = satellite;
            DialogResult = true;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}
