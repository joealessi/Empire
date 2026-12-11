using System;
using System.Collections.Generic;

namespace EmpireGame
{
    /// <summary>
    /// The few Pixel-style pictures the Kenney packs do not have (a submarine, a carrier, a cargo ship,
    /// the satellites, hills and mountains), drawn here as 16x16 character grids in the packs' own
    /// palette and outline, so they sit beside the pack art without looking borrowed from elsewhere.
    ///
    /// One character a pixel. The letters are the Tiny Battle colours: 'o' its dark outline, '1' to '4'
    /// its grey ramp from dark to light, 'w' white, 'b'/'B' the cyan of water and windows. Greys written
    /// as '2', '3' and '4' are the paint that takes the owner's colour (see PixelArt); '1' and the rest do
    /// not. Terrain letters: 'g' grass, 'G' dark grass, 'h' light grass, 'd' deep green, 'k' and 'K' earth,
    /// 'r' rock, 'R' light rock, 'n' snow. For the resource icons: 'v' and 'V' uranium green, 'y' warning yellow,
    /// 'x' near black. '.' is transparent.
    ///
    /// To add one: a grid of 16 rows of 16 characters under its name, and "painted:Name" in sprites.json.
    /// The self-test fails on a grid of the wrong size or an unknown letter.
    /// </summary>
    internal static class PixelPainter
    {
        private static readonly Dictionary<char, uint> Palette = new Dictionary<char, uint>
        {
            ['.'] = 0x00000000,
            ['o'] = 0xFF3F2631, ['1'] = 0xFF52607C, ['2'] = 0xFF677794, ['3'] = 0xFF8B9BB4, ['4'] = 0xFFC0CBDC,
            ['w'] = 0xFFFFFFFF, ['b'] = 0xFF46C4E4, ['B'] = 0xFFD9F7FF,
            ['g'] = 0xFF84C669, ['G'] = 0xFF65A556, ['h'] = 0xFF8BD87D, ['d'] = 0xFF439545,
            ['k'] = 0xFFBD8A5A, ['K'] = 0xFF8E5F3E, ['r'] = 0xFF8B8B96, ['R'] = 0xFFB4B6C2, ['n'] = 0xFFF2F6FA,
            ['v'] = 0xFF6FC23A, ['V'] = 0xFFA8EE6C, ['y'] = 0xFFF4CE46, ['x'] = 0xFF2A2A30
        };

        private const string TeamLetters = "234";

