using static EmpireGame.MainWindow;

public class Game
{
    public Map Map { get; set; }
    public List<Player> Players { get; set; }
    public int CurrentPlayerIndex { get; set; }
    public int TurnNumber { get; set; }

    private int nextUnitId = 1;
    private int nextStructureId = 1;
    public Queue<AutomaticOrder> AutomaticOrdersQueue { get; set; }
    public Queue<string> ProductionMessages { get; set; }

    // ===================== Enterprise News Network =====================

    /// <summary>
    /// What has happened that might make the news ticker. The engine only records it;
    /// Services/NewsDesk decides what the human may know and writes the headline.
    /// </summary>
    /// A field, not a property, on purpose: it is passing news, not game state, and is
    /// not saved. A game loaded mid-turn simply has nothing waiting to be read.
    public readonly Queue<NewsEvent> News = new Queue<NewsEvent>();

    /// <summary>
    /// Every promotion since the window (or the playthrough) last looked: the unit, the rank it reached, and the
    /// battle report of the fight that earned it. The window asks the player to name each of their own
    /// (MainWindow.NamePromotedUnits) and writes the name into that report before ENN reads it. A computer power's
    /// unit is already named when it is listed. Recorded in CalculateCombat, the only caller of AwardExperience.
    /// A field like News: passing work for the window, not game state, and not saved (as a property holding units
    /// the save's reflection pass would try to write it).
    /// </summary>
    public readonly List<UnitPromotion> Promotions = new List<UnitPromotion>();

    // ===================== Market =====================

    /// <summary>
    /// What the market itself holds of each traded resource: what players have sold to it
    /// and nobody has bought back. It counts toward how plentiful a resource is (and so
    /// its price), and it is all there is to buy. See Services/Market.cs.
    /// </summary>
    public Dictionary<ResourceType, int> MarketPool { get; } = new Dictionary<ResourceType, int>
    {
        [ResourceType.Steel] = Market.OpeningStock, [ResourceType.Oil] = Market.OpeningStock, [ResourceType.Uranium] = 2
    };

    public int MarketStock(ResourceType resource) => MarketPool.TryGetValue(resource, out int held) ? held : 0;

    /// <summary>
    /// The turn the ticker last had anything on it, real news or fluff. NewsDesk runs an
    /// item of fluff once NewsDesk.QuietGap turns have passed since.
    /// </summary>
    public int LastNewsTurn { get; set; }

    public void Report(NewsEvent item)
    {
        item.Turn = TurnNumber;
        // The player's Roads and Highways are told the moment they are bought (CivicUpgrades.Purchase); noted here
        // so GatherNews does not tell them again as a technology gained
        if (item.Kind == NewsKind.RoadsOpened) newsTechnology?.Add((item.SubjectId, "Roads"));
        if (item.Kind == NewsKind.HighwaysOpened) newsTechnology?.Add((item.SubjectId, "Highways"));
        News.Enqueue(item);
        while (News.Count > 400) News.Dequeue();   // nobody reading (a test, an AI-only stretch): do not grow without end
    }

    // How things stood when the news was last gathered. Not saved: after a load the
    // first gathering only takes stock.
    private Dictionary<int, (int Owner, string Name)> newsHoldings;
    private readonly Dictionary<int, bool> newsSieges = new Dictionary<int, bool>();
    private readonly HashSet<int> newsEliminated = new HashSet<int>();
    private bool newsDeficit;
    private Dictionary<ResourceType, double> newsPrices;
    private int newsPricesTurn;
    private HashSet<(int Player, string Technology)>? newsTechnology;

    /// <summary>ENN runs a war report once this many turns have passed since the last.</summary>
    public const int WarReportGap = 10;
    /// <summary>ENN reports a power's battle losses, and its kills, each time the count reaches a multiple of this.</summary>
    public const int MilestoneStep = 50;

    /// <summary>The turn of ENN's last war report, 0 before the first. Saved, so a load does not bring one early.</summary>
    public int LastWarReportTurn { get; set; }

    /// <summary>What the last war report counted, "player:cities:bases" joined by ';', for the next one to say what
    /// has changed. A string so it is saved by reflection with the rest of the game's plain values.</summary>
    public string WarReportStandings { get; set; } = "";

    // The technologies ENN tells of when a power first has them (NewsKind.TechnologyGained)
    private static readonly (string Name, Func<Player, bool> Has)[] NewsTechnologies =
    {
        ("High Technology", p => p.HasHighTechnology), ("High Technology 2", p => p.HasHighTechnology2),
        ("Roads", p => p.HasRoads), ("Highways", p => p.HasHighways)
    };

    // What each power's cities and bases delivered this round, for ENN's quiet-turn report. Cleared at the start of
    // each round's mechanics; not saved, like the other turn-resolution records.
    private readonly Dictionary<int, List<string>> deliveredThisRound = new Dictionary<int, List<string>>();

    /// <summary>The units a player's cities and bases delivered in the last round's production, by name.</summary>
    public List<string> DeliveredThisRound(int playerId) =>
        deliveredThisRound.TryGetValue(playerId, out List<string>? units) ? units : new List<string>();

    private void NoteDelivery(Unit unit, Player player)
    {
        if (!deliveredThisRound.TryGetValue(player.PlayerId, out List<string>? units)) deliveredThisRound[player.PlayerId] = units = new List<string>();
        units.Add(unit.GetName());
    }

    // The players who can see a square now: what happens there is news to them (NewsEvent.SeenBy)
    private List<int> SeenFrom(TilePosition at) =>
        Players.Where(p => p.FogOfWar.TryGetValue(at, out var seen) && seen == VisibilityLevel.Visible).Select(p => p.PlayerId).ToList();

    /// <summary>Market Watch runs when a price has moved by this share since it last ran, and no more often than MarketWatchGap turns.</summary>
    public const double MarketWatchMove = 0.2;
    public const int MarketWatchGap = 5;

    /// <summary>
    /// Adds the news that is a change of state, not a single act: a city or base that
    /// has changed hands or gone, a power eliminated, a siege on the human's structure
    /// begun or lifted, the human's upkeep failing or recovering. Structures are captured
    /// in half a dozen places in the window and the AI; comparing with last time finds
    /// every one of them without a line in any. Also: a technology first held, two powers'
    /// forces meeting for the first time, the war report every WarReportGap turns, and
    /// from the battles reported since last time, capital ships sunk and every
    /// MilestoneStep units lost or destroyed. Called several times a round by the window;
    /// each of these is told once.
    /// </summary>
    public void GatherNews(int humanId)
    {
        TallyBattles();
        FindFirstContacts();
        GatherTechnology();
        if (TurnNumber - LastWarReportTurn >= WarReportGap) ReportWar(humanId);

        var holdings = Players.SelectMany(p => p.Structures.Where(s => s is City || s is Base))
                              .GroupBy(s => s.StructureId).ToDictionary(g => g.Key, g => (g.First().OwnerId, g.First().GetName()));
        Player human = Players.FirstOrDefault(p => p.PlayerId == humanId);
        var sieges = (human?.Structures ?? new List<Structure>()).Where(s => s is City || s is Base)
                         .ToDictionary(s => s.StructureId, s => s.IsUnderFullSiege);

        if (newsHoldings != null)
        {
            foreach (var was in newsHoldings)
            {
                if (!holdings.TryGetValue(was.Key, out var now))
                    Report(new NewsEvent { Kind = NewsKind.StructureDestroyed, SubjectId = was.Value.Owner, Place = was.Value.Name });
                else if (now.Item1 != was.Value.Owner)
                    Report(new NewsEvent { Kind = NewsKind.StructureCaptured, ActorId = now.Item1, SubjectId = was.Value.Owner, Place = was.Value.Name });
            }

            foreach (var now in sieges)
            {
                bool before = newsSieges.TryGetValue(now.Key, out bool besieged) && besieged;
                if (now.Value != before && holdings.TryGetValue(now.Key, out var held))
                    Report(new NewsEvent { Kind = now.Value ? NewsKind.SiegeDeclared : NewsKind.SiegeLifted, SubjectId = humanId, Place = held.Item2 });
            }

            foreach (Player player in Players.Where(p => p.HasBeenEliminated && p.PlayerId != humanId && !newsEliminated.Contains(p.PlayerId)))
                Report(new NewsEvent { Kind = NewsKind.PlayerEliminated, SubjectId = player.PlayerId });

            if (human != null && human.InDeficit != newsDeficit)
                Report(new NewsEvent { Kind = human.InDeficit ? NewsKind.Deficit : NewsKind.Recovered, SubjectId = humanId });
        }

        // Market Watch: when prices have moved
        var prices = Market.Traded.ToDictionary(r => r, r => Market.SellPrice(this, r));
        if (newsPrices == null)
        {
            newsPrices = prices;
            newsPricesTurn = TurnNumber;
        }
        else if (TurnNumber - newsPricesTurn >= MarketWatchGap
                 && prices.Any(p => Math.Abs(p.Value - newsPrices[p.Key]) >= newsPrices[p.Key] * MarketWatchMove))
        {
            Report(new NewsEvent
            {
                Kind = NewsKind.MarketWatch,
                Prices = Market.Traded.Select(r => (r, prices[r], newsPrices[r])).ToList()
            });
            newsPrices = prices;
            newsPricesTurn = TurnNumber;
        }

        newsHoldings = holdings.ToDictionary(h => h.Key, h => (h.Value.Item1, h.Value.Item2));
        newsSieges.Clear();
        foreach (var now in sieges) newsSieges[now.Key] = now.Value;
        foreach (Player player in Players.Where(p => p.HasBeenEliminated)) newsEliminated.Add(player.PlayerId);
        newsDeficit = human?.InDeficit ?? false;
    }

    private static bool IsCapitalShip(string? unitType) => unitType == nameof(Carrier) || unitType == nameof(Battleship);

    // Counts the battles reported since last time toward each side's losses and kills, and reports a capital ship
    // sunk and each MilestoneStep reached. At gathering, not in CalculateCombat: the window may still break a fight
    // off after it is resolved (Retracted), and a fight that did not happen must not count.
    private void TallyBattles()
    {
        foreach (NewsEvent fight in News.Where(n => n.Kind == NewsKind.Battle && !n.Tallied && !n.Retracted).ToList())
        {
            fight.Tallied = true;
            if (fight.ActorId >= 0)
            {
                Count(fight.SubjectId, fight.ActorId);
                if (IsCapitalShip(fight.SubjectUnit))
                    Report(new NewsEvent { Kind = NewsKind.CapitalShipLost, ActorId = fight.ActorId, SubjectId = fight.SubjectId, ActorUnit = fight.ActorUnit, SubjectUnit = fight.SubjectUnit,
                                           ActorDesignation = fight.ActorDesignation, SubjectDesignation = fight.SubjectDesignation });
            }
            else
            {
                // Both units lost: the attacker (Subject, its unit SubjectUnit) and the defender (Other, ActorUnit)
                Count(fight.SubjectId, fight.OtherId);
                Count(fight.OtherId, fight.SubjectId);
                if (fight.OtherId >= 0 && IsCapitalShip(fight.SubjectUnit))
                    Report(new NewsEvent { Kind = NewsKind.CapitalShipLost, ActorId = fight.OtherId, SubjectId = fight.SubjectId, ActorUnit = fight.ActorUnit, SubjectUnit = fight.SubjectUnit,
                                           ActorDesignation = fight.ActorDesignation, SubjectDesignation = fight.SubjectDesignation });
                if (fight.OtherId >= 0 && IsCapitalShip(fight.ActorUnit))
                    Report(new NewsEvent { Kind = NewsKind.CapitalShipLost, ActorId = fight.SubjectId, SubjectId = fight.OtherId, ActorUnit = fight.SubjectUnit, SubjectUnit = fight.ActorUnit,
                                           ActorDesignation = fight.SubjectDesignation, SubjectDesignation = fight.ActorDesignation });
            }
        }

        void Count(int loserId, int killerId)
        {
            if (Players.FirstOrDefault(p => p.PlayerId == loserId) is Player loser)
            {
                loser.BattleLosses++;
                if (loser.BattleLosses % MilestoneStep == 0)
                    Report(new NewsEvent { Kind = NewsKind.LossesMilestone, SubjectId = loserId, Casualties = loser.BattleLosses });
            }
            if (Players.FirstOrDefault(p => p.PlayerId == killerId) is Player killer)
            {
                killer.BattleKills++;
                if (killer.BattleKills % MilestoneStep == 0)
                    Report(new NewsEvent { Kind = NewsKind.KillsMilestone, SubjectId = killerId, Casualties = killer.BattleKills });
            }
        }
    }

