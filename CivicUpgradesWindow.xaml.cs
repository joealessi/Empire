using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace EmpireGame
{
    /// <summary>
    /// The top bar's Upgrades window, and the structure panel's "Civic upgrades..." button: a card for every civic
    /// upgrade, at the city or base chosen at the top, with its price, whether it is owned or what stands in the
    /// way, what it does in full, and a Buy button. It replaced a slide-out tile of sixteen rows at the bottom of
    /// the structure panel, which had room for a line of effect and no more.
    /// </summary>
    /// <remarks>
    /// Everything shown comes from <see cref="CivicUpgrades"/> (Offer, Describe, Costs), which the Codex reads too.
    /// Buying goes back through the main window (<c>MainWindow.BuyCivicUpgrade</c>), so a purchase here has the
    /// old button's messages, news and refresh, and nothing of its own.
    /// </remarks>
    public partial class CivicUpgradesWindow : Window
    {
        private readonly Game game;
        private readonly Player player;
        private readonly bool canBuy;
        private readonly Func<string, Structure, bool> buy;
        private readonly List<Structure> places;
        private bool refilling;

        private Structure? Chosen => StructurePicker.SelectedIndex >= 0 ? places[StructurePicker.SelectedIndex] : null;

        /// <param name="initial">The structure to open on: used when it is one of the player's cities or bases,
        /// otherwise the first city (the top bar's button may be pressed with a mine, an enemy or nothing selected).</param>
        /// <param name="canBuy">False while it is not the player's turn or something is moving: the cards still show.</param>
        /// <param name="buy">Buys one upgrade at one structure; true if it was bought.</param>
        public CivicUpgradesWindow(Game game, Player player, Structure? initial, bool canBuy, Func<string, Structure, bool> buy)
        {
            InitializeComponent();
            this.game = game;
            this.player = player;
            this.canBuy = canBuy;
            this.buy = buy;
            NotNowText.Visibility = canBuy ? Visibility.Collapsed : Visibility.Visible;

            Rect room = SystemParameters.WorkArea;
            if (room.Height > 0) CardsScroll.MaxHeight = Math.Max(240, room.Height - 260);

            // Cities first, as the default is the first city; then bases. Never mines: they buy nothing.
            places = player.Structures.OfType<City>().Cast<Structure>()
                           .Concat(player.Structures.OfType<Base>()).ToList();
            Structure? start = initial != null && places.Contains(initial) ? initial : places.FirstOrDefault();
            FillPicker(start);
            if (places.Count == 0) Refresh();
        }

        // The picker's lines carry the populace, which every purchase changes, so they are rebuilt after each
        private void FillPicker(Structure? select)
        {
            refilling = true;
            StructurePicker.Items.Clear();
            foreach (Structure s in places)
                StructurePicker.Items.Add($"{s.GetName()} ({(s is City ? "city" : "base")}), {Math.Floor(s.Population)} populace");
            StructurePicker.SelectedIndex = select == null ? -1 : places.IndexOf(select);
            refilling = false;
            Refresh();
        }

        private void StructurePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!refilling) Refresh();
        }

        private static Brush Hex(string hex) => (Brush)new BrushConverter().ConvertFromString(hex)!;

        // Every card is built again from CivicUpgrades.Offer: one purchase changes the populace and the steel
        // that the other cards' reasons depend on
        private void Refresh()
        {
            CardsPanel.Children.Clear();
            Structure? at = Chosen;
            StoresText.Text = $"Treasury: {player.GetResource(ResourceType.Steel)} steel, {player.GetResource(ResourceType.Oil)} oil"
                              + (player.HasHighTechnology ? $", {player.GetResource(ResourceType.Uranium)} uranium" : "");
            if (at == null)
            {
                CardsPanel.Children.Add(new TextBlock { Text = "You hold no city or base to buy at.", Foreground = Brushes.White, FontSize = 13 });
                return;
            }
            Section("THIS CITY OR BASE", $"Kept by {at.GetName()}, and paid for by its people.", CivicUpgrades.StructureKeys, at);
            Section("WHOLE EMPIRE", $"Bought once for everything you hold; {at.GetName()}'s people pay.", CivicUpgrades.EmpireKeys, at);
        }

        private void Section(string title, string note, string[] keys, Structure at)
        {
            CardsPanel.Children.Add(new TextBlock
            {
                Text = title, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = Hex("#FFD43B"),
                Margin = new Thickness(0, CardsPanel.Children.Count == 0 ? 0 : 8, 0, 2)
            });
            CardsPanel.Children.Add(new TextBlock { Text = note, FontSize = 12, Foreground = Hex("#AAB6C6"), Margin = new Thickness(0, 0, 0, 8) });
            // Two to a row, each row as tall as its longer card: a UniformGrid made every card as tall as the
            // longest paragraph in the section (Missile Defence's), half of them mostly empty
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < keys.Length; i++)
            {
                if (i % 2 == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                FrameworkElement card = MakeCard(keys[i], CivicUpgrades.Offer(keys[i], player, at, game.TurnNumber), at);
                Grid.SetRow(card, i / 2);
                Grid.SetColumn(card, i % 2);
                grid.Children.Add(card);
            }
            CardsPanel.Children.Add(grid);
        }

        private FrameworkElement MakeCard(string key, CivicUpgrades.CivicOffer offer, Structure at)
        {
            var panel = new DockPanel { LastChildFill = true };

            // Heading: icon, name, and the price as chips (a tick instead once owned), as the old rows had it
            var top = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 4) };
            var icon = Glyphs.MakeIcon(CivicUpgrades.Icon(key), 18, Hex("#FFD43B"));
            icon.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(icon, Dock.Left);
            top.Children.Add(icon);
            var name = new TextBlock { Text = CivicUpgrades.Name(key), FontSize = 14, FontWeight = FontWeights.SemiBold,
                                       Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(name, Dock.Left);
            top.Children.Add(name);
            var price = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(price, Dock.Right);
            if (offer.Owned)
                price.Children.Add(Glyphs.MakeIcon("Check", 13, Hex("#46DC6E")));
            else
                foreach (var (chipIcon, amount) in offer.Costs)
                {
                    var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
                    var mark = Glyphs.MakeIcon(chipIcon, 12, Brushes.White);
                    mark.Opacity = 0.8;
                    chip.Children.Add(mark);
                    chip.Children.Add(new TextBlock { Text = amount.ToString(), FontSize = 12, Foreground = Brushes.White,
                                                      Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                    price.Children.Add(chip);
                }
            top.Children.Add(price);
            DockPanel.SetDock(top, Dock.Top);
            panel.Children.Add(top);

            // Status: owned, ready, or what stands in the way, in orange as before
            var status = new TextBlock
            {
                Text = offer.Owned ? (key == "hbomb" ? "Held: arm it on a bomber's bombing run" : "Owned")
                     : offer.Blocked ?? "Available",
                FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4),
                Foreground = offer.Owned ? Hex("#46DC6E") : offer.Blocked != null ? Brushes.Orange : Hex("#7BE08A")
            };
            DockPanel.SetDock(status, Dock.Top);
            panel.Children.Add(status);

            // Buy at the bottom right, so the buttons line up along a row of cards
            var buyButton = new Button
            {
                Content = "Buy", Width = 90, Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Right,
                IsEnabled = canBuy && offer.CanBuy,
                ToolTip = !canBuy ? "Wait until it is your turn and nothing is moving"
                        : offer.Owned ? "Already yours" : offer.Blocked ?? $"Buy {CivicUpgrades.Name(key)} at {at.GetName()}"
            };
            ToolTipService.SetShowOnDisabled(buyButton, true);
            buyButton.Click += (_, _) =>
            {
                if (buy(key, at)) FillPicker(at);
                else Refresh();   // refused (a repair under fire says why in the log): show the reason as it now stands
            };
            DockPanel.SetDock(buyButton, Dock.Bottom);
            panel.Children.Add(buyButton);

            panel.Children.Add(new TextBlock
            {
                Text = CivicUpgrades.Describe(key), FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Foreground = Hex("#AAB6C6"), Margin = new Thickness(0, 2, 0, 0)
            });

            return new Border
            {
                Child = panel,
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 10, 10),
                CornerRadius = new CornerRadius(10),
                Background = (Brush)FindResource("SurfaceBrush"),
                BorderBrush = (Brush)FindResource("BorderBrush"),
                BorderThickness = new Thickness(1),
                Opacity = offer.Owned ? 0.75 : 1   // what is done steps back a little
            };
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
