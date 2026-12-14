using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

/// <summary>
/// The Enterprise News Network's regular commentators. Each has a beat and a voice, and
/// is brought on after a headline to say something about it in character (NewsDesk).
/// The user asked for ENN to read like real news, so they speak as serious correspondents
/// do; only the General is allowed a dry, sarcastic edge.
///
///   Biff Upton, environment correspondent. Earnest. Whatever has happened, he reports what
///   it does to the land, the water and the air, and what it will take to put right.
///
///   Carly Feeble, humanitarian affairs correspondent. Measured. She speaks for the people
///   caught up in it: the wounded, the families, the civilians, and what they need now.
///
///   Albert Sagen and Mindy Curie, science correspondents. Factual. A double act: he gives
///   the wider picture, she the precise detail, each in a sentence or two.
///
///   Gen. George Pattoff (Ret.), military analyst. Experienced and dry. He says what went
///   right or wrong in plain terms, usually with a sarcastic edge. Never about a nuclear
///   weapon: there he is as grave as the others.
///
/// To add a line, add it to the topic it answers. To add a commentator, add an entry:
/// only the topics they would plausibly speak on, so that a comment always fits its story,
/// and a portrait in NewsPortraits (the ENN television shows whoever is speaking).
///
/// The headlines themselves are read by the anchor, Morgan Hale, the newsreader the ENN
/// television shows at the studio desk. The anchor has no lines here and is not one of All:
/// a commentator is brought on after a headline, the anchor reads every one.
/// </summary>
public static class NewsCommentators
{
    /// <summary>What a comment is about. A battle is two topics: it reads differently won and lost.</summary>
    public enum Topic
    {
        BattleLost, BattleWon, CityFallen, CityDestroyed, PowerEliminated, HydrogenBomb,
        SiegeDeclared, SiegeLifted, Deficit, Recovered, AircraftLost, QuietTurn, Space, Reentry, Interception,
        WarReport, FirstContact, ShipSunk, SupplyCut, Technology, Casualties,
        WarDeclared, PactSigned, Betrayal
    }

    public sealed class Commentator
    {
        public string Name;       // as credited on air
        public string Title;      // their beat
        public NewsSpeaker Speaker;   // who the television shows; the science desk is two people, split by Remark.Segments
        public Dictionary<Topic, string[]> Lines = new Dictionary<Topic, string[]>();

        /// <summary>How they are introduced: "ENN military analyst Gen. George Pattoff (Ret.)".</summary>
        public string Credit => $"ENN {Title} {Name}";
    }

    /// <summary>The newsreader. Reads every headline on the ENN television; never brought on as a commentator.</summary>
    public static readonly Commentator Anchor = new Commentator
    {
        Name = "Morgan Hale",
        Title = "anchor",
        Speaker = NewsSpeaker.Anchor
    };