    // Two powers' forces within a square of each other for the first time: a unit beside a unit, city or base of
    // another power. Satellites are overhead and meet nobody; a spy and a submerged submarine are there to be unseen.
    // Who has met whom is saved on the players (Player.ContactedPowers), so this needs no stock-taking after a load.
    private void FindFirstContacts()
    {
        var present = new Dictionary<TilePosition, List<int>>();
        void Mark(TilePosition at, int owner)
        {
            if (!present.TryGetValue(at, out List<int>? owners)) present[at] = owners = new List<int>();
            if (!owners.Contains(owner)) owners.Add(owner);
        }
        // Not a neutral's: it never goes out to meet anyone, and a scenario has a dozen and a half of them, each of which
        // would make a story the first time anyone walked past. A war on one is still told to everyone (Relations.Tell).
        foreach (Player player in Players.Where(p => !p.HasBeenEliminated && !p.IsNeutral))
        {
            foreach (Unit unit in player.Units)
                if (unit.Position.X >= 0 && unit.Life > 0 && !(unit is Satellite) && !(unit is Spy) && !(unit is Submarine { IsSubmerged: true }))
                    Mark(unit.Position, player.PlayerId);
            foreach (Structure s in player.Structures)
                if (s is City || s is Base) Mark(s.Position, player.PlayerId);
        }

        foreach (var (at, owners) in present.ToList())
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (!present.TryGetValue(new TilePosition(at.X + dx, at.Y + dy), out List<int>? near)) continue;
                    foreach (int a in owners)
                        foreach (int b in near)
                        {
                            if (a == b || Players.FirstOrDefault(p => p.PlayerId == a) is not Player first
                                || Players.FirstOrDefault(p => p.PlayerId == b) is not Player second || first.HasContacted(b)) continue;
                            first.RecordContact(b);
                            second.RecordContact(a);
                            Report(new NewsEvent { Kind = NewsKind.FirstContact, ActorId = a, SubjectId = b, Place = NearestPlace(at)!, SeenBy = SeenFrom(at) });   // null: open country
                        }
                }
    }

    // A power holding one of NewsTechnologies for the first time. The first look only takes stock (not saved: after a
    // load nothing is new); the player's own Roads and Highways were told at purchase (Report).
    private void GatherTechnology()
    {
        bool takingStock = newsTechnology == null;
        newsTechnology ??= new HashSet<(int, string)>();
        foreach (Player player in Players.Where(p => !p.HasBeenEliminated))
            foreach (var (name, has) in NewsTechnologies)
                if (has(player) && newsTechnology.Add((player.PlayerId, name)) && !takingStock)
                    Report(new NewsEvent { Kind = NewsKind.TechnologyGained, SubjectId = player.PlayerId, Technology = name });
    }

    // The war report: each power's cities and bases as the human could know them, and what has changed since the last.
    // Every city counts, since a city changing hands or destroyed is world news anyway; a base counts only if it is the
    // human's or stands on a square the human has explored, because a base built out of sight is not world news and
    // the report must not give it away.
    private void ReportWar(int humanId)
    {
        Player? human = Players.FirstOrDefault(p => p.PlayerId == humanId);
        bool Known(Structure s) => s is City || (s is Base && (s.OwnerId == humanId
                                   || (human != null && human.FogOfWar.TryGetValue(s.Position, out var seen) && seen != VisibilityLevel.Hidden)));

        var before = new Dictionary<int, (int Cities, int Bases)>();
        foreach (string entry in WarReportStandings.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] part = entry.Split(':');
            if (part.Length == 3 && int.TryParse(part[0], out int id) && int.TryParse(part[1], out int cities) && int.TryParse(part[2], out int bases))
                before[id] = (cities, bases);
        }

        var standings = new List<(int PlayerId, int Cities, int Bases, int CitiesBefore, int BasesBefore)>();
        // The powers at war only: a neutral country is not in the running, and its cities lost show as the taker's gains
        foreach (Player player in Players.Where(p => !p.HasBeenEliminated && !p.IsNeutral))
        {
            int cities = player.Structures.Count(s => s is City), bases = player.Structures.Count(s => s is Base && Known(s));
            var (citiesBefore, basesBefore) = before.TryGetValue(player.PlayerId, out var was) ? was : (-1, -1);
            standings.Add((player.PlayerId, cities, bases, citiesBefore, basesBefore));
        }

        Report(new NewsEvent { Kind = NewsKind.WarReport, Standings = standings, Since = LastWarReportTurn });
        LastWarReportTurn = TurnNumber;
        WarReportStandings = string.Join(";", standings.Select(s => $"{s.PlayerId}:{s.Cities}:{s.Bases}"));
    }

    public Queue<(int playerId, Structure structure)> CompletedBases { get; set; }
    public Queue<(int playerId, TilePosition position)> CompletedBridges { get; set; }
    public Queue<CombatResult> PendingCombatReplays { get; set; }
    public Queue<(TilePosition asatPos, TilePosition targetPos, int asatOwnerId, int targetOwnerId)> PendingASATKills { get; }

    public bool HasSurrendered { get; set; }

    public Player CurrentPlayer => Players[CurrentPlayerIndex];

    public Game(int mapWidth, int mapHeight, int playerCount, int startingGold, int startingSteel, int startingOil)
    {
        Map = new Map(mapWidth, mapHeight);
        Players = new List<Player>();

        // Create ONLY the requested number of players
        for (int i = 0; i < playerCount; i++)
        {
            bool isAI = (i > 0); // First player (index 0) is human
            var player = new Player(i, $"Player {i}", isAI);
            player.Gold = startingGold;
            player.Steel = startingSteel;
            player.Oil = startingOil;
            Players.Add(player);
        }
        // Each player finds its allies here when it works out what it sees (Player.UpdateVision)
        foreach (Player player in Players) player.Peers = Players;

        CurrentPlayerIndex = 0;
        TurnNumber = 1;
        AutomaticOrdersQueue = new Queue<AutomaticOrder>();
        ProductionMessages = new Queue<string>();
        CompletedBases = new Queue<(int, Structure)>();
        CompletedBridges = new Queue<(int, TilePosition)>();
        PendingCombatReplays = new Queue<CombatResult>();
        PendingASATKills = new Queue<(TilePosition, TilePosition, int, int)>();
    }

    // AI resource-income multiplier from the difficulty setting (1.0 = no advantage).
    public double AIIncomeMultiplier { get; set; } = 1.0;

    // ===================== Neutral countries (the plan's Part 2) =====================

    /// <summary>
    /// Adds a neutral country (Player.IsNeutral) and returns it; a scenario gives it cities with AddNeutralCity. It
    /// goes after every power, so its id is its place in Players, because much of the code finds a player as
    /// Players[ownerId]. It is a computer player (IsAI): code that looks for the human takes the first player that
    /// is not, and would take a neutral. It has no personality, no stores and no turn. Feelings towards it, and its
    /// own, read 50 until something sets them (Relations.Feeling), so it is nobody's target unless a scenario says
    /// so. Random games have no neutrals; Part 3's scenario importer is what calls this.
    /// </summary>
    public Player AddNeutral(string name)
    {
        var neutral = new Player(Players.Count, name, isAI: true, startingGold: 0) { IsNeutral = true };
        neutral.Peers = Players;
        Players.Add(neutral);
        return neutral;
    }

    /// <summary>
    /// Gives a neutral country a city, named <paramref name="name"/>, at <paramref name="at"/> (land with nothing on
    /// it, or it throws), held by <paramref name="armies"/> armies (Garrison). A name of its own, not the commander-themed one
    /// CreateStructure gives: a neutral has no commander, and a scenario names its cities after real ones.
    /// </summary>
    public City AddNeutralCity(Player neutral, TilePosition at, string name, int armies = 0)
    {
        Tile tile = Map.GetTile(at);
        // Refused rather than stacked: a city put under someone's units would leave two powers on one square
        if (tile == null || tile.Structure != null || tile.Units.Count > 0)
            throw new ArgumentException($"({at.X},{at.Y}) is not an empty square for {neutral.Name}'s city {name}.", nameof(at));
        var city = (City)CreateStructure(typeof(City), at, neutral.PlayerId);
        city.CustomName = name;
        neutral.Structures.Add(city);
        tile.Structure = city;
        tile.OwnerId = neutral.PlayerId;
        for (int i = 0; i < armies; i++) Garrison(city, new Army());
        return city;
    }

    /// <summary>
    /// Puts a land unit into a city or base as part of its garrison, with that place as its home. It stands on the
    /// structure's own square while there is room (MaxUnitsPerTile), because only a unit on the square fights: an
    /// attacker has to beat it before it can touch the walls. Past that it is kept inside (barracks, or the motor pool
    /// for a vehicle), where it adds to the walls (Structure.GetDefenseBonus) but is lost if the place falls
    /// (ClearGarrisonOnCapture). Only land units, which is all a neutral's garrison needs; false, with nothing
    /// placed, for anything else or when there is no room.
    /// </summary>
    public bool Garrison(Structure home, Unit unit)
    {
        if (!(unit is LandUnit) || !(home is City || home is Base)) return false;
        Player owner = Players[home.OwnerId];
        Tile tile = Map.GetTile(home.Position);
        bool onSquare = tile.Units.Count(u => !(u is Satellite)) < MaxUnitsPerTile;
        List<LandUnit> barracks = home is City city ? city.Barracks : ((Base)home).Barracks;
        List<Unit> motorPool = home is City town ? town.MotorPool : ((Base)home).MotorPool;
        int barracksRoom = home is City ? City.MAX_BARRACKS_CAPACITY : Base.MAX_BARRACKS_CAPACITY;
        if (!onSquare && !IsMotorPoolUnit(unit) && barracks.Count >= barracksRoom) return false;

        unit.UnitId = NextUnitId();
        unit.OwnerId = owner.PlayerId;
        unit.HomeStructureId = home.StructureId;
        owner.Units.Add(unit);
        if (onSquare)
        {
            unit.Position = home.Position;
            tile.Units.Add(unit);
        }
        else
        {
            unit.Position = new TilePosition(-1, -1);   // stored units are off the map, as everywhere else
            if (IsMotorPoolUnit(unit)) motorPool.Add(unit);
            else barracks.Add((LandUnit)unit);
        }
        return true;
    }

    /// <summary>
    /// The game is won when every other power is out: every player but <paramref name="player"/> that is not neutral
    /// is eliminated. A neutral never counts: it is never out (IsPlayerEliminated), and a neutral city left standing
    /// must not keep a won war going. The window's CheckForGameOver asks this.
    /// </summary>
    public bool IsNeutralOwner(int ownerId) =>
        Players.FirstOrDefault(p => p.PlayerId == ownerId)?.IsNeutral == true;

    public bool AllRivalsEliminated(Player player) =>
        Players.Where(p => p != player && !p.IsNeutral).All(p => IsPlayerEliminated(p));

    // ===================== Scenarios (the plan's Part 3) =====================

    /// <summary>
    /// A captured city or base keeps its name. Set by ScenarioBuilder: in a scenario game the names are the file's,
    /// real ones in the WWII theatre, and an occupied Warsaw must stay Warsaw. A random game leaves it false, and a
    /// capture renames the place after the captor's commander, as it always has. A plain bool, so the save keeps it.
    /// </summary>
    public bool KeepCityNames { get; set; }

    /// <summary>
    /// The name a captured city or base takes: its own when <see cref="KeepCityNames"/> is set, otherwise the
    /// captor's next commander-themed name (CommanderCityNames.NextCityName, which also moves that captor's list on;
    /// a kept name does not, so a later random-game-style name is not skipped). Every capture site asks this.
    /// </summary>
    public string NameOnCapture(Structure captured, Player? taker) =>
        KeepCityNames ? captured.CustomName : EmpireGame.Services.CommanderCityNames.NextCityName(taker!);

    /// <summary>
    /// The round after which a scenario game ends (its "turn-limit:" line); 0, as in every random game, for none. When
    /// it passes, the powers holding the most cities and bases share the win (<see cref="TurnLimitLeaders"/>).
    /// </summary>
    public int TurnLimit { get; set; }

    public bool TurnLimitReached => TurnLimit > 0 && TurnNumber > TurnLimit;

    /// <summary>The powers still in the game holding the most cities and bases together: the winners when the turn
    /// limit passes, more than one on a tie. Neutral countries never win (the plan's Part 2).</summary>
    public List<Player> TurnLimitLeaders()
    {
        var powers = Players.Where(p => !p.IsNeutral && !p.HasBeenEliminated).ToList();
        if (powers.Count == 0) return powers;
        int most = powers.Max(Holdings);
        return powers.Where(p => Holdings(p) == most).ToList();

        static int Holdings(Player p) => p.Structures.Count(s => s is City || s is Base);
    }

    /// <summary>
    /// A mine a scenario starts a power with: on <paramref name="at"/>, which is given <paramref name="resource"/> so the
    /// mine has something to dig, named as the file names it (empty for the usual "Steel Mine"). Built as a Miner's
    /// mine is (BuildMine), but with no Miner to spend. The caller connects it (UpdateSupplyLines) once every holding
    /// is in place, since its supply line runs to whichever of its owner's cities or bases is nearest.
    /// </summary>
    public Mine AddMine(Player owner, TilePosition at, ResourceType resource, string? name)
    {
        Tile tile = Map.GetTile(at);
        if (tile == null || tile.Structure != null)
            throw new ArgumentException($"({at.X},{at.Y}) is not an empty square for {owner.Name}'s mine.", nameof(at));
        tile.Resource = resource;
        var mine = new Mine(resource) { StructureId = NextStructureId(), OwnerId = owner.PlayerId, Position = at };
        if (!string.IsNullOrWhiteSpace(name)) mine.CustomName = name;
        tile.Structure = mine;
        tile.OwnerId = owner.PlayerId;
        owner.Structures.Add(mine);
        return mine;
    }

    /// <summary>How many satellites have gone up this game, by anyone. The first gets an ENN special report.</summary>
    public int SatellitesLaunched { get; set; }

    /// <summary>Satellites that went up this round, with where from: the window shows a launch for the player's
    /// own (LaunchWindow). Drained by the window; not saved, like the other turn-resolution queues.</summary>
    public Queue<(Unit Satellite, Structure Site)> Launches = new Queue<(Unit, Structure)>();

    /// <summary>Every step orbiting satellites took this round, in order, for the window to replay. Cleared at
    /// the start of each round's mechanics; not saved.</summary>
    public List<(Unit Unit, TilePosition From, TilePosition To)> SatelliteMoves = new List<(Unit, TilePosition, TilePosition)>();

    /// <summary>Satellites that went up this round. They stay where they were launched until the next round, so the
    /// window can show the launch first and the satellite arriving on the map last. Cleared each round; not saved.</summary>
    public HashSet<Unit> LaunchedThisRound = new HashSet<Unit>();

    // A satellite has been built: show the launch, and on the game's first, interrupt the news
    private void RecordLaunch(Unit unit, Structure site, Player player)
    {
        if (!(unit is Satellite)) return;
        Launches.Enqueue((unit, site));
        LaunchedThisRound.Add(unit);
        player.SatellitesLaunched++;
        if (SatellitesLaunched == 0)
            Report(new NewsEvent { Kind = NewsKind.FirstSatellite, SubjectId = player.PlayerId, SubjectUnit = unit.GetName() });
        SatellitesLaunched++;
    }

    public void NextTurn()
    {
        // A neutral takes no turn (Player.IsNeutral): it is stepped over here, the one place every turn loop (the
        // window's AI loop, the playthrough) passes through, so none of them has to know about neutrals. A round still
        // ends, and its mechanics run, once per wrap. A game of nothing but neutrals would never stop looking.
        bool anyonePlays = Players.Any(p => !p.IsNeutral);
        do
        {
            CurrentPlayerIndex++;
            if (CurrentPlayerIndex >= Players.Count)
            {
                CurrentPlayerIndex = 0;
                TurnNumber++;

                // Process turn-based mechanics
                ProcessTurnMechanics();
            }
        } while (anyonePlays && CurrentPlayer.IsNeutral);

        // Update vision for current player
        CurrentPlayer.UpdateVision(Map);
    }

    // ===================== Satellites: lifetimes, crashes and repairs =====================

    /// <summary>A falling satellite does CrashDamage to every unit and structure within CrashRadius squares of
    /// where it lands (a 5 by 5 square). Repair missions add RepairRounds, or RepairRoundsAdvanced with High
    /// Technology 2. The user's numbers.</summary>
    public const int CrashRadius = 2, CrashDamage = 3, RepairRounds = 5, RepairRoundsAdvanced = 7;

    /// <summary>What one blast did (Game.Blast): who was lost, how many were hurt, which structures were hit.
    /// Its own class so that a falling satellite and, later, a missile's outer ring keep the same record.</summary>
    public class BlastRecord
    {
        public List<string> UnitsLost = new List<string>();
        public int UnitsDamaged;
        public List<Structure> StructuresHit = new List<Structure>();
    }

    /// <summary>What one fall did, for the window to show (re-entry window, then the blast on the map).</summary>
    public sealed class SatelliteCrash : BlastRecord
    {
        public Satellite Satellite = null!;
        public int OwnerId;
        public TilePosition At;
        public bool Steered;              // brought down on a chosen target, not fallen when its time ran out
        public string? Place;             // the nearest city or base, if one is close
        public int Aboard;                // an orbital station: the troops lost with it in its docked shuttles
    }

    /// <summary>Falls this round, in order. Drained by the window; not saved.</summary>
    public Queue<SatelliteCrash> Crashes = new Queue<SatelliteCrash>();

    /// <summary>Repair missions that lifted off this round and still need a satellite chosen (the human
    /// chooses before the launch is shown). Drained by the window; not saved.</summary>
    public Queue<(Structure Site, Player Player)> RepairLaunches = new Queue<(Structure, Player)>();

    /// <summary>The squares a fall at <paramref name="at"/> hits: CrashRadius each way, cut at the map's edge.</summary>
    public IEnumerable<TilePosition> BlastZone(TilePosition at) => BlastZone(at, CrashRadius);

    /// <summary>The squares <paramref name="radius"/> each way of <paramref name="at"/>, cut at the map's edge.</summary>
    public IEnumerable<TilePosition> BlastZone(TilePosition at, int radius)
    {
        for (int dy = -radius; dy <= radius; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                var p = new TilePosition(at.X + dx, at.Y + dy);
                if (Map.IsValidPosition(p)) yield return p;
            }
    }

    /// <summary>The player's satellites that are up: alive and placed (a geosynchronous one waits off the map
    /// until its station is chosen).</summary>
    public List<Satellite> SatellitesInOrbit(Player player) =>
        player.Units.OfType<Satellite>().Where(s => s.Life > 0 && s.Position.X >= 0).ToList();

    public int RepairRoundsFor(Player player) => player.HasHighTechnology2 ? RepairRoundsAdvanced : RepairRounds;

    /// <summary>A repair crew reaches the satellite: it gains RepairRoundsFor(owner) rounds. Returns how many.</summary>
    public int RepairSatellite(Satellite satellite, Player owner)
    {
        int added = RepairRoundsFor(owner);
        satellite.TurnsToLive += added;
        return added;
    }

    // A repair mission finished building. The human picks the satellite before the launch is shown, so theirs
    // waits on RepairLaunches; anyone else's goes to the satellite with the least time left.
    private void CompleteRepairMission(Structure site, Player player)
    {
        if (!player.IsAI)
        {
            RepairLaunches.Enqueue((site, player));
            return;
        }
        Satellite? neediest = SatellitesInOrbit(player).OrderBy(s => s.TurnsToLive).FirstOrDefault();
        if (neediest != null) RepairSatellite(neediest, player);
    }

    /// <summary>
    /// Every square the satellite will be over before its time runs out, with the round (1 = next round) it
    /// gets there: where it is now, then each step of each round it still moves. In its last round it falls
    /// before moving, so a round that ends with no time left adds no steps. A square passed twice keeps the
    /// earlier round. These are the squares it can be steered onto.
    /// </summary>
    public List<(TilePosition At, int Round)> FlightPath(Satellite satellite)
    {
        var path = new List<(TilePosition, int)>();
        var seen = new HashSet<TilePosition>();
        void Add(TilePosition p, int round) { if (seen.Add(p)) path.Add((p, round)); }
        if (satellite.Position.X < 0) return path;

        Add(satellite.Position, 1);
        Func<TilePosition, TilePosition> next;
        int steps;
        switch (satellite)
        {
            case OrbitingSatellite orbiting:
                var ghost = new OrbitingSatellite { Orbit = orbiting.Orbit };
                next = p => { ghost.Position = p; return ghost.GetNextOrbitPosition(Map); };
                steps = OrbitingSatellite.StepsPerRound;
                break;
            case OrbitalStation station:   // its own orbit, by the orbiting satellite's step (MoveAlongOrbit)
                next = p => OrbitingSatellite.NextOnOrbit(station.Orbit, p, Map);
                steps = OrbitingSatellite.StepsPerRound;
                break;
            case ASATSatellite:
                var hunter = new ASATSatellite();
                next = p => { hunter.Position = p; return hunter.GetNextOrbitPosition(Map); };
                steps = 1;
                break;
            case Satellite holding when holding.HoldsStation:
                return path;   // it holds station: the square it is over is the whole path
            default:
                return path;
        }
        TilePosition at = satellite.Position;
        for (int round = 1; round < satellite.TurnsToLive; round++)
            for (int i = 0; i < steps; i++)
                Add(at = next(at), round);
        return path;
    }

    /// <summary>Steers a satellite to come down on <paramref name="at"/>: needs High Technology 2, and the
    /// square on its flight path before its time runs out.</summary>
    public bool SetCrashTarget(Satellite satellite, Player owner, TilePosition at, out string? reason)
    {
        reason = !owner.HasHighTechnology2 ? "Steering a satellite down needs High Technology 2."
               : satellite.OwnerId != owner.PlayerId || satellite.Life <= 0 ? "That is not one of your satellites."
               : !FlightPath(satellite).Any(p => p.At.Equals(at)) ? "That square is not on its flight path before its time runs out."
               : null;
        if (reason != null) return false;
        satellite.CrashTarget = at;
        return true;
    }

    // The start of a satellite's round: a round less to live. It comes down here if this is its target, or if
    // its time has run out. False if it came down.
    private bool AgeSatellite(Satellite satellite, Player owner)
    {
        satellite.TurnsToLive--;
        if (satellite.CrashTarget is TilePosition target && target.Equals(satellite.Position))
        {
            Crash(satellite, satellite.Position, steered: true);
            return false;
        }
        if (satellite.TurnsToLive <= 0)
        {
            // A repair mission of its owner's lifted off this round: production runs before this step, but the
            // human chooses the satellite and the rounds are added afterwards (RepairLaunches). Without this the
            // satellite fell in the round its rescue went up, and the mission, with nothing left to reach, was lost.
            if (RepairLaunches.Any(r => r.Player == owner))
            {
                satellite.TurnsToLive = 1;
                return true;
            }
            Crash(satellite, satellite.Position, steered: false);
            return false;
        }
        if (satellite.TurnsToLive == Satellite.LowWarning && !owner.IsAI)
            ProductionMessages.Enqueue($"🛰️ {satellite.DisplayName} has {Satellite.LowWarning} rounds of orbit left. A Satellite Repair Mission adds {RepairRoundsFor(owner)}; it takes about {UnitProductionOrder.PointsToBuild(typeof(SatelliteRepairMission)) / 8} rounds to build at a city.");
        return true;
    }

    // A satellite that has just stepped onto its target comes down there
    private bool ReachedTarget(Satellite satellite)
    {
        if (!(satellite.CrashTarget is TilePosition target) || !target.Equals(satellite.Position)) return false;
        Crash(satellite, satellite.Position, steered: true);
        return true;
    }

    /// <summary>
    /// A satellite falls out of orbit onto <paramref name="at"/>: CrashDamage to every unit (satellites aside)
    /// and every structure in the 5 by 5 square around it, whoever owns them, the satellite's owner included.
    /// Units kept inside a structure are not on the square and are not hit. Every fall is ENN news.
    /// </summary>
    public SatelliteCrash Crash(Satellite satellite, TilePosition at, bool steered)
    {
        var crash = new SatelliteCrash { Satellite = satellite, OwnerId = satellite.OwnerId, At = at, Steered = steered, Place = NearestPlace(at) };
        // Counted now: the blast's clean-up takes the docked shuttles and their troops with the station (PurgeLostCargo)
        if (satellite is OrbitalStation station) crash.Aboard = station.Docked.Sum(s => s.Cargo.Count);
        satellite.Life = 0;   // before the blast, so the same clean-up takes the satellite off its owner's list
        satellite.CrashTarget = null;

        // A fall brought down on purpose is an attack on whoever is under it; one that simply ran out of time is not
        if (steered)
            foreach (int victim in OwnersIn(BlastZone(at, CrashRadius)))
                Relations.Attacked(this, satellite.OwnerId, victim);
        Blast(at, CrashRadius, CrashDamage, crash);

        Crashes.Enqueue(crash);
        Report(new NewsEvent
        {
            Kind = NewsKind.SatelliteDown, SubjectId = satellite.OwnerId, SubjectUnit = satellite.DisplayName,
            Place = crash.Place!, Casualties = crash.UnitsLost.Count, Steered = steered,   // null: open country (NewsEvent.Place predates nullable)
            Aboard = crash.Aboard
        });
        return crash;
    }

    /// <summary>
    /// <paramref name="damage"/> to every unit (satellites aside) and every structure within <paramref name="radius"/>
    /// squares of <paramref name="at"/>, whoever owns them; units kept inside a structure are not on the square and
    /// are not hit. What it did goes into <paramref name="record"/>. The dead are taken off at once, and a mine
    /// brought to nothing goes now, not at the next round's start. Pulled out of Crash so that the ICBM's outer
    /// ring hits by the same rule as a falling satellite (FireICBM).
    /// </summary>
    /// <param name="spareCentre">Leave <paramref name="at"/> itself alone: the ICBM's own rule has already dealt
    /// with the square it hit, and its ring must not add 3 to the structure the warhead did 100 to.</param>
    public void Blast(TilePosition at, int radius, int damage, BlastRecord record, bool spareCentre = false)
    {
        foreach (TilePosition p in BlastZone(at, radius))
        {
            if (spareCentre && p.Equals(at)) continue;
            Tile tile = Map.GetTile(p);
            foreach (Unit unit in tile.Units.Where(u => !(u is Satellite) && u.Life > 0).ToList())
            {
                unit.Life = Math.Max(0, unit.Life - damage);
                if (unit.Life > 0) { record.UnitsDamaged++; continue; }
                string owner = Players.FirstOrDefault(pl => pl.PlayerId == unit.OwnerId)?.Name ?? "Someone";
                record.UnitsLost.Add($"{owner}'s {unit.GetName()}");
            }
            if (tile.Structure is Structure structure && structure.Life > 0)
            {
                int before = structure.Life;
                structure.Life = Math.Max(0, structure.Life - damage);
                structure.LastAttackedTurn = TurnNumber;
                record.StructuresHit.Add(structure);
                WarnIfFailing(structure, before);
            }
        }
        foreach (Player player in Players)
            RemoveDeadUnits(player);
        RemoveDestroyedMines();
    }

    /// <summary>Everyone with a unit (satellites aside) or a structure on these squares: who a blast there falls on.</summary>
    public HashSet<int> OwnersIn(IEnumerable<TilePosition> squares)
    {
        var owners = new HashSet<int>();
        foreach (TilePosition p in squares)
        {
            Tile tile = Map.GetTile(p);
            if (tile == null) continue;
            foreach (Unit unit in tile.Units.Where(u => !(u is Satellite) && u.Life > 0)) owners.Add(unit.OwnerId);
            if (tile.Structure is Structure structure && structure.Life > 0) owners.Add(structure.OwnerId);
        }
        return owners;
    }

    // The closest city or base within 6 squares, for the news: "near Avalon"
    private string? NearestPlace(TilePosition at, Structure? except = null) =>
        Players.SelectMany(p => p.Structures).Where(s => (s is City || s is Base) && s != except)
            .Select(s => (s, d: Math.Max(Math.Abs(s.Position.X - at.X), Math.Abs(s.Position.Y - at.Y))))
            .Where(x => x.d <= 6).OrderBy(x => x.d).Select(x => x.s.GetName()).FirstOrDefault();

    // ===================== The orbital station and its shuttles =====================

    /// <summary>"Right Diagonal", not "RightDiagonal": for every window and message that names an orbit.</summary>
    internal static string OrbitName(OrbitType orbit) => orbit switch
    {
        OrbitType.RightDiagonal => "Right Diagonal",
        OrbitType.LeftDiagonal => "Left Diagonal",
        _ => orbit.ToString()
    };

    /// <summary>The player's orbital station, if one is up: alive and on the map.</summary>
    public OrbitalStation? StationOf(Player player) =>
        player.Units.OfType<OrbitalStation>().FirstOrDefault(s => s.Life > 0 && s.Position.X >= 0);

    /// <summary>One station per player: true while one is up or one is ordered at any of the player's cities and
    /// bases. The production menu and the AI both ask this; counting the queues is what stops a second being paid
    /// for while the first is still being built.</summary>
    public bool HasOrQueuedStation(Player player) =>
        player.Units.Any(u => u is OrbitalStation && u.Life > 0)
        || player.Structures.Any(s => ((IEnumerable<UnitProductionOrder>?)(s as Base)?.ProductionQueue ?? (s as City)?.ProductionQueue)?
                                          .Any(o => o.UnitType == typeof(OrbitalStation)) == true);

    /// <summary>Shuttles that went up this round: the window has already shown the player's own, so it only
    /// clears this; the playthrough counts it. Not saved, like the other turn-resolution queues.</summary>
    public Queue<(Shuttle Shuttle, OrbitalStation Station, Structure Site)> ShuttleLaunches = new Queue<(Shuttle, OrbitalStation, Structure)>();

    /// <summary>One shuttle's landing: where, and who came down.</summary>
    public sealed class ShuttleDrop
    {
        public Shuttle Shuttle = null!;
        public int OwnerId;
        public TilePosition At;
        public List<LandUnit> Landed = new List<LandUnit>();
        public string? Place;             // the nearest city or base, if one is close
    }

    /// <summary>Landings this round, in order, for the window to show the ones the player could see (and the
    /// playthrough to count). Drained by the window; not saved.</summary>
    public Queue<ShuttleDrop> ShuttleDrops = new Queue<ShuttleDrop>();

    /// <summary>
    /// Whether <paramref name="shuttle"/>, kept at <paramref name="site"/>, can take <paramref name="units"/> up to
    /// its owner's station now: one or two of the owner's land units kept at the same city or base (barracks or
    /// motor pool, not under repair), and a station up with a dock free. The window and the AI both ask this.
    /// </summary>
    public bool CanLaunchShuttle(Shuttle shuttle, Structure site, IList<LandUnit> units, out string? reason)
    {
        Player? owner = Players.FirstOrDefault(p => p.PlayerId == shuttle.OwnerId);
        List<Unit>? motorPool = (site as City)?.MotorPool ?? (site as Base)?.MotorPool;
        List<LandUnit>? barracks = (site as City)?.Barracks ?? (site as Base)?.Barracks;
        Dictionary<Unit, int>? repairs = (site as City)?.UnitsBeingRepaired ?? (site as Base)?.UnitsBeingRepaired;
        OrbitalStation? station = owner == null ? null : StationOf(owner);
        reason = owner == null || site.OwnerId != owner.PlayerId || motorPool == null || barracks == null || !motorPool.Contains(shuttle)
                     ? "That shuttle is not in this city's motor pool."
               : units.Count == 0 ? "Choose at least one land unit to go aboard."
               : units.Count > Shuttle.Capacity ? $"A shuttle carries {Shuttle.Capacity} land units at most."
               : units.Distinct().Count() != units.Count ? "Choose each unit once."
               : units.Any(u => u.OwnerId != owner.PlayerId || u.Life <= 0 || !(barracks.Contains(u) || motorPool.Contains(u)))
                     ? $"Only land units kept at {site.GetName()} can go aboard."
               : units.Any(u => repairs?.ContainsKey(u) == true) ? "A unit under repair cannot go aboard."
               : station == null ? "You have no orbital station up for the shuttle to dock with."
               : station.FreeDocks <= 0 ? $"Your orbital station's {OrbitalStation.DockCapacity} docks are all taken."
               : null;
        return reason == null;
    }

    /// <summary>
    /// The shuttle lifts off with its troops and docks at its owner's station at once: all of them leave the city
    /// (off the map at (-1,-1), still in their owner's Units), the troops with CarriedBy = the shuttle and the
    /// shuttle with CarriedBy = the station. False, with the reason, when CanLaunchShuttle refuses.
    /// </summary>
    public bool LaunchShuttle(Shuttle shuttle, Structure site, IList<LandUnit> units, out string? reason)
    {
        if (!CanLaunchShuttle(shuttle, site, units, out reason)) return false;
        Player owner = Players.First(p => p.PlayerId == shuttle.OwnerId);
        OrbitalStation station = StationOf(owner)!;
        List<Unit> motorPool = ((site as City)?.MotorPool ?? (site as Base)?.MotorPool)!;
        List<LandUnit> barracks = ((site as City)?.Barracks ?? (site as Base)?.Barracks)!;

        motorPool.Remove(shuttle);
        foreach (LandUnit unit in units)
        {
            barracks.Remove(unit);
            motorPool.Remove(unit);
            CancelAutomaticOrders(unit);
            unit.Position = new TilePosition(-1, -1);
            unit.CarriedBy = shuttle;
            shuttle.Cargo.Add(unit);
        }
        shuttle.Position = new TilePosition(-1, -1);
        shuttle.CarriedBy = station;
        station.Docked.Add(shuttle);
        ShuttleLaunches.Enqueue((shuttle, station, site));
        return true;
    }

    // A square a landing unit may come down on: ground it can stand on (Tile.CanUnitEnter, so no tank on a
    // mountain), nobody there but satellites overhead, and no structure but its owner's. An enemy city or base is
    // taken by fighting into it, as from the sea, not by landing on it.
    // With a viewer, judged by what that player knows: ground they have explored, units they can see now (not a
    // hidden submarine or anything in fog), structures where they have looked. The marked squares in the window
    // came from the true state at first, and every enemy unit on the map showed as a hole in them: a radar for the
    // whole world. DropShuttle itself always uses the true state.
    private bool CanLandOn(TilePosition at, LandUnit unit, int ownerId, Player? viewer = null)
    {
        if (!Map.IsValidPosition(at)) return false;
        Tile tile = Map.GetTile(at);
        VisibilityLevel seen = VisibilityLevel.Visible;
        if (viewer != null && (!viewer.FogOfWar.TryGetValue(at, out seen) || seen == VisibilityLevel.Hidden)) return false;
        if (tile.Units.Any(u => !(u is Satellite) && (viewer == null || u.OwnerId == viewer.PlayerId
                                                     || (seen == VisibilityLevel.Visible && !IsHiddenFrom(u, viewer.PlayerId)))))
            return false;
        if (tile.Structure != null && tile.Structure.OwnerId != ownerId) return false;
        return tile.CanUnitEnter(unit);
    }

    // Where the second unit comes down: the first free neighbour of the first unit's square, in the order
    // FindAdjacentEmptyTile looks (straight sides before corners)
    private TilePosition? SecondLandingSquare(TilePosition first, LandUnit unit, int ownerId, Player? viewer = null)
    {
        int[] dx = { -1, 0, 1, 0, -1, 1, -1, 1 };
        int[] dy = { 0, 1, 0, -1, -1, -1, 1, 1 };
        for (int i = 0; i < 8; i++)
        {
            var p = new TilePosition(first.X + dx[i], first.Y + dy[i]);
            if (CanLandOn(p, unit, ownerId, viewer)) return p;
        }
        return null;
    }

    /// <summary>Every square the docked <paramref name="shuttle"/> may land on, anywhere on the map: one its first
    /// unit may come down on, with a free neighbour for the second if it carries two. With a <paramref name="viewer"/>,
    /// as far as that player knows (what the window marks); without, the true state.</summary>
    public List<TilePosition> ShuttleLandingSquares(Shuttle shuttle, Player? viewer = null)
    {
        var squares = new List<TilePosition>();
        if (shuttle.Cargo.Count == 0) return squares;
        for (int y = 0; y < Map.Height; y++)
            for (int x = 0; x < Map.Width; x++)
            {
                var p = new TilePosition(x, y);
                if (CanLandOn(p, shuttle.Cargo[0], shuttle.OwnerId, viewer)
                    && (shuttle.Cargo.Count < 2 || SecondLandingSquare(p, shuttle.Cargo[1], shuttle.OwnerId, viewer) != null))
                    squares.Add(p);
            }
        return squares;
    }

    /// <summary>
    /// The docked <paramref name="shuttle"/> lands its troops at <paramref name="at"/> (the second on a free
    /// neighbour) and is lost. They arrive with no movement left, so an assault from orbit takes a turn on the
    /// ground first, as one from the sea does. Not on an enemy city or base; beside one is allowed. News only to
    /// the lander and to those who could see the square, as a battle is.
    /// </summary>
    public bool DropShuttle(OrbitalStation station, Shuttle shuttle, TilePosition at, out string? reason)
    {
        Tile? tile = Map.IsValidPosition(at) ? Map.GetTile(at) : null;
        TilePosition? second = shuttle.Cargo.Count > 1 ? SecondLandingSquare(at, shuttle.Cargo[1], shuttle.OwnerId) : null;
        reason = station.Life <= 0 || station.OwnerId != shuttle.OwnerId || !station.Docked.Contains(shuttle) || shuttle.CarriedBy != station
                     ? "That shuttle is not docked at a station of yours."
               : shuttle.Cargo.Count == 0 ? "That shuttle has nobody aboard."
               : tile?.Structure is Structure held && held.OwnerId != shuttle.OwnerId && !(held is Mine)
                     ? $"A shuttle cannot land on {held.GetName()}: land beside it and fight your way in."
               : !CanLandOn(at, shuttle.Cargo[0], shuttle.OwnerId) ? "The landing zone is not clear: the shuttle needs empty ground its troops can stand on."
               : shuttle.Cargo.Count > 1 && second == null ? "There is no empty ground beside it for the second unit."
               : null;
        if (reason != null) return false;

        Player owner = Players.First(p => p.PlayerId == shuttle.OwnerId);
        var drop = new ShuttleDrop { Shuttle = shuttle, OwnerId = owner.PlayerId, At = at, Place = NearestPlace(at) };
        var squares = new List<TilePosition> { at };
        if (second is TilePosition beside) squares.Add(beside);
        for (int i = 0; i < shuttle.Cargo.Count; i++)
        {
            LandUnit unit = shuttle.Cargo[i];
            unit.CarriedBy = null!;   // CarriedBy predates nullable; null means on its own feet
            unit.Position = squares[i];
            Map.GetTile(squares[i]).Units.Add(unit);
            unit.MovementPoints = 0;
            drop.Landed.Add(unit);
        }
        shuttle.Cargo.Clear();
        station.Docked.Remove(shuttle);
        shuttle.CarriedBy = null!;
        shuttle.Life = 0;   // a shuttle is spent by its landing
        RemoveDeadUnits(owner);
        owner.UpdateVision(Map);
        ShuttleDrops.Enqueue(drop);

        Report(new NewsEvent
        {
            Kind = NewsKind.OrbitalDrop, ActorId = owner.PlayerId, Place = drop.Place!,   // null: open country
            SubjectUnit = string.Join(",", drop.Landed.Select(u => u.GetName())),   // NewsDesk counts them: "1 tank, 1 army"
            SeenBy = Players.Where(p => p.FogOfWar.TryGetValue(at, out var seen) && seen == VisibilityLevel.Visible).Select(p => p.PlayerId).ToList()
        });
        return true;
    }

    // ===================== Nuclear missiles and missile defence =====================

    /// <summary>A shuttle or an ICBM: kept in a motor pool until it is launched or fired, never deployed onto the
    /// ground, rehomed or counted as garrison. One test, so the places that step over them cannot disagree.</summary>
    public static bool LeavesOnlyByLaunch(Unit unit) => unit is Shuttle || unit is ICBM;

    /// <summary>The rolls an ICBM's interception is decided by, each a number from 0 up to 1 (a defence with chance c
    /// stops the missile when the roll is below c). Random by default; the self-test puts fixed numbers in to see each
    /// defence succeed and fail. A field, not a property, so the save's reflection never looks at it.</summary>
    public Func<double> Roll = () => Random.Shared.NextDouble();

    /// <summary>The ICBM's outer ring: a falling satellite's blast, CrashDamage across the 5 by 5 round the target.
    /// The square it hits takes the hydrogen bomb's damage instead (FireICBM).</summary>
    public const int ICBMBlastRadius = CrashRadius, ICBMBlastDamage = CrashDamage;

    /// <summary>One defence that rolls against a missile: an enemy missile defence satellite whose footprint covers
    /// the target, or an enemy city or base with Missile Defence near it.</summary>
    public sealed class MissileDefence
    {
        public string Name = "";          // "missile defence satellite", or "missile defences at Avalon": follows its owner's name
        public int OwnerId;
        public TilePosition At;
        public double Chance;
        public Satellite? Satellite;
        public Structure? Structure;
    }

    /// <summary>What one ICBM did, for the window to show (the flight, then the interception or the blast) and the
    /// playthrough to count. The blast's own record (BlastRecord) is the ring; the hit square is added to it.</summary>
    public sealed class MissileStrike : BlastRecord
    {
        public ICBM Missile = null!;
        public int OwnerId;
        public Structure Site = null!;
        public TilePosition From, Target;
        public MissileDefence? InterceptedBy;
        public Structure? StructureStruck;   // the city, base or mine on the target square, if any
        public int StructureDamage;
        public string? Place;                // the struck structure, or the nearest city or base, for the news
        public bool Intercepted => InterceptedBy != null;
    }

    /// <summary>Missiles fired this round, in order: the window plays the player's own at once and the others it
    /// could see after the AI turns. Drained by the window; not saved.</summary>
    public Queue<MissileStrike> MissileStrikes = new Queue<MissileStrike>();

    /// <summary>
    /// Every defence that would roll against a missile fired by <paramref name="firerId"/> at <paramref name="target"/>,
    /// in the order they roll: satellites first (the higher chance, met first on the way down), then cities and bases,
    /// each by owner and then by id, so the same state always rolls the same way. Only other players' defences: a
    /// power's own do not shoot at its missiles. A satellite still waiting off the map for its station covers nothing,
    /// and a city or base brought to no life has no defences left to fire.
    /// </summary>
    public List<MissileDefence> MissileDefencesCovering(TilePosition target, int firerId)
    {
        var defences = new List<MissileDefence>();
        foreach (Player player in Players.Where(p => p.PlayerId != firerId))
            foreach (MissileDefenceSatellite satellite in player.Units.OfType<MissileDefenceSatellite>()
                         .Where(s => s.Life > 0 && s.Position.X >= 0 && Tiles(s.Position, target) <= MissileDefenceSatellite.FootprintRadius)
                         .OrderBy(s => s.UnitId))
                defences.Add(new MissileDefence { Name = "missile defence satellite", OwnerId = player.PlayerId, At = satellite.Position,
                                                  Chance = MissileDefenceSatellite.InterceptChance, Satellite = satellite });
        foreach (Player player in Players.Where(p => p.PlayerId != firerId))
            foreach (Structure structure in player.Structures
                         .Where(s => (s is City || s is Base) && s.HasMissileDefence && s.Life > 0
                                     && Tiles(s.Position, target) <= CivicUpgrades.MissileDefenceRange)
                         .OrderBy(s => s.StructureId))
                defences.Add(new MissileDefence { Name = $"missile defences at {structure.GetName()}", OwnerId = player.PlayerId, At = structure.Position,
                                                  Chance = CivicUpgrades.MissileDefenceChance, Structure = structure });
        return defences;
    }

    /// <summary>The defences covering <paramref name="target"/> that <paramref name="viewer"/> knows of: a missile defence
    /// satellite it can see now, and a city or base with Missile Defence on ground it has explored (walls and launchers
    /// do not move). What the window shows while a target is chosen, and what the AI weighs; the roll itself uses them
    /// all, seen or not.</summary>
    public List<MissileDefence> KnownMissileDefences(TilePosition target, Player viewer) =>
        MissileDefencesCovering(target, viewer.PlayerId)
            .Where(d => viewer.FogOfWar.TryGetValue(d.At, out var seen)
                        && (d.Satellite != null ? seen == VisibilityLevel.Visible && !IsHiddenFrom(d.Satellite, viewer.PlayerId)
                                                : seen != VisibilityLevel.Hidden))
            .ToList();

    /// <summary>Whether <paramref name="icbm"/>, kept at <paramref name="site"/>, can be fired at <paramref name="target"/>:
    /// the owner's, in that structure's motor pool, and the target on the map within ICBM.Range. The window and the
    /// AI both ask this; any square in range will do, the player's own included.</summary>
    public bool CanFireICBM(ICBM icbm, Structure site, TilePosition target, out string? reason)
    {
        List<Unit>? motorPool = (site as City)?.MotorPool ?? (site as Base)?.MotorPool;
        int distance = Tiles(site.Position, target);
        reason = icbm.Life <= 0 || motorPool == null || !motorPool.Contains(icbm) || site.OwnerId != icbm.OwnerId
                     ? "That missile is not in this city's motor pool."
               : !Map.IsValidPosition(target) ? "That is not a square on the map."
               : distance > ICBM.Range ? $"({target.X},{target.Y}) is out of range: {distance} squares, reach {ICBM.Range}."
               : null;
        return reason == null;
    }

    /// <summary>
    /// Fires <paramref name="icbm"/> from <paramref name="site"/> at <paramref name="target"/>. It is spent either way.
    /// Every enemy defence covering the target rolls once (MissileDefencesCovering) and the first success stops it in
    /// the air. Otherwise it hits: HydrogenBombDamage to a structure on the square, every unit on the square destroyed
    /// whoever owns it (satellites overhead aside), and CrashDamage across the 5 by 5 round it, as a falling satellite
    /// does. Units kept inside a structure are off the map and safe, as from a crash. Both outcomes are world news.
    /// Null, with the reason, when CanFireICBM refuses; then nothing has changed.
    /// </summary>
    public MissileStrike? FireICBM(ICBM icbm, Structure site, TilePosition target, out string? reason)
    {
        if (!CanFireICBM(icbm, site, target, out reason)) return null;
        Player owner = Players.First(p => p.PlayerId == icbm.OwnerId);
        Tile tile = Map.GetTile(target);
        var strike = new MissileStrike
        {
            Missile = icbm, OwnerId = owner.PlayerId, Site = site, From = site.Position, Target = target,
            Place = tile.Structure is Structure aimedAt && !(aimedAt is Mine) ? aimedAt.GetName() : NearestPlace(target)
        };
        icbm.Life = 0;   // spent at launch: RemoveDeadUnits takes it out of the motor pool and its owner's list
        RemoveDeadUnits(owner);
        owner.ICBMsFired++;
        // The launch is the act, whether or not a defence stops it: whoever owns anything in the blast was its target
        Relations.Nuclear(this, owner.PlayerId, OwnersIn(BlastZone(target, ICBMBlastRadius)));

        foreach (MissileDefence defence in MissileDefencesCovering(target, owner.PlayerId))
            if (Roll() < defence.Chance)
            {
                strike.InterceptedBy = defence;
                break;
            }

        if (strike.InterceptedBy is MissileDefence stopper)
        {
            MissileStrikes.Enqueue(strike);
            Report(new NewsEvent
            {
                Kind = NewsKind.MissileIntercepted, ActorId = owner.PlayerId, SubjectId = stopper.OwnerId,
                SubjectUnit = stopper.Name, Place = strike.Place!   // null: open country (NewsEvent.Place predates nullable)
            });
            return strike;
        }

        // The square it hits: everyone on it, and the hydrogen bomb's damage to what stands there
        foreach (Unit unit in tile.Units.Where(u => !(u is Satellite) && u.Life > 0).ToList())
        {
            unit.Life = 0;
            string who = Players.FirstOrDefault(pl => pl.PlayerId == unit.OwnerId)?.Name ?? "Someone";
            strike.UnitsLost.Add($"{who}'s {unit.GetName()}");
        }
        if (tile.Structure is Structure struck && struck.Life > 0)
        {
            int before = struck.Life;
            struck.Life = Math.Max(0, struck.Life - HydrogenBombDamage);
            struck.LastAttackedTurn = TurnNumber;
            strike.StructureStruck = struck;
            strike.StructureDamage = before - struck.Life;
            strike.StructuresHit.Add(struck);
            WarnIfFailing(struck, before);
        }
        // ...and the ring round it. Its clean-up takes the dead off the map and a mine brought to nothing with them.
        Blast(target, ICBMBlastRadius, ICBMBlastDamage, strike, spareCentre: true);

        MissileStrikes.Enqueue(strike);
        Report(new NewsEvent
        {
            Kind = NewsKind.NuclearStrike, ActorId = owner.PlayerId,
            SubjectId = strike.StructureStruck != null && strike.StructureStruck.OwnerId != owner.PlayerId ? strike.StructureStruck.OwnerId : -1,
            SubjectUnit = strike.StructureStruck?.GetName()!,   // what it hit, if anything stood there; Place may only be nearby
            Place = strike.Place!, Casualties = strike.UnitsLost.Count   // null: open country
        });
        return strike;
    }

    private void ProcessTurnMechanics()
    {
        SatelliteMoves.Clear();
        LaunchedThisRound.Clear();
        deliveredThisRound.Clear();
        // Clean up destroyed mines and recompute supply lines before income is applied.
        RemoveDestroyedMines();
        UpdateSupplyLines(roundStart: true);
        Roads.Update(this);   // new bases, captures and losses since last round change the road network
        UpdateSiegeStatus();
        Market.Settle(this);   // the market sells part of its stock on, once a round
        Relations.RoundPassed(this);   // a common enemy draws powers together; a scenario's drift moves feelings

        foreach (var player in Players)
        {
            // A neutral country only holds what it has: its cities heal and its dead are cleared, and that is all.
            // No income, market, upkeep, production or populace growth (the plan), no fuel burnt and no orders run:
            // its units never move.
            if (player.IsNeutral)
            {
                RemoveDeadUnits(player);
                ProcessStructureHealing(player);
                continue;
            }

            // Check sentry units BEFORE processing their turn
            CheckSentryUnits(player);

            // Calculate and apply resource income
            player.CalculateResourceIncome(Map, player.IsAI ? AIIncomeMultiplier : 1.0);

            // The market sells whatever is over the ceilings a player has set, before the
            // troops are paid: a surplus can meet the bill
            var (sold, earned) = Market.AutoSell(this, player);
            if (sold.Count > 0 && !player.IsAI)
                ProductionMessages.Enqueue($"🏦 Market: sold {Market.Describe(sold, earned)}.");

            // ...and pay for the units no structure keeps. Marks the ones that went unpaid.
            Upkeep.Charge(this, player);

            // Per-unit processing
            foreach (var unit in player.Units.ToList())
            {
                if (unit is AirUnit airUnit)
                {
                    bool flying = airUnit.IsInAir;
                    airUnit.ConsumeFuel();
                    if (flying && airUnit.Life <= 0)
                        Report(new NewsEvent { Kind = NewsKind.AircraftLost, SubjectId = player.PlayerId, SubjectUnit = airUnit.GetName() });

                    // An aircraft that ran dry used to vanish from the map with no word of it
                    if (flying && !player.IsAI)
                    {
                        string where = airUnit.Position.X >= 0 ? $" at ({airUnit.Position.X},{airUnit.Position.Y})" : " on its mission";
                        if (airUnit.Life <= 0)
                            ProductionMessages.Enqueue($"💀 {airUnit.GetName()}{where} ran out of fuel and crashed.");
                        else if (airUnit.Fuel == 1)
                            ProductionMessages.Enqueue($"⚠ {airUnit.GetName()}{where} has fuel for this round only. Land it now or it is lost.");
                    }
                }

                if (unit is Submarine submarine)
                    TickSubmarine(submarine, player);

                // Restore movement points
                unit.MovementPoints = unit.MaxMovementPoints;

                // Artillery gets its once-per-turn attack back
                if (unit is Artillery artilleryUnit)
                    artilleryUnit.HasAttackedThisTurn = false;

                // Unpaid upkeep. No oil: a machine stays where it is, except an aircraft in
                // the air, which a shortage must not drop out of the sky; that is worn down
                // instead. No gold: the unit loses a life, but never its last, so neglect
                // cripples a unit and it takes an enemy to finish it.
                bool airborne = unit is AirUnit flier && flier.IsInAir && unit.Position.X >= 0;
                if (unit.UnpaidOil && !airborne)
                    unit.MovementPoints = 0;
                if ((unit.UnpaidGold || (unit.UnpaidOil && airborne)) && unit.Life > 1)
                    unit.Life--;

                // A sapper disrupting a supply line is immobile.
                if (unit.IsDisruptingSupply)
                    unit.MovementPoints = 0;

                // Clear skip flag for new turn
                unit.IsSkippedThisTurn = false;

                // Process automated orders
                ProcessUnitOrders(unit);
            }

            // Process sapper building projects (once per player, not per unit)
            ProcessSapperBuilding(player);

            // Remove crashed/dead units after fuel consumption (once per player)
            RemoveDeadUnits(player);

            // Process structure healing (once per player)
            ProcessStructureHealing(player);

            // Process production queues (once per structure)
            foreach (var structure in player.Structures)
            {
                if (structure is Base baseStructure)
                {
                    baseStructure.Population += 1 + baseStructure.GrowthBonus; // bases grow 1/turn (+Housing)
                    ProcessProduction(baseStructure, player);
                }
                else if (structure is City city)
                {
                    city.Population += 2 + city.GrowthBonus; // cities grow 2/turn (+Housing)
                    ProcessProduction(city, player);
                }
                else if (structure is Mine mine)
                {
                    mine.Population += 0.5; // mines grow 0.5 populace/turn
                }
            }
        }

        // Process rehome-in-transit orders for all players
        foreach (var player in Players)
        {
            foreach (var order in player.RehomeTransitOrders.ToList())
            {
                order.TurnsRemaining--;

                if (order.TurnsRemaining <= 0)
                {
                    // Deliver units to destination (or nearest friendly structure if captured)
                    Structure dest = player.Structures.Contains(order.Destination)
                        ? order.Destination
                        : player.Structures.OfType<Base>().Cast<Structure>()
                              .Concat(player.Structures.OfType<City>())
                              .OrderBy(s => Math.Abs(s.Position.X - order.Destination.Position.X)
                                          + Math.Abs(s.Position.Y - order.Destination.Position.Y))
                              .FirstOrDefault();

                    if (dest != null)
                    {
                        foreach (var unit in order.Units)
                            DeliverRehomeUnit(unit, dest, player);

                        string unitWord = order.Units.Count == 1 ? "unit" : "units";
                        ProductionMessages.Enqueue(
                            $"♻ {order.Units.Count} {unitWord} arrived at {dest.GetName()} from {order.Source.GetName()}.");
                    }
                    else
                    {
                        // No base or city left to receive them — the convoy is lost.
                        // (Leaving them in player.Units with no tile made them invisible
                        // ghosts that blocked elimination forever.)
                        foreach (var unit in order.Units)
                        {
                            unit.Life = 0;
                            player.Units.Remove(unit);
                        }
                        ProductionMessages.Enqueue(
                            $"💀 {order.Units.Count} unit(s) in transit from {order.Source.GetName()} were lost — no friendly base remains.");
                    }

                    player.RehomeTransitOrders.Remove(order);
                }
                else
                {
                    int remaining = order.TurnsRemaining;
                    string turnWord = remaining == 1 ? "turn" : "turns";
                    string unitWord = order.Units.Count == 1 ? "unit" : "units";
                    ProductionMessages.Enqueue(
                        $"🚛 {order.Units.Count} {unitWord} in transit to {order.Destination.GetName()} — {remaining} {turnWord} remaining.");
                }
            }
        }

        // Move all orbiting and ASAT satellites once per full round
        foreach (var player in Players)
        {
            foreach (var unit in player.Units.ToList())
            {
                if (LaunchedThisRound.Contains(unit) || unit.Life <= 0) continue;   // just launched: it starts its orbit next round
                if (unit is Satellite aging && aging.Position.X >= 0 && !AgeSatellite(aging, player)) continue;   // came down
                if (unit is OrbitingSatellite orbitSat && orbitSat.Position.X >= 0)
                    MoveOrbitingSatellite(orbitSat, player);
                else if (unit is OrbitalStation station && station.Position.X >= 0)
                    MoveAlongOrbit(station, station.Orbit, player);
                else if (unit is ASATSatellite asatSat && asatSat.Position.X >= 0)
                    MoveASATSatellite(asatSat, player);
            }
        }

        // Check for ASAT intercepts after all satellite movement
        CheckASATIntercepts();
    }

    /// <summary>
    /// Takes a unit out of the game at its owner's wish, to stop paying for it (Upkeep).
    /// It goes the way a destroyed unit does, so storage places, cargo and orbit slots are
    /// released by the same code.
    /// </summary>
    public bool DisbandUnit(Unit unit)
    {
        Player owner = Players.FirstOrDefault(p => p.PlayerId == unit.OwnerId);
        if (owner == null || !owner.Units.Contains(unit)) return false;
        CancelAutomaticOrders(unit);
        unit.Life = 0;
        RemoveDeadUnits(owner);
        return true;
    }

    private void RemoveDeadUnits(Player player)
    {
        // Create a list of units to remove
        var unitsToRemove = player.Units.Where(u => u.Life <= 0).ToList();

        // Remove dead units
        foreach (var unit in unitsToRemove)
        {
            if (unit is OrbitingSatellite orbitingSatellite)
                player.UnregisterOrbitingSatellite(orbitingSatellite.Orbit);

            // Remove from tile
            if (unit.Position.X >= 0 && unit.Position.Y >= 0)
            {
                var tile = Map.GetTile(unit.Position);
                tile.Units.Remove(unit);
            }

            // Remove from player's unit list
            player.Units.Remove(unit);

            // Off the shuttle it rode or the station it was docked at: those lists are saved as references, so a
            // disbanded passenger left on one would still be loaded, counted and landed
            if (unit.CarriedBy is Shuttle rode && unit is LandUnit rider) rode.Cargo.Remove(rider);
            if (unit.CarriedBy is OrbitalStation dockedAt && unit is Shuttle dockedShuttle) dockedAt.Docked.Remove(dockedShuttle);

            // Remove from any structure storage list (hangar, barracks, motor pool,
            // shipyard) — a dead unit left in one permanently occupies a slot.
            foreach (var structure in player.Structures)
            {
                if (structure is Base b)
                {
                    if (unit is AirUnit a) b.Airport.Remove(a);
                    if (unit is LandUnit l) b.Barracks.Remove(l);
                    if (unit is SeaUnit s) b.Shipyard.Remove(s);
                    b.MotorPool.Remove(unit);
                }
                else if (structure is City c)
                {
                    if (unit is AirUnit a) c.Airport.Remove(a);
                    if (unit is LandUnit l) c.Barracks.Remove(l);
                    c.MotorPool.Remove(unit);
                }
            }

            // Aircraft docked on a carrier (HomeBaseId == -2)
            if (unit is AirUnit docked && docked.HomeBaseId == -2)
            {
                foreach (var carrier in player.Units.OfType<Carrier>())
                    carrier.DockedAircraft.Remove(docked);
            }

            // A sunk carrier takes its docked aircraft down with it
            if (unit is Carrier sunk)
            {
                foreach (var plane in sunk.DockedAircraft.ToList())
                {
                    plane.Life = 0;
                    player.Units.Remove(plane);
                    ProductionMessages.Enqueue($"💀 {plane.GetName()} lost with the carrier.");
                }
                sunk.DockedAircraft.Clear();
            }
        }

        // Passengers of anything that just sank (transports, and carriers whose aircraft
        // were docked through CarriedBy)
        PurgeLostCargo();
    }

    // When a base/city changes hands its garrison does not come along: the stored
    // units are destroyed and removed from the old owner's roster. Without this the
    // captor's panel lists enemy-owned units it can deploy, and the old owner keeps
    // ghost units that block elimination forever.
    public void ClearGarrisonOnCapture(Structure captured, Player? oldOwner)
    {
        IEnumerable<Unit> stored = captured switch
        {
            Base b => b.Airport.Cast<Unit>().Concat(b.Barracks).Concat(b.MotorPool).Concat(b.Shipyard),
            City c => c.Airport.Cast<Unit>().Concat(c.Barracks).Concat(c.MotorPool),
            _ => Enumerable.Empty<Unit>()
        };

        foreach (var unit in stored.ToList())
        {
            unit.Life = 0;
            oldOwner?.Units.Remove(unit);
        }

        if (captured is Base cb)
        {
            cb.Airport.Clear(); cb.Barracks.Clear(); cb.MotorPool.Clear(); cb.Shipyard.Clear();
            cb.ProductionQueue.Clear();
            cb.CurrentProductionProgress = 0;   // the old owner's half-built unit does not pass to the captor
            cb.UnitsBeingRepaired.Clear();
        }
        else if (captured is City cc)
        {
            cc.Airport.Clear(); cc.Barracks.Clear(); cc.MotorPool.Clear();
            cc.ProductionQueue.Clear();
            cc.CurrentProductionProgress = 0;
            cc.UnitsBeingRepaired.Clear();
        }
    }

    // Drop any queued automatic order for a unit — used when it is parked, landed,
    // or otherwise taken off the map so a stale order can't run against (-1,-1).
    /// <summary>
    /// True while a unit has standing orders that move it by themselves: a waypoint, a
    /// patrol, a return to base or a bombing run.
    /// </summary>
    public bool HasPlannedRoute(Unit unit) =>
        IsOnPatrol(unit) || AutomaticOrdersQueue.Any(o => ReferenceEquals(o.Unit, unit));

    // A patrol is kept on the unit itself (CurrentOrders), not in the automatic order queue
    public static bool IsOnPatrol(Unit unit) =>
        unit.CurrentOrders != null && unit.CurrentOrders.Type == OrderType.Patrol && unit.CurrentOrders.PatrolWaypoints.Count > 0;

    /// <summary>
    /// The units "Next Unit" steps through, in order. A unit on a planned route has already
    /// been told what to do: it has moved as far as it can this turn and whatever movement
    /// it has left is not enough for its next step. So units still waiting for an order
    /// come first, and the ones on a route are offered only when no others are left.
    /// </summary>
    public List<Unit> UnitsToVisit(Player player)
    {
        List<Unit> movable = player.Units
            .Where(u => u.Position.X >= 0 && u.MovementPoints > 0 && !u.IsSkippedThisTurn && !u.IsAsleep)
            .ToList();
        List<Unit> waiting = movable.Where(u => !HasPlannedRoute(u)).ToList();
        return waiting.Count > 0 ? waiting : movable;
    }

    public void CancelAutomaticOrders(Unit unit)
    {
        if (AutomaticOrdersQueue.Count == 0) return;
        var keep = AutomaticOrdersQueue.Where(o => o.Unit.UnitId != unit.UnitId).ToList();
        AutomaticOrdersQueue = new Queue<AutomaticOrder>(keep);
    }
    private void MoveOrbitingSatellite(OrbitingSatellite satellite, Player player) => MoveAlongOrbit(satellite, satellite.Orbit, player);

    // OrbitingSatellite.StepsPerRound tiles along an orbit, each step recorded for the window's replay. (It used to
    // sleep 100 ms here "for visual tracking", which only froze the whole game while nothing was drawn.) Takes the
    // orbit rather than an OrbitingSatellite so the orbital station, which must not hold one of the four orbit slots,
    // moves by the same step.
    private void MoveAlongOrbit(Satellite satellite, OrbitType orbit, Player player)
    {
        for (int step = 0; step < OrbitingSatellite.StepsPerRound; step++)
        {
            TilePosition from = satellite.Position;
            Map.GetTile(from).Units.Remove(satellite);
            TilePosition to = OrbitingSatellite.NextOnOrbit(orbit, from, Map);
            satellite.Position = to;
            Map.GetTile(to).Units.Add(satellite);
            SatelliteMoves.Add((satellite, from, to));
            if (ReachedTarget(satellite)) return;
        }
        player.UpdateVision(Map);
    }

    private void MoveASATSatellite(ASATSatellite satellite, Player player)
    {
        TilePosition from = satellite.Position;
        Map.GetTile(from).Units.Remove(satellite);
        var nextPos = satellite.GetNextOrbitPosition(Map);
        satellite.Position = nextPos;
        Map.GetTile(nextPos).Units.Add(satellite);
        SatelliteMoves.Add((satellite, from, nextPos));
        if (ReachedTarget(satellite)) return;
        player.UpdateVision(Map);
    }

    private void CheckASATIntercepts()
    {
        var kills = new List<(ASATSatellite asat, Unit target)>();

        foreach (var attackerPlayer in Players)
        {
            foreach (var asat in attackerPlayer.Units.OfType<ASATSatellite>().Where(s => s.Position.X >= 0).ToList())
            {
                if (asat.Life <= 0) continue;
                foreach (var targetPlayer in Players)
                {
                    if (targetPlayer.PlayerId == attackerPlayer.PlayerId) continue;
                    // An ASAT goes after any satellite in reach on its own, with nobody to ask: it passes over those of a
                    // power its owner feels friendly towards, as the AI never attacks one (Relations)
                    if (Relations.IsFriendly(attackerPlayer, targetPlayer)) continue;
                    foreach (var enemySat in targetPlayer.Units.Where(u => u is Satellite && u.Position.X >= 0).ToList())
                    {
                        if (enemySat.Life <= 0) continue;
                        int dist = Math.Abs(asat.Position.X - enemySat.Position.X) +
                                   Math.Abs(asat.Position.Y - enemySat.Position.Y);
                        if (dist <= ASATSatellite.InterceptRange)
                        {
                            kills.Add((asat, enemySat));
                            asat.Life = 0;
                            enemySat.Life = 0;
                            break;
                        }
                    }
                    if (asat.Life <= 0) break;
                }
            }
        }

        foreach (var (asat, target) in kills)
        {
            PendingASATKills.Enqueue((asat.Position, target.Position, asat.OwnerId, target.OwnerId));
            Relations.Attacked(this, asat.OwnerId, target.OwnerId);
            // A station shot down takes its shuttles and troops with it (counted before the clean-up removes them).
            // A fall is already news (Crash); this is the other way a station is lost, and as much the world's news.
            if (target is OrbitalStation station)
                Report(new NewsEvent
                {
                    Kind = NewsKind.StationLost, ActorId = asat.OwnerId, SubjectId = target.OwnerId, SubjectUnit = station.DisplayName,
                    Aboard = station.Docked.Sum(s => s.Cargo.Count)
                });
        }

        foreach (var player in Players)
            RemoveDeadUnits(player);
    }

    private void CheckSentryUnits(Player player)
    {
        foreach (var unit in player.Units)
        {
            // Only sentry units auto-wake; sleeping units stay asleep regardless
            if (!unit.IsOnSentry) continue;

            // Stored units are off-map — GetTilesInRadius((-1,-1)) would return real
            // tiles near the origin and wake them on enemies they can't see
            if (unit.Position.X < 0 || unit.Position.Y < 0) continue;

            int visionRange = GetUnitVisionRange(unit);
            var tilesInVision = Map.GetTilesInRadius(unit.Position, visionRange);

            foreach (var tile in tilesInVision)
            {
                // A submerged submarine nobody has detected wakes no one, nor does an ally (who may share the square)
                // A neutral's garrison never moves or attacks: a sentry on a neutral border would otherwise wake every round
                var enemyUnits = tile.Units.Where(u => u.OwnerId != player.PlayerId && !IsHiddenFrom(u, player.PlayerId)
                                                      && !Relations.Allied(this, player.PlayerId, u.OwnerId) && !IsNeutralOwner(u.OwnerId)).ToList();
                if (enemyUnits.Count > 0 && Map.HasLineOfSight(unit.Position, tile.Position))
                {
                    unit.WakeUp();
                    break;
                }
            }
        }
    }

    // Delegates to the owner's own measure (Player.VisionRangeOf: the canonical table, plus a comms satellite's
    // extra square) so sentry wake-ups and fog of war can never disagree about what a unit can see.
    private int GetUnitVisionRange(Unit unit) =>
        Players.FirstOrDefault(p => p.PlayerId == unit.OwnerId)?.VisionRangeOf(unit) ?? Player.GetUnitVisionRange(unit);

    private void ProcessUnitOrders(Unit unit)
    {
        if (unit.CurrentOrders.Type == OrderType.Patrol &&
            unit.CurrentOrders.PatrolWaypoints.Count > 0)
        {
            ProcessPatrolOrder(unit);
        }
        else if (unit is Bomber bomber &&
                 unit.CurrentOrders.Type == OrderType.BombingRun)
        {
            // Process bomber movement along flight path
        }
    }

    private void ProcessPatrolOrder(Unit unit)
    {
        var waypoints = unit.CurrentOrders.PatrolWaypoints;

        // For aircraft at base, take off and start patrol
        if (unit is AirUnit airUnit && airUnit.HomeBaseId != -1)
        {
            Structure homeBase = null;
            foreach (var structure in Players[unit.OwnerId].Structures)
            {
                if (structure.StructureId == airUnit.HomeBaseId)
                {
                    homeBase = structure;
                    break;
                }
            }

            if (homeBase != null)
            {
                if (homeBase is Base baseStructure)
                {
                    baseStructure.Airport.Remove(airUnit);
                }
                else if (homeBase is City city)
                {
                    city.Airport.Remove(airUnit);
                }

                var adjacentPos = FindAdjacentEmptyTile(homeBase.Position);
                if (adjacentPos.X != -1)
                {
                    airUnit.Position = adjacentPos;
                    airUnit.HomeBaseId = -1;
                    airUnit.Fuel = airUnit.MaxFuel;

                    var tile = Map.GetTile(adjacentPos);
                    tile.Units.Add(airUnit);

                    return;
                }
            }
        }

        // Check if unit is at base position and should land
        if (unit is AirUnit patrolAircraft && patrolAircraft.HomeBaseId == -1)
        {
            // Check if current position is a base
            var currentTile = Map.GetTile(unit.Position);
            if (currentTile.Structure != null &&
                currentTile.Structure.OwnerId == unit.OwnerId &&
                (currentTile.Structure is Base || currentTile.Structure is City))
            {
                // We're at a base - check if this is the patrol start base
                if (currentTile.Structure.Position.Equals(waypoints[0]))
                {
                    // Land and refuel
                    if (currentTile.Structure is Base baseStructure &&
                        baseStructure.Airport.Count < Base.MAX_AIRPORT_CAPACITY)
                    {
                        currentTile.Units.Remove(patrolAircraft);

                        baseStructure.Airport.Add(patrolAircraft);
                        patrolAircraft.HomeBaseId = baseStructure.StructureId;
                        patrolAircraft.Fuel = patrolAircraft.MaxFuel;

                        // Next turn will take off and restart patrol
                        return;
                    }
                    else if (currentTile.Structure is City cityStructure &&
                             cityStructure.Airport.Count < City.MAX_AIRPORT_CAPACITY)
                    {
                        currentTile.Units.Remove(patrolAircraft);

                        cityStructure.Airport.Add(patrolAircraft);
                        patrolAircraft.HomeBaseId = cityStructure.StructureId;
                        patrolAircraft.Fuel = patrolAircraft.MaxFuel;

                        return;
                    }
                }
            }
        }

        // Find current position in patrol route
        int currentIndex = -1;
        int closestDistance = int.MaxValue;

        for (int i = 0; i < waypoints.Count; i++)
        {
            int distance = Math.Abs(unit.Position.X - waypoints[i].X) +
                          Math.Abs(unit.Position.Y - waypoints[i].Y);

            if (distance == 0)
            {
                currentIndex = i;
                break;
            }
            else if (distance < closestDistance)
            {
                closestDistance = distance;
                currentIndex = i;
            }
        }

        // Determine next waypoint in sequence
        int nextIndex = currentIndex + 1;

        // If at the end of the patrol route, loop back to start
        if (nextIndex >= waypoints.Count)
        {
            nextIndex = 0;
        }

        TilePosition nextWaypoint = waypoints[nextIndex];

        // Check for enemies in vision range before moving
        if (EnemiesInVision(unit, Players[unit.OwnerId]).Count > 0)   // legacy patrol: nothing in the window sets it
        {
            unit.WakeUp();
            unit.CurrentOrders.Type = OrderType.None;
            unit.CurrentOrders.PatrolWaypoints.Clear();
            return;
        }

        // Calculate path to next waypoint
        var path = Map.FindPath(unit.Position, nextWaypoint, unit);

        if (path.Count > 1)
        {
            double movementLeft = unit.MovementPoints;
            int stepIndex = 1;

            while (stepIndex < path.Count && movementLeft >= 0.5)
            {
                var nextTile = Map.GetTile(path[stepIndex]);
                double cost = nextTile.GetMovementCost(unit);

                if (cost <= movementLeft && nextTile.CanUnitEnter(unit))
                {
                    var oldTile = Map.GetTile(unit.Position);
                    oldTile.Units.Remove(unit);

                    unit.Position = path[stepIndex];
                    movementLeft -= cost;

                    nextTile.Units.Add(unit);

                    // After moving, check if we landed on base
                    if (unit is AirUnit movedAircraft && movedAircraft.HomeBaseId == -1)
                    {
                        var movedTile = Map.GetTile(unit.Position);
                        if (movedTile.Structure != null &&
                            movedTile.Structure.OwnerId == unit.OwnerId &&
                            movedTile.Structure.Position.Equals(waypoints[0]))
                        {
                            // Landed on base - will land next iteration
                            unit.MovementPoints = movementLeft;
                            return;
                        }
                    }

                    // Check for enemies after moving
                    if (EnemiesInVision(unit, Players[unit.OwnerId]).Count > 0)   // legacy patrol: nothing in the window sets it
                    {
                        unit.WakeUp();
                        unit.CurrentOrders.Type = OrderType.None;
                        unit.CurrentOrders.PatrolWaypoints.Clear();
                        break;
                    }

                    stepIndex++;
                }
                else
                {
                    break;
                }
            }

            unit.MovementPoints = movementLeft;
        }
    }

    private void ProcessProduction(Base baseStructure, Player player)
    {
        // Repairs must tick even when nothing is being built
        ProcessRepairs(baseStructure);

        if (baseStructure.ProductionQueue.Count == 0 || player.InDeficit)   // nothing is built while upkeep goes unpaid
            return;

        var currentOrder = baseStructure.ProductionQueue.Peek();
        baseStructure.CurrentProductionProgress += baseStructure.ProductionPointsPerTurn * (1 + baseStructure.ProductionBonus);

        if (baseStructure.CurrentProductionProgress >= currentOrder.TotalCost)
        {
            // A repair mission puts no unit on the map: it lifts off to a satellite
            if (currentOrder.UnitType == typeof(SatelliteRepairMission))
            {
                CompleteRepairMission(baseStructure, player);
                baseStructure.ProductionQueue.Dequeue();
                baseStructure.CurrentProductionProgress =
                    LeftoverProduction(baseStructure.CurrentProductionProgress, currentOrder, baseStructure.ProductionQueue.Count);
                return;
            }

            // Production complete - resources were already paid when queued
            var unit = CreateUnit(currentOrder.UnitType, baseStructure.Position, player.PlayerId);
            unit.HomeStructureId = baseStructure.StructureId;
            player.Units.Add(unit);
            NoteDelivery(unit, player);
            RecordLaunch(unit, baseStructure, player);

            // Handle satellite orbit type registration and message
            if (currentOrder is SatelliteProductionOrder satOrder && unit is OrbitingSatellite orbitSat)
            {
                orbitSat.Orbit = satOrder.OrbitType;
                player.RegisterOrbitingSatellite(satOrder.OrbitType);

                string orbitName = satOrder.OrbitType switch
                {
                    OrbitType.Horizontal => "Horizontal",
                    OrbitType.Vertical => "Vertical",
                    OrbitType.RightDiagonal => "Right Diagonal",
                    OrbitType.LeftDiagonal => "Left Diagonal",
                    _ => "Unknown"
                };
                ProductionMessages.Enqueue($"🛰️ Orbiting Satellite launched! ({orbitName} orbit)");
            }
            else if (unit is OrbitalStation station)
            {
                // The orbit chosen with the order, never registered: the four orbit slots are the orbiting
                // satellites', and a station must not stop its owner putting one there
                if (currentOrder is SatelliteProductionOrder stationOrder) station.Orbit = stationOrder.OrbitType;
                ProductionMessages.Enqueue($"🛰️ Orbital Station launched! ({OrbitName(station.Orbit)} orbit)");
            }
            else if (unit is Satellite { HoldsStation: true } holding)
            {
                // Set to invalid position so it's not rendered yet: its owner chooses its station (a missile defence
                // satellite as much as a geosynchronous one)
                holding.Position = new TilePosition(-1, -1);
            }
            else if (unit is ASATSatellite)
            {
                ProductionMessages.Enqueue($"🛰️ ASAT Satellite launched into polar orbit!");
            }

            // Place unit in appropriate storage (check capacity)
            bool placed = false;

            // Orbiting satellites auto-deploy adjacent to base
            if (unit is OrbitingSatellite || unit is OrbitalStation)   // a station also goes up beside its site and follows its orbit from there
            {
                var adjacentPos = FindAdjacentEmptyTile(baseStructure.Position);
                if (adjacentPos.X != -1)
                {
                    unit.Position = adjacentPos;
                    var tile = Map.GetTile(adjacentPos);
                    tile.Units.Add(unit);
                    placed = true;
                }
            }
            else if (unit is ASATSatellite asatNew)
            {
                var adjacentPos = FindAdjacentEmptyTile(baseStructure.Position);
                if (adjacentPos.X != -1)
                {
                    asatNew.Position = adjacentPos;
                    Map.GetTile(adjacentPos).Units.Add(asatNew);
                    placed = true;
                }
            }
            // Satellites that hold station need their owner to select the location
            else if (unit is Satellite { HoldsStation: true })
            {
                // DO NOT PLACE ON MAP - user will select location
                // Position already set to (-1, -1)
                placed = true;
            }
            else if (unit is AirUnit airUnit)
            {
                if (baseStructure.Airport.Count < Base.MAX_AIRPORT_CAPACITY)
                {
                    baseStructure.Airport.Add(airUnit);
                    airUnit.HomeBaseId = baseStructure.StructureId;
                    placed = true;
                }
            }
            else if (unit is SeaUnit seaUnit)
            {
                if (baseStructure.Shipyard.Count < Base.MAX_SHIPYARD_CAPACITY)
                {
                    baseStructure.Shipyard.Add(seaUnit);
                    placed = true;
                }
            }
            else if (unit is Tank || unit is Artillery || unit is AntiAircraft || LeavesOnlyByLaunch(unit))   // a shuttle or an ICBM waits in the motor pool for its launch
            {
                baseStructure.MotorPool.Add(unit);
                placed = true;
            }
            else if (unit is Army || unit is Sapper || unit is Spy || unit is Miner)
            {
                if (baseStructure.Barracks.Count < Base.MAX_BARRACKS_CAPACITY)
                {
                    baseStructure.Barracks.Add(unit as LandUnit);
                    placed = true;
                }
            }

            // Mark storage units as off-map so they can't be accidentally moved
            if (placed && !(unit is OrbitingSatellite) && !(unit is ASATSatellite) && !(unit is OrbitalStation))
                unit.Position = new TilePosition(-1, -1);

            // If couldn't place in storage, put on adjacent tile
            if (!placed)
            {
                var adjacentPos = FindAdjacentEmptyTile(baseStructure.Position, unit);
                if (adjacentPos.X != -1)
                {
                    unit.Position = adjacentPos;
                    var tile = Map.GetTile(adjacentPos);
                    tile.Units.Add(unit);
                }
                else
                {
                    // No space at all - unit is lost
                    player.Units.Remove(unit);
                    if (unit is OrbitingSatellite lostSat)
                        player.UnregisterOrbitingSatellite(lostSat.Orbit); // free the orbit slot again
                    ProductionMessages.Enqueue($"⚠️ {currentOrder.DisplayName} at {baseStructure.GetName()} was lost — storage full and no open adjacent tile!");
                }
            }

            // Remove from queue; what was produced beyond the cost goes to the next item
            baseStructure.ProductionQueue.Dequeue();
            baseStructure.CurrentProductionProgress =
                LeftoverProduction(baseStructure.CurrentProductionProgress, currentOrder, baseStructure.ProductionQueue.Count);
        }
    }

    private void ProcessProduction(City city, Player player)
    {
        // Repairs must tick even when nothing is being built
        ProcessRepairs(city);

        if (city.ProductionQueue.Count == 0 || player.InDeficit)   // nothing is built while upkeep goes unpaid
            return;

        var currentOrder = city.ProductionQueue.Peek();
        city.CurrentProductionProgress += city.ProductionPointsPerTurn * (1 + city.ProductionBonus);

        if (city.CurrentProductionProgress >= currentOrder.TotalCost)
        {
            // A repair mission puts no unit on the map: it lifts off to a satellite
            if (currentOrder.UnitType == typeof(SatelliteRepairMission))
            {
                CompleteRepairMission(city, player);
                city.ProductionQueue.Dequeue();
                city.CurrentProductionProgress =
                    LeftoverProduction(city.CurrentProductionProgress, currentOrder, city.ProductionQueue.Count);
                return;
            }

            // Production complete - resources were already paid when queued
            var unit = CreateUnit(currentOrder.UnitType, city.Position, player.PlayerId);
            unit.HomeStructureId = city.StructureId;
            player.Units.Add(unit);
            NoteDelivery(unit, player);
            RecordLaunch(unit, city, player);

            // Handle satellite orbit type registration and message
            if (currentOrder is SatelliteProductionOrder satOrder && unit is OrbitingSatellite orbitSat)
            {
                orbitSat.Orbit = satOrder.OrbitType;
                player.RegisterOrbitingSatellite(satOrder.OrbitType);

                string orbitName = satOrder.OrbitType switch
                {
                    OrbitType.Horizontal => "Horizontal",
                    OrbitType.Vertical => "Vertical",
                    OrbitType.RightDiagonal => "Right Diagonal",
                    OrbitType.LeftDiagonal => "Left Diagonal",
                    _ => "Unknown"
                };
                ProductionMessages.Enqueue($"🛰️ Orbiting Satellite launched! ({orbitName} orbit)");
            }
            else if (unit is OrbitalStation station)
            {
                // The orbit chosen with the order, never registered: the four orbit slots are the orbiting
                // satellites', and a station must not stop its owner putting one there
                if (currentOrder is SatelliteProductionOrder stationOrder) station.Orbit = stationOrder.OrbitType;
                ProductionMessages.Enqueue($"🛰️ Orbital Station launched! ({OrbitName(station.Orbit)} orbit)");
            }
            else if (unit is Satellite { HoldsStation: true } holding)
            {
                // Set to invalid position so it's not rendered yet: its owner chooses its station (a missile defence
                // satellite as much as a geosynchronous one)
                holding.Position = new TilePosition(-1, -1);
            }
            else if (unit is ASATSatellite)
            {
                ProductionMessages.Enqueue($"🛰️ ASAT Satellite launched into polar orbit!");
            }

            // Place unit in appropriate storage (check capacity)
            bool placed = false;

            // Orbiting satellites auto-deploy adjacent to city
            if (unit is OrbitingSatellite || unit is OrbitalStation)   // a station also goes up beside its site and follows its orbit from there
            {
                var adjacentPos = FindAdjacentEmptyTile(city.Position);
                if (adjacentPos.X != -1)
                {
                    unit.Position = adjacentPos;
                    var tile = Map.GetTile(adjacentPos);
                    tile.Units.Add(unit);
                    placed = true;
                }
            }
            else if (unit is ASATSatellite asatNew)
            {
                var adjacentPos = FindAdjacentEmptyTile(city.Position);
                if (adjacentPos.X != -1)
                {
                    asatNew.Position = adjacentPos;
                    Map.GetTile(adjacentPos).Units.Add(asatNew);
                    placed = true;
                }
            }
            // Satellites that hold station need their owner to select the location
            else if (unit is Satellite { HoldsStation: true })
            {
                // DO NOT PLACE ON MAP - user will select location
                // Position already set to (-1, -1)
                placed = true;
            }
            else if (unit is AirUnit airUnit)
            {
                if (city.Airport.Count < City.MAX_AIRPORT_CAPACITY)
                {
                    city.Airport.Add(airUnit);
                    airUnit.HomeBaseId = city.StructureId;
                    placed = true;
                }
            }
            else if (unit is Tank || unit is Artillery || unit is AntiAircraft || LeavesOnlyByLaunch(unit))   // a shuttle or an ICBM waits in the motor pool for its launch
            {
                city.MotorPool.Add(unit);
                placed = true;
            }
            else if (unit is Army || unit is Sapper || unit is Spy || unit is Miner)
            {
                if (city.Barracks.Count < City.MAX_BARRACKS_CAPACITY)
                {
                    city.Barracks.Add(unit as LandUnit);
                    placed = true;
                }
            }

            // Mark storage units as off-map so they can't be accidentally moved
            if (placed && !(unit is OrbitingSatellite) && !(unit is ASATSatellite) && !(unit is OrbitalStation))
                unit.Position = new TilePosition(-1, -1);

            // If couldn't place in storage, put on adjacent tile
            if (!placed)
            {
                var adjacentPos = FindAdjacentEmptyTile(city.Position, unit);
                if (adjacentPos.X != -1)
                {
                    unit.Position = adjacentPos;
                    var tile = Map.GetTile(adjacentPos);
                    tile.Units.Add(unit);
                }
                else
                {
                    // No space at all - unit is lost
                    player.Units.Remove(unit);
                    if (unit is OrbitingSatellite lostSat)
                        player.UnregisterOrbitingSatellite(lostSat.Orbit); // free the orbit slot again
                    ProductionMessages.Enqueue($"⚠️ {currentOrder.DisplayName} at {city.GetName()} was lost — storage full and no open adjacent tile!");
                }
            }

            // Remove from queue; what was produced beyond the cost goes to the next item
            city.ProductionQueue.Dequeue();
            city.CurrentProductionProgress =
                LeftoverProduction(city.CurrentProductionProgress, currentOrder, city.ProductionQueue.Count);
        }
    }

    /// <summary>
    /// The production points left over when an item completes. They used to be thrown
    /// away: a city making 8 a turn spends 24 on a 20-point Army, and the extra 4 was lost
    /// every time. They now count toward the next item in the queue. With nothing queued
    /// there is nothing to put them toward, so they are dropped rather than banked.
    /// </summary>
    private static double LeftoverProduction(double progress, UnitProductionOrder completed, int stillQueued) =>
        stillQueued > 0 ? Math.Max(0, progress - completed.TotalCost) : 0;

    private void ProcessRepairs(Base baseStructure)
    {
        var completedRepairs = new List<Unit>();

        foreach (var kvp in baseStructure.UnitsBeingRepaired.ToList())
        {
            var unit = kvp.Key;
            if (unit.IsUnpaid) continue;   // no repairs for a unit that is not being paid for
            var turnsRemaining = kvp.Value - 1;

            if (turnsRemaining <= 0)
            {
                // Repair complete
                unit.Life = unit.MaxLife;
                completedRepairs.Add(unit);
            }
            else
            {
                baseStructure.UnitsBeingRepaired[unit] = turnsRemaining;
            }
        }

        foreach (var unit in completedRepairs)
        {
            baseStructure.UnitsBeingRepaired.Remove(unit);
        }
    }

    private void ProcessRepairs(City city)
    {
        var completedRepairs = new List<Unit>();

        foreach (var kvp in city.UnitsBeingRepaired.ToList())
        {
            var unit = kvp.Key;
            if (unit.IsUnpaid) continue;   // no repairs for a unit that is not being paid for
            var turnsRemaining = kvp.Value - 1;

            if (turnsRemaining <= 0)
            {
                // Repair complete
                unit.Life = unit.MaxLife;
                completedRepairs.Add(unit);
            }
            else
            {
                city.UnitsBeingRepaired[unit] = turnsRemaining;
            }
        }

        foreach (var unit in completedRepairs)
        {
            city.UnitsBeingRepaired.Remove(unit);
        }
    }

    public TilePosition FindAdjacentEmptyTile(TilePosition centerPos, Unit unitToPlace = null)
    {
        int[] dx = { -1, 0, 1, 0, -1, 1, -1, 1 };
        int[] dy = { 0, 1, 0, -1, -1, -1, 1, 1 };

        for (int i = 0; i < 8; i++)
        {
            var pos = new TilePosition(centerPos.X + dx[i], centerPos.Y + dy[i]);

            if (Map.IsValidPosition(pos))
            {
                var tile = Map.GetTile(pos);

                if (tile.Units.Count == 0 && tile.Structure == null &&
                    (unitToPlace == null || tile.CanUnitEnter(unitToPlace)))
                {
                    return pos;
                }
            }
        }

        return new TilePosition(-1, -1);
    }

    // The one allocator for unit ids. Every unit created outside CreateUnit (starting
    // forces, conscripts, miners built at a mine, debug spawns) must take its id from
    // here: automatic orders are keyed on UnitId, so units left at the default 0
    // cancelled each other's waypoints.
    public int NextUnitId() => nextUnitId++;

    // ───────────────────────── Submarines ─────────────────────────

    /// <summary>How close an enemy destroyer must be to hear a submerged submarine.</summary>
    public const int SonarRange = 2;

    /// <summary>
    /// Takes a submarine under. It needs air left: a boat that has just been forced up
    /// cannot go straight back down, it has to begin a round on the surface first.
    /// </summary>
    public bool Submerge(Submarine submarine, out string reason)
    {
        reason = null;
        if (submarine.IsSubmerged) return true;
        if (submarine.Position.X < 0 || submarine.CarriedBy != null) reason = "A submarine in port cannot submerge.";
        else if (submarine.AirLeft <= 0) reason = "No air left. The submarine must begin a round on the surface before it can dive again.";
        if (reason != null) return false;
        submarine.IsSubmerged = true;
        return true;
    }

    public void Surface(Submarine submarine) => submarine.IsSubmerged = false;

    // Once a round, before movement is restored.
    private void TickSubmarine(Submarine submarine, Player owner)
    {
        bool atSea = submarine.Position.X >= 0 && Map.GetTile(submarine.Position).Units.Contains(submarine);
        if (!atSea)
        {
            submarine.IsSubmerged = false;          // in a shipyard
            submarine.AirLeft = Submarine.MaxAir;
            return;
        }
        if (!submarine.IsSubmerged)
        {
            submarine.AirLeft = Submarine.MaxAir;   // a round begun on the surface refills the air
            return;
        }
        submarine.AirLeft--;
        if (submarine.AirLeft <= 0)
        {
            submarine.AirLeft = 0;
            submarine.IsSubmerged = false;
            if (!owner.IsAI)
                ProductionMessages.Enqueue($"⚠ Submarine at ({submarine.Position.X},{submarine.Position.Y}) is out of air and has surfaced.");
        }
    }

    /// <summary>
    /// Whether a player knows where a submerged enemy submarine is: one of their units or
    /// structures is next to it, or one of their destroyers is within sonar range.
    /// </summary>
    public bool IsSubmarineDetected(Submarine submarine, int viewerId)
    {
        Player viewer = Players.FirstOrDefault(p => p.PlayerId == viewerId);
        if (viewer == null) return false;

        int Distance(TilePosition other) =>
            Math.Max(Math.Abs(other.X - submarine.Position.X), Math.Abs(other.Y - submarine.Position.Y));

        foreach (Unit unit in viewer.Units)
        {
            if (unit.Position.X < 0 || unit is Satellite) continue;
            int distance = Distance(unit.Position);
            if (distance > SonarRange) continue;
            if (!Map.GetTile(unit.Position).Units.Contains(unit)) continue;   // stored, not on the map
            if (distance <= 1 || unit is Destroyer) return true;
        }
        foreach (Structure structure in viewer.Structures)
            if (!(structure is Mine) && Distance(structure.Position) <= 1) return true;
        return false;
    }

    /// <summary>
    /// True for an enemy unit this player must not be shown and whose presence their units
    /// must not act on: a submerged submarine they have not detected. Every place that
    /// looks for enemy units on a tile on behalf of a player asks this.
    /// </summary>
    public bool IsHiddenFrom(Unit unit, int viewerId) =>
        unit.OwnerId != viewerId && unit is Submarine { IsSubmerged: true } submarine && !IsSubmarineDetected(submarine, viewerId);

    // ───────────────────────── Who may attack whom ─────────────────────────

    /// <summary>
    /// Whether one unit may attack another at all, apart from range and movement. The
    /// player's attack, the odds card, the AI and a bomber's strike all ask this, so the
    /// rule cannot differ between them.
    /// </summary>
    public bool CanAttack(Unit attacker, Unit defender, out string reason)
    {
        reason = null;
        if (attacker.Attack <= 0)
            reason = $"{attacker.GetName()} is unarmed and cannot attack.";
        else if (defender is Satellite)
            reason = "Satellites can only be destroyed by an ASAT.";
        else if (defender is Submarine { IsSubmerged: true } && !(attacker is SeaUnit))
            reason = "Only ships can attack a submerged submarine.";
        else if (attacker is Submarine && !(defender is SeaUnit))
            reason = "A submarine's torpedoes only work against ships.";
        return reason == null;
    }

    /// <summary>Whether a unit may attack a base, city or mine at all.</summary>
    public bool CanAttackStructure(Unit attacker, out string reason)
    {
        reason = null;
        if (attacker.Attack <= 0)
            reason = $"{attacker.GetName()} is unarmed and cannot attack.";
        else if (attacker is Submarine)
            reason = "A submarine's torpedoes only work against ships.";
        return reason == null;
    }

    // Toughness as it counts in a fight: a patrol boat caught in open ocean is easier to sink.
    private double FightingToughness(Unit unit, TilePosition at)
    {
        Tile tile = Map.GetTile(at);
        if (unit is PatrolBoat && tile != null && tile.Terrain == TerrainType.Ocean)
            return unit.Defense * PatrolBoat.DeepWaterToughness;
        return unit.Defense;
    }

    /// <summary>
    /// The next unit and structure ids to hand out. Only a saved game reads or sets these:
    /// a loaded game must carry on numbering where the saved one stopped, or a new unit
    /// would share an id with an old one.
    /// </summary>
    internal (int NextUnit, int NextStructure) IdCounters
    {
        get => (nextUnitId, nextStructureId);
        set => (nextUnitId, nextStructureId) = value;
    }

    private Unit CreateUnit(Type unitType, TilePosition position, int ownerId)
    {
        var unit = (Unit)Activator.CreateInstance(unitType);
        unit.UnitId = NextUnitId();
        unit.Position = position;
        unit.OwnerId = ownerId;
        ApplyMilitaryUpgrades(unit, ownerId);
        return unit;
    }

    // Apply the owner's Military upgrades (extra HP) to a newly created unit.
    public void ApplyMilitaryUpgrades(Unit unit, int ownerId)
    {
        var owner = Players.FirstOrDefault(p => p.PlayerId == ownerId);
        if (owner == null) return;
        if (unit is Army && owner.ArmyHealthBonus > 0)
        {
            unit.MaxLife += owner.ArmyHealthBonus;
            unit.Life = unit.MaxLife;
        }
        else if (unit is Tank && owner.TankHealthBonus > 0)
        {
            unit.MaxLife += owner.TankHealthBonus;
            unit.Life = unit.MaxLife;
        }
    }

    public Structure CreateStructure(Type structureType, TilePosition position, int ownerId)
    {
        var structure = (Structure)Activator.CreateInstance(structureType);
        structure.StructureId = nextStructureId++;
        structure.Position = position;
        structure.OwnerId = ownerId;

        var owner = Players.FirstOrDefault(p => p.PlayerId == ownerId);

        if (structureType == typeof(City))
        {
            // Cities get a commander-themed name
            if (owner != null)
                structure.CustomName = EmpireGame.Services.CommanderCityNames.NextCityName(owner);
        }
        else if (structureType == typeof(Base))
        {
            // Bases: "Base (X,Y), <nearest city> Command"
            structure.CustomName = GenerateBaseName(position);
        }

        return structure;
    }

    /// <summary>
    /// Generates a base name from its map coordinates and the nearest city on the map.
    /// Format: "Base (X,Y), <city> Command"
    /// </summary>
    public string GenerateBaseName(TilePosition position)
    {
        string nearestCityName = null;
        int bestDist = int.MaxValue;

        foreach (var player in Players)
            foreach (var s in player.Structures)
                if (s is City city && !string.IsNullOrWhiteSpace(city.CustomName))
                {
                    int d = Math.Abs(s.Position.X - position.X) + Math.Abs(s.Position.Y - position.Y);
                    if (d < bestDist) { bestDist = d; nearestCityName = city.CustomName; }
                }

        // Also check unowned cities on the map
        for (int x = 0; x < Map.Width; x++)
            for (int y = 0; y < Map.Height; y++)
            {
                var tile = Map.GetTile(new TilePosition(x, y));
                if (tile.Structure is City c && !string.IsNullOrWhiteSpace(c.CustomName))
                {
                    int d = Math.Abs(x - position.X) + Math.Abs(y - position.Y);
                    if (d < bestDist) { bestDist = d; nearestCityName = c.CustomName; }
                }
            }

        string cityPart = nearestCityName != null ? $", {nearestCityName} Command" : "";
        return $"Base ({position.X},{position.Y}){cityPart}";
    }

    public void RevealEntireMap()
    {
        HasSurrendered = true;

        foreach (var player in Players)
        {
            for (int x = 0; x < Map.Width; x++)
            {
                for (int y = 0; y < Map.Height; y++)
                {
                    var pos = new TilePosition(x, y);
                    player.FogOfWar[pos] = VisibilityLevel.Visible;
                }
            }
        }
    }

    public async Task<(bool shouldContinue, bool enemySpotted)> ProcessAutomaticOrder(AutomaticOrder order, Action<Unit> updateVisionCallback, Func<Task> renderCallback)
    {
        bool enemySpotted = false;

        if (order.Unit.Life <= 0)
        {
            return (false, false);
        }

        var owner = Players.FirstOrDefault(p => p.PlayerId == order.Unit.OwnerId);
        if (owner == null)
            return (false, false);

        // A unit that has since been parked/landed/stored is off the map — its
        // order is void. Map.GetTile returns null for (-1,-1), so this must come
        // before any tile access.
        var unitTile = Map.GetTile(order.Unit.Position);
        if (unitTile == null || !unitTile.Units.Contains(order.Unit))
            return (false, false);

        // Handle patrol orders differently
        if (order.OrderType == AutomaticOrderType.Patrol)
        {
            return await ProcessPatrolOrder(order, owner, updateVisionCallback, renderCallback);
        }

        // Handle bombing run orders
        if (order.OrderType == AutomaticOrderType.BombingRun)
        {
            return await ProcessBombingRunOrder(order, owner, updateVisionCallback, renderCallback);
        }

        // Regular movement orders (ReturnToBase, etc.)

        // Already at the destination (e.g. RTB issued while sitting on the base tile):
        // a one-tile path would never enter the move loop, so land here and finish.
        if (order.Unit.Position.Equals(order.Destination))
        {
            if (order.OrderType == AutomaticOrderType.ReturnToBase)
                HandleAircraftLanding(order.Unit);
            return (false, false);
        }

        if (order.CurrentPath.Count == 0 || order.PathIndex >= order.CurrentPath.Count)
        {
            order.CurrentPath = Map.FindPath(order.Unit.Position, order.Destination, order.Unit);
            order.PathIndex = 1;

            if (order.CurrentPath.Count == 0)
            {
                return (false, false);
            }
        }

        // What the unit could already see when this order was given or this turn began: only a unit not in
        // here stops the route (see EnemiesInVision)
        HashSet<Unit> seen = EnemiesInVision(order.Unit, owner);

        while (order.PathIndex < order.CurrentPath.Count && order.Unit.MovementPoints >= 0.5)
        {
            var nextTile = Map.GetTile(order.CurrentPath[order.PathIndex]);
            double cost = nextTile.GetMovementCost(order.Unit);

            // A path kept from before can lead over ground the unit may no longer enter (a
            // route saved when vehicles could climb mountains). No waiting will ever afford
            // it: forget the path, and the next pass plans another way round.
            if (cost == double.MaxValue)
            {
                order.CurrentPath.Clear();
                order.PathIndex = 0;
                return (true, false);
            }

            if (cost <= order.Unit.MovementPoints)
            {
                // The path is cached across turns and ignores units, so an enemy may have
                // moved onto the next tile (or it may hold a standing enemy structure).
                // Stepping there put both sides on one tile with no combat: halt and hand
                // the unit back to the player instead. Aircraft are exempt: they overfly
                // ground units, and one returning to base on low fuel must not be stopped.
                bool enemyAhead = !(order.Unit is AirUnit) && (nextTile.Units.Any(u => u.OwnerId != order.Unit.OwnerId && !(u is Satellite))
                    || (nextTile.Structure != null && nextTile.Structure.OwnerId != order.Unit.OwnerId
                        && nextTile.Structure.Life > 0 && !order.Unit.CanEnterEnemyStructure(nextTile)));
                if (enemyAhead)
                {
                    order.Unit.WakeUp();
                    return (false, true);
                }

                bool isDestination = order.CurrentPath[order.PathIndex].Equals(order.Destination);
                bool occupied = TileIsFullFor(order.Unit, nextTile);

                if (occupied)
                {
                    order.PathIndex = order.CurrentPath.Count;
                    break;
                }

                // In ProcessAutomaticOrder, after moving the unit:
                var oldTile = Map.GetTile(order.Unit.Position);
                oldTile.Units.Remove(order.Unit);

                order.Unit.Position = order.CurrentPath[order.PathIndex];
                nextTile.Units.Add(order.Unit);

                // NEW: Claim tile ownership
                nextTile.OwnerId = order.Unit.OwnerId;

                order.Unit.MovementPoints -= cost;
                order.PathIndex++;

                updateVisionCallback?.Invoke(order.Unit);

                if (renderCallback != null)
                {
                    await renderCallback();
                }

                if (SpottedNewEnemy(order.Unit, owner, seen))
                {
                    enemySpotted = true;
                    order.Unit.WakeUp();
                    return (false, enemySpotted);
                }

                if (order.Unit.Position.Equals(order.Destination))
                {
                    if (order.OrderType == AutomaticOrderType.ReturnToBase)
                    {
                        HandleAircraftLanding(order.Unit);
                    }
                    return (false, enemySpotted);
                }
            }
            else
            {
                break;
            }
        }

        return (true, enemySpotted);
    }

    private async Task<(bool shouldContinue, bool enemySpotted)> ProcessPatrolOrder(AutomaticOrder order, Player owner, Action<Unit> updateVisionCallback, Func<Task> renderCallback)
    {
        bool enemySpotted = false;

        if (order.PatrolWaypoints.Count == 0)
            return (false, false);

        // An aircraft does not fly its patrol until the tanks are dry. When it has only
        // enough fuel left to reach the nearest base or city with a round to spare, it
        // goes there, refuels, and picks the patrol up again.
        if (order.Unit is AirUnit thirsty && !order.RefuelDetour)
        {
            Structure haven = NearestRefuelPoint(thirsty, owner);
            if (haven != null)
            {
                int distance = Math.Max(Math.Abs(thirsty.Position.X - haven.Position.X), Math.Abs(thirsty.Position.Y - haven.Position.Y));
                int roundsHome = (int)Math.Ceiling(distance / thirsty.MaxMovementPoints);
                if (distance > 0 && thirsty.Fuel <= roundsHome + 1)
                {
                    order.RefuelDetour = true;
                    order.CurrentPath = Map.FindPath(thirsty.Position, haven.Position, thirsty);
                    order.PathIndex = 1;
                    if (!owner.IsAI)
                        ProductionMessages.Enqueue($"⛽ {thirsty.GetName()} on patrol is low on fuel and is making for {haven.GetName()} to refuel.");
                }
            }
        }

        HashSet<Unit> seen = EnemiesInVision(order.Unit, owner);   // already known: only new contacts stop a patrol

        // Main movement loop - continue until out of movement points
        while (order.Unit.MovementPoints >= 0.5)
        {
            // Recalculate path if needed
            if (order.CurrentPath.Count == 0 || order.PathIndex >= order.CurrentPath.Count)
            {
                TilePosition nextWaypoint = order.PatrolWaypoints[order.CurrentWaypointIndex];

                order.CurrentPath = Map.FindPath(order.Unit.Position, nextWaypoint, order.Unit);
                order.PathIndex = 1;

                if (order.CurrentPath.Count == 0)
                {
                    return (false, false);
                }
            }

            // Move along current path
            bool movedThisTurn = false;
            while (order.PathIndex < order.CurrentPath.Count && order.Unit.MovementPoints >= 0.5)
            {
                var nextTile = Map.GetTile(order.CurrentPath[order.PathIndex]);
                double cost = nextTile.GetMovementCost(order.Unit);

                if (cost <= order.Unit.MovementPoints)
                {
                    bool occupied = TileIsFullFor(order.Unit, nextTile);

                    if (occupied)
                    {
                        order.PathIndex = order.CurrentPath.Count;
                        return (true, false);
                    }

                    // In ProcessAutomaticOrder, after moving the unit:
                    var oldTile = Map.GetTile(order.Unit.Position);
                    oldTile.Units.Remove(order.Unit);

                    order.Unit.Position = order.CurrentPath[order.PathIndex];
                    nextTile.Units.Add(order.Unit);

                    // NEW: Claim tile ownership
                    nextTile.OwnerId = order.Unit.OwnerId;

                    order.Unit.MovementPoints -= cost;
                    order.PathIndex++;
                    movedThisTurn = true;

                    updateVisionCallback?.Invoke(order.Unit);

                    if (renderCallback != null)
                    {
                        await renderCallback();
                    }

                    // An aircraft making for fuel does not stop to report a sighting
                    if (!order.RefuelDetour && SpottedNewEnemy(order.Unit, owner, seen))
                    {
                        enemySpotted = true;
                        order.Unit.WakeUp();
                        return (false, enemySpotted);
                    }

                    // The end of a refuelling detour
                    if (order.RefuelDetour && order.PathIndex >= order.CurrentPath.Count)
                    {
                        order.RefuelDetour = false;
                        Tile havenTile = Map.GetTile(order.Unit.Position);
                        if (order.Unit is AirUnit refuelling && havenTile.Structure != null && havenTile.Structure.OwnerId == refuelling.OwnerId
                            && (havenTile.Structure is Base || havenTile.Structure is City))
                            HandleAircraftPatrolRefuel(refuelling, havenTile.Structure);
                        order.CurrentPath.Clear();
                        order.PathIndex = 0;
                        break;
                    }

                    // Check if we've reached the current waypoint
                    TilePosition currentWaypoint = order.PatrolWaypoints[order.CurrentWaypointIndex];
                    if (order.Unit.Position.Equals(currentWaypoint))
                    {
                        // SPECIAL HANDLING FOR AIRCRAFT AT BASE
                        if (order.Unit is AirUnit airUnit)
                        {
                            var tile = Map.GetTile(airUnit.Position);

                            // Check if this waypoint is a base/city
                            if (tile.Structure != null &&
                                tile.Structure.OwnerId == airUnit.OwnerId &&
                                (tile.Structure is Base || tile.Structure is City))
                            {
                                // Land, refuel, and take off
                                bool landedSuccessfully = HandleAircraftPatrolRefuel(airUnit, tile.Structure);

                                if (!landedSuccessfully)
                                {
                                    // Airport full, can't continue patrol
                                    return (false, false);
                                }
                                order.RefuelDetour = false;

                                // Aircraft has been refueled and is back on the map
                                // Update the position since it was moved during land/takeoff
                            }
                        }

                        // Move to next waypoint. The route is [start, WP…, start], so after
                        // wrapping, index 0 is the tile we're standing on — skip any waypoint
                        // that equals the current position or the patrol stalls forever.
                        for (int guard = 0; guard < order.PatrolWaypoints.Count; guard++)
                        {
                            order.CurrentWaypointIndex++;
                            if (order.CurrentWaypointIndex >= order.PatrolWaypoints.Count)
                                order.CurrentWaypointIndex = 0;

                            if (!order.PatrolWaypoints[order.CurrentWaypointIndex].Equals(order.Unit.Position))
                                break;
                        }

                        order.CurrentPath.Clear();
                        order.PathIndex = 0;
                        break;
                    }
                }
                else
                {
                    return (true, false);
                }
            }

            if (!movedThisTurn)
            {
                break;
            }
        }

        return (true, enemySpotted);
    }

    // Where an aircraft can take on fuel: the nearest of its owner's bases and cities, by
    // straight flight.
    private Structure NearestRefuelPoint(AirUnit aircraft, Player owner) =>
        owner.Structures.Where(st => st is Base || st is City)
             .OrderBy(st => Math.Max(Math.Abs(st.Position.X - aircraft.Position.X), Math.Abs(st.Position.Y - aircraft.Position.Y)))
             .FirstOrDefault();

    // A patrolling aircraft that reaches one of its owner's bases or cities touches down,
    // refuels and goes straight up again. It is never put away, so it needs no room in the
    // hangar: this used to refuse when the airport was full, which ended the patrol
    // without a word and left the aircraft circling until its fuel ran out.
    private bool HandleAircraftPatrolRefuel(AirUnit airUnit, Structure structure)
    {
        airUnit.Fuel = airUnit.MaxFuel;

        // Back into the air beside the structure, when there is a free tile there
        if (airUnit.Position.Equals(structure.Position))
        {
            TilePosition beside = FindAdjacentEmptyTileForTakeoff(structure.Position);
            if (beside.X != -1)
            {
                Map.GetTile(airUnit.Position).Units.Remove(airUnit);
                airUnit.Position = beside;
                Map.GetTile(beside).Units.Add(airUnit);
            }
        }
        airUnit.HomeBaseId = -1;
        return true;
    }

    private TilePosition FindAdjacentEmptyTileForTakeoff(TilePosition centerPos)
    {
        int[] dx = { -1, 0, 1, 0, -1, 1, -1, 1 };
        int[] dy = { 0, 1, 0, -1, -1, -1, 1, 1 };

        for (int i = 0; i < 8; i++)
        {
            var pos = new TilePosition(centerPos.X + dx[i], centerPos.Y + dy[i]);

            if (Map.IsValidPosition(pos))
            {
                var tile = Map.GetTile(pos);

                // Aircraft can fly over any terrain — restricting takeoff to land tiles
                // trapped whole air wings at island and coastal bases
                if (tile.Units.Count == 0 && tile.Structure == null)
                {
                    return pos;
                }
            }
        }

        return new TilePosition(-1, -1);
    }

    // Automatic order processing methods continue below...
    // (Include all the patrol and automatic order methods from your original file)

    /// <summary>
    /// The enemy units a moving unit can see: in its vision range, in line of sight, and on a tile its owner sees.
    /// Not counted: a submerged submarine nobody has detected (IsHiddenFrom), a spy still in disguise (it looks
    /// like one of the viewer's own), satellites, and structures. A city does not move; it is no reason to stop.
    /// </summary>
    internal HashSet<Unit> EnemiesInVision(Unit unit, Player owner)
    {
        var enemies = new HashSet<Unit>();
        if (unit.Position.X < 0) return enemies;   // aboard or in storage: it sees nothing of its own
        int visionRange = GetUnitVisionRange(unit);
        foreach (var tile in Map.GetTilesInRadius(unit.Position, visionRange))
        {
            if (!owner.FogOfWar.TryGetValue(tile.Position, out VisibilityLevel seen) || seen != VisibilityLevel.Visible
                || !Map.HasLineOfSight(unit.Position, tile.Position))
                continue;
            foreach (var other in tile.Units)
            {
                if (other.OwnerId == owner.PlayerId || other is Satellite) continue;
                if (other is Spy spy && !spy.IsRevealed) continue;
                if (Relations.Allied(this, owner.PlayerId, other.OwnerId)) continue;   // an ally is no reason to stop
                if (IsNeutralOwner(other.OwnerId)) continue;   // nor a neutral's garrison, which never moves or attacks
                if (IsHiddenFrom(other, owner.PlayerId)) continue;
                enemies.Add(other);
            }
        }
        return enemies;
    }

    /// <summary>
    /// True when the unit now sees an enemy unit that was not in <paramref name="alreadySeen"/>. A route or patrol
    /// takes that set when it starts moving each turn, so it stops once for each new contact. It used to stop for
    /// anything in view: with an enemy already in sight, every right-click beyond this turn's reach moved one tile
    /// and showed "Enemy spotted" again.
    /// </summary>
    internal bool SpottedNewEnemy(Unit unit, Player owner, HashSet<Unit> alreadySeen) =>
        EnemiesInVision(unit, owner).Any(enemy => !alreadySeen.Contains(enemy));

    /// <summary>
    /// Whether a bombing run has a tanker flying with it: one was asked for, and a live one went. Refuelling and the
    /// longer range follow from this alone. It used to be "asked for, and alive or missing", and the launch looked for
    /// the tanker only on the map, so a tanker in an airport beside the bomber enabled the choice but never left the
    /// hangar: the order went with none, and the formation was refuelled every round for nothing.
    /// </summary>
    internal static bool TankerAloft(AutomaticOrder order) =>
        order.HasTanker && order.TankerUnit != null && order.TankerUnit.Life > 0;

    /// <summary>
    /// The owner's tanker that can join a bomber's mission: on the bomber's square or one beside it, or in the airport
    /// of the owner's city or base on one of those squares. Map first, then hangars. Null if there is none. The mission
    /// screen offers "Include tanker" only when this finds one, and the launch takes this same one, so the two cannot
    /// disagree again.
    /// </summary>
    public Tanker? FindMissionTanker(Bomber bomber)
    {
        var around = new List<Tile>();
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
            {
                var p = new TilePosition(bomber.Position.X + dx, bomber.Position.Y + dy);
                if (Map.IsValidPosition(p)) around.Add(Map.GetTile(p));
            }
        foreach (Tile tile in around)
            if (tile.Units.OfType<Tanker>().FirstOrDefault(t => t.OwnerId == bomber.OwnerId && t.Life > 0) is Tanker onMap)
                return onMap;
        foreach (Tile tile in around)
        {
            if (tile.Structure == null || tile.Structure.OwnerId != bomber.OwnerId) continue;
            List<AirUnit>? hangar = (tile.Structure as Base)?.Airport ?? (tile.Structure as City)?.Airport;
            if (hangar?.OfType<Tanker>().FirstOrDefault(t => t.Life > 0) is Tanker stored)
                return stored;
        }
        return null;
    }

    private async Task<(bool shouldContinue, bool enemySpotted)> ProcessBombingRunOrder(
        AutomaticOrder order, Player owner, Action<Unit> updateVisionCallback, Func<Task> renderCallback)
    {
        if (!(order.Unit is Bomber bomber))
            return (false, false);

        // Fuel burns once per TURN (AirUnit.ConsumeFuel), and each turn the bomber flies
        // MaxMovementPoints tiles — so range in tiles is fuel-turns × tiles-per-turn.
        // Without a tanker only half the fuel is available for the outbound leg.
        bool tankerAloft = TankerAloft(order);
        int effectiveRange = Bomber.EffectiveRangeTiles(bomber, tankerAloft);

        // A tanker keeps the formation topped up. It used to do nothing but lengthen the
        // permitted range, so a bomber sent past half its fuel with one still ran dry.
        if (tankerAloft)
        {
            bomber.Fuel = bomber.MaxFuel;
            foreach (var escort in order.Escorts.OfType<AirUnit>().Where(e => e.Life > 0))
                escort.Fuel = escort.MaxFuel;
        }

        // Build path on first call
        if (order.CurrentPath.Count == 0 || order.PathIndex >= order.CurrentPath.Count)
        {
            order.CurrentPath = Map.FindPath(bomber.Position, order.Destination, bomber);
            order.PathIndex = 1;
            if (order.CurrentPath.Count == 0 || order.CurrentPath.Count - 1 > effectiveRange)
            {
                // Mission aborted — bring the escorts and tanker home instead of
                // leaving them stranded off-map burning fuel.
                ProductionMessages.Enqueue($"📻 Bombing run aborted — target unreachable. Escorts returning to base.");
                ReturnMissionAircraft(order, owner, bomber.Position);
                bomber.CurrentOrders.Type = OrderType.None;
                return (false, false);
            }
        }

        // Move toward target, consuming movement points
        while (order.PathIndex < order.CurrentPath.Count && bomber.MovementPoints >= 0.5)
        {
            var nextPos = order.CurrentPath[order.PathIndex];
            var nextTile = Map.GetTile(nextPos);
            double cost = nextTile.GetMovementCost(bomber);

            if (cost > bomber.MovementPoints) break;

            Map.GetTile(bomber.Position).Units.Remove(bomber);
            bomber.Position = nextPos;
            nextTile.Units.Add(bomber);
            bomber.MovementPoints -= cost;
            order.PathIndex++;

            updateVisionCallback?.Invoke(bomber);
            if (renderCallback != null) await renderCallback();

            // If we've reached the target — bomb it
            if (bomber.Position.Equals(order.Destination))
            {
                var targetTile = Map.GetTile(order.Destination);
                var liveEscorts = order.Escorts.Where(e => e.Life > 0).ToList();
                string targetCoords = $"({order.Destination.X},{order.Destination.Y})";

                ProductionMessages.Enqueue($"📻 {EmpireGame.Services.Chatter.BombingRunOnTarget(targetCoords)}");

                // A hydrogen bomb leaves no defenders to fight: every enemy unit a bomb can
                // reach on the tile is destroyed outright
                if (order.HydrogenBomb)
                {
                    foreach (var caught in targetTile.Units.Where(u => u.OwnerId != bomber.OwnerId && CanAttack(bomber, u, out _)).ToList())
                    {
                        caught.Life = 0;
                        targetTile.Units.Remove(caught);
                        Players.FirstOrDefault(p => p.PlayerId == caught.OwnerId)?.Units.Remove(caught);
                    }
                    ProductionMessages.Enqueue($"☢️ Hydrogen bomb detonated at {targetCoords}.");
                    Report(new NewsEvent
                    {
                        Kind = NewsKind.HydrogenBomb, ActorId = bomber.OwnerId,
                        SubjectId = targetTile.Structure != null && targetTile.Structure.OwnerId != bomber.OwnerId ? targetTile.Structure.OwnerId : -1,
                        Place = targetTile.Structure?.GetName() ?? targetCoords
                    });
                }

                // Engage enemy units: escorts absorb hits first, then bomber
                // Satellites pass overhead and a submerged submarine is out of a bomb's reach
                foreach (var defender in targetTile.Units.Where(u => u.OwnerId != bomber.OwnerId && CanAttack(bomber, u, out _)).ToList())
                {
                    if (liveEscorts.Count > 0)
                    {
                        var escort = liveEscorts[0];
                        ProductionMessages.Enqueue($"🛡 {EmpireGame.Services.Chatter.EscortShielding(escort.GetName())}");
                        // Escorts fly off-map with the bomber at (-1,-1). CalculateCombat
                        // reads the defender's tile, so give the escort the bomber's position
                        // for the duration of the engagement.
                        escort.Position = bomber.Position;
                        var escortResult = CalculateCombat(defender, escort, defender.Position);
                        PendingCombatReplays.Enqueue(escortResult);
                        if (escort.Life <= 0)
                        {
                            ProductionMessages.Enqueue($"💀 {EmpireGame.Services.Chatter.EscortDown(escort.GetName())}");
                            targetTile.Units.Remove(escort);
                            Players.FirstOrDefault(p => p.PlayerId == escort.OwnerId)?.Units.Remove(escort);
                            liveEscorts.RemoveAt(0);
                        }
                        else
                        {
                            escort.Position = new TilePosition(-1, -1); // back in formation, off-map
                        }
                        if (defender.Life <= 0)
                        {
                            targetTile.Units.Remove(defender);
                            Players.FirstOrDefault(p => p.PlayerId == defender.OwnerId)?.Units.Remove(defender);
                        }
                    }
                    else
                    {
                        var combatResult = CalculateCombat(bomber, defender, bomber.Position);
                        PendingCombatReplays.Enqueue(combatResult);
                        if (defender.Life <= 0)
                        {
                            targetTile.Units.Remove(defender);
                            Players.FirstOrDefault(p => p.PlayerId == defender.OwnerId)?.Units.Remove(defender);
                        }
                        if (bomber.Life <= 0) break;
                    }
                }

                // Bomb enemy structure on the tile
                if (bomber.Life > 0 && targetTile.Structure != null && targetTile.Structure.OwnerId != bomber.OwnerId)
                {
                    var structResult = order.HydrogenBomb
                        ? DropHydrogenBomb(bomber, targetTile.Structure)
                        : AttackStructure(bomber, targetTile.Structure);
                    PendingCombatReplays.Enqueue(structResult);
                    string struck = targetTile.Structure.GetType().Name;
                    ProductionMessages.Enqueue(structResult.StructureDestroyed
                        ? $"💥 {EmpireGame.Services.Chatter.StructureDestroyed(struck)}"
                        : structResult.DamageDealt == 0
                        ? $"💣 The bombs missed the {struck} at {targetCoords} ({BombHitChance(targetTile.Structure):P0} chance of a hit)."
                        : $"💣 {struck} at {targetCoords} hit for {structResult.DamageDealt}: {targetTile.Structure.Life}/{targetTile.Structure.MaxLife} HP");
                    RemoveDestroyedMines();   // a mine bombed flat is gone at once, not at the end of the round
                }

                bomber.CurrentOrders.Type = OrderType.None;

                // Queue RTB to nearest friendly base/city
                var homeBase = owner.Structures
                    .Where(s => s is Base || s is City)
                    .OrderBy(s => Math.Abs(s.Position.X - bomber.Position.X) + Math.Abs(s.Position.Y - bomber.Position.Y))
                    .FirstOrDefault();

                if (bomber.Life > 0 && homeBase != null)
                {
                    ProductionMessages.Enqueue($"📻 {EmpireGame.Services.Chatter.BombingRunRTB()}");
                    AddAutomaticOrder(bomber, homeBase.Position, AutomaticOrderType.ReturnToBase);
                }

                // Return surviving escorts and tanker to the nearest friendly base
                ReturnMissionAircraft(order, owner, bomber.Position);

                return (false, false);
            }
        }

        return (order.PathIndex < order.CurrentPath.Count, false);
    }

    // Bring a bombing run's escorts and tanker home to the nearest friendly base/city
    // and land them properly so they hangar and refuel. Used on mission completion AND
    // on abort — an aircraft left off-map with a stale HomeBaseId is invisible and
    // either never burns fuel or burns it until it silently crashes.
    public void ReturnMissionAircraft(AutomaticOrder order, Player owner, TilePosition nearPosition)
    {
        var homeBase = owner.Structures
            .Where(s => s is Base || s is City)
            .OrderBy(s => Math.Abs(s.Position.X - nearPosition.X) + Math.Abs(s.Position.Y - nearPosition.Y))
            .FirstOrDefault();

        var aircraft = order.Escorts.Where(e => e.Life > 0).ToList();
        if (order.TankerUnit != null && order.TankerUnit.Life > 0)
            aircraft.Add(order.TankerUnit);

        if (aircraft.Count == 0) return;

        if (homeBase == null)
        {
            // Nowhere to land — the flight is lost
            foreach (var a in aircraft)
            {
                a.Life = 0;
                owner.Units.Remove(a);
                ProductionMessages.Enqueue($"💀 {a.GetName()} had no base to return to and was lost.");
            }
            return;
        }

        var baseTile = Map.GetTile(homeBase.Position);
        foreach (var a in aircraft)
        {
            a.Position = homeBase.Position;
            if (a is AirUnit air) air.HomeBaseId = -1;
            if (!baseTile.Units.Contains(a))
                baseTile.Units.Add(a);
            ProductionMessages.Enqueue(a is Tanker
                ? "⛽ Tanker returned from mission."
                : $"✈ {a.GetName()} returned from escort mission.");
            HandleAircraftLanding(a);
        }
    }

    private void HandleAircraftLanding(Unit unit)
    {
        if (!(unit is AirUnit airUnit))
            return;

        var tile = Map.GetTile(airUnit.Position);

        if (tile.Structure == null || tile.Structure.OwnerId != airUnit.OwnerId)
            return;

        // Try to land at base
        if (tile.Structure is Base baseStructure)
        {
            if (baseStructure.Airport.Count < Base.MAX_AIRPORT_CAPACITY)
            {
                tile.Units.Remove(airUnit);
                baseStructure.Airport.Add(airUnit);
                airUnit.HomeBaseId = baseStructure.StructureId;
                airUnit.Fuel = airUnit.MaxFuel;
                // Hangared aircraft are off-map, like every other stored unit. Left on
                // the base tile's coordinates it stayed in the Next Unit cycle and could
                // be flown out while still listed in the airport.
                airUnit.Position = new TilePosition(-1, -1);
                ProductionMessages.Enqueue($"🛬 {airUnit.GetName()} landed and refueled at {baseStructure.GetName()}.");
            }
            else
            {
                ProductionMessages.Enqueue($"⚠ {airUnit.GetName()} circling — airport full at {baseStructure.GetName()}!");
            }
        }
        else if (tile.Structure is City city)
        {
            if (city.Airport.Count < City.MAX_AIRPORT_CAPACITY)
            {
                tile.Units.Remove(airUnit);
                city.Airport.Add(airUnit);
                airUnit.HomeBaseId = city.StructureId;
                airUnit.Fuel = airUnit.MaxFuel;
                airUnit.Position = new TilePosition(-1, -1); // off-map while hangared (see Base branch)
                ProductionMessages.Enqueue($"🛬 {airUnit.GetName()} landed and refueled at {city.GetName()}.");
            }
            else
            {
                ProductionMessages.Enqueue($"⚠ {airUnit.GetName()} circling — airport full at {city.GetName()}!");
            }
        }
    }

    public void AddAutomaticOrder(Unit unit, TilePosition destination, AutomaticOrderType orderType)
    {
        // Remove any existing automatic orders for this unit
        CancelAutomaticOrders(unit);

        // Add the new order
        var newOrder = new AutomaticOrder(unit, destination, orderType);
        AutomaticOrdersQueue.Enqueue(newOrder);
    }

    public void AddAutomaticOrder(AutomaticOrder order)
    {
        // Remove any existing automatic orders for this unit
        var newQueue = new Queue<AutomaticOrder>();
        foreach (var existing in AutomaticOrdersQueue)
        {
            if (existing.Unit.UnitId != order.Unit.UnitId)
                newQueue.Enqueue(existing);
        }
        AutomaticOrdersQueue = newQueue;
        AutomaticOrdersQueue.Enqueue(order);
    }
    // ===================== Combat =====================

    /// <summary>
    /// How much one point of Attack or Defense is worth against the 1-100 roll. At 1, a
    /// Tank attacking an Army won a round about 60% of the time and a Battleship against a
    /// Patrol Boat about 64%: the stats printed on the units barely mattered and life
    /// decided everything. At 5 those are about 79% and 90%, an Army attacking a Tank wins
    /// about a quarter of its rounds, and equal units are still even. The situational
    /// bonuses (veteran, matchup, terrain, structure) are NOT multiplied; they were sized
    /// for a 100-point roll and stay worth roughly one to two stat points.
    /// </summary>
    public const int StatWeight = 5;

    /// <summary>
    /// The most rounds one attack runs. A fight used to continue until a unit was destroyed
    /// unless the player retreated by hand; now it breaks off, both sides keeping their
    /// damage and the attacker staying where it is. A result can therefore have both units
    /// alive and neither AttackerWon nor DefenderWon set - callers must allow for that.
    /// </summary>
    public const int MaxRoundsPerAttack = 3;

    /// <summary>The fixed numbers of one fight: what each side adds to its roll, and the special cases.</summary>
    public readonly struct CombatTerms
    {
        public CombatTerms(int attackerOffset, int defenderOffset, bool ranged, bool defenderAnswers, int rangedDamage)
        {
            AttackerOffset = attackerOffset;
            DefenderOffset = defenderOffset;
            Ranged = ranged;
            DefenderAnswers = defenderAnswers;
            RangedDamage = rangedDamage;
        }

        /// <summary>Added to the attacker's 1-100 roll to give its score.</summary>
        public int AttackerOffset { get; }
        /// <summary>Added to the defender's 1-100 roll to give its score.</summary>
        public int DefenderOffset { get; }
        /// <summary>An artillery volley from more than one tile away: one round, always hits.</summary>
        public bool Ranged { get; }
        /// <summary>False when the defender neither rolls nor strikes back.</summary>
        public bool DefenderAnswers { get; }
        /// <summary>Life a ranged volley removes.</summary>
        public int RangedDamage { get; }
    }

    public CombatTerms GetCombatTerms(Unit attacker, Unit defender, TilePosition attackerPosition)
    {
        Tile defenderTile = Map.GetTile(defender.Position);

        // Chebyshev distance: adjacency is 8-directional everywhere else in the game, so a
        // diagonal neighbor is a melee attack, not a ranged volley.
        bool ranged = attacker is Artillery
            && Math.Max(Math.Abs(attackerPosition.X - defender.Position.X),
                        Math.Abs(attackerPosition.Y - defender.Position.Y)) > 1;

        int attackerOffset = attacker.Attack * StatWeight
                           + (attacker.IsVeteran ? 5 : 0)
                           + GetAttackBonus(attacker, defender)
                           - (int)Math.Round(FightingToughness(defender, defender.Position) * StatWeight);

        int defenderOffset = defender.Attack * StatWeight
                           + (defender.IsVeteran ? 5 : 0)
                           + GetTerrainDefenseBonus(defenderTile.Terrain)
                           + (defenderTile.Structure != null ? 10 : 0)
                           + GetAttackBonus(defender, attacker)
                           - (int)Math.Round(FightingToughness(attacker, attackerPosition) * StatWeight);

        // A ranged volley does 2, less 1 for defensive terrain and 1 for a structure, never under 1
        int rangedDamage = 2;
        if (GetTerrainDefenseBonus(defenderTile.Terrain) > 0) rangedDamage--;
        if (defenderTile.Structure != null) rangedDamage--;
        rangedDamage = Math.Max(1, rangedDamage);

        return new CombatTerms(attackerOffset, defenderOffset, ranged, !ranged && !defender.IsDisruptingSupply, rangedDamage);
    }

    /// <summary>What an attack is likely to do, worked out exactly rather than by trial.</summary>
    public sealed class CombatOdds
    {
        /// <summary>Chances for a single round, from the attacker's side.</summary>
        public double RoundWin, RoundTie, RoundLoss;

        /// <summary>
        /// How the whole attack ends. These four add up to 1. "Broken off" is both units
        /// still alive when the round limit is reached (or the target surviving a volley).
        /// </summary>
        public double DefenderDestroyed, AttackerDestroyed, BothDestroyed, BrokenOff;

        public bool Ranged;
        public int RangedDamage;
    }

    /// <summary>
    /// The odds of an attack, without fighting it or changing anything. Uses the same
    /// terms as <see cref="CalculateCombat"/> and follows the same rounds, so it is the
    /// true distribution of that method's results.
    /// </summary>
    public CombatOdds EstimateCombat(Unit attacker, Unit defender, TilePosition attackerPosition)
    {
        CombatTerms terms = GetCombatTerms(attacker, defender, attackerPosition);
        var odds = new CombatOdds { Ranged = terms.Ranged, RangedDamage = terms.RangedDamage };

        if (terms.Ranged)
        {
            odds.RoundWin = 1;
            bool kills = defender.Life - terms.RangedDamage <= 0;
            odds.DefenderDestroyed = kills ? 1 : 0;
            odds.BrokenOff = kills ? 0 : 1;
            return odds;
        }

        if (!terms.DefenderAnswers)
        {
            odds.RoundWin = 1;
        }
        else
        {
            // Both rolls are 1-100 and independent: count the 10,000 pairs
            int wins = 0, ties = 0;
            int lead = terms.AttackerOffset - terms.DefenderOffset;
            for (int a = 1; a <= 100; a++)
                for (int d = 1; d <= 100; d++)
                {
                    int difference = a - d + lead;
                    if (difference > 0) wins++;
                    else if (difference == 0) ties++;
                }
            odds.RoundWin = wins / 10000.0;
            odds.RoundTie = ties / 10000.0;
            odds.RoundLoss = 1 - odds.RoundWin - odds.RoundTie;
        }

        // Follow every way the rounds can go, carrying the probability of each (attacker
        // life, defender life) pair forward.
        var alive = new Dictionary<(int attackerLife, int defenderLife), double> { [(attacker.Life, defender.Life)] = 1.0 };
        for (int round = 0; round < MaxRoundsPerAttack && alive.Count > 0; round++)
        {
            var next = new Dictionary<(int, int), double>();
            foreach (var state in alive)
            {
                (int attackerLife, int defenderLife) = state.Key;
                Settle(attackerLife, defenderLife - 1, state.Value * odds.RoundWin);
                Settle(attackerLife - 1, defenderLife, state.Value * odds.RoundLoss);
                Settle(attackerLife - 1, defenderLife - 1, state.Value * odds.RoundTie);
            }
            alive = next;

            void Settle(int attackerLife, int defenderLife, double chance)
            {
                if (chance <= 0) return;
                if (attackerLife <= 0 && defenderLife <= 0) odds.BothDestroyed += chance;
                else if (defenderLife <= 0) odds.DefenderDestroyed += chance;
                else if (attackerLife <= 0) odds.AttackerDestroyed += chance;
                else next[(attackerLife, defenderLife)] = (next.TryGetValue((attackerLife, defenderLife), out double sofar) ? sofar : 0) + chance;
            }
        }
        odds.BrokenOff = alive.Values.Sum();
        return odds;
    }

    /// <summary>
    /// The odds of one attack on a base, city or mine: the chance it does any damage, and
    /// the average and most it does when it does. Mirrors <see cref="AttackStructure"/>.
    /// </summary>
    public (double HitChance, double AverageDamage, int MostDamage) EstimateStructureAttack(Unit attacker, Structure structure)
    {
        if (attacker is Bomber)
        {
            // A bomber hits by the size of its target (BombHitChance); what lands does StructureDamage
            int worst = 0;
            long sum = 0;
            for (int roll = 1; roll <= 100; roll++)
            {
                int dealt = Math.Min(structure.Life, StructureDamage(roll, attacker));
                sum += dealt;
                worst = Math.Max(worst, dealt);
            }
            return (BombHitChance(structure), sum / 100.0, worst);
        }

        // Everything else: see StructureHitChance and StructureDamage
        double chance = StructureHitChance(attacker, structure);
        if (chance <= 0) return (0, 0, 0);
        int most = 0;
        long total = 0;
        for (int roll = 1; roll <= 100; roll++)
        {
            int dealt = Math.Min(structure.Life, StructureDamage(roll, attacker));
            total += dealt;
            most = Math.Max(most, dealt);
        }
        return (chance, total / 100.0, most);
    }

    public CombatResult CalculateCombat(Unit attacker, Unit defender, TilePosition attackerOriginalPosition)
    {
        // Every fight between units comes through here (the player's, the AI's, a bomber's and its escorts'), so this
        // is where an attack lowers feelings. A fight the player breaks off still counts: the attack was made.
        Relations.Attacked(this, attacker.OwnerId, defender.OwnerId);
        var result = new CombatResult
        {
            Attacker = attacker,
            Defender = defender,
            AttackerOriginalPosition = attackerOriginalPosition,
            AttackerInitialLife = attacker.Life,
            DefenderInitialLife = defender.Life,
            // Veterancy is awarded below, before the fight is shown; the combat window
            // needs the pre-fight state to draw the icons and to undo it on a retreat.
            AttackerWasVeteran = attacker.IsVeteran,
            DefenderWasVeteran = defender.IsVeteran,
            AttackerExperienceBefore = attacker.Experience,
            DefenderExperienceBefore = defender.Experience,
            AttackerWasElite = attacker.IsElite,
            DefenderWasElite = defender.IsElite,
            AttackerDesignationBefore = attacker.Designation,
            DefenderDesignationBefore = defender.Designation
        };

        // Firing gives a submarine's position away: it is on the surface from here on
        if (attacker is Submarine firing)
            Surface(firing);

        var random = new Random();

        // Every number that shapes the fight comes from GetCombatTerms, which the odds
        // preview (EstimateCombat) uses too, so what the player is shown beforehand is
        // computed from exactly what is rolled against here.
        CombatTerms terms = GetCombatTerms(attacker, defender, attackerOriginalPosition);
        bool isArtilleryRangedAttack = terms.Ranged;

        while (attacker.Life > 0 && defender.Life > 0 && result.Rounds.Count < MaxRoundsPerAttack)
        {
            var round = new CombatRound();

            // Attacker's score
            int attackerRoll = random.Next(1, 101);
            round.AttackerRoll = attackerRoll;
            round.AttackerScore = attackerRoll + terms.AttackerOffset;

            // Defender's score. Against a ranged artillery volley, or when it is a sapper
            // disrupting a supply line, the defender does not roll or strike back.
            if (terms.DefenderAnswers)
            {
                int defenderRoll = random.Next(1, 101);
                round.DefenderRoll = defenderRoll;
                round.DefenderScore = defenderRoll + terms.DefenderOffset;
            }
            else
            {
                round.DefenderRoll = 0;
                round.DefenderScore = 0;
            }

            // Determine winner of this round
            if (isArtilleryRangedAttack)
            {
                // Artillery always hits. Damage is reduced by defensive terrain and
                // structures, but is never less than 1.
                defender.Life = Math.Max(0, defender.Life - terms.RangedDamage);
                round.AttackerWon = true;
                round.Tie = false;
            }
            else if (defender.IsDisruptingSupply)
            {
                // A disrupting sapper is defenseless — it cannot counter-attack, so it just
                // takes a hit each round until destroyed.
                defender.Life--;
                round.AttackerWon = true;
                round.Tie = false;
            }
            else if (round.AttackerScore > round.DefenderScore)
            {
                defender.Life--;
                round.AttackerWon = true;
                round.Tie = false;
            }
            else if (round.DefenderScore > round.AttackerScore)
            {
                attacker.Life--;
                round.AttackerWon = false;
                round.Tie = false;
            }
            else
            {
                // Tie - both take damage
                attacker.Life--;
                defender.Life--;
                round.Tie = true;
            }

            round.AttackerLifeAfter = attacker.Life;
            round.DefenderLifeAfter = defender.Life;

            result.Rounds.Add(round);

            // Ranged artillery fires a single volley and cannot be counter-attacked,
            // so it never enters repeated rounds.
            if (isArtilleryRangedAttack)
                break;
        }

        // Determine overall winner. A win requires the opponent to actually be
        // destroyed — a ranged artillery volley, or a fight that reached the round
        // limit, can end with both sides alive, in which case neither flag is set.
        if (defender.Life <= 0 && attacker.Life > 0)
        {
            result.AttackerWon = true;
            AwardExperience(attacker, defender);
        }
        else if (attacker.Life <= 0 && defender.Life > 0)
        {
            result.DefenderWon = true;
            AwardExperience(defender, attacker);
        }

        // A fight that cost a unit is news (ENN). The window retracts it if the player
        // breaks the fight off before the end shown here.
        if (result.AttackerWon || result.DefenderWon)
        {
            Unit winner = result.AttackerWon ? attacker : defender, loser = result.AttackerWon ? defender : attacker;
            bool wasVeteran = result.AttackerWon ? result.AttackerWasVeteran : result.DefenderWasVeteran;
            bool wasElite = result.AttackerWon ? result.AttackerWasElite : result.DefenderWasElite;
            string? promotion = winner.IsElite && !wasElite ? "Elite" : winner.IsVeteran && !wasVeteran ? "Veteran" : null;

            // A computer power names its unit at once, before the report is written, so ENN can use the name; an
            // Elite keeps the name it was given as a Veteran. The player's is named by the window afterwards.
            Player? owner = Players.FirstOrDefault(p => p.PlayerId == winner.OwnerId);
            if (promotion != null && owner != null && owner.IsAI && string.IsNullOrWhiteSpace(winner.Designation))
                winner.Designation = EmpireGame.Services.UnitNames.ForPower(owner);

            result.News = new NewsEvent
            {
                Kind = NewsKind.Battle, ActorId = winner.OwnerId, SubjectId = loser.OwnerId,
                ActorUnit = winner.GetType().Name, SubjectUnit = loser.GetType().Name,
                ActorDesignation = winner.Designation, SubjectDesignation = loser.Designation,
                Promotion = promotion!   // null: nobody promoted (NewsEvent.Promotion predates nullable)
            };
            Report(result.News);
            if (promotion != null)
                Promotions.Add(new UnitPromotion(winner, promotion, result.News));
        }
        else if (attacker.Life <= 0 && defender.Life <= 0)
        {
            result.News = new NewsEvent
            {
                Kind = NewsKind.Battle, SubjectId = attacker.OwnerId, OtherId = defender.OwnerId,
                ActorUnit = defender.GetType().Name, SubjectUnit = attacker.GetType().Name,
                ActorDesignation = defender.Designation, SubjectDesignation = attacker.Designation
            };
            Report(result.News);
        }

        return result;
    }

    /// <summary>
    /// What destroying an enemy is worth. Nothing for an unarmed one (Transport, Tanker,
    /// Sapper, Miner, a satellite). Otherwise 1 to 3: one more than the difference in
    /// strength, where strength is Power plus Toughness. Power alone would have made a
    /// Bomber or Artillery piece - high Power, 1 Toughness, 1 life, among the easiest kills
    /// in the game - worth the most, and would have given a strong unit nothing for
    /// anything but its equals.
    /// </summary>
    public static int ExperienceFor(Unit winner, Unit loser)
    {
        if (loser.Attack <= 0) return 0;
        int difference = (loser.Attack + loser.Defense) - (winner.Attack + winner.Defense);
        return Math.Clamp(difference + 1, 1, 3);
    }

    /// <summary>
    /// Adds the experience for a kill and applies any promotion: veteran at
    /// Unit.VeteranAt, elite at Unit.EliteAt with +1 Power and +1 Toughness.
    /// </summary>
    public static void AwardExperience(Unit winner, Unit loser)
    {
        int gained = ExperienceFor(winner, loser);
        if (gained == 0) return;

        // A unit marked veteran without the experience to match (an older save) counts
        // from the veteran mark
        if (winner.IsVeteran && winner.Experience < Unit.VeteranAt)
            winner.Experience = Unit.VeteranAt;

        winner.Experience = Math.Min(Unit.EliteAt, winner.Experience + gained);
        if (winner.Experience >= Unit.VeteranAt)
            winner.IsVeteran = true;
        if (winner.Experience >= Unit.EliteAt && !winner.IsElite)
        {
            winner.IsElite = true;
            winner.Attack++;
            winner.Defense++;
        }
    }

    // ===================== Cargo: transports and carriers =====================

    private static readonly TilePosition Aboard = new TilePosition(-1, -1);

    private static bool AreAdjacent(TilePosition a, TilePosition b) =>
        Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) <= 1;

    /// <summary>Whether a land unit can board a transport right now, and if not, why.</summary>
    public bool CanBoard(Unit unit, Transport transport, out string reason)
    {
        reason = null;
        if (!(unit is LandUnit)) reason = "Only land units can board a transport.";
        else if (unit.OwnerId != transport.OwnerId) reason = "That transport is not yours.";
        else if (unit.Position.X < 0 || transport.Position.X < 0) reason = "Both the unit and the transport must be on the map.";
        else if (!AreAdjacent(unit.Position, transport.Position)) reason = "Move next to the transport to board it.";
        else if (!transport.CanLoad()) reason = $"The transport is full ({transport.LoadedUnits.Count}/{Transport.MAX_CAPACITY}).";
        else if (unit.MovementPoints <= 0) reason = "No movement points left to board this turn.";
        else if (unit.IsDisruptingSupply) reason = "A sapper disrupting a supply line cannot move.";
        else if (unit is Sapper sapper && (sapper.IsBuildingBase || sapper.IsBuildingBridge)) reason = "This sapper is building; cancel the build first.";
        return reason == null;
    }

    /// <summary>Puts a land unit aboard. Boarding ends the unit's move for the turn.</summary>
    public bool BoardTransport(Unit unit, Transport transport)
    {
        if (!CanBoard(unit, transport, out _))
            return false;

        Map.GetTile(unit.Position).Units.Remove(unit);
        CancelAutomaticOrders(unit);
        unit.Position = Aboard;
        unit.MovementPoints = 0;
        unit.CarriedBy = transport;
        transport.LoadedUnits.Add((LandUnit)unit);
        return true;
    }

    /// <summary>
    /// The tiles next to a transport where one of its passengers may land: ground the unit
    /// can stand on, with no enemy unit and no structure that is not its owner's. Tiles
    /// with no unit on them come first.
    /// </summary>
    public List<TilePosition> GetUnloadTiles(Transport transport, Unit unit)
    {
        var tiles = new List<TilePosition>();
        if (transport.Position.X < 0)
            return tiles;

        foreach (var (dx, dy) in EightDirections)
        {
            var position = new TilePosition(transport.Position.X + dx, transport.Position.Y + dy);
            Tile tile = Map.GetTile(position);
            if (tile == null || !tile.CanUnitEnter(unit)) continue;
            if (tile.Units.Any(u => u.OwnerId != unit.OwnerId && !(u is Satellite))) continue;
            if (tile.Structure != null && tile.Structure.OwnerId != unit.OwnerId) continue;
            tiles.Add(position);
        }
        return tiles.OrderBy(p => Map.GetTile(p).Units.Count(u => !(u is Satellite))).ToList();
    }

    /// <summary>Lands a passenger on a tile next to the transport. It cannot move again this turn.</summary>
    public bool UnloadFromTransport(Transport transport, LandUnit unit, TilePosition target)
    {
        if (!transport.LoadedUnits.Contains(unit) || !GetUnloadTiles(transport, unit).Contains(target))
            return false;

        transport.LoadedUnits.Remove(unit);
        unit.CarriedBy = null;
        unit.Position = target;
        unit.MovementPoints = 0;

        Tile tile = Map.GetTile(target);
        tile.Units.Add(unit);
        tile.OwnerId = unit.OwnerId;
        return true;
    }

    /// <summary>
    /// Sends a docked aircraft up from its carrier onto a free neighbouring tile, refuelled.
    /// False if every neighbouring tile is taken.
    /// </summary>
    public bool LaunchFromCarrier(Carrier carrier, AirUnit aircraft)
    {
        if (!carrier.DockedAircraft.Contains(aircraft) || carrier.Position.X < 0)
            return false;

        TilePosition position = FindAdjacentEmptyTile(carrier.Position, aircraft);
        if (position.X == -1)
            return false;

        carrier.DockedAircraft.Remove(aircraft);
        aircraft.CarriedBy = null;
        aircraft.HomeBaseId = -1;      // airborne
        aircraft.Fuel = aircraft.MaxFuel;
        aircraft.Position = position;
        Map.GetTile(position).Units.Add(aircraft);
        return true;
    }

    /// <summary>
    /// Removes every unit whose transport or carrier has been destroyed. Combat removes a
    /// sunk ship from the map in several places (the player's attack, the AI's, turn
    /// processing); calling this afterwards is what keeps its passengers from living on as
    /// units that are on no tile, can never be reached, and block their owner's elimination.
    /// </summary>
    public void PurgeLostCargo()
    {
        // Repeated until nothing more goes: a lost orbital station takes its docked shuttles, and each shuttle its
        // troops. In one pass, troops listed before their shuttle saw it still alive and lived on aboard nothing.
        for (bool lost = true; lost;)
        {
            lost = false;
            foreach (Player player in Players)
            {
                foreach (Unit unit in player.Units.ToList())
                {
                    Unit? vessel = unit.CarriedBy;
                    if (vessel == null) continue;
                    if (vessel.Life > 0 && player.Units.Contains(vessel)) continue;

                    lost = true;
                    unit.Life = 0;
                    unit.CarriedBy = null!;   // CarriedBy predates nullable; null means aboard nothing
                    player.Units.Remove(unit);
                    if (vessel is Transport transport && unit is LandUnit passenger) transport.LoadedUnits.Remove(passenger);
                    if (vessel is Carrier carrier && unit is AirUnit plane) carrier.DockedAircraft.Remove(plane);
                    if (vessel is Shuttle shuttle && unit is LandUnit rider) shuttle.Cargo.Remove(rider);
                    if (vessel is OrbitalStation station && unit is Shuttle docked) station.Docked.Remove(docked);
                    ProductionMessages.Enqueue($"💀 {unit.GetName()} lost with the {(vessel is Satellite sat ? sat.DisplayName : vessel.GetName())}.");
                }
            }
        }
    }

    /// <summary>
    /// Numbers the land masses: tiles a land unit can walk between share a number, water
    /// is 0. Bridges count as land. Used to tell whether somewhere can be reached on foot.
    /// </summary>
    public int[,] ComputeLandmasses()
    {
        var ids = new int[Map.Width, Map.Height];
        int next = 0;
        var queue = new Queue<TilePosition>();

        bool Walkable(Tile tile) =>
            tile.HasBridge || (tile.Terrain != TerrainType.Ocean && tile.Terrain != TerrainType.CoastalWater);

        for (int x = 0; x < Map.Width; x++)
            for (int y = 0; y < Map.Height; y++)
            {
                if (ids[x, y] != 0 || !Walkable(Map.GetTile(new TilePosition(x, y)))) continue;

                ids[x, y] = ++next;
                queue.Enqueue(new TilePosition(x, y));
                while (queue.Count > 0)
                {
                    TilePosition current = queue.Dequeue();
                    foreach (var (dx, dy) in EightDirections)
                    {
                        var neighbour = new TilePosition(current.X + dx, current.Y + dy);
                        Tile tile = Map.GetTile(neighbour);
                        if (tile == null || ids[neighbour.X, neighbour.Y] != 0 || !Walkable(tile)) continue;
                        ids[neighbour.X, neighbour.Y] = next;
                        queue.Enqueue(neighbour);
                    }
                }
            }
        return ids;
    }

    // ===================== Mining & supply lines =====================

    private static readonly (int dx, int dy)[] EightDirections =
    {
        (-1,-1),(0,-1),(1,-1),(-1,0),(1,0),(-1,1),(0,1),(1,1)
    };

    private static readonly HashSet<TerrainType> SupplyTerrain = new HashSet<TerrainType>
    {
        TerrainType.Land, TerrainType.Plains, TerrainType.Forest, TerrainType.Hills, TerrainType.Mountain
    };

    // All structures must draw from the same allocator as CreateStructure —
    // a second, non-advancing ID scheme produced duplicate StructureIds, which
    // corrupts HomeBaseId lookups (aircraft stuck in hangars, patrol duplication).
    private int NextStructureId() => nextStructureId++;

    // Build a mine on the miner's tile, consuming the miner. Returns the mine or null.
    public Mine BuildMine(Miner miner, Player player)
    {
        var tile = Map.GetTile(miner.Position);
        if (tile == null) return null;
        if (!ResourceRegistry.IsMineable(tile.Resource)) return null; // not a resource tile
        if (tile.Structure != null) return null;                       // tile already occupied

        var mine = new Mine(tile.Resource)
        {
            StructureId = NextStructureId(),
            OwnerId = player.PlayerId,
            Position = miner.Position
        };
        tile.Structure = mine;
        tile.OwnerId = player.PlayerId;
        player.Structures.Add(mine);

        // The miner is consumed building the mine.
        tile.Units.Remove(miner);
        player.Units.Remove(miner);

        UpdateSupplyLines();
        return mine;
    }

    // BFS over land terrain (ignoring units) to the mine owner's nearest Base/City.
    private List<TilePosition> FindSupplyPath(Mine mine)
    {
        var start = mine.Position;
        var visited = new HashSet<TilePosition> { start };
        var cameFrom = new Dictionary<TilePosition, TilePosition>();
        var queue = new Queue<TilePosition>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            var curTile = Map.GetTile(cur);

            if (!cur.Equals(start) && curTile.Structure != null &&
                curTile.Structure.OwnerId == mine.OwnerId &&
                (curTile.Structure is Base || curTile.Structure is City))
            {
                var path = new List<TilePosition>();
                var node = cur;
                while (!node.Equals(start)) { path.Add(node); node = cameFrom[node]; }
                path.Add(start);
                path.Reverse();
                return path;
            }

            foreach (var d in EightDirections)
            {
                var np = new TilePosition(cur.X + d.dx, cur.Y + d.dy);
                if (!Map.IsValidPosition(np) || visited.Contains(np)) continue;
                var nt = Map.GetTile(np);
                bool isGoal = nt.Structure != null && nt.Structure.OwnerId == mine.OwnerId &&
                              (nt.Structure is Base || nt.Structure is City);
                if (!SupplyTerrain.Contains(nt.Terrain) && !isGoal) continue;
                visited.Add(np);
                cameFrom[np] = cur;
                queue.Enqueue(np);
            }
        }
        return new List<TilePosition>();
    }

    // A Full Siege is declared when all 4 cardinal tiles adjacent to a city/base
    // are occupied by enemy units. The besieged structure earns no resources.
    public void UpdateSiegeStatus()
    {
        var cardinals = new (int dx, int dy)[] { (0,-1),(0,1),(-1,0),(1,0) };

        foreach (var player in Players)
        {
            foreach (var structure in player.Structures)
            {
                if (!(structure is Base || structure is City)) continue;

                bool allBlocked = true;
                foreach (var (dx, dy) in cardinals)
                {
                    var pos = new TilePosition(structure.Position.X + dx, structure.Position.Y + dy);
                    if (!Map.IsValidPosition(pos)) continue; // off-map edge — don't count against siege

                    var tile = Map.GetTile(pos);
                    bool hasEnemy = tile.Units.Any(u => u.OwnerId != player.PlayerId && !(u is Satellite));
                    if (!hasEnemy) { allBlocked = false; break; }
                }

                bool wasSieged = structure.IsUnderFullSiege;
                structure.IsUnderFullSiege = allBlocked;

                if (allBlocked && !wasSieged)
                    ProductionMessages.Enqueue($"🔴 FULL SIEGE declared on {structure.GetName()}! No resources will be earned while surrounded.");
                else if (!allBlocked && wasSieged)
                    ProductionMessages.Enqueue($"🟢 Siege of {structure.GetName()} has been broken!");
            }
        }
    }

    // Recompute every mine's supply path + connectivity, and auto-stop any disrupting sapper
    // that is no longer sitting on an enemy supply line.
    /// <summary>How many of one player's units may share a tile. Satellites, in orbit, are not counted.</summary>
    public const int MaxUnitsPerTile = 3;

    // Whether a tile has no room for one more of the mover's side. A unit moved by hand
    // may join up to two others; a unit on a route or patrol was stopped by ANY friendly
    // unit on the tile ahead - including a satellite passing over it - and so sat with
    // movement it could not use while the route was perfectly passable.
    private static bool TileIsFullFor(Unit mover, Tile tile) =>
        tile.Units.Count(u => u.OwnerId == mover.OwnerId && !ReferenceEquals(u, mover) && !(u is Satellite)) >= MaxUnitsPerTile;

    /// <summary>
    /// Why a unit on a waypoint route has stopped short this turn with movement left, in
    /// words for the player; null when it has not, or has no such route.
    /// </summary>
    public string RouteHoldReason(Unit unit)
    {
        AutomaticOrder order = AutomaticOrdersQueue.FirstOrDefault(o =>
            ReferenceEquals(o.Unit, unit) && (o.OrderType == AutomaticOrderType.MoveTo || o.OrderType == AutomaticOrderType.ReturnToBase));
        if (order == null || unit.Position.X < 0 || unit.MovementPoints <= 0) return null;

        List<TilePosition> path = Map.FindPath(unit.Position, order.Destination, unit);
        if (path.Count < 2) return "No way through to the destination from here.";

        Tile next = Map.GetTile(path[1]);
        double cost = next.GetMovementCost(unit);
        if (cost > unit.MovementPoints)
            return $"Next tile is {next.Terrain}: costs {cost:0.#} movement, {unit.MovementPoints:0.#} left. It moves on next turn.";
        if (TileIsFullFor(unit, next))
            return $"Waiting: the tile ahead already holds {MaxUnitsPerTile} of your units.";
        if (next.Units.Any(u => u.OwnerId != unit.OwnerId && !(u is Satellite)))
            return "An enemy is on the tile ahead.";
        return null;
    }

    /// <summary>One mine's supply line as it concerns a particular tile.</summary>
    public sealed class SupplyLineInfo
    {
        public Mine Mine;

        /// <summary>The base or city the line runs to; null when the mine has no land route to one.</summary>
        public Structure Destination;

        /// <summary>The enemy sapper disrupting the line, if that is why it is cut.</summary>
        public Unit? CutBy;

        /// <summary>The destination is under full siege, so nothing is delivered though the line is whole.</summary>
        public bool DestinationBesieged;

        public bool Delivering => Mine.IsConnected && !DestinationBesieged;
        public double YieldPerTurn => ResourceRegistry.Get(Mine.Resource).YieldPerTurn;
    }

    /// <summary>
    /// The supply lines that cross a tile, as far as a player knows them: their own, and
    /// those of any enemy mine they can see at the moment. (A line is known by its mine;
    /// an enemy line whose mine is out of sight is not reported.)
    /// </summary>
    public List<SupplyLineInfo> SupplyLinesThrough(TilePosition tile, Player viewer)
    {
        var lines = new List<SupplyLineInfo>();
        foreach (Player owner in Players)
            foreach (Mine mine in owner.Structures.OfType<Mine>())
            {
                if (mine.SupplyPath == null || !mine.SupplyPath.Contains(tile)) continue;
                bool known = owner == viewer
                    || (viewer.FogOfWar.TryGetValue(mine.Position, out VisibilityLevel seen) && seen == VisibilityLevel.Visible);
                if (!known) continue;
                lines.Add(DescribeSupplyLine(mine));
            }
        return lines;
    }

    /// <summary>A mine's own supply line: where it goes and whether it is delivering.</summary>
    public SupplyLineInfo DescribeSupplyLine(Mine mine)
    {
        var info = new SupplyLineInfo { Mine = mine };
        if (mine.SupplyPath == null || mine.SupplyPath.Count == 0) return info;

        info.Destination = Map.GetTile(mine.SupplyPath[mine.SupplyPath.Count - 1])?.Structure;
        info.DestinationBesieged = info.Destination != null && info.Destination.IsUnderFullSiege;
        if (!mine.IsConnected)
            info.CutBy = SupplyBlocker(mine);
        return info;
    }

    /// <summary>
    /// The enemy sapper blocking a mine's supply line, or null. Only a sapper set to disrupt the line
    /// (IsDisruptingSupply) blocks it; any other enemy unit may stand on it and change nothing. This is
    /// the player's rule, kept on purpose: cutting a line is a sapper's job. Asked live, so the map shows a
    /// block the moment it happens; income reads IsConnected, which UpdateSupplyLines sets from this at the
    /// start of each round.
    /// A sapper on a square inside one of the mine owner's comms footprints (Player.CommsCovers; the plan's Part 3)
    /// cuts nothing; the line is only cut where a sapper stands outside every one of them. An enemy's comms satellite
    /// protects only that enemy's lines.
    /// </summary>
    public Unit? SupplyBlocker(Mine mine) => SupplyBlocker(mine, out _);

    /// <param name="shielded">Whether a disrupting sapper is on the line but every one of them is inside the owner's
    /// comms cover: a line a comms satellite kept open (the playthrough counts them).</param>
    private Unit? SupplyBlocker(Mine mine, out bool shielded)
    {
        shielded = false;
        if (mine.SupplyPath == null || mine.SupplyPath.Count == 0) return null;
        Player? owner = Players.FirstOrDefault(p => p.PlayerId == mine.OwnerId);
        foreach (TilePosition at in mine.SupplyPath)
        {
            Tile tile = Map.GetTile(at);
            if (tile == null) continue;
            foreach (Unit unit in tile.Units)
                if (unit.OwnerId != mine.OwnerId && unit.IsDisruptingSupply)
                {
                    // Not return null: another sapper further along, outside the cover, still cuts it
                    if (owner != null && owner.CommsCovers(at)) { shielded = true; continue; }
                    shielded = false;
                    return unit;
                }
        }
        return null;
    }

    /// <summary>Supply lines that a disrupting sapper would have cut but a comms satellite kept open, counted once a
    /// round each by UpdateSupplyLines. Not saved: a feed the playthrough reads and clears, like Launches.</summary>
    public int LinesKeptOpenByComms;

    // The mines whose lines a sapper had cut at the last round-start pass, for ENN's cut and restored reports. Not
    // saved: the first pass after a load only takes stock, so a line already cut is not told again as news.
    private HashSet<int>? newsCutLines;

    /// <param name="roundStart">The once-a-round pass (ProcessTurnMechanics), the one that settles income. Only it counts
    /// cut lines (Player.SupplyLinesCut) and lines kept open: the window, mine building and the AI call this again
    /// mid-turn, which would count the same cut several times a round.</param>
    public void UpdateSupplyLines(bool roundStart = false)
    {
        var mines = new List<Mine>();
        foreach (var p in Players)
            foreach (var s in p.Structures)
                if (s is Mine m) { m.SupplyPath = FindSupplyPath(m); mines.Add(m); }

        foreach (var m in mines)
        {
            if (m.SupplyPath == null || m.SupplyPath.Count == 0) { m.IsConnected = false; continue; }
            m.IsConnected = SupplyBlocker(m, out bool shielded) == null;
            if (!roundStart) continue;
            if (shielded) LinesKeptOpenByComms++;
            if (!m.IsConnected && Players.FirstOrDefault(p => p.PlayerId == m.OwnerId) is Player owner) owner.SupplyLinesCut++;
        }

        // ENN: a line a sapper has cut since the last round, or one open again. Cut means a sapper on it, not merely
        // unconnected: a line whose destination is gone has no path, and that is not a cut.
        if (roundStart)
        {
            var cut = new HashSet<int>(mines.Where(m => m.SupplyPath != null && m.SupplyPath.Count > 0 && !m.IsConnected).Select(m => m.StructureId));
            if (newsCutLines != null)
                foreach (Mine m in mines)
                {
                    bool now = cut.Contains(m.StructureId), was = newsCutLines.Contains(m.StructureId);
                    if (now == was || (!now && !m.IsConnected)) continue;
                    string? destination = Map.GetTile(m.SupplyPath[m.SupplyPath.Count - 1])?.Structure?.GetName();
                    Report(new NewsEvent { Kind = now ? NewsKind.SupplyCut : NewsKind.SupplyRestored, SubjectId = m.OwnerId, Place = m.GetName(), Destination = destination });
                }
            newsCutLines = cut;
        }

        // Auto-stop disrupting sappers not on any enemy mine's path.
        foreach (var p in Players)
            foreach (var u in p.Units)
                if (u.IsDisruptingSupply &&
                    !mines.Any(m => m.OwnerId != u.OwnerId && m.SupplyPath.Contains(u.Position)))
                    u.IsDisruptingSupply = false;
    }

    // Remove mines reduced to 0 HP (military destroyed them — no husk, no capture).
    public void RemoveDestroyedMines()
    {
        foreach (var p in Players)
        {
            var dead = p.Structures.OfType<Mine>().Where(m => m.Life <= 0).ToList();
            foreach (var m in dead)
            {
                p.Structures.Remove(m);
                var tile = Map.GetTile(m.Position);
                if (tile != null && tile.Structure == m) tile.Structure = null;
            }
        }
    }

    // ===================== Bombs =====================

    /// <summary>Life a hydrogen bomb takes from the structure it is dropped on. It never misses.</summary>
    public const int HydrogenBombDamage = 100;

    /// <summary>
    /// The chance a bomber's load lands on a structure: the bigger the target, the easier
    /// it is to hit. A bomber used to roll against the structure's defence like a tank
    /// driving at it, and missed a city about as often as it hit one.
    /// </summary>
    public static double BombHitChance(Structure structure) =>
        structure is City ? 0.95 : structure is Base ? 0.80 : 0.70;   // a mine, or anything smaller

    // What a load that lands does is StructureDamage, the same scale every other unit's
    // hit on a structure uses: 0.6 to 1.4 times Power, so 6 to 14 for a Bomber (Power 10),
    // 10 on average. It had its own scale of 1 to 7, set when a tank's hit did 1; once a
    // tank did 3 to 7 a bomber with twice the Power was doing less than one. Walls and a
    // garrison do not stop a bomb: defence plays no part in whether or how hard it lands.

    // One strike on a structure, by bomb or by gun: a roll to hit, and if it lands a second
    // roll for the damage. Shared by every way of attacking a structure, so the replay the
    // player is shown and the warnings they are given cannot differ between them.
    private CombatResult StrikeStructure(Unit attacker, Structure structure, double hitChance, Func<int, int> damageForRoll)
    {
        Relations.Attacked(this, attacker.OwnerId, structure.OwnerId);   // as CalculateCombat: every strike on a structure
        var result = new CombatResult { Attacker = attacker, Defender = null, DefendingStructure = structure, Rounds = new List<CombatRound>() };
        var round = new CombatRound();
        int lifeBefore = structure.Life;

        round.AttackerRoll = Random.Shared.Next(1, 101);
        bool hit = round.AttackerRoll <= (int)Math.Round(hitChance * 100);
        if (hit)
        {
            round.DefenderRoll = Random.Shared.Next(1, 101);
            int damage = damageForRoll(round.DefenderRoll);
            structure.Life = Math.Max(0, structure.Life - damage);
            result.DamageDealt = lifeBefore - structure.Life;
            structure.LastAttackedTurn = TurnNumber;   // suppress healing for this turn and next
        }
        round.AttackerWon = hit;
        round.AttackerScore = hit ? 100 : 0;
        round.DefenderScore = hit ? 0 : 100;
        round.AttackerLifeAfter = attacker.Life;
        round.DefenderLifeAfter = structure.Life;

        result.Rounds.Add(round);
        result.AttackerWon = structure.Life <= 0;
        result.StructureDestroyed = structure.Life <= 0;
        WarnIfFailing(structure, lifeBefore);
        return result;
    }

    // A human whose city or base is being worn down is told as it passes half its life,
    // and again at a quarter. A string of "-1"s floating over a city was easy to shrug
    // off; this says how far it has gone.
    private void WarnIfFailing(Structure structure, int lifeBefore)
    {
        if (!(structure is City || structure is Base) || structure.Life >= lifeBefore) return;
        Player owner = Players.FirstOrDefault(p => p.PlayerId == structure.OwnerId);
        if (owner == null || owner.IsAI) return;

        double before = lifeBefore / (double)structure.MaxLife, now = structure.Life / (double)structure.MaxLife;
        if (structure.Life <= 0)
            ProductionMessages.Enqueue($"🔴 {structure.GetName()} has no defences left. The next enemy to walk in takes it.");
        else if (before > 0.25 && now <= 0.25)
            ProductionMessages.Enqueue($"🔴 {structure.GetName()} is close to falling: {structure.Life}/{structure.MaxLife}. Relieve it now.");
        else if (before > 0.5 && now <= 0.5)
            ProductionMessages.Enqueue($"⚠ {structure.GetName()} has lost half its defences: {structure.Life}/{structure.MaxLife}.");
    }

    // ===================== Guns against walls =====================

    /// <summary>
    /// The chance a unit's attack on a structure lands. More Power hits more often; the
    /// structure's defence (its walls and garrison, fading as it is damaged) hits back
    /// against that. A Tank on a full-strength city lands about 45 in 100; Artillery 66;
    /// a Battleship 80; an Army 17.
    ///
    /// It replaces a roll-off, attacker's d100 + Power against defender's d100 + defence,
    /// under which a Tank (Power 5) hit a city (defence 50) about 15 times in 100, and
    /// then nearly always for 1 of its 60 life. A city under attack by tanks lost a point
    /// or two a turn and healed it back: there was nothing to be alarmed about.
    /// </summary>
    public static double StructureHitChance(Unit attacker, Structure structure)
    {
        if (attacker.Attack <= 0) return 0;
        double defense = structure.GetDefenseBonus() * (structure.Life / (double)Math.Max(1, structure.MaxLife));
        return Math.Clamp(0.30 + 0.07 * attacker.Attack - 0.004 * defense, 0.10, 0.95);
    }

    /// <summary>
    /// What a hit that lands does, from one d100 roll: between 0.6 and 1.4 times the
    /// attacker's Power, at least 1. A Tank does 3 to 7, Artillery 5 to 11, a Battleship
    /// 6 to 14, an Army 1.
    /// </summary>
    public static int StructureDamage(int roll, Unit attacker) =>
        Math.Max(1, (int)Math.Round(attacker.Attack * (0.6 + 0.8 * roll / 100.0)));

    /// <summary>A hydrogen bomb on a structure: a certain hit for HydrogenBombDamage. A nuclear strike, as an ICBM's
    /// is, for what the world feels about it (Relations.Nuclear).</summary>
    public CombatResult DropHydrogenBomb(Unit bomber, Structure structure)
    {
        Relations.Nuclear(this, bomber.OwnerId, new[] { structure.OwnerId });
        return StrikeStructure(bomber, structure, 1.0, _ => HydrogenBombDamage);
    }

    // ===================== Mission fuel =====================

    /// <summary>Whether an aircraft sent on a bombing run comes back, and the sums behind it.</summary>
    public struct MissionFuel
    {
        public bool Returns;
        public int RoundsNeeded;   // rounds of fuel the trip takes
        public int Fuel;           // rounds of fuel it has for it
        public Structure Home;     // where it would land; null when there is nowhere
    }

    private static int Tiles(TilePosition a, TilePosition b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    /// <summary>
    /// The bomber flies out, bombs, then makes for its owner's base or city nearest the
    /// target. Fuel burns one a round and it must land with some left, so it needs as many
    /// rounds of fuel as the two legs take. A tanker fills it up on the way, leaving a full
    /// tank for the leg home.
    /// </summary>
    public MissionFuel BomberMissionFuel(Bomber bomber, TilePosition target, Player owner, bool tanker)
    {
        Structure home = owner.Structures.Where(s => s is Base || s is City)
                              .OrderBy(s => Tiles(s.Position, target)).FirstOrDefault();
        int roundsOut = Math.Max(1, (int)Math.Ceiling(Tiles(bomber.Position, target) / bomber.MaxMovementPoints));
        int roundsBack = home == null ? 0 : Math.Max(1, (int)Math.Ceiling(Tiles(target, home.Position) / bomber.MaxMovementPoints));
        var check = new MissionFuel { Home = home };
        if (tanker) { check.RoundsNeeded = roundsBack; check.Fuel = bomber.MaxFuel; }
        else        { check.RoundsNeeded = roundsOut + roundsBack; check.Fuel = bomber.Fuel; }
        check.Returns = home != null && check.Fuel >= check.RoundsNeeded;
        return check;
    }

    /// <summary>
    /// An escort flies at the bomber's pace and is brought home when the bombs have fallen,
    /// so it needs fuel for the outward leg only, and none at all beside a tanker.
    /// </summary>
    public MissionFuel EscortMissionFuel(AirUnit escort, Bomber bomber, TilePosition target, Player owner, bool tanker)
    {
        Structure home = owner.Structures.Where(s => s is Base || s is City)
                              .OrderBy(s => Tiles(s.Position, target)).FirstOrDefault();
        int roundsOut = Math.Max(1, (int)Math.Ceiling(Tiles(bomber.Position, target) / bomber.MaxMovementPoints));
        var check = new MissionFuel { Home = home, RoundsNeeded = tanker ? 0 : roundsOut, Fuel = escort.Fuel };
        check.Returns = home != null && check.Fuel >= check.RoundsNeeded;
        return check;
    }

    // ===================== Patrols =====================

    public const int MaxPatrolWaypoints = 8;

    /// <summary>
    /// The route of a patrol: the start, then each waypoint in the order it was set. The
    /// patrol goes round it and round again (the engine wraps from the last waypoint to
    /// the start). It used to be flown out and back along itself and took two waypoints at
    /// most, so a unit given A, B went A, B, A, start and looked as if it never left A and B.
    /// </summary>
    public static List<TilePosition> PatrolCircuit(TilePosition start, IEnumerable<TilePosition> waypoints)
    {
        var route = new List<TilePosition> { start };
        route.AddRange(waypoints);
        return route;
    }

    public CombatResult AttackStructure(Unit attacker, Structure structure)
    {
        if (attacker is Bomber)
            return StrikeStructure(attacker, structure, BombHitChance(structure), roll => StructureDamage(roll, attacker));

        return StrikeStructure(attacker, structure, StructureHitChance(attacker, structure), roll => StructureDamage(roll, attacker));
    }
    private int GetAttackBonus(Unit attacker, Unit defender)
    {
        int bonus = 0;

        // Tank vs Army
        if (attacker is Tank && defender is Army)
            bonus += 5;

        // Fighter vs Bomber
        if (attacker is Fighter && defender is Bomber)
            bonus += 5;

        // Destroyer vs Submarine
        if (attacker is Destroyer && defender is Submarine)
            bonus += 5;

        // Submarine vs large ships
        if (attacker is Submarine && (defender is Carrier || defender is Battleship))
            bonus += 3;

        // Anti-Aircraft vs Air units
        if (attacker is AntiAircraft && defender is AirUnit)
            bonus += 8;

        // Artillery vs structures
        if (attacker is Artillery)
        {
            var defenderTile = Map.GetTile(defender.Position);
            if (defenderTile.Structure != null)
                bonus += 5;
        }

        // Bomber vs structures
        if (attacker is Bomber)
        {
            var defenderTile = Map.GetTile(defender.Position);
            if (defenderTile.Structure != null)
                bonus += 5;
        }

        return bonus;
    }

    /// <summary>
    /// What a defender on this terrain adds to its roll in combat. This, not
    /// Tile.GetDefenseBonus, is the terrain bonus the fights use.
    /// </summary>
    public static int GetTerrainDefenseBonus(TerrainType terrain)
    {
        return terrain switch
        {
            TerrainType.Mountain => 10,
            TerrainType.Hills => 5,
            TerrainType.Forest => 3,
            TerrainType.CoastalWater => 2,
            _ => 0
        };
    }

    public bool IsPlayerEliminated(Player player)
    {
        // A neutral country is never out of the game: it takes no turn, so losing everything changes nothing, and it
        // has no elimination news. Saying so here keeps every elimination path (CheckForEliminatedPlayers, the AI's
        // battle results with their messages) and the window's game-over test away from neutrals at once.
        if (player.IsNeutral) return false;

        // Every unit the player has, wherever it is: Units also holds what is aboard a ship or docked at an orbital
        // station (troops in a shuttle wait there off the map), so a power down to its troops in orbit is not out
        int unitsOnMap = player.Units.Count;

        // Count units in storage at structures
        int unitsInStorage = 0;
        foreach (var structure in player.Structures)
        {
            if (structure is Base baseStructure)
            {
                unitsInStorage += baseStructure.Airport.Count;
                unitsInStorage += baseStructure.Barracks.Count;
                unitsInStorage += baseStructure.MotorPool.Count;
                unitsInStorage += baseStructure.Shipyard.Count;
            }
            else if (structure is City city)
            {
                unitsInStorage += city.Airport.Count;
                unitsInStorage += city.Barracks.Count;
                unitsInStorage += city.MotorPool.Count;
            }
        }

        int totalUnits = unitsOnMap + unitsInStorage;

        // A player is eliminated only if they have no bases/cities AND no units anywhere.
        // Mines don't count — a lone remote mine can't produce anything or win.
        int productiveStructures = player.Structures.Count(s => s is Base || s is City);
        return productiveStructures == 0 && totalUnits == 0;
    }

    // Vehicles are LandUnits but live in the motor pool, not the barracks
    public static bool IsMotorPoolUnit(Unit unit) =>
        unit is Tank || unit is Artillery || unit is AntiAircraft;

    /// <summary>
    /// Whether a unit can make a city or base its home from where it stands: it must be on
    /// or beside one of its owner's. Gives the structure, nearest first.
    /// </summary>
    public bool CanSetHome(Unit unit, out Structure home, out string reason)
    {
        home = null;
        reason = null;
        Player owner = Players.FirstOrDefault(p => p.PlayerId == unit.OwnerId);
        if (owner == null || unit.Position.X < 0) { reason = "The unit must be on the map."; return false; }
        home = owner.Structures.Where(s => (s is City || s is Base) && s.StructureId != unit.HomeStructureId
                                           && Tiles(s.Position, unit.Position) <= 1)
                    .OrderBy(s => Tiles(s.Position, unit.Position)).FirstOrDefault();
        if (home == null) reason = "Move onto or beside one of your cities or bases (other than its present home) to rehome there.";
        return home != null;
    }

    public bool SetHome(Unit unit)
    {
        if (!CanSetHome(unit, out Structure home, out _)) return false;
        unit.HomeStructureId = home.StructureId;
        return true;
    }

    private void DeliverRehomeUnit(Unit unit, Structure dest, Player player)
    {
        unit.HomeStructureId = dest.StructureId;   // its new home keeps it from now on (Upkeep)
        // Stored units are off-map at (-1,-1), same as production/park/land. A stored
        // unit with a real position looks deployable to the AI and the Next-Unit cycle.
        var stored = new TilePosition(-1, -1);

        if (unit is AirUnit airUnit)
        {
            int maxAir = dest is Base ? Base.MAX_AIRPORT_CAPACITY : City.MAX_AIRPORT_CAPACITY;
            var airport = dest is Base db ? db.Airport.Cast<AirUnit>() : ((City)dest).Airport.Cast<AirUnit>();
            if (airport.Count() < maxAir)
            {
                if (dest is Base db2) db2.Airport.Add(airUnit);
                else if (dest is City dc2) dc2.Airport.Add(airUnit);
                airUnit.HomeBaseId = dest.StructureId;
                airUnit.Fuel = airUnit.MaxFuel;
                airUnit.Position = stored;
            }
            else
            {
                // Airport full — circle over the base, airborne (burns fuel, can land later)
                airUnit.Position = dest.Position;
                airUnit.HomeBaseId = -1;
                Map.GetTile(dest.Position).Units.Add(airUnit);
                ProductionMessages.Enqueue($"⚠ Airport at {dest.GetName()} full — {airUnit.GetName()} is circling overhead.");
            }
        }
        else if (IsMotorPoolUnit(unit))
        {
            unit.Position = stored;
            if (dest is Base db) db.MotorPool.Add(unit);
            else if (dest is City dc) dc.MotorPool.Add(unit);
        }
        else if (unit is LandUnit landUnit)
        {
            int maxBar = dest is Base ? Base.MAX_BARRACKS_CAPACITY : City.MAX_BARRACKS_CAPACITY;
            var barracks = dest is Base db ? db.Barracks.Cast<LandUnit>() : ((City)dest).Barracks.Cast<LandUnit>();
            if (barracks.Count() < maxBar)
            {
                landUnit.Position = stored;
                if (dest is Base db2) db2.Barracks.Add(landUnit);
                else if (dest is City dc2) dc2.Barracks.Add(landUnit);
            }
            else
            {
                landUnit.Position = dest.Position;
                Map.GetTile(dest.Position).Units.Add(landUnit);
                ProductionMessages.Enqueue($"⚠ Barracks at {dest.GetName()} full — {landUnit.GetName()} deployed outside.");
            }
        }
        else
        {
            unit.Position = stored;
            if (dest is Base db) db.MotorPool.Add(unit);
            else if (dest is City dc) dc.MotorPool.Add(unit);
        }
    }

    public void CheckForEliminatedPlayers()
    {
        // Don't check for elimination in the first few turns - players need time to establish
        if (TurnNumber <= 3)
            return;

        foreach (var player in Players.ToList())
        {
            // Only check AI players for automatic elimination
            if (player.IsAI && IsPlayerEliminated(player) && !player.HasBeenEliminated)
            {
                MarkEliminated(player);
                ProductionMessages.Enqueue($"💀 {player.Name} has been eliminated from the game!");
            }
        }

        // The other way a game ends: everyone still holding a city or base is allied with everyone else
        // (Relations.OnlyAlliesRemain). The window and the playthrough end the game on it; this says so once.
        if (Relations.OnlyAlliesRemain(this) && !toldAlliesRemain)
        {
            toldAlliesRemain = true;
            ProductionMessages.Enqueue("🏆 Only allies remain: " + string.Join(", ", Relations.Holders(this).Select(p => p.Name)) + ". The war is over.");
        }
    }

    // Whether the end by alliance has been told. Not saved: a loaded game that is already over says so once more.
    private bool toldAlliesRemain;

    /// <summary>
    /// Takes a player out of the game. Every place that eliminates a player comes through
    /// here. IsPlayerEliminated does not count mines, so a power whose last unit died while
    /// it still held a remote mine was marked out with the mine left in its list, on the
    /// map and on its supply lines (the playthrough's "marked eliminated still has units or
    /// structures"). Nobody is left to work them, and there is no neutral owner to hand
    /// them to, so the mines are abandoned: off the map, as a destroyed mine is, which
    /// leaves the resource free for another power's miner.
    /// </summary>
    public void MarkEliminated(Player player)
    {
        if (player.IsNeutral) return;   // never out (IsPlayerEliminated); a second guard for a caller that does not ask
        player.HasBeenEliminated = true;
        foreach (var mine in player.Structures.OfType<Mine>().ToList())
        {
            player.Structures.Remove(mine);
            var tile = Map.GetTile(mine.Position);
            if (tile != null && tile.Structure == mine) tile.Structure = null!;
        }
    }

    public void ProcessSapperBuilding(Player player)
    {
        foreach (var unit in player.Units.OfType<Sapper>().ToList())
        {
            if (unit.IsBuildingBase || unit.IsBuildingBridge)
            {
                unit.ProgressBuild();

                if (unit.IsBuildComplete())
                {
                    if (unit.IsBuildingBase)
                    {
                        CompleteBuildBase(unit, player);
                    }
                    else if (unit.IsBuildingBridge)
                    {
                        CompleteBuildBridge(unit, player);
                    }
                }
            }
        }
    }

    private void CompleteBuildBase(Sapper sapper, Player player)
    {
        var tile = Map.GetTile(sapper.BuildTarget);

        // Never under another power's units: an ally may share the square (Relations), and a base finished under its
        // army left that army standing in someone else's base (the playthrough's "land unit stands on an enemy city or
        // base", from the first alliances). The base waits, finished, until the square is clear. A spy in disguise is
        // not seen, and is left standing in the new base as before.
        if (tile.Units.Any(u => u.OwnerId != player.PlayerId && !(u is Satellite) && !(u is Spy { IsRevealed: false })))
            return;

        if (tile.Structure == null)
        {
            var newBase = CreateStructure(typeof(Base), sapper.BuildTarget, player.PlayerId) as Base;

            // Check if near coast for naval production
            bool hasWater = HasAdjacentWater(sapper.BuildTarget);
            newBase.CanProduceNaval = hasWater;
            newBase.HasShipyard = hasWater;

            player.Structures.Add(newBase);
            tile.Structure = newBase;
            tile.OwnerId = player.PlayerId;

            // Queue the base for naming
            CompletedBases.Enqueue((player.PlayerId, newBase));
            // Told by the nearest other city or base: the new one is named only after the round's news has run
            // (MainWindow.ProcessCompletedBuilds), and a computer's never by the playthrough
            Report(new NewsEvent { Kind = NewsKind.BaseFounded, SubjectId = player.PlayerId, Place = NearestPlace(newBase.Position, newBase)!, SeenBy = SeenFrom(newBase.Position) });   // null: open country

            // Remove the sapper from the game (it's destroyed)
            var sapperTile = Map.GetTile(sapper.Position);
            sapperTile.Units.Remove(sapper);
            player.Units.Remove(sapper);
        }

        sapper.ResetBuild();
    }

    private void CompleteBuildBridge(Sapper sapper, Player player)
    {
        var tile = Map.GetTile(sapper.BuildTarget);
        tile.HasBridge = true;

        // Queue the bridge for naming
        CompletedBridges.Enqueue((player.PlayerId, sapper.BuildTarget));
        // By the nearest city or base, as a new base is: the player names the bridge only after the news has run
        Report(new NewsEvent { Kind = NewsKind.BridgeCompleted, SubjectId = player.PlayerId, Place = NearestPlace(sapper.BuildTarget)!, SeenBy = SeenFrom(sapper.BuildTarget) });   // null: open country

        // Remove the sapper from the game (it's destroyed)
        var sapperTile = Map.GetTile(sapper.Position);
        sapperTile.Units.Remove(sapper);
        player.Units.Remove(sapper);

        sapper.ResetBuild();
    }

    private bool HasAdjacentWater(TilePosition pos)
    {
        int[] dx = { -1, 0, 1, 0, -1, 1, -1, 1 };
        int[] dy = { 0, 1, 0, -1, -1, -1, 1, 1 };

        for (int i = 0; i < 8; i++)
        {
            var checkPos = new TilePosition(pos.X + dx[i], pos.Y + dy[i]);
            if (Map.IsValidPosition(checkPos))
            {
                var tile = Map.GetTile(checkPos);
                if (tile.Terrain == TerrainType.Ocean || tile.Terrain == TerrainType.CoastalWater)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public Unit GetBottomUnitInStack(TilePosition position)
    {
        var tile = Map.GetTile(position);
        if (tile.Units.Count == 0)
            return null;

        // Sappers are always at the bottom (attacked last)
        var sapper = tile.Units.FirstOrDefault(u => u is Sapper);
        if (sapper != null)
            return sapper;

        // Otherwise return the first unit
        return tile.Units.First();
    }

    private void ProcessStructureHealing(Player player)
    {
        foreach (var structure in player.Structures)
        {
            // No healing if attacked this turn or last turn
            if (TurnNumber - structure.LastAttackedTurn <= 1)
                continue;

            structure.TurnsSinceLastHeal++;

            if (structure is Base && structure.TurnsSinceLastHeal >= 2 && structure.Life < structure.MaxLife)
            {
                structure.Heal(1);
                structure.TurnsSinceLastHeal = 0;
            }
            else if (structure is City && structure.TurnsSinceLastHeal >= 2 && structure.Life < structure.MaxLife)
            {
                structure.Heal(2);
                structure.TurnsSinceLastHeal = 0;
            }
        }
    }

    /// <summary>
    /// Transfers any mines whose supply path was connected to <paramref name="capturedStructure"/>
    /// from <paramref name="oldOwner"/> to <paramref name="newOwner"/>.
    /// Returns the number of mines transferred.
    /// </summary>
    public int TransferConnectedMines(Structure capturedStructure, Player? oldOwner, Player? newOwner)
    {
        if (oldOwner == null || newOwner == null) return 0;
        // Every capture, the window's three and the AI's three, calls this once with both owners, after the structure
        // has changed hands: the one place a capture is seen as it happens, so the loser's feeling falls here
        Relations.Captured(this, newOwner.PlayerId, oldOwner.PlayerId);

        var minesToTransfer = oldOwner.Structures
            .OfType<Mine>()
            .Where(m => m.SupplyPath != null
                     && m.SupplyPath.Count > 0
                     && m.SupplyPath[m.SupplyPath.Count - 1].Equals(capturedStructure.Position))
            .ToList();

        foreach (var mine in minesToTransfer)
        {
            oldOwner.Structures.Remove(mine);
            mine.OwnerId = newOwner.PlayerId;
            newOwner.Structures.Add(mine);

            // Transfer tile ownership too
            var tile = Map.GetTile(mine.Position);
            if (tile != null) tile.OwnerId = newOwner.PlayerId;
        }

        return minesToTransfer.Count;
    }
}