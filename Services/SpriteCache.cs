using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// Sprites scaled once to the size they are drawn at, and kept.
    /// </summary>
    /// <remarks>
    /// The unit and structure PNGs are roughly 400-560 px a side and are drawn at 8-56 px.
    /// The renderer used to copy the whole source image (about 1 MB) into a new array for
    /// every unit on every render, then pick every Nth pixel, stretching each sprite into a
    /// square. Here each (sprite, box size) pair is scaled once with WPF's high-quality
    /// scaler, keeping its proportions, and stored as premultiplied BGRA ready to blend.
    /// </remarks>
    internal sealed class SpriteCache
    {
        internal sealed class Scaled
        {
            public byte[] Pixels = System.Array.Empty<byte>();   // premultiplied BGRA, Width * Height * 4
            public int Width, Height;
            public BitmapSource Image = null!;  // the same pixels as a frozen bitmap, for WPF elements
        }

        private readonly Dictionary<(BitmapSource sprite, int boxWidth, int boxHeight), Scaled> cache =
            new Dictionary<(BitmapSource, int, int), Scaled>();

        // Pixel art is scaled by whole numbers, each source pixel becoming a square block, never
        // smoothed: see Art. The renderer is rebuilt when the style changes, and this with it.
        private readonly bool pixel;

        public SpriteCache(bool pixel = false)
        {
            this.pixel = pixel;
        }

        /// <summary>
        /// The sprite scaled to fit inside the box, proportions kept. The result may be narrower
        /// or shorter than the box; the caller centres it.
        /// </summary>
        public Scaled Get(BitmapSource sprite, int boxWidth, int boxHeight)
        {
            var key = (sprite, boxWidth, boxHeight);
            if (cache.TryGetValue(key, out var scaled))
                return scaled;
            if (pixel)
                return cache[key] = Blocky(sprite, boxWidth, boxHeight);

            double scale = Math.Min(boxWidth / (double)sprite.PixelWidth, boxHeight / (double)sprite.PixelHeight);
            int width = Math.Max(1, (int)Math.Round(sprite.PixelWidth * scale));
            int height = Math.Max(1, (int)Math.Round(sprite.PixelHeight * scale));

            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (DrawingContext context = visual.RenderOpen())
                context.DrawImage(sprite, new Rect(0, 0, width, height));

            var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);
            target.Freeze();

            scaled = new Scaled { Width = width, Height = height, Pixels = new byte[width * height * 4], Image = target };
            target.CopyPixels(scaled.Pixels, width * 4, 0);
            cache[key] = scaled;
            return scaled;
        }

        /// <summary>
        /// The largest whole-number enlargement that fits the box (a 16-pixel sprite in a 32 box is
        /// doubled; a 32-pixel one in a 48 box stays 32 rather than being stretched by 1.5). A sprite
        /// bigger than the box is reduced by a whole number instead, keeping every second pixel.
        /// </summary>
        private static Scaled Blocky(BitmapSource sprite, int boxWidth, int boxHeight)
        {
            var source = new FormatConvertedBitmap(sprite, PixelFormats.Pbgra32, null, 0);
            int sw = source.PixelWidth, sh = source.PixelHeight;
            var from = new byte[sw * sh * 4];
            source.CopyPixels(from, sw * 4, 0);

            int up = Math.Min(boxWidth / sw, boxHeight / sh);
            int down = up >= 1 ? 1 : Math.Max((sw + boxWidth - 1) / boxWidth, (sh + boxHeight - 1) / boxHeight);
            up = Math.Max(1, up);
            int width = sw * up / down, height = sh * up / down;

            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                int sy = y * down / up;
                for (int x = 0; x < width; x++)
                {
                    int sx = x * down / up;
                    Buffer.BlockCopy(from, (sy * sw + sx) * 4, pixels, (y * width + x) * 4, 4);
                }
            }
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
            image.Freeze();
            return new Scaled { Width = width, Height = height, Pixels = pixels, Image = image };
        }
    }
}
