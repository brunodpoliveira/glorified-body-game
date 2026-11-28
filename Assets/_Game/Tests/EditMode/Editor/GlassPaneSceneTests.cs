using System;
using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Destruction;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The guard of the window helper (round 492: "the glass is built on those"; Bruno's sweep: "ensure that all glass stuff is under
    /// this glasspane class"), on the saved act 1 scenes: every renderer with a glass material that draws is a GlassPane, is under
    /// one, or is a pane's look (a pod window), unless it is on the allow list. Batch: tools/unity.sh test editmode GlassPaneSceneTests
    /// </summary>
    public class GlassPaneSceneTests
    {
        /// <summary>
        /// The allow list: glass that is not a pane. Debris and shards (they show only after a break); the drinking glasses on the
        /// dining tables; the light panels; the W4 mirror; the CRT screens; and the stock props with a glass part (cars and vans
        /// outside, the chandelier, a clock, a camera, the tape recorders, the toll booth). A prop of Breakable.Kind.Glass (a cabinet,
        /// a monitor) keeps its own break, and its glass cracks with the T73 A decal at a hit (GlassPane.CrackProp).
        /// </summary>
        public static readonly string[] NotAPane = { "Piece_", "Shard_", "_Dining_Table_", "Panel", "Mirror", "CrtFace_", "SM_Shared_" };

        private static bool IsGlass(Renderer r) => r.sharedMaterials.Any(m => m != null && m.name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0);

        [TestCase(Act1World.ScenePath)]
        [TestCase(Act1World.WardScenePath)]
        public void EveryPaneOfGlass_InTheBuiltLevel_IsOnTheHelper(string scene)
        {
            EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
            GlassPane[] panes = UnityEngine.Object.FindObjectsByType<GlassPane>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var covered = new HashSet<Renderer>(panes.Select(p => p.Look).Where(l => l != null));
            var missing = new List<string>();
            int onHelper = 0, allowed = 0;
            foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                // A renderer the builder turned off (the greybox glass under the art) does not draw: it is not glass in the game.
                if (r is ParticleSystemRenderer || !r.enabled || !IsGlass(r) || r.name.StartsWith("Crack_")) continue;
                if (covered.Contains(r) || r.GetComponentInParent<GlassPane>(true) != null) { onHelper++; continue; }
                if (NotAPane.Any(k => r.name.Contains(k))) { allowed++; continue; }
                Room room = r.GetComponentInParent<Room>(true);
                missing.Add((room != null ? room.id + "/" : "") + r.name);
            }
            string kinds = string.Join(", ", panes.GroupBy(p => p.PaneKind).Select(g => g.Key + " " + g.Count()));
            Debug.Log($"[GlassPaneSceneTests] {scene}: {panes.Length} panes ({kinds}), {onHelper} glass renderers on the helper, {allowed} on the allow list, {missing.Count} without the helper ({string.Join(", ", missing)})");
            Assert.IsEmpty(missing, "every pane of glass is built on the helper (round 492)");
            Assert.Greater(panes.Length, 0, "the level has panes");
        }
    }
}
