using System.Windows;
using System.Windows.Controls;

namespace EmpireGame
{
    public partial class StartGameForm : Window
    {
        public GameSettings Settings { get; private set; }

        /// <summary>
        /// Set when the player chose a saved game instead of starting a new one. The dialog
        /// then closes as accepted with Settings left null; the caller checks this first.
        /// </summary>
        public SaveGame.Loaded LoadedGame { get; private set; }
        public string LoadedFileName { get; private set; }
        private List<ComboBox> aiPersonalityComboBoxes = new List<ComboBox>();

        // Where this form's choices are remembered; null for a form that must not touch the
        // player's file (the previews and the self-test).
        private readonly string choicesPath;
        // The ENN television setting has no control on the form (it is switched from the top bar), so it is carried
        // through from the choices the form opened with; otherwise every new game would save it back to the default
        private readonly bool ennTelevision;

        // The scenario chosen with the Scenario button (the plan's Part 3), or null for a random map. scenarioPath is set
        // even when the file has errors, so the form can show them; scenario is set only when it can be played.
        private string? scenarioPath;
        private Scenario? scenario;

        /// <summary>The form as the player left it last time (StartChoices), or with the defaults.</summary>
        public StartGameForm() : this(StartChoices.Load(), StartChoices.DefaultPath)
        {
        }

        /// <summary>The form showing the given choices, remembered to the given file when a game starts.</summary>
        internal StartGameForm(StartChoices choices, string rememberTo)
        {
            choicesPath = rememberTo;
            ennTelevision = choices.EnnTelevision;
            InitializeComponent();

            // The board behind the settings, and a size that fits the screen: the form is
            // large, and a small laptop screen is not
            BoardBrush.ImageSource = TitleBoard.Picture;
            Rect room = SystemParameters.WorkArea;
            if (room.Width > 0 && room.Height > 0)
            {
                Width = Math.Min(Width, room.Width - 16);
                Height = Math.Min(Height, room.Height - 16);
            }

            // Store references to AI personality combo boxes
            aiPersonalityComboBoxes.Add(AI1PersonalityCombo);
            aiPersonalityComboBoxes.Add(AI2PersonalityCombo);
            aiPersonalityComboBoxes.Add(AI3PersonalityCombo);
            aiPersonalityComboBoxes.Add(AI4PersonalityCombo);
            aiPersonalityComboBoxes.Add(AI5PersonalityCombo);
            aiPersonalityComboBoxes.Add(AI6PersonalityCombo);
            aiPersonalityComboBoxes.Add(AI7PersonalityCombo);

            InitializeAIPersonalitySelectors();
            UpdateAIPersonalityVisibility();
            Show(choices);
        }

        private static void SelectIndex(ComboBox combo, int index)
        {
            if (index >= 0 && index < combo.Items.Count) combo.SelectedIndex = index;   // otherwise the form's own default stays
        }

        private static void SelectTag(ComboBox combo, int tag)
        {
            foreach (object item in combo.Items)
                if (item is ComboBoxItem entry && entry.Tag?.ToString() == tag.ToString())
                {
                    combo.SelectedItem = entry;
                    return;
                }
        }

        private static int TagOf(ComboBox combo, int fallback) =>
            combo.SelectedItem is ComboBoxItem entry && int.TryParse(entry.Tag?.ToString(), out int value) ? value : fallback;

