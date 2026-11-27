using System;
using GravitasRelationships.Core;
using GravitasRelationships.Rooms;
using GravitasRelationships.Social;
using GravitasRelationships.Ui;
using HarmonyLib;
using KMod;

namespace GravitasRelationships
{
    /// <summary>Mod entry point. Patches are applied one by one: a target missing on a game build turns off only its part.</summary>
    public sealed class GravitasRelationshipsMod : UserMod2
    {
        public override void OnLoad(Harmony harmony)
        {
            try
            {
                Text.Register();
                Patching.Apply(harmony, AccessTools.Method(typeof(Db), nameof(Db.Initialize)), "Db.Initialize", typeof(GravitasRelationshipsMod),
                    postfix: nameof(Db_Initialize_Postfix));
                SharedQuarters.Install(harmony);
                Hooks.Install(harmony);
                BioSection.Install(harmony);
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
