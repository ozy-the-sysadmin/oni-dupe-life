namespace DupeLife.Life
{
    /// <summary>
    /// The common and regular things that make a Duplicant's day better or worse (real-play-events.md, C and O rows;
    /// the code in brackets is that file's row). Saved by number: append only.
    /// </summary>
    public enum LifeEvent
    {
        // ---- Good ----
        SleptWell = 0,              // G1
        SleptInPrivateBedroom = 1,  // G2
        SleptInBedroom = 2,         // G2 (Luxury Barracks, Barracks)
        SleptInComfyBed = 3,        // G3
        AteGoodMeal = 4,            // G4
        AteInGreatHall = 5,         // G5 (Great Hall, Banquet Hall)
        AteInMessHall = 6,          // G5
        SaltedMeal = 7,             // G6
        HadFun = 8,                 // G7
        Socialised = 9,             // G8
        BreakTogether = 10,         // G9 (presence check)
        AteTogether = 11,           // G10, G38
        Showered = 12,              // G11
        UsedWashroom = 13,          // G12
        WashedHands = 14,           // G13
        PleasantDecor = 15,         // G14
        LevelUp = 16,               // G15
        SkillPoint = 17,            // G16
        LearnedSkill = 18,          // G17
        Cheered = 19,               // G19
        Encouraged = 20,            // G20
        Greeted = 21,               // G21
        GoodChat = 22,              // G22
        Comforted = 23,             // G23
        Massage = 24,               // G24
        WarmedUp = 25,              // G25
        VisitedPark = 26,           // G26
        PhoneChat = 27,             // G27
        NewCrew = 28,               // G28
        GroomedCritter = 29,        // G29
        Harvested = 30,             // G30
        Tinkered = 31,              // G31, G32
        SmelledFlowers = 32,        // G33
        WorkedInLight = 33,         // G34
        FineArt = 34,               // G35
        Cooked = 35,                // G37
        FlewTogether = 36,          // G40
        FreshOil = 37,              // G42
        EmptiedGunk = 38,           // G43
        StarryEyed = 39,            // G44
        AnalysedArtifact = 40,      // G45
        WorkedSideBySide = 41,      // G46
        WorkedInInterest = 42,      // mock-up: work in one of their interests
        AteFavouriteMeal = 43,      // likes
        EnjoyedFavouritePastime = 44, // likes

        // ---- Bad ----
        WokenByLight = 45,          // B1
        WokenByCold = 46,           // B2
        AtePoorMeal = 47,           // B3
        AteStanding = 48,           // B4
        DullDecor = 49,             // B5
        TooCold = 50,               // B6
        TooHot = 51,                // B7
        WetFeet = 52,               // B8
        Slipped = 53,               // B9
        PoppedEardrums = 54,        // B10
        PollutedAir = 55,           // B11
        EyeIrritation = 56,         // B12
        FullBladder = 57,           // B13
        SoiledSuit = 58,            // B14
        Stressed = 59,              // B18
        SmelledStinky = 60,         // B19
        Disagreement = 61,          // B20
        WokenByClimber = 62,        // B21
        WokenByNoise = 63,          // B22
        UsedLatrine = 64,           // B23
        NoRecreation = 65,          // B24
        SkippedHandWash = 66,       // B25
        DisappointingArt = 67,      // B27
        AteAlone = 68,              // B28
        WorkedInDark = 69,          // B29
        LowOnOil = 70,              // B30
        GunkTrouble = 71,           // B31
        WaterDamage = 72,           // B32
        MosquitoBite = 73,          // B33

        // ---- Added with the tracks (good, then bad) ----
        SleptBesidePartner = 74,    // shared bed or one room with the partner
        ComfortedSomeone = 75,      // G23, the one who showed concern
        Researched = 76,            // G36: worked at a research station
        TriedNewFood = 77,          // a meal never eaten before
        TriedNewPastime = 78,       // a recreation never used before
        TendedPlants = 79,          // G31 (farm tinker; G32 stays Tinkered)
        Doctored = 80,              // treated a patient
        Danced = 81,                // G7: the Jukebot
        WellSocialised = 82,        // the Social need high at day end
        PrintDay = 83,              // print-day anniversary
        Lonely = 84,                // the Social need low for days
        RanIntoRival = 85,          // B42
        FriendDied = 86,            // a friend or the partner died (highlight)

        // ---- Added with planned events (good) ----
        Partied = 87,               // came to a party
        Celebrated = 88,            // came to a celebration, or celebrated a print day with the celebrant
        DinnerTogether = 89,        // a planned or anniversary dinner, both in the same room
        Memorial = 90,              // gathered at a friend's grave

        // ---- Added with competition on existing buildings ----
        WonMatch = 91,              // G9 (arcade): won a match
        LostMatch = 92,             // lost an arcade match (mild)
        Argued = 93,                // argued at the water cooler (mild)

        // ---- Added with the Game Table (good) ----
        PlayedBoardGame = 94,       // G54: played a board game with someone at the Game Table
        WonBoardGame = 95,          // G54: won it
    }

    /// <summary>What each event is worth to the daily score, to the Social need and to which track, and its text.</summary>
    internal static class LifeEvents
    {
        public const int Count = 96;

        /// <summary>Daily-score value: small 0.5, normal 1; negative for bad events.</summary>
        private static readonly float[] Values = new float[Count]
        {
            // Good 0-44
            1f, 1f, 0.5f, 0.5f, 1f, 1f, 0.5f, 0.5f, 1f, 1f,
            1f, 1f, 0.5f, 0.5f, 0.5f, 1f, 0.5f, 1f, 1f, 1f,
            0.5f, 0.5f, 0.5f, 1f, 0.5f, 0.5f, 1f, 1f, 0.5f, 0.5f,
            0.5f, 0.5f, 0.5f, 0.5f, 1f, 0.5f, 1f, 1f, 0.5f, 0.5f,
            0.5f, 0.5f, 1f, 1f, 1f,
            // Bad 45-73
            -1f, -1f, -1f, -0.5f, -1f, -0.5f, -0.5f, -0.5f, -0.5f, -1f,
            -0.5f, -0.5f, -0.5f, -0.5f, -1f, -0.5f, -0.5f, -1f, -1f, -0.5f,
            -0.5f, -0.5f, -0.5f, -0.5f, -0.5f, -1f, -1f, -0.5f, -0.5f,
            // Good 74-83
            1f, 1f, 1f, 1f, 1f, 0.5f, 1f, 0.5f, 0.5f, 1f,
            // Bad 84-86
            -1f, -0.5f, -1f,
            // Good 87-90
            1f, 1f, 1f, 0.5f,
            // Competition 91-93: won (good), lost, argued (bad)
            0.5f, -0.5f, -0.5f,
            // Game Table 94-95: played, won (good)
            1f, 0.5f,
        };

        private const LifeTrack Cr = LifeTrack.Craft, Cf = LifeTrack.Comfort, Co = LifeTrack.Company, Di = LifeTrack.Discovery,
            Ca = LifeTrack.Care, Ex = LifeTrack.Expression, No = LifeTrack.None;

        /// <summary>The track a good event feeds (None for bad events and likes, which feed both followed tracks).</summary>
        private static readonly LifeTrack[] Tracks = new LifeTrack[Count]
        {
            // Good 0-44
            Cf, Cf, Cf, Cf, Cf, Cf, Cf, Cf, Cf, Co,
            Co, Co, Cf, Cf, Cf, Ex, Cr, Cr, Cr, Co,
            Cr, Co, Co, Co, Cf, Cf, Ex, Co, Co, Ca,
            Ca, Cr, Ex, Cr, Ex, Ca, Di, Cf, Cf, Di,
            Di, Co, Cr, No, No,
            // Bad 45-73
            No, No, No, No, No, No, No, No, No, No,
            No, No, No, No, No, No, No, No, No, No,
            No, No, No, No, No, No, No, No, No,
            // Good 74-83
            Co, Co, Di, Di, Di, Ca, Ca, Ex, Co, Co,
            // Bad 84-86
            No, No, No,
            // Good 87-90
            Co, Co, Co, Co,
            // Competition 91-93
            Co, No, No,
            // Game Table 94-95
            Co, Di,
        };

        public static LifeTrack TrackOf(LifeEvent e) => Valid(e) ? Tracks[(int)e] : LifeTrack.None;

        /// <summary>Getting a like (the favourite meal or pastime) feeds both followed tracks a little.</summary>
        public static bool IsLike(LifeEvent e) => e == LifeEvent.AteFavouriteMeal || e == LifeEvent.EnjoyedFavouritePastime;

        public static float Value(LifeEvent e) => Valid(e) ? Values[(int)e] : 0f;

        public static bool Valid(LifeEvent e) => (int)e >= 0 && (int)e < Count;

        public static bool IsBad(LifeEvent e) => Value(e) < 0f;

        /// <summary>How much the event fills the Social need (0 for solo events).</summary>
        public static float SocialFill(LifeEvent e)
        {
            switch (e)
            {
                case LifeEvent.Partied:
                    return 30f;
                case LifeEvent.Celebrated:
                    return 20f;
                case LifeEvent.BreakTogether:
                case LifeEvent.AteTogether:
                case LifeEvent.PlayedBoardGame:
                    return 20f;
                case LifeEvent.DinnerTogether:
                case LifeEvent.Socialised:
                case LifeEvent.GoodChat:
                case LifeEvent.PhoneChat:
                    return 15f;
                case LifeEvent.Memorial:
                case LifeEvent.WonMatch:
                case LifeEvent.LostMatch:
                case LifeEvent.Greeted:
                case LifeEvent.Disagreement:
                case LifeEvent.Comforted:
                case LifeEvent.Cheered:
                case LifeEvent.FlewTogether:
                    return 10f;
                case LifeEvent.WorkedSideBySide:
                case LifeEvent.Argued:
                    return 5f;
                default:
                    return 0f;
            }
        }

        public static string Describe(LifeEvent e)
        {
            switch (e)
            {
                case LifeEvent.SleptWell: return Text.LifeSleptWell;
                case LifeEvent.SleptInPrivateBedroom: return Text.LifeSleptInPrivateBedroom;
                case LifeEvent.SleptInBedroom: return Text.LifeSleptInBedroom;
                case LifeEvent.SleptInComfyBed: return Text.LifeSleptInComfyBed;
                case LifeEvent.AteGoodMeal: return Text.LifeAteGoodMeal;
                case LifeEvent.AteInGreatHall: return Text.LifeAteInGreatHall;
                case LifeEvent.AteInMessHall: return Text.LifeAteInMessHall;
                case LifeEvent.SaltedMeal: return Text.LifeSaltedMeal;
                case LifeEvent.HadFun: return Text.LifeHadFun;
                case LifeEvent.Socialised: return Text.LifeSocialised;
                case LifeEvent.BreakTogether: return Text.LifeBreakTogether;
                case LifeEvent.AteTogether: return Text.LifeAteTogether;
                case LifeEvent.Showered: return Text.LifeShowered;
                case LifeEvent.UsedWashroom: return Text.LifeUsedWashroom;
                case LifeEvent.WashedHands: return Text.LifeWashedHands;
                case LifeEvent.PleasantDecor: return Text.LifePleasantDecor;
                case LifeEvent.LevelUp: return Text.LifeLevelUp;
                case LifeEvent.SkillPoint: return Text.LifeSkillPoint;
                case LifeEvent.LearnedSkill: return Text.LifeLearnedSkill;
                case LifeEvent.Cheered: return Text.LifeCheered;
                case LifeEvent.Encouraged: return Text.LifeEncouraged;
                case LifeEvent.Greeted: return Text.LifeGreeted;
                case LifeEvent.GoodChat: return Text.LifeGoodChat;
                case LifeEvent.Comforted: return Text.LifeComforted;
                case LifeEvent.Massage: return Text.LifeMassage;
                case LifeEvent.WarmedUp: return Text.LifeWarmedUp;
                case LifeEvent.VisitedPark: return Text.LifeVisitedPark;
                case LifeEvent.PhoneChat: return Text.LifePhoneChat;
                case LifeEvent.NewCrew: return Text.LifeNewCrew;
                case LifeEvent.GroomedCritter: return Text.LifeGroomedCritter;
                case LifeEvent.Harvested: return Text.LifeHarvested;
                case LifeEvent.Tinkered: return Text.LifeTinkered;
                case LifeEvent.SmelledFlowers: return Text.LifeSmelledFlowers;
                case LifeEvent.WorkedInLight: return Text.LifeWorkedInLight;
                case LifeEvent.FineArt: return Text.LifeFineArt;
                case LifeEvent.Cooked: return Text.LifeCooked;
                case LifeEvent.FlewTogether: return Text.LifeFlewTogether;
                case LifeEvent.FreshOil: return Text.LifeFreshOil;
                case LifeEvent.EmptiedGunk: return Text.LifeEmptiedGunk;
                case LifeEvent.StarryEyed: return Text.LifeStarryEyed;
                case LifeEvent.AnalysedArtifact: return Text.LifeAnalysedArtifact;
                case LifeEvent.WorkedSideBySide: return Text.LifeWorkedSideBySide;
                case LifeEvent.WorkedInInterest: return Text.LifeWorkedInInterest;
                case LifeEvent.AteFavouriteMeal: return Text.LifeAteFavouriteMeal;
                case LifeEvent.EnjoyedFavouritePastime: return Text.LifeEnjoyedFavouritePastime;
                case LifeEvent.WokenByLight: return Text.LifeWokenByLight;
                case LifeEvent.WokenByCold: return Text.LifeWokenByCold;
                case LifeEvent.AtePoorMeal: return Text.LifeAtePoorMeal;
                case LifeEvent.AteStanding: return Text.LifeAteStanding;
                case LifeEvent.DullDecor: return Text.LifeDullDecor;
                case LifeEvent.TooCold: return Text.LifeTooCold;
                case LifeEvent.TooHot: return Text.LifeTooHot;
                case LifeEvent.WetFeet: return Text.LifeWetFeet;
                case LifeEvent.Slipped: return Text.LifeSlipped;
                case LifeEvent.PoppedEardrums: return Text.LifePoppedEardrums;
                case LifeEvent.PollutedAir: return Text.LifePollutedAir;
                case LifeEvent.EyeIrritation: return Text.LifeEyeIrritation;
                case LifeEvent.FullBladder: return Text.LifeFullBladder;
                case LifeEvent.SoiledSuit: return Text.LifeSoiledSuit;
                case LifeEvent.Stressed: return Text.LifeStressed;
                case LifeEvent.SmelledStinky: return Text.LifeSmelledStinky;
                case LifeEvent.Disagreement: return Text.LifeDisagreement;
                case LifeEvent.WokenByClimber: return Text.LifeWokenByClimber;
                case LifeEvent.WokenByNoise: return Text.LifeWokenByNoise;
                case LifeEvent.UsedLatrine: return Text.LifeUsedLatrine;
                case LifeEvent.NoRecreation: return Text.LifeNoRecreation;
                case LifeEvent.SkippedHandWash: return Text.LifeSkippedHandWash;
                case LifeEvent.DisappointingArt: return Text.LifeDisappointingArt;
                case LifeEvent.AteAlone: return Text.LifeAteAlone;
                case LifeEvent.WorkedInDark: return Text.LifeWorkedInDark;
                case LifeEvent.LowOnOil: return Text.LifeLowOnOil;
                case LifeEvent.GunkTrouble: return Text.LifeGunkTrouble;
                case LifeEvent.WaterDamage: return Text.LifeWaterDamage;
                case LifeEvent.MosquitoBite: return Text.LifeMosquitoBite;
                case LifeEvent.SleptBesidePartner: return Text.LifeSleptBesidePartner;
                case LifeEvent.ComfortedSomeone: return Text.LifeComfortedSomeone;
                case LifeEvent.Researched: return Text.LifeResearched;
                case LifeEvent.TriedNewFood: return Text.LifeTriedNewFood;
                case LifeEvent.TriedNewPastime: return Text.LifeTriedNewPastime;
                case LifeEvent.TendedPlants: return Text.LifeTendedPlants;
                case LifeEvent.Doctored: return Text.LifeDoctored;
                case LifeEvent.Danced: return Text.LifeDanced;
                case LifeEvent.WellSocialised: return Text.LifeWellSocialised;
                case LifeEvent.PrintDay: return Text.LifePrintDay;
                case LifeEvent.Lonely: return Text.LifeLonely;
                case LifeEvent.RanIntoRival: return Text.LifeRanIntoRival;
                case LifeEvent.FriendDied: return Text.LifeFriendDied;
                case LifeEvent.Partied: return Text.LifePartied;
                case LifeEvent.Celebrated: return Text.LifeCelebrated;
                case LifeEvent.DinnerTogether: return Text.LifeDinnerTogether;
                case LifeEvent.Memorial: return Text.LifeMemorial;
                case LifeEvent.WonMatch: return Text.LifeWonMatch;
                case LifeEvent.LostMatch: return Text.LifeLostMatch;
                case LifeEvent.Argued: return Text.LifeArgued;
                case LifeEvent.PlayedBoardGame: return Text.LifePlayedBoardGame;
                case LifeEvent.WonBoardGame: return Text.LifeWonBoardGame;
                default: return e.ToString();
            }
        }
    }
}