    public static readonly Commentator Biff = new Commentator
    {
        Name = "Biff Upton",
        Title = "environment correspondent",
        Speaker = NewsSpeaker.Biff,
        Lines =
        {
            [Topic.BattleLost] = new[]
            {
                "\"The fighting crossed farmland and wetland. Both will take years to recover from the fuel and munitions left behind.\"",
                "\"Wrecked vehicles leak oil into the ground where they stand. Those sites will need clearing once it is safe.\""
            },
            [Topic.BattleWon] = new[]
            {
                "\"Whoever holds the field now also holds the clean-up. I hope it is planned for.\"",
                "\"Shell craters fill with water and spoil good farmland. That ground will need work before it can be planted again.\""
            },
            [Topic.CityFallen] = new[]
            {
                "\"A new flag does not change the city's water supply. Whoever holds it now is responsible for keeping it clean.\"",
                "\"Cities that change hands often lose their sanitation first. That is the risk to watch in the coming weeks.\""
            },
            [Topic.CityDestroyed] = new[]
            {
                "\"A destroyed city leaves fuel, chemicals and rubble in the rivers downstream. The damage spreads well beyond the ruins.\""
            },
            [Topic.PowerEliminated] = new[]
            {
                "\"The land they held will outlast the war. What matters now is how it is managed by those who take it.\""
            },
            [Topic.Space] = new[]
            {
                "\"Every satellite eventually comes down. I would like to know where this one is expected to land.\"",
                "\"From orbit, the damage to forests and farmland will be plain to see. Perhaps that will help someone repair it.\""
            },
            [Topic.Reentry] = new[]
            {
                "\"Debris from a fallen satellite can contaminate a wide area. The site should be surveyed before anyone returns to it.\"",
                "\"Fuel and batteries survive reentry more often than people think. The ground around the impact needs testing.\""
            },
            [Topic.Interception] = new[]
            {
                "\"The missile was stopped, but its wreckage came down somewhere. That ground needs to be checked for contamination.\"",
                "\"An intercepted warhead can still scatter material over the hills below it. Survey teams should go in before farmers do.\""
            },
            [Topic.HydrogenBomb] = new[]
            {
                "\"Fallout does not stay where the bomb fell. The wind will carry it over farmland for weeks.\"",
                "\"Nothing living near that site will have survived, and the ground will stay contaminated for decades.\""
            },
            [Topic.SiegeDeclared] = new[]
            {
                "\"A city under siege soon loses clean water. That is usually the first crisis, before food.\""
            },
            [Topic.Deficit] = new[]
            {
                "\"With the factories stopped, air quality near the industrial districts should improve. It is the only good news in this.\""
            },
            [Topic.AircraftLost] = new[]
            {
                "\"A crashed aircraft spills whatever fuel it had left where it falls. The site should be found and cleaned up.\""
            },
            [Topic.SupplyCut] = new[]
            {
                "\"A mine with nowhere to send its output keeps digging all the same. The spoil heaps there will be growing.\""
            },
            [Topic.WarDeclared] = new[]
            {
                "\"A new front means new trenches through good soil. That ground will carry the marks long after the war.\""
            },
            [Topic.PactSigned] = new[]
            {
                "\"Fewer battles between them means less fuel and fewer shells in the fields along that border. The land will notice first.\""
            },
            [Topic.QuietTurn] = new[]
            {
                "reports that timber and farm output in the border regions are down this season because of the fighting.",
                "reports that river levels are normal for the time of year, despite the military traffic along their banks.",
                "reminds viewers that a cleared forest takes decades to grow back."
            }
        }
    };

