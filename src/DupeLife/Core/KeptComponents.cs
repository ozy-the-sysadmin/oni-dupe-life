using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DupeLife.Core
{
    /// <summary>
    /// Keeps a part's saved data while its option is off. Instead of adding the component, a part that is off declares it
    /// optional on the object (<c>SaveLoadRoot.DeclareOptionalComponent</c>): the loader then adds it only to objects whose
    /// save holds data for it, so a colony that never used the part gets nothing and one that did keeps its data, inert,
    /// and saves it again unchanged. The loader finds the declared type with <c>Type.GetType(name)</c>, which cannot see
    /// mod types; a transpiler on <c>SaveLoadRoot.LoadInternal</c> routes that one call through <see cref="Resolve"/>.
    /// </summary>
    internal static class KeptComponents
    {
        private static readonly Dictionary<string, Type> kept = new Dictionary<string, Type>();
        private static bool installed;
        private static bool transpiled;

        public static void Install(Harmony harmony)
        {
            // Without the rerouted lookup a declared type would resolve to null and break the load: then nothing is kept.
            installed = Patching.Apply(harmony, AccessTools.Method(typeof(SaveLoadRoot), "LoadInternal"), "SaveLoadRoot.LoadInternal",
                typeof(KeptComponents), transpiler: nameof(LoadInternal_Transpiler)) && transpiled;
        }

        /// <summary>Declares <typeparamref name="T"/> optional on the object, so saved data for it is loaded and kept.</summary>
        public static void Keep<T>(GameObject go) where T : KMonoBehaviour
        {
            if (!installed || go == null || !go.TryGetComponent(out SaveLoadRoot root))
            {
                return;
            }
            kept[typeof(T).ToString()] = typeof(T);
            if (!root.m_optionalComponentTypeNames.Contains(typeof(T).ToString()))
            {
                root.DeclareOptionalComponent<T>();
            }
        }

        private static Type Resolve(string name) => kept.TryGetValue(name, out Type type) ? type : Type.GetType(name);

        private static IEnumerable<CodeInstruction> LoadInternal_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo getType = AccessTools.Method(typeof(Type), nameof(Type.GetType), new[] { typeof(string) });
            MethodInfo resolve = AccessTools.Method(typeof(KeptComponents), nameof(Resolve));
            int replaced = 0;
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(getType))
                {
                    instruction.operand = resolve;
                    replaced++;
                }
                yield return instruction;
            }
            transpiled = replaced == 1;
            if (!transpiled)
            {
                Log.Warn("SaveLoadRoot.LoadInternal: expected one Type.GetType call, found " + replaced
                    + "; data of a part that is off may be dropped on load");
            }
        }
    }
}
