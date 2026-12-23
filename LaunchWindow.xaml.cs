using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace EmpireGame
{
    /// <summary>
    /// The pomp and circumstance of space, in three shows on one stage:
    ///   a launch, when one of the player's satellites is built: a countdown on the pad, liftoff in smoke and
    ///   flame, the climb from blue sky into a field of stars, and the satellite unfolding in orbit;
    ///   a repair mission: the same countdown and climb, ending with the crew docked at the chosen satellite;
    ///   a re-entry, when a satellite falls out of orbit: it tumbles out of the dark, burns up through the sky
    ///   and hits the ground in a flash;
    ///   a shuttle launch: the launch's countdown and climb, ending with the orbital station it docks at;
    ///   a landing, when a shuttle drops its troops: re-entry fire, then retro-rockets and a soft touchdown.
    /// Each runs about six seconds; a click or a key jumps to the end.
    ///
    /// Everything on the scene is placed by <see cref="Show(double)"/> from one clock in seconds, not by
    /// storyboards, so skipping is setting the clock to the end, and the preview can draw any moment of it
    /// (ShowAt). It changes nothing in the game: what it shows has already happened.
    /// </summary>
    public partial class LaunchWindow : Window
    {
        public const double Countdown = 2.4, Ascent = 2.8, Unfold = 1.3;
        public static double Length => Countdown + Ascent + Unfold;

        // Re-entry: drifting, falling, and the impact
        public const double Drift = 1.0, Fall = 2.8, Aftermath = 2.2;
        public static double ReentryLength => Drift + Fall + Aftermath;

        // A shuttle's landing: burning in, braking on its retro-rockets, and settling in its own dust
        public const double Burn = 2.2, Brake = 1.8, Settle = 1.2;
        public static double LandingLength => Burn + Brake + Settle;

        private enum Show_ { Launch, Repair, Reentry, Shuttle, Landing }
        private readonly Show_ kind;

        /// <summary>How long this window's show runs.</summary>
        public double Duration => kind == Show_.Reentry ? ReentryLength : kind == Show_.Landing ? LandingLength : Length;

        // Shows that come down rather than go up: no pad, no rocket
        private bool Descending => kind == Show_.Reentry || kind == Show_.Landing;

        private const double W = 488, H = 480, PadY = 400;

        private readonly Rectangle day = new Rectangle { Width = W, Height = H };
        private readonly Rectangle space = new Rectangle { Width = W, Height = H, Opacity = 0 };
        private readonly List<Ellipse> stars = new List<Ellipse>();
        private readonly Canvas ground = new Canvas { Width = W, Height = H };
        private readonly Canvas pad = new Canvas { Width = W, Height = H };
        private readonly Canvas rocket = new Canvas { Width = 80, Height = 150 };
        private readonly Ellipse flameOuter = new Ellipse { Width = 34, Height = 60 };
        private readonly Ellipse flameInner = new Ellipse { Width = 18, Height = 34 };
        private readonly List<Ellipse> smoke = new List<Ellipse>();
        private readonly TextBlock countdown = new TextBlock { FontSize = 64, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        private readonly Image satellite = new Image { Width = 112, Height = 112, Opacity = 0 };

        // Re-entry only
        private readonly Ellipse fireball = new Ellipse { Opacity = 0 };
        private readonly List<Ellipse> trail = new List<Ellipse>();
        private readonly Ellipse blast = new Ellipse { Opacity = 0 };
        private readonly Ellipse crater = new Ellipse { Width = 150, Height = 26, Opacity = 0, Fill = new SolidColorBrush(Color.FromRgb(0x3A, 0x2C, 0x22)) };
        private readonly Rectangle flash = new Rectangle { Width = W, Height = H, Fill = Brushes.White, Opacity = 0 };

        // Landing only: the retro-rockets' flame under the shuttle
        private readonly Ellipse retroOuter = new Ellipse { Width = 30, Height = 50, Opacity = 0, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x1E)) };
        private readonly Ellipse retroInner = new Ellipse { Width = 16, Height = 28, Opacity = 0, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0xE8, 0x6A)) };
        private string brakeCaption = "";

        private readonly DispatcherTimer clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        private DateTime started;
        private bool finished;
        private readonly string satelliteName, startCaption, climbCaption, endCaption;

        // The colour the owner is drawn in (MapRenderer.Paint), passed in by the window, which has the game: a scenario
        // power keeps its own colour wherever the human's choice put it in the list. -1, as the preview stills pass, for
        // the colour of the owner's place.
        private readonly int paint;

        private int PaintOf(Unit unit) => paint >= 0 ? paint : unit.OwnerId;

        /// <summary>A satellite going up.</summary>
        public LaunchWindow(Unit unit, Structure? site, string ownerName, int paint = -1)
        {
            InitializeComponent();
            this.paint = paint;
            kind = Show_.Launch;
            satelliteName = NameOf(unit);
            string orbitLine = unit switch
            {
                OrbitingSatellite orbiting => $"{Game.OrbitName(orbiting.Orbit)} orbit, {OrbitingSatellite.StepsPerRound} squares a round",
                OrbitalStation station => $"{Game.OrbitName(station.Orbit)} orbit, {OrbitingSatellite.StepsPerRound} squares a round, docks for {OrbitalStation.DockCapacity} shuttles",
                ASATSatellite => "Polar orbit, hunting enemy satellites",
                GeosynchronousSatellite => "Geosynchronous: choose where over the world it will hold station",
                MissileDefenceSatellite => $"Choose the square it guards: it stops {MissileDefenceSatellite.InterceptChance * 100:0}% of enemy ICBMs aimed within {MissileDefenceSatellite.FootprintRadius} squares",
                CommsSatellite => $"Choose the square it serves: no sapper cuts your supply lines within {CommsSatellite.FootprintRadius} squares",
                _ => "In orbit"
            };
            if (unit is Satellite up) orbitLine += $", {up.TurnsToLive} rounds of life";
            SubtitleText.Text = $"{ownerName}'s {satelliteName}" + (site != null ? $", from {site.GetName()}" : "");
            startCaption = "All systems go.";
            climbCaption = "Liftoff! Clearing the tower.";
            endCaption = $"{satelliteName} is in orbit. {orbitLine}.";
            Start(unit);
        }

        /// <summary>A repair crew going up to <paramref name="target"/>, which has already been given its rounds.</summary>
        public LaunchWindow(Satellite target, Structure? site, string ownerName, int roundsAdded, int paint = -1)
        {
            InitializeComponent();
            this.paint = paint;
            kind = Show_.Repair;
            satelliteName = NameOf(target);
            TitleText.Text = "REPAIR MISSION";
            SubtitleText.Text = $"{ownerName}'s repair crew for the {satelliteName}" + (site != null ? $", from {site.GetName()}" : "");
            startCaption = $"Repair crew aboard. Target: the {satelliteName} at ({target.Position.X},{target.Position.Y}).";
            climbCaption = $"Liftoff! On course for the {satelliteName}.";
            endCaption = $"Docked with the {satelliteName}: +{roundsAdded} rounds in orbit, {target.TurnsToLive} left.";
            Start(target);
        }

        /// <summary>A satellite falling out of orbit and where it came down.</summary>
        public LaunchWindow(Game.SatelliteCrash crash, string ownerName, int paint = -1)
        {
            InitializeComponent();
            this.paint = paint;
            kind = Show_.Reentry;
            satelliteName = NameOf(crash.Satellite);
            TitleText.Text = "RE-ENTRY";
            TitleText.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x45));
            SubtitleText.Text = $"{ownerName}'s {satelliteName}" + (crash.Steered ? ", brought down on target" : ", out of orbit");
            startCaption = crash.Steered ? "Retro-rockets firing. Bringing it down." : "Its orbit has decayed. It is coming down.";
            climbCaption = "Re-entry! Burning up as it falls.";

            string where = crash.Place != null ? $"near {crash.Place}" : "in open country";
            var hits = new List<string>();
            if (crash.UnitsLost.Count > 0) hits.Add(crash.UnitsLost.Count == 1 ? "1 unit lost" : $"{crash.UnitsLost.Count} units lost");
            if (crash.UnitsDamaged > 0) hits.Add(crash.UnitsDamaged == 1 ? "1 unit damaged" : $"{crash.UnitsDamaged} units damaged");
            if (crash.StructuresHit.Count > 0) hits.Add(crash.StructuresHit.Count == 1 ? $"{crash.StructuresHit[0].GetName()} hit" : $"{crash.StructuresHit.Count} structures hit");
            int side = 2 * Game.CrashRadius + 1;
            endCaption = $"Impact at ({crash.At.X},{crash.At.Y}), {where}: {Game.CrashDamage} damage across {side}×{side} squares. "
                       + (hits.Count > 0 ? string.Join(", ", hits) + "." : "Nothing on the ground was hit.");
            Start(crash.Satellite);
        }

        /// <summary>A shuttle going up with its troops to <paramref name="station"/>, where it has already docked.</summary>
        public LaunchWindow(Shuttle shuttle, OrbitalStation station, Structure? site, string ownerName, int paint = -1)
        {
            InitializeComponent();
            this.paint = paint;
            kind = Show_.Shuttle;
            satelliteName = NameOf(station);
            string troops = Troops(shuttle.Cargo);
            TitleText.Text = "SHUTTLE LAUNCH";
            SubtitleText.Text = $"{ownerName}'s shuttle to the {satelliteName}" + (site != null ? $", from {site.GetName()}" : "");
            startCaption = $"{troops} aboard. Target: the {satelliteName}.";
            climbCaption = "Liftoff! On course for the station.";
            int inUse = station.Docked.Count;
            endCaption = $"Docked with the {satelliteName}: {troops} wait aboard. {inUse} of {OrbitalStation.DockCapacity} docks in use.";
            Start(station);
        }

        /// <summary>A shuttle coming down with its troops at the drop's square. The troops are already there.</summary>
        public LaunchWindow(Game.ShuttleDrop drop, string ownerName, int paint = -1)
        {
            InitializeComponent();
            this.paint = paint;
            kind = Show_.Landing;
            satelliteName = "shuttle";
            string troops = Troops(drop.Landed);
            TitleText.Text = "LANDING";
            TitleText.Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0xE9, 0x9A));
            SubtitleText.Text = $"{ownerName}'s shuttle, down from the orbital station";
            startCaption = "De-orbit burn complete. The shuttle is coming down.";
            climbCaption = "Re-entry! The heat shield is glowing.";
            brakeCaption = "Retro-rockets firing. Slowing for touchdown.";
            string where = drop.Place != null ? $"near {drop.Place}" : "in open country";
            endCaption = $"Touchdown at ({drop.At.X},{drop.At.Y}), {where}. {troops} {(drop.Landed.Count == 1 ? "is" : "are")} on the ground; the shuttle is spent.";
            Start(drop.Shuttle);
        }

        // "Tank and Army"
        private static string Troops(IEnumerable<Unit> units)
        {
            var names = units.Select(u => u.GetName()).ToList();
            return names.Count == 0 ? "Nobody" : string.Join(" and ", names);
        }

        private static string NameOf(Unit unit) => unit is Satellite s ? s.DisplayName
            : System.Text.RegularExpressions.Regex.Replace(unit.GetName(), "(?<=[a-z])(?=[A-Z])", " ");

        private void Start(Unit unit)
        {
            BuildScene(unit);
            Show(0);
            Loaded += (_, _) =>
            {
                started = DateTime.Now;
                clock.Tick += (_, _) => Show((DateTime.Now - started).TotalSeconds);
                clock.Start();
            };
            Closed += (_, _) => clock.Stop();
        }

        /// <summary>For the preview stills: the scene at a given moment, without the clock.</summary>
        internal void ShowAt(double seconds) => Show(seconds);

        private void BuildScene(Unit unit)
        {
            day.Fill = new LinearGradientBrush(Color.FromRgb(0x3E, 0x9B, 0xE0), Color.FromRgb(0xC4, 0xE9, 0xFF), 90);
            space.Fill = new LinearGradientBrush(Color.FromRgb(0x02, 0x03, 0x0B), Color.FromRgb(0x10, 0x16, 0x3A), 90);
            Scene.Children.Add(day);
            Scene.Children.Add(space);

            var random = new Random(7);   // the same sky every time
            for (int i = 0; i < 90; i++)
            {
                double size = random.NextDouble() < 0.15 ? 3 : 1.6;
                var star = new Ellipse { Width = size, Height = size, Fill = Brushes.White, Opacity = 0, Tag = 0.4 + random.NextDouble() * 0.6 };
                Canvas.SetLeft(star, random.NextDouble() * W);
                Canvas.SetTop(star, random.NextDouble() * H);
                stars.Add(star);
                Scene.Children.Add(star);
            }

            // The ground: grass, and for a launch the pad with a gantry beside it
            var grass = new Rectangle { Width = W, Height = H - PadY, Fill = new SolidColorBrush(Color.FromRgb(0x5E, 0xA8, 0x4A)) };
            Canvas.SetTop(grass, PadY);
            var slab = new Rectangle { Width = 120, Height = 14, Fill = new SolidColorBrush(Color.FromRgb(0x6A, 0x70, 0x80)) };
            Canvas.SetLeft(slab, W / 2 - 60); Canvas.SetTop(slab, PadY - 6);
            var gantry = new Rectangle { Width = 14, Height = 170, Fill = new SolidColorBrush(Color.FromRgb(0xC0, 0x4A, 0x3A)) };
            Canvas.SetLeft(gantry, W / 2 + 46); Canvas.SetTop(gantry, PadY - 170);
            for (int i = 0; i < 6; i++)
            {
                var arm = new Rectangle { Width = 26, Height = 4, Fill = gantry.Fill };
                Canvas.SetLeft(arm, W / 2 + 22); Canvas.SetTop(arm, PadY - 160 + i * 26);
                pad.Children.Add(arm);
            }
            pad.Children.Add(gantry);
            pad.Children.Add(slab);
            ground.Children.Add(grass);
            Canvas.SetLeft(crater, W / 2 - 75); Canvas.SetTop(crater, PadY - 4);
            ground.Children.Add(crater);
            ground.Children.Add(pad);
            pad.Visibility = Descending ? Visibility.Collapsed : Visibility.Visible;
            ground.RenderTransform = new TranslateTransform();
            Scene.Children.Add(ground);

            for (int i = 0; i < 10; i++)
            {
                var puff = new Ellipse { Width = 40, Height = 40, Fill = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xF2)), Opacity = 0 };
                smoke.Add(puff);
                Scene.Children.Add(puff);
            }

            // The rocket: the pack's in pixel style, otherwise a drawn one; the flame under it
            flameOuter.Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x1E));
            flameInner.Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0xE8, 0x6A));
            Canvas.SetLeft(flameOuter, 40 - 17); Canvas.SetTop(flameOuter, 112);
            Canvas.SetLeft(flameInner, 40 - 9); Canvas.SetTop(flameInner, 114);
            rocket.Children.Add(flameOuter);
            rocket.Children.Add(flameInner);
            if (Art.IsPixel && PixelArt.Scenery("Rocket", PaintOf(unit)) is BitmapSource pixelRocket)
            {
                var image = new Image { Source = pixelRocket, Width = 80, Height = 80 };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
                Canvas.SetTop(image, 40);
                rocket.Children.Add(image);
            }
            else
            {
                Color owner = MapRenderer.PlayerColor(PaintOf(unit));
                var body = new Path
                {
                    Data = Geometry.Parse("M 40,0 C 54,18 56,40 56,62 L 56,108 L 24,108 L 24,62 C 24,40 26,18 40,0 Z"),
                    Fill = new LinearGradientBrush(Colors.White, Color.FromRgb(0xC8, 0xD0, 0xDC), 0),
                    Stroke = new SolidColorBrush(Color.FromRgb(0x50, 0x58, 0x68)), StrokeThickness = 1.5
                };
                var fins = new Path
                {
                    Data = Geometry.Parse("M 24,84 L 10,116 L 24,108 Z M 56,84 L 70,116 L 56,108 Z"),
                    Fill = new SolidColorBrush(owner)
                };
                var band = new Rectangle { Width = 32, Height = 8, Fill = new SolidColorBrush(owner) };
                Canvas.SetLeft(band, 24); Canvas.SetTop(band, 56);
                var window = new Ellipse { Width = 12, Height = 12, Fill = new SolidColorBrush(Color.FromRgb(0x46, 0xC4, 0xE4)), Stroke = Brushes.DimGray };
                Canvas.SetLeft(window, 34); Canvas.SetTop(window, 30);
                rocket.Children.Add(fins);
                rocket.Children.Add(body);
                rocket.Children.Add(band);
                rocket.Children.Add(window);
            }
            rocket.RenderTransform = new TranslateTransform();
            Canvas.SetLeft(rocket, W / 2 - 40);
            Canvas.SetTop(rocket, PadY - 120);
            rocket.Visibility = Descending ? Visibility.Collapsed : Visibility.Visible;
            Scene.Children.Add(rocket);

            // Re-entry: the trail of fire, the fireball round the satellite, the blast
            var fire = new RadialGradientBrush(Color.FromArgb(0xFF, 0xFF, 0xF0, 0x9A), Color.FromArgb(0x00, 0xFF, 0x50, 0x10));
            fire.GradientStops.Insert(1, new GradientStop(Color.FromArgb(0xE0, 0xFF, 0x8A, 0x1E), 0.45));
            for (int i = 0; i < 7; i++)
            {
                var ember = new Ellipse { Fill = fire, Opacity = 0 };
                trail.Add(ember);
                Scene.Children.Add(ember);
            }
            fireball.Fill = fire;
            Scene.Children.Add(fireball);
            Scene.Children.Add(retroOuter);
            Scene.Children.Add(retroInner);

            // The satellite as the map draws it, larger
            satellite.Source = Art.IsPixel && PixelArt.Unit(unit.GetType().Name, PaintOf(unit)) is BitmapSource pixel
                ? pixel : MapRenderer.GetIconSource(unit.GetType().Name, false, PaintOf(unit));
            Art.ApplyScaling(satellite);
            satellite.RenderTransform = new TransformGroup { Children = { new ScaleTransform(0.2, 0.2, 56, 56), new RotateTransform(-90, 56, 56) } };
            Canvas.SetLeft(satellite, W / 2 - 56);
            Canvas.SetTop(satellite, H / 2 - 70);
            Scene.Children.Add(satellite);

            blast.Fill = new RadialGradientBrush(Color.FromArgb(0xFF, 0xFF, 0xF4, 0xC0), Color.FromArgb(0x00, 0xE0, 0x40, 0x10))
            {
                GradientStops = { new GradientStop(Color.FromArgb(0xE8, 0xFF, 0x7A, 0x1E), 0.5) }
            };
            Scene.Children.Add(blast);
            Scene.Children.Add(flash);

            Canvas.SetTop(countdown, 70);
            Scene.Children.Add(countdown);
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        private static double EaseIn(double t) => t * t * t;
        private static double EaseOut(double t) => 1 - Math.Pow(1 - t, 3);

        private void Show(double t)
        {
            if (kind == Show_.Reentry) ShowReentry(t);
            else if (kind == Show_.Landing) ShowLanding(t);
            else ShowLaunch(t);

            if (t >= Duration && !finished)
            {
                finished = true;
                clock.Stop();
                ContinueButton.Content = "Continue";
                CaptionText.Text = endCaption;
            }
        }

        private void ShowLaunch(double t)
        {
            // Countdown: 3, 2, 1, then LIFTOFF as the engines light
            double step = Countdown / 4;
            string count = t < step ? "3" : t < 2 * step ? "2" : t < 3 * step ? "1" : t < Countdown + 0.5 ? "LIFTOFF!" : "";
            countdown.Text = count;
            countdown.FontSize = count.Length > 1 ? 44 : 72;
            countdown.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(countdown, (W - countdown.DesiredSize.Width) / 2);
            countdown.Opacity = count.Length == 0 ? 0 : 1 - (t % step) / step * 0.5;

            // Engines: a flicker from the last second of the count until the rocket is gone
            bool burning = t > 3 * step && t < Countdown + Ascent;
            double flicker = 0.75 + 0.25 * Math.Sin(t * 47) * Math.Sin(t * 31);
            flameOuter.Opacity = burning ? 0.95 : 0;
            flameInner.Opacity = burning ? 1 : 0;
            flameOuter.Height = 60 * (burning ? flicker + Clamp01((t - Countdown) / Ascent) * 0.6 : 1);
            flameInner.Height = 34 * (burning ? flicker : 1);

            // Climb: the rocket rises, the ground falls away, the sky turns to space and the stars come out
            double climb = Clamp01((t - Countdown) / Ascent);
            ((TranslateTransform)rocket.RenderTransform).Y = -EaseIn(climb) * (PadY + 40);
            ((TranslateTransform)ground.RenderTransform).Y = EaseIn(Clamp01(climb * 1.6)) * (H - PadY + 200);
            double night = Clamp01((climb - 0.15) / 0.6);
            space.Opacity = night;
            foreach (Ellipse star in stars)
                star.Opacity = night * (double)star.Tag;

            // Smoke rolling out from the pad at liftoff, fading as it climbs away
            for (int i = 0; i < smoke.Count; i++)
            {
                double age = t - 3 * step - i * 0.12;
                if (age <= 0 || age > 2.2) { smoke[i].Opacity = 0; continue; }
                double spread = (i % 2 == 0 ? -1 : 1) * (20 + age * 60 + i * 6);
                double size = 30 + age * 50;
                smoke[i].Width = smoke[i].Height = size;
                Canvas.SetLeft(smoke[i], W / 2 + spread - size / 2);
                Canvas.SetTop(smoke[i], PadY - size / 2 - age * 14 + ((TranslateTransform)ground.RenderTransform).Y);
                smoke[i].Opacity = 0.85 * (1 - age / 2.2);
            }

            // In orbit: the satellite turns in from the dark and opens out
            double unfold = Clamp01((t - Countdown - Ascent) / Unfold);
            satellite.Opacity = unfold == 0 ? 0 : Clamp01(unfold * 3);
            var parts = ((TransformGroup)satellite.RenderTransform).Children;
            double scale = 0.2 + 0.8 * EaseOut(unfold);
            ((ScaleTransform)parts[0]).ScaleX = ((ScaleTransform)parts[0]).ScaleY = scale;
            ((RotateTransform)parts[1]).Angle = -90 * (1 - EaseOut(unfold));

            CaptionText.Text = t < Countdown ? startCaption : t < Countdown + Ascent ? climbCaption : endCaption;
        }

        // Where the falling satellite's centre is at time t: drifting near the top, then dropping onto the ground
        private static Point FallingAt(double t)
        {
            double fall = EaseIn(Clamp01((t - Drift) / Fall));
            double x = W / 2 + 90 - 90 * fall + 6 * Math.Sin(t * 1.7);
            double y = 90 + 10 * Math.Sin(t * 1.3) * (1 - fall) + fall * (PadY - 90);
            return new Point(x, y);
        }

        private void ShowReentry(double t)
        {
            countdown.Opacity = 0;
            double impact = Drift + Fall;
            double fall = Clamp01((t - Drift) / Fall);

            // The sky: space turning to day as it comes down; the ground rising to meet it
            double night = 1 - Clamp01((fall - 0.35) / 0.5);
            space.Opacity = night;
            foreach (Ellipse star in stars)
                star.Opacity = night * (double)star.Tag;
            ((TranslateTransform)ground.RenderTransform).Y = (1 - EaseOut(Clamp01((fall - 0.4) / 0.6))) * (H - PadY + 40);

            // The satellite tumbling, shrinking a little as it burns
            Point at = FallingAt(t);
            bool falling = t < impact;
            satellite.Opacity = falling ? 1 : 0;
            Canvas.SetLeft(satellite, at.X - 56);
            Canvas.SetTop(satellite, at.Y - 56);
            var parts = ((TransformGroup)satellite.RenderTransform).Children;
            double scale = 0.8 - 0.35 * fall;
            ((ScaleTransform)parts[0]).ScaleX = ((ScaleTransform)parts[0]).ScaleY = scale;
            ((RotateTransform)parts[1]).Angle = t * 150;

            // Fire round it once it meets the air, and a trail of embers behind
            double heat = falling ? Clamp01((fall - 0.12) / 0.3) : 0;
            double flicker = 0.85 + 0.15 * Math.Sin(t * 41);
            double ball = (60 + 70 * fall) * flicker;
            fireball.Width = fireball.Height = ball;
            Canvas.SetLeft(fireball, at.X - ball / 2);
            Canvas.SetTop(fireball, at.Y - ball / 2 - 10);
            fireball.Opacity = heat * 0.9;
            for (int i = 0; i < trail.Count; i++)
            {
                Point back = FallingAt(t - (i + 1) * 0.07);
                double size = ball * (0.85 - i * 0.1);
                trail[i].Width = trail[i].Height = Math.Max(4, size);
                Canvas.SetLeft(trail[i], back.X - size / 2);
                Canvas.SetTop(trail[i], back.Y - size / 2 - 12);
                trail[i].Opacity = heat * (0.7 - i * 0.09);
            }

            // Impact: a white flash, a fireball spreading over the ground, smoke, and the crater left behind
            double since = t - impact;
            flash.Opacity = since < 0 ? 0 : Clamp01(1 - since / 0.45) * 0.9;
            double spread = Clamp01(since / 0.6);
            double size2 = 30 + 300 * EaseOut(spread);
            blast.Width = size2; blast.Height = size2 * 0.62;
            Canvas.SetLeft(blast, W / 2 - size2 / 2);
            Canvas.SetTop(blast, PadY - size2 * 0.38);
            blast.Opacity = since < 0 ? 0 : Clamp01(1 - (since - 0.6) / 1.2);
            crater.Opacity = since < 0 ? 0 : Clamp01(since / 0.4);

            for (int i = 0; i < smoke.Count; i++)
            {
                double age = since - 0.2 - i * 0.08;
                if (age <= 0 || age > Aftermath) { smoke[i].Opacity = 0; continue; }
                double side = (i % 2 == 0 ? -1 : 1) * (10 + age * 45 + i * 7);
                double size = 34 + age * 46;
                smoke[i].Width = smoke[i].Height = size;
                smoke[i].Fill = i % 3 == 0 ? new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x5A)) : new SolidColorBrush(Color.FromRgb(0x8C, 0x8C, 0x92));
                Canvas.SetLeft(smoke[i], W / 2 + side - size / 2);
                Canvas.SetTop(smoke[i], PadY - size / 2 - age * 55);
                smoke[i].Opacity = 0.85 * (1 - age / Aftermath);
            }

            CaptionText.Text = t < Drift ? startCaption : t < impact ? climbCaption : endCaption;
        }

        // Where the landing shuttle's centre is at time t: falling faster through the burn, then braking to rest on
        // the ground. The two halves meet at the same height and speed is never negative, so it never bounces.
        private static Point LandingAt(double t)
        {
            const double top = 60, handover = 250, rest = PadY - 30;
            double y = t < Burn
                ? top + (handover - top) * EaseIn(Clamp01(t / Burn))
                : handover + (rest - handover) * EaseOut(Clamp01((t - Burn) / Brake));
            double drift = Clamp01(t / (Burn + Brake));
            return new Point(W / 2 + 70 * (1 - EaseOut(drift)) + 4 * Math.Sin(t * 2.1) * (1 - drift), y);
        }

        private void ShowLanding(double t)
        {
            countdown.Opacity = 0;
            double down = Burn + Brake;

            // Space giving way to sky as it burns in, and the ground rising to meet it while it brakes
            double night = 1 - Clamp01((t - 0.6) / (Burn - 0.4));
            space.Opacity = night;
            foreach (Ellipse star in stars)
                star.Opacity = night * (double)star.Tag;
            ((TranslateTransform)ground.RenderTransform).Y = (1 - EaseOut(Clamp01((t - Burn * 0.6) / (Brake + Burn * 0.4)))) * (H - PadY + 40);

            // The shuttle, upright, nose a little into the wind while it burns
            Point at = LandingAt(t);
            satellite.Opacity = 1;
            Canvas.SetLeft(satellite, at.X - 56);
            Canvas.SetTop(satellite, at.Y - 56);
            var parts = ((TransformGroup)satellite.RenderTransform).Children;
            ((ScaleTransform)parts[0]).ScaleX = ((ScaleTransform)parts[0]).ScaleY = 0.6;
            ((RotateTransform)parts[1]).Angle = -12 * (1 - Clamp01(t / down));

            // Re-entry fire round it through the burn, gone before the rockets light
            double heat = Clamp01(t / 0.6) * (1 - Clamp01((t - Burn + 0.5) / 0.5));
            double flicker = 0.85 + 0.15 * Math.Sin(t * 41);
            double ball = 90 * flicker;
            fireball.Width = fireball.Height = ball;
            Canvas.SetLeft(fireball, at.X - ball / 2);
            Canvas.SetTop(fireball, at.Y - ball / 2 + 8);
            fireball.Opacity = heat * 0.85;
            for (int i = 0; i < trail.Count; i++)
            {
                Point back = LandingAt(Math.Max(0, t - (i + 1) * 0.07));
                double size = ball * (0.8 - i * 0.1);
                trail[i].Width = trail[i].Height = Math.Max(4, size);
                Canvas.SetLeft(trail[i], back.X - size / 2);
                Canvas.SetTop(trail[i], back.Y - size / 2 - 10);
                trail[i].Opacity = heat * (0.6 - i * 0.08);
            }

            // Retro-rockets: a flame under it from the end of the burn until it is down
            bool braking = t > Burn - 0.2 && t < down;
            double thrust = braking ? (0.8 + 0.2 * Math.Sin(t * 47) * Math.Sin(t * 29)) * (1 - 0.5 * Clamp01((t - Burn) / Brake)) : 0;
            retroOuter.Height = 50 * thrust + 1;
            retroInner.Height = 28 * thrust + 1;
            Canvas.SetLeft(retroOuter, at.X - 15); Canvas.SetTop(retroOuter, at.Y + 26);
            Canvas.SetLeft(retroInner, at.X - 8); Canvas.SetTop(retroInner, at.Y + 28);
            retroOuter.Opacity = braking ? 0.9 : 0;
            retroInner.Opacity = braking ? 1 : 0;

            // Touchdown: dust blown out sideways from under it, settling
            for (int i = 0; i < smoke.Count; i++)
            {
                double age = t - down + 0.5 - i * 0.06;
                if (age <= 0 || age > Settle + 0.5) { smoke[i].Opacity = 0; continue; }
                double side = (i % 2 == 0 ? -1 : 1) * (14 + age * 70 + i * 5);
                double size = 24 + age * 30;
                smoke[i].Width = smoke[i].Height = size;
                smoke[i].Fill = new SolidColorBrush(Color.FromRgb(0xC8, 0xB8, 0x96));
                Canvas.SetLeft(smoke[i], at.X + side - size / 2);
                Canvas.SetTop(smoke[i], PadY - size / 2 - age * 12);
                smoke[i].Opacity = 0.7 * (1 - age / (Settle + 0.5));
            }

            CaptionText.Text = t < 0.8 ? startCaption : t < Burn ? climbCaption : t < down ? brakeCaption : endCaption;
        }

        // A click or a key: to the end at once; when it has ended, close
        private void SkipOrClose()
        {
            if (finished) { DialogResult = true; return; }
            Show(Duration);
        }

        private void ContinueButton_Click(object sender, RoutedEventArgs e) => SkipOrClose();

        private void Window_KeyDown(object sender, KeyEventArgs e) => SkipOrClose();

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is Button || (e.OriginalSource as DependencyObject)?.GetType().Name == "ButtonChrome") return;
            SkipOrClose();
        }
    }
}