    public static readonly Commentator Carly = new Commentator
    {
        Name = "Carly Feeble",
        Title = "humanitarian affairs correspondent",
        Speaker = NewsSpeaker.Carly,
        Lines =
        {
            [Topic.BattleLost] = new[]
            {
                "\"Behind every unit lost are soldiers who will not come home. Their families deserve to hear it plainly.\"",
                "\"Each defeat sends wounded back from the front. The field hospitals will be busy tonight.\""
            },
            [Topic.BattleWon] = new[]
            {
                "\"A victory still has a cost. The wounded on both sides need care now.\""
            },
            [Topic.CityFallen] = new[]
            {
                "\"For the people living there, what matters now is food, water and safety under the new administration.\"",
                "\"Civilians often leave a captured city. Neighbouring towns should prepare to receive them.\""
            },
            [Topic.CityDestroyed] = new[]
            {
                "\"Those who survived will need shelter and food. Many of them have lost everything they owned.\""
            },
            [Topic.PowerEliminated] = new[]
            {
                "\"Their armies are gone, but their people remain. How they are treated now will matter for years.\""
            },
            [Topic.Space] = new[]
            {
                "\"A satellite can find people in need as easily as it finds targets. I hope it is used for both.\""
            },
            [Topic.Reentry] = new[]
            {
                "\"Anyone near the impact site should be checked for injuries. Debris can fall over a wide area.\""
            },
            [Topic.Interception] = new[]
            {
                "\"Tonight a city was spared. That deserves to be said clearly.\""
            },
            [Topic.HydrogenBomb] = new[]
            {
                "\"No relief effort can match what has happened there. Any survivors will need care for the rest of their lives.\"",
                "\"This is the worst outcome there is for the people of that area. There is nothing else to say about it.\""
            },
            [Topic.SiegeDeclared] = new[]
            {
                "\"Civilians inside a besieged city are the first to go hungry. A corridor for food and medicine should be considered.\""
            },
            [Topic.SiegeLifted] = new[]
            {
                "\"Relief can now reach the city. The first needs are food, clean water and medical care.\""
            },
            [Topic.Deficit] = new[]
            {
                "\"Unpaid soldiers have families who depend on that pay. Hardship at home follows quickly.\""
            },
            [Topic.Recovered] = new[]
            {
                "\"Pay restored means food on the table for a great many families. It is welcome news.\""
            },
            [Topic.AircraftLost] = new[]
            {
                "\"No enemy caused this loss. The crew's families will want to know how it was allowed to happen.\""
            },
            [Topic.FirstContact] = new[]
            {
                "\"First contact is a moment for diplomacy as well as defence. I hope both sides remember that.\""
            },
            [Topic.Casualties] = new[]
            {
                "\"Every one of those numbers was a person. The total should weigh on everyone who reads it.\""
            },
            [Topic.WarDeclared] = new[]
            {
                "\"A declaration of war reaches the border towns first. Families there will be deciding tonight whether to stay.\""
            },
            [Topic.PactSigned] = new[]
            {
                "\"A pact means fewer people caught between two armies. That is worth welcoming, however long it lasts.\""
            },
            [Topic.Betrayal] = new[]
            {
                "\"The people who lived under that pact had no say in breaking it. They are the ones who will pay for it.\""
            },
            [Topic.QuietTurn] = new[]
            {
                "reports that aid deliveries reached the border towns this week without incident.",
                "notes that a quiet week gives the field hospitals a chance to catch up.",
                "says the number of refugees along the front has held steady for now."
            }
        }
    };

