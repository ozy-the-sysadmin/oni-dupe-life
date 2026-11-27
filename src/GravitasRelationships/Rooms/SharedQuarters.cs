using System;
using Database;
using GravitasRelationships.Core;
using HarmonyLib;

namespace GravitasRelationships.Rooms
{
    /// <summary>
    /// Shared Quarters: a Private Bedroom's requirements, but exactly two Comfy Beds. Its own bonus is the Luxury
    /// Barracks' (vanilla sleep morale: Barracks +1, Luxury Barracks +2, Private Bedroom +3); partners who sleep in the same
    /// room get "Slept beside my partner" on top (SocialLedger presence check), which makes it the best bedroom for a pair
    /// and a worse one for anyone else.
    ///
    /// The game picks a room's type as the first fully met type that no other fully met type upgrades
    /// (RoomTypes.GetRoomType / HasAmbiguousRoomType): adding Shared Quarters to the upgrade paths of the Bedroom (Luxury
    /// Barracks) and the Barracks makes it win where all three are met. Room types are worked out again on load, so a save
    /// without the mod simply sees a Luxury Barracks.
    /// </summary>
    internal static class SharedQuarters
    {
        public const string Id = "GravitasRel_SharedQuarters";

        public static RoomType Type { get; private set; }

        public static void Install(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Constructor(typeof(RoomTypes), new[] { typeof(ResourceSet) }), "RoomTypes(ResourceSet)",
                typeof(SharedQuarters), postfix: nameof(RoomTypes_Ctor_Postfix));
        }

        private static void RoomTypes_Ctor_Postfix(RoomTypes __instance)
        {
            try
            {
                RoomConstraints.Constraint twoBeds = new RoomConstraints.Constraint(
                    bc => bc.HasTag(RoomConstraints.ConstraintTags.LuxuryBedType),
                    room => CountLuxuryBeds(room) == 2,
                    1, Text.CriterionTwoBedsName, Text.CriterionTwoBedsDescription);
                Type = __instance.Add(new RoomType(Id, Text.RoomName, Text.RoomDescription, Text.RoomTooltip, Text.RoomEffect,
                    Db.Get().RoomTypeCategories.Sleep, twoBeds,
                    new[]
                    {
                        RoomConstraints.NO_COTS,
                        RoomConstraints.MINIMUM_SIZE_24,
                        RoomConstraints.MAXIMUM_SIZE_64,
                        RoomConstraints.CEILING_HEIGHT_4,
                        RoomConstraints.DECORATIVE_ITEM_2,
                        RoomConstraints.NO_INDUSTRIAL_MACHINERY,
                        RoomConstraints.IS_BACKWALLED,
                    },
                    new[] { RoomDetails.SIZE, RoomDetails.BUILDING_COUNT },
                    1, null, false, false, new[] { "RoomBedroom", "LuxuryBarracksStamina" }, 4));
                __instance.Bedroom.upgrade_paths = Append(__instance.Bedroom.upgrade_paths, Type);
                __instance.Barracks.upgrade_paths = Append(__instance.Barracks.upgrade_paths, Type);
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedQuarters.Register", e);
            }
        }

        private static int CountLuxuryBeds(Room room)
        {
            int count = 0;
            for (int i = 0; i < room.buildings.Count && count < 3; i++)
            {
                if (room.buildings[i].HasTag(RoomConstraints.ConstraintTags.LuxuryBedType))
                {
                    count++;
                }
            }
            return count;
        }

        private static RoomType[] Append(RoomType[] paths, RoomType type)
        {
            if (paths == null)
            {
                return new[] { type };
            }
            RoomType[] result = new RoomType[paths.Length + 1];
            paths.CopyTo(result, 0);
            result[paths.Length] = type;
            return result;
        }
    }
}
