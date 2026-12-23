using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace EmpireGame
{
    /// <summary>One thing wrong with a scenario file: the line it is on (0 when it is about the file as a whole) and what
    /// to do about it.</summary>
    public sealed record ScenarioError(int Line, string Message)
    {
        public override string ToString() => Line > 0 ? $"Line {Line}: {Message}" : Message;
    }

    /// <summary>A problem only building the game can find (no room left around a square for the units a line puts
    /// there), reported against the line that asked for it, like a parse error.</summary>
    public sealed class ScenarioException : Exception
    {
        public int Line { get; }
        public ScenarioException(int line, string message) : base(message) { Line = line; }
    }

    public enum HoldingKind { City, Base, Mine }

    /// <summary>A city, base or mine a scenario puts on the map, as its file line says.</summary>
    public sealed class ScenarioHolding
    {
        public HoldingKind Kind;
        public string Name = "";
        public TilePosition At;
        public bool Capital, Shipyard;
        public ResourceType Resource;                                         // a mine's
        public List<string> Upgrades = new List<string>();                    // civic upgrade keys, from "with ..."
        public List<(Type Type, int Count)> Garrison = new List<(Type, int)>(); // a neutral city's
        public int Line;
    }

    /// <summary>A "units at ..." or "units in ..." line.</summary>
    public sealed class ScenarioUnits
    {
        public bool Inside;              // "in": stored in the holding; "at": on the map
        public TilePosition? At;         // "at x,y"
        public string? Holding;          // "at Berlin" / "in Berlin"
        public List<(Type Type, int Count)> Units = new List<(Type, int)>();
        public int Line;
    }

    public sealed class ScenarioPower
    {
        public string Name = "";
        public int Line;
        public string? Leader, Title, CapitalName;
        public int Colour = -1, ColourLine;
        public AIPlaystyle Style = AIPlaystyle.Balanced;
        public bool RandomStart;
        public TilePosition? RegionFrom, RegionTo;
        public int StartLine;
        public Dictionary<ResourceType, int> Stores = new Dictionary<ResourceType, int>();
        public List<string> Upgrades = new List<string>();   // civic upgrade keys for the whole empire
        public int UpgradesLine;
        public List<ScenarioHolding> Holdings = new List<ScenarioHolding>();
        public List<ScenarioUnits> Units = new List<ScenarioUnits>();

        /// <summary>The name its random start's city takes ("capital:"), or its own name.</summary>
        public string RandomCapital => string.IsNullOrWhiteSpace(CapitalName) ? Name : CapitalName!;

        public bool InRegion(TilePosition p) =>
            RegionFrom is not TilePosition a || RegionTo is not TilePosition b
            || (p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X) && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y));
    }

    public sealed class ScenarioNeutral
    {
        public string Name = "";
        public int Line;
        public List<ScenarioHolding> Cities = new List<ScenarioHolding>();
    }

    public sealed class ScenarioFeeling
    {
        public string From = "", To = "";
        public bool BothWays;
        public int Value;
        public FeelingDrift? Drift;
        public int Line;
    }

    public sealed class ScenarioResource
    {
        public ResourceType Type;
        public TilePosition At;
        public string? Name;
        public int Line;
    }

    /// <summary>
    /// A scenario as its .scene file describes it (the plan's Part 3): the map, the powers with their leaders, holdings
    /// and units, the neutral countries, and the feelings between them all. ScenarioFile reads one; ScenarioBuilder
    /// makes a Game of it.
    /// </summary>
    public sealed class Scenario
    {
        public string Name = "", Description = "";
        public int Width, Height, TurnLimit;
        public TerrainType[,] Terrain = new TerrainType[0, 0];   // [x, y]
        public List<ScenarioResource> Resources = new List<ScenarioResource>();
        public List<ScenarioPower> Powers = new List<ScenarioPower>();
        public List<ScenarioNeutral> Neutrals = new List<ScenarioNeutral>();
        public List<ScenarioFeeling> Feelings = new List<ScenarioFeeling>();
        public int? DefaultFeeling, DefaultNeutralFeeling;

        public ScenarioPower? Power(string? name) =>
            Powers.FirstOrDefault(p => string.Equals(p.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

        public bool IsNeutral(string name) => Neutrals.Any(n => string.Equals(n.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The colour of each power, in file order: its "colour:" line, or else the first of the eight not taken, in
        /// the order the powers are listed. Decided by the file alone, so a power is the same colour whichever one the
        /// human plays.
        /// </summary>
        public Dictionary<ScenarioPower, int> Colours()
        {
            var colours = new Dictionary<ScenarioPower, int>();
            var taken = new HashSet<int>(Powers.Where(p => p.Colour >= 0).Select(p => p.Colour));
            foreach (ScenarioPower power in Powers)
            {
                int colour = power.Colour;
                if (colour < 0)
                {
                    colour = Enumerable.Range(0, MapRenderer.ColourNames.Length).FirstOrDefault(c => !taken.Contains(c));
                    taken.Add(colour);
                }
                colours[power] = colour;
            }
            return colours;
        }

        /// <summary>
        /// The feeling the game starts with from <paramref name="from"/> towards <paramref name="to"/>: a line under
        /// "feelings:" that names the pair, or else "default" between two powers (30 without one) and "default neutral"
        /// when a neutral country is either side (50 without one: Relations.NeutralDefault, so a neutral is nobody's
        /// target unless the file says so). The last line naming a pair wins, but the parser refuses a pair named twice.
        /// </summary>
        public int Feeling(string from, string to)
        {
            int value = IsNeutral(from) || IsNeutral(to) ? DefaultNeutralFeeling ?? Relations.NeutralDefault : DefaultFeeling ?? Relations.Unset;
            foreach (ScenarioFeeling line in Feelings)
                if (Same(line.From, from) && Same(line.To, to) || line.BothWays && Same(line.From, to) && Same(line.To, from))
                    value = line.Value;
            return value;
        }

        public FeelingDrift? Drift(string from, string to)
        {
            FeelingDrift? drift = null;
            foreach (ScenarioFeeling line in Feelings)
                if (Same(line.From, from) && Same(line.To, to) || line.BothWays && Same(line.From, to) && Same(line.To, from))
                    drift = line.Drift;
            return drift;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reads a .scene file (the plan's Part 3; the user asked for scenarios "easily generated by a human"): a plain text
    /// file, one item per line, '#' for comments. Blocks (a power, a neutral country, the map, the feelings) start at the
    /// left margin, and what is in them is indented. docs/Scenario-Format.md is the author's reference; keep it in step
    /// with this.
    ///
    /// Every mistake is reported with its line and with what to write instead, and all of them at once: an author
    /// fixing a file by hand should not have to load it once for each error. Nothing is built from a file with any
    /// error. The parse has two passes, so that a line may name a power or a city defined further down: the first
    /// collects every item with its line, the second resolves names and checks everything against the map, which is
    /// built here as a scratch Map with the game's own rules for coast (StartPlacement.MarkCoastalWater) and for where
    /// a unit may stand (Tile.CanUnitEnter), so the parser and the builder cannot disagree.
    /// </summary>
    public static class ScenarioFile
    {
        /// <summary>One for each of the eight colours: neutral countries do not count, they are grey.</summary>
        public const int MaxPowers = 8;
        public const int MinSize = 10, MaxSize = 250;

        /// <summary>Gold a power starts with when its "stores:" line does not say: a new random game's default.</summary>
        public const int StandardGold = 10;

        /// <summary>The most of a resource a "stores:" line may give: far more than any game earns, and far enough below
        /// int.MaxValue that income can never overflow it.</summary>
        public const int MaxStore = 1_000_000;

        /// <summary>How far from the square a "units at" line names its units may spill when that square is full.</summary>
        public const int SpreadRadius = 4;

        public const string FileFilter = "Scenarios (*.scene)|*.scene|All files (*.*)|*.*";

        /// <summary>The shipped scenarios, beside the exe (Empire.csproj copies the Scenarios folder, as it does Resources).</summary>
        public static string Folder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scenarios");

        /// <summary>The shipped WWII Europe scenario's file (the plan's Part 4), for the playthrough, the previews and the
        /// self-test. Made by tools/make_wwii_europe.py.</summary>
        public const string WwiiEurope = "WWII-Europe-1939.scene";

        /// <summary>The letters a map uses when the file has no "legend:" line.</summary>
        public const string DefaultLegend = "~ sea  . plains  , land  f forest  h hills  ^ mountains";

        // Units a scenario may place. Space pieces (satellites, the station, shuttles, repair missions) and the ICBM are
        // left out: they are launched in play from a site, and have no square to start on.
        private static readonly Type[] PlaceableUnits =
        {
            typeof(Army), typeof(Tank), typeof(Artillery), typeof(AntiAircraft), typeof(Sapper), typeof(Miner), typeof(Spy),
            typeof(Fighter), typeof(Bomber), typeof(Tanker),
            typeof(PatrolBoat), typeof(Destroyer), typeof(Submarine), typeof(Transport), typeof(Carrier), typeof(Battleship)
        };

        /// <summary>A unit's name as the game shows it ("Anti-Aircraft", "Patrol Boat"), which is what a file writes.</summary>
        public static string UnitName(Type type) => Economy.Name(type.Name);

        private static readonly Dictionary<string, Type> UnitsByName = BuildUnitNames();

        private static string Squash(string text) => new string(text.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        private static Dictionary<string, Type> BuildUnitNames()
        {
            var names = new Dictionary<string, Type>();
            foreach (Type type in UnitProductionOrder.Costs.Keys)
            {
                string name = Squash(UnitName(type));
                names[name] = type;
                names[Squash(type.Name)] = type;
                // Plurals, so "6 armies" and "2 tanks" read naturally; "artillery" and "anti-aircraft" are their own
                names[name.EndsWith("y") && !name.EndsWith("ay") ? name[..^1] + "ies" : name + "s"] = type;
            }
            return names;
        }

        private static string UnitList => string.Join(", ", PlaceableUnits.Select(UnitName));

        // ───────────────────────── reading ─────────────────────────

        /// <summary>Reads and checks the file at <paramref name="path"/>, building it once (Check) to find what only a
        /// build can: the scenario, or every error in it.</summary>
        public static (Scenario? Scenario, List<ScenarioError> Errors) Load(string path)
        {
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception ex) { return (null, new List<ScenarioError> { new ScenarioError(0, $"The file could not be read: {ex.Message}") }); }
            try
            {
                var (scenario, errors) = Parse(text);
                if (scenario != null) errors.AddRange(Check(scenario));
                return errors.Count == 0 ? (scenario, errors) : (null, errors);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A mistake the checks above do not foresee must still come back as an error the form can show: the form
                // reopens the last scenario played, and a file that threw would stop it from opening at all
                return (null, new List<ScenarioError> { new ScenarioError(0, $"The file could not be read ({ex.GetType().Name}: {ex.Message}). "
                                                                              + "Check it against docs/Scenario-Format.md.") });
            }
        }

        /// <summary>Builds the scenario once, as the first power, and reports anything the build could not do.</summary>
        public static List<ScenarioError> Check(Scenario scenario)
        {
            try
            {
                ScenarioBuilder.Build(scenario, new GameSettings { Seed = 1, ScenarioPower = scenario.Powers[0].Name });
                return new List<ScenarioError>();
            }
            catch (ScenarioException ex)
            {
                return new List<ScenarioError> { new ScenarioError(ex.Line, ex.Message) };
            }
        }

        private enum Block { None, Map, Power, Neutral, Feelings }

        private sealed class State
        {
            public readonly Scenario Scenario = new Scenario();
            public readonly List<ScenarioError> Errors = new List<ScenarioError>();
            public readonly Dictionary<string, int> TopKeys = new Dictionary<string, int>();
            public readonly List<(int Line, string Row)> Rows = new List<(int, string)>();
            public int MapLine, SizeLine, LegendLine, FeelingsLine;
            public string? Legend;
            public int SizeWidth, SizeHeight;
            public bool SizeBad;   // reported once on its own line; the rows are not then measured against it
            public Block Block;
            public ScenarioPower? Power;
            public ScenarioNeutral? Neutral;
            public readonly Dictionary<ScenarioPower, Dictionary<string, int>> PowerKeys = new Dictionary<ScenarioPower, Dictionary<string, int>>();

            public void Error(int line, string message) => Errors.Add(new ScenarioError(line, message));
        }

        /// <summary>
        /// Reads a scenario from its text. The scenario, or null when there is any error, with every error found, sorted
        /// by line.
        /// </summary>
        public static (Scenario? Scenario, List<ScenarioError> Errors) Parse(string text)
        {
            var state = new State();
            string[] lines = (text ?? "").TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                int line = i + 1;
                string raw = lines[i];
                int hash = raw.IndexOf('#');
                string content = (hash >= 0 ? raw[..hash] : raw).TrimEnd();
                if (content.Trim().Length == 0) continue;
                bool indented = char.IsWhiteSpace(content[0]);
                string body = content.Trim();
                if (indented) ReadIndented(state, line, body);
                else ReadTopLevel(state, line, body);
            }
            Resolve(state);
            var errors = state.Errors.OrderBy(e => e.Line).ToList();
            return (errors.Count == 0 ? state.Scenario : null, errors);
        }

        private static readonly string TopLevelWords =
            "scenario:, description:, size:, turn-limit:, legend:, map:, resource, power, neutral, feelings:";

        private static void ReadTopLevel(State state, int line, string body)
        {
            state.Block = Block.None;
            state.Power = null;
            state.Neutral = null;
            string first = FirstWord(body).ToLowerInvariant();
            string rest = body.Length > first.Length ? body[first.Length..].Trim() : "";

            if (first == "power" || first == "neutral")
            {
                if (rest.Length == 0 || rest.Contains(':'))
                {
                    state.Error(line, $"A {first} needs a name after the word, with nothing else on the line: \"{first} {(first == "power" ? "Germany" : "Spain")}\". "
                                    + "Its leader, cities and units go on the indented lines below it.");
                    return;
                }
                if (first == "power")
                {
                    state.Power = new ScenarioPower { Name = rest, Line = line };
                    state.Scenario.Powers.Add(state.Power);
                    state.PowerKeys[state.Power] = new Dictionary<string, int>();
                    state.Block = Block.Power;
                }
                else
                {
                    state.Neutral = new ScenarioNeutral { Name = rest, Line = line };
                    state.Scenario.Neutrals.Add(state.Neutral);
                    state.Block = Block.Neutral;
                }
                return;
            }
            if (first == "resource")
            {
                ReadResource(state, line, rest);
                return;
            }

            int colon = body.IndexOf(':');
            if (colon < 0)
            {
                state.Error(line, $"\"{Clip(body)}\" is not something a scenario file understands at the left margin. A line there starts with one of: "
                                + $"{TopLevelWords}. If this belongs to the power, neutral, map or feelings above it, indent it.");
                return;
            }
            string key = body[..colon].Trim().ToLowerInvariant();
            string shown = body[..colon].Trim();
            string value = body[(colon + 1)..].Trim();
            if (key is "scenario" or "description" or "size" or "turn-limit" or "legend")
            {
                if (key != "description" && state.TopKeys.TryGetValue(key, out int earlier))
                {
                    state.Error(line, $"\"{key}:\" was already given on line {earlier}. Keep one of the two lines.");
                    return;
                }
                state.TopKeys[key] = line;
            }
            switch (key)
            {
                case "scenario":
                    if (value.Length == 0) state.Error(line, "Give the scenario a name after \"scenario:\", for example \"scenario: The Straits of Valor\".");
                    state.Scenario.Name = value;
                    break;
                case "description":
                    // Several description lines make one paragraph, so a long one can be written on short lines
                    state.Scenario.Description = (state.Scenario.Description + " " + value).Trim();
                    break;
                case "size":
                    var size = Regex.Match(value, @"^(\d+)\s*[xX×]\s*(\d+)$");
                    if (!size.Success)
                        state.Error(line, $"Write the size as width x height in squares, for example \"size: 40 x 24\"; \"{Clip(value)}\" is not in that form.");
                    else
                    {
                        state.SizeWidth = Whole(size.Groups[1].Value);
                        state.SizeHeight = Whole(size.Groups[2].Value);
                        state.SizeLine = line;
                        if (state.SizeWidth < MinSize || state.SizeHeight < MinSize || state.SizeWidth > MaxSize || state.SizeHeight > MaxSize)
                        {
                            state.Error(line, $"A map must be from {MinSize} to {MaxSize} squares each way; {state.SizeWidth} x {state.SizeHeight} is not.");
                            state.SizeBad = true;
                        }
                    }
                    break;
                case "turn-limit":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int limit))
                        state.Error(line, $"\"turn-limit:\" takes a whole number of rounds, or 0 for no limit; \"{Clip(value)}\" is not one.");
                    else state.Scenario.TurnLimit = limit;
                    break;
                case "legend":
                    state.Legend = value;
                    state.LegendLine = line;
                    break;
                case "map":
                    if (value.Length > 0)
                        state.Error(line, "Nothing goes after \"map:\" on its own line: the map's rows go on the lines below it, each indented.");
                    if (state.MapLine > 0) state.Error(line, $"There is already a map, on line {state.MapLine}. A scenario has one.");
                    else state.MapLine = line;
                    state.Block = Block.Map;
                    break;
                case "feelings":
                    if (value.Length > 0)
                        state.Error(line, "Nothing goes after \"feelings:\" on its own line: each feeling goes on an indented line below it, such as \"  Avaria -> Borsk 25\".");
                    state.FeelingsLine = line;
                    state.Block = Block.Feelings;
                    break;
                default:
                    state.Error(line, $"\"{Clip(shown)}:\" is not something a scenario file understands at the left margin. A line there starts with one of: {TopLevelWords}."
                                    + (PowerKeyWords.Contains(key) ? $" \"{key}:\" belongs to a power: indent it under the power's line." : ""));
                    break;
            }
        }

        private static readonly string[] PowerKeyWords = { "leader", "title", "colour", "color", "ai", "start", "capital", "stores", "upgrades" };

        private static void ReadIndented(State state, int line, string body)
        {
            switch (state.Block)
            {
                case Block.Map:
                    state.Rows.Add((line, body));
                    break;
                case Block.Power:
                    ReadPowerLine(state, state.Power!, line, body);
                    break;
                case Block.Neutral:
                    ReadNeutralLine(state, state.Neutral!, line, body);
                    break;
                case Block.Feelings:
                    ReadFeeling(state, line, body);
                    break;
                default:
                    state.Error(line, "This line is indented, but it is not inside a power, a neutral, the map or the feelings. "
                                    + "Remove the indentation, or move it under the line it belongs to.");
                    break;
            }
        }

        private static void ReadPowerLine(State state, ScenarioPower power, int line, string body)
        {
            string first = FirstWord(body).ToLowerInvariant();
            if (first is "city" or "base" or "mine")
            {
                ScenarioHolding? holding = ReadHolding(state, line, body, first, neutral: false);
                if (holding != null) power.Holdings.Add(holding);
                return;
            }
            if (first == "units")
            {
                ScenarioUnits? units = ReadUnits(state, line, body);
                if (units != null) power.Units.Add(units);
                return;
            }

            int colon = body.IndexOf(':');
            string key = colon < 0 ? first : body[..colon].Trim().ToLowerInvariant();
            if (colon < 0 || !PowerKeyWords.Contains(key))
            {
                state.Error(line, $"\"{Clip(body)}\" is not something a power understands. A power's lines are: leader:, title:, colour:, ai:, start:, capital:, "
                                + "stores:, upgrades:, city, base, mine, units at, units in.");
                return;
            }
            if (key == "color") key = "colour";
            var keys = state.PowerKeys[power];
            if (keys.TryGetValue(key, out int earlier))
            {
                state.Error(line, $"{power.Name}'s \"{key}:\" was already given on line {earlier}. Keep one of the two lines.");
                return;
            }
            keys[key] = line;
            string value = body[(colon + 1)..].Trim();
            switch (key)
            {
                case "leader":
                    if (value.Length == 0) state.Error(line, $"Give {power.Name}'s leader a name after \"leader:\", or leave the line out.");
                    else power.Leader = value;
                    break;
                case "title":
                    power.Title = value;   // may be empty: ENN then names the leader alone
                    break;
                case "capital":
                    if (value.Length == 0) state.Error(line, $"Give the name of the city {power.Name}'s random start is given after \"capital:\", or leave the line out.");
                    else power.CapitalName = value;
                    break;
                case "colour":
                    int colour = Array.FindIndex(MapRenderer.ColourNames, c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase));
                    if (colour < 0)
                        state.Error(line, $"\"{Clip(value)}\" is not one of the game's colours. Choose one of: {string.Join(", ", MapRenderer.ColourNames)}.");
                    power.Colour = colour;
                    power.ColourLine = line;
                    break;
                case "ai":
                    if (Enum.TryParse(value, ignoreCase: true, out AIPlaystyle style) && Enum.IsDefined(style) && !int.TryParse(value, out _))
                        power.Style = style;
                    else
                        state.Error(line, $"\"{Clip(value)}\" is not a way the computer plays. Choose one of: {string.Join(", ", Enum.GetNames(typeof(AIPlaystyle)))}.");
                    break;
                case "start":
                    ReadStart(state, power, line, value);
                    break;
                case "stores":
                    ReadStores(state, power, line, value);
                    break;
                case "upgrades":
                    power.UpgradesLine = line;
                    foreach (string item in value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0))
                    {
                        string? upgrade = UpgradeKey(item);
                        if (upgrade == null)
                            state.Error(line, $"\"{Clip(item)}\" is not an upgrade. A power's upgrades are: {string.Join(", ", CivicUpgrades.EmpireKeys.Select(CivicUpgrades.Name))}.");
                        else if (CivicUpgrades.StructureKeys.Contains(upgrade) && CivicUpgrades.CanGrant(upgrade))
                            state.Error(line, $"{CivicUpgrades.Name(upgrade)} is bought for one city or base, not the whole empire. Put it on that city's line instead: "
                                            + $"\"city Avar 12,6 with {CivicUpgrades.Name(upgrade)}\".");
                        else if (!CivicUpgrades.CanGrant(upgrade))
                            state.Error(line, $"{CivicUpgrades.Name(upgrade)} is something done in play, not an upgrade a power keeps, so a scenario cannot start with it.");
                        else if (!power.Upgrades.Contains(upgrade))
                            power.Upgrades.Add(upgrade);
                    }
                    break;
            }
        }

        private static void ReadStart(State state, ScenarioPower power, int line, string value)
        {
            power.StartLine = line;
            string lower = value.ToLowerInvariant();
            if (lower == "fixed") return;
            var random = Regex.Match(NormaliseCoordinates(value), @"^random(?:\s+region\s+(\d+),(\d+)\s+(\d+),(\d+))?$", RegexOptions.IgnoreCase);
            if (!random.Success)
            {
                state.Error(line, $"\"start:\" is \"fixed\" (the cities and bases listed below), \"random\" (a standard start anywhere on land), or "
                                + $"\"random region x1,y1 x2,y2\" (a standard start inside that rectangle); \"{Clip(value)}\" is none of them.");
                return;
            }
            power.RandomStart = true;
            if (random.Groups[1].Success)
            {
                power.RegionFrom = new TilePosition(Number(random.Groups[1]), Number(random.Groups[2]));
                power.RegionTo = new TilePosition(Number(random.Groups[3]), Number(random.Groups[4]));
            }
        }

        private static void ReadStores(State state, ScenarioPower power, int line, string value)
        {
            string names = string.Join(", ", ResourceRegistry.Currencies.Select(r => ResourceRegistry.Get(r).DisplayName.ToLowerInvariant()));
            foreach (string item in value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                var match = Regex.Match(item, @"^(?:([A-Za-z]+)\s+(-?\d+)|(-?\d+)\s+([A-Za-z]+))$");
                if (!match.Success)
                {
                    state.Error(line, $"Write each store as a resource and an amount, separated by commas: \"stores: gold 40, steel 30, oil 15\". \"{Clip(item)}\" is not in that form.");
                    continue;
                }
                string name = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[4].Value;
                int amount = Whole(match.Groups[1].Success ? match.Groups[2].Value : match.Groups[3].Value);
                ResourceType? type = ResourceRegistry.Currencies.Cast<ResourceType?>()
                    .FirstOrDefault(r => string.Equals(ResourceRegistry.Get(r!.Value).DisplayName, name, StringComparison.OrdinalIgnoreCase));
                if (type == null) state.Error(line, $"\"{name}\" is not a resource. Stores may be: {names}.");
                else if (amount < 0) state.Error(line, $"A store cannot be less than nothing: {name} {amount}. Use 0 or more.");
                else if (amount > MaxStore) state.Error(line, $"A store may hold at most {MaxStore}; {name} {amount} is more than that.");
                else power.Stores[type.Value] = amount;
            }
        }

        private static void ReadNeutralLine(State state, ScenarioNeutral neutral, int line, string body)
        {
            if (FirstWord(body).ToLowerInvariant() != "city")
            {
                state.Error(line, $"A neutral country has only cities: \"city Madrid 18,60 garrison 3 army\". \"{Clip(body)}\" is not a city line. "
                                + "Neutral countries take no turns, so they have no leader, upgrades or units of their own outside their cities.");
                return;
            }
            ScenarioHolding? city = ReadHolding(state, line, body, "city", neutral: true);
            if (city != null) neutral.Cities.Add(city);
        }

        // "city Le Havre 30,40 capital with Industry, Fortify", "base Port Gale 20,9 shipyard", "mine steel 61,31 Ruhr",
        // "city Madrid 18,60 garrison 3 army". A name may have spaces: it is everything before the coordinates.
        private static ScenarioHolding? ReadHolding(State state, int line, string body, string kind, bool neutral)
        {
            string text = NormaliseCoordinates(body);
            string? upgrades = null, garrison = null;
            var with = Regex.Match(text, @"\swith\s(.*)$", RegexOptions.IgnoreCase);
            if (with.Success) { upgrades = with.Groups[1].Value; text = text[..with.Index]; }
            var held = Regex.Match(text, @"\sgarrison\s(.*)$", RegexOptions.IgnoreCase);
            if (held.Success) { garrison = held.Groups[1].Value; text = text[..held.Index]; }

            string[] words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            int at = Array.FindIndex(words, w => Regex.IsMatch(w, @"^-?\d+,-?\d+$"));
            string example = kind switch
            {
                "city" => neutral ? "city Madrid 18,60 garrison 3 army" : "city Avar 12,6 capital",
                "base" => "base Port Gale 20,9 shipyard",
                _ => "mine steel 15,4 Iron Hills"
            };
            if (at < 0)
            {
                state.Error(line, $"This {kind} has no square. Give it as x,y (counted from 0 at the top left), for example \"{example}\".");
                return null;
            }
            var holding = new ScenarioHolding { Line = line, At = ParseCoordinates(words[at]) };
            string before = string.Join(" ", words.Skip(1).Take(at - 1));
            string[] after = words.Skip(at + 1).ToArray();

            if (kind == "mine")
            {
                holding.Kind = HoldingKind.Mine;
                ResourceType? resource = MineableResource(before);
                if (resource == null)
                {
                    state.Error(line, $"A mine digs {MineableNames}: \"{example}\". \"{Clip(before)}\" is not one of them.");
                    return null;
                }
                holding.Resource = resource.Value;
                holding.Name = string.Join(" ", after);
                if (upgrades != null || garrison != null)
                    state.Error(line, "A mine takes no upgrades and no garrison: only its resource, its square and, if you like, a name.");
                return holding;
            }

            holding.Kind = kind == "city" ? HoldingKind.City : HoldingKind.Base;
            holding.Name = before;
            if (holding.Name.Length == 0)
            {
                state.Error(line, $"Give the {kind} a name before its square: \"{example}\".");
                return null;
            }
            foreach (string flag in after)
            {
                string word = flag.ToLowerInvariant();
                if (word == "capital" && kind == "city" && !neutral) holding.Capital = true;
                else if (word == "shipyard" && kind == "base") holding.Shipyard = true;
                else
                    state.Error(line, $"\"{flag}\" means nothing after a {kind}'s square. "
                                    + (neutral ? "A neutral city may be followed by \"garrison\" and its units."
                                       : kind == "city" ? "A city may be followed by \"capital\", and by \"with\" and its upgrades."
                                       : "A base may be followed by \"shipyard\", and by \"with\" and its upgrades."));
            }
            if (garrison != null)
            {
                if (!neutral)
                    state.Error(line, "\"garrison\" is for a neutral country's city. A power's units go on their own line: \"units at Avar: 3 army\".");
                else holding.Garrison = ReadUnitList(state, line, garrison) ?? new List<(Type, int)>();
                foreach (var (type, _) in holding.Garrison.Where(g => !typeof(LandUnit).IsAssignableFrom(g.Type)))
                    state.Error(line, $"A neutral city's garrison is land units only (an army, a tank, artillery and so on); a {UnitName(type)} cannot hold a city.");
            }
            if (upgrades != null)
            {
                if (neutral) state.Error(line, "A neutral country's city takes no upgrades.");
                foreach (string item in upgrades.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0))
                {
                    string? upgrade = UpgradeKey(item);
                    var granted = CivicUpgrades.StructureKeys.Where(CivicUpgrades.CanGrant).ToList();
                    if (upgrade == null)
                        state.Error(line, $"\"{Clip(item)}\" is not an upgrade. A city or base may have: {string.Join(", ", granted.Select(CivicUpgrades.Name))}.");
                    else if (CivicUpgrades.EmpireKeys.Contains(upgrade))
                        state.Error(line, $"{CivicUpgrades.Name(upgrade)} is for the whole empire, not one {kind}. Put it on the power's \"upgrades:\" line.");
                    else if (!CivicUpgrades.CanGrant(upgrade))
                        state.Error(line, $"{CivicUpgrades.Name(upgrade)} is something done in play, not an upgrade a {kind} keeps, so a scenario cannot start with it.");
                    else if (!holding.Upgrades.Contains(upgrade))
                        holding.Upgrades.Add(upgrade);
                }
            }
            return holding;
        }

        // "units at 60,34: 4 army, 2 tank", "units at Berlin: 6 army", "units in Wilhelmshaven: 2 submarine"
        private static ScenarioUnits? ReadUnits(State state, int line, string body)
        {
            int colon = body.IndexOf(':');
            var head = Regex.Match(colon < 0 ? body : body[..colon], @"^units\s+(at|in)\s+(.+)$", RegexOptions.IgnoreCase);
            if (colon < 0 || !head.Success)
            {
                state.Error(line, "Write units as \"units at x,y: 4 army, 2 tank\" (on the map), \"units at Avar: 3 army\" (on and around that city) "
                                + "or \"units in Port Gale: 2 destroyer\" (kept inside it), with a colon before the list.");
                return null;
            }
            var units = new ScenarioUnits { Line = line, Inside = head.Groups[1].Value.ToLowerInvariant() == "in" };
            string where = NormaliseCoordinates(head.Groups[2].Value.Trim());
            if (Regex.IsMatch(where, @"^-?\d+,-?\d+$"))
            {
                if (units.Inside)
                {
                    state.Error(line, $"\"units in\" names a city or base to keep them in, not a square. Use \"units at {where}: ...\" to put them on the map there.");
                    return null;
                }
                units.At = ParseCoordinates(where);
            }
            else units.Holding = where;
            List<(Type, int)>? list = ReadUnitList(state, line, body[(colon + 1)..]);
            if (list == null) return null;
            if (list.Count == 0)
            {
                state.Error(line, "There are no units after the colon. List them with how many of each: \"4 army, 2 tank\".");
                return null;
            }
            units.Units = list;
            return units;
        }

        // "6 army, 3 tank, 2 artillery"; a missing count is one ("army, 2 tank")
        private static List<(Type, int)>? ReadUnitList(State state, int line, string text)
        {
            var list = new List<(Type, int)>();
            bool ok = true;
            foreach (string item in text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0))
            {
                var match = Regex.Match(item, @"^(-?\d+)?\s*(.+)$");
                int count = match.Groups[1].Success ? Whole(match.Groups[1].Value) : 1;
                string name = match.Groups[2].Value.Trim();
                if (!UnitsByName.TryGetValue(Squash(name), out Type? type))
                {
                    state.Error(line, $"\"{Clip(name)}\" is not a unit. Units are: {UnitList}.");
                    ok = false;
                }
                else if (!PlaceableUnits.Contains(type))
                {
                    state.Error(line, $"{UnitName(type)} cannot be placed by a scenario: space pieces and missiles are launched in play. Units a scenario may place: {UnitList}.");
                    ok = false;
                }
                else if (count < 1 || count > 99)
                {
                    state.Error(line, $"{count} is not a number of units a line can place: give 1 to 99 of each.");
                    ok = false;
                }
                else list.Add((type, count));
            }
            return ok ? list : null;
        }

        private static void ReadResource(State state, int line, string rest)
        {
            string text = NormaliseCoordinates(rest);
            var match = Regex.Match(text, @"^(\S+)\s+(-?\d+,-?\d+)(?:\s+(.+))?$");
            if (!match.Success)
            {
                state.Error(line, $"Write a resource as its kind, its square and, if you like, a name: \"resource oil 18,12 Black Fen\".");
                return;
            }
            ResourceType? type = MineableResource(match.Groups[1].Value);
            if (type == null)
            {
                state.Error(line, $"\"{Clip(match.Groups[1].Value)}\" is not found in the ground. A resource is {MineableNames}.");
                return;
            }
            state.Scenario.Resources.Add(new ScenarioResource
            {
                Type = type.Value, At = ParseCoordinates(match.Groups[2].Value), Name = match.Groups[3].Success ? match.Groups[3].Value.Trim() : null, Line = line
            });
        }

        // "Germany -> Italy 85", "Germany <-> USSR 55 drift -1/4", "default 30", "default neutral 40"
        private static void ReadFeeling(State state, int line, string body)
        {
            var scenario = state.Scenario;
            var deflt = Regex.Match(body, @"^default(\s+neutral)?\s+(-?\d+)$", RegexOptions.IgnoreCase);
            if (deflt.Success)
            {
                int value = Whole(deflt.Groups[2].Value);
                if (!InRange(state, line, value)) return;
                if (deflt.Groups[1].Success) scenario.DefaultNeutralFeeling = value;
                else scenario.DefaultFeeling = value;
                return;
            }
            bool both = body.Contains("<->");
            int arrow = both ? body.IndexOf("<->", StringComparison.Ordinal) : body.IndexOf("->", StringComparison.Ordinal);
            var right = arrow < 0 ? Match.Empty
                : Regex.Match(body[(arrow + (both ? 3 : 2))..].Trim(), @"^(.+?)\s+(-?\d+)(?:\s+drift\s+([+-]?\d+)\s*/\s*(-?\d+))?$", RegexOptions.IgnoreCase);
            if (arrow < 0 || !right.Success)
            {
                state.Error(line, "Write a feeling as \"Avaria -> Borsk 25\" (Avaria's feeling towards Borsk), \"Avaria <-> Kestrel 60\" (both ways), "
                                + "either with \"drift -1/4\" after it to move it 1 every 4 rounds, or \"default 30\" for every pair not listed.");
                return;
            }
            var feeling = new ScenarioFeeling
            {
                From = body[..arrow].Trim(), To = right.Groups[1].Value.Trim(), BothWays = both,
                Value = Whole(right.Groups[2].Value), Line = line
            };
            if (!InRange(state, line, feeling.Value)) return;
            if (right.Groups[3].Success)
            {
                int amount = Whole(right.Groups[3].Value), every = Whole(right.Groups[4].Value);
                if (amount == 0 || every < 1 || Math.Abs(amount) > Relations.Highest)
                {
                    state.Error(line, $"\"drift {amount}/{every}\" does not move anything. Drift is an amount (not 0) and a number of rounds of 1 or more: "
                                    + "\"drift -1/4\" lowers it by 1 every 4 rounds.");
                    return;
                }
                feeling.Drift = new FeelingDrift(amount, every);
            }
            scenario.Feelings.Add(feeling);
        }

        private static bool InRange(State state, int line, int value)
        {
            if (value >= Relations.Lowest && value <= Relations.Highest) return true;
            state.Error(line, $"A feeling goes from {Relations.Lowest} to {Relations.Highest}; {value} is outside that. From {Relations.Friendly} up two powers are on the same side.");
            return false;
        }

        // ───────────────────────── the second pass ─────────────────────────

        private static void Resolve(State state)
        {
            Scenario scenario = state.Scenario;
            if (!state.TopKeys.ContainsKey("scenario"))
                state.Error(1, "The file has no \"scenario:\" line. Start it with the scenario's name: \"scenario: The Straits of Valor\".");

            bool mapReady = ResolveMap(state);
            ResolvePowers(state);
            ResolveFeelings(state);
            if (mapReady) CheckAgainstMap(state);
        }

        private static bool ResolveMap(State state)
        {
            Scenario scenario = state.Scenario;
            if (state.SizeBad) return false;
            if (state.MapLine == 0)
            {
                state.Error(1, "The file has no map. Add a \"map:\" line with the rows of the map below it, each indented, one character a square.");
                return false;
            }

            // The legend: pairs of a letter and the terrain it stands for
            var legend = new Dictionary<char, TerrainType>();
            string[] parts = (state.Legend ?? DefaultLegend).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            int legendLine = state.LegendLine > 0 ? state.LegendLine : state.MapLine;
            bool legendOk = parts.Length % 2 == 0 && parts.Length > 0;
            for (int i = 0; legendOk && i < parts.Length; i += 2)
            {
                if (parts[i].Length != 1 || parts[i][0] == '#')
                {
                    state.Error(legendLine, $"The legend pairs one character with a terrain, such as \"~ sea\" or \"^ mountains\"; \"{parts[i]}\" is not one character"
                                          + (parts[i] == "#" ? " that can be used (# starts a comment)." : "."));
                    legendOk = false;
                    break;
                }
                TerrainType? terrain = TerrainWord(parts[i + 1]);
                if (terrain == null)
                {
                    state.Error(legendLine, $"\"{parts[i + 1]}\" is not a terrain. The legend may use: sea, coast, land, plains, forest, hills, mountains.");
                    legendOk = false;
                    break;
                }
                legend[parts[i][0]] = terrain.Value;
            }
            if (!legendOk)
            {
                if (parts.Length % 2 != 0 || parts.Length == 0)
                    state.Error(legendLine, $"The legend is pairs of a character and a terrain, separated by spaces: \"legend: {DefaultLegend}\".");
                return false;
            }

            var rows = state.Rows;
            if (rows.Count == 0)
            {
                state.Error(state.MapLine, "The map has no rows. Put them on the lines below \"map:\", each indented, one character a square.");
                return false;
            }
            int width = state.SizeLine > 0 ? state.SizeWidth : rows[0].Row.Length;
            int height = state.SizeLine > 0 ? state.SizeHeight : rows.Count;
            bool ok = true;
            if (state.SizeLine == 0 && (width < MinSize || height < MinSize || width > MaxSize || height > MaxSize))
            {
                state.Error(state.MapLine, $"A map must be from {MinSize} to {MaxSize} squares each way; this one is {width} x {height}.");
                return false;
            }
            if (rows.Count != height)
            {
                state.Error(state.MapLine, $"The map has {rows.Count} rows, but {(state.SizeLine > 0 ? $"\"size:\" on line {state.SizeLine} says" : "it should have")} {height}. "
                                         + "Add or remove rows, or change the size.");
                ok = false;
            }
            var terrainMap = new TerrainType[width, Math.Max(height, rows.Count)];
            string known = string.Join(" ", legend.Keys);
            for (int y = 0; y < rows.Count; y++)
            {
                var (line, row) = rows[y];
                if (row.Length != width)
                {
                    state.Error(line, $"Map row {y} is {row.Length} squares wide, but {(state.SizeLine > 0 ? "\"size:\" says" : "the first row is")} {width}. "
                                    + $"Every row must have exactly {width} characters.");
                    ok = false;
                    continue;
                }
                for (int x = 0; x < width; x++)
                {
                    if (legend.TryGetValue(row[x], out TerrainType terrain)) terrainMap[x, y] = terrain;
                    else
                    {
                        state.Error(line, $"'{row[x]}' at column {x} of map row {y} is not in the legend. Use one of {known}, or add it to the \"legend:\" line.");
                        ok = false;
                        break;   // one per row: a row typed in the wrong letters would otherwise give a hundred errors
                    }
                }
            }
            if (!ok) return false;
            scenario.Width = width;
            scenario.Height = height;
            scenario.Terrain = terrainMap;
            return true;
        }

        private static void ResolvePowers(State state)
        {
            Scenario scenario = state.Scenario;
            if (scenario.Powers.Count < 2)
                state.Error(scenario.Powers.FirstOrDefault()?.Line ?? 1, $"A scenario needs at least 2 powers to play; this file has {scenario.Powers.Count}. "
                                                                       + "Add another \"power\" block.");
            if (scenario.Powers.Count > MaxPowers)
                state.Error(scenario.Powers[MaxPowers].Line, $"A scenario may have at most {MaxPowers} powers, one for each colour; this file has {scenario.Powers.Count}. "
                                                           + "Make some of them neutral countries, or leave them out.");

            var names = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, line) in scenario.Powers.Select(p => (p.Name, p.Line)).Concat(scenario.Neutrals.Select(n => (n.Name, n.Line))))
            {
                if (names.TryGetValue(name, out int earlier))
                    state.Error(line, $"\"{name}\" is already the name of a power or neutral country, on line {earlier}. Give each its own name.");
                else names[name] = line;
            }

            var colours = new Dictionary<int, ScenarioPower>();
            foreach (ScenarioPower power in scenario.Powers.Where(p => p.Colour >= 0))
            {
                if (colours.TryGetValue(power.Colour, out ScenarioPower? other))
                    state.Error(power.ColourLine, $"{power.Name} and {other.Name} are both {MapRenderer.ColourNames[power.Colour]}. Give each power its own colour, or leave the line out "
                                                + "and one that is free is chosen.");
                else colours[power.Colour] = power;
            }

            foreach (ScenarioPower power in scenario.Powers)
            {
                var cities = power.Holdings.Where(h => h.Kind != HoldingKind.Mine).ToList();
                if (power.RandomStart)
                {
                    foreach (ScenarioHolding holding in power.Holdings)
                        state.Error(holding.Line, $"{power.Name} starts at random (line {power.StartLine}), so it cannot also have a {holding.Kind.ToString().ToLowerInvariant()} on a fixed square. "
                                                + "Remove this line, or change \"start:\" to \"fixed\".");
                    foreach (ScenarioUnits units in power.Units.Where(u => !u.Inside))
                        state.Error(units.Line, $"{power.Name} starts at random, so its units cannot be placed at a square or a holding. Its standard start already has 2 armies and a tank; "
                                              + $"more can be kept in its city with \"units in {power.RandomCapital}: ...\".");
                }
                else
                {
                    if (cities.Count == 0)
                        state.Error(power.Line, $"{power.Name} has no city or base. Every power starts with at least one: add a \"city\" line under it, or \"start: random\" for a standard start.");
                    if (power.CapitalName != null)
                        state.Error(state.PowerKeys[power]["capital"], $"\"capital:\" names the city of a random start; {power.Name} starts fixed. Mark one of its cities as its capital instead: \"city Avar 12,6 capital\".");
                    foreach (ScenarioHolding extra in cities.Where(h => h.Capital).Skip(1))
                        state.Error(extra.Line, $"{power.Name} already has a capital. A power has one; remove \"capital\" from this line or the other.");
                }

                var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (ScenarioHolding holding in cities)
                {
                    if (seen.TryGetValue(holding.Name, out int earlier))
                        state.Error(holding.Line, $"{power.Name} already has a holding called {holding.Name}, on line {earlier}. Give each city and base its own name, so a units line can name it.");
                    else seen[holding.Name] = holding.Line;
                }

                // Upgrades in the order they must be bought, each with what it needs
                foreach (string key in power.Upgrades)
                    if (CivicUpgrades.NeedsFirst(key) is string needed && !power.Upgrades.Contains(needed))
                        state.Error(power.UpgradesLine, $"{CivicUpgrades.Name(key)} needs {CivicUpgrades.Name(needed)} first. Add {CivicUpgrades.Name(needed)} to {power.Name}'s upgrades.");
                foreach (ScenarioHolding holding in cities)
                    foreach (string key in holding.Upgrades)
                        if (CivicUpgrades.NeedsFirst(key) is string needed && !power.Upgrades.Contains(needed))
                            state.Error(holding.Line, $"{CivicUpgrades.Name(key)} needs {CivicUpgrades.Name(needed)} first. Add {CivicUpgrades.Name(needed)} to {power.Name}'s \"upgrades:\" line.");

                ResolveUnits(state, power);
            }
        }

        // Where each units line goes, and whether what it keeps inside a holding fits
        private static void ResolveUnits(State state, ScenarioPower power)
        {
            var kept = new Dictionary<string, (int Barracks, int Airport, int Shipyard)>(StringComparer.OrdinalIgnoreCase);
            foreach (ScenarioUnits units in power.Units)
            {
                if (units.Holding == null) continue;
                ScenarioHolding? holding = power.Holdings.FirstOrDefault(h => h.Kind != HoldingKind.Mine && string.Equals(h.Name, units.Holding, StringComparison.OrdinalIgnoreCase));
                bool randomCapital = power.RandomStart && string.Equals(units.Holding, power.RandomCapital, StringComparison.OrdinalIgnoreCase);
                if (holding == null && !randomCapital)
                {
                    var owner = state.Scenario.Powers.FirstOrDefault(p => p != power && p.Holdings.Any(h => string.Equals(h.Name, units.Holding, StringComparison.OrdinalIgnoreCase)));
                    string ownCities = string.Join(", ", power.RandomStart ? new[] { power.RandomCapital } : power.Holdings.Where(h => h.Kind != HoldingKind.Mine).Select(h => h.Name));
                    state.Error(units.Line, owner != null
                        ? $"{units.Holding} belongs to {owner.Name}. A power's units start at its own cities and bases ({ownCities}), or at a square given as x,y."
                        : $"{power.Name} has no city or base called \"{units.Holding}\". Its holdings are: {(ownCities.Length > 0 ? ownCities : "none")}. Or give a square as x,y.");
                    continue;
                }
                bool isBase = holding?.Kind == HoldingKind.Base, shipyard = holding?.Shipyard == true;
                string name = holding?.Name ?? power.RandomCapital;
                if (!units.Inside)
                {
                    foreach (var (type, _) in units.Units.Where(u => typeof(SeaUnit).IsAssignableFrom(u.Type)))
                        state.Error(units.Line, $"{Article(UnitName(type))} cannot stand on {name}'s square, which is land. Put ships on a sea square with \"units at x,y\""
                                              + (shipyard ? $", or in its shipyard with \"units in {name}\"." : "."));
                    continue;
                }
                kept.TryGetValue(name, out var room);
                foreach (var (type, count) in units.Units)
                {
                    if (typeof(AirUnit).IsAssignableFrom(type)) room.Airport += count;
                    else if (typeof(SeaUnit).IsAssignableFrom(type))
                    {
                        if (!isBase || !shipyard)
                            state.Error(units.Line, $"Ships are kept only in a base with a shipyard, and {name} is {(isBase ? "a base without one: add \"shipyard\" to its line" : "a city")}. "
                                                  + "Or put them on a sea square with \"units at x,y\".");
                        room.Shipyard += count;
                    }
                    else if (!(type == typeof(Tank) || type == typeof(Artillery) || type == typeof(AntiAircraft))) room.Barracks += count;
                }
                int barracks = isBase ? Base.MAX_BARRACKS_CAPACITY : City.MAX_BARRACKS_CAPACITY, airport = isBase ? Base.MAX_AIRPORT_CAPACITY : City.MAX_AIRPORT_CAPACITY;
                if (room.Barracks > barracks)
                    state.Error(units.Line, $"{name}'s barracks hold {barracks} foot units (armies, sappers, spies, miners); the lines so far put {room.Barracks} in. "
                                          + "Put the rest on the map with \"units at\".");
                if (room.Airport > airport)
                    state.Error(units.Line, $"{name}'s airport holds {airport} aircraft; the lines so far put {room.Airport} in. Keep the rest at another city or base.");
                if (room.Shipyard > Base.MAX_SHIPYARD_CAPACITY && isBase && shipyard)
                    state.Error(units.Line, $"{name}'s shipyard holds {Base.MAX_SHIPYARD_CAPACITY} ships; the lines so far put {room.Shipyard} in. Put the rest on a sea square with \"units at x,y\".");
                kept[name] = room;
            }
            foreach (ScenarioUnits units in power.Units.Where(u => !u.Inside))
                foreach (var (type, _) in units.Units.Where(u => typeof(AirUnit).IsAssignableFrom(u.Type)))
                    state.Error(units.Line, $"Aircraft start in an airport, where they refuel: put the {UnitName(type)} in a city or base with \"units in <name>: ...\".");
        }

        private static void ResolveFeelings(State state)
        {
            Scenario scenario = state.Scenario;
            string Known() => string.Join(", ", scenario.Powers.Select(p => p.Name).Concat(scenario.Neutrals.Select(n => n.Name)));
            bool Exists(string name) => scenario.Power(name) != null || scenario.IsNeutral(name);
            var pairs = new Dictionary<(string, string), int>();
            foreach (ScenarioFeeling feeling in scenario.Feelings)
            {
                bool ok = true;
                foreach (string name in new[] { feeling.From, feeling.To }.Distinct(StringComparer.OrdinalIgnoreCase))
                    if (!Exists(name))
                    {
                        state.Error(feeling.Line, $"\"{name}\" is not a power or neutral country in this file. They are: {Known()}.");
                        ok = false;
                    }
                if (!ok) continue;
                if (string.Equals(feeling.From, feeling.To, StringComparison.OrdinalIgnoreCase))
                {
                    state.Error(feeling.Line, $"A power's feeling towards itself is always {Relations.Highest}; name two different powers.");
                    continue;
                }
                var directions = new List<(string From, string To)> { (feeling.From, feeling.To) };
                if (feeling.BothWays) directions.Add((feeling.To, feeling.From));
                foreach (var (from, to) in directions)
                {
                    var pair = (from.ToLowerInvariant(), to.ToLowerInvariant());
                    if (pairs.TryGetValue(pair, out int earlier))
                        state.Error(feeling.Line, $"The feeling from {from} towards {to} was already set on line {earlier}. Keep one of the two.");
                    else pairs[pair] = feeling.Line;
                }
            }
        }

        // Holdings, resources and units against the terrain
        private static void CheckAgainstMap(State state)
        {
            Scenario scenario = state.Scenario;
            var map = new Map(scenario.Width, scenario.Height);
            for (int x = 0; x < scenario.Width; x++)
                for (int y = 0; y < scenario.Height; y++)
                    map.GetTile(new TilePosition(x, y)).Terrain = scenario.Terrain[x, y];
            StartPlacement.MarkCoastalWater(map);

            bool OnMap(TilePosition p) => map.IsValidPosition(p);
            bool Land(TilePosition p) => OnMap(p) && map.GetTile(p).Terrain is not (TerrainType.Ocean or TerrainType.CoastalWater);
            string Where(TilePosition p) => $"{p.X},{p.Y}";
            string Off(TilePosition p) => $"{Where(p)} is off the map, which is {scenario.Width} x {scenario.Height}: x runs from 0 to {scenario.Width - 1} and y from 0 to {scenario.Height - 1}.";

            var occupied = new Dictionary<TilePosition, (string What, int Line)>();
            var holdings = scenario.Powers.SelectMany(p => p.Holdings.Select(h => (Owner: p.Name, Holding: h)))
                .Concat(scenario.Neutrals.SelectMany(n => n.Cities.Select(h => (Owner: n.Name, Holding: h))));
            foreach (var (owner, holding) in holdings)
            {
                string what = holding.Kind == HoldingKind.Mine ? $"{owner}'s {ResourceRegistry.Get(holding.Resource).DisplayName.ToLowerInvariant()} mine" : $"{owner}'s {holding.Name}";
                if (!OnMap(holding.At)) { state.Error(holding.Line, Off(holding.At)); continue; }
                if (!Land(holding.At))
                {
                    state.Error(holding.Line, $"{what} is at {Where(holding.At)}, which is sea. Cities, bases and mines go on land: move it, or change that square of the map.");
                    continue;
                }
                if (occupied.TryGetValue(holding.At, out var there))
                    state.Error(holding.Line, $"{what} is on the same square, {Where(holding.At)}, as {there.What} (line {there.Line}). One holding to a square.");
                else occupied[holding.At] = (what, holding.Line);
                if (holding.Shipyard && !Neighbours(holding.At).Any(n => OnMap(n) && !Land(n)))
                    state.Error(holding.Line, $"{what} has a shipyard, but {Where(holding.At)} does not touch the sea. Put the base on the coast, or leave out \"shipyard\".");
            }

            var deposits = new Dictionary<TilePosition, ScenarioResource>();
            foreach (ScenarioResource resource in scenario.Resources)
            {
                if (!OnMap(resource.At)) { state.Error(resource.Line, Off(resource.At)); continue; }
                if (!Land(resource.At)) state.Error(resource.Line, $"{Where(resource.At)} is sea; resources are found on land.");
                if (deposits.TryGetValue(resource.At, out ScenarioResource? earlier))
                    state.Error(resource.Line, $"There is already a resource at {Where(resource.At)}, on line {earlier.Line}. One to a square.");
                else deposits[resource.At] = resource;
            }
            foreach (ScenarioHolding mine in scenario.Powers.SelectMany(p => p.Holdings).Where(h => h.Kind == HoldingKind.Mine))
                if (deposits.TryGetValue(mine.At, out ScenarioResource? deposit) && deposit.Type != mine.Resource)
                    state.Error(mine.Line, $"This {ResourceRegistry.Get(mine.Resource).DisplayName.ToLowerInvariant()} mine is on the {ResourceRegistry.Get(deposit.Type).DisplayName.ToLowerInvariant()} "
                                         + $"of line {deposit.Line}. A mine digs what is there: make them the same.");

            foreach (ScenarioPower power in scenario.Powers)
            {
                foreach (ScenarioUnits units in power.Units.Where(u => !u.Inside && u.At != null))
                {
                    TilePosition at = units.At!.Value;
                    if (!OnMap(at)) { state.Error(units.Line, Off(at)); continue; }
                    if (occupied.TryGetValue(at, out var there) && !there.What.StartsWith(power.Name + "'s", StringComparison.Ordinal))
                    {
                        state.Error(units.Line, $"{Where(at)} is {there.What} (line {there.Line}). Units start on their own power's squares or open ground.");
                        continue;
                    }
                    Tile tile = map.GetTile(at);
                    bool ownHolding = occupied.ContainsKey(at);
                    foreach (var (type, _) in units.Units.Where(u => !typeof(AirUnit).IsAssignableFrom(u.Type)))
                    {
                        var unit = (Unit)Activator.CreateInstance(type)!;
                        bool stands = ownHolding ? unit is LandUnit : tile.CanUnitEnter(unit);
                        if (!stands)
                            state.Error(units.Line, $"{Article(UnitName(type))} cannot stand at {Where(at)}, which is {TerrainName(tile.Terrain)}"
                                                  + (unit is SeaUnit ? ". Ships go on sea squares." : unit is LandUnit && !(tile.Terrain is TerrainType.Ocean or TerrainType.CoastalWater)
                                                         ? ": vehicles cannot cross mountains except by road. Move it to other ground." : ". Land units go on land."));
                    }
                }
                if (power.RandomStart)
                {
                    if (power.RegionFrom is TilePosition a && power.RegionTo is TilePosition b && (!OnMap(a) || !OnMap(b)))
                    {
                        state.Error(power.StartLine, $"{power.Name}'s region runs off the map, which is {scenario.Width} x {scenario.Height}: x runs from 0 to {scenario.Width - 1} and y from 0 to {scenario.Height - 1}.");
                        continue;
                    }
                    bool any = false;
                    for (int x = 0; x < scenario.Width && !any; x++)
                        for (int y = 0; y < scenario.Height && !any; y++)
                        {
                            var p = new TilePosition(x, y);
                            any = Land(p) && power.InRegion(p) && !occupied.ContainsKey(p);
                        }
                    if (!any)
                        state.Error(power.StartLine, $"{power.Name} starts at random, but there is no free land {(power.RegionFrom != null ? "in its region" : "on the map")} for its city. "
                                                   + "Make the region larger, or move it over land.");
                }
            }
        }

        // ───────────────────────── small helpers ─────────────────────────

        private static IEnumerable<TilePosition> Neighbours(TilePosition p)
        {
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) yield return new TilePosition(p.X + dx, p.Y + dy);
        }

        private static string FirstWord(string text)
        {
            int end = 0;
            while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] != ':') end++;
            return text[..end];
        }

        // "62, 30" and "62 ,30" read as "62,30", so a coordinate is always one word
        private static string NormaliseCoordinates(string text) => Regex.Replace(text, @"(-?\d+)\s*,\s*(-?\d+)", "$1,$2");

        private static TilePosition ParseCoordinates(string word)
        {
            string[] parts = word.Split(',');
            return new TilePosition(Whole(parts[0]), Whole(parts[1]));
        }

        private static int Number(Group group) => Whole(group.Value);

        /// <summary>
        /// A whole number as written, held within plus or minus int.MaxValue: a typo of too many digits
        /// ("city Avar 99999999999,6") must reach the range check that names its line, not throw from int.Parse and stop
        /// the file, or the start form that reopens it, from loading. Not int.MinValue, which Math.Abs cannot take.
        /// </summary>
        private static int Whole(string digits)
        {
            string text = digits.Trim();
            bool negative = text.StartsWith('-');
            if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value))
                return negative ? -int.MaxValue : int.MaxValue;   // longer than a long: as far out as an int goes
            return (int)Math.Clamp(value, -int.MaxValue, int.MaxValue);
        }

        // "A Tank", "An Army"
        private static string Article(string name) => ("AEIOU".Contains(char.ToUpperInvariant(name[0])) ? "An " : "A ") + name;

        private static string Clip(string text) => text.Length <= 40 ? text : text[..37] + "...";

        private static string MineableNames => string.Join(", ", ResourceRegistry.Mineable.Select(r => ResourceRegistry.Get(r).DisplayName.ToLowerInvariant()));

        private static ResourceType? MineableResource(string name) =>
            ResourceRegistry.Mineable.Cast<ResourceType?>().FirstOrDefault(r => string.Equals(ResourceRegistry.Get(r!.Value).DisplayName, name.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>An upgrade's key from the name the game shows ("Military I") or the key itself, either case.</summary>
        private static string? UpgradeKey(string name) =>
            CivicUpgrades.AllKeys.FirstOrDefault(k => string.Equals(CivicUpgrades.Name(k), name, StringComparison.OrdinalIgnoreCase)
                                                      || string.Equals(k, name, StringComparison.OrdinalIgnoreCase));

        private static TerrainType? TerrainWord(string word) => word.ToLowerInvariant() switch
        {
            "sea" or "ocean" or "water" => TerrainType.Ocean,
            "coast" or "coastal" => TerrainType.CoastalWater,
            "land" or "grass" or "grassland" => TerrainType.Land,
            "plains" or "plain" => TerrainType.Plains,
            "forest" or "forests" or "wood" or "woods" => TerrainType.Forest,
            "hills" or "hill" => TerrainType.Hills,
            "mountains" or "mountain" => TerrainType.Mountain,
            _ => null
        };

        private static string TerrainName(TerrainType terrain) => terrain switch
        {
            TerrainType.Ocean => "sea",
            TerrainType.CoastalWater => "coastal water",
            TerrainType.Mountain => "mountains",
            _ => terrain.ToString().ToLowerInvariant()
        };
    }
}
