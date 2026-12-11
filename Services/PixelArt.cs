using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// The pictures of the Pixel art style, read from Resources/Pixel/sprites.json and the Kenney
    /// sheets it names, recoloured to each owner and cut into animation frames.
    ///
    /// Owner colour. Every unit and building in Tiny Battle comes in grey and in four team colours, and
    /// the artist did not colour every grey pixel (a tank's tracks stay grey). So the pixels to recolour
    /// are found by comparing the grey sprite with one coloured copy (the "team" entry in sprites.json):
    /// where they differ is the paint. The grey of each such pixel sets how dark or light the owner's
    /// colour is drawn there, so the shading survives. Eight players need eight colours and the pack has
    /// four, which is why the grey copy is recoloured rather than the coloured ones used.
    ///
    /// Idle frames. A piece with a single frame gets a second made here: the same picture one source
    /// pixel higher, so it bobs when the map animates (the frame clock is in MainWindow).
    ///
    /// Everything is made once per (picture, owner, frame) and kept frozen. A failure to load leaves
    /// <see cref="Available"/> false and <see cref="LoadError"/> set; the renderer then draws the
    /// Classic pictures, so missing art can never stop the game.
    /// </summary>
    public static class PixelArt
    {
        /// <summary>A picture at its source size, as straight (not premultiplied) ARGB.</summary>
        internal sealed class Picture
        {
            public int Width, Height;
            public uint[] Pixels = Array.Empty<uint>();
            public bool[]? Team;   // which pixels take the owner's colour; null when none do
        }

        private sealed class Sheet
        {
            public int Tile, Columns, Rows;
            public uint[] Pixels = Array.Empty<uint>();
            public int Width;
        }

        private sealed class Entry
        {
            public List<string> Frames = new List<string>();
            public string? Team;      // "sheet:index" of a coloured copy, "painted", or null for no owner colour
            public int Fps;
            public string? Faces;    // "right": drawn from the side, facing right; "up": seen from above, nose up; null: no direction
        }

        private static bool loaded;
        private static readonly Dictionary<string, Sheet> sheets = new Dictionary<string, Sheet>();
        private static readonly Dictionary<string, Entry> units = new Dictionary<string, Entry>();
        private static readonly Dictionary<string, Entry> structures = new Dictionary<string, Entry>();
        private static readonly Dictionary<string, Entry> effects = new Dictionary<string, Entry>();
        private static readonly Dictionary<string, Entry> scenery = new Dictionary<string, Entry>();
        private static readonly Dictionary<string, Entry> resourceIcons = new Dictionary<string, Entry>();
        internal static readonly Dictionary<string, JsonObject> TerrainEntries = new Dictionary<string, JsonObject>();
        private static readonly Dictionary<(string kind, string name, int owner, int frame, int turn), BitmapSource> made =
            new Dictionary<(string, string, int, int, int), BitmapSource>();

        public static string? LoadError { get; private set; }

        /// <summary>True when the manifest and every sheet it names were read.</summary>
        public static bool Available
        {
            get { EnsureLoaded(); return LoadError == null; }
        }

        public static string Folder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "Pixel");

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                var root = JsonNode.Parse(File.ReadAllText(Path.Combine(Folder, "sprites.json"))) as JsonObject
                           ?? throw new InvalidDataException("sprites.json is not an object");

                foreach (var (name, node) in (JsonObject)root["sheets"]!)
                {
                    var entry = (JsonObject)node!;
                    sheets[name] = ReadSheet(Path.Combine(Folder, (string)entry["file"]!), (int)entry["tile"]!);
                }
                ReadEntries(root["units"] as JsonObject, units);
                ReadEntries(root["structures"] as JsonObject, structures);
                ReadEntries(root["effects"] as JsonObject, effects);
                ReadEntries(root["scenery"] as JsonObject, scenery);
                ReadEntries(root["resources"] as JsonObject, resourceIcons);
                if (root["terrain"] is JsonObject terrain)
                    foreach (var (name, node) in terrain)
                        if (node is JsonObject entry) TerrainEntries[name] = entry;
            }
            catch (Exception ex)
            {
                LoadError = ex.Message;
            }
        }

        private static void ReadEntries(JsonObject? source, Dictionary<string, Entry> into)
        {
            if (source == null) return;
            foreach (var (name, node) in source)
            {
                var entry = (JsonObject)node!;
                var read = new Entry
                {
                    Frames = ((JsonArray)entry["frames"]!).Select(f => (string)f!).ToList(),
                    Fps = entry["fps"] is JsonValue fps ? (int)fps : 0
                };
                if (entry["team"] is JsonValue team) read.Team = (string?)team;
                if (entry["faces"] is JsonValue faces) read.Faces = (string?)faces;
                into[name] = read;
            }
        }

        private static Sheet ReadSheet(string path, int tile)
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            int width = converted.PixelWidth, height = converted.PixelHeight;
            var pixels = new uint[width * height];
            converted.CopyPixels(pixels, width * 4, 0);
            return new Sheet { Tile = tile, Width = width, Columns = width / tile, Rows = height / tile, Pixels = pixels };
        }

        /// <summary>One frame reference, "sheet:index" or "painted:Name", as a source-size picture.</summary>
        internal static Picture Cut(string reference)
        {
            EnsureLoaded();
            string[] parts = reference.Split(':');
            if (parts.Length != 2) throw new FormatException($"'{reference}' is not 'sheet:index'");
            if (parts[0] == "painted")
                return PixelPainter.Paint(parts[1]) ?? throw new KeyNotFoundException($"nothing is painted as '{parts[1]}'");

            Sheet sheet = sheets[parts[0]];
            int index = int.Parse(parts[1]);
            if (index < 0 || index >= sheet.Columns * sheet.Rows)
                throw new ArgumentOutOfRangeException(nameof(reference), $"'{reference}' is outside its sheet");
            int x0 = index % sheet.Columns * sheet.Tile, y0 = index / sheet.Columns * sheet.Tile;
            var picture = new Picture { Width = sheet.Tile, Height = sheet.Tile, Pixels = new uint[sheet.Tile * sheet.Tile] };
            for (int y = 0; y < sheet.Tile; y++)
                Array.Copy(sheet.Pixels, (y0 + y) * sheet.Width + x0, picture.Pixels, y * sheet.Tile, sheet.Tile);
            return picture;
        }

        // The grey picture's paint, found against its coloured copy
        private static bool[]? TeamMask(Picture grey, string? team)
        {
            if (team == null) return null;
            if (team == "painted") return grey.Team;
            Picture coloured = Cut(team);
            var mask = new bool[grey.Pixels.Length];
            for (int i = 0; i < mask.Length; i++)
                mask[i] = grey.Pixels[i] != coloured.Pixels[i] && (grey.Pixels[i] >> 24) != 0;
            return mask;
        }

        /// <summary>The owner's colour at the shade of a grey pixel: dark greys give a dark tone of it,
        /// light greys a tint towards white.</summary>
        internal static uint Tone(uint grey, Color owner)
        {
            double r = (grey >> 16) & 255, g = (grey >> 8) & 255, b = grey & 255;
            double light = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
            double R, G, B;
            if (light <= 0.6)
            {
                double k = Math.Max(0.3, 0.42 + (light - 0.38) * (0.85 - 0.42) / (0.6 - 0.38));
                R = owner.R * k; G = owner.G * k; B = owner.B * k;
            }
            else
            {
                double t = Math.Min(0.75, (light - 0.6) / 0.4 * 1.1);
                double k = 0.85;
                R = owner.R * k + (255 - owner.R * k) * t;
                G = owner.G * k + (255 - owner.G * k) * t;
                B = owner.B * k + (255 - owner.B * k) * t;
            }
            return (grey & 0xFF000000) | ((uint)Math.Clamp(R, 0, 255) << 16) | ((uint)Math.Clamp(G, 0, 255) << 8) | (uint)Math.Clamp(B, 0, 255);
        }

        // How a picture is turned to show a facing: 0 as drawn, 1 mirrored left to right, 2 to 4 a quarter,
        // half and three-quarter turn clockwise. Whole-pixel moves only, so nothing is blurred.
        private static int TurnFor(Entry entry, Facing facing) => entry.Faces switch
        {
            "right" => facing.Left ? 1 : 0,
            "up" => facing.Heading switch { Heading.Right => 2, Heading.Down => 3, Heading.Left => 4, _ => 0 },
            _ => 0
        };

        private static uint[] Turned(uint[] pixels, int size, int turn)
        {
            if (turn == 0) return pixels;
            var result = new uint[pixels.Length];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    (int tx, int ty) = turn switch
                    {
                        1 => (size - 1 - x, y),          // mirror
                        2 => (size - 1 - y, x),          // quarter turn clockwise
                        3 => (size - 1 - x, size - 1 - y),
                        _ => (y, size - 1 - x)           // three quarters
                    };
                    result[ty * size + tx] = pixels[y * size + x];
                }
            return result;
        }

        private static BitmapSource? Make(string kind, Dictionary<string, Entry> table, string name, int ownerId, int frame) =>
            Make(kind, table, name, ownerId, frame, Facing.Default);

        private static BitmapSource? Make(string kind, Dictionary<string, Entry> table, string name, int ownerId, int frame, Facing facing)
        {
            EnsureLoaded();
            if (LoadError != null || !table.TryGetValue(name, out Entry? entry)) return null;
            int count = FrameCount(entry);
            frame = ((frame % count) + count) % count;
            int turn = TurnFor(entry, facing);
            var key = (kind, name, entry.Team == null ? -1 : ownerId, frame, turn);
            if (made.TryGetValue(key, out BitmapSource? picture)) return picture;

            // Frames beyond the ones listed are the made-up bob of the first
            bool bob = entry.Frames.Count == 1 && entry.Fps == 0 && frame == 1;
            Picture source = Cut(entry.Frames[bob ? 0 : frame]);
            bool[]? mask = TeamMask(source, entry.Team);
            uint[] pixels = (uint[])source.Pixels.Clone();
            if (mask != null && ownerId >= 0)
            {
                Color owner = MapRenderer.PlayerColor(ownerId);
                for (int i = 0; i < pixels.Length; i++)
                    if (mask[i]) pixels[i] = Tone(pixels[i], owner);
            }
            if (bob)
                pixels = Shifted(pixels, source.Width, source.Height, -1);
            if (source.Width == source.Height)
                pixels = Turned(pixels, source.Width, turn);

            picture = BitmapSource.Create(source.Width, source.Height, 96, 96, PixelFormats.Bgra32, null, pixels, source.Width * 4);
            picture.Freeze();
            made[key] = picture;
            return picture;
        }

        private static uint[] Shifted(uint[] pixels, int width, int height, int dy)
        {
            var shifted = new uint[pixels.Length];
            for (int y = 0; y < height; y++)
            {
                int from = y - dy;
                if (from < 0 || from >= height) continue;
                Array.Copy(pixels, from * width, shifted, y * width, width);
            }
            return shifted;
        }

        private static int FrameCount(Entry entry) => entry.Frames.Count == 1 && entry.Fps == 0 ? 2 : entry.Frames.Count;

        /// <summary>How many frames a terrain's ground has: water shimmers, everything else holds still.</summary>
        public const int WaterFrames = 4;

        /// <summary>
        /// The 16x16 ground of a terrain (opaque ARGB): a variant from sprites.json, with a tree or other
        /// overlay on top where the entry has them, coloured by its "tint" (deep ocean is the coastal
        /// water made a deeper blue), and with "mirror" the odd variants flipped left to right, so a hill
        /// range does not repeat one picture in step. Water frames shift the water a pixel to the side
        /// each, so its glints drift.
        /// Null when the terrain has no entry or the art could not be read.
        /// </summary>
        internal static uint[]? TerrainPicture(TerrainType terrain, int variant, int frame = 0)
        {
            EnsureLoaded();
            if (LoadError != null || !TerrainEntries.TryGetValue(terrain.ToString(), out JsonObject? entry)) return null;
            var variants = ((JsonArray)entry["variants"]!).Select(f => (string)f!).ToList();
            Picture ground = Cut(variants[variant % variants.Count]);
            uint[] pixels = (uint[])ground.Pixels.Clone();

            if (entry["overlay"] is JsonArray overlays && overlays.Count > 0)
            {
                Picture top = Cut((string)overlays[variant % overlays.Count]!);
                for (int i = 0; i < pixels.Length; i++)
                    if ((top.Pixels[i] >> 24) != 0) pixels[i] = top.Pixels[i];
            }
            if (terrain == TerrainType.Ocean || terrain == TerrainType.CoastalWater)
            {
                int shift = ((frame % WaterFrames) + WaterFrames) % WaterFrames;
                if (shift != 0)
                {
                    var moved = new uint[pixels.Length];
                    for (int y = 0; y < 16; y++)
                        for (int x = 0; x < 16; x++)
                            moved[y * 16 + (x + shift) % 16] = pixels[y * 16 + x];
                    pixels = moved;
                }
            }
            if (entry["tint"] is JsonArray tint && tint.Count == 3)
            {
                double r = (double)tint[0]!, g = (double)tint[1]!, b = (double)tint[2]!;
                for (int i = 0; i < pixels.Length; i++)
                {
                    uint p = pixels[i];
                    pixels[i] = 0xFF000000u | ((uint)Math.Min(255, ((p >> 16) & 255) * r) << 16)
                                            | ((uint)Math.Min(255, ((p >> 8) & 255) * g) << 8)
                                            | (uint)Math.Min(255, (p & 255) * b);
                }
            }
            if (entry["mirror"] is JsonValue mirror && (bool)mirror && variant % 2 == 1)
            {
                var flipped = new uint[pixels.Length];
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                        flipped[y * 16 + 15 - x] = pixels[y * 16 + x];
                pixels = flipped;
            }
            for (int i = 0; i < pixels.Length; i++) pixels[i] |= 0xFF000000u;   // ground is opaque
            return pixels;
        }

        /// <summary>A unit's picture for its owner, frame counted from 0 and wrapping. Null if there is none.</summary>
        public static BitmapSource? Unit(string typeName, int ownerId, int frame = 0) => Make("unit", units, typeName, ownerId, frame);

        /// <summary>A unit's picture turned to a facing: side views mirrored to face left, top views turned to
        /// point the way the unit last went. Pieces with no direction (satellites) are drawn as they are.</summary>
        public static BitmapSource? Unit(string typeName, int ownerId, int frame, Facing facing) => Make("unit", units, typeName, ownerId, frame, facing);

        /// <summary>A unit's own picture in its own facing.</summary>
        public static BitmapSource? Unit(Unit unit, string typeName, int frame) => Unit(typeName, unit.OwnerId, frame, unit.CurrentFacing());

        public static BitmapSource? Structure(string typeName, int ownerId, int frame = 0) => Make("structure", structures, typeName, ownerId, frame);

        public static BitmapSource? Effect(string name, int ownerId, int frame = 0) => Make("effect", effects, name, ownerId, frame);

        /// <summary>A resource's icon in the pixel style (a coin, a steel ingot, a fuel can, a uranium canister).
        /// Null when there is none; callers fall back to the classic icon.</summary>
        public static BitmapSource? ResourceIcon(ResourceType resource) => Make("resource", resourceIcons, resource.ToString(), -1, 0);

        /// <summary>A building or prop for the scenes (SceneComposer), in its owner's colours where it has paint.</summary>
        public static BitmapSource? Scenery(string name, int ownerId, int frame = 0) => Make("scenery", scenery, name, ownerId, frame);

        public static int UnitFrames(string typeName)
        {
            EnsureLoaded();
            return units.TryGetValue(typeName, out Entry? entry) ? FrameCount(entry) : 1;
        }

        public static int EffectFrames(string name)
        {
            EnsureLoaded();
            return effects.TryGetValue(name, out Entry? entry) ? entry.Frames.Count : 1;
        }

        public static int EffectFps(string name)
        {
            EnsureLoaded();
            return effects.TryGetValue(name, out Entry? entry) ? entry.Fps : 0;
        }

        public static IEnumerable<string> UnitNames { get { EnsureLoaded(); return units.Keys.ToList(); } }
        public static IEnumerable<string> StructureNames { get { EnsureLoaded(); return structures.Keys.ToList(); } }

        /// <summary>
        /// What is wrong with the manifest, for the self-test: an unreadable file, a frame outside its
        /// sheet, a painted picture that does not exist, a team copy of another size. Empty when sound.
        /// </summary>
        public static List<string> Problems()
        {
            EnsureLoaded();
            var problems = new List<string>();
            if (LoadError != null) { problems.Add("sprites.json: " + LoadError); return problems; }

            void Test(string kind, Dictionary<string, Entry> table)
            {
                foreach (var (name, entry) in table)
                {
                    if (entry.Frames.Count == 0) problems.Add($"{kind} {name}: no frames");
                    foreach (string frame in entry.Team is string team && team != "painted" ? entry.Frames.Append(team) : entry.Frames)
                    {
                        try
                        {
                            Picture picture = Cut(frame);
                            if (picture.Pixels.All(p => (p >> 24) == 0)) problems.Add($"{kind} {name}: '{frame}' is empty");
                        }
                        catch (Exception ex) { problems.Add($"{kind} {name}: '{frame}': {ex.Message}"); }
                    }
                    if (entry.Team == "painted" && entry.Frames.Any(f => !f.StartsWith("painted:")))
                        problems.Add($"{kind} {name}: 'painted' team colour on a frame from a sheet");
                }
            }
            Test("unit", units);
            Test("structure", structures);
            Test("effect", effects);
            Test("scenery", scenery);
            Test("resource", resourceIcons);
            foreach (ResourceType resource in ResourceRegistry.Currencies)
                if (!resourceIcons.ContainsKey(resource.ToString())) problems.Add($"resource {resource}: no pixel icon");
            return problems;
        }
    }
}
