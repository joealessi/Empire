using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmpireGame
{
    /// <summary>
    /// The ENN cast as the television shows them: 32x32 head-and-shoulders portraits, drawn as character grids
    /// the way PixelPainter draws the pieces the packs lack, and the set behind each speaker.
    ///
    /// PixelPainter's palette is the Tiny Battle pack's few greys and greens; a face needs skin, hair, suits and a
    /// desk, so the portraits have their own palette below. One character a pixel, '.' transparent, 'o' the same
    /// dark outline as the map pieces so the two sit together. Skin 's'/'S' (light, shade) and 'u'/'U' (deeper);
    /// 'e' eyes, 'w' white, 'm' mouth, 'f' cheeks. Hair: 'h'/'H' brown, 'y'/'Y' blond, 'g'/'G' grey, 'k'/'K'
    /// black. Clothes: 'n'/'N' navy suit, 'c' shirt, 't'/'T' tie, 'j'/'J' field jacket, 'a'/'A' teal coat, 'z'/'Z'
    /// scarf, 'b'/'B' roll-neck, 'L'/'E' lab coat, 'p'/'P' blouse, 'v'/'V' uniform, 'x' gold braid, 'X' red band.
    /// 'i' spectacles, 'M'/'W' a microphone.
    ///
    /// Two frames each: the mouth closed, and open. The open frame is written as only the rows that change, so the
    /// two cannot drift apart anywhere but the mouth; the self-test checks both are whole and differ only there.
    ///
    /// A shot is drawn at SceneWidth x SceneHeight and enlarged by whole pixels (Scale) in code, so it stays sharp
    /// whatever the art style: Classic style clears nearest-neighbour scaling on images (Art.ApplyScaling).
    /// </summary>
    internal static class NewsPortraits
    {
        public const int Size = 32;
        public const int SceneWidth = 72, SceneHeight = 40;
        /// <summary>How many screen pixels a scene pixel takes: 72x40 becomes 288x160, about the plan's 300x170.</summary>
        public const int Scale = 4;

        private static readonly Dictionary<char, uint> Palette = new Dictionary<char, uint>
        {
            ['.'] = 0x00000000, ['o'] = 0xFF3F2631,
            ['s'] = 0xFFF2C49B, ['S'] = 0xFFD69E76, ['u'] = 0xFFB97A4E, ['U'] = 0xFF8F5A36,
            ['e'] = 0xFF2A1E28, ['w'] = 0xFFFFFFFF, ['m'] = 0xFF7A2E2E, ['f'] = 0xFFE8907A,
            ['h'] = 0xFF4A3022, ['H'] = 0xFF6E4A33, ['y'] = 0xFFE3C46A, ['Y'] = 0xFFB8963E,
            ['g'] = 0xFFD2D4DA, ['G'] = 0xFF9A9DA8, ['k'] = 0xFF24212A, ['K'] = 0xFF423D4E,
            ['n'] = 0xFF2E3F73, ['N'] = 0xFF1F2A52, ['c'] = 0xFFE9EDF3, ['t'] = 0xFFB3303A, ['T'] = 0xFF7E1F28,
            ['j'] = 0xFF667F3C, ['J'] = 0xFF4B5E2B, ['a'] = 0xFF3B8E8A, ['A'] = 0xFF2A6563,
            ['z'] = 0xFFE0B040, ['Z'] = 0xFFB08420, ['b'] = 0xFF8A5B3C, ['B'] = 0xFF66412A,
            ['L'] = 0xFFF5F5F5, ['E'] = 0xFFC9CED8, ['p'] = 0xFF8E5AA8, ['P'] = 0xFF6A3F80,
            ['v'] = 0xFF6E7040, ['V'] = 0xFF4E5030, ['x'] = 0xFFE8C040, ['X'] = 0xFFC03030,
            ['i'] = 0xFF30303A, ['M'] = 0xFF4A4A55, ['W'] = 0xFF9A9AA8
        };

        private sealed class Portrait
        {
            public readonly string[] Closed;
            public readonly Dictionary<int, string> Open;   // the rows the open mouth changes, by row
            public Portrait(string[] closed, Dictionary<int, string> open) { Closed = closed; Open = open; }
        }

        private static readonly Dictionary<NewsSpeaker, Portrait> Cast = new Dictionary<NewsSpeaker, Portrait>
        {
            [NewsSpeaker.Anchor] = new Portrait(
                new[]
                {
                    "................................",
                    "............oooooooo............",
                    "..........oohhhhhhhhoo..........",
                    ".........ohhhHHHHhhhhho.........",
                    "........ohhhHHHhhhhhhhho........",
                    "........ohhhhhhhhhhhhhho........",
                    "........ohhhhhhhhhhhhhho........",
                    "........ohhhhhhsshhhhhho........",
                    "........ohhhsssssssshhho........",
                    ".......ohhhssssssssssHhho.......",
                    ".......ohhhshhsssshhsHhho.......",
                    ".......ohhhssssssssssHhho.......",
                    ".......ohhhswessssewsHhho.......",
                    ".......ohhhssssssssssHhho.......",
                    ".......ohhhsssssSssssHhho.......",
                    ".......ohhhssssSSssssHhho.......",
                    ".......ohhhsfssssssfsHhho.......",
                    ".......ohhosssmmmmsssHhho.......",
                    ".......ohhoosssssSSSoHhho.......",
                    "........oo..osssssso.ooo........",
                    "............oSSSSSSo............",
                    "..........ooosssssSooo..........",
                    "......ooooNncssttsScnNoooo......",
                    "....ooNnnnnncccttcccnnnnnNoo....",
                    "...oNNnnnnnnnccttccnnnnnnnnNo...",
                    "..oNNnnnnnnnnccttccnnnnnnnnnNo..",
                    "..oNNnnnNnnnnncttcnnnnnNnnnnNo..",
                    "..oNNnnnNnnnnnnTTnnnnnnNnnnnNo..",
                    "..oNNnnnNnnnnnnccnnnnnnNnnnnNo..",
                    "..oNNnnnNnnnnnnnnnnnnnnNnnnnNo..",
                    "..oNNnnnNnnnnnnnnnnnnnnNnnnnNo..",
                    "..oNNnnnNnnnnnnnnnnnnnnNnnnnNo..",
                },
                new Dictionary<int, string>
                {
                    [17] = ".......ohhosssmwwmsssHhho.......",
                    [18] = ".......ohhoosssmmSSSoHhho.......",
                }),
            [NewsSpeaker.Biff] = new Portrait(
                new[]
                {
                    "................................",
                    "................................",
                    "...........oooooooooo...........",
                    "..........oyyyyyyyyyyo..........",
                    ".........oyyyyYYyyyyyyo.........",
                    "........oyyyyyyYYyyyyyyo........",
                    "........oyyyyyyyyyyyyyyo........",
                    "........oyyyysssyyyyyyyo........",
                    "........oysssssssssssSyo........",
                    "........oYsssssssssssSYo........",
                    "........oYssYYssssYYsSYo........",
                    "........ossssssssssssSSo........",
                    "........ossswessssewsSSo........",
                    "........ossssssssssssSSo........",
                    "........osssssssSssssSSo........",
                    ".........osssssSSssssSo.........",
                    ".........osssssssssssSo.........",
                    "..........osssmmmmssso..........",
                    "...........osssssSSSo...........",
                    "............osssssso....o.......",
                    "............oSSSSSSo...oMo......",
                    "..........ooosssssSooooWWWo.....",
                    "......ooooJjcJssssJcjJoMMMo.....",
                    "....ooJjjjjjJccccccJjjjMMMoo....",
                    "...oJJjjjjjjjccccccjjjjjijjJo...",
                    "..oJJjjjjjjjjccccccjjjjjijjjJo..",
                    "..oJJjjjJjjjjjccccjjjjjJijjjJo..",
                    "..oJJjjjJjjjjjjccjjjjjjJijjjJo..",
                    "..oJJjjjJjjjjjjccjjjjjsssssjJo..",
                    "..oJJjjjJjjjjjjjjjjjjjsssssjJo..",
                    "..oJJjjjJjjjjjjjjjjjjjsssssjJo..",
                    "..oJJjjjJjjjjjjjjjjjjjsssssjJo..",
                },
                new Dictionary<int, string>
                {
                    [17] = "..........osssmwwmssso..........",
                    [18] = "...........osssmmSSSo...........",
                }),
            [NewsSpeaker.Carly] = new Portrait(
                new[]
                {
                    "............oooooooo............",
                    "..........ookkkkkkkkoo..........",
                    "........ookkkKKKkkkkkkoo........",
                    ".......oKkkkkkkkkkkkkkkko.......",
                    "......okkkkkkkkkkKKKkkkKko......",
                    "......okKkkkkkkkkkkkkkkkko......",
                    "......okkkkkkkkkkkkkkkkKko......",
                    "......okkkkkuuuuuuuukkkkko......",
                    ".....okkkkuuuuuuuuuuuUkkkko.....",
                    ".....okkKkuuuuuuuuuuuUkkkko.....",
                    ".....okkkkuukkuuuukkuUkKkko.....",
                    ".....okkkkuuuuuuuuuuuUkkkko.....",
                    ".....okkkkuuweuuuuewuUkkkko.....",
                    ".....okkKkuuuuuuuuuuuUkkkko.....",
                    ".....okkkkuuuuuuUuuuuUkKkko.....",
                    ".....okkkkuuuuuUUuuuuUkkkko.....",
                    ".....okkkkuuuuuuuuuuuUkkkko.....",
                    ".....okkKkouuummmmuuuokkkko.....",
                    ".....okkkkoouuuuuUUUookKkko.....",
                    ".....okkkko.ouuuuuuo.okkkko.....",
                    "......oooo..oUUUUUUo..ooMo......",
                    "..........ooouuuuuUooooWWWo.....",
                    "......ooooAazzzzzzzzaAoMMMo.....",
                    "....ooAaaaaaZZZZZZZZaaaMMMoo....",
                    "...oAAaaaaaaazzzzzzaaaaaiaaAo...",
                    "..oAAaaaaaaaazzzzzzaaaaaiaaaAo..",
                    "..oAAaaaAaaaaZzzzzaaaaaAiaaaAo..",
                    "..oAAaaaAaaaaaazzaaaaaaAiaaaAo..",
                    "..oAAaaaAaaaaaazzaaaaasssssaAo..",
                    "..oAAaaaAaaaaaaaaaaaaasssssaAo..",
                    "..oAAaaaAaaaaaaaaaaaaasssssaAo..",
                    "..oAAaaaAaaaaaaaaaaaaasssssaAo..",
                },
                new Dictionary<int, string>
                {
                    [17] = ".....okkKkouuumwwmuuuokkkko.....",
                    [18] = ".....okkkkoouuummUUUookKkko.....",
                }),
            [NewsSpeaker.Sagen] = new Portrait(
                new[]
                {
                    "................................",
                    "................................",
                    "................................",
                    "............oooooooo............",
                    "...........osssssssso...........",
                    ".........oosswwwsssssoo.........",
                    "........oggssssssssssggo........",
                    "........oggssssssssssSGo........",
                    "........oggssssssssssSGo........",
                    "........oggssssssssssSGo........",
                    "........oggsGGssssGGsSGo........",
                    "........oggsiisiisiisSGo........",
                    "........oggiweissiewiSGo........",
                    "........osssiissssiisSSo........",
                    "........osssssssSssssSSo........",
                    ".........ossgggSSgggsSo.........",
                    ".........osggggggggggSo.........",
                    "..........ogggmmmmgggo..........",
                    "...........oggggggggo...........",
                    "...........ogGGGGGGgo...........",
                    "............oSSSSSSo............",
                    "..........ooBbbbbbbboo..........",
                    "......ooooBBBBBBBBBBBBoooo......",
                    "....ooBbbbbbbbbbbbbbbbbbbBoo....",
                    "...oBBbbbbbbbbbbbbbbbbbbbbbBo...",
                    "..oBBbbbbbbbbbbbbbbbbbbbbbbbBo..",
                    "..oBBbbbBbbbbbbbbbbbbbbBbbbbBo..",
                    "..oBBbbbBbbbbbbbbbbbbbbBbbbbBo..",
                    "..oBBbbbBbbbbbbbbbbbbbbBbbbbBo..",
                    "..oBBbbbBbbbbbbbbbbbbbbBbbbbBo..",
                    "..oBBbbbBbbbbbbbbbbbbbbBbbbbBo..",
                    "..oBBbbbBbbbbbbbbbbbbbbBbbbbBo..",
                },
                new Dictionary<int, string>
                {
                    [17] = "..........ogggmwwmgggo..........",
                    [18] = "...........ogggmmgggo...........",
                }),
            [NewsSpeaker.Curie] = new Portrait(
                new[]
                {
                    "............okkkkkko............",
                    "...........okkkkkkkko...........",
                    "...........ooKKKKKKoo...........",
                    "..........okkkkkkkkkko..........",
                    ".........okkkKKKKkkkkko.........",
                    "........okkkkkkkkkkkkkko........",
                    "........okkkkkkkkkkkkkko........",
                    "........okkksssssssskkko........",
                    "........oksssssssssssSko........",
                    "........oksssssssssssSko........",
                    "........oksskksssskksSko........",
                    "........oksssssssssssSko........",
                    "........oksswessssewsSko........",
                    "........oksssssssssssSko........",
                    "........osssssssSssssSSo........",
                    ".........osssssSSssssSo.........",
                    ".........ossfssssssfsSo.........",
                    "..........osssmmmmssso..........",
                    "...........osssssSSSo...........",
                    "............osssssso............",
                    "............oSSSSSSo............",
                    "..........ooosssssSooo..........",
                    "......ooooELpsEssESpLEoooo......",
                    "....ooELLLLLppEppEppLLLLLEoo....",
                    "...oEELLLLLLLpEppEpLLLLLLLLEo...",
                    "..oEELLLLLLLLpEppEpLLnLLLLLLEo..",
                    "..oEELLLELLLLLEppELLLnLELLLLEo..",
                    "..oEELLLELLLLLEppELLEEEELLLLEo..",
                    "..oEELLLELLLLLLppLLLLLLELLLLEo..",
                    "..oEELLLELLLLLLLLLLLLLLELLLLEo..",
                    "..oEELLLELLLLLLLLLLLLLLELLLLEo..",
                    "..oEELLLELLLLLLLLLLLLLLELLLLEo..",
                },
                new Dictionary<int, string>
                {
                    [17] = "..........osssmwwmssso..........",
                    [18] = "...........osssmmSSSo...........",
                }),
            [NewsSpeaker.Pattoff] = new Portrait(
                new[]
                {
                    "...........oooooooooo...........",
                    ".........oovvvvvvvvvvoo.........",
                    "........ovvvvvvvvvvvvvvo........",
                    ".......ovvvvvvvxxvvvvvvvo.......",
                    ".......ovvvvvvvxxvvvvvvvo.......",
                    ".......oXXXXXXXXXXXXXXXXo.......",
                    ".......oXXXXXXXXXXXXXXXXo.......",
                    ".......okkkkkkkkkkkkkkkko.......",
                    "........oKKKKKKKKKKKKKKo........",
                    "........ogsssssssssssSGo........",
                    "........ogssggssssggsSGo........",
                    "........ogsssssssssssSGo........",
                    "........ossswessssewsSSo........",
                    "........osssSssssssSsSSo........",
                    "........osssssssSssssSSo........",
                    ".........osssssSSssssSo.........",
                    ".........ossGggggggGsSo.........",
                    "..........osssmmmmssso..........",
                    "...........osssssSSSo...........",
                    "............osssssso............",
                    "............oSSSSSSo............",
                    "..........ooosssssSooo..........",
                    "......ooooVvcssVVsScvVoooo......",
                    "....ooxxxxvvcccVVcccvvxxxxoo....",
                    "...oVVvvvvvvvccVVccvvvvvvvvVo...",
                    "..oVVvXXXXxxvccVVccvvvvvvvvvVo..",
                    "..oVVvxxXXxxvvcVVcvvvvvVvvvvVo..",
                    "..oVVvvxVvvvvvvccvvvvvvVvvvvVo..",
                    "..oVVvvxVvvvvvvccvvvvvvVvvvvVo..",
                    "..oVVvvvVvvvvvvvvvvvvvvVvvvvVo..",
                    "..oVVvvvVvvvvvvvvvvvvvvVvvvvVo..",
                    "..oVVvvvVvvvvvvvvvvvvvvVvvvvVo..",
                },
                new Dictionary<int, string>
                {
                    [17] = "..........osssmwwmssso..........",
                    [18] = "...........osssmmSSSo...........",
                }),
        };

        /// <summary>
        /// The two frames of a speaker's portrait, mouth closed and open, as Size x Size ARGB pixels (0 transparent).
        /// Throws on a malformed grid, as PixelPainter does: the self-test reads every one.
        /// </summary>
        public static (uint[] Closed, uint[] Open) Frames(NewsSpeaker speaker)
        {
            if (!Cast.TryGetValue(speaker, out Portrait? portrait)) throw new KeyNotFoundException($"no portrait for {speaker}");
            string[] open = (string[])portrait.Closed.Clone();
            foreach (var (row, text) in portrait.Open)
            {
                if (row < 0 || row >= open.Length) throw new FormatException($"{speaker}'s open mouth changes row {row}, outside the picture");
                open[row] = text;
            }
            return (Paint(speaker, portrait.Closed), Paint(speaker, open));
        }

        private static uint[] Paint(NewsSpeaker speaker, string[] rows)
        {
            if (rows.Length != Size) throw new FormatException($"{speaker}'s portrait has {rows.Length} rows, not {Size}");
            var pixels = new uint[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                if (rows[y].Length != Size) throw new FormatException($"{speaker}'s portrait row {y} is {rows[y].Length} wide, not {Size}");
                for (int x = 0; x < Size; x++)
                {
                    if (!Palette.TryGetValue(rows[y][x], out uint colour))
                        throw new FormatException($"{speaker}'s portrait row {y} has the unknown letter '{rows[y][x]}'");
                    pixels[y * Size + x] = colour;
                }
            }
            return pixels;
        }

        /// <summary>
        /// Who is on screen while someone speaks: the speaker alone, except the science desk, who are a double act and
        /// always shown together, so the number on screen follows who is talking.
        /// </summary>
        public static NewsSpeaker[] OnScreen(NewsSpeaker talking) =>
            talking == NewsSpeaker.Sagen || talking == NewsSpeaker.Curie ? new[] { NewsSpeaker.Sagen, NewsSpeaker.Curie } : new[] { talking };

        /// <summary>
        /// One shot, SceneWidth x SceneHeight: the set behind the speaker and the speaker in front, the anchor at the
        /// studio desk. The double act is a two-shot, each in front of their own set, the one talking with the mouth
        /// frame asked for and the other's closed. Null for the idle screen: the empty studio.
        /// </summary>
        public static uint[] Scene(NewsSpeaker? talking, bool mouthOpen)
        {
            if (talking == null)
            {
                uint[] empty = Backdrop(NewsSpeaker.Anchor);
                Desk(empty);
                return empty;
            }
            NewsSpeaker[] cast = OnScreen(talking.Value);
            if (cast.Length == 1)
            {
                uint[] scene = Backdrop(talking.Value);
                Place(scene, Frame(talking.Value, mouthOpen), (SceneWidth - Size) / 2);
                if (talking == NewsSpeaker.Anchor) Desk(scene);
                return scene;
            }
            // Split down the middle: Sagen's starfield on the left, Curie's laboratory on the right
            uint[] left = Backdrop(cast[0]), right = Backdrop(cast[1]);
            var two = new uint[SceneWidth * SceneHeight];
            int half = SceneWidth / 2;
            for (int y = 0; y < SceneHeight; y++)
                for (int x = 0; x < SceneWidth; x++)
                    two[y * SceneWidth + x] = x == half - 1 || x == half ? 0xFF10141E : x < half ? left[y * SceneWidth + x] : right[y * SceneWidth + x];
            Place(two, Frame(cast[0], mouthOpen && talking == cast[0]), (half - Size) / 2);
            Place(two, Frame(cast[1], mouthOpen && talking == cast[1]), half + (half - Size) / 2);
            return two;
        }

        private static uint[] Frame(NewsSpeaker speaker, bool open)
        {
            var (closed, opened) = Frames(speaker);
            return open ? opened : closed;
        }

        // A portrait stands on the bottom edge of the shot
        private static void Place(uint[] scene, uint[] portrait, int left)
        {
            int top = SceneHeight - Size;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    uint colour = portrait[y * Size + x];
                    if (colour >> 24 == 0) continue;
                    int sx = left + x;
                    if (sx >= 0 && sx < SceneWidth) scene[(top + y) * SceneWidth + sx] = colour;
                }
        }

        // The studio desk, in front of the anchor: a pale top edge, a dark front and the network's red stripe
        private static void Desk(uint[] scene)
        {
            Fill(scene, 4, 33, SceneWidth - 5, 33, 0xFFD9DEE8);
            Fill(scene, 4, 34, SceneWidth - 5, SceneHeight - 1, 0xFF26304A);
            Fill(scene, 4, 36, SceneWidth - 5, 36, 0xFFC0392B);
            Fill(scene, 4, 34, 4, SceneHeight - 1, 0xFF1A2236);
            Fill(scene, SceneWidth - 5, 34, SceneWidth - 5, SceneHeight - 1, 0xFF1A2236);
        }

        private static void Fill(uint[] scene, int x0, int y0, int x1, int y1, uint colour)
        {
            for (int y = Math.Max(0, y0); y <= Math.Min(SceneHeight - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(SceneWidth - 1, x1); x++)
                    scene[y * SceneWidth + x] = colour;
        }

        private static void Disc(uint[] scene, int cx, int cy, int r, uint colour)
        {
            for (int y = cy - r; y <= cy + r; y++)
                for (int x = cx - r; x <= cx + r; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r + r && x >= 0 && y >= 0 && x < SceneWidth && y < SceneHeight)
                        scene[y * SceneWidth + x] = colour;
        }

        // A colour between two, for the skies' and walls' bands
        private static uint Blend(uint a, uint b, double t)
        {
            uint Channel(int shift) => (uint)Math.Round(((a >> shift) & 0xFF) * (1 - t) + ((b >> shift) & 0xFF) * t) << shift;
            return 0xFF000000 | Channel(16) | Channel(8) | Channel(0);
        }

        // "ENN" in a 3x5 and two 4x5 letters, white, for the studio's wall sign
        private static readonly string[] Logo =
        {
            "###.#..#.#..#",
            "#...##.#.##.#",
            "##..#.##.#.##",
            "#...#..#.#..#",
            "###.#..#.#..#",
        };

        /// <summary>
        /// The set behind each speaker, so a viewer knows who is on before reading the caption: the studio for the
        /// anchor, open country for the environment correspondent, a town at dusk for humanitarian affairs, a
        /// starfield and a laboratory for the science desk, and the map room for the General. Drawn in code from a
        /// few flat bands and shapes, at the scene's own size; there is nothing random in them, so a shot is always
        /// the same picture.
        /// </summary>
        public static uint[] Backdrop(NewsSpeaker speaker)
        {
            var scene = new uint[SceneWidth * SceneHeight];
            switch (speaker)
            {
                case NewsSpeaker.Anchor:
                {
                    for (int y = 0; y < SceneHeight; y++) Fill(scene, 0, y, SceneWidth - 1, y, Blend(0xFF22355E, 0xFF111A30, y / (double)SceneHeight));
                    for (int x = 6; x < SceneWidth; x += 12) Fill(scene, x, 0, x, SceneHeight - 1, 0xFF2C4272);
                    Fill(scene, 0, 18, SceneWidth - 1, 19, 0xFF8E1F26);
                    // A monitor with the world on it, and the network's sign
                    Fill(scene, 3, 3, 18, 15, 0xFF0B0F18);
                    Fill(scene, 4, 4, 17, 14, 0xFF2B5C8A);
                    Fill(scene, 6, 6, 9, 9, 0xFF5FA04A); Fill(scene, 11, 8, 15, 12, 0xFF5FA04A); Fill(scene, 7, 11, 8, 12, 0xFF5FA04A);
                    Fill(scene, 54, 4, 68, 12, 0xFFC0392B);
                    for (int y = 0; y < Logo.Length; y++)
                        for (int x = 0; x < Logo[y].Length; x++)
                            if (Logo[y][x] == '#') scene[(6 + y) * SceneWidth + 55 + x] = 0xFFFFFFFF;
                    break;
                }
                case NewsSpeaker.Biff:
                {
                    for (int y = 0; y < 26; y++) Fill(scene, 0, y, SceneWidth - 1, y, Blend(0xFF7EC6EC, 0xFFD3EEF8, y / 26.0));
                    Disc(scene, 61, 6, 3, 0xFFF8DC6A);
                    Fill(scene, 8, 5, 17, 6, 0xFFFFFFFF); Fill(scene, 10, 4, 14, 4, 0xFFFFFFFF); Fill(scene, 40, 9, 47, 10, 0xFFFFFFFF);
                    for (int x = 0; x < SceneWidth; x++)
                    {
                        int hill = 19 + (int)Math.Round(3 * Math.Sin(x / 9.0) + 2 * Math.Sin(x / 4.0 + 1));
                        Fill(scene, x, hill, x, 25, 0xFF4E8A3E);
                    }
                    Fill(scene, 0, 26, SceneWidth - 1, SceneHeight - 1, 0xFF6FB04E);
                    for (int x = 1; x < SceneWidth; x += 5) scene[(28 + x % 3 * 4) * SceneWidth + x] = 0xFF4F8E3C;
                    // A tree and a fence line
                    Fill(scene, 64, 14, 65, 27, 0xFF6B4A2E); Disc(scene, 64, 12, 5, 0xFF3F7A36);
                    for (int x = 2; x < SceneWidth; x += 7) Fill(scene, x, 27, x, 31, 0xFF8A6A44);
                    Fill(scene, 0, 28, SceneWidth - 1, 28, 0xFF9C7A50);
                    break;
                }
                case NewsSpeaker.Carly:
                {
                    for (int y = 0; y < 32; y++) Fill(scene, 0, y, SceneWidth - 1, y, Blend(0xFF3B2A5A, 0xFFE08A4A, y / 32.0));
                    int[] heights = { 14, 9, 18, 12, 6, 16, 11, 20, 8, 13 };
                    for (int i = 0; i < heights.Length; i++)
                    {
                        int x0 = i * 7 + (i % 2), top = heights[i];
                        Fill(scene, x0, top, x0 + 6, 31, 0xFF2A2438);
                        for (int y = top + 2; y < 30; y += 3)
                            for (int x = x0 + 1; x < x0 + 6; x += 2)
                                if ((x * 7 + y * 3 + i) % 5 < 2) scene[y * SceneWidth + x] = 0xFFF4CE46;
                    }
                    Fill(scene, 0, 32, SceneWidth - 1, 32, 0xFF6A6A76);
                    Fill(scene, 0, 33, SceneWidth - 1, SceneHeight - 1, 0xFF3A3A44);
                    break;
                }
                case NewsSpeaker.Sagen:
                {
                    Fill(scene, 0, 0, SceneWidth - 1, SceneHeight - 1, 0xFF0A0C1E);
                    // Stars from a fixed sequence, so the sky is the same every time
                    uint seed = 2463534242;
                    for (int i = 0; i < 70; i++)
                    {
                        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                        int x = (int)(seed % SceneWidth), y = (int)(seed / SceneWidth % SceneHeight);
                        scene[y * SceneWidth + x] = i % 4 == 0 ? 0xFFB8C4FF : i % 3 == 0 ? 0xFF6A7090 : 0xFFFFFFFF;
                    }
                    Disc(scene, 5, 34, 11, 0xFF3A6EA5);
                    Disc(scene, 7, 32, 8, 0xFF5C93C9);
                    Disc(scene, 9, 30, 4, 0xFF84B5E0);
                    // A satellite crossing the sky
                    Fill(scene, 26, 6, 28, 7, 0xFFC0CBDC); Fill(scene, 22, 6, 25, 7, 0xFF46C4E4); Fill(scene, 29, 6, 32, 7, 0xFF46C4E4);
                    break;
                }
                case NewsSpeaker.Curie:
                {
                    for (int y = 0; y < SceneHeight; y++) Fill(scene, 0, y, SceneWidth - 1, y, y % 6 == 5 ? 0xFFC5D3D1 : 0xFFDDE8E6);
                    for (int x = 5; x < SceneWidth; x += 9) Fill(scene, x, 0, x, SceneHeight - 1, 0xFFC5D3D1);
                    uint[] liquids = { 0xFF6FC23A, 0xFF46C4E4, 0xFFE05A5A, 0xFFF4CE46, 0xFF8E5AA8 };
                    foreach (int shelf in new[] { 11, 21 })
                    {
                        Fill(scene, 0, shelf, SceneWidth - 1, shelf, 0xFF8E6A4A);
                        for (int x = 2, n = shelf; x < SceneWidth - 2; x += 6, n++)
                        {
                            Fill(scene, x, shelf - 4, x + 2, shelf - 1, 0xFFB4D8E8);
                            Fill(scene, x, shelf - 2, x + 2, shelf - 1, liquids[n % liquids.Length]);
                            scene[(shelf - 5) * SceneWidth + x + 1] = 0xFFB4D8E8;
                        }
                    }
                    Fill(scene, 0, 33, SceneWidth - 1, SceneHeight - 1, 0xFF5A6470);
                    Fill(scene, 0, 33, SceneWidth - 1, 33, 0xFF8A949E);
                    break;
                }
                default:   // the General's map room
                {
                    Fill(scene, 0, 0, SceneWidth - 1, SceneHeight - 1, 0xFF2F3A2A);
                    Fill(scene, 2, 2, SceneWidth - 3, 31, 0xFF5A4630);
                    Fill(scene, 3, 3, SceneWidth - 4, 30, 0xFF7FA8C8);
                    // Land on the map, its grid, and the arrows of a campaign
                    Fill(scene, 6, 6, 24, 20, 0xFFD8C49A); Fill(scene, 10, 18, 30, 27, 0xFFD8C49A); Fill(scene, 40, 5, 64, 16, 0xFFD8C49A);
                    Fill(scene, 48, 14, 60, 26, 0xFFD8C49A); Fill(scene, 20, 9, 26, 13, 0xFFB8A070);
                    for (int x = 3; x <= SceneWidth - 4; x += 8) Fill(scene, x, 3, x, 30, 0xFFC4AE84);
                    for (int y = 3; y <= 30; y += 8) Fill(scene, 3, y, SceneWidth - 4, y, 0xFFC4AE84);
                    Fill(scene, 14, 12, 44, 12, 0xFFC03030); scene[11 * SceneWidth + 43] = 0xFFC03030; scene[13 * SceneWidth + 43] = 0xFFC03030;
                    Fill(scene, 56, 8, 56, 20, 0xFF2B5C8A); scene[9 * SceneWidth + 55] = 0xFF2B5C8A; scene[9 * SceneWidth + 57] = 0xFF2B5C8A;
                    Disc(scene, 12, 24, 1, 0xFFC03030); Disc(scene, 52, 11, 1, 0xFF2B5C8A);
                    Fill(scene, 0, 33, SceneWidth - 1, SceneHeight - 1, 0xFF1E2619);
                    break;
                }
            }
            return scene;
        }

        private static readonly Dictionary<(NewsSpeaker?, bool), BitmapSource> shots = new Dictionary<(NewsSpeaker?, bool), BitmapSource>();

        /// <summary>A shot as the television shows it: Scene, enlarged Scale times by repeating whole pixels, frozen and kept.</summary>
        public static BitmapSource Shot(NewsSpeaker? talking, bool mouthOpen)
        {
            if (shots.TryGetValue((talking, mouthOpen), out BitmapSource? kept)) return kept;
            BitmapSource bitmap = Enlarge(Scene(talking, mouthOpen), SceneWidth, SceneHeight, Scale);
            shots[(talking, mouthOpen)] = bitmap;
            return bitmap;
        }

        // Whole-pixel enlargement done here rather than by WPF's scaling, which Classic style sets to smooth
        private static BitmapSource Enlarge(uint[] pixels, int width, int height, int scale)
        {
            int w = width * scale, h = height * scale;
            var big = new int[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    big[y * w + x] = unchecked((int)pixels[y / scale * width + x / scale]);
            BitmapSource bitmap = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, big, w * 4);
            bitmap.Freeze();
            return bitmap;
        }
    }
}
