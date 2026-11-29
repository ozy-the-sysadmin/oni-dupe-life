// Shared lab helpers for Dupe Life's tests (oniprobe.json "testKit"): a carved lab must hold nothing but what the test
// builds. The labs' free-space checks (Grid.Objects before carving) miss world-gen objects at some sites (Gravitas
// facility walls, doors, a warp receiver, lab lights, wild plants), which then sit inside the lab after carving and
// change what the test measures; a test checks the carved lab with these and moves on to the next site.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OniTests
{
    public static partial class TestLab
    {
        /// <summary>Names of the objects in the rectangle (walls included) that the test did not put there; wild plants and backwalls excepted.</summary>
        public static List<string> ForeignObjects(int x0, int y0, int w, int h)
        {
            HashSet<GameObject> found = new HashSet<GameObject>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int cell = Grid.XYToCell(x0 + x, y0 + y);
                    if (!Grid.IsValidCell(cell)) continue;
                    for (int l = 0; l < (int)ObjectLayer.NumLayers; l++)
                    {
                        if (l == (int)ObjectLayer.Pickupables) continue;
                        GameObject b = Grid.Objects[cell, l];
                        if (b != null && !b.HasTag(GameTags.Plant) && !b.name.StartsWith("ExteriorWall") && b.GetComponent<MinionIdentity>() == null)
                            found.Add(b);
                    }
                }
            return found.Select(b => b.name).Distinct().ToList();
        }

        /// <summary>Destroys the wild plants inside the rectangle's interior (one cell in from each side); returns how many.</summary>
        public static int ClearWildPlants(int x0, int y0, int w, int h)
        {
            HashSet<GameObject> found = new HashSet<GameObject>();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int cell = Grid.XYToCell(x0 + x, y0 + y);
                    GameObject b = Grid.IsValidCell(cell) ? Grid.Objects[cell, (int)ObjectLayer.Building] : null;
                    if (b != null && b.HasTag(GameTags.Plant)) found.Add(b);
                }
            foreach (GameObject b in found) Util.KDestroyGameObject(b);
            return found.Count;
        }
    }
}
