using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// The one place that says which picture stands for a resource: the pixel icon in Pixel style (sprites.json
    /// "resources": the packs' coin and fuel can, a steel ingot and a uranium canister drawn in PixelPainter), and
    /// the classic icon (ResourceDefinition.IconPath) otherwise or when the pixel art is missing. The top bar,
    /// the structure panel's yield chips, the Economy window and the map all ask here, so a style change reaches
    /// all of them. Show pixel icons with Art.ApplyScaling so they enlarge as blocks.
    /// </summary>
    public static class ResourceArt
    {
        private static readonly Dictionary<ResourceType, BitmapSource?> classic = new Dictionary<ResourceType, BitmapSource?>();

        public static BitmapSource? Icon(ResourceType resource) =>
            Art.IsPixel && PixelArt.Available && PixelArt.ResourceIcon(resource) is BitmapSource pixel ? pixel : Classic(resource);

        /// <summary>The classic icon, read once from the application's resources. Null if it cannot be read.</summary>
        public static BitmapSource? Classic(ResourceType resource)
        {
            if (classic.TryGetValue(resource, out BitmapSource? known)) return known;
            BitmapSource? icon = null;
            try
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri("pack://application:,,," + ResourceRegistry.Get(resource).IconPath, UriKind.Absolute);
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.EndInit();
                image.Freeze();
                icon = image;
            }
            catch (Exception) { /* no icon: the name and colour still say which */ }
            return classic[resource] = icon;
        }
    }
}