        /// <summary>
        /// Puts remembered choices into the controls. Anything the form does not offer (a
        /// map size since removed, a personality no longer in the list) is skipped and the
        /// control keeps its default.
        /// </summary>
        private void Show(StartChoices choices)
        {
            if (choices == null) return;

            CommanderNameTextBox.Text = choices.CommanderName;
            SelectIndex(MapTypeCombo, choices.MapType);
            SelectTag(MapSizeCombo, choices.MapSize);
            SelectIndex(OpponentsCombo, choices.Opponents - 1);
            SelectIndex(DifficultyCombo, choices.Difficulty);
            SelectIndex(ResourcesCombo, choices.Resources);
            StartingGoldTextBox.Text = choices.StartingGold.ToString();
            StartingSteelTextBox.Text = choices.StartingSteel.ToString();
            StartingOilTextBox.Text = choices.StartingOil.ToString();
            SelectTag(TileSizeCombo, choices.TileSize);
            SelectTag(AnimationSpeedCombo, choices.AnimationDelay);
            SelectIndex(ArtStyleCombo, choices.ArtStyle);

            // Opponents by name. A name repeated in the file is taken once: the availability
            // pass below would otherwise leave two places showing the same personality.
            var taken = new HashSet<string>();
            for (int i = 0; i < aiPersonalityComboBoxes.Count && i < choices.Opponent.Count; i++)
            {
                string wanted = choices.Opponent[i];
                if (wanted == null || !taken.Add(wanted)) continue;
                ComboBox combo = aiPersonalityComboBoxes[i];
                combo.SelectionChanged -= AIPersonalityCombo_SelectionChanged;
                foreach (ComboBoxItem item in combo.Items)
                    if (item.Tag is AIPersonality personality && personality.Name == wanted)
                    {
                        combo.SelectedItem = item;
                        break;
                    }
                combo.SelectionChanged += AIPersonalityCombo_SelectionChanged;
            }
            UpdateAIPersonalityVisibility();
            UpdateAIPersonalityAvailability();

            // The scenario last played, if its file is still there; a file that has gone leaves a random map
            if (!string.IsNullOrWhiteSpace(choices.Scenario) && System.IO.File.Exists(choices.Scenario))
                LoadScenario(choices.Scenario, choices.ScenarioPower);
        }

        /// <summary>What the controls show now, as it would be remembered.</summary>
        internal StartChoices CurrentChoices()
        {
            var defaults = new StartChoices();
            int Number(TextBox box, int fallback) => int.TryParse(box.Text, out int value) && value >= 0 ? value : fallback;
            return new StartChoices
            {
                CommanderName = string.IsNullOrWhiteSpace(CommanderNameTextBox.Text) ? defaults.CommanderName : CommanderNameTextBox.Text.Trim(),
                MapType = MapTypeCombo.SelectedIndex,
                MapSize = TagOf(MapSizeCombo, defaults.MapSize),
                Opponents = OpponentsCombo.SelectedIndex + 1,
                Difficulty = DifficultyCombo.SelectedIndex,
                Resources = ResourcesCombo.SelectedIndex,
                StartingGold = Number(StartingGoldTextBox, defaults.StartingGold),
                StartingSteel = Number(StartingSteelTextBox, defaults.StartingSteel),
                StartingOil = Number(StartingOilTextBox, defaults.StartingOil),
                TileSize = TagOf(TileSizeCombo, defaults.TileSize),
                AnimationDelay = TagOf(AnimationSpeedCombo, defaults.AnimationDelay),
                ArtStyle = (int)ChosenArtStyle,
                EnnTelevision = ennTelevision,
                // Every place, shown or not, so raising the number of opponents next time brings back who was there
                Opponent = aiPersonalityComboBoxes
                    .Select(combo => ((combo.SelectedItem as ComboBoxItem)?.Tag as AIPersonality)?.Name).ToList(),
                Scenario = scenarioPath,
                ScenarioPower = scenarioPath == null ? null : ChosenPower
            };
        }

        // ───────────────────────── scenarios ─────────────────────────

        /// <summary>The power picked in the list, by its name in the file.</summary>
        internal string? ChosenPower => (PowerList.SelectedItem as ListBoxItem)?.Tag as string;

        /// <summary>The errors in the scenario last chosen, each with its line; empty when it can be played.</summary>
        internal List<ScenarioError> ScenarioErrors { get; private set; } = new List<ScenarioError>();

        private void ScenarioButton_Click(object sender, RoutedEventArgs e)
        {
            // The shipped scenarios first (Scenarios beside the exe), or wherever the last one came from
            string? folder = scenarioPath != null ? System.IO.Path.GetDirectoryName(scenarioPath) : ScenarioFile.Folder;
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choose a Scenario",
                Filter = ScenarioFile.FileFilter,
                InitialDirectory = System.IO.Directory.Exists(folder) ? folder : AppDomain.CurrentDomain.BaseDirectory
            };
            if (dialog.ShowDialog(this) == true)
                LoadScenario(dialog.FileName, null);
        }

        private void RandomMapButton_Click(object sender, RoutedEventArgs e) => ClearScenario();

