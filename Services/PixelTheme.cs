using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace EmpireGame
{
    /// <summary>
    /// The window side of the Pixel art style: square panels with a hard two-pixel edge instead of
    /// rounded cards with soft shadows, and Kenney's pixel font, unsmoothed, on headings.
    ///
    /// Headings only, meaning bold text (titles, section headers, the top bar, the turn and player). Every
    /// Kenney font was tried as body text at the game's 12 to 14 points and none read well over a
    /// paragraph: Mini Square and Pixel Square are capitals only, Mini's lower case is a small-capital
    /// form, Pixel and High are too small. The message log and the lists stay in the readable UI font.
    ///
    /// It is a pass over a window's elements, not a second set of XAML, because the windows style most
    /// of their panels inline (some 150 rounded borders across MainWindow, CombatWindow and the Start
    /// form) and a parallel copy of each would drift from the original. The pass keeps each changed
    /// value in an attached property and puts it back when the style returns to Classic, so switching
    /// is lossless both ways.
    ///
    /// When it runs: on every window as it loads (App registers a class handler), on all open windows
    /// when the style is switched, and after the main window rebuilds a panel's contents (selection),
    /// because rows made in code after the pass would otherwise keep their rounded corners.
    /// </summary>
    public static class PixelTheme
    {
        /// <summary>The panel edge: the light grey of the packs' outline ramp.</summary>
        public static readonly Brush Edge = Frozen(new SolidColorBrush(Color.FromRgb(0x8B, 0x9B, 0xB4)));

        private static Brush Frozen(Brush brush) { brush.Freeze(); return brush; }

        private static FontFamily? font;

        /// <summary>Kenney Mini Square, read from the output folder like the sprites; null if missing.</summary>
        public static FontFamily? Font
        {
            get
            {
                if (font != null) return font;
                string folder = Path.Combine(PixelArt.Folder, "kenney-fonts", "Fonts") + Path.DirectorySeparatorChar;
                if (!File.Exists(Path.Combine(folder, "Kenney Mini Square.ttf"))) return null;
                return font = new FontFamily(new Uri(folder), "./#Kenney Mini Square");
            }
        }

        private sealed class Original
        {
            public CornerRadius Radius;
            public Thickness Thickness;
            public Brush? BorderBrush;
            public Effect? Effect;
        }

        private sealed class TextOriginal
        {
            public FontFamily? Font;
            public object? Weight;   // the local value, or DependencyProperty.UnsetValue
            public TextRenderingMode Rendering;
        }

        private static readonly DependencyProperty SavedProperty =
            DependencyProperty.RegisterAttached("Saved", typeof(object), typeof(PixelTheme));

        /// <summary>Brings a window or any part of one into line with the current style.</summary>
        public static void Apply(DependencyObject? root)
        {
            if (root == null) return;
            bool pixel = Art.IsPixel && PixelArt.Available;
            var seen = new HashSet<DependencyObject>();
            Walk(root, pixel, seen, false);
        }

        /// <summary>Every open window, after the style changes.</summary>
        public static void ApplyToOpenWindows()
        {
            if (Application.Current == null) return;
            foreach (Window window in Application.Current.Windows)
                Apply(window);
        }

        // inControl: under a button, combo box or other control. Their labels keep the UI font: the pixel
        // font is wider, and "Take Off" came out as "TAKE OF" in a button sized for the UI font.
        private static void Walk(DependencyObject? node, bool pixel, HashSet<DependencyObject> seen, bool inControl)
        {
            if (node == null || !seen.Add(node)) return;

            if (node is TextBlock text) { if (!inControl) Restyle(text, pixel); }
            else if (node is Border border) Restyle(border, pixel);
            inControl |= node is System.Windows.Controls.Primitives.ButtonBase || node is ComboBox || node is TextBox;

            // Visual children reach into control templates (a button's rounded background); logical
            // children reach content not yet laid out (a collapsed panel, a window not yet shown)
            if (node is Visual || node is System.Windows.Media.Media3D.Visual3D)
            {
                int count = VisualTreeHelper.GetChildrenCount(node);
                for (int i = 0; i < count; i++)
                    Walk(VisualTreeHelper.GetChild(node, i), pixel, seen, inControl);
            }
            foreach (object child in LogicalTreeHelper.GetChildren(node))
                if (child is DependencyObject element)
                    Walk(element, pixel, seen, inControl);
        }

        private static void Restyle(TextBlock text, bool pixel)
        {
            var saved = text.GetValue(SavedProperty) as TextOriginal;
            if (pixel && Font != null)
            {
                if (saved == null && text.FontWeight.ToOpenTypeWeight() < FontWeights.SemiBold.ToOpenTypeWeight()) return;
                if (saved == null)
                    text.SetValue(SavedProperty, new TextOriginal
                    {
                        Font = text.ReadLocalValue(TextBlock.FontFamilyProperty) as FontFamily,
                        Weight = text.ReadLocalValue(TextBlock.FontWeightProperty),
                        Rendering = TextOptions.GetTextRenderingMode(text)
                    });
                text.FontFamily = Font;
                text.FontWeight = FontWeights.Normal;   // a pixel font made bold by WPF smears its pixels
                TextOptions.SetTextRenderingMode(text, TextRenderingMode.Aliased);
            }
            else if (saved != null)
            {
                if (saved.Font != null) text.FontFamily = saved.Font; else text.ClearValue(TextBlock.FontFamilyProperty);
                if (saved.Weight is FontWeight weight) text.FontWeight = weight; else text.ClearValue(TextBlock.FontWeightProperty);
                TextOptions.SetTextRenderingMode(text, saved.Rendering);
                text.ClearValue(SavedProperty);
            }
        }

        private static void Restyle(Border border, bool pixel)
        {
            var saved = border.GetValue(SavedProperty) as Original;
            if (pixel)
            {
                bool rounded = border.CornerRadius != default;
                bool shadowed = border.Effect is DropShadowEffect;
                if (!rounded && !shadowed && saved == null) return;   // already square and flat: leave it alone
                if (saved == null)
                {
                    saved = new Original { Radius = border.CornerRadius, Thickness = border.BorderThickness, BorderBrush = border.BorderBrush, Effect = border.Effect };
                    border.SetValue(SavedProperty, saved);
                }
                border.CornerRadius = default;
                border.Effect = null;
                // A framed panel gets the pixel edge; a borderless chip or bar just loses its rounding
                if (saved.Thickness != default && border.Background != null)
                {
                    border.BorderThickness = new Thickness(2);
                    border.BorderBrush = Edge;
                }
            }
            else if (saved != null)
            {
                border.CornerRadius = saved.Radius;
                border.BorderThickness = saved.Thickness;
                border.BorderBrush = saved.BorderBrush;
                border.Effect = saved.Effect;
                border.ClearValue(SavedProperty);
            }
        }
    }
}
