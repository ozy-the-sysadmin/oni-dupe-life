using System;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace DupeLife.Core
{
    /// <summary>
    /// The player's settings: one switch per part of the mod, read once when the mod loads from
    /// <c>mods/config/DupeLife/config.json</c> in the game's user folder (a missing file or field keeps the default).
    /// There is no options screen yet, so a change needs a restart.
    /// </summary>
    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class Options
    {
        public const int MinYearCycles = 10;
        public const int MaxYearCycles = 500;

        public static Options Instance { get; private set; } = new Options();

        /// <summary>Ties and moments (the social ledger and its hooks). No morale effects.</summary>
        [JsonProperty] public bool Social { get; set; } = true;

        /// <summary>The Life tab in a Duplicant's details panel.</summary>
        [JsonProperty] public bool LifeTab { get; set; } = true;

        /// <summary>The "Colony life" screen in the top-right menu: figures, the coming cycles, who to keep an eye on, the perk order, the chronicle.</summary>
        [JsonProperty] public bool ColonyLife { get; set; } = true;

        /// <summary>A second sleep spot on every Comfy Bed, for the first sleeper's partner (changes the bed's prefab). Partners come from <see cref="Social"/>.</summary>
        [JsonProperty] public bool SharedBed { get; set; } = true;

        /// <summary>Friends and partners prefer to relax and eat near each other, rivals apart. Needs <see cref="Social"/>.</summary>
        [JsonProperty] public bool Affinity { get; set; } = true;

        /// <summary>
        /// Each Duplicant's days: the day's good and bad events, likes and the pet peeve, feeding the two Fulfilment tracks
        /// they follow (of six), and the rewards: perks at 33, 66 and 100 on each track while it holds the level, and
        /// Thriving (+10 % skill experience, overjoyed more easily). Never morale. Off at load, the perks and Thriving are
        /// not registered, so they stop applying; the record keeps its tracks and chosen perks, which apply again when it
        /// is back on.
        /// </summary>
        [JsonProperty] public bool Fulfilment { get; set; } = true;

        /// <summary>The Social need: filled by time with others, drained each cycle; well socialised or lonely days feed the Company track. No morale.</summary>
        [JsonProperty] public bool SocialNeed { get; set; } = true;

        /// <summary>A room with exactly two Comfy Beds owned by two partners counts as a Private Bedroom. Needs <see cref="Social"/>.</summary>
        [JsonProperty] public bool PartnerBedroom { get; set; } = true;

        /// <summary>
        /// Planned events: parties and celebrations (a Recreation Room and a party cake of 30 Mush Bars), dinners,
        /// memorials, and their standing orders (print days, partnership anniversaries, memorials, a regular party). They
        /// feed the Company track; no morale. Needs <see cref="Social"/>; planned from the Colony life screen. Off: nothing
        /// is offered or run; plans, orders and a cake already placed stay in the colony as they are. Parties, celebrations
        /// and the regular party need the Frosty Planet Pack (the cake's art is in it); without it dinners, memorials,
        /// anniversaries and print days still run, and party plans wait, inert, until it is back.
        /// </summary>
        [JsonProperty] public bool Parties { get; set; } = true;

        /// <summary>
        /// The Game Table: a recreation building (counts for the Recreation Room) where two Duplicants play a board game.
        /// No morale: it fills both players' Social need, adds a calm day event (Company; the winner also Discovery) and
        /// a small tie step. Off at load: not in the build menu or the research tree, nothing registered; tables already
        /// built stay, unused, and are played again when it is back on. Needs a restart. Without the mod, built tables
        /// disappear from the save.
        /// </summary>
        [JsonProperty] public bool GameTable { get; set; } = true;

        /// <summary>Cycles in a year: a Duplicant's print day comes round once a year.</summary>
        [JsonProperty] public int YearCycles { get; set; } = 50;

        public static string FilePath => Path.Combine(Path.Combine(Path.Combine(KMod.Manager.GetDirectory(), "config"), "DupeLife"), "config.json");

        public static void Load()
        {
            Options loaded = null;
            try
            {
                string path = FilePath;
                if (File.Exists(path))
                {
                    loaded = JsonConvert.DeserializeObject<Options>(File.ReadAllText(path));
                }
            }
            catch (Exception e)
            {
                Log.Warn("options file unreadable, defaults used: " + e.Message);
            }
            Instance = loaded ?? new Options();
            Instance.YearCycles = Mathf.Clamp(Instance.YearCycles, MinYearCycles, MaxYearCycles);
        }
    }
}
