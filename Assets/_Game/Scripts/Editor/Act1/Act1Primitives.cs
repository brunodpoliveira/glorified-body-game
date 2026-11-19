#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.Rendering;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The plain props of the slice that have no fitting stock model (round 286, Bruno: "you gotta size them realistically"):
    /// each one is built from boxes and cylinders at its true, real-world size, in the T52 textures. The size comes from the
    /// greybox box only where the box is already a real size for the thing (a 0.8 m sideboard), else from the real size of the
    /// thing (a desk top at 0.75 m). Every piece is visual only (no collider): the greybox box keeps the game part and takes the
    /// size of the built thing (Act1Art.Fit). Foot at y = 0 of the given foot point, the front (+z) turned by yaw.
    /// </summary>
    public static class Act1Primitives
    {
        private static Material Wood => Act1Art.Surface("wood_veneer");
        private static Material White => Act1Art.Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");
        private static Material Grey => Act1Art.Surface("painted_steel", "Shared", new Color(0.55f, 0.57f, 0.6f), null, "grey");
        private static Material Dark => Act1Art.Surface("painted_steel", "Shared", new Color(0.18f, 0.18f, 0.2f), null, "dark");
        private static Material Chrome => Act1Art.Surface("chrome");
        private static Material Laminate => Act1Art.Surface("painted_steel", "Shared", new Color(0.86f, 0.85f, 0.8f), null, "laminate");
        private static Material Ceramic => Act1Art.LitColour("ceramic_white", new Color(0.92f, 0.93f, 0.94f), 0.85f);
        private static Material Seam => Act1Art.LitColour("seam_black", new Color(0.03f, 0.03f, 0.035f), 0.3f);
        private static Material Vinyl => Act1Art.LitColour("dummy_vinyl_red", new Color(0.5f, 0.1f, 0.08f), 0.45f);
        private static Material VinylBlack => Act1Art.LitColour("dummy_vinyl_black", new Color(0.06f, 0.06f, 0.065f), 0.4f);
        private static Material Plastic(Color c, string name) => Act1Art.LitColour("plastic_" + name, c, 0.35f);

        /// <summary>The root of a built prop: at the foot point, turned by yaw (degrees), its pieces in local metres.</summary>
        private static GameObject Root(Transform parent, string name, Vector3 foot, float yaw)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            root.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, parent.lossyScale.x), 1f / Mathf.Max(0.0001f, parent.lossyScale.y), 1f / Mathf.Max(0.0001f, parent.lossyScale.z));
            return root;
        }

        /// <summary>A box piece: its centre and size in the root's metres.</summary>
        private static GameObject B(GameObject root, string name, Vector3 centre, Vector3 size, Material m, bool shadows = true)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = centre;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = size;
            Renderer r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }

        /// <summary>An upright cylinder piece: its foot centre, diameter and height in the root's metres.</summary>
        private static GameObject C(GameObject root, string name, Vector3 foot, float diameter, float height, Material m, PrimitiveType type = PrimitiveType.Cylinder)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = foot + Vector3.up * height * 0.5f;
            g.transform.localRotation = Quaternion.identity;
            g.transform.localScale = type == PrimitiveType.Cylinder ? new Vector3(diameter, height * 0.5f, diameter)
                : type == PrimitiveType.Capsule ? new Vector3(diameter, height * 0.5f, diameter) : new Vector3(diameter, height, diameter);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        /// <summary>
        /// An office desk (real: the top at 0.75 m, 1.2 to 1.8 m wide, 0.6 to 0.8 m deep): a top, a pedestal of three drawers on
        /// the right, a side panel on the left, a modesty panel at the back. Wood (H9, the executive office) or white steel.
        /// </summary>
        public static GameObject Desk(Transform parent, string name, Vector3 foot, float yaw, float width, float depth, bool wood)
        {
            GameObject r = Root(parent, name, foot, yaw);
            Material top = wood ? Wood : Laminate, body = wood ? Wood : White;
            const float h = 0.75f, t = 0.035f;
            B(r, "Top", new Vector3(0f, h - t * 0.5f, 0f), new Vector3(width, t, depth), top);
            float ped = Mathf.Min(0.42f, width * 0.3f);
            B(r, "Pedestal", new Vector3(width * 0.5f - ped * 0.5f - 0.01f, (h - t) * 0.5f, 0f), new Vector3(ped, h - t, depth - 0.04f), body);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.06f + (h - t - 0.08f) * (i + 0.5f) / 3f;
                B(r, $"Drawer_Seam_{i}", new Vector3(width * 0.5f - ped * 0.5f - 0.01f, 0.04f + (h - t - 0.06f) * (i + 1) / 3f, depth * 0.5f - 0.015f), new Vector3(ped - 0.02f, 0.006f, 0.006f), Seam, false);
                B(r, $"Drawer_Pull_{i}", new Vector3(width * 0.5f - ped * 0.5f - 0.01f, y + 0.05f, depth * 0.5f - 0.01f), new Vector3(0.12f, 0.015f, 0.02f), Chrome, false);
            }
            B(r, "Side", new Vector3(-width * 0.5f + 0.015f, (h - t) * 0.5f, 0f), new Vector3(0.03f, h - t, depth - 0.04f), body);
            B(r, "Modesty", new Vector3(0f, h * 0.55f, -depth * 0.5f + 0.04f), new Vector3(width - 0.06f, h * 0.45f, 0.02f), body);
            return r;
        }

        /// <summary>A table: a top on four legs (a break room table 0.75 m, a child's low table 0.5 m).</summary>
        public static GameObject Table(Transform parent, string name, Vector3 foot, float yaw, float width, float depth, float height, Material top, Material legs)
        {
            GameObject r = Root(parent, name, foot, yaw);
            const float t = 0.03f, leg = 0.045f;
            B(r, "Top", new Vector3(0f, height - t * 0.5f, 0f), new Vector3(width, t, depth), top);
            B(r, "Apron", new Vector3(0f, height - t - 0.04f, 0f), new Vector3(width - 0.12f, 0.07f, depth - 0.12f), legs);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    B(r, $"Leg_{(sx > 0 ? "E" : "W")}{(sz > 0 ? "N" : "S")}", new Vector3(sx * (width * 0.5f - 0.06f), (height - t) * 0.5f, sz * (depth * 0.5f - 0.06f)), new Vector3(leg, height - t, leg), legs);
            return r;
        }

        public static GameObject BreakTable(Transform parent, string name, Vector3 foot, float yaw, float width, float depth) =>
            Table(parent, name, foot, yaw, width, depth, 0.75f, Laminate, Chrome);

        public static GameObject LowTable(Transform parent, string name, Vector3 foot, float yaw, float width, float depth, float height) =>
            Table(parent, name, foot, yaw, width, depth, height, Plastic(new Color(0.93f, 0.74f, 0.2f), "yellow"), Wood);

        /// <summary>A low cabinet or sideboard (its real size is the box: a 0.8 x 0.75 x 0.4 m cabinet): a body on a plinth, a top, two doors.</summary>
        public static GameObject Cabinet(Transform parent, string name, Vector3 foot, float yaw, float width, float height, float depth, bool wood, bool white = false)
        {
            GameObject r = Root(parent, name, foot, yaw);
            Material body = wood ? Wood : white ? White : Grey, top = wood ? Wood : white ? Laminate : Dark;
            B(r, "Plinth", new Vector3(0f, 0.04f, -0.02f), new Vector3(width - 0.04f, 0.08f, depth - 0.06f), Seam);
            B(r, "Body", new Vector3(0f, 0.08f + (height - 0.11f) * 0.5f, 0f), new Vector3(width, height - 0.11f, depth), body);
            B(r, "Top", new Vector3(0f, height - 0.015f, 0.005f), new Vector3(width + 0.02f, 0.03f, depth + 0.02f), top);
            int doors = width > 0.55f ? 2 : 1;
            for (int i = 1; i < doors; i++) B(r, $"Door_Seam_{i}", new Vector3(-width * 0.5f + width * i / doors, 0.08f + (height - 0.11f) * 0.5f, depth * 0.5f + 0.002f), new Vector3(0.006f, height - 0.15f, 0.004f), Seam, false);
            for (int i = 0; i < doors; i++)
            {
                float x = -width * 0.5f + width * (i + 0.5f) / doors + (doors == 2 ? (i == 0 ? 0.1f : -0.1f) * width / 0.8f : 0f);
                B(r, $"Handle_{i}", new Vector3(x, height - 0.14f, depth * 0.5f + 0.012f), new Vector3(0.015f, 0.1f, 0.02f), Chrome, false);
            }
            return r;
        }

        /// <summary>A kitchen counter run (real: the worktop at 0.9 m, 0.6 m deep): base cabinets with a door every 0.6 m, a worktop, an upstand.</summary>
        public static GameObject Counter(Transform parent, string name, Vector3 foot, float yaw, float width, float depth)
        {
            GameObject r = Root(parent, name, foot, yaw);
            const float h = 0.9f;
            B(r, "Plinth", new Vector3(0f, 0.05f, -0.03f), new Vector3(width, 0.1f, depth - 0.08f), Seam);
            B(r, "Cabinets", new Vector3(0f, 0.1f + (h - 0.14f) * 0.5f, -0.01f), new Vector3(width, h - 0.14f, depth - 0.04f), White);
            B(r, "Worktop", new Vector3(0f, h - 0.02f, 0f), new Vector3(width + 0.02f, 0.04f, depth), Act1Art.Surface("painted_steel", "Shared", new Color(0.3f, 0.3f, 0.33f), null, "worktop"));
            B(r, "Upstand", new Vector3(0f, h + 0.05f, -depth * 0.5f + 0.01f), new Vector3(width, 0.1f, 0.02f), White);
            int doors = Mathf.Max(1, Mathf.RoundToInt(width / 0.6f));
            for (int i = 0; i < doors; i++)
            {
                float x = -width * 0.5f + width * (i + 0.5f) / doors;
                if (i > 0) B(r, $"Door_Seam_{i}", new Vector3(-width * 0.5f + width * i / doors, 0.1f + (h - 0.14f) * 0.5f, depth * 0.5f - 0.028f), new Vector3(0.006f, h - 0.18f, 0.004f), Seam, false);
                B(r, $"Handle_{i}", new Vector3(x + width / doors * 0.35f, h - 0.13f, depth * 0.5f - 0.02f), new Vector3(0.02f, 0.12f, 0.02f), Chrome, false);
            }
            return r;
        }

        /// <summary>
        /// The control console of the gallery (real: a desk-height console, 0.75 m, with a sloped instrument panel to 1.05 m):
        /// a base, a sloped panel with a row of small screens. The length is the box's (a long console under the window).
        /// </summary>
        public static GameObject Console(Transform parent, string name, Vector3 foot, float yaw, float width, float depth, Material screen)
        {
            GameObject r = Root(parent, name, foot, yaw);
            B(r, "Base", new Vector3(0f, 0.375f, 0f), new Vector3(width, 0.75f, depth), Dark);
            B(r, "Desk", new Vector3(0f, 0.765f, 0.04f), new Vector3(width + 0.02f, 0.03f, depth + 0.08f), Grey);
            GameObject panel = B(r, "Panel", new Vector3(0f, 0.92f, -depth * 0.5f + 0.12f), new Vector3(width, 0.3f, 0.06f), Dark);
            panel.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            int screens = Mathf.Max(1, Mathf.FloorToInt(width / 0.7f));
            for (int i = 0; i < screens; i++)
            {
                GameObject s = B(r, $"Screen_{i}", new Vector3(-width * 0.5f + width * (i + 0.5f) / screens, 0.93f, -depth * 0.5f + 0.155f), new Vector3(0.36f, 0.2f, 0.01f), screen, false);
                s.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            }
            return r;
        }

        /// <summary>A control pedestal (the EXTEND console of the landing; its real size is the box): a cabinet with a sloped top and a lit panel.</summary>
        public static GameObject Pedestal(Transform parent, string name, Vector3 foot, float yaw, float width, float height, float depth, Material screen)
        {
            GameObject r = Root(parent, name, foot, yaw);
            B(r, "Body", new Vector3(0f, (height - 0.1f) * 0.5f, 0f), new Vector3(width, height - 0.1f, depth), Grey);
            GameObject top = B(r, "Top", new Vector3(0f, height - 0.06f, 0f), new Vector3(width + 0.02f, 0.06f, depth + 0.02f), Dark);
            top.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            GameObject s = B(r, "Screen", new Vector3(0f, height - 0.02f, 0f), new Vector3(width * 0.7f, 0.005f, depth * 0.5f), screen, false);
            s.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            B(r, "Seam", new Vector3(0f, (height - 0.1f) * 0.5f, depth * 0.5f + 0.002f), new Vector3(width - 0.06f, 0.006f, 0.004f), Seam, false);
            return r;
        }

        /// <summary>A locker room bench (real: the seat at 0.45 m, 0.35 m deep): three wood slats on two steel frames.</summary>
        public static GameObject Bench(Transform parent, string name, Vector3 foot, float yaw, float width, float depth)
        {
            GameObject r = Root(parent, name, foot, yaw);
            const float h = 0.45f;
            for (int i = 0; i < 3; i++) B(r, $"Slat_{i}", new Vector3(0f, h - 0.015f, -depth * 0.5f + depth * (i + 0.5f) / 3f), new Vector3(width, 0.03f, depth / 3f - 0.015f), Wood);
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * (width * 0.5f - 0.15f);
                B(r, $"Frame_Top_{sx}", new Vector3(x, h - 0.05f, 0f), new Vector3(0.04f, 0.04f, depth - 0.02f), Chrome);
                B(r, $"Frame_Leg_A_{sx}", new Vector3(x, (h - 0.05f) * 0.5f, depth * 0.5f - 0.04f), new Vector3(0.04f, h - 0.05f, 0.04f), Chrome);
                B(r, $"Frame_Leg_B_{sx}", new Vector3(x, (h - 0.05f) * 0.5f, -depth * 0.5f + 0.04f), new Vector3(0.04f, h - 0.05f, 0.04f), Chrome);
            }
            return r;
        }

        /// <summary>A child's chair (real, a chair for a child of 4 to 7: the seat at 0.31 m, the back to 0.6 m): moulded plastic on steel legs.</summary>
        public static GameObject ChildChair(Transform parent, string name, Vector3 foot, float yaw, Color colour)
        {
            GameObject r = Root(parent, name, foot, yaw);
            Material shell = Plastic(colour, ColorUtility.ToHtmlStringRGB(colour).ToLowerInvariant());
            const float seat = 0.31f, w = 0.34f, d = 0.32f;
            B(r, "Seat", new Vector3(0f, seat - 0.015f, 0f), new Vector3(w, 0.03f, d), shell);
            GameObject back = B(r, "Back", new Vector3(0f, seat + 0.16f, -d * 0.5f + 0.01f), new Vector3(w, 0.2f, 0.025f), shell);
            back.transform.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    B(r, $"Leg_{sx}_{sz}", new Vector3(sx * (w * 0.5f - 0.03f), (seat - 0.03f) * 0.5f, sz * (d * 0.5f - 0.03f)), new Vector3(0.022f, seat - 0.03f, 0.022f), Chrome);
            foreach (float sx in new[] { -1f, 1f }) B(r, $"Back_Post_{sx}", new Vector3(sx * (w * 0.5f - 0.03f), seat + 0.08f, -d * 0.5f + 0.01f), new Vector3(0.02f, 0.16f, 0.02f), Chrome);
            return r;
        }

        /// <summary>A wall wash basin (real: the rim at 0.85 m, 0.55 x 0.45 m): a ceramic basin on a pedestal, the bowl, a chrome tap.</summary>
        public static GameObject Basin(Transform parent, string name, Vector3 foot, float yaw, bool tap = true)
        {
            GameObject r = Root(parent, name, foot, yaw);
            const float rim = 0.85f, w = 0.55f, d = 0.45f;
            C(r, "Pedestal", new Vector3(0f, 0f, -0.08f), 0.2f, rim - 0.15f, Ceramic);
            B(r, "Basin", new Vector3(0f, rim - 0.08f, 0f), new Vector3(w, 0.16f, d), Ceramic);
            B(r, "Bowl", new Vector3(0f, rim - 0.003f, 0.02f), new Vector3(w - 0.1f, 0.006f, d - 0.14f), Act1Art.LitColour("ceramic_shade", new Color(0.62f, 0.64f, 0.66f), 0.9f), false);
            if (!tap) return r; // the greybox faucet of the room stays (DemoV2.Faucet)
            C(r, "Tap", new Vector3(0f, rim, -d * 0.5f + 0.06f), 0.035f, 0.16f, Chrome);
            B(r, "Spout", new Vector3(0f, rim + 0.15f, -d * 0.5f + 0.12f), new Vector3(0.03f, 0.025f, 0.13f), Chrome, false);
            return r;
        }

        /// <summary>A steel cot frame (real: a cot's mattress top at 0.45 m): two side rails and four legs; the mattress (stock, scale 1) lies on it.</summary>
        public static GameObject CotFrame(Transform parent, string name, Vector3 foot, float yaw, float width, float length, float deck)
        {
            GameObject r = Root(parent, name, foot, yaw);
            foreach (float sx in new[] { -1f, 1f })
            {
                B(r, $"Rail_{sx}", new Vector3(sx * (width * 0.5f - 0.02f), deck - 0.03f, 0f), new Vector3(0.04f, 0.06f, length), Grey);
                foreach (float sz in new[] { -1f, 1f }) B(r, $"Leg_{sx}_{sz}", new Vector3(sx * (width * 0.5f - 0.02f), (deck - 0.06f) * 0.5f, sz * (length * 0.5f - 0.04f)), new Vector3(0.04f, deck - 0.06f, 0.04f), Grey);
            }
            foreach (float sz in new[] { -1f, 1f }) B(r, $"End_{sz}", new Vector3(0f, deck - 0.03f, sz * (length * 0.5f - 0.02f)), new Vector3(width, 0.06f, 0.04f), Grey);
            B(r, "Deck", new Vector3(0f, deck - 0.01f, 0f), new Vector3(width - 0.06f, 0.02f, length - 0.06f), Chrome);
            return r;
        }

        /// <summary>A table radio (its real size is the box, 0.3 x 0.18 x 0.12 m): a body, a speaker grille, a dial.</summary>
        public static GameObject Radio(Transform parent, string name, Vector3 foot, float yaw, float width, float height, float depth)
        {
            GameObject r = Root(parent, name, foot, yaw);
            B(r, "Body", new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), Dark);
            B(r, "Grille", new Vector3(-width * 0.18f, height * 0.5f, depth * 0.5f + 0.002f), new Vector3(width * 0.5f, height * 0.7f, 0.004f), Grey, false);
            C(r, "Dial", Vector3.zero, 0.05f, 0.012f, Chrome).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            r.transform.Find("Dial").localPosition = new Vector3(width * 0.3f, height * 0.5f, depth * 0.5f + 0.006f);
            return r;
        }

        /// <summary>A desk lamp (real: about 0.45 m high): a round base, a two-part arm, a shade; the shade in the greybox's red.</summary>
        public static GameObject DeskLamp(Transform parent, string name, Vector3 foot, float yaw, Material shade)
        {
            GameObject r = Root(parent, name, foot, yaw);
            C(r, "Base", Vector3.zero, 0.15f, 0.025f, Dark);
            GameObject lower = B(r, "Arm_Lower", new Vector3(0.03f, 0.15f, 0f), new Vector3(0.018f, 0.26f, 0.018f), Dark);
            lower.transform.localRotation = Quaternion.Euler(0f, 0f, -15f);
            GameObject upper = B(r, "Arm_Upper", new Vector3(-0.02f, 0.34f, 0f), new Vector3(0.016f, 0.2f, 0.016f), Dark);
            upper.transform.localRotation = Quaternion.Euler(0f, 0f, 40f);
            GameObject head = B(r, "Shade", new Vector3(-0.1f, 0.4f, 0f), new Vector3(0.15f, 0.08f, 0.11f), shade);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
            return r;
        }

        /// <summary>
        /// A padded training dummy of the rehab gym (C1: "a padded dummy"; real: a full-size grappling dummy, 1.75 m, the shoulders
        /// 0.48 m, a little larger than Lucy's 1.70 m): a weighted base, a post, a padded torso, a head, stub arms, padded thighs.
        /// </summary>
        public static GameObject PaddedDummy(Transform parent, string name, Vector3 foot, float yaw)
        {
            GameObject r = Root(parent, name, foot, yaw);
            C(r, "Base", Vector3.zero, 0.55f, 0.18f, VinylBlack);
            C(r, "Post", new Vector3(0f, 0.18f, 0f), 0.08f, 0.55f, Chrome);
            B(r, "Hips", new Vector3(0f, 0.86f, 0f), new Vector3(0.36f, 0.2f, 0.24f), VinylBlack);
            foreach (float sx in new[] { -1f, 1f }) C(r, $"Thigh_{sx}", new Vector3(sx * 0.1f, 0.5f, 0f), 0.15f, 0.38f, Vinyl, PrimitiveType.Capsule);
            B(r, "Torso", new Vector3(0f, 1.2f, 0f), new Vector3(0.42f, 0.5f, 0.26f), Vinyl);
            B(r, "Shoulders", new Vector3(0f, 1.42f, 0f), new Vector3(0.48f, 0.08f, 0.24f), Vinyl);
            C(r, "Neck", new Vector3(0f, 1.46f, 0f), 0.11f, 0.06f, VinylBlack);
            C(r, "Head", new Vector3(0f, 1.51f, 0f), 0.22f, 0.24f, Vinyl, PrimitiveType.Sphere);
            foreach (float sx in new[] { -1f, 1f })
            {
                GameObject arm = C(r, $"Arm_{sx}", new Vector3(sx * 0.28f, 1.0f, 0f), 0.1f, 0.42f, Vinyl, PrimitiveType.Capsule);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, sx * 12f);
            }
            B(r, "Seam", new Vector3(0f, 1.2f, 0.131f), new Vector3(0.012f, 0.46f, 0.004f), VinylBlack, false);
            return r;
        }
    }
}
#endif