    public static readonly Commentator Science = new Commentator
    {
        Name = "Albert Sagen and Mindy Curie",
        Title = "science correspondents",
        Speaker = NewsSpeaker.Sagen,
        Lines =
        {
            [Topic.BattleLost] = new[]
            {
                "Sagen: \"Losses like these shift the balance along that front.\" Curie: \"The result suggests the attacker had the advantage in strength.\""
            },
            [Topic.BattleWon] = new[]
            {
                "Curie: \"Strength and experience usually decide engagements like this one.\" Sagen: \"And this result fits that pattern.\""
            },
            [Topic.CityFallen] = new[]
            {
                "Sagen: \"Control of a city brings its production and its population.\" Curie: \"Both will take time to recover from the fighting.\""
            },
            [Topic.CityDestroyed] = new[]
            {
                "Curie: \"A city whose defences are worn away can be destroyed outright.\" Sagen: \"Nothing will be produced on that site for a long time.\""
            },
            [Topic.PowerEliminated] = new[]
            {
                "Sagen: \"An entire power has left the map.\" Curie: \"Its former territory will now be contested by those who remain.\""
            },
            [Topic.Space] = new[]
            {
                "Sagen: \"An object in orbit can see far beyond any horizon on the ground.\" Curie: \"For a limited time. Orbits decay, and satellites need repair.\"",
                "Curie: \"Reaching orbit takes advanced technology and considerable resources.\" Sagen: \"It also changes what can be known about the world below.\""
            },
            [Topic.Reentry] = new[]
            {
                "Sagen: \"Most of a satellite burns up on reentry.\" Curie: \"Not all of it. What survives strikes the ground at high speed.\"",
                "Curie: \"A satellite's orbit decays unless it is maintained.\" Sagen: \"This one was not, and gravity did the rest.\""
            },
            [Topic.Interception] = new[]
            {
                "Sagen: \"Stopping a missile in flight takes precise timing.\" Curie: \"And it does not always work. Tonight it did.\"",
                "Curie: \"An interceptor has seconds to find and reach its target.\" Sagen: \"Which makes tonight's result all the more notable.\""
            },
            [Topic.HydrogenBomb] = new[]
            {
                "Sagen: \"A fusion weapon releases more energy than any conventional explosive.\" Curie: \"The blast is only the start. Fallout follows.\"",
                "Curie: \"Nothing within the blast area survives.\" Sagen: \"And radiation will make the area dangerous for years.\""
            },
            [Topic.SiegeDeclared] = new[]
            {
                "Curie: \"A city cut off from supply draws down its reserves.\" Sagen: \"How long it lasts depends on what it had stored.\""
            },
            [Topic.Deficit] = new[]
            {
                "Curie: \"Upkeep grows with every unit fielded.\" Sagen: \"And income has not kept pace with it.\""
            },
            [Topic.AircraftLost] = new[]
            {
                "Curie: \"Every aircraft has a fixed range on a full tank.\" Sagen: \"Beyond it, there is no way to stay in the air.\""
            },
            [Topic.WarReport] = new[]
            {
                "Curie: \"Territory held is one measure of strength.\" Sagen: \"Production is another, and it is harder to see from outside.\""
            },
            [Topic.ShipSunk] = new[]
            {
                "Sagen: \"A capital ship represents years of industrial effort.\" Curie: \"And it can be lost in a single engagement.\""
            },
            [Topic.Technology] = new[]
            {
                "Sagen: \"Each advance opens possibilities that were closed before.\" Curie: \"It also tends to push rivals to catch up.\""
            },
            [Topic.PactSigned] = new[]
            {
                "Sagen: \"Allies share what their forces see.\" Curie: \"Two powers watching one map see a great deal more of it than either did alone.\""
            },
            [Topic.QuietTurn] = new[]
            {
                "Sagen: \"Observation shows little movement along the front this turn.\" Curie: \"Quiet periods are usually used to reinforce.\"",
                "Curie: \"Uranium remains the scarcest of the traded resources.\" Sagen: \"Its price reflects that.\""
            }
        }
    };