        /// <summary>
        /// Reads a scenario file and shows it: its name, its description and its powers to play as, or every error in it
        /// with its line. Separate from the Scenario button so the preview stills and the self-test can show one without
        /// a file dialog. While a scenario is shown, the choices it makes for itself (the map, the opponents, the
        /// commander's name and stores) are greyed out; difficulty, zoom, animation and art style still apply. The seed
        /// stays open only when the file starts a power at random, because then it decides where.
        /// </summary>
        internal void LoadScenario(string path, string? power)
        {
            scenarioPath = path;
            var (loaded, errors) = ScenarioFile.Load(path);
            scenario = loaded;
            ScenarioErrors = errors;

            ScenarioPanel.Visibility = Visibility.Visible;
            AIPersonalitiesPanel.Visibility = Visibility.Collapsed;
            foreach (Control control in new Control[] { CommanderNameTextBox, MapTypeCombo, MapSizeCombo, ResourcesCombo, OpponentsCombo,
                                                         StartingGoldTextBox, StartingSteelTextBox, StartingOilTextBox })
                Available(control, false);
            bool seeded = loaded != null && loaded.Powers.Any(p => p.RandomStart);
            Available(SeedTextBox, seeded);
            SeedHintText.Text = seeded ? "for the random starts" : "the map is the file's";

            PowerList.Items.Clear();
            ScenarioErrorList.Items.Clear();
            if (loaded == null)
            {
                ScenarioTitleText.Text = System.IO.Path.GetFileName(path);
                ScenarioDescriptionText.Text = $"{errors.Count} problem{(errors.Count == 1 ? "" : "s")} found in this file.";
                foreach (ScenarioError error in errors)
                    ScenarioErrorList.Items.Add(new ListBoxItem { Content = new TextBlock { Text = error.ToString(), TextWrapping = TextWrapping.Wrap } });
                ScenarioErrorsLabel.Visibility = ScenarioErrorList.Visibility = Visibility.Visible;
                PlayAsLabel.Visibility = PowerList.Visibility = Visibility.Collapsed;
                StartButton.IsEnabled = false;
                return;
            }

            ScenarioErrorsLabel.Visibility = ScenarioErrorList.Visibility = Visibility.Collapsed;
            PlayAsLabel.Visibility = PowerList.Visibility = Visibility.Visible;
            StartButton.IsEnabled = true;
            ScenarioTitleText.Text = loaded.Name;
            ScenarioDescriptionText.Text = loaded.Description;
            Dictionary<ScenarioPower, int> colours = loaded.Colours();
            foreach (ScenarioPower each in loaded.Powers)
                PowerList.Items.Add(PowerRow(loaded, each, colours[each]));
            ScenarioPower chosen = loaded.Power(power) ?? loaded.Powers[0];
            PowerList.SelectedIndex = loaded.Powers.IndexOf(chosen);
            PowerList.ScrollIntoView(PowerList.SelectedItem);   // with six powers, the one chosen last time may be below the fold
        }

