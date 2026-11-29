using System;
using DupeLife.Core;
using HarmonyLib;
using KSerialization;
using UnityEngine;

namespace DupeLife.Places
{
    /// <summary>
    /// A second sleep spot on every Comfy Bed. Side A is the bed itself, untouched; side B is an unsaved entity
    /// (<see cref="SharedBedSideConfig"/>) at the bed's position with its own Ownable, Sleepable and Bed. Side B's
    /// owner is saved here, so a save loads without the mod: the game skips this unknown component and the bed is
    /// vanilla. Rooms only see the building, so a room with one shared Comfy Bed stays a Private Bedroom for both.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SharedBed : KMonoBehaviour
    {
        /// <summary>
        /// Where each sleeper's anim is drawn, from the bed's origin cell: heads at opposite ends, feet meeting in the
        /// middle. A faces right (the game's default), B faces left.
        /// </summary>
        public static readonly Vector3 SideAOffset = new Vector3(0.65f, 0f, 0f);
        public static readonly Vector3 SideBOffset = new Vector3(0.35f, 0f, 0f);

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (bed, _) => ((SharedBed)bed).OnRefreshUserMenu();

        [Serialize] private Ref<MinionAssignablesProxy> sideBOwner = new Ref<MinionAssignablesProxy>();

        private Ownable sideB;

        /// <summary>True while someone owns side B; side A then lies on its own half.</summary>
        public bool IsShared => sideB != null && sideB.IsAssigned();

        public Ownable SideB => sideB;

        public static void Install(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Method(typeof(LuxuryBedConfig), nameof(LuxuryBedConfig.DoPostConfigureComplete)),
                "LuxuryBedConfig.DoPostConfigureComplete", typeof(SharedBed), postfix: nameof(LuxuryBed_Postfix));
            Patching.Apply(harmony, AccessTools.Method(typeof(Workable), nameof(Workable.GetWorkOffset)), "Workable.GetWorkOffset",
                typeof(SharedBed), postfix: nameof(GetWorkOffset_Postfix));
            Patching.Apply(harmony, AccessTools.Method(typeof(BuildingFacade), nameof(BuildingFacade.ChangeBuilding)), "BuildingFacade.ChangeBuilding",
                typeof(SharedBedPillow), postfix: nameof(SharedBedPillow.OnSkinChanged));
            Patching.Apply(harmony, AccessTools.Method(typeof(Def), nameof(Def.GetUISprite), new[] { typeof(object), typeof(string), typeof(bool) }),
                "Def.GetUISprite", typeof(SharedBed), prefix: nameof(GetUISprite_Prefix));
        }

        /// <summary>
        /// Who may take side B. Every Duplicant for now; the partner rule goes here.
        /// </summary>
        public static bool MaySleepOnSideB(MinionAssignablesProxy proxy) => proxy != null;

        protected override void OnSpawn()
        {
            base.OnSpawn();
            Subscribe((int)GameHashes.RefreshUserMenu, OnRefreshUserMenuDelegate, this);
            GameObject go = Util.KInstantiate(Assets.GetPrefab(SharedBedSideConfig.Id), transform.GetPosition());
            go.GetComponent<SharedBedSide>().Bed = this;
            sideB = go.GetComponent<Ownable>();
            go.SetActive(true);
        }

        protected override void OnCleanUp()
        {
            if (sideB != null)
            {
                sideB.OnAssign -= OnSideBAssigned;
                Util.KDestroyGameObject(sideB.gameObject);
                sideB = null;
            }
            base.OnCleanUp();
        }

        /// <summary>Side B's saved owner, or null.</summary>
        internal MinionAssignablesProxy SavedSideBOwner => sideBOwner.Get();

        internal void OnSideBAssigned(IAssignableIdentity owner)
        {
            sideBOwner.Set(owner as MinionAssignablesProxy);
            RefreshPillow();
        }

        /// <summary>Shows the second pillow while side B is owned, for the bed's current skin.</summary>
        internal void RefreshPillow() => GetComponent<SharedBedPillow>().Refresh(IsShared);

        private void OnRefreshUserMenu()
        {
            if (sideB == null)
            {
                return;
            }
            Game.Instance.userMenu.AddButton(gameObject, new KIconButtonMenu.ButtonInfo("action_control", Text.SharedBedSecondSleeper,
                () => SelectTool.Instance.Select(sideB.GetComponent<KSelectable>()), tooltipText: Text.SharedBedSecondSleeperTooltip));
        }

        private static void LuxuryBed_Postfix(GameObject go)
        {
            try
            {
                go.AddOrGet<SharedBed>();
                go.AddOrGet<SharedBedPillow>();
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.Prefab", e);
            }
        }

        /// <summary>Side B shows its bed's icon (the prefab's, for side B's own prefab), as the game does for table seats.</summary>
        private static void GetUISprite_Prefix(ref object item)
        {
            try
            {
                if (item is GameObject go && go.TryGetComponent(out SharedBedSide side))
                {
                    item = side.Bed != null ? side.Bed.gameObject : Assets.GetPrefab(LuxuryBedConfig.ID);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.GetUISprite", e);
            }
        }

        /// <summary>Moves side A's sleeper to its own half while side B is owned. Side B's workables override the offset.</summary>
        private static void GetWorkOffset_Postfix(Workable __instance, ref Vector3 __result)
        {
            if (!(__instance is Sleepable) && !(__instance is DefragmentationZone))
            {
                return;
            }
            try
            {
                if (__instance.TryGetComponent(out SharedBed bed) && bed.IsShared)
                {
                    __result = SideAOffset;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.GetWorkOffset", e);
            }
        }
    }
}
