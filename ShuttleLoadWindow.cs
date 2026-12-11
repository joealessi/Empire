using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EmpireGame
{
    /// <summary>
    /// The Launch shuttle question: which of a city's land units go up with the shuttle, one or two
    /// (Shuttle.Capacity). Built in code, not XAML, because it is one list and two buttons; it takes the dark
    /// look of Mission Control. The launch itself is Game.LaunchShuttle, which the caller runs with
    /// <see cref="Chosen"/>; this only asks.
    /// </summary>
    public sealed class ShuttleLoadWindow : Window
    {
        /// <summary>The units ticked, in the order they were listed.</summary>
        public List<LandUnit> Chosen { get; } = new List<LandUnit>();

        private readonly List<(CheckBox Box, LandUnit Unit)> rows = new List<(CheckBox, LandUnit)>();
        private readonly Button launch;

        private static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        public ShuttleLoadWindow(Structure site, IEnumerable<LandUnit> candidates, OrbitalStation station)
        {
            Title = "Launch shuttle";
            Width = 420;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Hex("#141B2B");

            var panel = new StackPanel { Margin = new Thickness(20) };
            panel.Children.Add(new TextBlock { Text = "LAUNCH SHUTTLE", FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Hex("#FFD43B") });
            panel.Children.Add(new TextBlock
            {
                Text = $"Choose up to {Shuttle.Capacity} land units at {site.GetName()} to go aboard. They dock at your orbital station "
                     + $"({station.FreeDocks} of {OrbitalStation.DockCapacity} docks free) and wait there until you drop them from Mission Control.",
                TextWrapping = TextWrapping.Wrap, Foreground = Hex("#AAB6C6"), FontSize = 12, Margin = new Thickness(0, 4, 0, 12)
            });

            foreach (LandUnit unit in candidates)
            {
                var box = new CheckBox
                {
                    Content = $"{unit.GetName()}  ({unit.Life}/{unit.MaxLife} life{(unit.IsElite ? ", elite" : unit.IsVeteran ? ", veteran" : "")})",
                    Foreground = Brushes.White, FontSize = 13, Margin = new Thickness(0, 3, 0, 3)
                };
                box.Checked += (_, _) => Recount();
                box.Unchecked += (_, _) => Recount();
                rows.Add((box, unit));
                panel.Children.Add(box);
            }
            if (rows.Count == 0)
                panel.Children.Add(new TextBlock { Text = "No land units are kept here. Build or bring some in first.", Foreground = Hex("#FFA94D"), FontSize = 13 });

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            launch = new Button { Content = "Launch", Width = 110, Height = 30, Margin = new Thickness(0, 0, 8, 0), IsDefault = true, IsEnabled = false };
            launch.Click += (_, _) =>
            {
                Chosen.AddRange(rows.Where(r => r.Box.IsChecked == true).Select(r => r.Unit));
                DialogResult = true;
            };
            var cancel = new Button { Content = "Cancel", Width = 110, Height = 30, IsCancel = true };
            buttons.Children.Add(launch);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;
        }

        // At most Capacity ticked: the rest are greyed out once the shuttle is full
        private void Recount()
        {
            int ticked = rows.Count(r => r.Box.IsChecked == true);
            foreach (var (box, _) in rows)
                box.IsEnabled = box.IsChecked == true || ticked < Shuttle.Capacity;
            launch.IsEnabled = ticked > 0;
        }
    }
}
