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
    /// The pomp and circumstance of a satellite launch, shown when one of the player's satellites is built: a
    /// countdown on the pad, liftoff in smoke and flame, the climb from blue sky into a field of stars, and the
    /// satellite unfolding in orbit. About six and a half seconds; a click or a key jumps to the end.
    ///
    /// Everything on the scene is placed by <see cref="Show(double)"/> from one clock in seconds, not by
    /// storyboards, so skipping is setting the clock to the end, and the preview can draw any moment of it
    /// (ShowAt). It changes nothing in the game: the satellite is already built when this opens.
    /// </summary>
    public partial class LaunchWindow : Window
    {
        public const double Countdown = 2.4, Ascent = 2.8, Unfold = 1.3;
        public static double Length => Countdown + Ascent + Unfold;

        private const double W = 488, H = 480, PadY = 400;

        private readonly Rectangle day = new Rectangle { Width = W, Height = H };
        private readonly Rectangle space = new Rectangle { Width = W, Height = H, Opacity = 0 };
        private readonly List<Ellipse> stars = new List<Ellipse>();
        private readonly Canvas ground = new Canvas { Width = W, Height = H };
        private readonly Canvas rocket = new Canvas { Width = 80, Height = 150 };
        private readonly Ellipse flameOuter = new Ellipse { Width = 34, Height = 60 };
        private readonly Ellipse flameInner = new Ellipse { Width = 18, Height = 34 };
        private readonly List<Ellipse> smoke = new List<Ellipse>();
        private readonly TextBlock countdown = new TextBlock { FontSize = 64, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        private readonly Image satellite = new Image { Width = 112, Height = 112, Opacity = 0 };
        private readonly DispatcherTimer clock = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        private DateTime started;
        private bool finished;
        private readonly string satelliteName, orbitLine;

        public LaunchWindow(Unit unit, Structure? site, string ownerName)
        {
            InitializeComponent();
            satelliteName = System.Text.RegularExpressions.Regex.Replace(unit.GetName(), "(?<=[a-z])(?=[A-Z])", " ");   // "Orbiting Satellite"
            orbitLine = unit switch
            {
                OrbitingSatellite orbiting => $"{orbiting.Orbit} orbit, {OrbitingSatellite.StepsPerRound} squares a round",
                ASATSatellite => "Polar orbit, hunting enemy satellites",
                GeosynchronousSatellite => "Geosynchronous: choose where over the world it will hold station",
                _ => "In orbit"
            };
            SubtitleText.Text = $"{ownerName}'s {satelliteName}" + (site != null ? $", from {site.GetName()}" : "");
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

            var random = new Random(7);   // the same sky every launch
            for (int i = 0; i < 90; i++)
            {
                double size = random.NextDouble() < 0.15 ? 3 : 1.6;
                var star = new Ellipse { Width = size, Height = size, Fill = Brushes.White, Opacity = 0, Tag = 0.4 + random.NextDouble() * 0.6 };
                Canvas.SetLeft(star, random.NextDouble() * W);
                Canvas.SetTop(star, random.NextDouble() * H);
                stars.Add(star);
                Scene.Children.Add(star);
            }

            // The ground: grass, the pad, a gantry beside it
            var grass = new Rectangle { Width = W, Height = H - PadY, Fill = new SolidColorBrush(Color.FromRgb(0x5E, 0xA8, 0x4A)) };
            Canvas.SetTop(grass, PadY);
            var pad = new Rectangle { Width = 120, Height = 14, Fill = new SolidColorBrush(Color.FromRgb(0x6A, 0x70, 0x80)) };
            Canvas.SetLeft(pad, W / 2 - 60); Canvas.SetTop(pad, PadY - 6);
            var gantry = new Rectangle { Width = 14, Height = 170, Fill = new SolidColorBrush(Color.FromRgb(0xC0, 0x4A, 0x3A)) };
            Canvas.SetLeft(gantry, W / 2 + 46); Canvas.SetTop(gantry, PadY - 170);
            for (int i = 0; i < 6; i++)
            {
                var arm = new Rectangle { Width = 26, Height = 4, Fill = gantry.Fill };
                Canvas.SetLeft(arm, W / 2 + 22); Canvas.SetTop(arm, PadY - 160 + i * 26);
                ground.Children.Add(arm);
            }
            ground.Children.Add(grass);
            ground.Children.Add(gantry);
            ground.Children.Add(pad);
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
            if (Art.IsPixel && PixelArt.Scenery("Rocket", unit.OwnerId) is BitmapSource pixelRocket)
            {
                var image = new Image { Source = pixelRocket, Width = 80, Height = 80 };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
                Canvas.SetTop(image, 40);
                rocket.Children.Add(image);
            }
            else
            {
                Color owner = MapRenderer.PlayerColor(unit.OwnerId);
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
            Scene.Children.Add(rocket);

            // The satellite as the map draws it, larger
            satellite.Source = Art.IsPixel && PixelArt.Unit(unit.GetType().Name, unit.OwnerId) is BitmapSource pixel
                ? pixel : MapRenderer.GetIconSource(unit.GetType().Name, false, unit.OwnerId);
            Art.ApplyScaling(satellite);
            satellite.RenderTransform = new TransformGroup { Children = { new ScaleTransform(0.2, 0.2, 56, 56), new RotateTransform(-90, 56, 56) } };
            Canvas.SetLeft(satellite, W / 2 - 56);
            Canvas.SetTop(satellite, H / 2 - 70);
            Scene.Children.Add(satellite);

            Canvas.SetTop(countdown, 70);
            Scene.Children.Add(countdown);
        }

        private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        private static double EaseIn(double t) => t * t * t;
        private static double EaseOut(double t) => 1 - Math.Pow(1 - t, 3);

        private void Show(double t)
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

            CaptionText.Text = t < Countdown ? "All systems go."
                : t < Countdown + Ascent ? "Liftoff! Clearing the tower."
                : $"{satelliteName} is in orbit. {orbitLine}.";

            if (t >= Length && !finished)
            {
                finished = true;
                clock.Stop();
                ContinueButton.Content = "Continue";
                CaptionText.Text = $"{satelliteName} is in orbit. {orbitLine}.";
            }
        }

        // A click or a key: to the end at once; when it has ended, close
        private void SkipOrClose()
        {
            if (finished) { DialogResult = true; return; }
            Show(Length);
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
