using System;
using System.Collections.Generic;
using System.Linq;

namespace EmpireGame.Services
{
    /// <summary>
    /// Names for promoted units (Unit.Designation). The player names their own when a unit is promoted
    /// (NameUnitDialog), offered Suggest's name; a computer power's unit is named at once, in the engine, from
    /// its commander's list (ForPower), so ENN can name it in reports too.
    ///
    /// No Random here: the first name the power is not already using is taken, so the self-test can say which
    /// name a unit will get, and two units of one power never share a name while both are alive.
    /// </summary>
    public static class UnitNames
    {
        // Keyed like CommanderCityNames.All (Player.CommanderName): each power's units are named after formations
        // its commander led or is remembered by
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> ByCommander =
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Alexander"]    = new[] { "The Companions", "The Silver Shields", "The Hypaspists", "The Royal Squadron", "The Foot Companions", "The Agrianians", "The Thessalian Horse", "The Shield Bearers" },
            ["Caesar"]       = new[] { "The Tenth Legion", "The Larks", "The Ninth Hispana", "The Thirteenth Gemina", "The Praetorian Cohort", "The Sixth Ferrata", "The Eagle Bearers", "The Fourteenth Gemina" },
            ["Napoleon"]     = new[] { "The Old Guard", "The Young Guard", "The Grand Battery", "The Grognards", "The Imperial Cuirassiers", "The Chasseurs of the Guard", "The Marie-Louises", "The Grenadiers of the Guard" },
            ["Genghis Khan"] = new[] { "The Keshig", "The Night Guard", "The Thousand Arrows", "The Blue Wolves", "The Swift Riders", "The Golden Arrows", "The Steppe Tumen", "The Khan's Own" },
            ["Attila"]       = new[] { "The Scourge", "The Danube Riders", "The Sword of Mars", "The Iron Bows", "The Pannonian Host", "The Hunnic Horse", "The Tisza Guard", "The King's Riders" },
            ["Hannibal"]     = new[] { "The Sacred Band", "The Balearic Slingers", "The Numidian Horse", "The Elephant Corps", "The Libyan Veterans", "The Iberian Foot", "The Alpine Crossers", "The Barcid Guard" },
            ["Patton"]       = new[] { "Hell on Wheels", "The Big Red One", "The Blue Devils", "The Tough 'Ombres", "The Black Panthers", "The Super Sixth", "The Rock of the Marne", "The Spearhead" },
            ["Leonidas"]     = new[] { "The Three Hundred", "The Hippeis", "The Spartiates", "The Thespians", "The Bronze Shields", "The Lacedaemonians", "The Hot Gates", "The Eurotas Guard" },
            ["Washington"]   = new[] { "The Continentals", "The Green Mountain Boys", "The Minutemen", "The Marblehead Mariners", "Morgan's Riflemen", "The Life Guard", "The Delaware Blues", "The Old Line" },
            ["Eisenhower"]   = new[] { "The Screaming Eagles", "The All Americans", "The Rangers", "The Ivy Division", "The Thunderbolts", "The Mighty Eighth", "The Liberators", "The Overlord" },
            ["Mansa Musa"]   = new[] { "The Golden Guard", "The Lions of Mali", "The Royal Bowmen", "The Niger Fleet", "The Mandinka Riders", "The Timbuktu Shields", "The Gold Road", "The Sahel Horse" },
            ["Croesus"]      = new[] { "The Golden Horse", "The Lydian Lancers", "The Sardis Guard", "The Electrum Shields", "The Pactolus Riders", "The Treasure Guard", "The Royal Archers", "The Hermus Host" },
            ["Carnegie"]     = new[] { "The Ironworkers", "The Bessemer Brigade", "The Homestead Guard", "The Steel Men", "The Open Hearth", "The Monongahela", "The Keystone", "The Edgar Thomson" },
            ["Nelson"]       = new[] { "The Band of Brothers", "The Agamemnons", "The Inshore Squadron", "The Fighting Temeraire", "The Victory", "The Trafalgar Line", "The Nile Squadron", "The Captain's Own" },
            ["Yamamoto"]     = new[] { "The Combined Fleet", "The Kido Butai", "The Sea Eagles", "The Kure Squadron", "The Yokosuka Guard", "The Red Sun", "The Southern Force", "The Tokyo Express" },
            ["Drake"]        = new[] { "The Golden Hind", "The Sea Dogs", "The Pelican", "The Revenge", "The Plymouth Hawks", "The Queen's Privateers", "The Spanish Main", "The Channel Guard" },
            ["Richthofen"]   = new[] { "The Flying Circus", "Jasta 11", "The Red Barons", "The Albatros Flight", "Jagdgeschwader 1", "The Red Squadron", "The Iron Crosses", "The Bloody April" },
            ["Yeager"]       = new[] { "Glamorous Glennis", "The Mach Busters", "The Sound Barrier", "The Muroc Flight", "The Right Stuff", "The Test Pilots", "The 357th", "The Hamlin Flight" },
            ["Mitchell"]     = new[] { "The First Provisional", "The Billy Goats", "The St. Mihiel Wing", "The Langley Flight", "The Bombardment Group", "The Mitchell Raiders", "The Air Service", "The Ostfriesland" },
        };

