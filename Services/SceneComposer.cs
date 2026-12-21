using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// The small pictures of the Pixel art style that are not the map: the view of a city or base in the
    /// structure panel, and the ground behind the combat window. Both are put together here from the
    /// same pack sprites as the map, at the art's own 16 pixels a tile, and shown enlarged by a whole
    /// number. They are drawn from the game's state, so they say something: a city grows buildings
    /// with its populace, shows its upgrades (a factory for Industry, barricades for Fortify, a radar
    /// for the Watchtower, a rocket while a hydrogen bomb is held, a cart for the Market), shows who is
    /// garrisoned there, smokes when it is below half its life, and turns red under full siege.
    ///
    /// They are not hand-painted scenes, and do not try to be: the packs have no interiors or close-ups,
    /// so a scene is a row of buildings and a row of units on the packs' ground tiles.
    /// </summary>
    public static class SceneComposer
    {
        public const int Width = 128, Height = 64;   // 8 x 4 tiles of 16

        private const int Tile = 16;

        private static readonly Dictionary<BitmapSource, uint[]> pixelsOf = new Dictionary<BitmapSource, uint[]>();

        private static uint[] PixelsOf(BitmapSource picture)
        {
            if (pixelsOf.TryGetValue(picture, out uint[]? pixels)) return pixels;
            var converted = picture.Format == PixelFormats.Bgra32 ? picture : new FormatConvertedBitmap(picture, PixelFormats.Bgra32, null, 0);
            pixels = new uint[converted.PixelWidth * converted.PixelHeight];
            converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
            return pixelsOf[picture] = pixels;
        }

        // A sprite onto the canvas at (x, y), its opaque pixels only. A 32-pixel sprite is halved to fit a tile.
        private static void Paste(uint[] canvas, int canvasWidth, BitmapSource? picture, int x, int y)
        {
            if (picture == null) return;
            uint[] pixels = PixelsOf(picture);
            int w = picture.PixelWidth, h = picture.PixelHeight;
            int step = w > Tile ? w / Tile : 1;
            int canvasHeight = canvas.Length / canvasWidth;
            for (int py = 0; py < h / step; py++)
                for (int px = 0; px < w / step; px++)
                {
                    uint p = pixels[py * step * w + px * step];
                    if ((p >> 24) < 128) continue;
                    int cx = x + px, cy = y + py;
                    if (cx < 0 || cy < 0 || cx >= canvasWidth || cy >= canvasHeight) continue;
                    canvas[cy * canvasWidth + cx] = p | 0xFF000000u;
                }
        }

        private static void Ground(uint[] canvas, int canvasWidth, TerrainType terrain, int variant, int frame, int tx, int ty)
        {
            uint[] ground = PixelArt.TerrainPicture(terrain, variant, frame);
            if (ground == null) return;
            for (int y = 0; y < Tile; y++)
                Array.Copy(ground, y * Tile, canvas, (ty * Tile + y) * canvasWidth + tx * Tile, Tile);
        }

        private static BitmapSource Finish(uint[] canvas, int width, int height)
        {
            var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, canvas, width * 4);
            picture.Freeze();
            return picture;
        }

        /// <summary>The scene for a city or base, in idle frame <paramref name="frame"/>. Null for a mine, or
        /// when the pixel art is not available.</summary>
        public static BitmapSource? Compose(Game game, Structure? structure, int frame)
        {
            if (structure == null || structure is Mine || !PixelArt.Available) return null;
            var canvas = new uint[Width * Height];
            Player? player = game.Players.FirstOrDefault(p => p.PlayerId == structure.OwnerId);
            int owner = MapRenderer.Paint(game.Players, structure.OwnerId);   // the colour it is painted in: a neutral's grey
            bool isCity = structure is City;
            Base? asBase = structure as Base;
            bool water = !isCity && asBase != null && asBase.HasShipyard;

            // Ground: grass, with a harbour in the last two columns of the lower half where there is a shipyard
            for (int ty = 0; ty < 4; ty++)
                for (int tx = 0; tx < 8; tx++)
                {
                    bool sea = water && tx >= 6 && ty >= 2;
                    Ground(canvas, Width, sea ? TerrainType.CoastalWater : TerrainType.Plains, (tx * 7 + ty * 3) % 4, sea ? frame : 0, tx, ty);
                }

            // Buildings along the top two rows: more of them as the populace grows, plus one for each upgrade
            var buildings = new List<string>();
            int count = isCity ? Math.Clamp(2 + (int)(structure.Population / 6), 2, 9) : Math.Clamp(1 + (int)(structure.Population / 8), 1, 5);
            string[] cycle = isCity ? new[] { "Block", "Tower", "Block", "Headquarters" } : new[] { "Depot", "Block", "Depot" };
            for (int i = 0; i < count; i++) buildings.Add(cycle[i % cycle.Length]);
            if (structure.HasIndustry) buildings.Insert(Math.Min(1, buildings.Count), "Factory");
            if (structure.HasWatchtower) buildings.Add("Radar");
            if (player != null && player.HydrogenBombs > 0) buildings.Add("Rocket");
            if (player != null && player.HasMarket) buildings.Add("Cart");

            var slots = new List<(int x, int y)>();
            for (int tx = 0; tx < 7; tx++) slots.Add((tx, 0));            // column 7 of the top row is the flag's
            for (int tx = 0; tx < 8; tx++) slots.Add((tx, 1));
            var built = new List<(int x, int y)>();
            for (int i = 0; i < buildings.Count && i < slots.Count; i++)
            {
                var (tx, ty) = slots[i];
                Paste(canvas, Width, PixelArt.Scenery(buildings[i], owner, frame), tx * Tile, ty * Tile);
                built.Add(slots[i]);
            }
            Paste(canvas, Width, PixelArt.Effect("Flag", owner, frame), 7 * Tile, 0);

            // Fortifications: a line of barricades across the third row
            if (structure.HasFortifications)
                for (int tx = 0; tx < (water ? 6 : 8); tx += 2)
                    Paste(canvas, Width, PixelArt.Scenery("Barrier", owner, 0), tx * Tile, 2 * Tile);

            // Who is there: units kept in it, then units standing on its tile; ships in the harbour.
            // A City is not a Base (it has the same three stores but no shipyard), hence both.
            var present = new List<Unit>();
            if (asBase != null)
            {
                present.AddRange(asBase.Barracks);
                present.AddRange(asBase.MotorPool);
                present.AddRange(asBase.Airport);
            }
            else if (structure is City town)
            {
                present.AddRange(town.Barracks);
                present.AddRange(town.MotorPool);
                present.AddRange(town.Airport);
            }
            present.AddRange(game.Map.GetTile(structure.Position).Units.Where(u => !(u is Satellite) && !(u is SeaUnit) && !present.Contains(u)));
            var landSlots = new List<(int x, int y)>();
            for (int tx = 0; tx < (water ? 6 : 8); tx++) landSlots.Add((tx, 3));
            if (!structure.HasFortifications)
                for (int tx = 0; tx < (water ? 6 : 8); tx++) landSlots.Add((tx, 2));
            for (int i = 0; i < present.Count && i < landSlots.Count; i++)
            {
                Unit unit = present[i];
                int unitFrame = unit.IsSleeping || unit.IsOnSentry ? 0 : frame + i;   // out of step, so they do not bob as one
                Paste(canvas, Width, PixelArt.Unit(unit.GetType().Name, MapRenderer.Paint(game.Players, unit.OwnerId), unitFrame, unit.CurrentFacing()), landSlots[i].x * Tile, landSlots[i].y * Tile);
            }
            if (water && asBase != null)
            {
                var ships = asBase.Shipyard.Cast<Unit>().ToList();
                for (int i = 0; i < ships.Count && i < 4; i++)
                    Paste(canvas, Width, PixelArt.Unit(ships[i].GetType().Name, MapRenderer.Paint(game.Players, ships[i].OwnerId), frame + i, ships[i].CurrentFacing()), (6 + i % 2) * Tile, (2 + i / 2) * Tile);
            }

            // Damage and siege
            bool hurt = structure.Life * 2 < structure.MaxLife;
            if (hurt || structure.IsUnderFullSiege)
                for (int i = 0; i < built.Count && i < (hurt ? 3 : 1); i += 1)
                    Paste(canvas, Width, PixelArt.Scenery("Smoke", -1, frame + i), built[i * 2 % Math.Max(1, built.Count)].x * Tile, built[i * 2 % Math.Max(1, built.Count)].y * Tile - 6);
            if (structure.IsUnderFullSiege)
                for (int i = 0; i < canvas.Length; i++)
                {
                    uint p = canvas[i];
                    uint r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                    canvas[i] = 0xFF000000u | (Math.Min(255u, r * 3 / 4 + 64) << 16) | (g * 3 / 4 << 8) | (b * 3 / 4);
                }

            return Finish(canvas, Width, Height);
        }

        /// <summary>The ground behind the combat window: the attacker's kind of ground on the left, the
        /// defender's on the right (sea for ships, fields and woods for everything else), 11 tiles square.</summary>
        public static BitmapSource? Battlefield(Unit attacker, Unit? defender)
        {
            if (!PixelArt.Available) return null;
            const int tiles = 11, size = tiles * Tile;
            var canvas = new uint[size * size];
            for (int ty = 0; ty < tiles; ty++)
                for (int tx = 0; tx < tiles; tx++)
                {
                    Unit side = tx < tiles / 2 ? attacker : defender ?? attacker;
                    TerrainType ground = side is SeaUnit ? TerrainType.Ocean
                                       : (tx * 5 + ty * 3) % 7 == 0 ? TerrainType.Forest
                                       : (tx * 3 + ty * 5) % 11 == 0 ? TerrainType.Hills
                                       : TerrainType.Plains;
                    Ground(canvas, size, ground, (tx * 7 + ty * 3) % 4, 0, tx, ty);
                }
            return Finish(canvas, size, size);
        }
    }
}
