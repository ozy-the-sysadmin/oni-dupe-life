using System;
using System.Collections.Generic;
using UnityEngine;

namespace DupeLife.Events
{
    /// <summary>
    /// A kind of party cake: what each of its three tiers is made of. Every kind is costed close to Klei's own cake (10
    /// Mush Bars a tier, 24 000 kcal in all) and does the same job: any cake makes a party. The only difference is
    /// small and track-only: a guest whose favourite meal is the cake's ingredient (or a dish of it) also gets their
    /// liked-food day event.
    /// </summary>
    public sealed class CakeVariant
    {
        public string Id;
        public Func<string> Name;
        public Tag Ingredient;
        public int PerTier;
        /// <summary>Stand-in look until the art comes (M12): Klei's cake, tinted.</summary>
        public Color Tint;
        /// <summary>Foods whose lovers are pleased by this cake (raw and cooked ids).</summary>
        public string[] Favourites;

        public int Units => PerTier * PartyCakeConfig.Tiers;

        /// <summary>The ingredient exists in this game (DLC ingredients are absent without their DLC).</summary>
        public bool Exists => Assets.GetPrefab(Ingredient) != null;

        public float MassPerUnit
        {
            get
            {
                GameObject prefab = Assets.GetPrefab(Ingredient);
                PrimaryElement pe = prefab != null ? prefab.GetComponent<PrimaryElement>() : null;
                return pe != null && pe.MassPerUnit > 0f ? pe.MassPerUnit : 1f;
            }
        }

        public string IngredientName
        {
            get
            {
                GameObject prefab = Assets.GetPrefab(Ingredient);
                return prefab != null ? STRINGS.UI.StripLinkFormatting(prefab.GetProperName()) : Ingredient.Name;
            }
        }

        /// <summary>Units of the ingredient on a world.</summary>
        public float Stored(int world)
        {
            WorldContainer w = ClusterManager.Instance != null ? ClusterManager.Instance.GetWorld(world) : null;
            return w != null && w.worldInventory != null ? w.worldInventory.GetAmount(Ingredient, true) / MassPerUnit : 0f;
        }
    }

    internal static class CakeVariants
    {
        public const string MushId = "Mush";

        /// <summary>In the order "any available" tries them. Base-game ingredients first; Bog Jelly needs Spaced Out.</summary>
        public static readonly CakeVariant[] All =
        {
            new CakeVariant { Id = MushId, Name = () => Text.CakeMush, Ingredient = new Tag("MushBar"), PerTier = 10, Tint = Color.white,
                Favourites = new[] { "MushBar", "FriedMushBar" } },
            new CakeVariant { Id = "Berry", Name = () => Text.CakeBerry, Ingredient = new Tag("PrickleFruit"), PerTier = 5, Tint = new Color(1f, 0.78f, 0.86f),
                Favourites = new[] { "PrickleFruit", "GrilledPrickleFruit" } },
            new CakeVariant { Id = "Mushroom", Name = () => Text.CakeMushroom, Ingredient = new Tag("Mushroom"), PerTier = 3, Tint = new Color(0.86f, 0.76f, 0.66f),
                Favourites = new[] { "Mushroom", "FriedMushroom" } },
            new CakeVariant { Id = "Frost", Name = () => Text.CakeFrost, Ingredient = new Tag("ColdWheatSeed"), PerTier = 20, Tint = new Color(0.8f, 0.9f, 1f),
                Favourites = new[] { "ColdWheatBread" } },
            new CakeVariant { Id = "Jelly", Name = () => Text.CakeJelly, Ingredient = new Tag("SwampFruit"), PerTier = 4, Tint = new Color(0.8f, 1f, 0.76f),
                Favourites = new[] { "SwampFruit", "SwampDelights" } },
        };

        public static CakeVariant Find(string id)
        {
            foreach (CakeVariant v in All)
            {
                if (v.Id == id)
                {
                    return v;
                }
            }
            return null;
        }

        /// <summary>The kinds whose ingredient exists in this game.</summary>
        public static List<CakeVariant> Available()
        {
            List<CakeVariant> list = new List<CakeVariant>();
            foreach (CakeVariant v in All)
            {
                if (v.Exists)
                {
                    list.Add(v);
                }
            }
            return list;
        }

        /// <summary>
        /// The kind to bake: the chosen one, or for "any available" the first whose ingredient is stored in full on the
        /// world, else the one with the largest share of it stored.
        /// </summary>
        public static CakeVariant Pick(string chosen, int world)
        {
            CakeVariant v = Find(chosen);
            if (v != null && v.Exists)
            {
                return v;
            }
            CakeVariant best = Find(MushId);
            float bestShare = -1f;
            foreach (CakeVariant c in All)
            {
                if (!c.Exists)
                {
                    continue;
                }
                float share = c.Stored(world) / c.Units;
                if (share >= 1f)
                {
                    return c;
                }
                if (share > bestShare)
                {
                    bestShare = share;
                    best = c;
                }
            }
            return best;
        }
    }
}
