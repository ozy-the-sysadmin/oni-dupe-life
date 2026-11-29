namespace DupeLife.Social
{
    /// <summary>
    /// Every number of the relationship model in one place. Model and its simulation: the design file
    /// ("Progression model").
    /// </summary>
    internal static class Tuning
    {
        public const float Cycle = 600f;

        // ---- Bond: what the tie reads. Follows (baseline + mood + memories) with a lag. ----
        public const float BondMax = 100f;
        /// <summary>Time constant of the bond following its target (seconds).</summary>
        public const float BondLag = 1f * Cycle;
        /// <summary>Baseline = compatibility (-1..1) times this.</summary>
        public const float CompatibilityWeight = 20f;

        // ---- Mood: today's feeling, moved by chat lines. ----
        /// <summary>Chat lines pull the mood towards plus or minus this, never past it: chats alone make no tie.</summary>
        public const float MoodCap = 35f;
        /// <summary>Share of the distance to the cap one chat line covers (the count sets the speed, the good/bad ratio the level).</summary>
        public const float MoodStep = 0.04f;
        /// <summary>A greeting counts as this share of a chat line.</summary>
        public const float GreetingWeight = 0.5f;
        /// <summary>Time constant of the mood fading back to 0 without chats (seconds).</summary>
        public const float MoodFade = 3f * Cycle;
        /// <summary>
        /// An unhappy line (disagreement, dissatisfaction) weighs 1 - compatibility times this: up to 1.75 lines between
        /// the least compatible pair, 0.25 between the most compatible one. Happy lines always weigh 1.
        /// </summary>
        public const float DisagreementCompatibility = 0.75f;

        // ---- Memories ----
        /// <summary>Share of a memory's value lost per cycle.</summary>
        public const float MemoryFadePerCycle = 0.05f;
        /// <summary>A memory below this (absolute) is forgotten.</summary>
        public const float MemoryForget = 1f;
        public const int MaxMemoriesPerPair = 10;

        // ---- Ties (hysteresis: forms at the first value, holds until the second) ----
        public const float FriendForm = 45f;
        public const float FriendHold = 30f;
        public const float RivalForm = -45f;
        public const float RivalHold = -30f;
        public const float BestFriendForm = 60f;
        public const float BestFriendHold = 45f;
        public const float PartnerForm = 70f;
        public const float PartnerHold = 50f;

        // ---- Presence (checked every 4 s) ----
        /// <summary>Presence effects are refreshed while their condition holds and last this long after.</summary>
        public const float PresenceEffectSeconds = 30f;
        public const float CompanyMorale = 1f;
        public const float PartnerCompanyMorale = 2f;
        public const float FrictionMorale = -1f;
        /// <summary>Partners asleep in the same room: a meaningful bonus for the next cycle.</summary>
        public const float SleptBesideMorale = 3f;
        public const float SleptBesideCycles = 1f;
        /// <summary>Partners on different worlds for longer than this start missing each other.</summary>
        public const float MissingAfterCycles = 3f;
        public const float MissingMorale = -2f;
        public const float GriefMorale = -3f;
        public const float BereavedMorale = -5f;
        public const float GriefCycles = 3f;
        public const float PrintDayMorale = 2f;

        // ---- Social need (its levels are in LifeRecord.Social.cs) ----
        public const float WellSocialisedMorale = 1f;
        public const float LonelyMorale = -1f;

        // ---- Affinity at breaks (Affinity.cs) ----
        /// <summary>Path cost of one cell of walking for a Duplicant (the game's floor step costs 10).</summary>
        public const int PathCostPerCell = 10;
        /// <summary>At most this many cells farther to relax or eat near a friend.</summary>
        public const int FriendDetourCells = 30;
        public const int BestFriendDetourCells = 40;
        public const int PartnerDetourCells = 50;
        /// <summary>At most this many cells farther to keep away from a rival.</summary>
        public const int RivalDetourCells = 30;
        /// <summary>Two spots are near each other within this many cells across and <see cref="NearRows"/> up or down.</summary>
        public const int NearCells = 4;
        public const int NearRows = 2;
        /// <summary>Share of the detour for being in the same Recreation Room, Mess Hall or other built room, but not near.</summary>
        public const float SameRoomShare = 0.5f;

        // ---- Log ----
        public const int MaxLogEntries = 200;
    }
}
