using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// The Economy button's window: a card for each resource listing where this turn's income comes from and
    /// where its upkeep goes ("2 Mines +2", "3 Armies Free", "1 Tank −0.4"), with a total that matches the
    /// "+income −upkeep" in the top bar. The figures come from <see cref="Economy.Accounts"/>; this only lays
    /// them out. It changes nothing in the game.
    /// </summary>
    public partial class EconomyWindow : Window
    {
        public EconomyWindow(Game game, Player player)
        {
            InitializeComponent();
            Rect room = SystemParameters.WorkArea;
            if (room.Height > 0) CardsScroll.MaxHeight = Math.Max(240, room.Height - 220);

            foreach (Economy.Account account in Economy.Accounts(game, player))
            {
                // Uranium is unknown until High Technology, as on the map
                if (account.Resource == ResourceType.Uranium && !player.HasHighTechnology && account.Income.Count == 0) continue;
                CardsPanel.Children.Add(MakeCard(account, player));
            }
        }

        private static string Signed(double amount) => amount >= 0 ? $"+{amount:0.##}" : $"−{-amount:0.##}";

        private static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        private FrameworkElement MakeCard(Economy.Account account, Player player)
        {
            var definition = ResourceRegistry.Get(account.Resource);
            var panel = new StackPanel();

            // Heading: icon, name, store
            var heading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            double side = Art.IsPixel ? 2 * Art.PixelSource : 22;   // pixel icons at twice their 16 pixels
            var icon = new Image { Width = side, Height = side, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            icon.Source = ResourceArt.Icon(account.Resource);
            Art.ApplyScaling(icon);
            heading.Children.Add(icon);
            heading.Children.Add(new TextBlock
            {
                Text = definition.DisplayName.ToUpperInvariant(), FontSize = 15, FontWeight = FontWeights.Bold,
                Foreground = Hex(definition.ColorHex), VerticalAlignment = VerticalAlignment.Center
            });
            heading.Children.Add(new TextBlock
            {
                Text = $"   {player.GetResource(account.Resource)} in store", FontSize = 12,
                Foreground = Hex("#AAB6C6"), VerticalAlignment = VerticalAlignment.Center
            });
            panel.Children.Add(heading);

            var rows = new Grid();
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            void Row(string left, string right, Brush colour, bool bold = false, string? tip = null, bool faded = false)
            {
                int r = rows.RowDefinitions.Count;
                rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var l = new TextBlock { Text = left, Foreground = Brushes.White, FontSize = 13, Margin = new Thickness(0, 2, 10, 2),
                                        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, ToolTip = tip, Opacity = faded ? 0.55 : 1 };
                var v = new TextBlock { Text = right, Foreground = colour, FontSize = 13, Margin = new Thickness(0, 2, 0, 2),
                                        FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right,
                                        ToolTip = tip, Opacity = faded ? 0.55 : 1 };
                Grid.SetRow(l, r); Grid.SetRow(v, r); Grid.SetColumn(v, 1);
                rows.Children.Add(l); rows.Children.Add(v);
            }
            void Rule()
            {
                int r = rows.RowDefinitions.Count;
                rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var line = new Border { Height = 1, Background = Hex("#33415A"), Margin = new Thickness(0, 4, 0, 4) };
                Grid.SetRow(line, r); Grid.SetColumnSpan(line, 2);
                rows.Children.Add(line);
            }

            Brush gain = Hex("#7BE08A"), loss = Hex("#FF8A80"), muted = Hex("#AAB6C6");
            if (account.Income.Count == 0 && account.Upkeep.Count == 0)
                Row("Nothing earns or costs this yet", "", muted);
            foreach (Economy.Line line in account.Income)
                if (line.Stopped == null) Row($"{line.Count} – {line.What}", Signed(line.PerTurn), gain);
                else Row($"{line.Count} – {line.What} (stopped)", "0", muted, tip: $"Would make {Signed(line.PerTurn)} a turn; stopped: {line.Stopped}", faded: true);
            foreach (Economy.Line line in account.Upkeep)
                if (line.Free) Row($"{line.Count} – {line.What}", "Free", muted, tip: "Kept by its home city or base for nothing");
                else Row($"{line.Count} – {line.What}", Signed(-line.PerTurn), loss);

            Rule();
            string total = account.UpkeepTotal > 0
                ? $"{Signed(account.IncomeTotal)} {Signed(-account.UpkeepTotal)} = {Signed(account.Net)}"
                : Signed(account.IncomeTotal);
            Row("Total a turn", total, account.Net < 0 ? loss : gain, bold: true);
            panel.Children.Add(rows);

            return new Border
            {
                Child = panel,
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 10, 10),
                CornerRadius = new CornerRadius(10),
                Background = (Brush)FindResource("SurfaceBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top   // as tall as its own lines, not its neighbour's
            };
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
