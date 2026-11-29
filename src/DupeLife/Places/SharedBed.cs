using System;
using System.Collections.Generic;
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
        /// <summary>Side B's sleeper lies a little higher, and is drawn behind A, so their legs tuck behind A's.</summary>
        private const float SideBLift = 0.04f;

        /// <summary>
        /// Where the two sleepers' anims are drawn, in cells from the bed's origin cell, chosen so each head rests over
        /// the sleeping surface (legs overlap in the middle where the surface is short). Default: the Comfy Bed and the
        /// skins with the same mattress.
        /// </summary>
        private static readonly Spots DefaultSpots = new Spots(0.6f, 0.45f);

        /// <summary>Skins whose sleeping surface is shorter than the Comfy Bed's or off its centre, by facade id.</summary>
        private static readonly Dictionary<string, Spots> SkinSpots = new Dictionary<string, Spots>
        {
            { "LuxuryBed_boat", new Spots(0.34f, 0.52f) },
            { "LuxuryBed_bouncy", new Spots(0.67f, 0.44f) },
            { "LuxuryBed_grandprix", new Spots(0.34f, 0.77f) },
            { "LuxuryBed_rocket", new Spots(0.5f, 0.95f) },
            { "LuxuryBed_puft", new Spots(0.62f, 0.61f) },
            { "permit_elegantbed_puft", new Spots(0.62f, 0.61f) },
            { "LuxuryBed_hand", new Spots(0.8f, 1.25f) },
            { "LuxuryBed_rubiks", new Spots(0.7f, 0.65f) },
            { "permit_elegantbed_hatch", new Spots(0.7f, 0.7f) },
            { "permit_elegantbed_hatch_c2", new Spots(0.7f, 0.7f) },
            { "permit_elegantbed_submarine", new Spots(0.6f, 0.8f) },
            { "permit_elegantbed_pip_c2", new Spots(0.55f, 0.5f) },
        };

        private static readonly Action<object, object> OnRefreshUserMenuDelegate = (bed, _) => ((SharedBed)bed).OnRefreshUserMenu();

        [Serialize] private Ref<MinionAssignablesProxy> sideBOwner = new Ref<MinionAssignablesProxy>();

        private Ownable sideB;

        /// <summary>True while someone owns side B; side A then lies on its own half.</summary>
        public bool IsShared => sideB != null && sideB.IsAssigned();

        public Ownable SideB => sideB;

        /// <summary>
        /// Where each sleeper's anim is drawn, from the bed's origin cell: heads at opposite ends, feet towards the
        /// middle. A faces right (the game's default), B faces left.
        /// </summary>
        public Vector3 SideAOffset => new Vector3(CurrentSpots.A, 0f, 0f);

        public Vector3 SideBOffset => new Vector3(CurrentSpots.B, SideBLift, 0f);

        private Spots CurrentSpots
        {
            get
            {
                string skin = GetComponent<BuildingFacade>()?.CurrentFacade;
                return skin != null && SkinSpots.TryGetValue(skin, out Spots spots) ? spots : DefaultSpots;
            }
        }

        /// <summary>
        /// The Comfy Bed prefab hook, installed whatever the option: on, the bed gets this component; off, it is only kept
        /// where a save holds one.
        /// </summary>
        public static void InstallPrefab(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Method(typeof(LuxuryBedConfig), nameof(LuxuryBedConfig.DoPostConfigureComplete)),
                "LuxuryBedConfig.DoPostConfigureComplete", typeof(SharedBed), postfix: nameof(LuxuryBed_Postfix));
        }

        public static void Install(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Method(typeof(Workable), nameof(Workable.GetWorkOffset)), "Workable.GetWorkOffset",
                typeof(SharedBed), postfix: nameof(GetWorkOffset_Postfix));
            Patching.Apply(harmony, AccessTools.Method(typeof(BuildingFacade), nameof(BuildingFacade.ChangeBuilding)), "BuildingFacade.ChangeBuilding",
                typeof(SharedBed), postfix: nameof(ChangeBuilding_Postfix));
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
            // Kept from a save while the option is off: inert, side B's owner saved again as loaded.
            if (!Options.Instance.SharedBed)
            {
                return;
            }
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
                if (Options.Instance.SharedBed)
                {
                    go.AddOrGet<SharedBed>();
                    go.AddOrGet<SharedBedPillow>();
                }
                else
                {
                    KeptComponents.Keep<SharedBed>(go);
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.Prefab", e);
            }
        }

        /// <summary>A new skin: its pillow, and sleepers already lying down moved to its spacing.</summary>
        private void OnSkinChanged()
        {
            RefreshPillow();
            MoveSleeper(GetComponent<Sleepable>().worker, SideAOffset);
            MoveSleeper(GetComponent<DefragmentationZone>()?.worker, SideAOffset);
            if (sideB != null)
            {
                MoveSleeper(sideB.GetComponent<Sleepable>().worker, SideBOffset);
                MoveSleeper(sideB.GetComponent<DefragmentationZone>()?.worker, SideBOffset);
            }
        }

        /// <summary>Redraws a sleeper at a new offset; one lying at the vanilla spot (bed not shared then) stays there.</summary>
        private static void MoveSleeper(WorkerBase worker, Vector3 offset)
        {
            if (!(worker is StandardWorker sleeper) || sleeper.workAnimOffset == Vector3.zero)
            {
                return;
            }
            sleeper.GetComponent<KAnimControllerBase>().Offset += offset - sleeper.workAnimOffset;
            sleeper.workAnimOffset = offset;
        }

        private static void ChangeBuilding_Postfix(BuildingFacade __instance)
        {
            try
            {
                if (__instance.TryGetComponent(out SharedBed bed))
                {
                    bed.OnSkinChanged();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.ChangeBuilding", e);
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
                    __result = bed.SideAOffset;
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("SharedBed.GetWorkOffset", e);
            }
        }

        /// <summary>The x of side A's and side B's sleeper anims, in cells from the bed's origin cell.</summary>
        private readonly struct Spots
        {
            public readonly float A;
            public readonly float B;

            public Spots(float a, float b)
            {
                A = a;
                B = b;
            }
        }
    }
}
