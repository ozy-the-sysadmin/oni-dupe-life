namespace GravitasRelationships.Social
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
        WokeUp = 6,
        WailedAt = 7,
        Zapped = 8,
        PrintDay = 9,
        WorkEncouraged = 10,
    }

    internal static class Moments
    {
        /// <summary>
        /// Starting value of a memory. A repeat of the same moment refreshes the memory to at least this value instead of
        /// stacking, so routine contact holds a steady level and only rare moments push a pair further.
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
                case MomentKind.WokeUp: return -8f;
                case MomentKind.WailedAt: return -12f;
                case MomentKind.Zapped: return -25f;
                case MomentKind.PrintDay: return 12f;
                case MomentKind.WorkEncouraged: return 4f;
                default: return 0f;
            }
        }

        /// <summary>Worth a line in the social log (routine meals, breaks and cheers are not).</summary>
        public static bool Notable(MomentKind kind)
        {
            return kind != MomentKind.SharedMeal && kind != MomentKind.SharedBreak && kind != MomentKind.WorkEncouraged
                && kind != MomentKind.FlewTogether;
        }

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
                case MomentKind.WokeUp: return string.Format(Text.MomentWokeUp, actor, other);
                case MomentKind.WailedAt: return string.Format(Text.MomentWailedAt, actor, other);
                case MomentKind.Zapped: return string.Format(Text.MomentZapped, actor, other);
                case MomentKind.PrintDay: return string.Format(Text.MomentPrintDay, actor);
                case MomentKind.WorkEncouraged: return string.Format(Text.MomentWorkEncouraged, actor, other);
                default: return kind.ToString();
            }
        }
    }
}
