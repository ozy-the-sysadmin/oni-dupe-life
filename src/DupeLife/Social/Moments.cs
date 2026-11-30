namespace DupeLife.Social
{
    /// <summary>The things that happen between two Duplicants and leave a memory. Saved by number: append only.</summary>
    public enum MomentKind
    {
        SharedMeal = 0,
        SharedBreak = 1,
        FlewTogether = 2,
        PhoneChat = 3,
        LongDistance = 4,
        Balloon = 5,
        WokenBySneeze = 6,
        WailedAt = 7,
        Zapped = 8,
        PrintDay = 9,
        WorkEncouraged = 10,
        WokenBySnore = 11,
        WokenByClimber = 12,
        SmelledStinky = 13,
        Partied = 14,
        GoodMatch = 15,
        SoreLoser = 16,
        Argued = 17,
        BoardGame = 18,
    }

    internal static class Moments
    {
        /// <summary>
        /// Starting value of a memory. A repeat of the same moment refreshes the memory to at least this value instead of
        /// stacking, so routine contact holds a steady level and only rare moments push a pair further. Highlights (rare
        /// in a well-run colony: a Banshee's wail, a Shocker's zap, a snore through a bedroom wall) are worth at most 5, so
        /// nothing depends on them.
        /// </summary>
        public static float Value(MomentKind kind)
        {
            switch (kind)
            {
                case MomentKind.SharedMeal: return 6f;
                case MomentKind.SharedBreak: return 8f;
                case MomentKind.FlewTogether: return 15f;
                case MomentKind.PhoneChat: return 10f;
                case MomentKind.LongDistance: return 15f;
                case MomentKind.Balloon: return 10f;
                case MomentKind.WokenBySneeze: return -6f;
                case MomentKind.WokenByClimber: return -6f;
                case MomentKind.SmelledStinky: return -4f;
                case MomentKind.PrintDay: return 12f;
                case MomentKind.WorkEncouraged: return 4f;
                case MomentKind.WailedAt: return -5f;
                case MomentKind.Zapped: return -5f;
                case MomentKind.WokenBySnore: return -3f;
                case MomentKind.Partied: return 10f;
                case MomentKind.GoodMatch: return 8f;
                case MomentKind.SoreLoser: return -8f;
                case MomentKind.Argued: return -6f;
                case MomentKind.BoardGame: return 8f;
                default: return 0f;
            }
        }

        /// <summary>Rare moments: a log line and a small memory only.</summary>
        public static bool IsHighlight(MomentKind kind) =>
            kind == MomentKind.WailedAt || kind == MomentKind.Zapped || kind == MomentKind.WokenBySnore;

        /// <summary>Worth a line in the social log: highlights and the less common good moments, not routine contact.</summary>
        public static bool Notable(MomentKind kind) => IsHighlight(kind) || kind == MomentKind.PhoneChat || kind == MomentKind.LongDistance
            || kind == MomentKind.Balloon || kind == MomentKind.PrintDay;

        /// <summary>Text of a memory; <paramref name="actor"/> did it, <paramref name="other"/> is the other one.</summary>
        public static string Describe(MomentKind kind, string actor, string other)
        {
            switch (kind)
            {
                case MomentKind.SharedMeal: return Text.MomentSharedMeal;
                case MomentKind.SharedBreak: return Text.MomentSharedBreak;
                case MomentKind.FlewTogether: return Text.MomentFlewTogether;
                case MomentKind.PhoneChat: return Text.MomentPhoneChat;
                case MomentKind.LongDistance: return Text.MomentLongDistance;
                case MomentKind.Balloon: return string.Format(Text.MomentBalloon, actor, other);
                case MomentKind.WokenBySneeze: return string.Format(Text.MomentWokenBySneeze, actor, other);
                case MomentKind.WokenBySnore: return string.Format(Text.MomentWokenBySnore, actor, other);
                case MomentKind.WokenByClimber: return string.Format(Text.MomentWokenByClimber, actor, other);
                case MomentKind.SmelledStinky: return string.Format(Text.MomentSmelledStinky, actor, other);
                case MomentKind.WailedAt: return string.Format(Text.MomentWailedAt, actor, other);
                case MomentKind.Zapped: return string.Format(Text.MomentZapped, actor, other);
                case MomentKind.PrintDay: return string.Format(Text.MomentPrintDay, actor);
                case MomentKind.WorkEncouraged: return string.Format(Text.MomentWorkEncouraged, actor, other);
                case MomentKind.Partied: return Text.MomentPartied;
                case MomentKind.GoodMatch: return Text.MomentGoodMatch;
                case MomentKind.SoreLoser: return string.Format(Text.MomentSoreLoser, actor, other);
                case MomentKind.Argued: return Text.MomentArgued;
                case MomentKind.BoardGame: return Text.MomentBoardGame;
                default: return kind.ToString();
            }
        }
    }
}
