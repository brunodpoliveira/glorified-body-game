using System.Linq;
using GlorifiedBody.Cameras;
using GlorifiedBody.Editor.Act1;
using GlorifiedBody.Rooms;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The forecourt R1b of the GALLOP station on the saved Act1 scene (Bruno, 2026-12-07; DEMO_PLAN §5.3, rounds 209 to 213, 269, 596):
    /// the room south of the shop R1, its doorway in the glass shop front, the canopy with its fascia, two pumps P73a, the ice freezer,
    /// the GALLOP signs, the cameras that see the shop, and a NavMesh path from the shop out to the forecourt and back through the shop to the R2 shutter.
    /// </summary>
    public class ForecourtSceneTests
    {
        [Test]
        public void TheForecourt_StandsSouthOfTheShop_WithItsPumpsSignsAndWay()
        {
            EditorSceneManager.OpenScene(Act1World.ScenePath, OpenSceneMode.Single);
            Physics.SyncTransforms();
            Room[] rooms = Object.FindObjectsByType<Room>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Room fc = rooms.SingleOrDefault(r => r.id == Act1Forecourt.Id), r1 = rooms.Single(r => r.id == "R1");
            Assert.IsNotNull(fc, "one R1b (the patch is safe to run again)");
            Assert.AreEqual(r1.rect.y, fc.rect.w, 0.01f, "the forecourt meets the south wall of the shop");
            Assert.IsTrue(fc.exits.Any(e => e.to == "R1") && r1.exits.Any(e => e.to == Act1Forecourt.Id), "a doorway both ways");
            Assert.IsTrue(fc.IsNeighbour("R1") && r1.IsNeighbour(Act1Forecourt.Id), "neighbours both ways");

            Transform props = fc.transform.Find("[Props]");
            Assert.AreEqual(2, props.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Fuel_Pump_")), "two pumps P73a");
            Assert.IsNotNull(props.Find("Ice_Freezer"), "the ice freezer is on the forecourt (round 596)");
            Assert.IsFalse(r1.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Ice_Freezer"), "not in the shop");

            // The land round the station (Bruno, 2026-12-07: "it cuts out too early"): the snow ground, the road both ways, the pines and the
            // night well past the frames, all with no collider. The back of R2 in the look of the shop, with its shutter and door.
            Transform land = props.Find("Exterior");
            Assert.IsNotNull(land, "the exterior");
            Bounds ground = land.Find("Snow_Ground").GetComponent<Renderer>().bounds;
            Assert.Greater(ground.size.x, 100f, "the snow ground runs far east and west");
            Assert.Greater(fc.transform.position.z + fc.rect.y - ground.min.z, 25f, "and far south, past the road and the trees");
            Assert.Greater(land.Cast<Transform>().Count(t => t.name.StartsWith("Pine_")), 40, "the pines");
            Assert.AreEqual(4, land.Cast<Transform>().Count(t => t.name.StartsWith("Lamp_Pole_")), "the street lamps");
            Assert.IsEmpty(land.GetComponentsInChildren<Collider>(true), "no collider out there: she stays on the forecourt");
            // The lifelike land (Bruno, 2026-12-07: "the background and the trees and new snow texture ... and add some cars"): the snow has its
            // picture, the pines are cards of the spruce pictures, the backdrop picture stands on four sides, three stock cars are parked.
            Assert.IsNotNull(land.Find("Snow_Ground").GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap"), "the snow picture on the ground");
            Assert.IsTrue(land.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Card_")).All(r => r.sharedMaterial.GetTexture("_BaseMap") != null), "the pine cards");
            foreach (string side in new[] { "S", "N", "W", "E" })
                Assert.IsNotNull(land.Find("Backdrop_" + side)?.GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap"), "the backdrop " + side);
            // The grounds meet in soft edges (Bruno, 2026-12-07: "the transition ... too jarring"): ragged snow strips on the asphalt, slush over the joints.
            Assert.GreaterOrEqual(land.Cast<Transform>().Count(t => t.name.StartsWith("Snow_Edge_")), 6, "the snow edges on the road and the drives");
            Assert.AreEqual(3, fc.transform.Find("[Room]/[Surfaces]").Cast<Transform>().Count(t => t.name.StartsWith("Slush_")), "the slush over the joints");
            // The homage to Paris, Texas: the dusk picture, green tubes under the canopy, the colour back in a local grade.
            StringAssert.Contains("dusk", land.Find("Backdrop_N").GetComponent<Renderer>().sharedMaterial.GetTexture("_BaseMap").name);
            Assert.IsNotNull(fc.transform.Find("Grade_Dusk")?.GetComponent<UnityEngine.Rendering.Volume>()?.sharedProfile, "the dusk grade");
            // The shop in the same tube light (Bruno, 2026-12-07: "make the shop interior the same blue light").
            foreach (Light l in r1.GetComponentsInChildren<Light>(true).Where(l => l.type != LightType.Directional))
                Assert.Greater(l.color.g - l.color.r, 0.2f, "the shop lamp " + l.name + " has the green-blue of the tubes");
            Assert.IsNotNull(r1.transform.Find("Grade_Dusk_Shop")?.GetComponent<UnityEngine.Rendering.Volume>()?.sharedProfile, "the dusk grade in the shop");
            Transform cars = props.Find("Cars");
            Assert.AreEqual(3, cars?.childCount ?? 0, "three parked cars");
            Assert.IsEmpty(cars.GetComponentsInChildren<Collider>(true), "the cars stand off the forecourt, no collider");
            Transform back = props.Find("Garage_Back");
            Assert.IsNotNull(back?.Find("Shutter"), "the back of R2: the shutter over the east drive");
            Assert.IsNotNull(back.Find("Door_Leaf"), "and the staff door");
            Assert.AreEqual(2, r1.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Drinks_Fridge_Model")), "the shop keeps its two drinks fridges");

            // The GALLOP surfaces: the fascia and the stripe band of the canopy, the stripe band and the lit sign of the shop, the pole sign.
            string[] mats = fc.GetComponentsInChildren<Renderer>(true).Concat(r1.GetComponentsInChildren<Renderer>(true))
                .Where(x => x.enabled).SelectMany(x => x.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct().ToArray();
            foreach (string m in new[] { "M_Shared_gallop_shop_sign", "M_Shared_gallop_pole_sign", "M_R1b_gallop_fascia_backlit", "M_R1b_gallop_stripe_backlit" })
                CollectionAssert.Contains(mats, m, m);
            Assert.IsFalse(fc.GetComponentsInChildren<Renderer>(true).Any(x => x.sharedMaterials.Any(m => m != null && m.name.Contains("pump_decal"))), "no pump decal (round 269: paint only)");

            // The cameras that see the shop, each with its zone.
            FixedCamera[] cams = fc.GetComponentsInChildren<FixedCamera>(true);
            Assert.AreEqual(5, cams.Length, "the four cameras toward the shop (round 625) and the fifth by the east column (round 627): the passes add none");
            Assert.IsTrue(cams.All(c => Mathf.Abs(Mathf.DeltaAngle(30f, c.transform.eulerAngles.x)) < 0.5f), "all five 30 degrees down (rounds 625, 627)");
            Assert.IsTrue(cams.All(c => Mathf.Abs(Mathf.DeltaAngle(0f, c.transform.eulerAngles.y)) <= 70f), "they look north, to the shop");
            Assert.IsTrue(cams.All(c => c.sees.Contains("R1") && c.sees.Contains(Act1Forecourt.Id)), "they draw the shop and the forecourt");
            CameraZone[] zones = fc.GetComponentsInChildren<CameraZone>(true);
            Assert.IsTrue(cams.All(c => zones.Any(z => z.fixedCamera == c)), "each camera has a zone");
            Assert.IsTrue(zones.All(z => z.fixedCamera != null && z.fixedCamera.GetComponentInParent<Room>(true) == fc), "each zone of the forecourt has a forecourt camera");
            Assert.IsTrue(r1.GetComponentsInChildren<FixedCamera>(true).Where(c => c.sees != null && c.sees.Length > 0).All(c => c.sees.Contains(Act1Forecourt.Id)), "the shop cameras see the forecourt through the glass");

            // The way: the shop to the forecourt, and the forecourt through the shop to the R2 shutter (the old way). The shutter
            // (DemoCoda.Shutter) carves the R2 to R3 door until the story opens it.
            foreach ((string what, Room ra, Vector3 a, Room rb, Vector3 b) in new[]
            {
                ("the shop to the forecourt", r1, new Vector3(64f, 0f, 21.6f), fc, new Vector3(64f, 0f, 12f)),
                ("the forecourt to the R2 shutter", fc, new Vector3(64f, 0f, 12f), rooms.Single(r => r.id == "R2"), new Vector3(74.8f, 0f, 20f)),
            })
            {
                Assert.IsTrue(NavMesh.SamplePosition(ra.transform.position + a, out NavMeshHit ha, 1f, NavMesh.AllAreas), what + ": the start on the mesh");
                Assert.IsTrue(NavMesh.SamplePosition(rb.transform.position + b, out NavMeshHit hb, 1f, NavMesh.AllAreas), what + ": the end on the mesh");
                var path = new NavMeshPath();
                Assert.IsTrue(NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete, what);
            }
            Assert.IsFalse(NavMesh.SamplePosition(fc.transform.position + new Vector3(64f, 0f, 10.6f), out _, 0.4f, NavMesh.AllAreas), "no floor past the open south edge");
        }
    }
}
