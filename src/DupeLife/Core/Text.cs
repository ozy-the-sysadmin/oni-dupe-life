using System.Reflection;

namespace DupeLife
{
    /// <summary>
    /// Every player-facing text. Static LocString fields (never const or readonly) so translations can replace them;
    /// read the field when the text is shown.
    /// </summary>
    internal static class Text
    {
        // ---- Shared Comfy Bed ----
        public static LocString SharedBedSideName = "{0} (second sleeper)";
        public static LocString SharedBedSecondSleeper = "Second sleeper";
        public static LocString SharedBedSecondSleeperTooltip = "Choose who sleeps on the other half of this bed.";

        // ---- Affinity at breaks ----
        public static LocString PreconditionAffinity = "Company of friends";

        // ---- Ties ----
        public static LocString TieFriend = "Friend";
        public static LocString TiePartner = "Partner";
        public static LocString TieRival = "Rival";

        // ---- Details panel tabs ----
        public static LocString TabNeeds = "Needs";
        public static LocString TabNeedsTooltip = "What this Duplicant needs right now.";
        public static LocString TabSocial = "Social";
        public static LocString TabSocialTooltip = "This Duplicant's friends, partner and rivals.";
        public static LocString TabTooltip = "<b>{0}</b>\n{1}";
        public static LocString SectionNeeds = "NEEDS";
        public static LocString SectionMorale = "MORALE";
        public static LocString RowValue = "{0}: {1}";

        // ---- Bio tab section ----
        public static LocString SectionTitle = "RELATIONSHIPS";
        public static LocString RowTie = "{0}: {1}";
        public static LocString RowNoTies = "No close ties yet";
        public static LocString RowNoTiesTooltip = "Ties form from chats, shared meals and breaks, and from what happens in the colony.";
        public static LocString RowNear = "Getting along: {0}";
        public static LocString RowAtOdds = "At odds: {0}";
        public static LocString RowPrintDay = "Print day in {0} cycles";
        public static LocString RowPrintDayToday = "Print day today";
        public static LocString OpenLog = "Social log";
        public static LocString OpenLogTooltip = "The colony's ties and recent social events.";
        public static LocString TooltipBond = "Bond {0}, mood towards them {1}";
        public static LocString TooltipCompat = "Compatibility {0}";
        public static LocString TooltipMemories = "Remembers:";
        public static LocString TooltipMemory = "• {0} ({1})";
        public static LocString TooltipNoMemories = "Nothing notable lately";

        // ---- Social log ----
        public static LocString LogTitle = "Social log";
        public static LocString LogTies = "Ties";
        public static LocString LogEvents = "Recent events";
        public static LocString LogPrintDays = "Coming print days";
        public static LocString LogNothing = "Nothing yet";
        public static LocString LogEntry = "Cycle {0}: {1}";
        public static LocString LogTieLine = "{0} and {1}: {2} ({3})";
        public static LocString LogPrintDayLine = "{0}: cycle {1}";

        // ---- Events in the log ----
        public static LocString EventBecameFriends = "{0} and {1} became friends";
        public static LocString EventBecamePartners = "{0} and {1} became partners";
        public static LocString EventBecameRivals = "{0} and {1} became rivals";
        public static LocString EventDrifted = "{0} and {1} drifted apart";
        public static LocString EventMadeUp = "{0} and {1} are no longer rivals";
        public static LocString EventPartnersEnded = "{0} and {1} are no longer partners";
        public static LocString EventGrief = "{0} grieves for {1}";
        public static LocString EventPrintDay = "{0}'s print day";
        public static LocString EventMoment = "{0} and {1}: {2}";

        // ---- Moments (memories) ----
        public static LocString MomentSharedMeal = "Ate together";
        public static LocString MomentSharedBreak = "Spent a break together";
        public static LocString MomentFlewTogether = "Flew together";
        public static LocString MomentPhoneChat = "Talked on the phone";
        public static LocString MomentLongDistance = "Called across the stars";
        public static LocString MomentBalloon = "{0} gave {1} a balloon";
        public static LocString MomentWokeUp = "{0} woke {1} up";
        public static LocString MomentWailedAt = "{0} wailed at {1}";
        public static LocString MomentZapped = "{0} zapped {1}";
        public static LocString MomentPrintDay = "Celebrated {0}'s print day";
        public static LocString MomentWorkEncouraged = "{0} cheered {1} on";

        // ---- Effects ----
        public static LocString EffectCompanyName = "Good company";
        public static LocString EffectCompanyTooltip = "A friend is here.";
        public static LocString EffectPartnerCompanyName = "With my partner";
        public static LocString EffectPartnerCompanyTooltip = "Their partner is here.";
        public static LocString EffectFrictionName = "Friction";
        public static LocString EffectFrictionTooltip = "A rival is here.";
        public static LocString EffectSleptTogetherName = "Slept beside my partner";
        public static LocString EffectSleptTogetherTooltip = "Slept in the same room as their partner.";
        public static LocString EffectMissingName = "Missing my partner";
        public static LocString EffectMissingTooltip = "Their partner has been on another world for a long time.";
        public static LocString EffectGriefName = "Grieving";
        public static LocString EffectGriefTooltip = "A friend died.";
        public static LocString EffectBereavedName = "Bereaved";
        public static LocString EffectBereavedTooltip = "Their partner died.";
        public static LocString EffectPrintDayName = "Print day";
        public static LocString EffectPrintDayTooltip = "Today is the anniversary of their printing.";

        // ---- Shared Quarters ----
        public static LocString RoomName = "Shared Quarters";
        public static LocString RoomDescription = "A bedroom for two.";
        public static LocString RoomTooltip = "A bedroom with exactly two Comfy Beds. Partners who sleep here get an extra bonus.";
        public static LocString RoomEffect = "- Morale bonus, more for partners";
        public static LocString CriterionTwoBedsName = "Two Comfy Beds";
        public static LocString CriterionTwoBedsDescription = "Requires exactly two Comfy Beds.";

        private const string Root = "DUPELIFE.";

        /// <summary>Gives every field a key in the game's string table, so the game's translation lookup can replace it.</summary>
        public static void Register()
        {
            foreach (FieldInfo field in typeof(Text).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (field.FieldType != typeof(LocString) || !(field.GetValue(null) is LocString value))
                {
                    continue;
                }
                string key = Root + field.Name.ToUpperInvariant();
                field.SetValue(null, new LocString(value.text, key));
                Strings.Add(key, value.text);
            }
        }
    }
}
