using System;
using DupeLife.Core;
using DupeLife.Events;
using DupeLife.Life;
using DupeLife.Places;
using DupeLife.Social;
using DupeLife.Ui;
using HarmonyLib;
using KMod;

namespace DupeLife
{
    /// <summary>
    /// Mod entry point. Patches are applied one by one: a target missing on a game build turns off only its part. A part
    /// whose option is off adds nothing to a colony that never used it, and keeps what a colony already has, inert.
    /// Nothing in the mod changes morale.
    /// </summary>
    public sealed class DupeLifeMod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            try
            {
                Options.Load();
                Options options = Options.Instance;
                Text.Register();
                GameTable.AddStrings();
                if (options.GameTable)
                {
                    GameTable.Install(harmony);
                }
                // Saved data of a part that is off stays in the colony, inert (KeptComponents).
                KeptComponents.Install(harmony);
                SharedBed.InstallPrefab(harmony);
                Hooks.InstallLedger(harmony);
                if (options.SharedBed)
                {
                    SharedBed.Install(harmony);
                }
                LifeHooks.InstallPrefab(harmony);
                EventHooks.InstallPrefab(harmony);
                CakeArt.Install(harmony, path);
                if (LifePlanner.Running)
                {
                    EventHooks.Install(harmony);
                }
                if ((options.Social && options.PartnerBedroom) || options.Fulfilment || options.GameTable)
                {
                    Patching.Apply(harmony, AccessTools.Method(typeof(Db), nameof(Db.Initialize)), "Db.Initialize", typeof(DupeLifeMod),
                        postfix: nameof(Db_Initialize_Postfix));
                }
                if (LifeRecord.Running)
                {
                    LifeHooks.Install(harmony);
                }
                if (options.Fulfilment)
                {
                    LifePerks.Install(harmony);
                }
                if (options.Social)
                {
                    Hooks.Install(harmony);
                    Competition.Install(harmony);
                    if (options.PartnerBedroom)
                    {
                        PartnerBedroom.Install(harmony);
                    }
                    if (options.Affinity)
                    {
                        Affinity.Install(harmony);
                    }
                }
                if (options.LifeTab)
                {
                    DupeTabs.Install(harmony);
                }
                if (options.ColonyLife && (options.Social || options.Fulfilment || options.SocialNeed))
                {
                    ColonyLifeMenu.Install(harmony);
                }
                Log.Info(string.Format("options: social {0}, Life tab {1}, colony life {8}, parties {9}, game table {10}, shared bed {2}, affinity {3}, fulfilment {4}, social need {5}, partner bedroom {6}, year {7} cycles",
                    options.Social, options.LifeTab, options.SharedBed, options.Affinity, options.Fulfilment, options.SocialNeed, options.PartnerBedroom,
                    options.YearCycles, options.ColonyLife, options.Parties, options.GameTable));
            }
            catch (Exception e)
            {
                Log.Warn("load failed: " + e);
            }
        }

        private static void Db_Initialize_Postfix()
        {
            try
            {
                Options options = Options.Instance;
                if (options.GameTable)
                {
                    GameTable.Register(Db.Get());
                }
                if (options.Social && options.PartnerBedroom)
                {
                    PartnerBedroom.Wrap();
                }
                if (options.Fulfilment)
                {
                    LifePerks.Register();
                }
            }
            catch (Exception e)
            {
                Log.WarnOnce("Effects", e);
            }
        }
    }
}
