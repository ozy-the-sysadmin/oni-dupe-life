using System;
using DupeLife.Core;
using DupeLife.Places;
using DupeLife.Rooms;
using DupeLife.Social;
using DupeLife.Ui;
using HarmonyLib;
using KMod;

namespace DupeLife
{
    /// <summary>Mod entry point. Patches are applied one by one: a target missing on a game build turns off only its part.</summary>
    public sealed class DupeLifeMod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            try
            {
                Text.Register();
                Patching.Apply(harmony, AccessTools.Method(typeof(Db), nameof(Db.Initialize)), "Db.Initialize", typeof(DupeLifeMod),
                    postfix: nameof(Db_Initialize_Postfix));
                SharedQuarters.Install(harmony);
                SharedBed.Install(harmony);
                Hooks.Install(harmony);
                Affinity.Install(harmony);
                BioSection.Install(harmony);
                DupeTabs.Install(harmony);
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
                SocialEffects.Register();
            }
            catch (Exception e)
            {
                Log.WarnOnce("Effects", e);
            }
        }
    }
}
