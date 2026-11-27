using System;
using System.Reflection;
using HarmonyLib;

namespace GravitasRelationships.Core
{
    /// <summary>Applies one patch at a time, so a target missing on a game build disables only what depends on it.</summary>
    internal static class Patching
    {
        public static bool Apply(Harmony harmony, MethodBase target, string what, Type owner, string prefix = null, string postfix = null)
        {
            try
            {
                if (target == null)
                {
                    Log.Warn(what + ": not found on this game build; the part that needs it is off");
                    return false;
                }
                harmony.Patch(target,
                    prefix: prefix == null ? null : new HarmonyMethod(AccessTools.Method(owner, prefix)),
                    postfix: postfix == null ? null : new HarmonyMethod(AccessTools.Method(owner, postfix)));
                return true;
            }
            catch (Exception e)
            {
                Log.Warn(what + ": patch failed, the part that needs it is off: " + e);
                return false;
            }
        }
    }
}