    public static readonly Commentator Pattoff = new Commentator
    {
        Name = "Gen. George Pattoff (Ret.)",
        Title = "military analyst",
        Speaker = NewsSpeaker.Pattoff,
        Lines =
        {
            [Topic.BattleLost] = new[]
            {
                "\"Lost the battle, kept the paperwork. Somebody will be very proud of that report.\"",
                "\"The enemy certainly turned up. I cannot say the same for our reinforcements.\"",
                "\"Defeats like that usually begin with someone saying it will all be over by teatime.\""
            },
            [Topic.BattleWon] = new[]
            {
                "\"A clean result. The other side will be writing a very long after-action report.\"",
                "\"Concentrate your force, hit hard, go home. It is not complicated, which is why so few people manage it.\""
            },
            [Topic.CityFallen] = new[]
            {
                "\"Taking a city is the easy part. Holding it is where careers go to end.\"",
                "\"Somebody's garrison commander is about to have a very awkward conversation.\""
            },
            [Topic.CityDestroyed] = new[]
            {
                "\"Nothing left to capture. Thorough, if not exactly profitable.\""
            },
            [Topic.PowerEliminated] = new[]
            {
                "\"That is what happens when you leave the defending to optimism.\""
            },
            [Topic.Space] = new[]
            {
                "\"The high ground, at last. I look forward to finding out who loses it first.\"",
                "\"Very impressive. Now let us see it hold a river crossing.\""
            },
            [Topic.Reentry] = new[]
            {
                "\"Gravity remains undefeated. It has a perfect record.\"",
                "\"An expensive way to make a crater. Effective, I will give it that.\""
            },
            [Topic.Interception] = new[]
            {
                "\"One missile, one interceptor, no damage. I wish every budget meeting went that well.\""
            },
            [Topic.HydrogenBomb] = new[]
            {
                "\"There is nothing clever to say about that, and I am not going to try.\"",
                "\"That is not a military victory. That is the end of the argument for everyone in range.\""
            },
            [Topic.SiegeDeclared] = new[]
            {
                "\"Surrounded. On the bright side, the enemy is now very easy to find.\""
            },
            [Topic.SiegeLifted] = new[]
            {
                "\"Siege lifted. Somebody remembered where they had left the relief column.\""
            },
            [Topic.Deficit] = new[]
            {
                "\"An army that is not paid soon becomes an army that is not there. Accountants win wars too, apparently.\""
            },
            [Topic.Recovered] = new[]
            {
                "\"Paid again. Expect a sudden improvement in morale, and in punctuality.\""
            },
            [Topic.AircraftLost] = new[]
            {
                "\"Ran out of fuel. The enemy did not even have to get involved.\"",
                "\"Every pilot is told the fuel gauge matters. Some of them take it as a suggestion.\""
            },
            [Topic.WarReport] = new[]
            {
                "\"The map says who is ahead. The map has been wrong before.\"",
                "\"Leading a war at this stage is like leading a marathon at the first mile. Pleasant, briefly.\""
            },
            [Topic.FirstContact] = new[]
            {
                "\"First contact. Everybody is very polite at this stage. It never lasts.\""
            },
            [Topic.ShipSunk] = new[]
            {
                "\"Years in the shipyard, an afternoon at the bottom of the sea.\"",
                "\"Someone will now ask who sent a ship that size out without an escort. Someone always asks, afterwards.\""
            },
            [Topic.SupplyCut] = new[]
            {
                "\"One sapper on a road and a whole mine stops paying. The cheapest victory there is.\"",
                "\"A line nobody guards is a line somebody cuts. Every war, without fail.\""
            },
            [Topic.Technology] = new[]
            {
                "\"New technology. Splendid. Their rivals will have it by next year.\""
            },
            [Topic.WarDeclared] = new[]
            {
                "\"A formal declaration. I gather the fighting got tired of waiting for the paperwork.\"",
                "\"War declared. Somewhere a staff officer is unrolling a map he has had ready for months.\""
            },
            [Topic.PactSigned] = new[]
            {
                "\"A pact. Both sides will now spend a great deal of effort watching each other instead of the enemy.\"",
                "\"Friends at last. I give it until one of them needs the other's coastline.\""
            },
            [Topic.Betrayal] = new[]
            {
                "\"Nobody is ever surprised by a betrayal, except whoever signed the pact.\"",
                "\"The ink was barely dry. In my experience it never quite is.\""
            },
            [Topic.Casualties] = new[]
            {
                "\"Round numbers make good headlines. The men counted in them would have preferred smaller ones.\"",
                "\"A tally like that is not a strategy. It only tells you how long this has gone on.\""
            },
            [Topic.QuietTurn] = new[]
            {
                "says a quiet front usually means somebody is preparing something. He adds that he is rarely wrong about that.",
                "notes that both sides used the lull to resupply, which he calls the first sensible decision in weeks.",
                "observes that no shots were fired on the main front today. He suspects a clerical error."
            }
        }
    };

    public static readonly IReadOnlyList<Commentator> All = new[] { Biff, Carly, Science, Pattoff };

    /// <summary>How many quiet-turn lines they have between them.</summary>
    public static int QuietLineCount => All.Sum(c => c.Lines.TryGetValue(Topic.QuietTurn, out string[] lines) ? lines.Length : 0);

    // The last few lines used, so the same remark is not heard twice running
    private static readonly Queue<string> recent = new Queue<string>();
    private const int Remembered = 12;

