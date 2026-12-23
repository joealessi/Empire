using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// Developer aid behind <c>Empire.exe --render-preview &lt;folder&gt;</c>. Renders a small hand-made
    /// map that contains every terrain, a coastline, a bridge, all three fog levels and a sample of
    /// units and structures through the real <see cref="MapRenderer"/>, and writes PNGs, so map
    /// drawing can be inspected without playing a game. Also times full renders of a 100x100 map.
    /// No window is shown.
    /// </summary>
    public static class RenderPreview
    {
        private static readonly int[] TileSizes = { 16, 32, 64 };

        public static void Run(string folder)
        {
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();

            foreach (int tileSize in TileSizes)
            {
                Game game = BuildSampleGame();
                var renderer = new MapRenderer(game, tileSize);
                Save(renderer.RenderMap(game.Players[0]), Path.Combine(folder, $"map_{tileSize}.png"));

                if (tileSize == 32)
                {
                    renderer.ShowGrid = false;
                    Save(renderer.RenderMap(game.Players[0]), Path.Combine(folder, "map_32_nogrid.png"));
                }
            }

            SavePixelPreviews(folder);
            SaveRoadPreviews(folder);
            SaveNeutralPreviews(folder);

            SaveCombatWindow(Path.Combine(folder, "combat_window.png"));
            SaveCombatWindow(Path.Combine(folder, "combat_window_focus.png"), withFocus: true);
            // Named units, with names as long as the computer's lists give, to see that they fit
            SaveCombatWindow(Path.Combine(folder, "combat_window_named.png"), withFocus: false, named: true);
            SaveLaunch(Path.Combine(folder, "launch_countdown.png"), 1.0);
            SaveLaunch(Path.Combine(folder, "launch_ascent.png"), LaunchWindow.Countdown + 1.7);
            SaveLaunch(Path.Combine(folder, "launch_orbit.png"), LaunchWindow.Length);
            SaveSpaceShow(Path.Combine(folder, "repair_docked.png"), LaunchWindow.Length, repair: true);
            SaveSpaceShow(Path.Combine(folder, "reentry_falling.png"), LaunchWindow.Drift + 2.0, repair: false);
            SaveSpaceShow(Path.Combine(folder, "reentry_impact.png"), LaunchWindow.Drift + LaunchWindow.Fall + 0.35, repair: false);
            SaveSpaceShow(Path.Combine(folder, "reentry_after.png"), LaunchWindow.ReentryLength, repair: false);
            SaveMissionControl(Path.Combine(folder, "mission_control.png"));
            SaveStationMissionControl(Path.Combine(folder, "mission_control_station.png"));
            SaveCommsMissionControl(Path.Combine(folder, "mission_control_comms.png"));
            SaveShuttleShow(Path.Combine(folder, "shuttle_ascent.png"), LaunchWindow.Countdown + 1.7, landing: false);
            SaveShuttleShow(Path.Combine(folder, "shuttle_docked.png"), LaunchWindow.Length, landing: false);
            SaveShuttleShow(Path.Combine(folder, "landing_burn.png"), LaunchWindow.Burn * 0.7, landing: true);
            SaveShuttleShow(Path.Combine(folder, "landing_retro.png"), LaunchWindow.Burn + LaunchWindow.Brake * 0.6, landing: true);
            SaveShuttleShow(Path.Combine(folder, "landing_down.png"), LaunchWindow.LandingLength, landing: true);
            SaveIconSheet(Path.Combine(folder, "icons.png"));
            SaveStartForm(Path.Combine(folder, "start_form.png"), new StartChoices());
            SaveStartForm(Path.Combine(folder, "start_form_7.png"), new StartChoices { Opponents = 7 });   // the tallest it gets
            // With the shipped example scenario chosen: its name, description and powers to play as (the plan's Part 3)
            SaveStartForm(Path.Combine(folder, "start_form_scenario.png"),
                          new StartChoices { Scenario = Path.Combine(ScenarioFile.Folder, "Example.scene"), ScenarioPower = "Borsk Union" });
            SaveScenarioPreviews(folder);
            // The WWII Europe scenario (Part 4): six powers and an accented leader and title in the list
            SaveStartForm(Path.Combine(folder, "start_form_wwii.png"),
                          new StartChoices { Scenario = Path.Combine(ScenarioFile.Folder, ScenarioFile.WwiiEurope), ScenarioPower = "Poland" });
            SaveWwiiPreviews(folder);
            SaveSplash(Path.Combine(folder, "splash.png"));
            SaveMarketWindow(Path.Combine(folder, "market_window.png"));
            // The promotion question: a unit with no name yet (a suggestion offered), and one renamed at Elite
            SaveNameUnitDialog(Path.Combine(folder, "name_unit_veteran.png"), new Army(), "Veteran", "1st Iron Battalion");
            SaveNameUnitDialog(Path.Combine(folder, "name_unit_elite.png"), new Tank { Designation = "The Fighting Parrots" }, "Elite", "The Fighting Parrots");
            SaveEconomyWindow(Path.Combine(folder, "economy_window.png"));
            SaveDiplomacyWindow(Path.Combine(folder, "diplomacy_window.png"));
            SaveMainWindow(Path.Combine(folder, "window_structure.png"), showStructure: true);
            // A laptop screen: the city panel is taller than the column, and the turn controls must stay in view
            SaveMainWindow(Path.Combine(folder, "window_structure_short.png"), showStructure: true, windowWidth: 1366, windowHeight: 768);
            // The same panel scrolled to its end, where the Civic upgrades button replaced the slide-out tile
            SaveMainWindow(Path.Combine(folder, "window_structure_short_end.png"), showStructure: true, windowWidth: 1366, windowHeight: 768, panelAtEnd: true);
            SaveMainWindow(Path.Combine(folder, "window_unit.png"), showStructure: false);
            SaveMainWindow(Path.Combine(folder, "window_bombsight.png"), showStructure: false, bombSight: true);
            SaveMainWindow(Path.Combine(folder, "window_deficit.png"), showStructure: false, deficit: true);
            // An ICBM: the sight with a target chosen, the missile in flight, stopped by a city's defences, and the blast
            foreach (string stage in new[] { "target", "flight", "intercept", "strike" })
                SaveMainWindow(Path.Combine(folder, $"window_icbm_{stage}.png"), showStructure: false, missile: stage);
            SaveTelevisionStills(folder);
            // The television in place at the top left of the map, a story on, with the bombing panel open beside it
            SaveMainWindow(Path.Combine(folder, "window_television.png"), showStructure: false, television: TelevisionStories().Anchor);
            SaveMainWindow(Path.Combine(folder, "window_television_short.png"), showStructure: false, windowWidth: 1366, windowHeight: 768,
                           television: TelevisionStories().TwoShot, bomberPanel: true);

            report.AppendLine(TimeRenders());
            File.WriteAllText(Path.Combine(folder, "timing.txt"), report.ToString());
        }

        /// <summary>
        /// Roads and highways on the sample map, in both styles: roads_classic_32.png and roads_pixel_16/32/64.png.
        /// Separate stills, so the ones without roads stay comparable with earlier runs. A road runs along the
        /// south of the island with a branch up through the forest and over the hills; the eastern half is a
        /// highway, one tile of it crossing a mountain.
        /// </summary>
        private static void SaveRoadPreviews(string folder)
        {
            Game game = BuildSampleGame();
            void Lay(int x, int y, bool highway)
            {
                Tile tile = game.Map.GetTile(new TilePosition(x, y));
                tile.RoadOwnerId = 0;
                tile.IsHighway = highway;
            }
            for (int x = 3; x <= 21; x++) Lay(x, 11, x >= 12);
            for (int i = 1; i <= 6; i++) Lay(8 - i / 2, 11 - i, false);   // a winding branch north, west of the lake
            Lay(16, 10, true); Lay(17, 9, true);                                    // a short highway spur
            game.Map.GetTile(new TilePosition(17, 9)).Terrain = TerrainType.Mountain;
            game.Map.RefreshRoadSummary();

            Save(new MapRenderer(game, 32, ArtStyle.Classic).RenderMap(game.Players[0]), Path.Combine(folder, "roads_classic_32.png"));

            // The Resources toggle on the same map, both styles
            Game marked = BuildSampleGame();
            marked.Players[0].HasHighTechnology = true;
            Save(new MapRenderer(marked, 32, ArtStyle.Classic) { ShowResources = true }.RenderMap(marked.Players[0]), Path.Combine(folder, "resources_classic_32.png"));
            if (PixelArt.Available)
                Save(new MapRenderer(marked, 32, ArtStyle.Pixel) { ShowResources = true }.RenderMap(marked.Players[0]), Path.Combine(folder, "resources_pixel_32.png"));
            if (!PixelArt.Available) return;
            foreach (int tileSize in new[] { 16, 32, 64 })
                Save(new MapRenderer(game, tileSize, ArtStyle.Pixel).RenderMap(game.Players[0]), Path.Combine(folder, $"roads_pixel_{tileSize}.png"));
        }

        /// <summary>
        /// The shipped Example.scene (the plan's Part 3) as the game builds it, all of it revealed, in both styles:
        /// scenario_example_classic_32.png and scenario_example_pixel_32.png; and its Diplomacy window as Avaria sees it
        /// (scenario_diplomacy.png), with each power's country, title and leader. A fixed seed, so the Kestrel League's
        /// random start is the same in every run.
        /// </summary>
        private static void SaveScenarioPreviews(string folder)
        {
            var (scenario, errors) = ScenarioFile.Load(Path.Combine(ScenarioFile.Folder, "Example.scene"));
            if (scenario == null)
            {
                File.WriteAllLines(Path.Combine(folder, "scenario_example_errors.txt"), errors.Select(e => e.ToString()));
                return;
            }
            Game game = ScenarioBuilder.Build(scenario, new GameSettings { ScenarioPower = "Avaria", Seed = 11 });
            RevealAll(game, 0);
            Save(new MapRenderer(game, 32, ArtStyle.Classic).RenderMap(game.Players[0]), Path.Combine(folder, "scenario_example_classic_32.png"));
            if (PixelArt.Available)
                Save(new MapRenderer(game, 32, ArtStyle.Pixel).RenderMap(game.Players[0]), Path.Combine(folder, "scenario_example_pixel_32.png"));
            foreach (Player other in game.Players.Skip(1)) game.Players[0].RecordContact(other.PlayerId);
            SaveDiplomacyWindow(Path.Combine(folder, "scenario_diplomacy.png"), game);
        }

        /// <summary>
        /// The whole of the WWII Europe scenario (the plan's Part 4), all of it revealed, in both styles, to judge by eye
        /// whether it looks like Europe: scenario_wwii_classic_16.png and scenario_wwii_pixel_16.png (1920 x 1280, which
        /// fits a screen); the same at 32 for its cities and armies; and Germany's Diplomacy window, where Daladier's and
        /// Mościcki's names have letters outside plain ASCII (scenario_wwii_diplomacy.png, and _pixel for that font).
        /// </summary>
        private static void SaveWwiiPreviews(string folder)
        {
            var (scenario, errors) = ScenarioFile.Load(Path.Combine(ScenarioFile.Folder, ScenarioFile.WwiiEurope));
            if (scenario == null)
            {
                File.WriteAllLines(Path.Combine(folder, "scenario_wwii_errors.txt"), errors.Select(e => e.ToString()));
                return;
            }
            Game game = ScenarioBuilder.Build(scenario, new GameSettings { ScenarioPower = "Germany", Seed = 11 });
            RevealAll(game, 0);
            foreach (int tileSize in new[] { 16, 32 })
            {
                Save(new MapRenderer(game, tileSize, ArtStyle.Classic).RenderMap(game.Players[0]), Path.Combine(folder, $"scenario_wwii_classic_{tileSize}.png"));
                if (PixelArt.Available)
                    Save(new MapRenderer(game, tileSize, ArtStyle.Pixel).RenderMap(game.Players[0]), Path.Combine(folder, $"scenario_wwii_pixel_{tileSize}.png"));
            }
            foreach (Player other in game.Players.Skip(1)) game.Players[0].RecordContact(other.PlayerId);
            SaveDiplomacyWindow(Path.Combine(folder, "scenario_wwii_diplomacy.png"), game);
            if (!PixelArt.Available) return;
            ArtStyle before = Art.Current;
            Art.Current = ArtStyle.Pixel;   // the pixel font has its own letters: are the accented ones there?
            try
            {
                SaveDiplomacyWindow(Path.Combine(folder, "scenario_wwii_diplomacy_pixel.png"), game);
                SaveStartForm(Path.Combine(folder, "start_form_wwii_pixel.png"),
                              new StartChoices { Scenario = Path.Combine(ScenarioFile.Folder, ScenarioFile.WwiiEurope), ScenarioPower = "Poland", ArtStyle = (int)ArtStyle.Pixel });
            }
            finally { Art.Current = before; }
        }

        /// <summary>
        /// A neutral country's city (the plan's Part 2) on the sample map, in both styles: neutral_classic_32.png and
        /// neutral_pixel_32.png: Bern garrisoned (the army on top shows, as on any held city), Geneva empty. The neutral is the fourth player, id 3, which would be yellow if colour still went by
        /// id; it must come out grey (MapRenderer.NeutralColor), city, ring and garrison alike. Separate stills, built
        /// on a fresh sample game, so map_*.png stay comparable with earlier runs.
        /// </summary>
        private static void SaveNeutralPreviews(string folder)
        {
            Game game = BuildSampleGame();
            Player neutral = game.AddNeutral("Helvetia");
            game.AddNeutralCity(neutral, new TilePosition(16, 10), "Bern", armies: 2);   // between red's tank and green's city
            game.AddNeutralCity(neutral, new TilePosition(20, 12), "Geneva");   // ungarrisoned, so the building itself shows
            Save(new MapRenderer(game, 32, ArtStyle.Classic).RenderMap(game.Players[0]), Path.Combine(folder, "neutral_classic_32.png"));
            if (PixelArt.Available)
                Save(new MapRenderer(game, 32, ArtStyle.Pixel).RenderMap(game.Players[0]), Path.Combine(folder, "neutral_pixel_32.png"));
        }

        /// <summary>
        /// The Pixel art style: the sample map at each pixel zoom leveland in its second idle frame,
        /// a contact sheet of every piece in every owner's colours (pixel_sprites.png), and the combat
        /// and main windows drawn in the style. Classic stays the style in force afterwards.
        /// </summary>
        private static void SavePixelPreviews(string folder)
        {
            if (!PixelArt.Available)
            {
                File.WriteAllText(Path.Combine(folder, "pixel_error.txt"), PixelArt.LoadError ?? "pixel art unavailable");
                return;
            }
            foreach (int tileSize in new[] { 16, 32, 64 })
            {
                Game game = BuildSampleGame();
                var renderer = new MapRenderer(game, tileSize, ArtStyle.Pixel);
                Save(renderer.RenderMap(game.Players[0]), Path.Combine(folder, $"pixel_map_{tileSize}.png"));
                if (tileSize == 32)
                {
                    renderer.AnimationFrame = 1;
                    Save(renderer.RenderMap(game.Players[0]), Path.Combine(folder, "pixel_map_32_frame1.png"));
                }
            }
            SavePixelSprites(Path.Combine(folder, "pixel_sprites.png"));

            ArtStyle before = Art.Current;
            Art.Current = ArtStyle.Pixel;
            try
            {
                SaveCombatWindow(Path.Combine(folder, "pixel_combat_window.png"));
                SaveCombatWindow(Path.Combine(folder, "pixel_combat_window_named.png"), withFocus: false, named: true);
                SaveMainWindow(Path.Combine(folder, "pixel_window_structure.png"), showStructure: true);
                SaveMainWindow(Path.Combine(folder, "pixel_window_unit.png"), showStructure: false);
                SaveStartForm(Path.Combine(folder, "pixel_start_form.png"), new StartChoices { ArtStyle = (int)ArtStyle.Pixel });
                SaveEconomyWindow(Path.Combine(folder, "pixel_economy_window.png"));
            }
            finally { Art.Current = before; }
        }

        // Every unit and structure, one row each: its picture for each of the eight owners, then its
        // second (idle) frame, at four times the source size
        private static void SavePixelSprites(string path)
        {
            const int scale = 4, cell = 16 * scale + 8, label = 170, owners = 8;
            var rows = PixelArt.UnitNames.Select(n => (n, true)).Concat(PixelArt.StructureNames.Select(n => (n, false))).ToList();
            // after the owners and the idle frame: the piece moving left, up and down
            var turns = new[] { new Facing(true, Heading.Left), new Facing(false, Heading.Up), new Facing(false, Heading.Down) };
            int width = label + (owners + 1 + turns.Length) * cell, height = rows.Count * cell + 8;
            var visual = new System.Windows.Media.DrawingVisual();
            var blocky = new SpriteCache(pixel: true);
            var typeface = new System.Windows.Media.Typeface("Segoe UI");
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(40, 44, 56)), null, new System.Windows.Rect(0, 0, width, height));
                for (int r = 0; r < rows.Count; r++)
                {
                    var (name, isUnit) = rows[r];
                    double y = 4 + r * cell;
                    var text = new System.Windows.Media.FormattedText(name, System.Globalization.CultureInfo.InvariantCulture,
                        System.Windows.FlowDirection.LeftToRight, typeface, 14, System.Windows.Media.Brushes.White, 1.0);
                    context.DrawText(text, new System.Windows.Point(8, y + cell / 2.0 - 10));
                    for (int c = 0; c <= owners + turns.Length; c++)
                    {
                        int owner = c < owners ? c : 0, frame = c == owners ? 1 : 0;
                        BitmapSource? picture = c > owners
                            ? (isUnit ? PixelArt.Unit(name, 0, 0, turns[c - owners - 1]) : null)
                            : isUnit ? PixelArt.Unit(name, owner, frame) : PixelArt.Structure(name, owner, frame);
                        if (picture == null) continue;
                        // enlarged as the map does it (a DrawingVisual would smooth it)
                        var blocks = blocky.Get(picture, 16 * scale, 16 * scale);
                        context.DrawImage(blocks.Image, new System.Windows.Rect(label + c * cell + 4, y + 4, blocks.Width, blocks.Height));
                    }
                }
            }
            var target = new RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(visual);
            Save(target, path);
        }

        /// <summary>
        /// Generates real games across map types, sizes and player counts and reports how
        /// far apart the players' starting cities are, to starts.txt. Distance is in tiles,
        /// the larger of the x and y gaps. "lost" counts starting cities that are in a
        /// player's list but no longer on the map (another start was placed on top).
        /// </summary>
        public static void MeasureStarts(string folder)
        {
            Directory.CreateDirectory(folder);
            const int gamesPerCase = 12;
            var report = new StringBuilder();
            report.AppendLine("map type            size  players   closest pair: min / median    under 8 tiles   lost cities");

            foreach (MapType mapType in Enum.GetValues(typeof(MapType)))
                foreach (int size in new[] { 50, 100 })
                    foreach (int opponents in new[] { 1, 3, 7 })
                    {
                        var closest = new System.Collections.Generic.List<int>();
                        int lost = 0, failed = 0;
                        for (int run = 0; run < gamesPerCase; run++)
                        {
                            try
                            {
                                var settings = new GameSettings { MapType = mapType, MapSize = size, NumberOfOpponents = opponents, InitialTileSize = 16 };
                                Game game = new MainWindow(settings).PreviewGame;

                                var cities = new System.Collections.Generic.List<TilePosition>();
                                foreach (Player player in game.Players)
                                    foreach (Structure s in player.Structures)
                                    {
                                        cities.Add(s.Position);
                                        if (!ReferenceEquals(game.Map.GetTile(s.Position).Structure, s)) lost++;
                                    }

                                int best = int.MaxValue;
                                for (int a = 0; a < cities.Count; a++)
                                    for (int b = a + 1; b < cities.Count; b++)
                                        best = Math.Min(best, Math.Max(Math.Abs(cities[a].X - cities[b].X), Math.Abs(cities[a].Y - cities[b].Y)));
                                closest.Add(best);
                            }
                            catch (Exception)
                            {
                                failed++;
                            }
                        }

                        closest.Sort();
                        string spread = closest.Count == 0 ? "n/a" : $"{closest[0],3} / {closest[closest.Count / 2],3}";
                        int near = closest.FindAll(d => d < 8).Count;
                        report.AppendLine($"{mapType,-20}{size,4}  {opponents + 1,7}   {spread,24}    {near,2} of {closest.Count,2}        {lost,3}" +
                                          (failed > 0 ? $"   ({failed} games failed to start)" : ""));
                    }

            File.WriteAllText(Path.Combine(folder, "starts.txt"), report.ToString());
        }

        // The splash screen, fully faded in
        private static void SaveSplash(string path)
        {
            var window = new SplashWindow();
            PixelTheme.Apply(window);   // as the Loaded handler would on screen
            window.ShowStill();
            var root = (System.Windows.FrameworkElement)window.Content;
            var size = new System.Windows.Size(window.Width, window.Height);
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The market window for a player with a mixed stockpile and one automatic rule set
        // The Economy window for the self-test's sample empire: a city on oil, a mine, kept and paying units
        private static void SaveEconomyWindow(string path)
        {
            Game game = EngineSelfTest.EconomySample();
            var window = new EconomyWindow(game, game.Players[0]);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.Width - 16, double.PositiveInfinity));
            var size = new System.Windows.Size(window.Width - 16, Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The Diplomacy window for a five-power game with one of each standing: an ally, a power on the player's side
        // that the player is not on, a bitter enemy, and a wary one allied with that enemy
        private static void SaveDiplomacyWindow(string path)
        {
            var game = new Game(8, 8, 5, 0, 0, 0);
            string[] names = { "Alessi", "Napoleon", "Cleopatra", "Genghis", "Hannibal" };
            for (int i = 0; i < names.Length; i++) game.Players[i].Name = names[i];
            Player you = game.Players[0];
            void Feel(int a, int b, int feeling) => game.Players[a].Feelings[b] = feeling;
            Feel(1, 0, 72); Feel(0, 1, 65);   // allied
            Feel(2, 0, 55); Feel(0, 2, 30);   // on your side; you are not on theirs
            Feel(3, 0, 8);  Feel(0, 3, 17);   // bitter enemies
            Feel(4, 0, 38); Feel(0, 4, 44);   // wary
            Feel(3, 4, 70); Feel(4, 3, 64);   // allied with each other
            for (int i = 1; i < names.Length; i++) you.RecordContact(i);
            SaveDiplomacyWindow(path, game);
        }

        // The Diplomacy window as the first player sees the given game, laid out at the height its cards need
        private static void SaveDiplomacyWindow(string path, Game game)
        {
            var window = new DiplomacyWindow(game, game.Players[0]);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.Width - 16, double.PositiveInfinity));
            var size = new System.Windows.Size(window.Width - 16, Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // Laid out off-screen like the market window. The dialog's own background is transparent (its frame has a
        // shadow), so the still is drawn over the game's dark blue to read as it does over the map.
        private static void SaveNameUnitDialog(string path, Unit unit, string rank, string offered)
        {
            var window = new NameUnitDialog(unit, rank, offered);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.MaxWidth, double.PositiveInfinity));
            var size = new System.Windows.Size(Math.Ceiling(Math.Max(root.DesiredSize.Width, window.MinWidth)), Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();

            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x14, 0x1C, 0x2B)), null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        private static void SaveMarketWindow(string path)
        {
            var game = new Game(6, 6, 2, 0, 0, 0);
            Player player = game.Players[0];
            player.HasMarket = true;
            player.Gold = 37; player.Steel = 86; player.Oil = 12;
            player.SetResource(ResourceType.Uranium, 3);
            game.Players[1].Steel = 140; game.Players[1].Oil = 20;
            game.MarketPool[ResourceType.Steel] = 64; game.MarketPool[ResourceType.Oil] = 31;
            player.MarketCeiling[ResourceType.Steel] = 40;
            Place(game, new Army(), 0, 1, 1);
            Place(game, new Army(), 1, 4, 4);

            var window = new MarketWindow(game, player, null);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.Width - 16, double.PositiveInfinity));
            var size = new System.Windows.Size(window.Width - 16, Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();

            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The Start Game dialog laid out off-screen at the size of its client area: the
        // window is 500 wide, and the frame takes about 16 of that. Its button row was once
        // wider than the room it had, which nothing but a look at the form would show.
        private static void SaveStartForm(string path, StartChoices choices)
        {
            var window = new StartGameForm(choices, rememberTo: null);   // given choices, never the player's own file
            PixelTheme.Apply(window);   // as the Loaded handler would on screen
            var root = (System.Windows.FrameworkElement)window.Content;
            var size = new System.Windows.Size(window.Width - 16, window.Height - 39);
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            // The scenario's list scrolls to the chosen power through the dispatcher, which nothing else runs here
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            root.UpdateLayout();

            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The combat window laid out off-screen, frozen after the second round of a made-up
        // fight. A layout check only: the animations cannot be seen in a still.
        private static void SaveCombatWindow(string path) => SaveCombatWindow(path, withFocus: false);

        // A repair mission or a re-entry at one moment of its show
        private static void SaveSpaceShow(string path, double seconds, bool repair)
        {
            var game = new Game(30, 30, 2, 0, 0, 0);
            var satellite = Place(game, new OrbitingSatellite { Orbit = OrbitType.Vertical }, 0, 12, 12);
            LaunchWindow window;
            if (repair)
            {
                satellite.TurnsToLive = 9;
                window = new LaunchWindow(satellite, null, "Commander", 5);
            }
            else
            {
                var crash = new Game.SatelliteCrash { Satellite = satellite, OwnerId = 0, At = satellite.Position, Place = "Avalon", UnitsDamaged = 1 };
                crash.UnitsLost.Add("Player 2's Tank");
                crash.UnitsLost.Add("Player 2's Army");
                window = new LaunchWindow(crash, "Commander");
            }
            Render(window, seconds, path);
        }

        // Mission Control with a few satellites: one about to fall, one steered, one with time to spare
        private static void SaveMissionControl(string path)
        {
            var game = new Game(40, 30, 2, 0, 0, 0);
            Player player = game.Players[0];
            player.HasHighTechnology = player.HasHighTechnology2 = true;
            var low = Place(game, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 0, 3, 4);
            low.TurnsToLive = 2;
            var aimed = Place(game, new OrbitingSatellite { Orbit = OrbitType.Vertical }, 0, 20, 2);
            aimed.TurnsToLive = 6;
            aimed.CrashTarget = new TilePosition(20, 14);
            Place(game, new GeosynchronousSatellite(), 0, 30, 20);
            var hunter = Place(game, new ASATSatellite(), 0, 8, 25);
            hunter.TurnsToLive = 11;
            var window = new MissionControlWindow(game, player);
            PixelTheme.Apply(window);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.Width - 16, double.PositiveInfinity));
            var size = new System.Windows.Size(window.Width - 16, Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The orbital station's shuttles: a launch to the station, or a landing, at one moment of its show
        private static void SaveShuttleShow(string path, double seconds, bool landing)
        {
            var game = new Game(30, 30, 2, 0, 0, 0);
            var station = Place(game, new OrbitalStation { Orbit = OrbitType.Vertical }, 0, 12, 12);
            var shuttle = new Shuttle { OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = station };
            var troops = new LandUnit[] { new Tank { OwnerId = 0 }, new Army { OwnerId = 0 } };
            City site = new City { OwnerId = 0, CustomName = "Avalon" };
            LaunchWindow window;
            if (landing)
            {
                var drop = new Game.ShuttleDrop { Shuttle = shuttle, OwnerId = 0, At = new TilePosition(14, 9), Place = "Carthage" };
                drop.Landed.AddRange(troops);
                window = new LaunchWindow(drop, "Commander");
            }
            else
            {
                shuttle.Cargo.AddRange(troops);
                station.Docked.Add(shuttle);
                window = new LaunchWindow(shuttle, station, site, "Commander");
            }
            Render(window, seconds, path);
        }

        // Mission Control with an orbital station: two shuttles docked, one with two troops aboard and one with one,
        // and a satellite beside it
        private static void SaveStationMissionControl(string path)
        {
            var game = new Game(40, 30, 2, 0, 0, 0);
            Player player = game.Players[0];
            player.HasHighTechnology = true;
            var station = Place(game, new OrbitalStation { Orbit = OrbitType.RightDiagonal }, 0, 14, 9);
            station.TurnsToLive = 17;
            foreach (LandUnit[] load in new[] { new LandUnit[] { new Tank { OwnerId = 0 }, new Army { OwnerId = 0, IsVeteran = true } }, new LandUnit[] { new Army { OwnerId = 0 } } })
            {
                var shuttle = new Shuttle { OwnerId = 0, Position = new TilePosition(-1, -1), CarriedBy = station };
                foreach (LandUnit rider in load) { rider.CarriedBy = shuttle; rider.Position = new TilePosition(-1, -1); shuttle.Cargo.Add(rider); }
                station.Docked.Add(shuttle);
            }
            Place(game, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 0, 3, 4).TurnsToLive = 12;
            var window = new MissionControlWindow(game, player);
            PixelTheme.Apply(window);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.Width - 16, double.PositiveInfinity));
            var size = new System.Windows.Size(window.Width - 16, Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // Mission Control with the two station-holding satellites of the space plan, a comms satellite and a missile
        // defence satellite, beside a geosynchronous one, so the three "holds station" cards can be compared
        private static void SaveCommsMissionControl(string path)
        {
            var game = new Game(40, 30, 2, 0, 0, 0);
            Player player = game.Players[0];
            player.HasHighTechnology = true;
            Place(game, new CommsSatellite(), 0, 12, 15).TurnsToLive = 33;
            Place(game, new MissileDefenceSatellite(), 0, 25, 10).TurnsToLive = 5;
            Place(game, new GeosynchronousSatellite(), 0, 30, 20);
            var window = new MissionControlWindow(game, player);
            PixelTheme.Apply(window);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(new System.Windows.Size(window.Width - 16, double.PositiveInfinity));
            var size = new System.Windows.Size(window.Width - 16, Math.Ceiling(root.DesiredSize.Height));
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(window.Background, null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        private static void Render(LaunchWindow window, double seconds, string path)
        {
            PixelTheme.Apply(window);
            window.ShowAt(seconds);
            var root = (System.Windows.FrameworkElement)window.Content;
            var size = new System.Windows.Size(window.Width, window.Height);
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The launch window at one moment of its show (seconds from the start)
        private static void SaveLaunch(string path, double seconds)
        {
            var game = new Game(4, 4, 2, 0, 0, 0);
            var satellite = Place(game, new OrbitingSatellite { Orbit = OrbitType.Horizontal }, 0, 1, 1);
            var window = new LaunchWindow(satellite, null, "Commander");
            PixelTheme.Apply(window);
            window.ShowAt(seconds);
            var root = (System.Windows.FrameworkElement)window.Content;
            var size = new System.Windows.Size(window.Width, window.Height);
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // withFocus: as the game opens it, with the Focus button(the plain still stays comparable with earlier runs)
        private static void SaveCombatWindow(string path, bool withFocus, bool named = false)
        {
            var game = new Game(4, 4, 2, 0, 0, 0);
            game.Players[0].Name = "Commander";
            game.Players[1].Name = "Rival";
            var attacker = Place(game, new Tank(), 0, 1, 1);
            var defender = Place(game, new Army(), 1, 2, 1);
            attacker.MaxLife = attacker.Life = 4;
            defender.MaxLife = defender.Life = 5;

            var result = new CombatResult
            {
                Attacker = attacker,
                Defender = defender,
                AttackerInitialLife = 4,
                DefenderInitialLife = 5,
                AttackerOriginalPosition = attacker.Position
            };
            if (named)
            {
                result.AttackerDesignationBefore = attacker.Designation = "The Grenadiers of the Guard";
                result.DefenderDesignationBefore = defender.Designation = "The Fighting Parrots";
            }
            result.Rounds.Add(new CombatRound { AttackerRoll = 71, AttackerScore = 78, DefenderRoll = 40, DefenderScore = 44, AttackerWon = true, AttackerLifeAfter = 4, DefenderLifeAfter = 4 });
            result.Rounds.Add(new CombatRound { AttackerRoll = 22, AttackerScore = 29, DefenderRoll = 88, DefenderScore = 92, AttackerWon = false, AttackerLifeAfter = 3, DefenderLifeAfter = 4 });

            var window = new CombatWindow(result, game.Players);
            if (withFocus) window.FocusRequested = _ => { };
            PixelTheme.Apply(window);   // as the Loaded handler would on screen
            window.ShowRoundForPreview(1);

            var root = (System.Windows.FrameworkElement)window.Content;
            var size = new System.Windows.Size(window.Width, window.Height);
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();

            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(root);
            Save(target, path);
            window.Close();
        }

        // The whole main window with a small game in progress, laid out off-screen: the
        // message log with one message of each kind, the resource chips, and an info panel.
        private static void SaveMainWindow(string path, bool showStructure, bool bombSight = false, bool deficit = false,
                                           int windowWidth = 1600, int windowHeight = 1000, string? missile = null, bool panelAtEnd = false,
                                           NewsStory? television = null, bool bomberPanel = false)
        {
            var settings = new GameSettings { MapSize = 50, NumberOfOpponents = 1, InitialTileSize = bombSight || missile != null ? 32 : 24, CommanderName = "Commander", Seed = 7 };
            var window = new MainWindow(settings);
            PixelTheme.Apply(window);   // as the Loaded handler would on screen
            if (bombSight) window.PrepareBombSightPreview(reachForPreview: 8);
            else if (deficit) window.PrepareDeficitPreview();
            else if (missile != null) window.PrepareMissilePreview(missile);
            else window.PrepareForPreview(showStructure);
            if (television != null) window.PreviewTelevision.ShowStill(television, 0, typed: 70, mouthOpen: true);
            // The bombing panel's place beside the television, without a mission: only where it stands is in question
            if (bomberPanel) window.BomberMissionPanel.Visibility = System.Windows.Visibility.Visible;

            var size = new System.Windows.Size(windowWidth, windowHeight);
            var root = (System.Windows.FrameworkElement)window.Content;
            root.Measure(size);
            root.Arrange(new System.Windows.Rect(size));
            root.UpdateLayout();

            // Let queued work run (the pass that swaps emoji in the panels for icons), then
            // lay out again.
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            root.UpdateLayout();
            if (panelAtEnd)
            {
                window.ScrollSidePanelToEndForPreview();
                root.UpdateLayout();
            }

            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var backdrop = new System.Windows.Media.DrawingVisual();
            using (var context = backdrop.RenderOpen())
                context.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(15, 20, 30)), null, new System.Windows.Rect(size));
            target.Render(backdrop);
            target.Render(root);
            Save(target, path);

            // The Civic Upgrades window, opened on the city in the panel (Industry owned, the city under siege
            // and damaged, so the cards show owned, available and blocked), as its own still
            if (showStructure)
            {
                Game game = window.PreviewGame;
                Player human = game.Players[0];
                Structure? home = human.Structures.FirstOrDefault(st => st is City || st is Base);
                human.Steel = 9;   // enough for some steel prices and not others
                var upgrades = new CivicUpgradesWindow(game, human, home, canBuy: true, (_, _) => false);
                PixelTheme.Apply(upgrades);
                var content = (System.Windows.FrameworkElement)upgrades.Content;
                // Laid out unscrolled, so the still shows every card; on screen the list scrolls
                upgrades.CardsScroll.MaxHeight = double.PositiveInfinity;
                content.Measure(new System.Windows.Size(upgrades.Width - 16, double.PositiveInfinity));
                var room = new System.Windows.Size(upgrades.Width - 16, Math.Ceiling(content.DesiredSize.Height));
                content.Arrange(new System.Windows.Rect(room));
                content.UpdateLayout();
                var picture = new RenderTargetBitmap((int)room.Width, (int)room.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                var ground = new System.Windows.Media.DrawingVisual();
                using (var context = ground.RenderOpen())
                    context.DrawRectangle(upgrades.Background, null, new System.Windows.Rect(room));
                picture.Render(ground);
                picture.Render(content);
                Save(picture, Path.Combine(Path.GetDirectoryName(path)!, Art.IsPixel ? "pixel_civic_upgrades.png" : "civic_upgrades.png"));
                upgrades.Close();
            }
        }

        // The stories the television stills show: the anchor alone, the science desk's two-shot, and a special report
        private static (NewsStory Anchor, NewsStory TwoShot, NewsStory Special) TelevisionStories()
        {
            NewsCommentators.Remark Line(NewsCommentators.Commentator who, NewsCommentators.Topic topic) =>
                new NewsCommentators.Remark { Who = who, Topic = topic, Line = who.Lines[topic][0] };
            var anchor = new NewsStory
            {
                Headline = "ENN reports Emperor Alessi's unit designated The Fighting Parrots has won a battle against Emperor Napoleon. 1 army lost. The unit has been promoted to Veteran.",
                Remark = Line(NewsCommentators.Pattoff, NewsCommentators.Topic.BattleWon)
            };
            var twoShot = new NewsStory
            {
                Headline = "ENN SPECIAL REPORT. Emperor Napoleon's orbiting satellite has fallen out of orbit and come down near Rome. 2 units on the ground were lost.",
                Remark = Line(NewsCommentators.Science, NewsCommentators.Topic.Reentry)
            };
            var special = new NewsStory
            {
                Headline = "ENN SPECIAL REPORT. Emperor Alessi has detonated a hydrogen bomb over Paris. It was held by Emperor Napoleon. Every enemy unit at the site was destroyed.",
                Remark = Line(NewsCommentators.Carly, NewsCommentators.Topic.HydrogenBomb)
            };
            return (anchor, twoShot, special);
        }

        /// <summary>
        /// The ENN television by itself, over the map's dark blue: idle, the anchor, the two-shot (Sagen and then
        /// Curie speaking), a special report, each commentator on their own set, and folded to its tab.
        /// </summary>
        private static void SaveTelevisionStills(string folder)
        {
            var (anchor, twoShot, special) = TelevisionStories();
            NewsStory Speaking(NewsCommentators.Commentator who, NewsCommentators.Topic topic) =>
                new NewsStory { Remark = new NewsCommentators.Remark { Who = who, Topic = topic, Line = who.Lines[topic][0] } };

            SaveTelevision(Path.Combine(folder, "tv_idle.png"), tv => tv.Turn = 12);
            SaveTelevision(Path.Combine(folder, "tv_anchor.png"), tv => tv.ShowStill(anchor, 0, typed: 70, mouthOpen: true));
            SaveTelevision(Path.Combine(folder, "tv_anchor_second_page.png"), tv => tv.ShowStill(anchor, 0, page: 1));
            SaveTelevision(Path.Combine(folder, "tv_two_shot_sagen.png"), tv => tv.ShowStill(twoShot, 1, mouthOpen: true));
            SaveTelevision(Path.Combine(folder, "tv_two_shot_curie.png"), tv => tv.ShowStill(twoShot, 2, typed: 30, mouthOpen: true));
            SaveTelevision(Path.Combine(folder, "tv_special_report.png"), tv => tv.ShowStill(special, 0, typed: 60, mouthOpen: true));
            SaveTelevision(Path.Combine(folder, "tv_carly.png"), tv => tv.ShowStill(special, 1));
            SaveTelevision(Path.Combine(folder, "tv_pattoff.png"), tv => tv.ShowStill(anchor, 1, mouthOpen: true));
            SaveTelevision(Path.Combine(folder, "tv_biff.png"), tv => tv.ShowStill(Speaking(NewsCommentators.Biff, NewsCommentators.Topic.HydrogenBomb), 0));
            SaveTelevision(Path.Combine(folder, "tv_quiet_turn.png"), tv => tv.ShowStill(Speaking(NewsCommentators.Biff, NewsCommentators.Topic.QuietTurn), 0));
            SaveTelevision(Path.Combine(folder, "tv_minimised.png"), tv => tv.Minimise());
        }

        private static void SaveTelevision(string path, Action<EnnTelevision> moment)
        {
            var tv = new EnnTelevision();
            moment(tv);
            var host = new System.Windows.Controls.Border
            {
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(15, 20, 30)),
                Padding = new System.Windows.Thickness(12),
                Child = tv
            };
            PixelTheme.Apply(host);   // as the main window's pass would do to it on screen
            host.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = new System.Windows.Size(Math.Ceiling(host.DesiredSize.Width), Math.Ceiling(host.DesiredSize.Height));
            host.Arrange(new System.Windows.Rect(size));
            host.UpdateLayout();
            var target = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(host);
            Save(target, path);
        }

        // Every icon in Themes/Icons.xaml on one sheet, with its key underneath.
        private static void SaveIconSheet(string path)
        {
            var icons = new System.Collections.Generic.List<(string name, System.Windows.Media.Geometry shape)>();
            foreach (System.Windows.ResourceDictionary dictionary in System.Windows.Application.Current.Resources.MergedDictionaries)
                foreach (object key in dictionary.Keys)
                    if (key is string name && name.StartsWith("Icon.") && dictionary[key] is System.Windows.Media.Geometry shape)
                        icons.Add((name.Substring(5), shape));
            icons.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            const int columns = 9, cell = 92, glyph = 44;
            int rows = (icons.Count + columns - 1) / columns;
            var visual = new System.Windows.Media.DrawingVisual();
            using (System.Windows.Media.DrawingContext context = visual.RenderOpen())
            {
                context.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(22, 28, 40)), null,
                    new System.Windows.Rect(0, 0, columns * cell, rows * cell));
                var typeface = new System.Windows.Media.Typeface("Segoe UI");
                for (int i = 0; i < icons.Count; i++)
                {
                    double x = (i % columns) * cell, y = (i / columns) * cell;
                    context.PushTransform(new System.Windows.Media.TranslateTransform(x + (cell - glyph) / 2.0, y + 12));
                    context.PushTransform(new System.Windows.Media.ScaleTransform(glyph / 24.0, glyph / 24.0));
                    context.DrawGeometry(System.Windows.Media.Brushes.White, null, icons[i].shape);
                    context.Pop();
                    context.Pop();

                    var label = new System.Windows.Media.FormattedText(icons[i].name, System.Globalization.CultureInfo.InvariantCulture,
                        System.Windows.FlowDirection.LeftToRight, typeface, 11, System.Windows.Media.Brushes.LightGray, 1.0);
                    context.DrawText(label, new System.Windows.Point(x + (cell - label.Width) / 2, y + glyph + 20));
                }
            }

            var target = new RenderTargetBitmap(columns * cell, rows * cell, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            target.Render(visual);
            Save(target, path);
        }

        private static void Save(BitmapSource bitmap, string path)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(path);
            encoder.Save(stream);
        }

        // 20 full renders of a 100x100 map at 32 px, everything visible.
        private static string TimeRenders()
        {
            const int size = 100, tileSize = 32, runs = 20;
            var game = new Game(size, size, 2, 0, 0, 0);
            var rand = new Random(12345);
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    var tile = game.Map.GetTile(new TilePosition(x, y));
                    // Coarse blobs of land in a sea, so coastlines are exercised too
                    bool land = Math.Sin(x * 0.21) + Math.Cos(y * 0.17) + Math.Sin((x + y) * 0.09) > 0.2;
                    if (!land) { tile.Terrain = TerrainType.Ocean; continue; }
                    int r = rand.Next(100);
                    tile.Terrain = r < 5 ? TerrainType.Mountain : r < 15 ? TerrainType.Hills
                                 : r < 35 ? TerrainType.Forest : TerrainType.Plains;
                    if (r > 95) Place(game, new Army(), 0, x, y);
                }
            MarkCoastalWater(game.Map);
            RevealAll(game, 0);

            var renderer = new MapRenderer(game, tileSize);
            renderer.RenderMap(game.Players[0]); // warm-up
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < runs; i++)
                renderer.RenderMap(game.Players[0]);
            watch.Stop();
            string report = $"{runs} renders of {size}x{size} at {tileSize}px: {watch.ElapsedMilliseconds} ms total, " +
                            $"{watch.ElapsedMilliseconds / (double)runs:F1} ms each";

            // Pixel style: a full render, and one animation tick over a 40x25-tile view (about a
            // 1280x800 map area), which is what the frame clock does four times a second
            var pixel = new MapRenderer(game, tileSize, ArtStyle.Pixel);
            pixel.RenderMap(game.Players[0]);
            watch.Restart();
            for (int i = 0; i < runs; i++)
                pixel.RenderMap(game.Players[0]);
            watch.Stop();
            double fullMs = watch.Elapsed.TotalMilliseconds / runs;

            const int ticks = 200;
            int moved = 0;
            watch.Restart();
            for (int i = 0; i < ticks; i++)
            {
                var tiles = pixel.AnimatedTiles(30, 30, 69, 54);
                moved = tiles.Count;
                pixel.AnimationFrame++;
                pixel.RedrawTiles(tiles);
            }
            watch.Stop();
            return report + Environment.NewLine +
                   $"Pixel style: a full render {fullMs:F1} ms; one animation tick over a 40x25 view " +
                   $"({moved} moving tiles) {watch.Elapsed.TotalMilliseconds / ticks:F2} ms";
        }

        private static Game BuildSampleGame()
        {
            const int w = 26, h = 16;
            var game = new Game(w, h, 3, 0, 0, 0);
            Map map = game.Map;

            // An island with one band per terrain, a bay, a lake and a one-tile strait for a bridge
            void Fill(int x0, int y0, int x1, int y1, TerrainType t)
            {
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        map.GetTile(new TilePosition(x, y)).Terrain = t;
            }
            Fill(2, 2, 22, 12, TerrainType.Plains);
            Fill(2, 2, 6, 5, TerrainType.Land);
            Fill(7, 2, 11, 6, TerrainType.Forest);
            Fill(12, 2, 16, 6, TerrainType.Hills);
            Fill(17, 2, 21, 6, TerrainType.Mountain);
            Fill(4, 8, 6, 10, TerrainType.Forest);
            Fill(14, 9, 15, 10, TerrainType.Hills);
            Fill(9, 9, 11, 10, TerrainType.Ocean);        // lake
            Fill(18, 7, 18, 12, TerrainType.Ocean);       // strait
            Fill(2, 12, 3, 12, TerrainType.Ocean);        // ragged corner
            Fill(22, 2, 22, 3, TerrainType.Ocean);
            Fill(1, 14, 3, 14, TerrainType.Plains);       // islet
            MarkCoastalWater(map);

            map.GetTile(new TilePosition(18, 9)).HasBridge = true;

            // Resources
            map.GetTile(new TilePosition(13, 4)).Resource = ResourceType.Steel;
            map.GetTile(new TilePosition(19, 5)).Resource = ResourceType.Uranium;
            map.GetTile(new TilePosition(5, 7)).Resource = ResourceType.Oil;
            map.GetTile(new TilePosition(8, 11)).Resource = ResourceType.Oil;
            game.Players[0].HasHighTechnology = true;

            // Structures
            AddStructure(game, typeof(City), 0, 4, 6);
            AddStructure(game, typeof(Base), 1, 20, 9);
            var damagedCity = AddStructure(game, typeof(City), 2, 13, 8);
            damagedCity.Life = damagedCity.MaxLife / 3;
            var mineTile = map.GetTile(new TilePosition(8, 11));
            var mine = new Mine(ResourceType.Oil) { StructureId = 900, OwnerId = 0, Position = mineTile.Position };
            mineTile.Structure = mine;
            mineTile.OwnerId = 0;
            mine.IsConnected = true;
            game.Players[0].Structures.Add(mine);
            map.GetTile(new TilePosition(13, 4)).OwnerId = 1;

            // A second mine of the viewer's whose supply line is cut, and an opponent's mine
            var cutTile = map.GetTile(new TilePosition(5, 7));
            var cutMine = new Mine(ResourceType.Oil) { StructureId = 901, OwnerId = 0, Position = cutTile.Position, IsConnected = false };
            cutTile.Structure = cutMine;
            cutTile.OwnerId = 0;
            game.Players[0].Structures.Add(cutMine);
            var enemyTile = map.GetTile(new TilePosition(13, 4));
            var enemyMine = new Mine(ResourceType.Steel) { StructureId = 902, OwnerId = 1, Position = enemyTile.Position };
            enemyMine.Life = enemyMine.MaxLife / 2;
            enemyTile.Structure = enemyMine;
            game.Players[1].Structures.Add(enemyMine);

            // Units: one of each kind that has its own look, plus veteran, damaged and stacked cases
            Place(game, new Army(), 0, 3, 3);
            Place(game, new Tank(), 0, 5, 3).IsVeteran = true;
            Place(game, new Artillery(), 0, 8, 7);
            Place(game, new AntiAircraft(), 0, 10, 7);
            Place(game, new Sapper(), 0, 6, 11);
            Place(game, new Miner(), 0, 7, 8);
            Place(game, new Spy(), 0, 9, 3);
            Place(game, new Fighter(), 0, 11, 4);
            Place(game, new Bomber(), 0, 12, 7);
            Place(game, new Tanker(), 0, 14, 7);
            var hurt = Place(game, new Tank(), 1, 16, 8);
            hurt.MaxLife = 4; hurt.Life = 1;
            Place(game, new Army(), 1, 19, 10);
            Place(game, new Army(), 1, 19, 10);          // stack of two
            Place(game, new Army(), 2, 15, 11).IsSleeping = true;   // an opponent's: no rest marker shown
            Place(game, new Army(), 0, 7, 3).IsSleeping = true;
            Place(game, new Tank(), 0, 8, 9).IsOnSentry = true;
            var garrison = Place(game, new Army(), 0, 4, 6);           // damaged unit standing on a city
            garrison.MaxLife = 3; garrison.Life = 1;
            for (int i = 0; i < 6; i++) Place(game, new Army(), 0, 12, 11);   // a stack of six
            Place(game, new Army(), 0, 16, 4);                         // ground unit under the orbiting satellite
            Place(game, new Destroyer(), 0, 1, 7);
            Place(game, new Submarine(), 0, 0, 9);
            Place(game, new Carrier(), 0, 1, 11);
            Place(game, new Battleship(), 1, 23, 6);
            Place(game, new PatrolBoat(), 1, 23, 9);
            Place(game, new Transport(), 2, 10, 14);
            var orbiter = new OrbitingSatellite();
            Place(game, orbiter, 0, 16, 4);
            Place(game, new GeosynchronousSatellite(), 0, 20, 3);
            Place(game, new ASATSatellite(), 1, 21, 11);

            // Fog: left part visible, a band explored, the right edge never seen
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                {
                    if (x >= 24) continue;                                   // hidden
                    game.Players[0].FogOfWar[new TilePosition(x, y)] =
                        x >= 22 || y >= 15 ? VisibilityLevel.Explored : VisibilityLevel.Visible;
                }

            return game;
        }

        private static Structure AddStructure(Game game, Type type, int owner, int x, int y)
        {
            var pos = new TilePosition(x, y);
            Structure s = game.CreateStructure(type, pos, owner);
            game.Players[owner].Structures.Add(s);
            var tile = game.Map.GetTile(pos);
            tile.Structure = s;
            tile.OwnerId = owner;
            return s;
        }

        private static T Place<T>(Game game, T unit, int owner, int x, int y) where T : Unit
        {
            unit.UnitId = game.NextUnitId();
            unit.OwnerId = owner;
            unit.Position = new TilePosition(x, y);
            game.Players[owner].Units.Add(unit);
            game.Map.GetTile(unit.Position).Units.Add(unit);
            return unit;
        }

        private static void RevealAll(Game game, int player)
        {
            for (int x = 0; x < game.Map.Width; x++)
                for (int y = 0; y < game.Map.Height; y++)
                    game.Players[player].FogOfWar[new TilePosition(x, y)] = VisibilityLevel.Visible;
        }

        // Same rule the game's map generator applies: ocean touching land becomes coastal water.
        private static void MarkCoastalWater(Map map)
        {
            for (int x = 0; x < map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var tile = map.GetTile(new TilePosition(x, y));
                    if (tile.Terrain == TerrainType.Ocean && tile.IsCoastalWater(map))
                        tile.Terrain = TerrainType.CoastalWater;
                }
        }
    }
}