        internal static readonly Dictionary<string, string[]> Grids = new Dictionary<string, string[]>
        {
            // Resource icons the packs lack (gold and oil come from the packs: a coin and a fuel can)
            ["Steel"] = new[]
            {
                "................",
                "................",
                "................",
                "....oooooooo....",
                "...o4w44444Ro...",
                "..o4444444443o..",
                ".oooooooooooooo.",
                ".o333333333332o.",
                ".o333333333322o.",
                ".o333333333322o.",
                ".oooooooooooooo.",
                "................",
                "................",
                "................",
                "................",
                "................",
            },
            ["Uranium"] = new[]
            {
                "................",
                "....oooooooo....",
                "...o11111111o...",
                "...oooooooooo...",
                "...ovVVVVVVvo...",
                "...ovyyyyyyvo...",
                "...ovyxxyyxvo...",
                "...ovyxxxxyvo...",
                "...ovyyxxyyvo...",
                "...ovyxyyxyvo...",
                "...ovyyyyyyvo...",
                "...ovvvvvvvvo...",
                "...oooooooooo...",
                "...o11111111o...",
                "....oooooooo....",
                "................",
            },
            ["Transport"] = new[]
            {
                "................",
                "................",
                "................",
                "......oooooooo..",
                ".....oo44oo44oo.",
                ".....oo33oo33oo.",
                ".....oo22oo22oo.",
                ".oooooooooooooo.",
                "oo444444444w43oo",
                "oo333333333w32oo",
                "oo333333333w32oo",
                "oo2222222222222o",
                ".oo22222222222oo",
                "..BBBBBBBBBBBBB.",
                "...bbbbbbbbbbb..",
                "................",
            },
            ["Submarine"] = new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "......oooo......",
                ".....oo44oo.....",
                ".....oo32oo.....",
                "..ooooo32ooooo..",
                ".oo4444443333oo.",
                "oo433333333322oo",
                "oo222222222222oo",
                ".ooooooooooooooB",
                "..BBBBBBBBBBBBB.",
                "...bbbbbbbbbbb..",
                "................",
            },
            ["Carrier"] = new[]
            {
                "................",
                "................",
                "................",
                "..........ooo...",
                ".........oo4oo..",
                ".........oo3oo..",
                "oooooooooooooooo",
                "o44444444444444o",
                "o3w333w333w333wo",
                "o33333333333333o",
                "oo222222222222oo",
                ".oo2222222222oo.",
                "..oooooooooooo..",
                "..BBBBBBBBBBBB..",
                "...bbbbbbbbbb...",
                "................",
            },
            ["OrbitingSatellite"] = new[]
            {
                "................",
                "................",
                "................",
                "................",
                "oooooo....oooooo",
                "obBbBo.oo.obBbBo",
                "oBbBbooooooBbBbo",
                "obBbBoo44oobBbBo",
                "oBbBbo4332oBbBbo",
                "obBbBoo22oobBbBo",
                "oooooooooooooooo",
                ".......oo.......",
                "......o44o......",
                ".......oo.......",
                "................",
                "................",
            },
            ["GeosynchronousSatellite"] = new[]
            {
                "................",
                "......oooo......",
                ".....o4ww4o.....",
                "......o33o......",
                "......o33o......",
                "oooooooooooooooo",
                "obBbBo4443obBbBo",
                "oBbBbo3332oBbBbo",
                "obBbBo3322obBbBo",
                "oBbBbo2222oBbBbo",
                "oooooooooooooooo",
                "......o22o......",
                "......oooo......",
                "................",
                "................",
                "................",
            },
            ["ASATSatellite"] = new[]
            {
                "................",
                "................",
                ".......oo.......",
                "......o44o......",
                "......o33o......",
                ".ooo..o33o..ooo.",
                ".obooo3332ooobo.",
                ".oBbo433332obBo.",
                ".obooo3332ooobo.",
                ".ooo..o22o..ooo.",
                "......o22o......",
                ".....oo11oo.....",
                ".....o1oo1o.....",
                ".....oo..oo.....",
                "................",
                "................",
            },
            // The planned space pieces (orbital station, comms and missile defence satellites, shuttle, ICBM),
            // in the satellites' style: panels in water cyan, bodies in the paint greys that take the owner's colour
            ["OrbitalStation"] = new[]
            {
                "................",
                ".oooo......oooo.",
                ".obBo......obBo.",
                ".oBbo..oo..oBbo.",
                ".obBo.o44o.obBo.",
                ".oooooo33oooooo.",
                "....oo3333oo....",
                "...o43322223o...",
                "...o3w2oo2w2o...",
                "...o32211223o...",
                "....oo2222oo....",
                ".oooooo22oooooo.",
                ".obBo.o22o.obBo.",
                ".oBbo..oo..oBbo.",
                ".oooo......oooo.",
                "................",
            },
            ["CommsSatellite"] = new[]
            {
                "................",
                "..oooooo........",
                ".o444444o.......",
                "..o3333o..oo....",
                "...o22o..owo....",
                "....oo..o.oo....",
                ".......o........",
                "oooooooooooooooo",
                "obBbBo4443obBbBo",
                "oBbBbo3332oBbBbo",
                "obBbBo3322obBbBo",
                "oooooooooooooooo",
                "......o22o......",
                "......oooo......",
                "................",
                "................",
            },
            ["MissileDefenceSatellite"] = new[]
            {
                "................",
                "......oooo......",
                ".....o4444o.....",
                "....o433332o....",
                "....o3wooo2o....",
                "oooooo3332oooooo",
                "obBbBo3332obBbBo",
                "oBbBbo3322oBbBbo",
                "obBbBo2222obBbBo",
                "oooooooooooooooo",
                "......o11o......",
                ".....o1oo1o.....",
                "....o1o..o1o....",
                "....oo....oo....",
                "................",
                "................",
            },
            ["Shuttle"] = new[]
            {
                "................",
                "................",
                "................",
                "..........oo....",
                ".........o44o...",
                "........o4333o..",
                "..oooooo33333oo.",
                ".o4444333333332o",
                "ow3333333BB3332o",
                ".o2222222222222o",
                "..ooo22222222oo.",
                "....oo2222oo....",
                "......oooo......",
                "................",
                "................",
                "................",
            },
            ["ICBM"] = new[]
            {
                ".......oo.......",
                "......o44o......",
                "......o43o......",
                "......o33o......",
                ".....oowwoo.....",
                "......o33o......",
                "......o32o......",
                "......o32o......",
                "......o32o......",
                "......o22o......",
                ".....oo22oo.....",
                "....o2o22o2o....",
                "....o2o22o2o....",
                "....oooooooo....",
                ".....oyyyyo.....",
                "......oyyo......",
            },
            ["Hills"] = new[]
            {
                "gggggggggggggggg",
                "gggggggggggggggg",
                "ggggggggggKKKggg",
                "gggggggggKkkkKgg",
                "ggKKKggggKkhkkKg",
                "gKkkkKgggKkkkkKg",
                "KkkhkkKgKkkkkkkK",
                "KkkkkkkKGGGGGGGG",
                "GGGGGGGGgggggggg",
                "ggggggggggKKKKgg",
                "gggggggggKkkhkKg",
                "gggggKKKKkkkkkkK",
                "ggggKkkhkkKGGGGG",
                "gggKkkkkkkkKgggg",
                "gggGGGGGGGGGgggg",
                "gggggggggggggggg",
            },
            ["Mountain"] = new[]
            {
                "gggggggggggggggg",
                "gggggggooggggggg",
                "ggggggornogggggg",
                "gggggornnnoggggg",
                "ggggornnRrrogggg",
                "gggorRnRRrrroggg",
                "ggoRRRRrrrrrrogg",
                "goRRRRrrrrrrrrog",
                "goRRRrrrrrrrrrog",
                "oRRRrrrrrrrrrrro",
                "oRRrrrrr1rrrrr1o",
                "orrrrr1rrrr1rrro",
                "oooooooooooooooo",
                "gGGGGGGGGGGGGGGg",
                "gggggggggggggggg",
                "gggggggggggggggg",
            },
        };

        /// <summary>The named picture, or null if there is none. Throws on a malformed grid.</summary>
        internal static PixelArt.Picture? Paint(string name)
        {
            if (!Grids.TryGetValue(name, out string[]? rows)) return null;
            if (rows.Length != 16) throw new FormatException($"painted '{name}' has {rows.Length} rows, not 16");
            var picture = new PixelArt.Picture { Width = 16, Height = 16, Pixels = new uint[256], Team = new bool[256] };
            for (int y = 0; y < 16; y++)
            {
                if (rows[y].Length != 16) throw new FormatException($"painted '{name}' row {y} is {rows[y].Length} wide, not 16");
                for (int x = 0; x < 16; x++)
                {
                    char letter = rows[y][x];
                    if (!Palette.TryGetValue(letter, out uint colour))
                        throw new FormatException($"painted '{name}' row {y} has the unknown letter '{letter}'");
                    picture.Pixels[y * 16 + x] = colour;
                    picture.Team[y * 16 + x] = TeamLetters.IndexOf(letter) >= 0;
                }
            }
            return picture;
        }
    }
}
