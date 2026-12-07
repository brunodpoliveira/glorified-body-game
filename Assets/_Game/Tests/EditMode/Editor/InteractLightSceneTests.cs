using System.Collections.Generic;
using System.Linq;
using GlorifiedBody.Combat;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Interaction;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// Round 618 on the saved scenes (Act1 and the ward slice): every shown part of a switch, a lever, the halon abort button and a UPS
    /// unit is unlit, and no shown part of a physics prop (a free rigidbody, a crate she can ride, a telekinesis prop) is unlit. A lamp,
    /// a screen, an LED, a flame or a see-through pane may stay unlit on a physics prop: it is a light, not the prop's surface.
    /// </summary>
    public class InteractLightSceneTests
    {
        private const string Unlit = "Universal Render Pipeline/Unlit";
        private static readonly string[] Lights = { "glow", "lamp", "screen", "led", "flame", "glass", "pane" };

        [TestCase(Act1World.ScenePath)]
        [TestCase(Act1World.WardScenePath)]
        public void Switches_AreUnlit_PhysicsProps_AreLit(string path)
        {
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var fails = new List<string>();
            int switches = 0, props = 0;
            foreach (System.Type kind in Act1InteractLight.SwitchKinds)
                foreach (Component s in Object.FindObjectsByType(kind, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>())
                {
                    switches++;
                    foreach (Renderer r in Shown(s))
                        foreach (Material m in r.sharedMaterials)
                            if (Surface(m) && m.shader.name != Unlit) fails.Add($"switch {kind.Name} {s.name}/{r.name}: {m.name} is lit ({m.shader.name})");
                }

            var bodies = new HashSet<GameObject>();
            foreach (Rigidbody b in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!b.isKinematic) bodies.Add(b.gameObject);
            foreach (Rideable b in Object.FindObjectsByType<Rideable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) bodies.Add(b.gameObject);
            foreach (LockOnTargetable t in Object.FindObjectsByType<LockOnTargetable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.IsProp) bodies.Add(t.gameObject);
            foreach (GameObject body in bodies)
            {
                if (body.GetComponentsInParent<Interactable>(true).Any(i => !(i is Rideable))) continue; // a pickup or a switch: unlit by rule
                props++;
                foreach (Renderer r in Shown(body.transform))
                    foreach (Material m in r.sharedMaterials)
                        if (Surface(m) && m.shader.name == Unlit && !IsLight(m)) fails.Add($"physics prop {body.name}/{r.name}: {m.name} is unlit");
            }
            Debug.Log($"[InteractLightSceneTests] {path}: {switches} switches, {props} physics props, {fails.Count} faults");
            Assert.Greater(switches, 10);
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        private static IEnumerable<Renderer> Shown(Component root) =>
            root.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !(r is TMPro.TMP_SubMesh) && r.GetComponent<TMPro.TMP_Text>() == null);

        private static bool Surface(Material m) =>
            m != null && m.shader != null && !m.shader.name.StartsWith("TextMeshPro") && !m.name.ToLowerInvariant().Contains("screen");

        private static bool IsLight(Material m)
        {
            string n = m.name.ToLowerInvariant();
            return Lights.Any(n.Contains) || (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f);
        }
    }
}