        // A power with no commander (a hand-built game: the self-test, the previews) or one not in the table
        public static readonly IReadOnlyList<string> Fallback = new[]
        {
            "The Iron Legion", "The Vanguard", "The Red Lions", "The Thunderers", "The Night Watch", "The Stormguard", "The Black Eagles", "The Rearguard"
        };

        // What the naming dialog offers the player, by where the unit fights: the plan's "1st Iron Battalion" and
        // "The Grey Wolves" style. The player can type anything; these only save thinking of one.
        private static readonly string[] LandSuggestions =
        {
            "1st Iron Battalion", "The Grey Wolves", "The Stonewall Brigade", "The Desert Foxes", "The Ironsides", "The Highlanders", "The Granite Guard", "The Lions of the Line"
        };
        private static readonly string[] SeaSuggestions =
        {
            "The Sea Wolves", "The Grey Fleet", "The Silent Service", "The Iron Tide", "The Northern Squadron", "The Harbour Guard"
        };
        private static readonly string[] AirSuggestions =
        {
            "The Grey Falcons", "The Night Hawks", "The Thunderbirds", "The Flying Tigers", "The Red Arrows", "The Skyguard"
        };

        /// <summary>Names the power's living units already carry, so a new one is never a twin.</summary>
        private static HashSet<string> InUse(Player owner) =>
            new HashSet<string>(owner.Units.Where(u => !string.IsNullOrWhiteSpace(u.Designation)).Select(u => u.Designation!), StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// A computer power's name for a newly promoted unit: the first in its commander's list (or Fallback) that
        /// none of its units carries; past the end of the list, the list again with a number ("The Old Guard II").
        /// </summary>
        public static string ForPower(Player owner)
        {
            IReadOnlyList<string> names = !string.IsNullOrEmpty(owner.CommanderName) && ByCommander.TryGetValue(owner.CommanderName, out var list)
                ? list : Fallback;
            return FirstFree(names, InUse(owner));
        }

        /// <summary>What the naming dialog offers for a unit with no name yet.</summary>
        public static string Suggest(Player owner, Unit unit)
        {
            string[] names = unit is SeaUnit ? SeaSuggestions : unit is AirUnit ? AirSuggestions : LandSuggestions;
            HashSet<string> used = InUse(owner);
            string? free = names.FirstOrDefault(n => !used.Contains(n));
            if (free != null) return free;
            // With the list used up, a land unit's battalions go on counting ("2nd Iron Battalion"), which reads
            // better than a numeral on a nickname
            if (unit is LandUnit)
                for (int n = 2; ; n++)
                    if (!used.Contains($"{Ordinal(n)} Iron Battalion")) return $"{Ordinal(n)} Iron Battalion";
            return FirstFree(names, used);
        }

        private static string FirstFree(IReadOnlyList<string> names, HashSet<string> used)
        {
            for (int round = 1; ; round++)
                foreach (string name in names)
                {
                    string candidate = round == 1 ? name : $"{name} {Roman(round)}";
                    if (!used.Contains(candidate)) return candidate;
                }
        }

        private static string Ordinal(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

        private static string Roman(int n)
        {
            var parts = new[] { (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
            string result = "";
            foreach (var (value, numeral) in parts)
                while (n >= value) { result += numeral; n -= value; }
            return result;
        }
    }
}
