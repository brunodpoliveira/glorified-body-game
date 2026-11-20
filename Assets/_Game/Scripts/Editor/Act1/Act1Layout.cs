#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GlorifiedBody.Editor.Demo;
using UnityEngine;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The layout table of the real level (Bruno, round 276: "most rooms need to be wider and larger"; his pick: a table
    /// stretches the floor plan, a larger room pushes its neighbours). A piecewise-linear warp of x and of z for the floor:
    /// the room edges of the greybox cut each axis into bands, and each band has a scale. Every room edge and every door
    /// goes through the same warp, so two rooms that share a wall still share it, and a door stays in its wall. Door
    /// widths and heights, and room heights, stay.
    ///
    /// TO TUNE A ROOM: change its band in Bands (or RoomScale for all), then rebuild:
    /// tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1World.BuildAll. The build log prints every band and room size.
    /// A band crosses every room on that line of the plan (a column in x, a row in z): the log names them.
    /// </summary>
    public sealed class Act1Layout
    {
        /// <summary>
        /// The scale of a band that no row of the table names. Round 285 (Bruno, after his walk: "rooms are now too large in
        /// general; please rebuild them on their original size"): 1.0, the greybox size. It was 1.5 (round 276).
        /// </summary>
        public const float RoomScale = 1.0f;

        /// <summary>One row: the axis, the greybox span (metres), the scale, the reason. The last row that covers a band wins.</summary>
        public struct Row
        {
            public char Axis;
            public float From, To, Scale;
            public string Why;
            public Row(char axis, float from, float to, float scale, string why) { Axis = axis; From = from; To = to; Scale = scale; Why = why; }
        }

        /// <summary>
        /// THE TABLE (round 285: every row at 1.0, the greybox size; the rows stay so one room can change later). Round 276 had: Corridors grow less than rooms: 3 m becomes 4 m. The tube keeps the width of its
        /// doorway. The box of the Hold grows to 7.5 m deep around the tube. W16 grows deep for the cryo pods of §10.5c.
        /// </summary>
        public static readonly Row[] Bands =
        {
            new Row('z', 11f, 14f, 1f, "W2 north corridor (round 276: 3 to 4 m, x1.333)"),
            new Row('x', 0f, 3f, 1f, "W5 south corridor (round 276: 3 to 4 m, x1.333)"),
            new Row('z', 33f, 34.3f, 1f, "the box H1 to H5 around the tube (round 276: x1.96, 7.5 m deep)"),
            new Row('z', 34.3f, 36.7f, 1f, "the tube HT: 2.4 m, the width of its doorways (always 1)"),
            new Row('z', 36.7f, 38f, 1f, "the box H1 to H5 around the tube (round 276: x1.96, 7.5 m deep)"),
            new Row('z', -23f, -22f, 1f, "W16, the cold room (round 276: x8, 14 m deep for the cryo pods of §10.5c)"),
        };

        /// <summary>
        /// The ceiling heights that differ from the greybox (PROPOSED; Bruno decides the heights, round 276). W14 is a TALL room
        /// (round 277, concept W14_day_room_v3_1: the beams lean in and fan across a high ceiling).
        /// </summary>
        public static readonly Dictionary<string, float> Heights = new Dictionary<string, float> { { "W14", 6f }, { "W16", 5f } }; // W16: the round room and its machine (round 294)

        /// <summary>
        /// Rooms that grow into free floor with no band (a band would move every room on its line): the new rect (x0, z0, x1, z1,
        /// metres) of one room only. Its doors stay where they are; its things move with the room (Act1Warp keeps a thing near a
        /// wall at its distance from that wall). The neighbours do not move.
        ///   H9 (round 290, Bruno: "the hidden office (H9) is larger"): 6 x 5 m -> 11.5 x 5 m, west over the free floor north of W14
        ///   and east to 0.5 m from W3. The hidden door to H8 and the door to W2 stay at x 4.
        /// </summary>
        public static readonly Dictionary<string, Vector4> Grow = new Dictionary<string, Vector4>
        {
            // Round 294: H9 gives its west 3 m to W14 (8.5 x 5 m, still larger than the greybox 6 x 5).
            { "H9", new Vector4(0f, 14f, 8.5f, 19f) },
            // W14, the day room (round 294, CANON: "the children's room needs to be larger so that the angled supports can be more
            // glued to the wall"): 10 x 5 m -> 14 x 8 m, west over free floor and north over the old west part of H9. Its doors to W2
            // (the east wall, z 12.75) and W6 (the south wall, x -1.5) stay.
            { "W14", new Vector4(-14f, 9f, 0f, 17f) },
            // W16, the cold room v2 (DEMO_PLAN §10.5c, §13; CANON rounds 186 to 189: "W16 is large: it grows to hold the pods"): 5 x 5 m ->
            // 14 x 13 m, west and south over free floor. Its door to W11 stays at x 5.25.
            { "W16", new Vector4(-6f, -31f, 8f, -18f) },
        };

        public readonly string Floor;
        public readonly float[] Xs, Zs;      // the breakpoints (greybox metres), sorted
        private readonly float[] xScale, zScale;
        private readonly float[] xAt, zAt;   // the stretched place of each breakpoint
        private readonly Dictionary<string, RoomSpec> greybox = new Dictionary<string, RoomSpec>();

        /// <summary>The table over the rooms of one floor. The origin (0, 0) stays where it is.</summary>
        public Act1Layout(string floor, IEnumerable<RoomSpec> specs)
        {
            Floor = floor;
            List<RoomSpec> mine = specs.Where(s => s.Floor == floor).ToList();
            foreach (RoomSpec s in mine) greybox[s.Id] = s;
            Xs = Breaks(mine.SelectMany(s => new[] { s.X0, s.X1 }).Concat(Bands.Where(b => b.Axis == 'x').SelectMany(b => new[] { b.From, b.To })));
            Zs = Breaks(mine.SelectMany(s => new[] { s.Z0, s.Z1 }).Concat(Bands.Where(b => b.Axis == 'z').SelectMany(b => new[] { b.From, b.To })));
            xScale = Scales('x', Xs);
            zScale = Scales('z', Zs);
            xAt = Places(Xs, xScale);
            zAt = Places(Zs, zScale);
        }

        private static float[] Breaks(IEnumerable<float> values)
        {
            var list = new List<float>();
            foreach (float v in values.OrderBy(v => v))
                if (list.Count == 0 || v - list[list.Count - 1] > 0.001f) list.Add(v);
            return list.ToArray();
        }

        private static float[] Scales(char axis, float[] breaks)
        {
            var scales = new float[breaks.Length - 1];
            for (int i = 0; i < scales.Length; i++)
            {
                float a = breaks[i], b = breaks[i + 1], s = RoomScale;
                foreach (Row row in Bands)
                    if (row.Axis == axis && row.From <= a + 0.001f && b <= row.To + 0.001f) s = row.Scale;
                scales[i] = s;
            }
            return scales;
        }

        /// <summary>The stretched place of each breakpoint, with the origin fixed.</summary>
        private static float[] Places(float[] breaks, float[] scales)
        {
            var at = new float[breaks.Length];
            for (int i = 1; i < breaks.Length; i++) at[i] = at[i - 1] + (breaks[i] - breaks[i - 1]) * scales[i - 1];
            float zero = Warp(0f, breaks, scales, at);
            for (int i = 0; i < at.Length; i++) at[i] -= zero;
            return at;
        }

        private static float Warp(float v, float[] breaks, float[] scales, float[] at)
        {
            if (v <= breaks[0]) return at[0] + (v - breaks[0]); // outside the plan: 1 to 1
            for (int i = 0; i < scales.Length; i++)
                if (v <= breaks[i + 1]) return at[i] + (v - breaks[i]) * scales[i];
            return at[at.Length - 1] + (v - breaks[breaks.Length - 1]);
        }

        public float X(float x) => Warp(x, Xs, xScale, xAt);
        public float Z(float z) => Warp(z, Zs, zScale, zAt);
        public Vector3 World(Vector3 p) => new Vector3(X(p.x), p.y, Z(p.z));

        public bool Has(string id) => greybox.ContainsKey(id);
        public RoomSpec Greybox(string id) => greybox.TryGetValue(id, out RoomSpec s) ? s : null;
        public IEnumerable<RoomSpec> Rooms => greybox.Values;

        /// <summary>A copy of the room at its stretched place: the rect and every door through the warp; the rest is the same.</summary>
        public RoomSpec Stretch(RoomSpec g)
        {
            var s = new RoomSpec
            {
                Id = g.Id, Title = g.Title, Floor = g.Floor, Music = g.Music, Height = Heights.TryGetValue(g.Id, out float h) ? h : g.Height, AuthoredCameras = g.AuthoredCameras, Dress = g.Dress,
                X0 = X(g.X0), Z0 = Z(g.Z0), X1 = X(g.X1), Z1 = Z(g.Z1),
            };
            if (Grow.TryGetValue(g.Id, out Vector4 grown)) { s.X0 = grown.x; s.Z0 = grown.y; s.X1 = grown.z; s.Z1 = grown.w; }
            foreach (Door d in g.Doors)
            {
                float at = d.Side == 'N' || d.Side == 'S' ? X(d.At) : Z(d.At);
                // The door of the cold room is a fire door with its lever on the W11 face (§10.5c: she locks it behind her as she leaves, and
                // the hybrid cannot break it). Act1 only: the greybox door stays.
                bool cold = (g.Id == "W16" && d.To == "W11") || (g.Id == "W11" && d.To == "W16");
                s.Doors.Add(new Door(d.Side, at, d.To, d.Width, d.Flag, d.Fire || cold, d.Height, d.Pocket, d.Jammed, d.LeverFlag, d.JamFlag, cold ? "W11" : d.LeverRoom, d.Unbreakable || cold, d.ExitShot));
            }
            return s;
        }

        /// <summary>The bands with their scales and the rooms each one crosses (the build log, for the tuning).</summary>
        public string Describe()
        {
            var sb = new StringBuilder();
            void Axis(char axis, float[] breaks, float[] scales)
            {
                for (int i = 0; i < scales.Length; i++)
                {
                    float a = breaks[i], b = breaks[i + 1];
                    IEnumerable<string> crossed = greybox.Values.Where(s => axis == 'x' ? s.X0 < b - 0.001f && s.X1 > a + 0.001f : s.Z0 < b - 0.001f && s.Z1 > a + 0.001f).Select(s => s.Id);
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "[Act1Layout] {0} {1,7:0.0#} to {2,7:0.0#}: x{3:0.000} ({4:0.00} m to {5:0.00} m): {6}",
                        axis, a, b, scales[i], b - a, (b - a) * scales[i], string.Join(" ", crossed)));
                }
            }
            Axis('x', Xs, xScale);
            Axis('z', Zs, zScale);
            foreach (RoomSpec g in greybox.Values.OrderBy(s => s.Id, System.StringComparer.Ordinal))
            {
                RoomSpec s = Stretch(g);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "[Act1Layout] room {0,-4} {1,5:0.0} x {2,5:0.0} m -> {3,5:0.0} x {4,5:0.0} m (x{5:0.00} x{6:0.00}), height {7:0.0} m",
                    g.Id, g.Width, g.Depth, s.Width, s.Depth, s.Width / g.Width, s.Depth / g.Depth, g.Height));
            }
            return sb.ToString();
        }
    }
}
#endif