        // A power to play as: its colour and country, its leader with their title and how the computer plays it, and
        // whose side it starts on (both feelings 50 or more: an alliance, as the Diplomacy window will show it)
        private static ListBoxItem PowerRow(Scenario loaded, ScenarioPower power, int colour)
        {
            string leader = string.Join(" ", new[] { power.Title, power.Leader }.Where(s => !string.IsNullOrWhiteSpace(s)));
            var allies = loaded.Powers.Where(o => o != power && loaded.Feeling(power.Name, o.Name) >= Relations.Friendly
                                                  && loaded.Feeling(o.Name, power.Name) >= Relations.Friendly).Select(o => o.Name).ToList();
            string details = string.Join(" · ", new[]
            {
                leader.Length > 0 ? leader : null,
                power.Style.ToString(),
                power.RandomStart ? "starts at random" : null
            }.Where(s => s != null));

            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = power.Name, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = System.Windows.Media.Brushes.White });
            text.Children.Add(new TextBlock { Text = details, FontSize = 12, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xC8, 0xD3, 0xE2)), TextWrapping = TextWrapping.Wrap });
            text.Children.Add(new TextBlock
            {
                Text = allies.Count > 0 ? "Allied with " + string.Join(", ", allies) : "No allies at the start",
                FontSize = 12, Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xAA, 0xB6, 0xC6)), TextWrapping = TextWrapping.Wrap
            });
            var row = new Grid { Margin = new Thickness(2, 3, 2, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new Border
            {
                Width = 14, Height = 14, CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 3, 10, 0), VerticalAlignment = VerticalAlignment.Top,
                Background = new System.Windows.Media.SolidColorBrush(MapRenderer.PlayerColor(colour))
            });
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            return new ListBoxItem { Content = row, Tag = power.Name };
        }

        // The theme draws a disabled box the same as an enabled one, so a choice the scenario makes for itself is faded too
        private static void Available(Control control, bool on)
        {
            control.IsEnabled = on;
            control.Opacity = on ? 1 : 0.4;
        }

        /// <summary>Back to a random map: the scenario is forgotten and the form's own choices come back.</summary>
        internal void ClearScenario()
        {
            scenarioPath = null;
            scenario = null;
            ScenarioErrors = new List<ScenarioError>();
            ScenarioPanel.Visibility = Visibility.Collapsed;
            AIPersonalitiesPanel.Visibility = Visibility.Visible;
            foreach (Control control in new Control[] { CommanderNameTextBox, MapTypeCombo, MapSizeCombo, ResourcesCombo, OpponentsCombo,
                                                         StartingGoldTextBox, StartingSteelTextBox, StartingOilTextBox, SeedTextBox })
                Available(control, true);
            SeedHintText.Text = "blank for a random map";
            StartButton.IsEnabled = true;
            UpdateAIPersonalityVisibility();
        }

        private ArtStyle ChosenArtStyle => Art.FromNumber(ArtStyleCombo.SelectedIndex);

        private void InitializeAIPersonalitySelectors()
        {
            var personalities = AIPersonality.LoadPersonalities();

            for (int comboIndex = 0; comboIndex < aiPersonalityComboBoxes.Count; comboIndex++)
            {
                var combo = aiPersonalityComboBoxes[comboIndex];
                combo.Items.Clear();

                foreach (var personality in personalities)
                {
                    var item = new ComboBoxItem
                    {
                        Content = personality.ToString(),
                        Tag = personality
                    };
                    combo.Items.Add(item);
                }

                // Add event handler for selection changes
                combo.SelectionChanged += AIPersonalityCombo_SelectionChanged;

                // Set default selection - use different personality for each combo box
                if (comboIndex < personalities.Count)
                {
                    // Assign different personalities to each combo by index
                    var defaultPersonality = personalities[comboIndex];
                    foreach (ComboBoxItem item in combo.Items)
                    {
                        if (item.Tag is AIPersonality p && p.Name == defaultPersonality.Name)
                        {
                            combo.SelectedItem = item;
                            break;
                        }
                    }
                }
                else
                {
                    // If we have more combo boxes than personalities, start over
                    var defaultPersonality = personalities[comboIndex % personalities.Count];
                    foreach (ComboBoxItem item in combo.Items)
                    {
                        if (item.Tag is AIPersonality p && p.Name == defaultPersonality.Name)
                        {
                            combo.SelectedItem = item;
                            break;
                        }
                    }
                }
            }

            // Update availability to gray out duplicates if any are visible by default
            UpdateAIPersonalityAvailability();
        }
        private void AIPersonalityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateAIPersonalityAvailability();
        }

        private void UpdateAIPersonalityAvailability()
        {
            int numberOfOpponents = OpponentsCombo.SelectedIndex + 1;

            // Collect all currently selected personalities
            var selectedPersonalities = new HashSet<string>();
            for (int i = 0; i < numberOfOpponents && i < aiPersonalityComboBoxes.Count; i++)
            {
                if (aiPersonalityComboBoxes[i].SelectedItem is ComboBoxItem selectedItem &&
                    selectedItem.Tag is AIPersonality selected)
                {
                    selectedPersonalities.Add(selected.Name);
                }
            }

            // Update each combo box
            for (int i = 0; i < numberOfOpponents && i < aiPersonalityComboBoxes.Count; i++)
            {
                var combo = aiPersonalityComboBoxes[i];

                // Get the currently selected personality (not the ComboBoxItem)
                AIPersonality currentSelection = null;
                if (combo.SelectedItem is ComboBoxItem currentItem && currentItem.Tag is AIPersonality currentPersonality)
                {
                    currentSelection = currentPersonality;
                }

                // Temporarily remove selection changed handler to avoid recursion
                combo.SelectionChanged -= AIPersonalityCombo_SelectionChanged;

                // Clear and rebuild items with proper enabled state
                combo.Items.Clear();

                var allPersonalities = AIPersonality.LoadPersonalities();
                ComboBoxItem itemToSelect = null;

                foreach (var personality in allPersonalities)
                {
                    var item = new ComboBoxItem
                    {
                        Content = personality.ToString(),
                        Tag = personality
                    };

                    // Disable if already selected in another combo box, but not if it's the current selection
                    if (selectedPersonalities.Contains(personality.Name) &&
                        (currentSelection == null || personality.Name != currentSelection.Name))
                    {
                        item.IsEnabled = false;
                        item.Foreground = System.Windows.Media.Brushes.Gray;
                    }

                    combo.Items.Add(item);

                    // Remember which item to select based on previous selection
                    if (currentSelection != null && personality.Name == currentSelection.Name)
                    {
                        itemToSelect = item;
                    }
                }

                // Restore previous selection
                if (itemToSelect != null)
                {
                    combo.SelectedItem = itemToSelect;
                }
                else
                {
                    // If nothing is selected, select the first available personality
                    foreach (ComboBoxItem item in combo.Items)
                    {
                        if (item.IsEnabled)
                        {
                            combo.SelectedItem = item;
                            break;
                        }
                    }
                }

                // Re-add selection changed handler
                combo.SelectionChanged += AIPersonalityCombo_SelectionChanged;
            }
        }


        private void UpdateAIPersonalityVisibility()
        {
            int numberOfOpponents = OpponentsCombo.SelectedIndex + 1;

            // The whole row, label and list: hiding only the list left "Opponent 7:" and the
            // rest on screen with nothing beside them
            for (int i = 0; i < aiPersonalityComboBoxes.Count; i++)
            {
                var row = (FrameworkElement)aiPersonalityComboBoxes[i].Parent;
                row.Visibility = i < numberOfOpponents ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void OpponentsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateAIPersonalityVisibility();
        }

        private List<AIPersonality> GetSelectedAIPersonalities()
        {
            int numberOfOpponents = OpponentsCombo.SelectedIndex + 1;
            var selectedPersonalities = new List<AIPersonality>();
            var usedNames = new HashSet<string>();
            var allPersonalities = AIPersonality.LoadPersonalities();
            var random = new Random();

            for (int i = 0; i < numberOfOpponents; i++)
            {
                AIPersonality personality = null;

                // The combo items are ComboBoxItems carrying the personality in Tag —
                // SelectedItem is never an AIPersonality directly, so unwrap it.
                AIPersonality selected = null;
                if (i < aiPersonalityComboBoxes.Count)
                {
                    var selectedItem = aiPersonalityComboBoxes[i].SelectedItem;
                    selected = selectedItem as AIPersonality
                               ?? (selectedItem as ComboBoxItem)?.Tag as AIPersonality;
                }

                if (selected != null)
                {
                    if (!usedNames.Contains(selected.Name))
                    {
                        personality = selected;
                    }
                    else
                    {
                        var availablePersonalities = allPersonalities
                            .Where(p => !usedNames.Contains(p.Name))
                            .ToList();

                        if (availablePersonalities.Count > 0)
                        {
                            personality = availablePersonalities[random.Next(availablePersonalities.Count)];
                        }
                    }
                }

                if (personality == null)
                {
                    var availablePersonalities = allPersonalities
                        .Where(p => !usedNames.Contains(p.Name))
                        .ToList();

                    if (availablePersonalities.Count > 0)
                    {
                        personality = availablePersonalities[random.Next(availablePersonalities.Count)];
                    }
                    else
                    {
                        personality = new AIPersonality($"AI Commander {i + 1}", AIPlaystyle.Balanced);
                    }
                }

                selectedPersonalities.Add(personality);
                usedNames.Add(personality.Name);
            }

            return selectedPersonalities;
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (scenarioPath != null)
            {
                StartScenario();
                return;
            }

            // Validate commander name
            if (string.IsNullOrWhiteSpace(CommanderNameTextBox.Text))
            {
                MessageBox.Show("Please enter a commander name!", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Validate starting resources
            if (!int.TryParse(StartingGoldTextBox.Text, out int startingGold) || startingGold < 0)
            {
                MessageBox.Show("Please enter a valid starting gold amount (0 or greater)!", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(StartingSteelTextBox.Text, out int startingSteel) || startingSteel < 0)
            {
                MessageBox.Show("Please enter a valid starting steel amount (0 or greater)!", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!int.TryParse(StartingOilTextBox.Text, out int startingOil) || startingOil < 0)
            {
                MessageBox.Show("Please enter a valid starting oil amount (0 or greater)!", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Map seed: blank means a random map
            int seed = 0;
            string seedText = SeedTextBox.Text.Trim();
            if (seedText.Length > 0 && (!int.TryParse(seedText, out seed) || seed <= 0))
            {
                MessageBox.Show("The map seed must be a whole number from 1 to 2147483647, or blank for a random map.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // Get selected AI personalities
            var aiPersonalities = GetSelectedAIPersonalities();

            // Create settings object
            Settings = new GameSettings
            {
                CommanderName = CommanderNameTextBox.Text.Trim(),
                MapType = (MapType)MapTypeCombo.SelectedIndex,
                MapSize = int.Parse(((ComboBoxItem)MapSizeCombo.SelectedItem).Tag.ToString()),
                NumberOfOpponents = OpponentsCombo.SelectedIndex + 1,
                Difficulty = (Difficulty)DifficultyCombo.SelectedIndex,
                ResourceAbundance = (ResourceAbundance)ResourcesCombo.SelectedIndex,
                StartingGold = startingGold,
                StartingSteel = startingSteel,
                StartingOil = startingOil,
                InitialTileSize = int.Parse(((ComboBoxItem)TileSizeCombo.SelectedItem).Tag.ToString()),
                AnimationDelay = int.Parse(((ComboBoxItem)AnimationSpeedCombo.SelectedItem).Tag.ToString()),
                AIPersonalities = aiPersonalities,
                Seed = seed
            };

            // Remember the form for next time. The seed is not kept (see StartChoices).
            Art.Current = ChosenArtStyle;
            if (choicesPath != null)
                CurrentChoices().Save(choicesPath);

            DialogResult = true;
            Close();
        }
        // A scenario game: the file decides the map, the powers and their stores, so only what still applies is read from
        // the form, and the commander's name and stores (greyed out) are not checked
        private void StartScenario()
        {
            if (scenario == null) return;   // a file with errors: the button is greyed out, this is only a guard
            int seed = 0;
            string seedText = SeedTextBox.Text.Trim();
            if (SeedTextBox.IsEnabled && seedText.Length > 0 && (!int.TryParse(seedText, out seed) || seed <= 0))
            {
                MessageBox.Show("The map seed must be a whole number from 1 to 2147483647, or blank for a random one.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Settings = new GameSettings
            {
                ScenarioPath = scenarioPath,
                ScenarioPower = ChosenPower ?? scenario.Powers[0].Name,
                Difficulty = (Difficulty)DifficultyCombo.SelectedIndex,
                InitialTileSize = TagOf(TileSizeCombo, new StartChoices().TileSize),
                AnimationDelay = TagOf(AnimationSpeedCombo, new StartChoices().AnimationDelay),
                Seed = SeedTextBox.IsEnabled ? seed : 0
            };
            Art.Current = ChosenArtStyle;
            if (choicesPath != null)
                CurrentChoices().Save(choicesPath);
            DialogResult = true;
            Close();
        }

        private void LoadSavedButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Load Game",
                Filter = SaveGame.FileFilter,
                InitialDirectory = SaveGame.SaveFolder
            };
            if (dialog.ShowDialog(this) != true)
                return;   // back to the form; nothing chosen

            try
            {
                LoadedGame = SaveGame.Load(dialog.FileName);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"That file could not be loaded.\n\n{ex.Message}", "Load Game", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;   // the form stays open: pick another file or start a new game
            }

            LoadedFileName = System.IO.Path.GetFileName(dialog.FileName);
            // The art style is the player's, not the save's: a loaded game is drawn the way the form says.
            // Only that choice is remembered here; the rest of the form was not used.
            Art.Current = ChosenArtStyle;
            if (choicesPath != null)
            {
                StartChoices remembered = StartChoices.Load(choicesPath);
                remembered.ArtStyle = (int)Art.Current;
                remembered.Save(choicesPath);
            }
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}