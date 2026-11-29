using System;
using DupeLife.Core;
using HarmonyLib;
using UnityEngine;

namespace DupeLife.Ui
{
    /// <summary>
    /// Adds the Needs and Social tabs to the details panel, after the game's own four. The game shows a tab only while
    /// its panel is valid for the selection, so both appear for Duplicants alone.
    /// </summary>
    internal static class DupeTabs
    {
        public const string NeedsId = "DUPELIFE_NEEDS";
        public const string SocialId = "DUPELIFE_SOCIAL";

        public static void Install(Harmony harmony)
        {
            Patching.Apply(harmony, AccessTools.Method(typeof(DetailTabHeader), nameof(DetailTabHeader.Init)), "DetailTabHeader.Init",
                typeof(DupeTabs), postfix: nameof(Init_Postfix));
        }

        private static void Init_Postfix(DetailTabHeader __instance)
        {
            try
            {
                // Templates live under an inactive holder, so the cloned vanilla panel never wakes up.
                GameObject holder = new GameObject("DupeLifeTabTemplates");
                holder.SetActive(false);
                holder.transform.SetParent(__instance.transform, false);
                __instance.MakeTab(NeedsId, Text.TabNeeds, Icon("icon_category_morale"), Text.TabNeedsTooltip,
                    Template<NeedsPanel>(__instance.minionPersonalityPanel, holder));
                __instance.MakeTab(SocialId, Text.TabSocial, Icon("crew_state_happy"), Text.TabSocialTooltip,
                    Template<SocialPanel>(__instance.minionPersonalityPanel, holder));
            }
            catch (Exception e)
            {
                Log.WarnOnce("DupeTabs.Init", e);
            }
        }

        private static Sprite Icon(string name) => Assets.GetSprite(name) ?? Assets.GetSprite("icon_display_screen_bio");

        /// <summary>
        /// A copy of the Bio tab's panel with its own component swapped for <typeparamref name="T"/>, so the new panel
        /// keeps the vanilla layout (size, padding, spacing) and its sections stack the same way.
        /// </summary>
        private static GameObject Template<T>(GameObject vanilla, GameObject holder) where T : DupeTab
        {
            GameObject template = UnityEngine.Object.Instantiate(vanilla, holder.transform, false);
            template.name = typeof(T).Name;
            UnityEngine.Object.DestroyImmediate(template.GetComponent<MinionPersonalityPanel>());
            for (int i = template.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(template.transform.GetChild(i).gameObject);
            }
            template.AddComponent<T>();
            return template;
        }
    }
}
