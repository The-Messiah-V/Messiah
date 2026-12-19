using System.Collections.Generic;

namespace MessiahGene
{
    // Hover text for every option in the mod settings, keyed by the option's label.
    public static class Tips
    {
        public static string Get(string label) => Map.TryGetValue(label, out var t) ? t : null;

        static readonly Dictionary<string, string> Map = new Dictionary<string, string>
        {
            // Presence
            ["Aura radius (tiles)"] = "How close followers have to be to the Messiah to feel the Messiah's presence.",
            ["Aura mood"] = "The mood boost followers get from being near the Messiah.",
            ["Aura mood lasts (hours)"] = "How long the boost stays after they walk away from the Messiah.",
            ["Aura needs line of sight"] = "When ticked, followers have to actually see the Messiah to get the boost. Walls block it.",
            ["...if they're the Messiah's spouse"] = "The chance to talk someone down from a mental break when they're married to the Messiah.",
            ["Chance to talk someone down from a mental break"] = "Select the Messiah and right click someone having a mental break to try to talk them down. Catfights between the Messiah's spouses can't be stopped this way, that's the Favored Consort's job. This is the chance it works. Each pawn can only be tried once a day.",

            // Kindness
            ["Opinion per good interaction"] = "How much someone's opinion of the Messiah goes up each time the Messiah has a pleasant chat with them.",
            ["Max stacks"] = "How many of those opinion boosts one pawn can hold at once.",
            ["Lasts (days)"] = "How long each kindness boost lasts.",

            // Union
            ["Enabled (lovin' with the Messiah, same ideoligion)"] = "Followers of the Messiah's faith get a mood and opinion boost after being with the Messiah.",
            ["Union mood"] = "The mood boost after being with the Messiah.",
            ["Union mood max stacks"] = "How many times that mood boost can stack if they keep coming back.",
            ["Opinion per point of satisfaction"] = "The better the encounter felt to them, the more they like the Messiah afterward. This sets how much.",
            ["Max opinion per encounter"] = "The most opinion one encounter can ever give, however good it was.",
            ["Opinion per lovin'"] = "How much their opinion of the Messiah goes up after lovin' with the Messiah.",
            ["Opinion max stacks"] = "How many of those opinion boosts one pawn can hold at once.",
            ["Opinion lasts (days)"] = "How long each opinion boost lasts.",

            // Trauma bond
            ["Enabled"] = "Lets victims of the Messiah form a trauma bond with the Messiah over time.",
            ["Prisoners need 0 will"] = "When ticked, a prisoner can only bond once their will is fully broken.",
            ["Chance per rape while extremely broken"] = "Each time it happens to a pawn who is already extremely broken, this is the chance a bond forms.",
            ["Near radius (tiles)"] = "How close a bonded pawn has to be to the Messiah to feel calm.",
            ["Near mood"] = "The mood boost a bonded pawn gets from being near the Messiah.",
            ["Near mood lasts (hours)"] = "How long that boost lasts after they leave the Messiah.",
            ["Separation anxiety after (days)"] = "How long a bonded pawn can be away from the Messiah before it starts to hurt.",
            ["Separation anxiety mood"] = "The mood penalty they feel while they are kept away from the Messiah.",
            ["Breaks free after apart (days)"] = "If they are apart this long, the bond breaks and they are free of it.",
            ["Heals after unhurt (days)"] = "If the Messiah does not hurt them for this long, the bond can heal into real devotion.",
            ["...and good interactions needed"] = "They also need this many pleasant chats with the Messiah before the bond heals.",
            ["Devoted opinion when healed"] = "How much they like the Messiah once the bond has healed.",
            ["Grief mood if the Messiah dies"] = "The mood penalty a bonded pawn feels when the Messiah dies.",
            ["Grief lasts (days)"] = "How long that grief lasts.",
            ["Conversion boost toward the Messiah's ideoligion (x)"] = "Bonded pawns are this many times easier to convert to the Messiah's faith.",

            // Gospel
            ["Enabled (conversion through lovin')"] = "Being with the Messiah slowly shakes a pawn's faith in their own belief and pulls them toward the Messiah's.",
            ["Messiah gene carriers spread it"] = "Pawns with the Messiah gene can convert this way.",
            ["RJW Hero spreads it"] = "Your RJW Hero can convert this way too.",
            ["Show messages"] = "Shows a message each time someone's certainty drops this way.",
            ["Certainty lost per point of satisfaction"] = "The more the encounter satisfied them, the more of their old faith they lose. This sets how much.",
            ["Satisfaction multiplier"] = "Multiplies how satisfying RJW says the encounter was before working out the faith loss.",
            ["Minimum satisfaction counted"] = "Even a bad encounter counts as at least this much. Leave at 0 so only real satisfaction counts.",
            ["Broken bonus per 'feeling broken' stage"] = "Pawns who are already broken lose their old faith faster. Each stage of feeling broken adds this much extra.",
            ["Satisfaction per lovin'"] = "Without RJW there is no satisfaction score, so each lovin' counts as this much.",
            ["Catharsis multiplier"] = "Pawns going through catharsis lose their old faith this many times faster.",
            ["Max per encounter (x a vanilla convert attempt)"] = "Caps one encounter so it can never do more than this many normal conversion attempts would.",

            // Devotion
            ["Enabled (followers of the living Messiah's faith)"] = "Followers build up devotion to the Messiah while the Messiah is alive. Higher devotion unlocks the follower tiers and their bonuses.",
            ["Devotion near radius (tiles)"] = "How close followers have to be to the Messiah to count as being near the Messiah for devotion.",
            ["Mood needed to gain near the Messiah"] = "Followers only gain devotion near the Messiah while their mood is at least this high.",
            ["Gain per hour near the Messiah"] = "Devotion gained for every hour spent near the Messiah.",
            ["Gain: good interaction"] = "Devotion gained from a pleasant chat with the Messiah.",
            ["Gain: lovin'"] = "Devotion gained from being with the Messiah.",
            ["...counts once per (hours)"] = "Lovin' only gives devotion once in this many hours, so spamming it does not help.",
            ["Interactions that count per day"] = "Only this many chats a day give devotion.",
            ["Gain: ritual/speech the Messiah leads"] = "Devotion everyone attending gets when the Messiah leads a ritual or gives a speech.",
            ["Gain: calmed out of a break"] = "Devotion a pawn gets when the Messiah pulls them out of a mental break.",
            ["Gain multiplier if the Messiah is leader"] = "All devotion gains are multiplied by this while the Messiah is also the faith's leader.",
            ["Daily gain cap: lovers"] = "The most devotion a lover or spouse can gain in one day from everyday things.",
            ["Daily gain cap: everyone else"] = "The most devotion anyone else can gain in one day from everyday things.",
            ["Gain per enemy the Messiah kills (outside the cap)"] = "Followers gain this much devotion each time the Messiah kills an enemy. This does not count toward the daily cap.",
            ["...kill gain max per day"] = "The most devotion kills can give in one day.",
            ["One-time moments (first time, conception, anointing)"] = "A big one time devotion boost for special moments, like their first time with the Messiah or conceiving the Messiah's child.",

            // Losses
            ["Low mood below"] = "Followers start losing devotion when their mood drops under this.",
            ["...loss per day at 0% mood (scales down to the threshold)"] = "How much devotion they lose per day at rock bottom mood. The closer their mood is to the threshold, the less they lose.",
            ["Away grace (days)"] = "How long a follower can be away from the Messiah before devotion starts to fade.",
            ["Loss per day away after that (Zealots exempt)"] = "Devotion lost each day after that. Zealots never lose devotion for being away.",
            ["Insulted by the Messiah"] = "Devotion lost when the Messiah insults them.",
            ["The Messiah goes down (everyone, once per day)"] = "Devotion every follower loses when the Messiah is downed. This can only happen once a day.",
            ["Messiah's death: Zealots lose"] = "Devotion Zealots lose when the Messiah dies.",
            ["Messiah's death: everyone else loses"] = "Devotion every other follower loses when the Messiah dies.",
            ["Not risen within 3 days: everyone loses again"] = "If the Messiah has not come back after 3 days, every follower loses this much more.",
            ["Messiah's death: mood"] = "The mood penalty followers get when the Messiah dies.",
            ["Messiah's death: mood lasts (days)"] = "How long that mood penalty lasts.",

            // Blessings
            ["Sex-related negatives become blessings when the Messiah is the partner (same faith)"] = "For followers of the Messiah's faith, bad thoughts about sex with the Messiah turn into good ones instead.",
            ["Pregnancy by the Messiah is a blessing (same faith)"] = "For followers of the Messiah's faith, getting pregnant by the Messiah is a happy thought instead of a bad one.",
            ["Taken by the Messiah (replaces rape thoughts, 3 days)"] = "The good mood a follower gets in place of the usual bad rape thoughts.",
            ["Gave my first time to the Messiah (10 days)"] = "The good mood for giving their virginity to the Messiah.",
            ["The Messiah filled me (3 days)"] = "The good mood when the Messiah finishes inside them.",
            ["Lay with the Messiah (replaces 'ordinary sex', 1 day)"] = "The good mood in place of the plain 'ordinary sex' thought.",
            ["Conceived the Messiah's child (10 days)"] = "The good mood when they learn they are carrying the Messiah's child.",
            ["Carrying the Messiah's child (while pregnant)"] = "A good mood that lasts the whole pregnancy.",
            ["Lost the Messiah's child (20 days)"] = "The mood penalty if the pregnancy is lost.",
            ["Turned away by the Messiah: opinion"] = "How much a follower's opinion of the Messiah drops when the Messiah turns them down.",

            // Tiers & tithe
            ["Follower mood"] = "Mood bonus for the lowest devotion tier.",
            ["Devotee mood"] = "Mood bonus for the second devotion tier.",
            ["Disciple mood"] = "Mood bonus for the third devotion tier.",
            ["Zealot mood"] = "Mood bonus for the highest devotion tier.",
            ["Zealot shooting hit chance bonus"] = "Zealots hit their shots this much more often.",
            ["Martyr's Fury: chance per wound to heal"] = "When the Messiah goes down, each fresh wound on a nearby Zealot has this chance to heal on the spot.",
            ["Tithes from friendly visitors"] = "Friendly visitors of the Messiah's faith sometimes leave a gift behind.",
            ["Tithe chance"] = "The chance a visiting group of the Messiah's faith leaves a gift.",
            ["...food instead of valuables"] = "How often that gift is food rather than valuables.",
            ["Valuables worth up to (silver)"] = "The most a valuables gift can be worth.",

            // Faith
            ["Prophet ability (needs Ideology)"] = "Lets the Messiah send a follower out as a prophet to spread the faith to other factions.",
            ["Prophet trip (days)"] = "How long the prophet is gone.",
            ["Factions visited per trip"] = "How many factions the prophet preaches to on one trip.",
            ["Chance the prophet never returns"] = "The chance the prophet dies out there and never comes home.",
            ["Prophet devotion on return"] = "Devotion the prophet gains when they make it back.",
            ["New pawns following the faith, per mark"] = "Every visit leaves a mark on that faction. Each mark adds this much chance that their new pawns are born into the Messiah's faith.",
            ["...maximum per faction"] = "The highest that chance can ever get for one faction.",
            ["The Third Day (a Zealot's sacrifice resurrects the Messiah)"] = "A Zealot can give their own life to bring the dead Messiah back.",
            ["Devotion when the Messiah rises"] = "Devotion every follower gains when the Messiah comes back.",
            ["Horny followers ask the Messiah for lovin' (Promiscuous, or rape Acceptable/Proud)"] = "Followers whose faith allows it will walk up to the Messiah and ask the Messiah for sex when they are in the mood.",
            ["...at most once per (hours, per follower)"] = "Each follower can only ask this often.",
            ["Devotion lost when the Messiah says no"] = "Devotion a follower loses when the Messiah turns them down.",
            ["Notices when asked for lovin':"] = "Which asks show a message at the top of the screen. Pick None to keep it quiet.",
            ["The Messiah loses mood when raped"] = "When ticked, the Messiah gets a bad mood when a follower forces the Messiah.",
            ["...mood (no cum inside)"] = "The mood penalty when they did not finish inside the Messiah.",
            ["...mood (came inside)"] = "The mood penalty when they did.",

            // Chalice
            ["Chalice quests enabled"] = "Lets the quest for the chalice show up, which is how a colonist becomes the Messiah.",
            ["Daily chance grows by (% per day)"] = "Every day the quest has not appeared, its chance goes up by this much.",
            ["...up to a daily chance of"] = "The highest that daily chance can get.",
            ["Cooldown after declining (years)"] = "If you turn the quest down, it will not come back for this long.",
            ["Real Highthrall Warden at threat points"] = "The chalice is guarded. Once your colony is this strong, or brings spacer gear, the guard is the full strength Highthrall Warden.",
            ["Devotion for witnesses of the anointing"] = "Devotion everyone watching the anointing gains.",
            ["Cheat: start the Chalice quest"] = "Starts the Chalice quest right away instead of waiting for it. With Anomaly it is the cult temple, without it a guarded camp. If the Chalice was stolen, it starts the quest to get it back.",
            ["Cheat: give me the Chalice"] = "Skips the quest and drops the Chalice next to whoever you have selected, or in the middle of the map. Then have someone drink from it to make them the Messiah.",

            // Traits
            ["The Messiah gets a trait of their own when they rise"] = "When someone becomes the Messiah, through the Chalice, as an heir, or on the Third Day, they get one Messiah only trait.",
            ["Chance that trait is a bad one"] = "Most Messiah traits are good. This is the chance the Messiah gets one of the bad ones instead.",
            ["Healing Touch: chance a tended wound closes"] = "When a Messiah with Healing Touch tends someone, each wound tended has this chance to close completely.",
            ["Healing Touch: chance a tended sickness gives immunity"] = "When a Messiah with Healing Touch tends a sickness like the flu or the plague, this is the chance the patient becomes immune right away.",
            ["Jealous God: devotion a straying spouse loses"] = "With a Jealous God Messiah, a spouse who sleeps with someone else loses this much devotion, on top of the Messiah thinking less of them.",
            ["Gold Digger: leaves if colony wealth drops below"] = "A Gold Digger spouse divorces the Messiah if the colony is worth less than this.",
            ["Homewrecker: daily chance to talk their way into the household"] = "Each day, a Homewrecker who fits the Messiah's orientation has this chance to marry the Messiah on their own, leaving any spouse they had.",

            // Harem
            ["Spouses work faster by"] = "How much faster the Messiah's spouses work while they are on the same map as the Messiah.",
            ["Envy mood for unmarried followers"] = "Unmarried followers of the faith who are the right gender for the Messiah feel a little left out. Women who can no longer have children, and asexual pawns, do not feel it. Set to 0 to turn it off.",
            ["Catfight chance per day"] = "The daily chance two spouses who dislike each other get into a fight. It only happens when one of them feels neglected that day: no sex with the Messiah, no kind words, or a harsh word. Zealots and the Favored Consort never start one.",
            ["Favored Consort aura radius (tiles)"] = "How close the Favored Consort has to be to the Messiah for the Consort's aura to work.",
            ["Favored Consort aura devotion multiplier"] = "When the Consort is in range, anyone who has sex with the Messiah gains this many times the normal devotion for it.",
            ["Calm chance per point of Social"] = "The Favored Consort's Calm ability works on the Messiah's other spouses, even in the middle of a fight. Calming one side of a fight ends it for both. Each point of the Consort's Social skill adds this much chance to snap them out of a break.",
            ["Entice: faith loss multiplier"] = "Someone the Consort entices loses faith in their old belief this many times faster when they are with the Messiah, for a few days.",
            ["Taken as a spouse: mood if same faith"] = "How a follower of the faith feels about being taken as the Messiah's spouse in the ritual.",
            ["Taken as a spouse: extra mood if already married"] = "Someone who was already married to someone else gets this on top of the other mood, because the marriage they had is gone.",
            ["Taken as a spouse: mood if other faith"] = "How someone of a different faith feels about being forced into the marriage.",

        };
    }
}
