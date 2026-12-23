using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EmpireGame
{
    /// <summary>
    /// The Diplomacy button's window (the plan's Part 1): a card for each other power, with its leader, how it feels
    /// towards the player and how the player feels towards it, both coloured from red at 0 to green at 100, and whose
    /// side it is on. Laid out as the Economy window is. The feelings come from <see cref="Relations"/>; nothing here
    /// changes them. The player's own feeling is not set by hand: it is what their actions have made it, which is why
    /// the card says "as your actions show".
    ///
    /// The fog of war: every power's name is known from the start, as the top bar and the news already show, but who
    /// is allied with whom is shown only among powers the player knows of (their own, or two they have met), the same
    /// rule ENN follows for news of pacts and wars.
    /// </summary>
    public partial class DiplomacyWindow : Window
    {
        public DiplomacyWindow(Game game, Player player)
        {
            InitializeComponent();
            Rect room = SystemParameters.WorkArea;
            if (room.Height > 0) CardsScroll.MaxHeight = Math.Max(240, room.Height - 220);

            Explanation.Text = $"Every power has a feeling towards each other, from 0 to 100. From {Relations.Friendly} up it is on "
                             + $"that power's side and will not attack it; below {Relations.Friendly} it is hostile, the more so the nearer 0. "
                             + "Two powers on each other's side are allies: they share what they see. You may attack anyone, but "
                             + "attacking a power that is on your side ends the alliance.";

            // Neutral countries get no card: they take no side and are nobody's ally, so a card's feelings and standing
            // would say nothing true of them. They are named once, under the explanation, so the player knows they exist.
            var neutrals = game.Players.Where(p => p.IsNeutral).ToList();
            if (neutrals.Count > 0)
                Explanation.Text += $" Neutral countries ({string.Join(", ", neutrals.Select(p => p.Name))}) take no side and never attack; "
                                  + "attacking one is an act of war, and their cities can be taken.";

            foreach (Player other in game.Players.Where(p => p != player && !p.IsNeutral))
                CardsPanel.Children.Add(MakeCard(game, player, other));
        }

        private static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        /// <summary>A feeling's colour: red at 0, amber at the line between the sides, green at 100.</summary>
        internal static Color FeelingColour(int feeling)
        {
            Color red = Color.FromRgb(0xFF, 0x5A, 0x4F), amber = Color.FromRgb(0xFF, 0xC1, 0x45), green = Color.FromRgb(0x5B, 0xD2, 0x6B);
            static Color Mix(Color a, Color b, double t) => Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t), (byte)Math.Round(a.G + (b.G - a.G) * t), (byte)Math.Round(a.B + (b.B - a.B) * t));
            double f = Math.Clamp(feeling, Relations.Lowest, Relations.Highest);
            return f < Relations.Friendly
                ? Mix(red, amber, f / Relations.Friendly)
                : Mix(amber, green, (f - Relations.Friendly) / (Relations.Highest - Relations.Friendly));
        }

        /// <summary>One word for a feeling, as the card shows it beside the number.</summary>
        internal static string FeelingWord(int feeling) => feeling switch
        {
            >= 80 => "Close ally",
            >= Relations.Friendly => "Friendly",
            >= 35 => "Wary",
            >= 15 => "Hostile",
            _ => "Bitter enemy"
        };

        /// <summary>Who <paramref name="other"/> is allied with, among the powers <paramref name="viewer"/> knows of.</summary>
        internal static List<Player> KnownAllies(Game game, Player viewer, Player other) =>
            game.Players.Where(p => p != other && !p.HasBeenEliminated && Relations.Allied(other, p)
                                    && (p == viewer || other == viewer || (viewer.HasContacted(p.PlayerId) && viewer.HasContacted(other.PlayerId))))
                .ToList();

        private FrameworkElement MakeCard(Game game, Player player, Player other)
        {
            var panel = new StackPanel();

            // Heading: the power's colour, its leader
            var heading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            heading.Children.Add(new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 8, 0),
                Background = new SolidColorBrush(MapRenderer.PlayerColor(game, other.PlayerId)), VerticalAlignment = VerticalAlignment.Center
            });
            heading.Children.Add(new TextBlock
            {
                // A scenario power's country before its leader ("Germany: Fuhrer Adolf Hitler"); a random game's powers have
                // no country, only a commander
                Text = string.IsNullOrWhiteSpace(other.Country) ? NewsDesk.Name(game, other.PlayerId) : $"{other.Country}: {NewsDesk.Name(game, other.PlayerId)}",
                FontSize = 15, FontWeight = FontWeights.Bold,
                Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
                // "United Kingdom: Prime Minister Neville Chamberlain" is longer than a card, and was cut off at its edge.
                // Narrower still when "defeated" has to fit beside it
                MaxWidth = other.HasBeenEliminated ? 215 : 285, TextWrapping = TextWrapping.Wrap
            });
            if (other.HasBeenEliminated)
                heading.Children.Add(new TextBlock { Text = "   defeated", FontSize = 12, Foreground = Hex("#AAB6C6"), VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(heading);

            int theirs = Relations.Feeling(other, player), yours = Relations.Feeling(player, other);
            panel.Children.Add(FeelingRow("Towards you", theirs));
            panel.Children.Add(FeelingRow("Yours, as your actions show", yours));

            string standing = other.HasBeenEliminated ? "Out of the game."
                : Relations.Allied(player, other) ? "Your ally: you share what you see."
                : Relations.IsFriendly(other, player) ? "On your side, though you are not on theirs."
                : Relations.IsFriendly(player, other) ? "Hostile to you, though you are on their side."
                : "At war with you.";
            panel.Children.Add(new TextBlock { Text = standing, Foreground = Brushes.White, FontSize = 13, Margin = new Thickness(0, 8, 0, 2), TextWrapping = TextWrapping.Wrap });

            var allies = KnownAllies(game, player, other).Where(p => p != player).ToList();
            string side = other.HasBeenEliminated ? ""
                : allies.Count == 0 ? (Relations.Allied(player, other) ? "No other known allies." : "No known allies.")
                : "Allied with " + string.Join(", ", allies.Select(p => NewsDesk.Name(game, p.PlayerId))) + ".";
            if (side.Length > 0)
                panel.Children.Add(new TextBlock { Text = side, Foreground = Hex("#AAB6C6"), FontSize = 12, TextWrapping = TextWrapping.Wrap });

            return new Border
            {
                Child = panel,
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 10, 10),
                CornerRadius = new CornerRadius(10),
                Background = (Brush)FindResource("SurfaceBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                Opacity = other.HasBeenEliminated ? 0.55 : 1,
                VerticalAlignment = VerticalAlignment.Top   // as tall as its own lines, not its neighbour's
            };
        }

        // "Towards you  37  Wary" over a bar filled to the feeling, in the feeling's colour, with a tick at the line
        // between the sides
        private static FrameworkElement FeelingRow(string label, int feeling)
        {
            var colour = new SolidColorBrush(FeelingColour(feeling));
            var row = new Grid { Margin = new Thickness(0, 2, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            row.Children.Add(new TextBlock { Text = label, Foreground = Brushes.White, FontSize = 13 });
            var value = new TextBlock { Text = $"{feeling}  {FeelingWord(feeling)}", Foreground = colour, FontSize = 13, FontWeight = FontWeights.SemiBold };
            Grid.SetColumn(value, 1);
            row.Children.Add(value);

            const double width = 300;
            var bar = new Grid { Width = width, Height = 8, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            bar.Children.Add(new Border { Background = Hex("#26324A"), CornerRadius = new CornerRadius(4) });
            bar.Children.Add(new Border
            {
                Background = colour, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left,
                Width = Math.Max(4, width * feeling / Relations.Highest)
            });
            bar.Children.Add(new Border
            {
                Width = 2, Background = Hex("#E6EDF7"), HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.7,
                Margin = new Thickness(width * Relations.Friendly / Relations.Highest - 1, -2, 0, -2)
            });
            Grid.SetRow(bar, 1);
            Grid.SetColumnSpan(bar, 2);
            row.Children.Add(bar);
            return row;
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
