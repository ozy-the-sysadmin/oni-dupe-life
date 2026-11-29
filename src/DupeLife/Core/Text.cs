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
        public static LocString SharedBedNotPartner = "Only partners share a bed, and {0} is not {1}'s partner.";
        public static LocString SharedBedIsFirstSleeper = "{0} already sleeps on the other half.";
        public static LocString SharedBedNoFirstSleeper = "Only the first sleeper's partner may share the bed, so assign the first sleeper first.";

        // ---- Affinity at breaks ----
        public static LocString PreconditionAffinity = "Company of friends";

        // ---- Ties ----
        public static LocString TieFriend = "Friend";
        public static LocString TieBestFriend = "Best friend";
        public static LocString TiePartner = "Partner";
        public static LocString TieRival = "Rival";

        // ---- Life tab ----
        public static LocString TabLife = "Life";
        public static LocString TabLifeTooltip = "What this Duplicant needs, and who they get along with.";
        public static LocString SectionNeeds = "NEEDS";
        public static LocString SectionSocial = "SOCIAL";
        public static LocString RowValue = "{0}: {1}";

        // ---- Bio tab section ----
        public static LocString RowTie = "{0}: {1}";
        public static LocString RowNoTies = "No close ties yet";
        public static LocString RowNoTiesTooltip = "Ties form from chats, shared meals and breaks, and from what happens in the colony.";
        public static LocString RowNear = "Getting along: {0}";
        public static LocString RowAtOdds = "At odds: {0}";
        public static LocString RowPrintDay = "Print day in {0} cycles";
        public static LocString RowPrintDayToday = "Print day today";
        public static LocString RowPrintDayTooltip = "The anniversary of their printing.";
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
        public static LocString EventBecameBestFriends = "{0} and {1} became best friends";
        public static LocString EventBestFriendsEnded = "{0} and {1} are no longer best friends";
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
        public static LocString MomentWokenBySneeze = "{0}'s sneeze woke {1}";
        public static LocString MomentWokenBySnore = "{0}'s snoring woke {1}";
        public static LocString MomentWokenByClimber = "{0} climbed past {1}'s ladder bed and woke them";
        public static LocString MomentSmelledStinky = "{1} caught a whiff of {0}";
        public static LocString MomentWailedAt = "{0} wailed at {1}";
        public static LocString MomentZapped = "{0} zapped {1}";
        public static LocString MomentPrintDay = "Celebrated {0}'s print day";
        public static LocString MomentWorkEncouraged = "{0} cheered {1} on";

        // ---- Thriving ----
        public static LocString EffectThrivingName = "Thriving";
        public static LocString EffectThrivingTooltip = "Life is going well. Learns faster, and is overjoyed more easily.";
        public static LocString AttributeSkillExperience = "Skill experience";
        public static LocString AttributeSkillExperienceDesc = "Extra experience towards skill points.";

        // ---- Tracks ----
        public static LocString TrackCraft = "Craft";
        public static LocString TrackComfort = "Comfort";
        public static LocString TrackCompany = "Company";
        public static LocString TrackDiscovery = "Discovery";
        public static LocString TrackCare = "Care";
        public static LocString TrackExpression = "Expression";

        // ---- Perks ----
        public static LocString PerkDesc = "A {0} perk, held while that track stays high. {1}";
        public static LocString PerkAttributeEffect = "{0} {1}.";
        public static LocString PerkDeepDigger = "Deep Digger";
        public static LocString PerkSureBuilder = "Sure Builder";
        public static LocString PerkTinkerer = "Tinkerer";
        public static LocString PerkQuickStudy = "Quick Study";
        public static LocString PerkQuickStudyEffect = "Gains skill experience 10 % faster.";
        public static LocString PerkStrongBack = "Strong Back";
        public static LocString PerkSoundSleeper = "Sound Sleeper";
        public static LocString PerkSoundSleeperEffect = "Light no longer wakes them.";
        public static LocString PerkWarmSleeper = "Warm Sleeper";
        public static LocString PerkWarmSleeperEffect = "Cold no longer wakes them.";
        public static LocString PerkDryFeet = "Dry Feet";
        public static LocString PerkDryFeetEffect = "Wet feet no longer bother them.";
        public static LocString PerkSteadyEars = "Steady Ears";
        public static LocString PerkSteadyEarsEffect = "High pressure no longer pops their eardrums.";
        public static LocString PerkDeepRest = "Deep Rest";
        public static LocString PerkDeepRestEffect = "Stamina lasts 10 % longer.";
        public static LocString PerkGoodListener = "Good Listener";
        public static LocString PerkGoodListenerEffect = "Social fills 25 % faster.";
        public static LocString PerkComforter = "Comforter";
        public static LocString PerkComforterEffect = "Showing concern takes 5 % stress off a stressed Duplicant.";
        public static LocString PerkFastFriends = "Fast Friends";
        public static LocString PerkFastFriendsEffect = "Good chats bring others closer 25 % faster.";
        public static LocString PerkEasygoing = "Easygoing";
        public static LocString PerkEasygoingEffect = "Disagreements weigh 25 % less.";
        public static LocString PerkThickSkinned = "Thick Skinned";
        public static LocString PerkThickSkinnedEffect = "Stinky Duplicants no longer bother them.";
        public static LocString PerkLabRegular = "Lab Regular";
        public static LocString PerkNavigator = "Navigator";
        public static LocString PerkSteadyLungs = "Steady Lungs";
        public static LocString PerkSteadyLungsEffect = "Uses 10 % less oxygen.";
        public static LocString PerkFrostHardy = "Frost Hardy";
        public static LocString PerkFrostHardyEffect = "Cold air no longer bothers them.";
        public static LocString PerkExplorer = "Explorer";
        public static LocString PerkPlantFriend = "Plant Friend";
        public static LocString PerkCritterFriend = "Critter Friend";
        public static LocString PerkKitchenRegular = "Kitchen Regular";
        public static LocString PerkGentleHands = "Gentle Hands";
        public static LocString PerkCleanHands = "Clean Hands";
        public static LocString PerkArtistsEye = "Artist's Eye";
        public static LocString PerkSnazzy = "Snazzy";
        public static LocString PerkFreeSpirit = "Free Spirit";
        public static LocString PerkFreeSpiritEffect = "Stress falls 5 % more each cycle.";
        public static LocString PerkCleanLook = "Clean Look";
        public static LocString PerkCleanLookEffect = "A soiled suit no longer bothers them.";
        public static LocString PerkGraceful = "Graceful";
        public static LocString PerkGracefulEffect = "+1 Athletics and +1 Creativity.";

        // ---- The day's events (Fulfilment) ----
        public static LocString LifeSleptWell = "Slept through the night";
        public static LocString LifeSleptInPrivateBedroom = "Slept in a private bedroom";
        public static LocString LifeSleptInBedroom = "Slept in a bedroom";
        public static LocString LifeSleptInComfyBed = "Slept in a Comfy Bed";
        public static LocString LifeAteGoodMeal = "A meal better than expected";
        public static LocString LifeAteInGreatHall = "Ate in a Great Hall";
        public static LocString LifeAteInMessHall = "Ate in a Mess Hall";
        public static LocString LifeSaltedMeal = "A salted meal";
        public static LocString LifeHadFun = "Had fun";
        public static LocString LifeSocialised = "Chatted at the water cooler";
        public static LocString LifeBreakTogether = "A break with others";
        public static LocString LifeAteTogether = "Ate with others";
        public static LocString LifeShowered = "Took a shower";
        public static LocString LifeUsedWashroom = "Used a proper washroom";
        public static LocString LifeWashedHands = "Washed hands";
        public static LocString LifePleasantDecor = "Pleasant surroundings";
        public static LocString LifeLevelUp = "Got better at something";
        public static LocString LifeSkillPoint = "Earned a skill point";
        public static LocString LifeLearnedSkill = "Learned a skill";
        public static LocString LifeCheered = "Cheered up by an overjoyed Duplicant";
        public static LocString LifeEncouraged = "Encouraged at work";
        public static LocString LifeGreeted = "Greeted someone";
        public static LocString LifeGoodChat = "A good chat";
        public static LocString LifeComforted = "Comforted while stressed";
        public static LocString LifeMassage = "A massage";
        public static LocString LifeWarmedUp = "Warmed up";
        public static LocString LifeVisitedPark = "Walked through a park";
        public static LocString LifePhoneChat = "A phone chat";
        public static LocString LifeNewCrew = "New crew arrived";
        public static LocString LifeGroomedCritter = "Groomed a critter";
        public static LocString LifeHarvested = "Brought in a harvest";
        public static LocString LifeTinkered = "Tended plants or machines";
        public static LocString LifeSmelledFlowers = "Smelled flowers";
        public static LocString LifeWorkedInLight = "Worked in good light";
        public static LocString LifeFineArt = "Made a fine artwork";
        public static LocString LifeCooked = "Cooked a meal";
        public static LocString LifeFlewTogether = "Flew with the crew";
        public static LocString LifeFreshOil = "Fresh oil";
        public static LocString LifeEmptiedGunk = "Emptied gunk";
        public static LocString LifeStarryEyed = "Saw the stars";
        public static LocString LifeAnalysedArtifact = "Analysed an artifact";
        public static LocString LifeWorkedSideBySide = "Worked side by side";
        public static LocString LifeWorkedInInterest = "Worked in an interest";
        public static LocString LifeAteFavouriteMeal = "Ate a favourite meal";
        public static LocString LifeEnjoyedFavouritePastime = "Enjoyed a favourite pastime";
        public static LocString LifeWokenByLight = "Woken by the light";
        public static LocString LifeWokenByCold = "Woken by the cold";
        public static LocString LifeAtePoorMeal = "A meal worse than expected";
        public static LocString LifeAteStanding = "Ate standing up";
        public static LocString LifeDullDecor = "Dull surroundings";
        public static LocString LifeTooCold = "Too cold";
        public static LocString LifeTooHot = "Too hot";
        public static LocString LifeWetFeet = "Wet feet";
        public static LocString LifeSlipped = "Slipped";
        public static LocString LifePoppedEardrums = "Popped eardrums";
        public static LocString LifePollutedAir = "Breathed polluted air";
        public static LocString LifeEyeIrritation = "Irritated eyes";
        public static LocString LifeFullBladder = "Needed the toilet at work";
        public static LocString LifeSoiledSuit = "A soiled suit";
        public static LocString LifeStressed = "Stressed";
        public static LocString LifeSmelledStinky = "Smelled someone stinky";
        public static LocString LifeDisagreement = "A disagreement";
        public static LocString LifeWokenByClimber = "Woken by a climber";
        public static LocString LifeWokenByNoise = "Woken by a noise";
        public static LocString LifeUsedLatrine = "Used an outhouse";
        public static LocString LifeNoRecreation = "No fun in downtime";
        public static LocString LifeSkippedHandWash = "Skipped washing hands";
        public static LocString LifeDisappointingArt = "Disappointed by own artwork";
        public static LocString LifeAteAlone = "Ate alone";
        public static LocString LifeWorkedInDark = "Worked in the dark";
        public static LocString LifeLowOnOil = "Low on oil";
        public static LocString LifeGunkTrouble = "Gunk trouble";
        public static LocString LifeWaterDamage = "Water damage";
        public static LocString LifeMosquitoBite = "Bitten by a mosquito";
        public static LocString LifeSleptBesidePartner = "Slept near their partner";
        public static LocString LifeComfortedSomeone = "Comforted someone";
        public static LocString LifeResearched = "Did research";
        public static LocString LifeTriedNewFood = "Tried a new food";
        public static LocString LifeTriedNewPastime = "Tried a new pastime";
        public static LocString LifeTendedPlants = "Tended plants";
        public static LocString LifeDoctored = "Treated a patient";
        public static LocString LifeDanced = "Danced";
        public static LocString LifeWellSocialised = "Well socialised";
        public static LocString LifePrintDay = "Print day";
        public static LocString LifeLonely = "Lonely";
        public static LocString LifeRanIntoRival = "Ran into a rival";
        public static LocString LifeFriendDied = "Lost a friend";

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