    /// <summary>The name a speaker is captioned with on the ENN television.</summary>
    public static string SpeakerName(NewsSpeaker speaker) => speaker switch
    {
        NewsSpeaker.Anchor => Anchor.Name,
        NewsSpeaker.Biff => Biff.Name,
        NewsSpeaker.Carly => Carly.Name,
        NewsSpeaker.Sagen => "Albert Sagen",
        NewsSpeaker.Curie => "Mindy Curie",
        _ => Pattoff.Name
    };

    /// <summary>
    /// One commentator's remark, kept in its parts so the television can show who says what. ToString
    /// is the remark as the ticker and the message log have always printed it.
    /// </summary>
    public sealed class Remark
    {
        public Commentator Who = Anchor;
        public Topic Topic;
        public string Line = "";

        // The science desk's lines name their speakers: Sagen: "..." Curie: "..."
        private bool DoubleAct => Line.StartsWith("Sagen:") || Line.StartsWith("Curie:");

        // A quiet-turn line is written to follow the name ("... reports that river levels are normal");
        // a double act already names its speakers; anything else is a quotation.
        public override string ToString() =>
            Topic == Topic.QuietTurn && !DoubleAct ? $"{Who.Credit} {Line}" : $"{Who.Credit}: {Line}";

        private static readonly Regex Turns = new Regex("(Sagen|Curie):\\s*\"([^\"]*)\"");

        /// <summary>
        /// Who says what, in order. The double act is two speakers, so the television can show them as a two-shot.
        /// A quiet-turn line is about the commentator, not in their words ("Biff Upton reports that..."), so the
        /// anchor reads it. A quotation loses its quotation marks: a caption is the words alone.
        /// </summary>
        public List<NewsSegment> Segments()
        {
            if (DoubleAct)
            {
                var turns = Turns.Matches(Line).Select(m => new NewsSegment(
                    m.Groups[1].Value == "Sagen" ? NewsSpeaker.Sagen : NewsSpeaker.Curie, m.Groups[2].Value)).ToList();
                if (turns.Count > 0) return turns;
            }
            if (Topic == Topic.QuietTurn && !DoubleAct)
                return new List<NewsSegment> { new NewsSegment(NewsSpeaker.Anchor, ToString()) };
            string words = Line.Length >= 2 && Line[0] == '"' && Line[^1] == '"' ? Line[1..^1] : Line;
            return new List<NewsSegment> { new NewsSegment(Who.Speaker, words) };
        }
    }

    /// <summary>
    /// One commentator's remark on a topic, credited: who would speak on it is chosen at
    /// random among those with something to say, avoiding lines used lately. Null when
    /// nobody has a line for the topic.
    /// </summary>
    public static string? Comment(Topic topic, Random random) => Speak(topic, random)?.ToString();

    /// <summary>Comment, in its parts: who said it, on what, and the line. Draws on random exactly as Comment always has.</summary>
    public static Remark Speak(Topic topic, Random random)
    {
        var options = All.Where(c => c.Lines.ContainsKey(topic))
                         .SelectMany(c => c.Lines[topic].Select(line => (Who: c, Line: line))).ToList();
        if (options.Count == 0) return null;

        // Prefer a line not heard lately. When every line on the topic has been (a topic
        // with few lines), anything but the one heard last.
        var fresh = options.Where(o => !recent.Contains(o.Line)).ToList();
        if (fresh.Count == 0)
        {
            string last = recent.LastOrDefault();
            fresh = options.Where(o => o.Line != last).ToList();
            if (fresh.Count == 0) fresh = options;
        }
        var chosen = fresh[random.Next(fresh.Count)];

        recent.Enqueue(chosen.Line);
        while (recent.Count > Remembered) recent.Dequeue();
        return new Remark { Who = chosen.Who, Topic = topic, Line = chosen.Line };
    }

    /// <summary>For the self-test only: forget the lines heard lately, so a seeded run gives the same remarks whatever ran before it.</summary>
    internal static void ForgetRecent() => recent.Clear();
}
