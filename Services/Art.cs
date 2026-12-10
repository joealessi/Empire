using System;
using System.Windows;
using System.Windows.Media;

namespace EmpireGame
{
    /// <summary>How the game is drawn. Classic: the original illustrations and generated terrain.
    /// Pixel: the 16-pixel art from the Kenney packs in Resources/Pixel (see sprites.json).</summary>
    public enum ArtStyle { Classic, Pixel }

    /// <summary>
    /// The art style in use, and the rules that keep pixel art crisp.
    ///
    /// The style is a preference of the player's, not part of a game: it is kept with the Start
    /// form's choices (StartChoices.ArtStyle), not in GameSettings or a save, so a saved game opens
    /// in whatever style the player uses now. It is one value for the whole program because every
    /// picture (map, slides, panel thumbnails, combat window, title board) must agree.
    ///
    /// Pixel art is drawn at whole-number multiples of its 16-pixel source only. At 24 pixels a tile
    /// a 16-pixel sprite would be stretched by 1.5, doubling every other row and column of pixels,
    /// which is exactly the smeared look the style exists to avoid. So in Pixel style the zoom steps
    /// are 16, 32, 48 and 64, and any other size is moved to the nearest of them.
    /// </summary>
    public static class Art
    {
        /// <summary>The style in force. The player's default is Pixel (StartChoices.ArtStyle), set at start-up;
        /// this starts as Classic only for the developer switches (self-test, previews, playthrough), which
        /// return before start-up reads the player's choice and name the style they draw in.</summary>
        public static ArtStyle Current { get; set; } = ArtStyle.Classic;

        public static bool IsPixel => Current == ArtStyle.Pixel;

        /// <summary>The source size of a pixel-art tile; pixel zoom levels are multiples of it.</summary>
        public const int PixelSource = 16;

        public const int MinTileSize = 16, MaxTileSize = 64;

        /// <summary>A tile size the given style can draw cleanly: unchanged in Classic; in Pixel the nearest
        /// multiple of 16 (24 becomes 32, 40 becomes 48), within the zoom limits.</summary>
        public static int Snap(int tileSize, ArtStyle style)
        {
            tileSize = Math.Max(MinTileSize, Math.Min(MaxTileSize, tileSize));
            if (style != ArtStyle.Pixel) return tileSize;
            int multiple = (int)Math.Round(tileSize / (double)PixelSource, MidpointRounding.AwayFromZero);
            return Math.Max(MinTileSize, Math.Min(MaxTileSize, multiple * PixelSource));
        }

        public static int Snap(int tileSize) => Snap(tileSize, Current);

        /// <summary>How far one press of zoom in or out moves the tile size.</summary>
        public static int ZoomStep(ArtStyle style) => style == ArtStyle.Pixel ? PixelSource : 8;

        public static int ZoomStep() => ZoomStep(Current);

        /// <summary>The style from a remembered number, the default (Pixel) for anything not known.</summary>
        public static ArtStyle FromNumber(int number) =>
            Enum.IsDefined(typeof(ArtStyle), number) ? (ArtStyle)number : ArtStyle.Pixel;

        /// <summary>Sets how WPF scales a picture element: nearest neighbour for pixel art (no blur between
        /// pixels); in Classic, whatever the element had before this style existed (WPF's default), so the
        /// classic pictures look exactly as they did.</summary>
        public static void ApplyScaling(DependencyObject element)
        {
            if (element == null) return;
            if (IsPixel) RenderOptions.SetBitmapScalingMode(element, BitmapScalingMode.NearestNeighbor);
            else element.ClearValue(RenderOptions.BitmapScalingModeProperty);
        }
    }
}
