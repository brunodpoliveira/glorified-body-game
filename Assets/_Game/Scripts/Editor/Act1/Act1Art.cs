#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GlorifiedBody.Editor.Demo;
using GlorifiedBody.Rendering;
using GlorifiedBody.Rooms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GlorifiedBody.Editor.Act1
{
    /// <summary>
    /// The art pass of the slice (round 276, milestone B): every room of floor 2 gets its real surfaces, its props and its
    /// light, over the greybox shell (the shell keeps its colliders and casts the shadows; it no longer draws).
    ///   Surfaces: T52 (production/tests/T52_level_textures/README.md §1.1, §1.2) by room, a tint per room where the plan says
    ///   so (Looks). One face per wall piece inside each room, the floor, the ceiling (RoomFace: the UV in metres over the
    ///   texture's real size, Tiles), skirting, door casings in painted steel, chrome rails in the corridors. The box of the
    ///   Hold has clear walls where it faces the black hall, in white steel frames (DEMO_PLAN §5.0).
    ///   Props: a greybox box with a stock model (Assets/_Game/Art/Shared/Props, T51/T54) shows the model at its place and
    ///   size (Models); the box keeps its collider and its part in the game. The rest stay boxes, lit now.
    ///   Light: the standing pick of 2026-10-22: live hard spots with the baked bounce, ambient near black. A light panel in
    ///   the ceiling over each spot. W9: a purple and an electric blue fill with no shadow (the tint in the shadows and the
    ///   reflections, round 84). W14: the fanned concrete beams with light slots (rounds 94, 95).
    /// The bake: Act1World.Bake.
    /// </summary>
    public static class Act1Art
    {
        public const string ArtFolder = "Assets/_Game/Art/Rooms";
        public const string LitFolder = "Assets/_Game/Art/Rooms/Act1_Greybox";
        public const string PropsFolder = "Assets/_Game/Art/Shared/Props";

        /// <summary>Metres for one repeat of each texture (the T52 wall checks): its real size. The texel density is 2048 px over this.</summary>
        public static readonly Dictionary<string, float> Tiles = new Dictionary<string, float>
        {
            { "tile_black", 1.5f },    // 5 x 5 tiles of 30 cm: 1365 px/m
            { "ceiling_grid", 3.6f },  // 6 x 6 cells of 60 cm: 569 px/m
            { "carpet_felt", 2.0f },   // 1024 px/m
            { "white_panel", 2.4f },   // 853 px/m
            { "black_panel", 2.4f },
            { "painted_steel", 1.2f }, // 1707 px/m
            { "painted_plaster", 2.0f },
            { "rubber_floor", 2.0f },
            { "foam_mats", 2.0f },     // 1 m mats
            { "tile_white", 0.9f },    // 15 cm tiles: 2276 px/m
            { "steel_grating", 1.2f },
            { "glass_block", 1.6f },   // 8 x 8 blocks of 20 cm (round 399)
            { "concrete_block", 1.6f },
            { "panel_concrete", 4.8f },
            { "board_concrete", 2.4f },
            { "wood_veneer", 1.2f },
            { "chrome", 1.0f },
            { "vinyl_speckle", 2.0f },
            { "ceiling_tile", 2.4f },  // 4 x 4 tiles of 60 cm
            { "wall_sheet", 2.4f },    // 4 panels of 60 cm
            { "safety_floor", 1.5f },
            { "terrazzo", 2.0f },
            { "quarry_tile", 1.2f },
            { "frost_panel", 2.4f },   // 4 panels of 60 cm (round 294)
            { "frost_floor", 3.0f },   // the clear patches repeat less at 3 m
            { "frost_steel", 1.6f },   // 2 x 2 plates of 80 cm
            { "granite_black", 2.0f },
            { "granite_studs", 2.4f },
            { "stone_block", 1.6f },
            { "raised_floor", 1.2f },
            { "brain_flesh", 3.0f },
            { "asphalt", 3.0f },
            { "snow_frost", 3.0f },
            { "concrete_floor", 2.4f },
            { "plastic_sheeting", 2.0f }, // round 295: the rooms below the stair
            { "chapel_ceiling", 3.6f },    // round 672: 3 x 3 coffers of 1.2 m
            { "ceiling_tile_dark", 2.4f }, // round 672: 4 x 4 tiles of 60 cm
            { "server_ceiling", 2.4f },    // round 672: 4 x 4 panels of 60 cm
        };

        /// <summary>The surfaces of a room: wall, floor, ceiling (texture things), their tints, the light.</summary>
        public sealed class Look
        {
            public string Wall = "tile_black", Floor = "tile_black", Ceiling = "ceiling_grid";
            public Color WallTint = Color.white, FloorTint = Color.white, CeilingTint = Color.white;
            public Color Light = new Color(0.92f, 0.96f, 1f);
            public float Intensity = 9f, Spacing = 4.2f;
            /// <summary>The box of the Hold: the walls that face the hall are clear, in white steel frames.</summary>
            public bool ClearOutside;
            /// <summary>The box of the Hold (round 277): every wall and the floor are clear glass in white frames.</summary>
            public bool GlassBox;
            /// <summary>The landing H6 (round 277): a steel platform on the far wall, a rail where it faces the hall.</summary>
            public bool RailOutside;
            /// <summary>The gallery H7 (round 277): the long lit window over the hall in the wall that faces it.</summary>
            public bool WindowOutside;
            public bool Rails;
        }

        private static Look L(string wall, string floor, string ceiling) => new Look { Wall = wall, Floor = floor, Ceiling = ceiling };

        /// <summary>The light of the Hold: white with a touch of cold blue (round 290, the X-Men 2 references hold_xmen2_*).</summary>
        private static readonly Color HoldWhite = new Color(0.84f, 0.92f, 1f), Warm = new Color(1f, 0.9f, 0.76f);

        /// <summary>
        /// The room table (T52 §1.1, §1.2; DEMO_PLAN §5.0, §5.1). The Hold box: white panel walls and floors, bright, clear
        /// outside walls. The theater floor: white tile. The landing and the gallery: black panel, steel grating. The office: the
        /// black lacquered wall, walnut. The ward: black tile walls and floors under the black ceiling grid; W7 rubber, W9 grey
        /// felt, W12 block and cast concrete, W14 colour walls on foam mats.
        /// </summary>
        public static Look LookOf(string id)
        {
            switch (id)
            {
                case "H1": case "H2": case "H2b": case "H3": case "H3b": case "H5":
                    return new Look { Wall = "white_panel", Floor = "white_panel", Ceiling = "white_panel", Light = HoldWhite, Intensity = 20f, Spacing = 3.4f, ClearOutside = true, GlassBox = true,
                        FloorTint = new Color(0.86f, 0.87f, 0.88f) };
                case "H4":
                    return new Look { Wall = "white_panel", Floor = "tile_white", Ceiling = "white_panel", Light = HoldWhite, Intensity = 20f, Spacing = 3.4f, ClearOutside = true, GlassBox = true };
                case "H8":
                    return new Look { Wall = "white_panel", Floor = "white_panel", Ceiling = "white_panel", Light = HoldWhite, Intensity = 9f, Spacing = 3.6f, FloorTint = new Color(0.86f, 0.87f, 0.88f) };
                case "H6":
                    // Round 399 (Bruno: "follow the xmen 2 references", hold_xmen2_*): a closed white panel room with a lit portal, no grating.
                    return new Look { Wall = "white_panel", Floor = "vinyl_speckle", Ceiling = "white_panel", WallTint = new Color(0.86f, 0.92f, 0.96f), FloorTint = new Color(0.62f, 0.7f, 0.76f), Light = new Color(0.72f, 0.9f, 1f), Intensity = 13f, Spacing = 4f };
                case "H7":
                    return new Look { Wall = "black_panel", Floor = "raised_floor", Ceiling = "black_panel", FloorTint = new Color(0.7f, 0.76f, 0.82f), Light = new Color(0.85f, 0.9f, 1f), Intensity = 10f, Spacing = 5f, WindowOutside = true }; // round 399: no grating
                case "H9":
                    return new Look { Wall = "black_panel", Floor = "wood_veneer", Ceiling = "black_panel", Light = Warm, Intensity = 8f, Spacing = 4f, FloorTint = new Color(0.8f, 0.72f, 0.66f) };
                // Round 290 (Bruno: "one of the reasons it's easy to get lost is because rooms look the same"): each ward room has its own
                // floor, walls and ceiling, and its own white of light, from the T52 picks and the round 290 textures (N21 to N24). The table
                // is in Assets/_Game/Art/Rooms/README.md. The light is clean and bright (round 290, item 11): no horror-movie dark.
                case "W2":
                    return new Look { Wall = "tile_black", Floor = "terrazzo", Ceiling = "ceiling_tile", FloorTint = new Color(0.86f, 0.86f, 0.84f), Rails = true, Spacing = 4f, Intensity = 12f };
                case "W5":
                    return new Look { Wall = "tile_black", Floor = "vinyl_speckle", Ceiling = "ceiling_tile", FloorTint = new Color(0.72f, 0.8f, 0.92f), Rails = true, Spacing = 4f, Intensity = 12f };
                case "W3":
                    return new Look { Wall = "wall_sheet", Floor = "vinyl_speckle", Ceiling = "ceiling_tile", WallTint = new Color(0.8f, 0.95f, 0.86f), Light = new Color(1f, 0.95f, 0.86f), Intensity = 12f };
                case "W4":
                    return new Look { Wall = "tile_white", Floor = "safety_floor", Ceiling = "ceiling_tile", WallTint = new Color(0.8f, 0.9f, 1f), FloorTint = new Color(0.86f, 0.92f, 0.98f), Light = new Color(0.9f, 0.96f, 1f), Intensity = 12f };
                case "W6":
                    return new Look { Wall = "painted_plaster", Floor = "safety_floor", Ceiling = "ceiling_tile", WallTint = new Color(0.66f, 0.76f, 0.9f), Intensity = 11f };
                case "W7":
                    return new Look { Wall = "wall_sheet", Floor = "rubber_floor", Ceiling = "ceiling_tile", WallTint = new Color(0.78f, 0.88f, 0.72f), Rails = false, Intensity = 13f };
                case "W8":
                    return new Look { Wall = "white_panel", Floor = "tile_white", Ceiling = "ceiling_tile", FloorTint = new Color(0.88f, 0.9f, 0.94f), Light = new Color(0.88f, 0.94f, 1f), Intensity = 14f };
                case "W9":
                    return new Look { Floor = "carpet_felt", FloorTint = new Color(0.62f, 0.62f, 0.66f), Light = new Color(0.94f, 0.94f, 1f), Intensity = 11f }; // CANON rounds 83, 88: the felt, the black tile, the black grid
                case "W10":
                    return new Look { Wall = "painted_plaster", Floor = "carpet_felt", Ceiling = "ceiling_tile", WallTint = new Color(1f, 0.94f, 0.82f), FloorTint = new Color(0.78f, 0.68f, 0.58f), Light = Warm, Intensity = 11f };
                case "W11":
                    return new Look { Wall = "white_panel", Floor = "vinyl_speckle", Ceiling = "ceiling_tile", WallTint = new Color(0.9f, 0.94f, 1f), FloorTint = new Color(0.84f, 0.88f, 0.96f), Light = new Color(0.9f, 0.95f, 1f), Intensity = 13f };
                case "W12":
                    return new Look { Wall = "concrete_block", Floor = "terrazzo", Ceiling = "panel_concrete", FloorTint = new Color(0.75f, 0.74f, 0.72f), Rails = true, Intensity = 13f }; // T52 N3 and R7 (the level manifest, conflict 13: the documents win)
                case "W18": // round 510: the drug store, the look of the security post
                case "W13":
                    return new Look { Wall = "painted_steel", Floor = "vinyl_speckle", Ceiling = "ceiling_tile", WallTint = new Color(0.55f, 0.62f, 0.7f), FloorTint = new Color(0.6f, 0.62f, 0.66f), Intensity = 11f };
                case "W15":
                    return new Look { Wall = "tile_white", Floor = "safety_floor", Ceiling = "ceiling_tile", WallTint = new Color(1f, 0.95f, 0.84f), FloorTint = new Color(0.96f, 0.88f, 0.76f), Light = Warm, Intensity = 12f };
                case "W17":
                    return new Look { Wall = "painted_plaster", Floor = "safety_floor", Ceiling = "panel_concrete", WallTint = new Color(0.8f, 0.8f, 0.78f), FloorTint = new Color(0.7f, 0.7f, 0.7f), Intensity = 10f };
                case "W14":
                    return new Look { Wall = "painted_plaster", Floor = "foam_mats", Ceiling = "board_concrete", Light = Warm, Intensity = 14f, CeilingTint = new Color(0.75f, 0.75f, 0.75f) };
                case "W16":
                    return new Look { Wall = "frost_panel", Floor = "frost_floor", Ceiling = "white_panel", WallTint = new Color(0.9f, 0.96f, 1f), FloorTint = new Color(0.86f, 0.92f, 1f), Light = new Color(0.78f, 0.88f, 1f), Intensity = 12f }; // round 294: the frost of N25 to N27
                // Round 295: the rooms below the stair, from the level manifest (T52 picks, production/level_manifest.tsv). A surface with no T52
                // pick takes a STAND-IN (marked so here and in the manifest) until Bruno picks one (sweep item 28). Round 672 (CANON): 16 of the
                // stand-ins are the picks now (marked "the pick (round 672)"), and G4, G9 and G9b have new ceilings (N28 to N30). The light: clean
                // and bright (round 290, item 11), warm in the public rooms (G5, CANON round 83), cool in the staff and service rooms.
                case "G1": // the stair landing: black granite (R3); the ceiling black panel (the stand-in is the pick, round 672)
                    return new Look { Wall = "granite_black", Floor = "granite_black", Ceiling = "black_panel", Light = Warm, Intensity = 12f, Spacing = 3.5f };
                case "G20": // round 510: the gallery, the look of the concourse
                case "G2": // the concourse: granite floor, red-black tint (R3), the stud panels (R4); the ceiling black panel (the stand-in is the pick, round 672)
                    return new Look { Wall = "granite_studs", Floor = "granite_black", Ceiling = "black_panel", FloorTint = new Color(0.9f, 0.74f, 0.74f), Light = Warm, Intensity = 16f, Spacing = 4f };
                case "G3": // the donor wall: black granite (R3); the ceiling black panel (the stand-in is the pick, round 672)
                    return new Look { Wall = "granite_black", Floor = "granite_black", Ceiling = "black_panel", Light = new Color(0.82f, 0.74f, 1f), Intensity = 9f, Spacing = 5f }; // round 399: two dim lamps, the washers of the tree light the room
                case "G4": // the chapel: dark stone blocks (N14), granite floor (R3); the ceiling black granite coffers (N28, round 672). The light well over the altar: Act1Rooms399.G4
                    return new Look { Wall = "stone_block", Floor = "granite_black", Ceiling = "chapel_ceiling", Light = Warm, Intensity = 9f, Spacing = 6f }; // round 399: 11 x 11 m, four lamps; the shaft over the altar lights the rest
                case "G5": // the reception hall: granite floor, red-black tint (R3), the stud panels (R4); the ceiling black panel (the stand-in is the pick, round 672); warm (CANON round 83)
                    return new Look { Wall = "granite_studs", Floor = "granite_black", Ceiling = "black_panel", FloorTint = new Color(0.9f, 0.74f, 0.74f), Light = Warm, Intensity = 16f, Spacing = 4f };
                case "G13b": // the main entrance: the stand-ins from the public rooms are the picks (round 672): stud panels, black granite, black panel
                    return new Look { Wall = "granite_studs", Floor = "granite_black", Ceiling = "black_panel", Light = Warm, Intensity = 14f, Spacing = 4f };
                case "G7": // the family rooms: painted plaster (N8); the floor felt and the ceiling tile (N22): the stand-ins are the picks (round 672)
                    return new Look { Wall = "painted_plaster", Floor = "carpet_felt", Ceiling = "ceiling_tile", WallTint = new Color(1f, 0.95f, 0.86f), FloorTint = new Color(0.72f, 0.66f, 0.6f), Light = Warm, Intensity = 11f };
                case "G13": // the admissions office: felt, warm (N1), plaster (N8), the black grid (R2)
                    return new Look { Wall = "painted_plaster", Floor = "carpet_felt", Ceiling = "ceiling_grid", WallTint = new Color(0.94f, 0.94f, 0.9f), FloorTint = new Color(0.78f, 0.68f, 0.58f), Intensity = 12f };
                case "G6": // the public bathrooms: black glazed tile (R1); the ceiling tile (N22, the stand-in is the pick, round 672)
                    return new Look { Wall = "tile_black", Floor = "tile_black", Ceiling = "ceiling_tile", Light = new Color(0.94f, 0.96f, 1f), Intensity = 12f };
                case "G8": // offices and records: felt, warm (N1), plaster (N8); the ceiling tile (N22, the stand-in is the pick, round 672)
                    return new Look { Wall = "painted_plaster", Floor = "carpet_felt", Ceiling = "ceiling_tile", WallTint = new Color(0.9f, 0.92f, 0.86f), FloorTint = new Color(0.78f, 0.68f, 0.58f), Intensity = 12f };
                case "G11": // the staff break room: plaster (N8), the black grid (R2); the floor speckled vinyl (N21, the stand-in is the pick, round 672)
                    return new Look { Wall = "painted_plaster", Floor = "vinyl_speckle", Ceiling = "ceiling_grid", WallTint = new Color(0.86f, 0.9f, 0.84f), FloorTint = new Color(0.8f, 0.82f, 0.86f), Intensity = 12f };
                case "G15": // the staff toilets: black glazed tile (R1); the ceiling tile (N22, the stand-in is the pick, round 672)
                    return new Look { Wall = "tile_black", Floor = "tile_black", Ceiling = "ceiling_tile", Light = new Color(0.94f, 0.96f, 1f), Intensity = 12f };
                case "G9": // the security office: felt, warm (N1), plaster (N8); the ceiling dark slate tiles (N29, round 672). The dark room (DemoDark): its lamps light LitLayer only (Act1Lower)
                    return new Look { Wall = "painted_plaster", Floor = "carpet_felt", Ceiling = "ceiling_tile_dark", WallTint = new Color(0.78f, 0.8f, 0.86f), FloorTint = new Color(0.62f, 0.6f, 0.62f), Intensity = 11f };
                case "G9b": // the comms closet: the server floor tiles (N16), plaster (N8); the ceiling gunmetal perforated steel (N30, round 672). The dark room, as G9
                    return new Look { Wall = "painted_plaster", Floor = "raised_floor", Ceiling = "server_ceiling", WallTint = new Color(0.7f, 0.72f, 0.82f), Light = new Color(0.86f, 0.9f, 1f), Intensity = 12f }; // round 399: the glass and the hall of cubes behind it, Act1Rooms399.G9b
                case "G10": // the staff cafeteria: terrazzo, tinted (N2), plaster (N8), the black grid (R2)
                    return new Look { Wall = "painted_plaster", Floor = "terrazzo", Ceiling = "ceiling_grid", WallTint = new Color(0.8f, 0.82f, 0.92f), FloorTint = new Color(0.82f, 0.82f, 0.86f), Intensity = 13f };
                case "G12": // the conference room: felt, warm (N1), plaster (N8); the ceiling black panel (the stand-in is the pick, round 672); warm (the banker's lamps)
                    return new Look { Wall = "painted_plaster", Floor = "carpet_felt", Ceiling = "black_panel", WallTint = new Color(0.62f, 0.56f, 0.5f), FloorTint = new Color(0.7f, 0.6f, 0.5f), Light = Warm, Intensity = 10f };
                case "G18": // the Dining Hall: terrazzo (N2), matte black panels (N6), the hexagon skylights in cast concrete (R7)
                    return new Look { Wall = "black_panel", Floor = "terrazzo", Ceiling = "panel_concrete", FloorTint = new Color(0.56f, 0.56f, 0.66f), Light = new Color(1f, 0.84f, 0.64f), Intensity = 20f, Spacing = 6f }; // round 399: the reference's light, warm pools under a blue cove (Act1Rooms399.G18)
                case "G19": // the kitchen: white glazed tile (N12), red-brown quarry tile (N13); the ceiling tile (N22, the stand-in is the pick, round 672)
                    return new Look { Wall = "tile_white", Floor = "quarry_tile", Ceiling = "ceiling_tile", Light = new Color(0.94f, 0.97f, 1f), Intensity = 14f };
                case "G21": // round 510: the loading dock, the look of facilities
                case "G17b": // facilities: painted block (N3), raw screed (N4); the ceiling cast concrete (R7, the stand-in is the pick, round 672)
                    return new Look { Wall = "concrete_block", Floor = "concrete_floor", Ceiling = "panel_concrete", WallTint = new Color(0.86f, 0.88f, 0.86f), Intensity = 11f };
                case "G17": // the server room: the server floor tiles (N16), painted block (N3); the ceiling cast concrete (R7, the stand-in is the pick, round 672)
                    return new Look { Wall = "concrete_block", Floor = "raised_floor", Ceiling = "panel_concrete", WallTint = new Color(0.82f, 0.84f, 0.88f), Light = new Color(0.9f, 0.94f, 1f), Intensity = 12f };
                case "G14": // the builders' storage: bare block (N3), raw screed (N4); the ceiling cast concrete (R7, the stand-in is the pick, round 672)
                    return new Look { Wall = "concrete_block", Floor = "concrete_floor", Ceiling = "panel_concrete", WallTint = new Color(0.62f, 0.62f, 0.62f), Light = new Color(1f, 0.94f, 0.82f), Intensity = 10f };
                case "G16": // the riser room: grating (N15), bare block (N3); the ceiling STAND-IN cast concrete
                    return new Look { Wall = "concrete_block", Floor = "steel_grating", Ceiling = "panel_concrete", WallTint = new Color(0.66f, 0.66f, 0.66f), Intensity = 10f };
                case "U0": // round 510: the dust tunnel, the look of sector C
                case "U1": // sector C: bare dark block (N3), raw screed (N4), cast concrete panels (R7); the work lights warm
                    return new Look { Wall = "concrete_block", Floor = "concrete_floor", Ceiling = "panel_concrete", WallTint = new Color(0.6f, 0.6f, 0.6f), Light = new Color(1f, 0.93f, 0.8f), Intensity = 10f, Spacing = 4.5f };
                case "B1": // the brain sector (rounds 301 and 321): the growth (Act1Growth) fills the room; the shell behind it is the old concrete room,
                           // seen only where the growth leaves a hole (bare block N3, screed N4, cast concrete panels R7, as the Blender model's old room).
                           // The floor (screed) and the ceiling (cast concrete): the stand-ins are the picks (round 672)
                    return new Look { Wall = "concrete_block", Floor = "concrete_floor", Ceiling = "panel_concrete", WallTint = new Color(0.75f, 0.75f, 0.74f), CeilingTint = new Color(0.7f, 0.7f, 0.7f), Light = new Color(1f, 0.9f, 0.86f), Intensity = 10f, Spacing = 5f };
                case "B2": // the builders' door: bare block (N3, PROPOSED); the floor STAND-IN screed, the ceiling STAND-IN cast concrete
                    return new Look { Wall = "concrete_block", Floor = "concrete_floor", Ceiling = "panel_concrete", WallTint = new Color(0.6f, 0.6f, 0.6f), Intensity = 10f };
                case "X1": // the car park: asphalt (R8); the walls STAND-IN cast concrete, the open roof STAND-IN black panel (the night)
                    return new Look { Wall = "panel_concrete", Floor = "asphalt", Ceiling = "black_panel", CeilingTint = new Color(0.08f, 0.09f, 0.11f), Light = new Color(1f, 0.82f, 0.56f), Intensity = 12f, Spacing = 6f };
                case "R1": // the GALLOP shop (T52 §3.10): white glazed tile, cream plaster, the white steel soffit
                    return new Look { Wall = "painted_plaster", Floor = "tile_white", Ceiling = "white_panel", WallTint = new Color(0.98f, 0.95f, 0.84f), Light = new Color(0.96f, 0.98f, 1f), Intensity = 15f };
                case "R2": // the service bay (T52 §3.10): raw screed, concrete block
                    return new Look { Wall = "concrete_block", Floor = "concrete_floor", Ceiling = "panel_concrete", WallTint = new Color(0.86f, 0.86f, 0.84f), Intensity = 13f };
                case "R3": // the toll yard (T52 §3.10): asphalt, the snow and frost (N19); the walls STAND-IN cast concrete, the open roof STAND-IN the night
                    return new Look { Wall = "panel_concrete", Floor = "snow_frost", Ceiling = "black_panel", CeilingTint = new Color(0.08f, 0.09f, 0.11f), Light = new Color(1f, 0.84f, 0.6f), Intensity = 12f, Spacing = 5f };
                default:
                    return new Look { Spacing = 4.5f }; // the ward: square panels in the grid (W02, P01); round 285: fewer for the greybox sizes
            }
        }

        /// <summary>The colour walls of W14, one colour for each wall piece in turn (the concept W14_day_room_v3_1).</summary>
        private static readonly Color[] DayRoomColours =
        {
            new Color(0.93f, 0.74f, 0.2f), new Color(0.86f, 0.36f, 0.3f), new Color(0.2f, 0.62f, 0.56f), new Color(0.3f, 0.55f, 0.82f), new Color(0.3f, 0.66f, 0.32f),
        };

        /// <summary>The base light of the level (round 290): neutral, a little cool. The walk mode uses the same.</summary>
        public static readonly Color Act1Ambient = new Color(0.2f, 0.2f, 0.215f);

        /// <summary>The logs of a build (the size report, the moves, the changes): cleared once at the start (round 295: two dress passes).</summary>
        /// <summary>The name start of the report files of this build ("" the whole level, "ward_" the ward slice: round 295, one run builds both).</summary>
        public static string ReportTag = "";

        public static void Begin()
        {
            SizeLog.Clear(); Moves.Clear(); Changes.Clear();
            casings.Clear();
            missingAll.Clear();
        }

        private static readonly HashSet<string> casings = new HashSet<string>();
        private static readonly Dictionary<string, List<string>> missingAll = new Dictionary<string, List<string>>();

        /// <summary>
        /// The surfaces, the props, the lamps and the probes of each room, then the colliders of their props. Round 295: the rooms below
        /// the stair run this at their plan place, before they move down (every piece is placed in world metres from the room's rect).
        /// </summary>
        public static void DressRooms(Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> stretched)
        {
            Directory.CreateDirectory(LitFolder);
            int faces = 0, models = 0, lights = 0, lit = 0;
            foreach (KeyValuePair<string, DemoRoom> pair in rooms.OrderBy(p => p.Key, System.StringComparer.Ordinal))
            {
                string id = pair.Key;
                DemoRoom r = pair.Value;
                RoomSpec s = stretched[id];
                Look look = LookOf(id);
                GameObject surfaces = MenuLoopSetup.EnsureChild(r.Room, "[Surfaces]");
                if (id == "HT") faces += Tube(r, s, surfaces);
                else faces += Shell(r, s, look, surfaces, stretched, casings);
                lit += Relight(r.Root);
                models += Props(r, id, missingAll);
                Pills(r, id);
                lights += Lights(r, s, look);
                Probes(r, s);
                Reflection(r, s);
            }
            Debug.Log($"[Act1Art] dressed {rooms.Count} rooms ({string.Join(" ", rooms.Keys.OrderBy(k => k, System.StringComparer.Ordinal))}): {faces} faces, {models} prop models, {lights} lights, {lit} greybox materials lit");
        }

        /// <summary>The colliders of the props of these rooms (round 290), at their place now.</summary>
        public static int SolidProps(Dictionary<string, DemoRoom> rooms) => Colliders(rooms);

        public static void Dress(GameObject world, Dictionary<string, DemoRoom> rooms, Dictionary<string, RoomSpec> stretched, Dictionary<string, DemoRoom> lower = null)
        {
            Directory.CreateDirectory(LitFolder);
            // The light of the level: no sun indoors, the ambient near black (the standing pick).
            foreach (Light sun in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).ToList())
                Object.DestroyImmediate(sun.gameObject);
            RenderSettings.ambientMode = AmbientMode.Flat;
            // Round 290 (CANON, item 11: "the horror is visible, the cleanliness of the place hides the ugliness of it"): a clean, visible base
            // light. The dark comes only from the lamps the fights break. It was near black (0.03) for a bake that never came (round 280).
            RenderSettings.ambientLight = Act1Ambient;
            RenderSettings.fog = false;
            // No sky in the reflections (the glass of the box showed a blue sky): each room has its own baked reflection probe.
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;

            int faces = 0, models = 0, lights = 0, lit = 0;
            var missing = missingAll;
            DressRooms(rooms, stretched);
            Act1Details.Build(rooms, stretched); // the concepts and their notes (round 277)
            Act1Unique.Build(lower == null ? rooms : rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value)); // the T54 unique props (round 283); round 295: the save machines and sign plates below the stair too
            Act1Details.FramePlate(rooms); // round 290, phase 2: the words on the frame Act1Unique just made
            if (rooms.TryGetValue("W14", out DemoRoom w14)) DayRoom(w14, stretched["W14"]);
            if (rooms.TryGetValue("W4", out DemoRoom w4)) Mirror(w4, stretched["W4"]);
            Room stair = world.GetComponentsInChildren<Room>(true).FirstOrDefault(x => x.id == DemoWorld.Stair);
            if (stair != null) { lit += Relight(stair.gameObject); lights += StairLights(stair); StairWalls(stair); }
            Hall(world, stretched);
            int solid = Colliders(rooms);
            foreach (KeyValuePair<string, List<string>> m in missing.OrderBy(p => p.Key, System.StringComparer.Ordinal))
                Debug.Log($"[Act1Art] {m.Key}: boxes with no model: {string.Join(", ", m.Value.Distinct())}");
            Debug.Log($"[Act1Art] dressed: {faces} faces, {models} prop models, {lights} lights, {lit} greybox materials lit, {solid} props made solid");
            WriteSizeReport(lower == null ? rooms : rooms.Concat(lower).ToDictionary(p => p.Key, p => p.Value));
            // Round 282: every visible fixture is a breakable lamp. The lights that are not, and where they are.
            var plain = world.GetComponentsInChildren<Light>(true).Where(l => l.GetComponentInParent<GlorifiedBody.Destruction.BreakableLight>(true) == null).ToList();
            int breakable = world.GetComponentsInChildren<GlorifiedBody.Destruction.BreakableLight>(true).Length;
            Debug.Log($"[Act1Art] breakable lamps: {breakable}; lights that are not: {plain.Count}: {string.Join(", ", plain.Select(l => l.GetComponentInParent<Room>(true)?.id + "/" + l.name))}");
        }

        /// <summary>
        /// The size report of the build (round 286): act1_sizes.tsv (each prop against the real size table and Lucy's 1.70 m),
        /// act1_moves.tsv (what a true size moved) and act1_changes.tsv (what was replaced or removed), in the run folder.
        /// </summary>
        private static void WriteSizeReport(Dictionary<string, DemoRoom> rooms)
        {
            // The dressing props (Look_, the T54 props) are checked too: every stock model under a room's props.
            foreach (KeyValuePair<string, DemoRoom> pair in rooms)
                foreach (Transform t in pair.Value.Props.transform.Cast<Transform>())
                {
                    GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                    if (!t.name.StartsWith("Look_") || src == null) continue;
                    Check(pair.Key, t.name, Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(src)).Replace("PF_Shared_", ""), Act1Audit.Bounds(t.gameObject));
                }
            foreach (KeyValuePair<string, DemoRoom> pair in rooms)
                foreach (Transform t in pair.Value.Root.GetComponentsInChildren<Transform>(true))
                {
                    if (!(t.name == "Save_Machine_Model" || t.name == "Restraint_Frame_Model")) continue;
                    Check(pair.Key, t.name, t.name == "Save_Machine_Model" ? "save_machine" : "restraint_frame", Act1Audit.Bounds(t.gameObject));
                }
            string dir = Act1Audit.RunDir();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, ReportTag + "act1_sizes.tsv"), "room\tobject\tmodel\teven scale\tsize (x y z, m)\treal size\theight / Lucy 1.70\tverdict\n" + string.Join("\n", SizeLog.OrderBy(l => l, System.StringComparer.Ordinal)) + "\n");
            File.WriteAllText(Path.Combine(dir, ReportTag + "act1_moves.tsv"), "room\tobject\tthing\tmove\n" + string.Join("\n", Moves) + "\n");
            File.WriteAllText(Path.Combine(dir, ReportTag + "act1_changes.tsv"), "room\tobject\tchange\n" + string.Join("\n", Changes.Distinct()) + "\n");
            Debug.Log($"[Act1Art] true sizes: {SizeLog.Count} props checked, {SizeLog.Count(l => l.EndsWith("\tOK"))} OK, {SizeLog.Count(l => !l.EndsWith("\tOK"))} to check; {Moves.Count} moves; {Changes.Distinct().Count()} changes (act1_sizes.tsv, act1_moves.tsv, act1_changes.tsv in {dir})");
            foreach (string l in SizeLog.Where(l => !l.EndsWith("\tOK"))) Debug.Log("[Act1Art] size to check: " + l);
        }

        // ── Materials ────────────────────────────────────────────────

        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        /// <summary>The surface material of a thing for a room: the shared T52 material, or a room copy with its tint (ASSET_NAMES §3: M_&lt;Id&gt;_&lt;thing&gt;).</summary>
        public static Material Surface(string thing, string room = null, Color? tint = null, float? smoothness = null, string variant = "")
        {
            string sharedPath = $"{SharedSurfaces.Folder}/M_Shared_{thing}.mat";
            var shared = AssetDatabase.LoadAssetAtPath<Material>(sharedPath);
            if (shared == null) { Debug.LogError("[Act1Art] no material " + sharedPath); return DemoRoom.Grey(0.5f); }
            if (!shared.doubleSidedGI) { shared.doubleSidedGI = true; EditorUtility.SetDirty(shared); } // a face lights both sides in the bake
            if ((tint == null || tint.Value == Color.white) && smoothness == null) return shared;
            string key = $"{room}|{thing}|{tint}|{smoothness}|{variant}";
            if (cache.TryGetValue(key, out Material m) && m != null) return m;
            string folder = $"{ArtFolder}/{room}";
            Directory.CreateDirectory(folder);
            string suffix = (tint.HasValue ? "" : "_gloss") + (string.IsNullOrEmpty(variant) ? "" : "_" + variant);
            string path = $"{folder}/M_{room}_{thing}{suffix}.mat";
            int n = 1;
            while (cache.Values.Any(x => x != null && AssetDatabase.GetAssetPath(x) == path)) path = $"{folder}/M_{room}_{thing}_{++n}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shared); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(shared);
            if (tint.HasValue) m.SetColor("_BaseColor", tint.Value);
            if (smoothness.HasValue) m.SetFloat("_Smoothness", smoothness.Value);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            cache[key] = m;
            return m;
        }

        public static Material LitColour(string name, Color c, float smoothness = 0.25f, float metallic = 0f)
        {
            string path = $"{LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material Emissive(string name, Color c, float strength)
        {
            string path = $"{LitFolder}/M_Act1_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", Color.black); // the panel shows its own light only, never the colour of a lamp near it
            m.SetColor("_EmissionColor", c * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; // URP drops _EMISSION without it (CLAUDE.md, T38)
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material GlassMaterial() => Glass();

        /// <summary>
        /// A ceiling that shows its own pattern in the dark (round 277 review: "a plain black ceiling"): the texture as a faint
        /// emission. The ward's black grid shows its lines; the box's white frames read white (H00 v3b, W02, P01).
        /// </summary>
        private static Material Glowing(string thing, string room, float strength)
        {
            Material m = Surface(thing, room, Color.white * 0.999f, null, "glow");
            m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", Color.white * strength);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Glass()
        {
            string path = $"{LitFolder}/M_Act1_hold_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            // Round 290 (Bruno: "the room visibly see-through", a touch of cold blue): a clear pane with a cold blue cast, premultiplied so the
            // gloss stays on it at a low alpha (it was dark grey at 0.16: it read as a dark wall).
            m.SetColor("_BaseColor", new Color(0.62f, 0.78f, 0.9f, 0.09f));
            m.SetFloat("_Smoothness", 0.96f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ── The shell ────────────────────────────────────────────────

        private static GameObject Face(GameObject parent, string name, Vector3 centre, Quaternion rotation, float width, float height, Material m, string thing, bool shadows = true)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent.transform, false);
            obj.transform.SetPositionAndRotation(centre, rotation);
            obj.isStatic = true;
            obj.AddComponent<MeshFilter>();
            MeshRenderer renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveGI = ReceiveGI.Lightmaps;
            RoomFace face = obj.AddComponent<RoomFace>();
            face.width = width;
            face.height = height;
            face.tileMetres = thing != null && Tiles.TryGetValue(thing, out float t) ? t : 2f;
            face.colliderDepth = 0f;
            face.Build();
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return obj;
        }

        private static GameObject Trim(GameObject parent, string name, Vector3 centre, Vector3 size, Material m)
        {
            GameObject obj = RoomKit.Box(parent, name, centre, size);
            Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.GetComponent<Renderer>().sharedMaterial = m;
            GameObjectUtility.SetStaticEditorFlags(obj, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            return obj;
        }

        private static readonly Quaternion FaceN = Quaternion.identity, FaceS = Quaternion.Euler(0f, 180f, 0f), FaceE = Quaternion.Euler(0f, 90f, 0f), FaceW = Quaternion.Euler(0f, -90f, 0f);

        /// <summary>The floor, the ceiling and the four walls of a room as faces; the shell boxes cast the shadows only.</summary>
        private static int Shell(DemoRoom r, RoomSpec s, Look look, GameObject surfaces, Dictionary<string, RoomSpec> all, HashSet<string> casings)
        {
            int count = 0;
            string id = s.Id;
            foreach (Renderer shell in r.Room.GetComponentsInChildren<Renderer>(true))
            {
                if (shell.transform.IsChildOf(surfaces.transform)) continue;
                string n = shell.name;
                if (n == "Floor" || n == "Ceiling" || n.StartsWith("Wall_") || n.StartsWith("Lintel_")) shell.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            const float w = DemoRoom.Wall * 0.5f, lift = 0.002f;
            if (look.GlassBox) GlassFloor(surfaces, s, Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white"));
            else Face(surfaces, "Face_Floor", new Vector3((s.X0 + s.X1) * 0.5f, lift, (s.Z0 + s.Z1) * 0.5f), Quaternion.LookRotation(Vector3.down, Vector3.forward), s.Width - DemoRoom.Wall, s.Depth - DemoRoom.Wall,
                Surface(look.Floor, id, look.FloorTint == Color.white ? (Color?)null : look.FloorTint), look.Floor, shadows: false);
            Material ceiling = look.GlassBox ? Glowing("white_panel", "Hold", 0.85f) : look.Ceiling == "ceiling_grid" ? Glowing("ceiling_grid", "Ward", 0.5f)
                : Surface(look.Ceiling, id, look.CeilingTint == Color.white ? (Color?)null : look.CeilingTint);
            Face(surfaces, "Face_Ceiling", new Vector3((s.X0 + s.X1) * 0.5f, s.Height - lift, (s.Z0 + s.Z1) * 0.5f), Quaternion.LookRotation(Vector3.up, Vector3.forward), s.Width - DemoRoom.Wall, s.Depth - DemoRoom.Wall,
                ceiling, look.Ceiling, shadows: false);
            count += 2;
            Material skirting = LitColour("skirting_black", new Color(0.05f, 0.05f, 0.055f), 0.5f);
            Material frame = Surface("painted_steel", "Shared", new Color(0.13f, 0.13f, 0.14f), null, "frame"); // dark: a cell camera over a doorway sees the casing at arm's length
            Material white = Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");
            Material chrome = Surface("chrome");
            Material glass = Glass();
            int colour = 0;
            foreach (char side in new[] { 'N', 'S', 'E', 'W' })
            {
                bool alongX = side == 'N' || side == 'S';
                float a0 = (alongX ? s.X0 : s.Z0) + w, a1 = (alongX ? s.X1 : s.Z1) - w;
                float line = side == 'N' ? s.Z1 - w - lift : side == 'S' ? s.Z0 + w + lift : side == 'E' ? s.X1 - w - lift : s.X0 + w + lift;
                Quaternion rot = side == 'N' ? FaceN : side == 'S' ? FaceS : side == 'E' ? FaceE : FaceW;
                Vector3 inward = side == 'N' ? Vector3.back : side == 'S' ? Vector3.forward : side == 'E' ? Vector3.left : Vector3.right;
                Vector3 At(float along, float y, float off = 0f) => alongX ? new Vector3(along, y, line) + inward * off : new Vector3(line, y, along) + inward * off;
                // The cuts of the side: doorways, and where another room stands behind the wall.
                List<Door> doors = s.Doors.Where(d => d.Side == side).OrderBy(d => d.At).ToList();
                var cuts = new SortedSet<float> { a0, a1 };
                foreach (Door d in doors) { cuts.Add(Mathf.Clamp(d.At - d.Width * 0.5f, a0, a1)); cuts.Add(Mathf.Clamp(d.At + d.Width * 0.5f, a0, a1)); }
                float wallLine = side == 'N' ? s.Z1 : side == 'S' ? s.Z0 : side == 'E' ? s.X1 : s.X0;
                var behind = new List<(float a, float b)>();
                foreach (RoomSpec o in all.Values)
                {
                    if (o.Id == id) continue;
                    bool touches = side == 'N' ? Mathf.Abs(o.Z0 - wallLine) < 0.01f : side == 'S' ? Mathf.Abs(o.Z1 - wallLine) < 0.01f : side == 'E' ? Mathf.Abs(o.X0 - wallLine) < 0.01f : Mathf.Abs(o.X1 - wallLine) < 0.01f;
                    if (!touches) continue;
                    float oa = alongX ? o.X0 : o.Z0, ob = alongX ? o.X1 : o.Z1;
                    if (ob <= a0 || oa >= a1) continue;
                    behind.Add((oa, ob));
                    cuts.Add(Mathf.Clamp(oa, a0, a1));
                    cuts.Add(Mathf.Clamp(ob, a0, a1));
                }
                float[] at = cuts.ToArray();
                for (int i = 0; i + 1 < at.Length; i++)
                {
                    float a = at[i], b = at[i + 1], mid = (a + b) * 0.5f, len = b - a;
                    if (len < 0.02f) continue;
                    Door gap = doors.FirstOrDefault(d => mid > d.At - d.Width * 0.5f && mid < d.At + d.Width * 0.5f);
                    string tag = $"{side}_{i:00}";
                    bool exterior = !behind.Any(p => mid > p.a && mid < p.b);
                    bool outside = look.GlassBox || (look.ClearOutside && exterior);
                    if (look.RailOutside && exterior && side != 'W')
                    {
                        // The landing faces the hall: no wall to see, a chrome rail (the wall box stays: she cannot fall).
                        Trim(surfaces, "Rail_Top_" + tag, At(mid, 1.05f, 0.05f), alongX ? new Vector3(len, 0.06f, 0.06f) : new Vector3(0.06f, 0.06f, len), chrome);
                        Trim(surfaces, "Rail_Mid_" + tag, At(mid, 0.55f, 0.05f), alongX ? new Vector3(len, 0.04f, 0.04f) : new Vector3(0.04f, 0.04f, len), chrome);
                        int stands = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                        for (int k = 0; k <= stands; k++) Trim(surfaces, $"Rail_Post_{tag}_{k}", At(a + len * k / stands, 0.53f, 0.05f), new Vector3(0.05f, 1.06f, 0.05f), chrome);
                        Trim(surfaces, "Kick_" + tag, At(mid, 0.06f, 0.05f), alongX ? new Vector3(len, 0.12f, 0.02f) : new Vector3(0.02f, 0.12f, len), chrome);
                        count++;
                        continue;
                    }
                    if (look.WindowOutside && exterior)
                    {
                        // The long lit window of the gallery over the hall (v3b): black panel under and over a band of glass.
                        Face(surfaces, "Face_Under_Window_" + tag, At(mid, 0.7f), rot, len, 1.4f, Surface(look.Wall, id), look.Wall);
                        GlorifiedBody.Editor.Destruction.GlassPanes.SealedWindow(Face(surfaces, "Window_" + tag, At(mid, 2.1f), rot, len, 1.4f, glass, null, shadows: false)); // round 492: on the window helper
                        Face(surfaces, "Face_Over_Window_" + tag, At(mid, (2.8f + s.Height) * 0.5f), rot, len, s.Height - 2.8f, Surface(look.Wall, id), look.Wall);
                        Trim(surfaces, "Window_Sill_" + tag, At(mid, 1.4f, 0.04f), alongX ? new Vector3(len, 0.05f, 0.1f) : new Vector3(0.1f, 0.05f, len), chrome);
                        int mullions = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
                        for (int k = 0; k <= mullions; k++) Trim(surfaces, $"Mullion_{tag}_{k}", At(a + len * k / mullions, 2.1f, 0.02f), new Vector3(0.05f, 1.4f, 0.05f), chrome);
                        count += 3;
                        continue;
                    }
                    if (gap != null)
                    {
                        // Over the doorway (or a window: also under it).
                        float top = string.IsNullOrEmpty(gap.To) && string.IsNullOrEmpty(gap.Flag) && !gap.Fire ? DemoRoom.DoorHeight : gap.Height;
                        if (s.Height - top > 0.02f)
                        {
                            Face(surfaces, "Face_Over_" + tag, At(mid, (top + s.Height) * 0.5f), rot, len, s.Height - top, Surface(look.Wall, id), look.Wall);
                            count++;
                        }
                        if (string.IsNullOrEmpty(gap.To) && string.IsNullOrEmpty(gap.Flag) && !gap.Fire) // the yard window of W9: its sill
                        {
                            Face(surfaces, "Face_Under_" + tag, At(mid, 0.45f), rot, len, 0.9f, Surface(look.Wall, id), look.Wall);
                            count++;
                        }
                        continue;
                    }
                    if (outside)
                    {
                        // The clear wall of the box: glass in white steel frames, a white plinth and a head rail.
                        GlorifiedBody.Editor.Destruction.GlassPanes.HoldGlass(Face(surfaces, "Glass_" + tag, At(mid, s.Height * 0.5f), rot, len, s.Height, glass, null, shadows: false)); // round 492
                        Trim(surfaces, "Plinth_" + tag, At(mid, 0.1f, 0.02f), alongX ? new Vector3(len, 0.2f, 0.06f) : new Vector3(0.06f, 0.2f, len), white);
                        Trim(surfaces, "Head_" + tag, At(mid, s.Height - 0.08f, 0.02f), alongX ? new Vector3(len, 0.16f, 0.06f) : new Vector3(0.06f, 0.16f, len), white);
                        int posts = Mathf.Max(1, Mathf.RoundToInt(len / 1.5f));
                        for (int k = 0; k <= posts; k++)
                        {
                            float p = a + len * k / posts;
                            Trim(surfaces, $"Post_{tag}_{k}", At(p, s.Height * 0.5f, 0.02f), new Vector3(0.05f, s.Height, 0.05f), white);
                        }
                        count++;
                        continue;
                    }
                    Material wallMaterial = id == "W14" ? Surface("painted_plaster", "W14", DayRoomColours[colour % DayRoomColours.Length], null, "colour" + (colour++ % DayRoomColours.Length)) : Surface(look.Wall, id, look.WallTint == Color.white ? (Color?)null : look.WallTint, id == "H9" ? 0.8f : (float?)null);
                    Face(surfaces, "Face_Wall_" + tag, At(mid, s.Height * 0.5f), rot, len, s.Height, wallMaterial, look.Wall);
                    Face(surfaces, "Skirting_" + tag, At(mid, 0.06f, 0.006f), rot, len, 0.12f, skirting, null, shadows: false);
                    if (look.Rails && len > 1f) Trim(surfaces, "Rail_" + tag, At(mid, 0.92f, 0.07f), alongX ? new Vector3(len - 0.2f, 0.06f, 0.05f) : new Vector3(0.05f, 0.06f, len - 0.2f), chrome);
                    count += 2;
                }
                // The casings of the doorways (once for the two rooms of a doorway): painted steel, chrome in the box.
                foreach (Door d in doors)
                {
                    Vector3 mouth = side == 'N' ? new Vector3(d.At, 0f, s.Z1) : side == 'S' ? new Vector3(d.At, 0f, s.Z0) : side == 'E' ? new Vector3(s.X1, 0f, d.At) : new Vector3(s.X0, 0f, d.At);
                    string key = $"{mouth.x:0.00}|{mouth.z:0.00}";
                    if (!casings.Add(key)) continue;
                    bool window = string.IsNullOrEmpty(d.To) && string.IsNullOrEmpty(d.Flag) && !d.Fire;
                    float top = window ? DemoRoom.DoorHeight : d.Height, bottom = window ? 0.9f : 0f;
                    Material m = id.StartsWith("H") && id != "H9" && id != "H6" && id != "H7" ? white : id.StartsWith("W") ? chrome : frame; // the ward: steel frames in chrome (P01, round 277)
                    Vector3 across = alongX ? Vector3.right : Vector3.forward;
                    Vector3 depth = alongX ? new Vector3(0f, 0f, DemoRoom.Wall + 0.06f) : new Vector3(DemoRoom.Wall + 0.06f, 0f, 0f);
                    Vector3 post = Abs(across * 0.08f) + Vector3.up * (top - bottom) + depth;
                    Trim(surfaces, $"Casing_{side}_{d.At:0.0}_L", mouth - across * (d.Width * 0.5f + 0.04f) + Vector3.up * (bottom + top) * 0.5f, post, m);
                    Trim(surfaces, $"Casing_{side}_{d.At:0.0}_R", mouth + across * (d.Width * 0.5f + 0.04f) + Vector3.up * (bottom + top) * 0.5f, post, m);
                    Trim(surfaces, $"Casing_{side}_{d.At:0.0}_Head", mouth + Vector3.up * (top + 0.04f), Abs(across * (d.Width + 0.16f)) + Vector3.up * 0.08f + depth, m);
                    if (window) Trim(surfaces, $"Casing_{side}_{d.At:0.0}_Sill", mouth + Vector3.up * (bottom - 0.03f), Abs(across * (d.Width + 0.16f)) + Vector3.up * 0.06f + depth, m);
                    count += 3;
                }
            }
            return count;
        }

        /// <summary>
        /// The floor of the glass box (round 277: "Hold rooms are fully glass, the ground and walls"): a clear pane she walks on
        /// (the floor box under it keeps the collider), a white steel grid every 1.5 m, the black hall below.
        /// </summary>
        private static void GlassFloor(GameObject surfaces, RoomSpec s, Material white)
        {
            GlorifiedBody.Editor.Destruction.GlassPanes.HoldGlass(Face(surfaces, "Glass_Floor", new Vector3((s.X0 + s.X1) * 0.5f, 0.003f, (s.Z0 + s.Z1) * 0.5f), Quaternion.LookRotation(Vector3.down, Vector3.forward), s.Width - DemoRoom.Wall, s.Depth - DemoRoom.Wall, FloorGlass(), null, shadows: false)); // round 492
            int nx = Mathf.Max(1, Mathf.RoundToInt(s.Width / 1.5f)), nz = Mathf.Max(1, Mathf.RoundToInt(s.Depth / 1.5f));
            for (int i = 1; i < nx; i++) Trim(surfaces, $"Floor_Frame_X_{i}", new Vector3(s.X0 + s.Width * i / nx, 0.01f, (s.Z0 + s.Z1) * 0.5f), new Vector3(0.06f, 0.02f, s.Depth - DemoRoom.Wall), white);
            for (int j = 1; j < nz; j++) Trim(surfaces, $"Floor_Frame_Z_{j}", new Vector3((s.X0 + s.X1) * 0.5f, 0.01f, s.Z0 + s.Depth * j / nz), new Vector3(s.Width - DemoRoom.Wall, 0.02f, 0.06f), white);
            // The deep white beams of the box's floor frame, under it, seen from the hall.
            Trim(surfaces, "Floor_Beam_S", new Vector3((s.X0 + s.X1) * 0.5f, -0.15f, s.Z0), new Vector3(s.Width + DemoRoom.Wall, 0.3f, DemoRoom.Wall), white);
            Trim(surfaces, "Floor_Beam_N", new Vector3((s.X0 + s.X1) * 0.5f, -0.15f, s.Z1), new Vector3(s.Width + DemoRoom.Wall, 0.3f, DemoRoom.Wall), white);
            Trim(surfaces, "Floor_Beam_W", new Vector3(s.X0, -0.15f, (s.Z0 + s.Z1) * 0.5f), new Vector3(DemoRoom.Wall, 0.3f, s.Depth), white);
            Trim(surfaces, "Floor_Beam_E", new Vector3(s.X1, -0.15f, (s.Z0 + s.Z1) * 0.5f), new Vector3(DemoRoom.Wall, 0.3f, s.Depth), white);
        }

        private static Material FloorGlass()
        {
            string path = $"{LitFolder}/M_Act1_hold_floor_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Glass()); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(Glass());
            m.SetColor("_BaseColor", new Color(0.7f, 0.82f, 0.9f, 0.32f)); // round 290: clearer, cold blue: the hall shows through the floor (it was milky, 0.55)
            m.SetFloat("_Smoothness", 0.8f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The tube HT: its deck (shown by EXTEND, as in the greybox) in steel grating, a clear ribbed plastic shell over it, the ribs white.</summary>
        private static int Tube(DemoRoom r, RoomSpec s, GameObject surfaces)
        {
            Transform gate = r.Story.transform.Find("Gate_Tube");
            if (gate == null) return 0;
            Transform floor = gate.Find("Tube_Floor");
            if (floor != null)
            {
                floor.GetComponent<Renderer>().sharedMaterial = Surface("safety_floor", "HT", new Color(0.66f, 0.74f, 0.8f)); // round 399: no grating on the deck
                floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
            }
            foreach (Transform c in r.Room.transform)
                if (c.name == "Ceiling" && c.GetComponent<Renderer>() != null) c.GetComponent<Renderer>().enabled = false; // the hall's dark over the tube
            Material sheet = Surface("plastic_sheeting");
            Material rib = Surface("painted_steel", "Shared", new Color(0.93f, 0.94f, 0.95f), null, "white");
            float cx = (s.X0 + s.X1) * 0.5f, cz = (s.Z0 + s.Z1) * 0.5f, len = s.X1 - s.X0, half = (s.Z1 - s.Z0) * 0.5f, h = s.Height - 0.08f; // over the cell cameras (2.75 m): they look from inside the tube
            GameObject shell = new GameObject("Tube_Shell");
            shell.transform.SetParent(gate, false);
            Face(shell, "Tube_Side_N", new Vector3(cx, h * 0.5f, cz + half), FaceS, len, h, sheet, "plastic_sheeting", shadows: false);
            Face(shell, "Tube_Side_S", new Vector3(cx, h * 0.5f, cz - half), FaceN, len, h, sheet, "plastic_sheeting", shadows: false);
            Face(shell, "Tube_Top", new Vector3(cx, h, cz), Quaternion.LookRotation(Vector3.up, Vector3.forward), len, half * 2f, sheet, "plastic_sheeting", shadows: false);
            for (float x = s.X0 + 0.4f; x < s.X1; x += 0.9f)
            {
                Trim(shell, $"Ring_{x:0.0}_N", new Vector3(x, h * 0.5f, cz + half - 0.02f), new Vector3(0.05f, h, 0.04f), rib);
                Trim(shell, $"Ring_{x:0.0}_S", new Vector3(x, h * 0.5f, cz - half + 0.02f), new Vector3(0.05f, h, 0.04f), rib);
                Trim(shell, $"Ring_{x:0.0}_T", new Vector3(x, h - 0.02f, cz), new Vector3(0.05f, 0.04f, half * 2f), rib);
            }
            foreach (Transform t in shell.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false; // it comes and goes with EXTEND
            // Three dim lamps along the tube's top, shown with it.
            for (int k = 0; k < 3; k++)
            {
                Light l = LookTestSetup.Spot(shell, $"Tube_Lamp_{k}", new Vector3(Mathf.Lerp(s.X0, s.X1, (k + 0.5f) / 3f), h - 0.1f, cz), Quaternion.Euler(90f, 0f, 0f), HoldWhite, 6f, 120f, 5f);
                l.lightmapBakeType = LightmapBakeType.Realtime; // it comes and goes: no bounce baked from it
                Medium(l);
            }
            return 3;
        }

        // ── The greybox things, lit ──────────────────────────────────

        /// <summary>
        /// The greybox things keep their colour, lit now (an unlit box in the light of the spots read as a hole). The ones that
        /// shine stay unlit: the lamps, the screens, the readers, the flames, the signs, the glass, the hall.
        /// </summary>
        private static int Relight(GameObject root)
        {
            string[] shine = { "alarm", "crt", "screen", "terminal", "reader", "lamp", "flame", "hall_", "glass", "pane", "mirror", "sign", "warning", "drain_line", "filter" };
            int count = 0;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || m.shader == null || m.shader.name != ItemAssets.UnlitShaderName) continue;
                    string name = m.name.Replace("GB_Unlit_", "");
                    if (!name.StartsWith("demo_") || shine.Any(k => name.Contains(k))) continue;
                    if (m.GetFloat("_Surface") > 0.5f) continue; // a see-through pane
                    Color c = m.GetColor("_BaseColor");
                    mats[i] = Textured(name.Substring(5), c);
                    changed = true;
                    count++;
                }
                if (changed) r.sharedMaterials = mats;
            }
            return count;
        }

        /// <summary>
        /// Round 281 ("apply all of the props and textures"): no flat colour is left on a greybox thing. Each greybox colour
        /// becomes a T52 texture with that colour as its tint: steel and chrome things the brushed chrome, wood the walnut, the
        /// planters the cast concrete, the toys and the rest the painted steel (it reads as paint on any shape). One material for
        /// each colour, `Art/Rooms/Shared/M_Shared_<thing>_<colour>.mat`.
        /// </summary>
        private static Material Textured(string name, Color c)
        {
            string thing = name.Contains("chrome") || name.Contains("steel") || name.Contains("cable") || name.Contains("rib") ? "chrome"
                : name.Contains("wood") || name.Contains("desk") || name.Contains("pinboard") ? "wood_veneer"
                : name.Contains("planter") ? "panel_concrete"
                : name.Contains("mat") ? "foam_mats"
                : "painted_steel";
            Color tint = thing == "chrome" ? Color.Lerp(Color.white, c, 0.3f) : new Color(Mathf.Clamp01(c.r * 1.15f), Mathf.Clamp01(c.g * 1.15f), Mathf.Clamp01(c.b * 1.15f), 1f);
            return Surface(thing, "Shared", tint, null, ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant());
        }

        // ── Props ────────────────────────────────────────────────────

        /// <summary>The greybox prop types (the name before its last tags) that have a fitting stock model, and the model.</summary>
        private static readonly Dictionary<string, string> Models = new Dictionary<string, string>
        {
            { "Bed", "hospital_bed" }, { "Treatment_Bed", "hospital_bed" }, { "Gurney", "gurney" },
            { "Chair", "office_chair" }, { "Empty_Chair", "office_chair" },
            { "Filing", "file_cabinet" }, { "Kettle", "kettle" }, { "Fridge", "fridge" }, { "Bin", "office_bin" },
            { "Shelves", "steel_shelves" }, { "Linen_Shelf", "steel_shelves" }, { "Rack", "steel_shelves" },
            { "Whiteboard", "whiteboard" }, { "Monitor_Cart", "medical_cart" }, { "Dressing_Cart", "medical_cart" }, { "Cart", "medical_cart" },
            { "Supply_Cart", "medical_cart" }, { "Laundry_Cart", "medical_cart" }, { "Steel_Tray", "medical_cart" },
            { "Drug_Cabinet", "drug_cabinet" }, { "Privacy_Screen", "privacy_screen" }, { "Camera_Tripod", "camera_tripod" },
            { "Wall_Phone", "wall_phone" }, { "Printer", "floor_copier" }, { "Surgery_Table", "exam_table" },
            { "Gown_Rack", "clothes_rack" }, { "Scrub_Sink", "sink" }, { "Shower", "shower_head" }, { "Box_C", "archive_boxes" },
            { "Locker", "lockers" }, { "Monitor_Wall", "monitor" }, { "Counter_Monitors", "monitor" },
            { "Booth_Monitors", "monitor" }, { "Pinboard", "corkboard" }, { "Box", "archive_boxes" }, { "Box_A", "plastic_crate" }, { "Box_B", "plastic_crate" }, { "Key_Cabinet", "drug_cabinet" },
            { "Dummy_Rack", "steel_shelves" }, { "Drain_Cart", "iv_stand" }, { "Supply", "medical_cart" }, { "Desk_Phone", "desk_phone" },
            // Round 287 (Bruno: "these objects were meant to be resized, not replaced"): each keeps its stock model, at one even scale
            // to a real size (EvenScale). One thing is built (Act1Primitives): the W14 child's low table (Bruno kept it, round 287).
            // The W9 desk lamp is the stock P98e (round 288).
            // Round 289: the plain desk P99d (1.40 x 0.60 x 0.76 m) where the cubicle does not fit; H9 keeps the cubicle (ModelFor).
            { "Desk", "plain_desk" }, { "Desk_A", "plain_desk" }, { "Desk_B", "plain_desk" }, { "Terminal_Desk", "plain_desk" }, { "Booth_Console", "plain_desk" },
            { "Table", "restaurant_table" }, { "Low_Table", Prim + "low_table" }, { "TV_Table", "plain_desk" }, // round 290: the TV on a plain table, not a round table with a cloth
            { "Counter", "prep_table" }, { "Console_Row", "prep_table" }, { "Tube_Console", "server_rack" },
            { "Small_Chair", "school_chair" }, { "Spare_Small_Chair", "school_chair" }, { "Sink", "sink" }, { "Cot", "mattress" },
            { "Radio", "radio" }, { "Radio_Antenna", null }, { "Desk_Lamp_Base", "desk_lamp" }, { "Padded_Dummy", "padded_dummy" },
            { "Kettle_Shelf", "steel_shelves" },
            // Round 295: the rooms below the stair (the level manifest: "box; model ready"). Each stock model at its true size (round 286).
            { "Planter", "planter" }, { "Altar", "chapel_altar" }, { "Waiting_Chairs", "waiting_seats" }, { "Corkboard", "corkboard" }, { "Lockers", "lockers" },
            { "Monitor", "monitor" }, { "Clerk_Monitor", "monitor" }, { "Copier", "floor_copier" }, { "Security_Chair", "office_chair" },
            { "Server_Rack", "server_rack" }, { "Halon_Cylinder", "gas_cylinder" }, { "Archive_Boxes", "archive_boxes" },
            { "Banquette", "banquette" }, { "Dining_Table", "restaurant_table" }, { "Table_Side", "restaurant_table" }, { "Host_Stand", "host_stand" },
            { "Range", "range" }, { "Pass", "prep_table" }, { "Office_Desk", "plain_desk" }, { "Hot_Counter", "prep_table" }, { "Side_Counter", "prep_table" },
            { "Desktop_Tree", "desktop_tree" }, { "Foil_Tray", "foil_tray" }, { "Pizza_Boxes", "pizza_box" }, { "Flip_Chart", "flip_chart" },
            { "Cement_Mixer", "cement_mixer" }, { "Ladder", "step_ladder" }, { "Work_Light", "work_light" }, { "Pallet", "pallet" }, { "Bucket", "mop_bucket" },
            { "Booth", "toll_booth" }, { "Till", "till" }, { "Lamp_Base", "banker_lamp" }, { "Trolley", "medical_cart" }, { "Car_On_Lift", "car_hatchback" },
            { "Car_Human", "gt_coupe" },
        };

        /// <summary>The mark of a thing built from primitives (Act1Primitives), not a stock model.</summary>
        public const string Prim = "prim:";

        /// <summary>
        /// The true sizes (round 286): for each stock model and each built thing, what it is in the real world and the height it
        /// must have (metres), checked against Lucy (1.70 m). Act1Art logs each placed prop against this table (act1_sizes.tsv).
        /// </summary>
        public static readonly Dictionary<string, (string what, float min, float max)> RealSizes = new Dictionary<string, (string, float, float)>
        {
            { "office_desk", ("cubicle desk: the desk top at 0.75 m, the panels 1.8 m", 1.7f, 1.9f) },
            { "plain_desk", ("office desk: the top at 0.75 m", 0.72f, 0.78f) },
            { "restaurant_table", ("round table with a cloth: the top at 0.75 m", 0.72f, 0.8f) },
            { "child_school_chair", ("child's chair (the school chair at child size): 0.55 to 0.65 m, the seat 0.28 m", 0.55f, 0.65f) },
            { "floor_drug_cabinet", ("floor drug cabinet: 0.8 to 1.0 m", 0.8f, 1.0f) },
            { "console_cabinet", ("control cabinet (the rack block at console size): 0.9 to 1.1 m", 0.9f, 1.1f) },
            { "radio", ("handheld radio with its antenna: 0.5 to 0.7 m", 0.5f, 0.7f) },
            { Prim + "low_table", ("child's low table: 0.45 to 0.55 m", 0.4f, 0.6f) },
            { Prim + "wall_basin", ("wall basin (round 303): the rim at 0.85 m, the trap under it from 0.4 m, the tap to 0.97 m", 0.5f, 0.65f) },
            { "monitor_wall", ("a wall of monitors, 2 rows of 0.45 m", 0.85f, 1.0f) },
            { "beanbag_a", ("beanbag: 0.7 to 0.9 m", 0.7f, 0.9f) }, { "beanbag_b", ("beanbag: 0.7 to 0.9 m", 0.7f, 0.9f) },
            { "fern_a", ("fern in a low pot: 0.2 to 0.5 m", 0.2f, 0.5f) }, { "fern_b", ("fern in a low pot: 0.2 to 0.5 m", 0.2f, 0.5f) }, { "fern_c", ("fern in a low pot: 0.2 to 0.5 m", 0.2f, 0.5f) },
            { "desktop_computer", ("desktop computer with its screen: 0.4 to 0.5 m", 0.38f, 0.55f) },
            { "desk_lamp", ("desk lamp: 0.35 to 0.55 m", 0.35f, 0.55f) },
            { "banker_lamp", ("desk lamp: 0.35 to 0.55 m", 0.35f, 0.55f) },
            { "hospital_bed", ("hospital bed: the deck at 0.55 m, the rails to 0.9 m", 0.75f, 0.95f) },
            { "gurney", ("transfer gurney: the deck at 0.8 m", 0.8f, 1.3f) },
            { "office_chair", ("office chair: the seat at 0.46 m, 0.95 m high", 0.85f, 1.1f) },
            { "school_chair", ("stacking chair: the seat at 0.46 m", 0.8f, 1.05f) },
            { "file_cabinet", ("filing cabinet: 1.0 to 1.4 m", 1.0f, 1.4f) },
            { "kettle", ("kettle: 0.2 to 0.3 m", 0.18f, 0.3f) },
            { "fridge", ("fridge: 1.6 to 1.9 m", 1.6f, 1.9f) },
            { "office_bin", ("waste bin: 0.3 to 0.5 m", 0.3f, 0.5f) },
            { "steel_shelves", ("steel shelving: 1.8 to 2.2 m", 1.8f, 2.2f) },
            { "whiteboard", ("whiteboard: the board 0.6 to 1.2 m high", 0.6f, 1.2f) },
            { "medical_cart", ("medical cart: 0.85 to 1.0 m", 0.85f, 1.0f) },
            { "drug_cabinet", ("wall drug cabinet: 0.5 to 0.8 m", 0.5f, 0.8f) },
            { "privacy_screen", ("folding privacy screen: 1.6 to 1.9 m", 1.6f, 1.9f) },
            { "camera_tripod", ("camera on a tripod: 1.4 to 1.8 m", 1.4f, 1.8f) },
            { "wall_phone", ("wall phone: 0.2 to 0.4 m", 0.2f, 0.4f) },
            { "floor_copier", ("floor copier: 0.9 to 1.25 m", 0.9f, 1.25f) },
            { "exam_table", ("exam table: the deck at 0.8 m, the back rest up", 0.75f, 1.4f) },
            { "clothes_rack", ("clothes rack: 1.5 to 1.8 m", 1.5f, 1.8f) },
            { "sink", ("scrub sink counter: the rim at 0.88 m, the taps to 1.3 m", 1.2f, 1.35f) },
            { "shower_head", ("shower rail: 1.9 to 2.2 m", 1.9f, 2.2f) },
            { "archive_boxes", ("a pile of archive boxes: under 1.0 m", 0.3f, 1.0f) },
            { "lockers", ("a bank of staff lockers: 1.8 m", 1.75f, 1.95f) },
            { "monitor", ("computer monitor: 0.35 to 0.5 m", 0.35f, 0.5f) },
            { "corkboard", ("cork board: 0.6 to 1.0 m", 0.6f, 1.0f) },
            { "plastic_crate", ("plastic crate: 0.2 to 0.35 m", 0.2f, 0.35f) },
            { "prep_table", ("steel work bench: 0.85 to 0.95 m", 0.85f, 0.95f) },
            { "iv_stand", ("IV stand: 1.8 to 2.1 m", 1.8f, 2.1f) },
            { "waiting_seats", ("waiting seats: the seat at 0.45 m, the back to 0.85 m", 0.75f, 0.9f) },
            { "desk_phone", ("desk phone: 0.04 to 0.12 m", 0.03f, 0.12f) },
            { "mattress", ("cot mattress: 0.12 to 0.2 m", 0.12f, 0.2f) },
            { "padded_dummy", ("free-standing boxing dummy (round 290): an adult bust, the shoulders 0.45 m, the head top at 1.75 m on its stand", 1.7f, 1.8f) },
            { "shower_chair", ("shower chair with a back: 0.85 to 1.1 m", 0.8f, 1.15f) },
            { "hand_shower", ("hand shower on a hose: about 1 m", 0.8f, 1.1f) },
            { "cctv_camera", ("CCTV camera: 0.2 to 0.3 m", 0.15f, 0.35f) },
            // The T51 round 12 picks (round 293, for the walk of round 290).
            { "staff_table", ("staff table: the top at 0.75 m", 0.72f, 0.78f) },
            { "cot_frame", ("cot frame (P103f at its 1.9 m length): 0.9 m high", 0.85f, 0.95f) },
            { "cryo_pod", ("cryo pod: 2.3 to 2.6 m", 2.3f, 2.6f) },
            { "blood_freezer", ("lab freezer: 1.9 to 2.1 m", 1.9f, 2.1f) },
            { "sample_shelf_blue", ("sample rack: 1.1 to 1.3 m", 1.1f, 1.3f) },
            { "sample_shelf_steel", ("steel rack: 2.0 to 2.2 m", 2.0f, 2.2f) },
            { "control_console", ("control console desk: 0.85 to 1.0 m", 0.85f, 1.0f) },
            { "guard_station", ("guard station with its monitor: 1.4 to 1.5 m", 1.4f, 1.5f) },
            { "save_machine", ("save machine (T54): 1.1 m", 1.0f, 1.3f) },
            // Round 295: the rooms below the stair.
            { "planter", ("planter with a trimmed tree (T54): 1.2 to 2.2 m", 1.2f, 2.2f) },
            { "chapel_altar", ("altar block on its round steps (T54): 0.9 to 1.3 m", 0.9f, 1.3f) },
            { "banquette", ("restaurant banquette: the back 0.9 to 1.2 m", 0.85f, 1.25f) },
            { "host_stand", ("host stand: 1.1 to 1.3 m", 1.05f, 1.3f) },
            { "range", ("kitchen range: 0.85 to 1.6 m with its hood rail", 0.85f, 1.6f) },
            { "conference_table", ("conference table: the top at 0.75 m", 0.72f, 0.8f) },
            { "cafeteria_table", ("cafeteria table: the top at 0.75 m", 0.72f, 0.8f) },
            { "step_ladder", ("step ladder: 1.5 to 2.2 m", 1.4f, 2.2f) },
            { "work_light", ("work light on a stand: 1.2 to 2.0 m", 1.0f, 2.1f) },
            { "cement_mixer", ("cement mixer: 1.2 to 1.6 m", 1.1f, 1.6f) },
            { "toll_booth", ("toll booth: 2.4 to 3.0 m", 2.3f, 3.1f) },
            { "gt_coupe", ("sports coupe: 1.2 to 1.4 m", 1.15f, 1.45f) },
            { "car_sedan", ("sedan: 1.4 to 1.5 m", 1.35f, 1.55f) }, { "car_wagon", ("estate car: 1.4 to 1.6 m", 1.35f, 1.6f) },
            { "car_hatchback", ("hatchback: 1.4 to 1.55 m", 1.35f, 1.6f) }, { "car_compact", ("compact car: 1.4 to 1.6 m", 1.35f, 1.65f) },
            { "car_suv", ("SUV: 1.6 to 1.9 m", 1.55f, 1.95f) },
            { "shop_shelf", ("shop shelf: 1.4 to 2.0 m", 1.3f, 2.0f) },
            { "till", ("till on a counter: 0.2 to 0.45 m", 0.15f, 0.5f) },
            { "gas_cylinder", ("gas cylinder: 1.2 to 1.7 m", 1.1f, 1.7f) },
            { "server_rack", ("server rack: 1.8 to 2.2 m", 1.7f, 2.2f) },
            { "restraint_frame", ("restraint frame (T54): 1.8 m, Lucy 1.70 m in it", 1.75f, 2.0f) },
        };

        /// <summary>One line for each placed prop (room, object, thing, size, the real size, the verdict): act1_sizes.tsv in the run folder.</summary>
        public static readonly List<string> SizeLog = new List<string>();
        /// <summary>The props that a true size made move inside their room (clear of a doorway or a wall), and the props replaced or removed.</summary>
        public static readonly List<string> Moves = new List<string>(), Changes = new List<string>();

        private static string ModelFor(string id, string name, Vector3 size)
        {
            if (name == "Bench" || name.StartsWith("Bench_")) return size.y > 0.7f ? "prep_table" : "waiting_seats";
            if (id == "G10" && name == "Radio") return "broadcast_radio"; // round 593: the made broadcast radio, not the walkie-talkie
            if (id == "W15" && name.StartsWith("Chair_")) return "school_chair"; // the break room: stacking chairs at the table, not office chairs
            if (id == "W15" && name == "Table") return "staff_table"; // round 293: the staff table P102a (a spartan staff kitchen), not the tablecloth table
            if (name == "Shelf") return "steel_shelves";
            if (id == "H9" && name == "Desk") return "office_desk"; // round 289: H9 keeps the cubicle at its true size (round 287)
            if (id == "W16" && name.StartsWith("Rack_")) return "sample_shelf_steel"; // round 293: the steel rack P106c in the cold room
            if (id == "H7" && name == "Console_Row") return "control_console"; // round 293: the console P108b under the viewing window // round 289: H9 keeps the cubicle at its true size (round 287)
            if (id == "W9" && (name == "Desk_Lamp_Arm" || name == "Desk_Lamp_Shade")) return null; // the lamp is built whole at its base
            // Round 295: the rooms below the stair.
            if (id == "G12" && (name.StartsWith("Lamp_Post") || name.StartsWith("Lamp_Shade"))) return null; // the banker's lamp P98b is whole at its base
            if ((id == "G10" || id == "G11") && name.StartsWith("Chair")) return "school_chair"; // the staff rooms: stacking chairs
            if (id == "G10" && name.StartsWith("Table")) return "cafeteria_table";
            if (id == "G11" && name == "Table") return "cafeteria_table";
            if (id == "G12" && name == "Table") return "conference_table";
            if (id == "G7" && name == "Screen_Program_Table") return "plain_desk";
            if (id == "G7" && name == "Table") return "cafeteria_table";
            if (id == "G9b" && name.StartsWith("Rack_")) return null; // round 399: 19 inch racks, built (Act1Rooms399); the supercomputers stand behind the glass
            if (id == "G9b" && name.StartsWith("PC_")) return "desktop_computer";
            if (id == "G18" && (name.StartsWith("Banquette_") || name.StartsWith("Table_Side_"))) return null; // round 399: built (Act1Rooms399.G18)
            if (id == "R1" && name.StartsWith("Shelf")) return "shop_shelf";
            // Round 303 (Bruno: "adjust the sinks and/or the room to make it look good"): the scrub sink P28a is a 1.82 m counter at its
            // true size and blocked the way between the stalls (round 287, rule 4). The toilets take a white wall basin at the size of
            // a real one (Act1Primitives.WallBasin); the break room G11 takes the P28a at its true size in a corner (Act1Lower).
            if ((id == "G6" || id == "G15") && name.StartsWith("Sink")) return Prim + "wall_basin";
            if (id == "B1" && name.StartsWith("Work_Light")) return null; // half sunk in the brain's walls: the fight's own lamps (BrainFight.workLights), no stand model
            if (id == "G13" && name == "Counter") return null; // the admissions counter: a built shape (no stock model fits, the manifest)
            if (id == "R1" && name == "Counter") return null; // the shop counter carries the till: a built shape
            if (id == "X1" && (name.StartsWith("Car_North") || name.StartsWith("Car_West")))
            {
                string[] cars = { "car_sedan", "car_wagon", "car_hatchback", "car_compact", "car_suv" };
                int k = 0;
                foreach (char ch in name) k = (k * 31 + ch) & 0x7fffffff;
                return cars[k % cars.Length]; // the rows of parked cars: the five stock cars, mixed
            }
            // The parts of the H4 booth (the glass, the door, the console, the monitors: DemoHold) are not the R3 toll booth: the prefix
            // search gave each one the toll booth model at its true size, and its 3 m box filled the frame of Cam_H4_02 (round 300).
            if (name.StartsWith("Booth_")) return null;
            for (string type = name; ; type = type.Substring(0, type.LastIndexOf('_')))
            {
                if (Models.TryGetValue(type, out string thing)) return thing;
                if (type.LastIndexOf('_') <= 0) return null;
            }
        }

        private sealed class Support
        {
            public Rect Area; public float OldTop, NewTop; public Transform Self; public GameObject Built;
            /// <summary>A cubicle that moved: its things go onto its back desk run (Back: the point there at desk height; Along: the run's direction).</summary>
            public bool Moved; public Vector3 OldCentre, Back, Along; public float Yaw, RunHalf;
            /// <summary>A desk that moved or changed (round 289): its things move with it and stay on its top (TopRect, the top's area less 6 cm).</summary>
            public Vector3 Shift; public Rect TopRect; public bool Clamp;
        }

        private static int Props(DemoRoom r, string id, Dictionary<string, List<string>> missing)
        {
            int count = 0;
            var supports = new List<Support>();
            var done = new HashSet<Transform>();
            var placed = new List<(string name, Bounds b)>();
            List<Transform> children = r.Props.transform.Cast<Transform>().ToList();
            foreach (Transform t in children)
            {
                if (t.name.EndsWith("_Model") || done.Contains(t)) continue;
                if (id == "W9" && (t.name == "Desk_Lamp_Arm" || t.name == "Desk_Lamp_Shade"))
                {
                    t.GetComponent<Renderer>().enabled = false; // the greybox lamp parts: the lamp is built whole (Act1Primitives.DeskLamp)
                    continue;
                }
                GlorifiedBody.Destruction.Breakable breakable = t.GetComponent<GlorifiedBody.Destruction.Breakable>();
                Transform body = breakable != null ? t.Find("Intact/Body") : t;
                Renderer box = body != null ? body.GetComponent<Renderer>() : null;
                MeshFilter filter = body != null ? body.GetComponent<MeshFilter>() : null;
                if (box == null || filter == null || filter.sharedMesh == null || filter.sharedMesh.name != "Cube") continue;
                Vector3 size = body.lossyScale;
                if (Quaternion.Angle(body.rotation, Quaternion.identity) > 0.5f) continue;
                string thing = id == "W9" && t.name == "Counter" ? null : ModelFor(id, t.name, size); // the W9 counter is clad in tile (Act1Details)
                if (thing == null)
                {
                    if (size.y > 0.3f && size.x * size.z > 0.04f) Add(missing, id, Type(t.name));
                    continue;
                }
                Transform parent = breakable != null ? t.Find("Intact") : r.Props.transform;
                // A row of lockers (the boxes side by side): one run, filled with true-size banks.
                var members = new List<Transform> { t };
                Bounds area = box.bounds;
                if (thing == "lockers")
                    foreach (Transform o in children)
                    {
                        if (o == t || done.Contains(o) || ModelFor(id, o.name, o.lossyScale) != "lockers" || o.GetComponent<Renderer>() == null) continue;
                        Bounds ob = o.GetComponent<Renderer>().bounds;
                        bool sameRow = Mathf.Abs(ob.center.z - area.center.z) < 0.1f && ob.min.x < area.max.x + 0.15f && ob.max.x > area.min.x - 0.15f
                                    || Mathf.Abs(ob.center.x - area.center.x) < 0.1f && ob.min.z < area.max.z + 0.15f && ob.max.z > area.min.z - 0.15f;
                        if (!sameRow) continue;
                        members.Add(o);
                        area.Encapsulate(ob);
                    }
                foreach (Transform m in members) done.Add(m);
                float k = thing.StartsWith(Prim) ? 1f : EvenScale(thing, t.name, area);
                GameObject model = thing.StartsWith(Prim) ? Build(thing.Substring(Prim.Length), id, t.name, area, r, parent)
                    : thing == "padded_dummy" ? Dummy(parent, t.name + "_Model", new Vector3(area.center.x, area.min.y, area.center.z), Yaw(r, area, new Vector3(0.6f, 1f, 0.6f), t.name, false))
                    : Place(thing, area, r, parent, t.name + "_Model", k);
                if (model == null) { Add(missing, id, Type(t.name) + " (" + thing + " not built)"); continue; }
                Bounds nb = RowBounds(model);
                Vector3 shift = Vector3.zero;
                float turned = 0f;
                bool keepBox = false;
                if (thing == "office_desk")
                {
                    bool good;
                    (shift, turned, good) = BestSpot(r, t.name, model, body, nb);
                    if (!good)
                    {
                        // No clear place: it stands at its box (inside the walls), and its collider stays the greybox desk box (for Bruno).
                        keepBox = true;
                        shift = Settle(r.Spec, area, nb, t.name, thing);
                        if (shift != Vector3.zero) MoveAll(model, shift);
                    }
                    nb = RowBounds(model);
                }
                else if (thing == Prim + "wall_basin") { } // built on the wall face at the box (Build): no settle against the box, which stood 5 cm into the wall in G15
                else
                {
                    shift = Settle(r.Spec, area, nb, t.name, thing);
                    bool floorThing = nb.min.y < area.min.y + 0.1f && area.min.y < 0.1f && !WallThings.Contains(thing) && thing != "monitor";
                    if (floorThing) shift += Apart(r.Spec, placed, Shifted(nb, shift), t.name, thing); // only floor props push each other
                    if (shift != Vector3.zero)
                    {
                        MoveAll(model, shift);
                        nb.center += shift;
                    }
                }
                if (nb.size.x * nb.size.z > 0.8f && nb.min.y < area.min.y + 0.1f && area.min.y < 0.1f && !WallThings.Contains(thing) && thing != "monitor") placed.Add((t.name, keepBox ? area : nb)); // a desk on its old box counts as the box
                if (t.name == "Tube_Console") ButtonOnFront(r, nb);
                foreach (Transform m in members)
                {
                    Transform mb = m == t ? body : m;
                    mb.GetComponent<Renderer>().enabled = false; // the box keeps its collider and its part: the model shows
                    Bounds own = keepBox ? area : members.Count > 1 ? Clip(nb, mb.GetComponent<Renderer>().bounds) : Solid(thing, nb, area, r.Spec);
                    Fit(mb, own);
                }
                Check(id, t.name, thing, nb, k);
                float top = TopOf(thing, nb, area);
                if (keepBox) top = area.max.y; // the things on it stay as they were
                if (!float.IsNaN(top) && (Mathf.Abs(top - area.max.y) > 0.02f || shift != Vector3.zero || thing == "plain_desk"))
                {
                    var sup = new Support { Area = new Rect(area.min.x - 0.05f, area.min.z - 0.05f, area.size.x + 0.1f, area.size.z + 0.1f), OldTop = area.max.y, NewTop = top, Self = t, Built = model,
                        Shift = new Vector3(shift.x, 0f, shift.z), Clamp = thing == "plain_desk", TopRect = new Rect(nb.min.x + 0.06f, nb.min.z + 0.06f, nb.size.x - 0.12f, nb.size.z - 0.12f) };
                    if (thing == "office_desk" && !keepBox && (shift != Vector3.zero || turned != 0f))
                    {
                        Vector3 front = model.transform.rotation * Vector3.forward;
                        Vector3 side = Vector3.Cross(Vector3.up, front);
                        float depth = Mathf.Abs(Vector3.Dot(nb.size, new Vector3(Mathf.Abs(front.x), 0f, Mathf.Abs(front.z))));
                        float width = Mathf.Abs(Vector3.Dot(nb.size, new Vector3(Mathf.Abs(side.x), 0f, Mathf.Abs(side.z))));
                        sup.Moved = true; sup.OldCentre = area.center; sup.Yaw = turned; sup.Along = side; sup.RunHalf = width * 0.5f - 0.35f;
                        sup.Back = new Vector3(nb.center.x, top, nb.center.z) - front * (depth * 0.5f - 0.38f); // the desk run along the back panel
                    }
                    supports.Add(sup);
                }
                count++;
            }
            Rest(r, id, supports);
            return count;
        }

        /// <summary>
        /// The height of the flat top that things stand on, or NaN for a thing with no flat top (a bed's deck lies under its rails,
        /// the exam table's back rest stands up, a chair, a screen): only a flat top carries a chart, a radio or a recorder.
        /// </summary>
        private static float TopOf(string thing, Bounds b, Bounds box)
        {
            switch (thing)
            {
                case "office_desk": return b.min.y + 0.75f; // the cubicle's desk top (T51 P6c note)
                case "plain_desk": return b.max.y;
                case "staff_table": return b.max.y;
                case "restaurant_table": return b.max.y;
                case "drug_cabinet": return b.max.y < 1.05f ? b.max.y : float.NaN; // a floor cabinet (H4): the pill on its top
                case Prim + "low_table": return b.max.y;
                case "prep_table": case "floor_copier": case "medical_cart": case "plastic_crate": case "archive_boxes": case "file_cabinet": case "fridge": return b.max.y;
                default: return float.NaN;
            }
        }

        /// <summary>The solid height of a planter's pot over the floor (round 386).</summary>
        public const float PotHeight = 1.1f;

        /// <summary>
        /// The solid part of a thing, where it is less than what shows: a shower rail and a whiteboard are solid only on their wall
        /// (0.12 m: she walks under the shower head and the board's tray), and the padded dummy is solid in its torso and base (the
        /// greybox box, 0.5 x 1.7 x 0.4 m: the padded bust is soft). Else all of it.
        /// </summary>
        private static Bounds Solid(string thing, Bounds shown, Bounds box, RoomSpec s)
        {
            if (thing == "padded_dummy") return box; // the solid core: the greybox box (0.5 x 1.7 x 0.4 m); the padded bust is soft
            if (thing == "planter")
            {
                // Round 383 (Bruno: "add cover in g2"; DEMO_PLAN §5: "The planters are the cover"): the pot is solid, the trimmed tree over
                // it is not (with the tree solid the cover map saw a tall block, no low cover). Round 386 (Bruno: "Pots solid to 1.1 m"): to
                // 1.1 m over the floor, as the troughs: a crouched soldier hides from her chest, a standing one fires over it.
                var pot = new Bounds();
                pot.SetMinMax(shown.min, new Vector3(shown.max.x, Mathf.Min(shown.max.y, shown.min.y + PotHeight), shown.max.z));
                return pot;
            }
            if (thing != "shower_head" && thing != "whiteboard") return shown;
            const float w = DemoRoom.Wall * 0.5f, deep = 0.12f;
            Vector3 min = shown.min, max = shown.max;
            float dN = s.Z1 - shown.max.z, dS = shown.min.z - s.Z0, dE = s.X1 - shown.max.x, dW = shown.min.x - s.X0, near = Mathf.Min(dN, dS, dE, dW);
            if (near == dN) min.z = Mathf.Max(min.z, s.Z1 - w - deep);
            else if (near == dS) max.z = Mathf.Min(max.z, s.Z0 + w + deep);
            else if (near == dE) min.x = Mathf.Max(min.x, s.X1 - w - deep);
            else max.x = Mathf.Min(max.x, s.X0 + w + deep);
            var b = new Bounds();
            b.SetMinMax(min, Vector3.Max(max, min + Vector3.one * 0.02f));
            return b;
        }

        /// <summary>
        /// The drug capsules of the slice (round 286: the white capsule over the H1 tray was the WARSPITE dose, a greybox pickup 0.6 m
        /// long): a third of the greybox size, 0.2 x 0.1 m, still a readable pickup from a fixed camera (a real capsule is 2 cm and
        /// does not read). Its foot stays where it was. The pickup reaches her by distance (ItemPickup.range), not by its collider.
        /// </summary>
        private static void Pills(DemoRoom r, string id)
        {
            foreach (GlorifiedBody.Interaction.ItemPickup pick in r.Props.GetComponentsInChildren<GlorifiedBody.Interaction.ItemPickup>(true))
            {
                if (!pick.name.StartsWith("Capsule_")) continue;
                Renderer rr = pick.GetComponent<Renderer>();
                float foot = rr != null ? rr.bounds.min.y : pick.transform.position.y;
                pick.transform.localScale *= 1f / 3f;
                if (rr != null) pick.transform.position += Vector3.up * (foot - rr.bounds.min.y);
                Changes.Add($"{id}\t{pick.name}\tthe drug capsule pickup 0.3 x 0.6 m -> 0.1 x 0.2 m, its foot kept");
            }
        }

        /// <summary>
        /// The one even scale of a stock model (round 287: "resized, not replaced"; the same on x, y and z): 1, its true import
        /// size, where that is a real size; else the scale that brings its height into the size table. A child's chair is the
        /// school chair at 0.6 m; the round table is 0.75 m high (0.5 m in no room now); the H4 floor box is the wall drug cabinet
        /// at 0.9 m, a floor cabinet, so the pill stays on its top (as before round 286); the H6 tube console is the rack block at
        /// the console's 1.0 m.
        /// </summary>
        private static float EvenScale(string thing, string name, Bounds box)
        {
            switch (thing)
            {
                case "school_chair": return name.Contains("Small_Chair") ? 0.6f / 1.01f : 1f;
                case "restaurant_table": return 0.75f / 0.79f;
                case "drug_cabinet": return box.size.y >= 0.7f && box.center.y < 1f ? box.size.y / 0.66f : 1f;
                // Round 300: in the G9b closet the rack at its import size (1.79 m, a true size): at the box's 2.2 m it was 1.94 m square,
                // and the way to the G19 fire door beside it was a niche that no clean camera frame reaches (the frame rule).
                case "server_rack": return name.StartsWith("Rack_N") ? 1f : box.size.y / 1.79f; // only G9b names a server rack Rack_N (ModelFor)
                default: return 1f;
            }
        }

        /// <summary>
        /// Two large true-size props of one room that overlap (two cubicle desks side by side) move apart: the later one goes the
        /// shortest way out of the earlier one, if it stays inside the room. Else they stay and the move list says so.
        /// </summary>
        private static Vector3 Apart(RoomSpec s, List<(string name, Bounds b)> placed, Bounds b, string name, string thing)
        {
            const float w = DemoRoom.Wall * 0.5f + 0.01f;
            Vector3 total = Vector3.zero;
            foreach ((string other, Bounds o) in placed)
            {
                Bounds cur = Shifted(b, total);
                float ox = Mathf.Min(cur.max.x, o.max.x) - Mathf.Max(cur.min.x, o.min.x), oz = Mathf.Min(cur.max.z, o.max.z) - Mathf.Max(cur.min.z, o.min.z);
                if (ox <= 0.02f || oz <= 0.02f) continue;
                var tries = new List<Vector3>
                {
                    new Vector3(cur.center.x >= o.center.x ? o.max.x - cur.min.x : o.min.x - cur.max.x, 0f, 0f),
                    new Vector3(0f, 0f, cur.center.z >= o.center.z ? o.max.z - cur.min.z : o.min.z - cur.max.z),
                };
                Vector3 pick = tries.Where(v => Inside(s, Shifted(cur, v), w)).OrderBy(v => v.magnitude).FirstOrDefault();
                if (pick == Vector3.zero) { Moves.Add($"{s.Id}\t{name}\t{thing}\toverlaps {other} by {ox:0.00} x {oz:0.00} m and has no room to move (for Bruno)"); continue; }
                total += pick;
                Moves.Add($"{s.Id}\t{name}\t{thing}\tmoved {pick.magnitude:0.00} m out of {other} (both at true size)");
            }
            return total;
        }

        /// <summary>
        /// The place of a cubicle desk at its true size (2.7 x 1.8 x 2.6 m; round 287, Bruno: "the large desk makes sense for the room
        /// with the printer"; "move it inside the room if it blocks a path or a door"): its back on one of the four walls, its open
        /// front to the room, slid along the wall in 0.25 m steps. A place is good when it stays inside the walls, off every doorway's
        /// apron and every other prop, and every doorway of the room still reaches every other on a 0.2 m floor grid (Lucy's 0.3 m
        /// radius round each prop). Of the good places, the one that hides the least floor from the room's cameras (behind its 1.8 m
        /// panels), then the nearest to the box. With no good place it takes the least bad and the move list says why (for Bruno).
        /// </summary>
        private static (Vector3 shift, float turned, bool good) BestSpot(DemoRoom r, string name, GameObject model, Transform self, Bounds start)
        {
            RoomSpec s = r.Spec;
            if (name == "Booth_Console")
            {
                Moves.Add($"{s.Id}\t{name}\toffice_desk\tNO GOOD PLACE (for Bruno): the booth is 1.8 m deep, the cubicle 2.64 m; it stands at its box, through the booth's glass, its collider the greybox desk box");
                return (Vector3.zero, 0f, false);
            }
            const float w = DemoRoom.Wall * 0.5f + 0.01f, step = 0.25f, cell = 0.2f, radius = 0.3f;
            Physics.SyncTransforms();
            var obstacles = new List<Rect>();
            foreach (Transform t in r.Props.transform)
            {
                if (t == self || t.IsChildOf(self) || self.IsChildOf(t) || t.gameObject == model) continue;
                foreach (Collider c in t.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled || c.isTrigger || c.gameObject.layer != LayerMask.NameToLayer("Default")) continue;
                    Bounds b = c.bounds;
                    if (b.min.y > 1.75f || b.size.y < 0.3f) continue; // over the 1.8 m panels, or a flat thing on a desk: not in the way
                    obstacles.Add(new Rect(b.min.x, b.min.z, b.size.x, b.size.z));
                }
            }
            var aprons = s.Doors.Where(d => !(string.IsNullOrEmpty(d.To) && string.IsNullOrEmpty(d.Flag) && !d.Fire)).Select(d => Apron(s, d)).ToList();
            var cams = r.Cameras.Where(c => c != null).Select(c => c.transform.position).ToList();
            var zones = r.Root.GetComponentsInChildren<GlorifiedBody.Cameras.CameraZone>(true).Where(z => z.fixedCamera != null && z.GetComponent<BoxCollider>() != null)
                .Select(z => (z.GetComponent<BoxCollider>().bounds, z.fixedCamera.transform.position)).ToList();
            float yaw0 = model.transform.eulerAngles.y;
            Vector3 c0 = start.center;
            (int bad, float hidden, float dist, Vector3 centre, float yaw, Vector2 size) best = (int.MaxValue, float.MaxValue, float.MaxValue, c0, yaw0, new Vector2(start.size.x, start.size.z));
            foreach (char side in new[] { 'N', 'S', 'E', 'W' })
            {
                float yaw = side == 'N' ? 180f : side == 'S' ? 0f : side == 'E' ? -90f : 90f; // the open front away from the wall
                bool swap = Mathf.Abs(Mathf.DeltaAngle(yaw, yaw0)) % 180f > 45f && Mathf.Abs(Mathf.DeltaAngle(yaw, yaw0)) % 180f < 135f;
                Vector2 size = swap ? new Vector2(start.size.z, start.size.x) : new Vector2(start.size.x, start.size.z);
                bool alongX = side == 'N' || side == 'S';
                float lo = (alongX ? s.X0 : s.Z0) + w + (alongX ? size.x : size.y) * 0.5f, hi = (alongX ? s.X1 : s.Z1) - w - (alongX ? size.x : size.y) * 0.5f;
                for (float a = lo; a <= hi + 0.001f; a += step)
                {
                    Vector3 c = side == 'N' ? new Vector3(a, c0.y, s.Z1 - w - size.y * 0.5f) : side == 'S' ? new Vector3(a, c0.y, s.Z0 + w + size.y * 0.5f)
                        : side == 'E' ? new Vector3(s.X1 - w - size.x * 0.5f, c0.y, a) : new Vector3(s.X0 + w + size.x * 0.5f, c0.y, a);
                    if (Vector2.Distance(new Vector2(c.x, c.z), new Vector2(c0.x, c0.z)) > 4f) continue; // its own part of the room (the H4 booth)
                    var rect = new Rect(c.x - size.x * 0.5f, c.z - size.y * 0.5f, size.x, size.y);
                    // The worst first: a cut way between the doorways (the walk), then another prop under it, then a doorway's apron.
                    int bad = (Connected(s, rect, obstacles, w, cell, radius) ? 0 : 100) + obstacles.Count(o => o.Overlaps(Shrink(rect, 0.02f))) * 10 + aprons.Count(ap => ap.Overlaps(rect));
                    float hidden = Hidden(s, rect, cams, zones, w, cell);
                    if (hidden > 0.001f) bad += 1000; // floor her zone's camera cannot see: the coverage rule would add a camera (round 286: no camera changes)
                    float dist = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(c0.x, c0.z));
                    if (bad < best.bad || bad == best.bad && (hidden < best.hidden - 0.01f || Mathf.Abs(hidden - best.hidden) <= 0.01f && dist < best.dist))
                        best = (bad, hidden, dist, c, yaw, size);
                }
            }
            if (best.bad > 0)
            {
                string no = $"{(best.bad >= 1000 ? "every clear place hides floor from its camera; " : "")}{(best.bad % 1000 >= 100 ? "it cuts the way between two doorways; " : "")}{(best.bad % 100 >= 10 ? "it overlaps another prop; " : "")}{(best.bad % 10 > 0 ? "it covers a doorway's apron; " : "")}";
                Moves.Add($"{s.Id}\t{name}\toffice_desk\tNO GOOD PLACE (for Bruno): the cubicle is {best.size.x:0.00} x {best.size.y:0.00} m; at its best place {no}it stands at its box, its collider the greybox desk box (the way and the cameras as before)");
                return (Vector3.zero, 0f, false);
            }
            // Turn the model round its middle to the new facing, then move its middle there.
            float turned = Mathf.DeltaAngle(yaw0, best.yaw);
            model.transform.RotateAround(start.center, Vector3.up, turned);
            Bounds now = RowBounds(model);
            Vector3 shift = new Vector3(best.centre.x - now.center.x, 0f, best.centre.z - now.center.z);
            model.transform.position += shift;
            string why = best.bad == 0 ? "clear of the doorways, the props and the way between the doorways"
                : $"NO GOOD PLACE (for Bruno): {(best.bad >= 100 ? "it cuts the way between two doorways; " : "")}{(best.bad % 100 >= 10 ? $"it overlaps {best.bad % 100 / 10} other prop(s); " : "")}{(best.bad % 10 > 0 ? $"it covers part of {best.bad % 10} doorway apron(s), the way stays open; " : "")}the least bad place";
            Moves.Add($"{s.Id}\t{name}\toffice_desk\tthe cubicle at true size ({best.size.x:0.00} x {best.size.y:0.00} m) moved {Vector2.Distance(new Vector2(best.centre.x, best.centre.z), new Vector2(c0.x, c0.z)):0.00} m and turned {turned:0} degrees, its back on the wall: {why}; {best.hidden:0.0} m2 of floor hidden from every camera");
            return (shift, turned, true);
        }

        private static Rect Shrink(Rect r, float by) => new Rect(r.x + by, r.y + by, r.width - by * 2f, r.height - by * 2f);

        /// <summary>Every doorway of the room still reaches every other on the floor grid, with the rect and the obstacles (grown by her radius) in the way.</summary>
        private static bool Connected(RoomSpec s, Rect rect, List<Rect> obstacles, float w, float cell, float radius)
        {
            float x0 = s.X0 + w, z0 = s.Z0 + w;
            int nx = Mathf.FloorToInt((s.X1 - w - x0) / cell), nz = Mathf.FloorToInt((s.Z1 - w - z0) / cell);
            if (nx <= 0 || nz <= 0) return true;
            var blocked = new bool[nx, nz];
            var grown = obstacles.Append(rect).Select(o => new Rect(o.x - radius, o.y - radius, o.width + radius * 2f, o.height + radius * 2f)).ToList();
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var p = new Vector2(x0 + (i + 0.5f) * cell, z0 + (j + 0.5f) * cell);
                    bool nearWall = p.x - x0 < radius || s.X1 - w - p.x < radius || p.y - z0 < radius || s.Z1 - w - p.y < radius;
                    blocked[i, j] = nearWall || grown.Any(g => g.Contains(p));
                }
            var starts = new List<(int, int)>();
            foreach (Door d in s.Doors)
            {
                if (string.IsNullOrEmpty(d.To) && string.IsNullOrEmpty(d.Flag) && !d.Fire) continue;
                Vector2 m = d.Side == 'N' ? new Vector2(d.At, s.Z1 - w - 0.5f) : d.Side == 'S' ? new Vector2(d.At, s.Z0 + w + 0.5f) : d.Side == 'E' ? new Vector2(s.X1 - w - 0.5f, d.At) : new Vector2(s.X0 + w + 0.5f, d.At);
                starts.Add((Mathf.Clamp(Mathf.FloorToInt((m.x - x0) / cell), 0, nx - 1), Mathf.Clamp(Mathf.FloorToInt((m.y - z0) / cell), 0, nz - 1)));
            }
            if (starts.Count < 2) return starts.Count == 0 || !blocked[starts[0].Item1, starts[0].Item2];
            if (starts.Any(st => blocked[st.Item1, st.Item2])) return false;
            var seen = new bool[nx, nz];
            var queue = new Queue<(int, int)>();
            queue.Enqueue(starts[0]);
            seen[starts[0].Item1, starts[0].Item2] = true;
            while (queue.Count > 0)
            {
                (int i, int j) = queue.Dequeue();
                foreach ((int di, int dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int a = i + di, b = j + dj;
                    if (a < 0 || b < 0 || a >= nx || b >= nz || seen[a, b] || blocked[a, b]) continue;
                    seen[a, b] = true;
                    queue.Enqueue((a, b));
                }
            }
            return starts.All(st => seen[st.Item1, st.Item2]);
        }

        /// <summary>The floor (m2, 0.2 m grid) that the rect's 1.8 m panels hide from every camera of the room (her head at 1.6 m).</summary>
        private static float Hidden(RoomSpec s, Rect rect, List<Vector3> cams, List<(Bounds zone, Vector3 cam)> zones, float w, float cell)
        {
            if (cams.Count == 0) return 0f;
            var box = new Bounds(new Vector3(rect.center.x, 0.9f, rect.center.y), new Vector3(rect.width, 1.8f, rect.height));
            float area = 0f;
            for (float x = s.X0 + w + cell * 0.5f; x < s.X1 - w; x += cell)
                for (float z = s.Z0 + w + cell * 0.5f; z < s.Z1 - w; z += cell)
                {
                    if (rect.Contains(new Vector2(x, z))) continue;
                    Vector3 head = new Vector3(x, 1.6f, z);
                    // The camera of her zone there (the coverage check's camera), else every camera of the room.
                    var own = zones.Where(zn => zn.zone.Contains(new Vector3(x, zn.zone.center.y, z))).Select(zn => zn.cam).ToList();
                    if ((own.Count > 0 ? own : cams).All(c => box.IntersectRay(new Ray(c, head - c), out float d) && d < Vector3.Distance(c, head))) area += cell * cell;
                }
            return area;
        }

        /// <summary>The EXTEND button of the landing (a FlagSwitch) on the front face of the true-size console, not inside it.</summary>
        private static void ButtonOnFront(DemoRoom r, Bounds console)
        {
            Transform button = r.Props.transform.Find("Extend_Button");
            if (button == null) return;
            RoomSpec s = r.Spec;
            Vector3 p = button.position;
            float dE = s.X1 - console.max.x, dW = console.min.x - s.X0;
            Vector3 to = new Vector3(dE < dW ? console.min.x - 0.045f : console.max.x + 0.045f, Mathf.Min(p.y, console.max.y - 0.2f), Mathf.Clamp(p.z, console.min.z + 0.2f, console.max.z - 0.2f));
            if (Vector3.Distance(p, to) < 0.01f) return;
            button.position = to;
            Moves.Add($"{s.Id}\tExtend_Button\t-\tmoved {Vector3.Distance(p, to):0.00} m onto the front of the tube console (it was inside the true-size model)");
        }

        /// <summary>The part of a run's bounds that is over one member box (along the run), the run's height and depth.</summary>
        private static Bounds Clip(Bounds run, Bounds member)
        {
            bool alongX = run.size.x >= run.size.z;
            Vector3 min = run.min, max = run.max;
            if (alongX) { min.x = Mathf.Max(min.x, member.min.x); max.x = Mathf.Min(max.x, member.max.x); }
            else { min.z = Mathf.Max(min.z, member.min.z); max.z = Mathf.Min(max.z, member.max.z); }
            var b = new Bounds();
            b.SetMinMax(min, Vector3.Max(min + Vector3.one * 0.01f, max));
            return b;
        }

        /// <summary>The collider of the greybox box takes the true size of what shows (round 286: "the collider follows the true-size model").</summary>
        private static void Fit(Transform body, Bounds world)
        {
            BoxCollider col = body.GetComponent<BoxCollider>();
            if (col == null) return;
            Vector3 s = body.lossyScale;
            Vector3 inv = new Vector3(1f / Mathf.Max(0.0001f, s.x), 1f / Mathf.Max(0.0001f, s.y), 1f / Mathf.Max(0.0001f, s.z));
            col.center = Vector3.Scale(world.center - body.position, inv);
            col.size = Vector3.Scale(world.size, inv);
        }

        private static void MoveAll(GameObject model, Vector3 shift)
        {
            model.transform.position += shift;
            foreach (GameObject copy in Copies(model)) copy.transform.position += shift;
        }

        /// <summary>The copies of a row placed beside a model (name_1, name_2...).</summary>
        private static IEnumerable<GameObject> Copies(GameObject model)
        {
            Transform p = model.transform.parent;
            if (p == null) yield break;
            for (int k = 1; ; k++)
            {
                Transform c = p.Find(model.name + "_" + k);
                if (c == null) yield break;
                yield return c.gameObject;
            }
        }

        /// <summary>
        /// A true-size thing inside its room: its back stays on the wall the box stood against, it stays inside the walls, and it
        /// keeps a doorway clear (1 m into the room, 0.15 m each side of the opening). The shift it needs, in metres.
        /// </summary>
        private static Vector3 Settle(RoomSpec s, Bounds box, Bounds b, string name, string thing)
        {
            const float w = DemoRoom.Wall * 0.5f + 0.01f;
            Vector3 shift = Vector3.zero;
            // The back to the wall: a box within 0.35 m of a wall keeps its face on that side.
            float dN = s.Z1 - w - box.max.z, dS = box.min.z - (s.Z0 + w), dE = s.X1 - w - box.max.x, dW = box.min.x - (s.X0 + w);
            float near = Mathf.Min(dN, dS, dE, dW);
            if (near < 0.35f)
            {
                if (near == dN) shift.z = box.max.z - b.max.z;
                else if (near == dS) shift.z = box.min.z - b.min.z;
                else if (near == dE) shift.x = box.max.x - b.max.x;
                else shift.x = box.min.x - b.min.x;
            }
            // Inside the walls.
            Bounds cur = Shifted(b, shift);
            if (cur.min.x < s.X0 + w) shift.x += s.X0 + w - cur.min.x; else if (cur.max.x > s.X1 - w) shift.x += s.X1 - w - cur.max.x;
            if (cur.min.z < s.Z0 + w) shift.z += s.Z0 + w - cur.min.z; else if (cur.max.z > s.Z1 - w) shift.z += s.Z1 - w - cur.max.z;
            cur = Shifted(b, shift);
            bool logged = false;
            // Doorways: a model that covers more of a doorway's apron than its box did moves along the wall, or into the room.
            foreach (Door d in s.Doors)
            {
                if (string.IsNullOrEmpty(d.To) && string.IsNullOrEmpty(d.Flag) && !d.Fire) continue; // a window
                Rect apron = Apron(s, d);
                if (Overlap(apron, cur) <= Overlap(apron, box) + 0.01f) continue;
                bool alongX = d.Side == 'N' || d.Side == 'S';
                Rect f = Flat(cur);
                float alongShift = alongX ? (f.center.x < apron.center.x ? apron.xMin - f.xMax : apron.xMax - f.xMin) : (f.center.y < apron.center.y ? apron.yMin - f.yMax : apron.yMax - f.yMin);
                float inShift = d.Side == 'N' ? apron.yMin - f.yMax : d.Side == 'S' ? apron.yMax - f.yMin : d.Side == 'E' ? apron.xMin - f.xMax : apron.xMax - f.xMin;
                Vector3 a = alongX ? new Vector3(alongShift, 0f, 0f) : new Vector3(0f, 0f, alongShift);
                Vector3 i = alongX ? new Vector3(0f, 0f, inShift) : new Vector3(inShift, 0f, 0f);
                bool aInside = Inside(s, Shifted(cur, a), w), iInside = Inside(s, Shifted(cur, i), w);
                Vector3 pick = aInside && (!iInside || a.magnitude <= i.magnitude) ? a : iInside ? i : Vector3.zero;
                logged = true;
                if (pick == Vector3.zero) { Moves.Add($"{s.Id}\t{name}\t{thing}\tcovers the doorway to {d.To} and has no room to move"); continue; }
                shift += pick;
                cur = Shifted(b, shift);
                Moves.Add($"{s.Id}\t{name}\t{thing}\tmoved {pick.magnitude:0.00} m {(pick == a ? "along the wall" : "into the room")}, clear of the doorway to {d.To}");
            }
            Vector3 off = cur.center - box.center;
            if (!logged && (Mathf.Abs(shift.x) > 0.05f || Mathf.Abs(shift.z) > 0.05f) && (Mathf.Abs(off.x) > 0.05f || Mathf.Abs(off.z) > 0.05f))
                Moves.Add($"{s.Id}\t{name}\t{thing}\tits middle {new Vector2(off.x, off.z).magnitude:0.00} m from the box's middle: its back on the wall, inside the room");
            return shift;
        }

        private static Bounds Shifted(Bounds b, Vector3 by) => new Bounds(b.center + by, b.size);
        private static Rect Flat(Bounds b) => new Rect(b.min.x, b.min.z, b.size.x, b.size.z);
        private static bool Inside(RoomSpec s, Bounds b, float w) => b.min.x >= s.X0 + w - 0.001f && b.max.x <= s.X1 - w + 0.001f && b.min.z >= s.Z0 + w - 0.001f && b.max.z <= s.Z1 - w + 0.001f;

        private static Rect Apron(RoomSpec s, Door d)
        {
            float half = d.Width * 0.5f + 0.15f, deep = 1.0f;
            switch (d.Side)
            {
                case 'N': return new Rect(d.At - half, s.Z1 - deep, half * 2f, deep);
                case 'S': return new Rect(d.At - half, s.Z0, half * 2f, deep);
                case 'E': return new Rect(s.X1 - deep, d.At - half, deep, half * 2f);
                default: return new Rect(s.X0, d.At - half, deep, half * 2f);
            }
        }

        private static float Overlap(Rect a, Bounds b)
        {
            Rect f = Flat(b);
            float x = Mathf.Min(a.xMax, f.xMax) - Mathf.Max(a.xMin, f.xMin), z = Mathf.Min(a.yMax, f.yMax) - Mathf.Max(a.yMin, f.yMin);
            return x > 0f && z > 0f ? x * z : 0f;
        }

        /// <summary>The things that stood on a prop (a chart on a desk, the radio on its shelf) follow its new top.</summary>
        private static void Rest(DemoRoom r, string id, List<Support> supports)
        {
            if (supports.Count == 0) return;
            foreach (Transform item in r.Props.transform.Cast<Transform>().ToList())
            {
                Bounds b = Act1Audit.Bounds(item.gameObject);
                if (b.size.y > 0.7f || b.size == Vector3.zero) continue;
                if (item.GetComponentsInChildren<Renderer>().All(x => !x.enabled) && item.GetComponentInChildren<Collider>() == null) continue; // a hidden greybox part
                foreach (Support s in supports)
                {
                    if (item == s.Self || item.gameObject == s.Built || item.name.StartsWith(s.Self.name + "_Model") || item.name == s.Built.name || item.IsChildOf(s.Built.transform)) continue;
                    if (b.min.y < s.OldTop - 0.06f || b.min.y > s.OldTop + 0.12f || !s.Area.Contains(new Vector2(b.center.x, b.center.z))) continue;
                    float dy = s.NewTop - s.OldTop;
                    if (s.Moved)
                    {
                        // Onto the back desk run of the moved cubicle, the same place along it (turned with it), at the desk top.
                        Vector3 off = Quaternion.Euler(0f, s.Yaw, 0f) * (item.position - s.OldCentre);
                        float along = Mathf.Clamp(Vector3.Dot(off, s.Along), -s.RunHalf, s.RunHalf);
                        Vector3 was = item.position;
                        float lift = item.position.y - b.min.y;
                        item.position = s.Back + s.Along * along + Vector3.up * lift;
                        item.rotation = Quaternion.Euler(0f, s.Yaw, 0f) * item.rotation;
                        Moves.Add($"{id}\t{item.name}\t-\tmoved {Vector3.Distance(was, item.position):0.00} m with {s.Self.name}, onto its back desk run");
                        break;
                    }
                    if (s.Clamp)
                    {
                        // Onto the new desk top: up or down to it, with its move, and inside its edges (round 289: a game item stays reachable).
                        Vector3 was = item.position;
                        item.position += Vector3.up * dy + s.Shift;
                        Bounds nbI = Act1Audit.Bounds(item.gameObject);
                        float cx = Mathf.Clamp(nbI.center.x, s.TopRect.xMin + nbI.extents.x, Mathf.Max(s.TopRect.xMin + nbI.extents.x, s.TopRect.xMax - nbI.extents.x));
                        float cz = Mathf.Clamp(nbI.center.z, s.TopRect.yMin + nbI.extents.z, Mathf.Max(s.TopRect.yMin + nbI.extents.z, s.TopRect.yMax - nbI.extents.z));
                        item.position += new Vector3(cx - nbI.center.x, 0f, cz - nbI.center.z);
                        if (Vector3.Distance(was, item.position) > 0.01f) Moves.Add($"{id}\t{item.name}\t-\tmoved {Vector3.Distance(was, item.position):0.00} m onto the top of {s.Self.name} (the plain desk)");
                        break;
                    }
                    if (Mathf.Abs(dy) < 0.01f) break;
                    item.position += Vector3.up * dy;
                    Moves.Add($"{id}\t{item.name}\t-\tdown or up {dy:+0.00;-0.00} m onto the new top of {s.Self.name}");
                    break;
                }
            }
        }

        private static void Check(string id, string name, string thing, Bounds b, float k = 1f)
        {
            string key = name == "Monitor_Wall" ? "monitor_wall" : thing == "school_chair" && k < 0.9f ? "child_school_chair"
                : thing == "drug_cabinet" && k > 1.05f ? "floor_drug_cabinet" : thing == "server_rack" && k < 0.9f ? "console_cabinet" : thing;
            float h = b.size.y;
            string verdict, what;
            if (RealSizes.TryGetValue(key, out var real)) { what = real.what; verdict = h >= real.min - 0.005f && h <= real.max + 0.005f ? "OK" : "CHECK"; }
            else { what = "-"; verdict = "NO ROW"; }
            SizeLog.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{9:0.00}\t{3:0.00} x {4:0.00} x {5:0.00}\t{6}\t{7:0.00}\t{8}", id, name, thing.Replace(Prim, "built "), b.size.x, b.size.y, b.size.z, what, h / 1.70f, verdict, k));
        }

        private static string Type(string name)
        {
            int i = name.LastIndexOf('_');
            return i > 0 && (char.IsDigit(name[i + 1]) || name.Length - i <= 2) ? name.Substring(0, i) : name;
        }

        private static void Add(Dictionary<string, List<string>> map, string id, string what)
        {
            if (!map.TryGetValue(id, out List<string> list)) map[id] = list = new List<string>();
            list.Add(what);
        }

        /// <summary>
        /// The turn of a thing at a box: its long side along the box's long side; of the two turns that do it, the one whose front
        /// (+z) looks away from the nearest wall (or to the room's middle). A chair faces the table, desk or bench nearest to it.
        /// </summary>
        private static float Yaw(DemoRoom r, Bounds box, Vector3 native, string name, bool chair)
        {
            RoomSpec s = r.Spec;
            Vector3 c = box.center;
            float dN = s.Z1 - c.z, dS = c.z - s.Z0, dE = s.X1 - c.x, dW = c.x - s.X0;
            float nearest = Mathf.Min(dN, dS, dE, dW);
            Vector3 away = nearest == dN ? Vector3.back : nearest == dS ? Vector3.forward : nearest == dE ? Vector3.left : Vector3.right;
            Vector3 toMiddle = new Vector3((s.X0 + s.X1) * 0.5f - c.x, 0f, (s.Z0 + s.Z1) * 0.5f - c.z).normalized;
            if (chair)
            {
                Transform table = r.Props.transform.Cast<Transform>()
                    .Where(t => t.name.Contains("Table") || t.name.Contains("Desk") || t.name.Contains("Bench") || t.name.Contains("Console"))
                    .Where(t => t.GetComponentInChildren<Renderer>(true) != null)
                    .OrderBy(t => Vector3.Distance(t.GetComponentInChildren<Renderer>(true).bounds.center, c)).FirstOrDefault();
                if (table != null)
                {
                    Bounds tb = table.GetComponentInChildren<Renderer>(true).bounds;
                    Vector3 d = tb.ClosestPoint(c) - c; d.y = 0f;
                    if (d.magnitude < 1.5f && d.sqrMagnitude > 0.0001f)
                        return Mathf.Abs(d.x) > Mathf.Abs(d.z) ? (d.x > 0f ? 90f : -90f) : (d.z > 0f ? 0f : 180f);
                }
            }
            bool boxLongX = box.size.x >= box.size.z, modelLongX = native.x >= native.z;
            float[] turns = boxLongX == modelLongX ? new[] { 0f, 180f } : new[] { 90f, -90f };
            float Score(float y) { Vector3 f = Quaternion.Euler(0f, y, 0f) * Vector3.forward; return Vector3.Dot(f, away) * 2f + Vector3.Dot(f, toMiddle); }
            return Score(turns[0]) >= Score(turns[1]) ? turns[0] : turns[1];
        }

        /// <summary>The wall things: their middle stays at the box's height (a board, a phone, a cabinet, a shower rail).</summary>
        private static readonly HashSet<string> WallThings = new HashSet<string> { "whiteboard", "corkboard", "wall_phone", "drug_cabinet", "shower_head" };

        /// <summary>
        /// The stock model at a box, at scale 1 (round 286: "you gotta size them realistically"): its true import size, at the box's
        /// place and turn. A long box of shelves, seats, lockers or monitors takes a row of models (a tall box of monitors, a grid).
        /// The foot on the box's foot; a wall thing keeps the box's middle height (a drug cabinet low on the floor goes on the wall,
        /// its foot at 1.1 m).
        /// </summary>
        private static GameObject Place(string thing, Bounds box, DemoRoom r, Transform parent, string name, float k = 1f)
        {
            string path = $"{PropsFolder}/{thing}/PF_Shared_{thing}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return null;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.name = name;
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            model.transform.localScale = Vector3.one;
            Renderer[] rends = model.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) { Object.DestroyImmediate(model); return null; }
            Bounds mb = Act1Audit.Bounds(model);
            mb = new Bounds(mb.center * k, mb.size * k); // one even scale (round 287)
            bool chair = thing == "office_chair" || thing == "school_chair";
            float yaw = Yaw(r, box, mb.size, name, chair);
            Vector3 msize = Mathf.Abs(Mathf.Abs(yaw) - 90f) < 1f ? new Vector3(mb.size.z, mb.size.y, mb.size.x) : mb.size;
            bool boxLongX = box.size.x >= box.size.z;
            // A row (and for a tall box of monitors, rows): as many true-size models as the box holds.
            int copies = 1, rows = 1;
            float longBox = Mathf.Max(box.size.x, box.size.z), longModel = boxLongX ? msize.x : msize.z;
            if (thing == "steel_shelves" || thing == "waiting_seats" || thing == "monitor" || thing == "lockers" || thing == "prep_table" || thing == "control_console") copies = Mathf.Max(1, Mathf.FloorToInt(longBox / longModel + 0.15f));
            if (thing == "monitor" && box.size.y >= 0.9f) rows = Mathf.Max(1, Mathf.FloorToInt(box.size.y / (msize.y + 0.04f) + 0.1f));
            model.transform.SetParent(parent, true);
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 ps = parent.lossyScale;
            model.transform.localScale = new Vector3(k / Mathf.Max(0.0001f, ps.x), k / Mathf.Max(0.0001f, ps.y), k / Mathf.Max(0.0001f, ps.z));
            Bounds nb = Act1Audit.Bounds(model);
            float foot = box.min.y;
            if (WallThings.Contains(thing) && !(thing == "drug_cabinet" && k > 1.05f)) foot = thing == "drug_cabinet" && box.center.y < 1f ? 1.1f : box.center.y - nb.size.y * 0.5f;
            if (rows > 1) foot = box.center.y - (rows * (msize.y + 0.04f) - 0.04f) * 0.5f;
            model.transform.position += new Vector3(box.center.x - nb.center.x, foot - nb.min.y, box.center.z - nb.center.z);
            foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false; // the box stays the thing of the game
            foreach (Renderer rr in rends) rr.shadowCastingMode = ShadowCastingMode.On;
            if (copies > 1 || rows > 1)
            {
                Vector3 along = boxLongX ? Vector3.right : Vector3.forward;
                float step = longModel + (thing == "monitor" ? 0.04f : 0f);
                Vector3 first = model.transform.position - along * step * (copies - 1) * 0.5f;
                model.transform.position = first;
                int made = 0;
                for (int row = 0; row < rows; row++)
                    for (int i = 0; i < copies; i++)
                    {
                        if (row == 0 && i == 0) continue;
                        var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                        copy.name = name + "_" + ++made;
                        copy.transform.SetParent(parent, false);
                        copy.transform.SetPositionAndRotation(first + along * step * i + Vector3.up * (msize.y + 0.04f) * row, model.transform.rotation);
                        copy.transform.localScale = model.transform.localScale;
                        foreach (Collider col in copy.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                    }
            }
            return model;
        }

        /// <summary>
        /// Round 290 (Bruno: "add colliders to the objects"): every prop that stands on the floor is solid, so Lucy and the enemies
        /// cannot walk through it. A greybox box already has its collider (it takes the size of its model, Fit). The dressing
        /// props (the Look_ stock models, the dummies, the beanbags, the tray stand, the machines) get one box collider each, the
        /// box of what shows, on a child "Solid" with no turn. Not solid: a thing smaller than 0.25 m high and 0.2 m across (a cup,
        /// a crayon), a thing that hangs over 1.9 m (lamps, the Font's column), a thing on a wall (its foot over 0.5 m), a sign or a drawing, a
        /// thing outside the room (the yard behind the W9 window), the model of a greybox box (the box is solid), a curtain, a pickup,
        /// a light, a camera. The NavMesh is baked after this (Act1World), so the enemies walk round them.
        /// </summary>
        private static int Colliders(Dictionary<string, DemoRoom> rooms)
        {
            int made = 0;
            var listed = new List<string>();
            foreach (KeyValuePair<string, DemoRoom> pair in rooms.OrderBy(p => p.Key, System.StringComparer.Ordinal))
            {
                foreach (Transform t in pair.Value.Props.transform.Cast<Transform>().ToList())
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    if (t.name.Contains("_Model") || t.name.Contains("Curtain") || t.name.EndsWith("_Machine")) continue;
                    if (t.name.StartsWith("Sign") || t.name.StartsWith("Label") || t.name.StartsWith("Hub_Display") || t.name.StartsWith("Drawing") || t.name == "Yard") continue; // words on a wall, the yard outside the W9 window // a greybox box's model (the box is the solid part), cloth, a ring machine hung from the roof
                    if (t.GetComponentInChildren<GlorifiedBody.Interaction.Interactable>(true) != null) continue; // a pickup, a switch, a door: its own collider
                    if (t.GetComponent<GlorifiedBody.Rendering.HangingSheet>() != null) continue; // round 399: a hanging sheet blocks nobody (its swing box made a 3.5 m solid)
                    if (t.name == "Box_Ash") continue; // the ash of the burnt boxes of G17 (0.16 m): she stands on it at the reserve cage (DemoTests.TheHalon)
                    if (t.GetComponentsInChildren<Collider>(true).Any(c => c.enabled && !c.isTrigger)) continue;
                    Renderer[] shown = t.GetComponentsInChildren<Renderer>(false).Where(x => x.enabled && !(x is ParticleSystemRenderer)).ToArray();
                    if (shown.Length == 0) continue;
                    Bounds b = shown[0].bounds;
                    foreach (Renderer x in shown) b.Encapsulate(x.bounds);
                    if (b.min.y > 0.5f || b.min.y > 1.9f) continue; // on a wall or hung from the roof
                    if (b.size.y < 0.25f && Mathf.Max(b.size.x, b.size.z) < 0.2f) continue; // a small thing on a table or the floor
                    if (b.size.y < 0.05f || Mathf.Min(b.size.x, b.size.z) < 0.035f) continue; // a flat thing: a mat, a drain, a line, a sign
                    RoomSpec rs = pair.Value.Spec;
                    if (b.center.x < rs.X0 || b.center.x > rs.X1 || b.center.z < rs.Z0 || b.center.z > rs.Z1 || b.size.x > rs.Width || b.size.z > rs.Depth) continue; // outside the room (a view through a window)
                    var solid = new GameObject("Solid");
                    solid.transform.SetParent(t, false);
                    solid.transform.SetPositionAndRotation(b.center, Quaternion.identity);
                    Vector3 ls = solid.transform.lossyScale;
                    BoxCollider box = solid.AddComponent<BoxCollider>();
                    box.size = new Vector3(b.size.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), b.size.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), b.size.z / Mathf.Max(0.0001f, Mathf.Abs(ls.z)));
                    solid.isStatic = t.gameObject.isStatic;
                    made++;
                    listed.Add($"{pair.Key}/{t.name} {b.size.x:0.00}x{b.size.y:0.00}x{b.size.z:0.00}".Replace(',', '.'));
                }
            }
            Debug.Log($"[Act1Art] colliders (round 290): {made} props made solid: {string.Join(", ", listed)}");
            return made;
        }

        /// <summary>The head top of a boxing dummy on its stand (round 290: "fit them by the bust", an adult of about 1.75 m).</summary>
        public const float DummyHeadTop = 1.75f;

        /// <summary>
        /// A free-standing boxing dummy at its true size (round 290, Bruno: "the boxing dummies are still huge"). Round 287 fit the
        /// whole model to 1.8 m, so its bust (0.73 m across the shoulders) was larger than Lucy. Now the stock model P53a is two
        /// parts, each at one even scale: the bust (padded_dummy_bust, the shoulders 0.45 m, an adult torso) and the stand
        /// (padded_dummy_stand, 0.92 m, the base 0.61 m). The bust sits on the stand with the head top at 1.75 m, on a riser post
        /// as on a real adjustable dummy: the riser is the one built piece (a cylinder of the stand's post, no model has it).
        /// Visual only: the colliders of the models are off (the greybox box is the solid part).
        /// </summary>
        public static GameObject Dummy(Transform parent, string name, Vector3 foot, float yaw)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Vector3 ps = parent.lossyScale;
            root.transform.localScale = new Vector3(1f / Mathf.Max(0.0001f, ps.x), 1f / Mathf.Max(0.0001f, ps.y), 1f / Mathf.Max(0.0001f, ps.z));
            GameObject Part(string thing)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsFolder}/padded_dummy/PF_Shared_{thing}.prefab");
                if (prefab == null) { Debug.LogError("[Act1Art] no prefab " + thing); return null; }
                var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                g.name = thing;
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = Vector3.zero;
                g.transform.localRotation = Quaternion.identity;
                g.transform.localScale = Vector3.one;
                foreach (Collider c in g.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (Renderer rr in g.GetComponentsInChildren<Renderer>(true)) rr.shadowCastingMode = ShadowCastingMode.On;
                return g;
            }
            GameObject stand = Part("padded_dummy_stand"), bust = Part("padded_dummy_bust");
            if (stand == null || bust == null) return root;
            Bounds sb = Act1Audit.Bounds(stand), bb = Act1Audit.Bounds(bust);
            stand.transform.position += Vector3.up * (foot.y - sb.min.y);
            bust.transform.position += Vector3.up * (foot.y + DummyHeadTop - bb.max.y);
            sb = Act1Audit.Bounds(stand); bb = Act1Audit.Bounds(bust);
            // The post of the stand: the width of its top 8 cm (the mesh's own vertices).
            float post = 0.09f; // when the mesh is not readable: the post of P53a at the stand scale
            MeshFilter mf = stand.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
            {
                Transform mt = mf.transform;
                var top = mf.sharedMesh.vertices.Select(v => mt.TransformPoint(v)).Where(v => v.y > sb.max.y - 0.08f).ToList();
                if (top.Count > 2) post = Mathf.Clamp(Mathf.Min(top.Max(v => v.x) - top.Min(v => v.x), top.Max(v => v.z) - top.Min(v => v.z)), 0.03f, 0.12f);
            }
            float y0 = sb.max.y - 0.1f, y1 = bb.min.y + 0.15f;
            GameObject riser = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            riser.name = "Riser_Post";
            Object.DestroyImmediate(riser.GetComponent<Collider>());
            riser.transform.SetParent(root.transform, false);
            riser.transform.position = new Vector3(foot.x, (y0 + y1) * 0.5f, foot.z);
            riser.transform.localScale = new Vector3(post * 0.9f, (y1 - y0) * 0.5f, post * 0.9f);
            riser.GetComponent<Renderer>().sharedMaterial = LitColour("dummy_riser", new Color(0.06f, 0.06f, 0.065f), 0.45f, 0.3f);
            Changes.Add($"{parent.GetComponentInParent<Room>(true)?.id}\t{name}\tthe boxing dummy as two stock parts (round 290): the bust at shoulders 0.45 m, the head top at {DummyHeadTop:0.00} m, the stand 0.92 m; a built riser post {y1 - y0:0.00} m, {post:0.000} m wide".Replace(',', '.'));
            return root;
        }

        /// <summary>The bounds of a model and its row copies.</summary>
        private static Bounds RowBounds(GameObject model)
        {
            Bounds b = Act1Audit.Bounds(model);
            foreach (GameObject c in Copies(model)) b.Encapsulate(Act1Audit.Bounds(c));
            return b;
        }

        /// <summary>
        /// The one thing built at a true size (Act1Primitives), round 287: the W14 child's low table (Bruno: it fits the children's
        /// room better than the tablecloth table).
        /// </summary>
        private static GameObject Build(string kind, string id, string name, Bounds box, DemoRoom r, Transform parent)
        {
            float longSide = Mathf.Max(box.size.x, box.size.z), shortSide = Mathf.Min(box.size.x, box.size.z);
            string n = name + "_Model";
            Vector3 foot = new Vector3(box.center.x, box.min.y, box.center.z);
            switch (kind)
            {
                case "low_table":
                {
                    float w = Mathf.Clamp(longSide, 0.6f, 1.2f), d = Mathf.Clamp(shortSide, 0.5f, 0.8f), h = Mathf.Clamp(box.size.y, 0.45f, 0.55f);
                    Changes.Add($"{id}\t{name}\tthe round restaurant table with a cloth -> a child's low table built at {w:0.00} x {h:0.00} x {d:0.00} m (kept by Bruno, round 287)");
                    return Act1Primitives.LowTable(parent, n, foot, Yaw(r, box, new Vector3(w, 1f, d), name, false), w, d, h);
                }
                case "wall_basin":
                    return WallBasin(id, name, box, r, parent);
            }
            return null;
        }

        /// <summary>
        /// A wall basin at a greybox sink box (round 303): on the face of the nearest wall, at the box's place along it, facing into
        /// the room. A faucet fixture on the box moves onto the basin: its middle over the bowl, its stream from the spout into the
        /// bowl; its greybox plate, tap, spout and handle hide (the basin's chrome tap shows). It keeps working (Fixture).
        /// </summary>
        private static GameObject WallBasin(string id, string name, Bounds box, DemoRoom r, Transform parent)
        {
            RoomSpec s = r.Spec;
            const float w = DemoRoom.Wall * 0.5f;
            Vector3 c = box.center;
            float dN = s.Z1 - c.z, dS = c.z - s.Z0, dE = s.X1 - c.x, dW = c.x - s.X0, near = Mathf.Min(dN, dS, dE, dW);
            Vector3 away = near == dN ? Vector3.back : near == dS ? Vector3.forward : near == dE ? Vector3.left : Vector3.right;
            Vector3 foot = near == dN ? new Vector3(c.x, 0f, s.Z1 - w) : near == dS ? new Vector3(c.x, 0f, s.Z0 + w)
                : near == dE ? new Vector3(s.X1 - w, 0f, c.z) : new Vector3(s.X0 + w, 0f, c.z);
            foot.y = box.min.y;
            float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            GameObject basin = Act1Primitives.WallBasin(parent, name + "_Model", foot, yaw);
            Changes.Add($"{id}\t{name}\tthe greybox box -> a white wall basin with a chrome tap, {Act1Primitives.BasinWidth:0.00} m wide, the rim at {Act1Primitives.BasinRim:0.00} m (round 303)".Replace(',', '.'));
            // The faucet on this box, if any.
            foreach (GlorifiedBody.Interaction.Fixture f in r.Props.GetComponentsInChildren<GlorifiedBody.Interaction.Fixture>(true))
            {
                if (f.kind != GlorifiedBody.Interaction.Fixture.Kind.Faucet) continue;
                Vector3 p = f.transform.position;
                if (p.x < box.min.x - 0.1f || p.x > box.max.x + 0.1f || p.z < box.min.z - 0.1f || p.z > box.max.z + 0.1f) continue;
                f.transform.SetPositionAndRotation(foot + away * Act1Primitives.BowlOut + Vector3.up * Act1Primitives.BasinRim, Quaternion.LookRotation(away, Vector3.up));
                foreach (string part in new[] { "Basin", "Tap", "Spout", "Handle" })
                {
                    Transform pt = f.transform.Find(part);
                    if (pt != null && pt.GetComponent<Renderer>() != null) pt.GetComponent<Renderer>().enabled = false;
                }
                StreamBetween(f, foot + away * Act1Primitives.SpoutOut + Vector3.up * Act1Primitives.SpoutY, Act1Primitives.BowlBottom + 0.03f);
                Changes.Add($"{id}\t{f.name}\tthe faucet on {name} moved onto the basin: the stream from its spout into the bowl (round 303)");
            }
            return basin;
        }

        /// <summary>A faucet's stream (its shown part): a thin column from the spout's end down to the given height.</summary>
        public static void StreamBetween(GlorifiedBody.Interaction.Fixture f, Vector3 spout, float bottomY)
        {
            Transform stream = f.shown != null ? f.shown.transform : f.transform.Find("Stream");
            if (stream == null) return;
            float len = Mathf.Max(0.05f, spout.y - bottomY);
            stream.position = new Vector3(spout.x, bottomY + len * 0.5f, spout.z);
            stream.rotation = f.transform.rotation;
            Vector3 ps = stream.parent != null ? stream.parent.lossyScale : Vector3.one;
            stream.localScale = new Vector3(0.013f / ps.x, len / ps.y, 0.013f / ps.z);
        }

        // ── Light ────────────────────────────────────────────────────

        /// <summary>A grid of ceiling lights: a hard spot down under a light panel in the ceiling, every Spacing metres.</summary>
        private static int Lights(DemoRoom r, RoomSpec s, Look look)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            if (s.Id == "HT") return 0; // the tube is lit by the box and the landing
            int nx = Mathf.Max(1, Mathf.RoundToInt(s.Width / look.Spacing)), nz = Mathf.Max(1, Mathf.RoundToInt(s.Depth / look.Spacing));
            Material panel = Emissive("light_panel_" + ColorUtility.ToHtmlStringRGB(look.Light), look.Light, 2.2f);
            int count = 0;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float x = s.X0 + s.Width * (i + 0.5f) / nx, z = s.Z0 + s.Depth * (j + 0.5f) / nz;
                    if (s.Id == "W14") continue; // the slots of the day room light it (DayRoom)
                    if (s.Id == "W16") continue; // the round room has its own ring of lamps (Act1Details.ColdLights, round 294)
                    // A breakable lamp (round 282, BreakableAssets.Lamp): a square panel in the grid (W02, W09, P01), the hard spot under
                    // it and its fake bounce; a break puts all three out.
                    Vector3 at = ClearOfLens(r, s, new Vector3(x, s.Height, z), $"Lamp_{s.Id}_{i}_{j}", null);
                    GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, $"Lamp_{s.Id}_{i}_{j}", at,
                        look.Light, look.Intensity, 112f, s.Height + 4f, null, new Vector3(0.9f, 0.025f, 0.9f), panel, null);
                    Medium(lamp.Lamp);
                    count++;
                }
            return count;
        }

        /// <summary>
        /// A lamp never hangs at a camera's lens (round 286: in H1 a ceiling lamp was 0.15 m from Cam_H1_00, so the short's
        /// spark and arc at that lamp drew a yellow disc and a white capsule over the frame). A lamp within 1.1 m of a camera moves
        /// away from it to 1.2 m, along its wall for a wall lamp (alongX: its wall runs along x), and stays 0.5 m inside the room.
        /// </summary>
        public static Vector3 ClearOfLens(DemoRoom r, RoomSpec s, Vector3 at, string name, bool? alongX)
        {
            const float clear = 1.1f;
            var cams = r.Cameras.Where(c => c != null && Mathf.Abs(c.transform.position.y - at.y) <= 1.2f).ToList();
            float Gap(Vector3 p) => cams.Count == 0 ? 99f : cams.Min(c => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.transform.position.x, c.transform.position.z)));
            float before = Gap(at);
            if (before >= clear) return at;
            // The nearest place (along its wall for a wall lamp) at least 1.1 m from every lens, 0.5 m inside the room.
            Vector3 best = at;
            for (float d = 0.1f; d <= 2.5f && Gap(best) < clear; d += 0.1f)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    Vector3 dir = alongX == true ? new Vector3(k % 2 == 0 ? 1f : -1f, 0f, 0f) : alongX == false ? new Vector3(0f, 0f, k % 2 == 0 ? 1f : -1f) : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p = at + dir * d;
                    if (p.x < s.X0 + 0.5f || p.x > s.X1 - 0.5f || p.z < s.Z0 + 0.5f || p.z > s.Z1 - 0.5f) continue;
                    if (Gap(p) >= clear && !InSight(r, s, p)) { best = p; break; }
                }
            if (Gap(best) < clear) { Moves.Add($"{s.Id}\t{name}\tlamp\tstays {before:0.00} m from a lens: no place 1.1 m clear inside the room"); return at; }
            string lens = cams.OrderBy(c => Vector3.Distance(c.transform.position, at)).First().cameraName;
            Moves.Add($"{s.Id}\t{name}\tlamp\tmoved {Vector3.Distance(at, best):0.00} m: {before:0.00} m from the lens of {lens} before, {Gap(best):0.00} m from every lens now");
            return best;
        }

        /// <summary>A lamp housing (it has a collider) at p would cut a camera's sight line to her head somewhere on the floor (0.5 m grid).</summary>
        private static bool InSight(DemoRoom r, RoomSpec s, Vector3 p)
        {
            foreach (GlorifiedBody.Cameras.FixedCamera cam in r.Cameras)
            {
                if (cam == null) continue;
                Vector3 c = cam.transform.position;
                for (float x = s.X0 + 0.45f; x < s.X1 - 0.3f; x += 0.5f)
                    for (float z = s.Z0 + 0.45f; z < s.Z1 - 0.3f; z += 0.5f)
                    {
                        Vector3 head = new Vector3(x, 1.6f, z), d = head - c;
                        float t = Mathf.Clamp01(Vector3.Dot(p - c, d) / d.sqrMagnitude);
                        if (Vector3.Distance(c + d * t, p) < 0.45f && t > 0.05f) return true;
                    }
            }
            return false;
        }

        /// <summary>The 4096 atlas holds 64 spots at the medium tier (512): a room of 18 spots fits (round 276).</summary>
        /// <summary>
        /// Round 658: the strip of one W14 roof lamp (len: the length of the whole bay strip) as two short bars. The housing, the lit panel and
        /// the dark frame each become two copies, a quarter of the strip apart, each min(1.1 m, len / 8) long: four bars a bay, evenly spaced,
        /// each gap at least as long as a bar. The lamp keeps its one spot and its bounce, and both bars go dark when it breaks (the bars sit
        /// under its Intact and Dark roots). Safe to run again: a lamp with bars is left as it is.
        /// </summary>
        public static void ShortBars(Transform lamp, float len)
        {
            float bar = Mathf.Min(1.1f, len / 8f), half = len / 8f;
            foreach (string path in new[] { "Housing", "Intact/Panel", "Dark/Frame" })
            {
                Transform t = lamp.Find(path);
                if (t == null || t.parent.Find(t.name + "_N") != null) continue;
                Vector3 size = t.localScale, at = t.localPosition;
                t.localScale = new Vector3(size.x, size.y, bar + (path == "Housing" ? 0.06f : 0f));
                Transform north = Object.Instantiate(t.gameObject, t.parent).transform;
                north.name = t.name + "_N";
                north.localPosition = at + Vector3.forward * half;
                t.localPosition = at - Vector3.forward * half;
            }
        }

        private static void Medium(Light l)
        {
            UniversalAdditionalLightData data = l.GetUniversalAdditionalLightData();
            var so = new SerializedObject(data);
            so.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>W9 (round 84, CANON round 88): a purple and an electric blue fill, low, no shadow: the tint lives in the shadows and the reflections.</summary>
        private static int W9Tint(DemoRoom r, RoomSpec s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            int n = 0;
            foreach ((string name, Color c, float fx) in new[] { ("Fill_Purple", new Color(0.55f, 0.32f, 1f), 0.25f), ("Fill_Blue", new Color(0.22f, 0.5f, 1f), 0.75f) })
            {
                // Baked only, little direct light and a strong bounce: no purple pool, no purple highlight; the colour lives in the
                // lightmap's dark parts and in the room's reflection probe (round 84: "in the reflections and the shadows only").
                Light l = LookTestSetup.Point(root, name, new Vector3(s.X0 + s.Width * fx, 0.6f, (s.Z0 + s.Z1) * 0.5f), c, 0.35f, Mathf.Max(s.Width, s.Depth));
                l.shadows = LightShadows.None;
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.bounceIntensity = 6f;
                n++;
            }
            return n;
        }

        /// <summary>
        /// W14, the roof (round 290, Bruno: "remodel the roof", the pick W14_day_room_v3_1 and reference/act1_raven/
        /// brutalist_church_skylight_beams.jpg): frames of board-formed concrete across the room. On each long wall a rib leans in as it
        /// rises (from the wall at the floor to 1.4 m in at the roof), and a beam joins the two rib tops over the room, so the
        /// frames lean in and meet. Between two frames a long light strip runs across the roof (two breakable lamps, round 282).
        /// The colour bays of the walls show between the ribs. No rib stands within 0.8 m of a camera on its wall or in a doorway.
        /// Round 290 also takes the plants out ("weird"): the beanbags stay.
        /// </summary>
        private static void DayRoom(DemoRoom r, RoomSpec s)
        {
            GameObject root = MenuLoopSetup.EnsureChild(r.Room, "[Beams]");
            GameObject lights = MenuLoopSetup.EnsureChild(r.Root, "[Lights]");
            // Plain cast concrete in one colour (the board texture on a stretched box showed a ripple, round 290 check).
            Material concrete = LitColour("w14_frame_concrete", new Color(0.58f, 0.57f, 0.55f), 0.18f);
            Material strip = Emissive("light_slot", new Color(1f, 0.97f, 0.9f), 3f);
            // Round 294 (CANON: the supports "more glued to the wall, especially the base"): the foot of each rib stands IN the wall
            // (0.25 of its 0.35 m inside it), and it leans in 1.1 m over the 6 m (it was 1.4 m from the wall face), so at 1.7 m it is
            // 0.4 m off the wall. One frame each 1.75 m: the cameras of the grid hang midway between two frames.
            const float lean = 1.1f, ribW = 0.4f, ribD = 0.35f, beamH = 0.45f, embed = 0.25f;
            float h = s.Height, cz = (s.Z0 + s.Z1) * 0.5f;
            int frames = Mathf.Max(4, Mathf.RoundToInt(s.Width / 1.75f));
            var cams = r.Cameras.Where(c => c != null).Select(c => c.transform.position).ToList();
            bool Clear(float x, char side)
            {
                float wallZ = side == 'N' ? s.Z1 : s.Z0;
                if (s.Doors.Any(d => d.Side == side && Mathf.Abs(x - d.At) < d.Width * 0.5f + 0.5f)) return false;
                return !cams.Any(c => Mathf.Abs(c.z - wallZ) < 1.6f && Mathf.Abs(c.x - x) < 0.8f);
            }
            // The pads at the feet of the ribs: the four colours of the floor mats (foam_mats), the foam's dimples.
            Texture foamNormal = Surface("foam_mats").GetTexture("_BumpMap");
            Material Pad(string n, Color c) { Material m = LitColour("w14_pad_" + n, c, 0.15f); m.SetTexture("_BumpMap", foamNormal); if (foamNormal != null) m.EnableKeyword("_NORMALMAP"); m.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f)); EditorUtility.SetDirty(m); return m; }
            Material[] pads = { Pad("red", new Color(0.86f, 0.24f, 0.2f)), Pad("blue", new Color(0.2f, 0.46f, 0.86f)), Pad("yellow", new Color(0.95f, 0.8f, 0.16f)), Pad("green", new Color(0.26f, 0.7f, 0.32f)) };
            int padIndex = 0;
            var xs = new List<float>();
            for (int i = 0; i < frames; i++) xs.Add(s.X0 + s.Width * (i + 0.5f) / frames);
            foreach (float x in xs)
            {
                int ribs = 0;
                foreach (char side in new[] { 'S', 'N' })
                {
                    if (!Clear(x, side)) continue;
                    float wall = side == 'N' ? s.Z1 - DemoRoom.Wall * 0.5f : s.Z0 + DemoRoom.Wall * 0.5f, inward = side == 'N' ? -1f : 1f;
                    Vector3 foot = new Vector3(x, 0f, wall + inward * (ribD * 0.5f - embed)), top = new Vector3(x, h, wall + inward * (lean + ribD * 0.5f - embed));
                    GameObject rib = Trim(root, $"Rib_{x:0.0}_{side}", (foot + top) * 0.5f, new Vector3(ribW, (top - foot).magnitude, ribD), concrete);
                    rib.transform.rotation = Quaternion.FromToRotation(Vector3.up, (top - foot).normalized);
                    // Round 294, item 5 (PROPOSED, Bruno: "maybe add some tatami textures to the base of the supports as well
                    // (child-proofing)"): a foam pad round the foot of the rib, 0.9 m high, 6 cm proud of it, in the colours of the
                    // floor mats, with the dimples of the foam (the normal map of foam_mats). Visual only, as the rib.
                    const float padH = 0.9f;
                    float padOut = ribD - embed + padH * lean / h + 0.06f; // from the wall face to past the rib at the pad top
                    Trim(root, $"Pad_{x:0.0}_{side}", new Vector3(x, padH * 0.5f, wall + inward * padOut * 0.5f), new Vector3(ribW + 0.12f, padH, padOut), pads[padIndex++ % pads.Length]);
                    ribs++;
                }
                // The beam over the room joins the two rib tops (it stands for a frame whose rib a camera or a doorway left out too).
                float z0 = s.Z0 + DemoRoom.Wall * 0.5f + lean - embed, z1 = s.Z1 - DemoRoom.Wall * 0.5f - lean + embed;
                Trim(root, $"Beam_{x:0.0}", new Vector3(x, h - beamH * 0.5f, (z0 + z1) * 0.5f), new Vector3(ribW, beamH, z1 - z0 + ribD), concrete);
                if (ribs == 0) Moves.Add($"W14\tRib_{x:0.0}\tbeam\tno rib at this frame: a camera or a doorway on both walls");
            }
            // The light strips between the frames, across the roof. Round 658 (Bruno: "the short lights strips made shorter to show off the
            // effect"): each of the two lamps of a bay shows two short bars, so a bay reads as four bars with dark gaps from the low camera.
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float x = (xs[i] + xs[i + 1]) * 0.5f, len = s.Depth - DemoRoom.Wall - 2f * (lean - embed) - 0.4f;
                foreach (float f in new[] { -0.25f, 0.25f })
                {
                    Vector3 at = new Vector3(x, h, cz + f * len);
                    GlorifiedBody.Destruction.BreakableLight lamp = GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(lights, $"Strip_Lamp_{i}_{(f < 0 ? "S" : "N")}", at, Warm, 16f, 110f, h + 4f,
                        null, new Vector3(0.35f, 0.025f, len * 0.5f - 0.05f), strip, null);
                    Medium(lamp.Lamp);
                    ShortBars(lamp.transform, len);
                }
            }
            // The look of the room (round 95): the beanbags. Round 290: no plants.
            GameObject props = r.Props;
            var spots = new[] { ("beanbag/PF_Shared_beanbag_a", 0.18f, 0.25f), ("beanbag/PF_Shared_beanbag_b", 0.3f, 0.2f), ("beanbag/PF_Shared_beanbag_a", 0.82f, 0.3f) };
            int n = 0;
            foreach ((string prefab, float fx, float fz) in spots)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsFolder}/{prefab}.prefab");
                if (asset == null) continue;
                Vector3 at = new Vector3(Mathf.Lerp(s.X0 + 0.8f, s.X1 - 0.8f, fx), 0f, Mathf.Lerp(s.Z0 + 0.8f, s.Z1 - 0.8f, fz));
                if (Physics.CheckBox(at + Vector3.up * 0.5f, new Vector3(0.5f, 0.45f, 0.5f), Quaternion.identity, 1 << LayerMask.NameToLayer("Default"), QueryTriggerInteraction.Ignore)) continue;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                model.name = "Look_" + Path.GetFileName(prefab) + "_" + n++;
                model.transform.SetParent(props.transform, true);
                model.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, n * 47f, 0f));
                foreach (Collider col in model.GetComponentsInChildren<Collider>(true)) col.enabled = false; // the look only: the NavMesh and the cameras stay as built
            }
            Changes.Add("W14\tLook_fern (3)\tthe plants of round 95 taken out (round 290, Bruno: \"weird\")");
        }

        /// <summary>
        /// The long mirror of W4 (round 290, Bruno: "the old Silent Hill method, a mirrored copy of the room behind a glass"; DEMO_PLAN
        /// beat 7: in the long mirror she sees the Crown for the first time). The west wall is cut round the mirror (four faces,
        /// the tile pattern kept). Behind the glass, under [Mirror] (on the mirror plane, scale -1 across it): a copy of every
        /// face, prop and lamp of the room that stands in front of the mirror, so the copy is the room as the glass shows it.
        /// The glass is a thin clear pane with a high gloss in a chrome frame. MirrorDouble adds the double of Lucy at run time.
        /// The copies have no collider and cast no shadow; the copied lamps cast none.
        /// </summary>
        private static void Mirror(DemoRoom r, RoomSpec s)
        {
            Transform glass = r.Props.transform.Find("Mirror");
            if (glass == null) { Debug.LogWarning("[Act1Art] W4: no Mirror"); return; }
            Bounds g = glass.GetComponent<Renderer>().bounds;
            float plane = g.max.x, y0 = g.min.y, y1 = g.max.y, z0 = g.min.z, z1 = g.max.z;
            // 1. The wall cut round the mirror: the face of the west wall over the mirror becomes four faces.
            GameObject surfaces = MenuLoopSetup.EnsureChild(r.Room, "[Surfaces]");
            foreach (Transform f in surfaces.transform.Cast<Transform>().Where(t => t.name.StartsWith("Face_Wall_W_")).ToList())
            {
                RoomFace face = f.GetComponent<RoomFace>();
                float a = f.position.z - face.width * 0.5f, b = f.position.z + face.width * 0.5f, h = face.height, x = f.position.x;
                if (b <= z0 || a >= z1) continue;
                Material m = f.GetComponent<Renderer>().sharedMaterial;
                Quaternion rot = f.rotation;
                void Cut(string tag, float za, float zb, float ya, float yb)
                {
                    if (zb - za < 0.01f || yb - ya < 0.01f) return;
                    GameObject piece = Face(surfaces, f.name + "_" + tag, new Vector3(x, (ya + yb) * 0.5f, (za + zb) * 0.5f), rot, zb - za, yb - ya, m, null);
                    RoomFace rf = piece.GetComponent<RoomFace>();
                    rf.tileMetres = face.tileMetres;
                    rf.uvOffset = new Vector2(za - a, ya);
                    rf.Build();
                }
                Cut("Under", a, b, 0f, y0);
                Cut("Over", a, b, y1, h);
                Cut("Left", a, Mathf.Max(a, z0), y0, y1);
                Cut("Right", Mathf.Min(b, z1), b, y0, y1);
                Object.DestroyImmediate(f.gameObject);
            }
            // 2. The glass and its frame.
            Renderer pane = glass.GetComponent<Renderer>();
            pane.sharedMaterial = MirrorGlass();
            pane.shadowCastingMode = ShadowCastingMode.Off;
            Material chrome = Surface("chrome");
            Trim(r.Props, "Mirror_Frame_Top", new Vector3(plane - 0.01f, y1 + 0.02f, (z0 + z1) * 0.5f), new Vector3(0.05f, 0.04f, z1 - z0 + 0.08f), chrome);
            Trim(r.Props, "Mirror_Frame_Bottom", new Vector3(plane - 0.01f, y0 - 0.02f, (z0 + z1) * 0.5f), new Vector3(0.05f, 0.04f, z1 - z0 + 0.08f), chrome);
            Trim(r.Props, "Mirror_Frame_S", new Vector3(plane - 0.01f, (y0 + y1) * 0.5f, z0 - 0.02f), new Vector3(0.05f, y1 - y0, 0.04f), chrome);
            Trim(r.Props, "Mirror_Frame_N", new Vector3(plane - 0.01f, (y0 + y1) * 0.5f, z1 + 0.02f), new Vector3(0.05f, y1 - y0, 0.04f), chrome);
            // 3. The room behind the glass.
            GameObject world = MenuLoopSetup.EnsureChild(r.Root, "[Mirror]");
            world.transform.SetPositionAndRotation(new Vector3(plane, 0f, 0f), Quaternion.identity);
            world.transform.localScale = new Vector3(-1f, 1f, 1f);
            int copied = 0;
            foreach (Renderer src in r.Root.GetComponentsInChildren<Renderer>(false))
            {
                if (!src.enabled || src.transform.IsChildOf(world.transform) || src is SkinnedMeshRenderer || src is ParticleSystemRenderer) continue;
                if (src.shadowCastingMode == ShadowCastingMode.ShadowsOnly || src == pane || src.name.StartsWith("Mirror_Frame")) continue;
                if (src.bounds.max.x < plane + 0.3f) continue; // the mirror wall and what stands in it: the glass would show it from behind
                if (src.GetComponentInParent<GlorifiedBody.Cameras.FixedCamera>(true) != null) continue;
                MeshFilter mf = src.GetComponent<MeshFilter>();
                if (mf == null) continue;
                var copy = new GameObject("Glass_" + src.name + "_InGlass"); // never a name that ends with "Floor": the coverage reads those as floors
                copy.transform.SetParent(world.transform, false);
                copy.transform.localPosition = src.transform.position - world.transform.position;
                copy.transform.localRotation = src.transform.rotation;
                copy.transform.localScale = src.transform.lossyScale;
                copy.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                MeshRenderer mr = copy.AddComponent<MeshRenderer>();
                mr.sharedMaterials = src.sharedMaterials;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                RoomFace rf = src.GetComponent<RoomFace>();
                if (rf != null)
                {
                    RoomFace c = copy.AddComponent<RoomFace>();
                    c.width = rf.width; c.height = rf.height; c.tileMetres = rf.tileMetres; c.stretchUv = rf.stretchUv; c.uvOffset = rf.uvOffset; c.colliderDepth = 0f;
                    c.Build();
                }
                copied++;
            }
            var real = new List<Light>(); var copies = new List<Light>();
            foreach (Light l in r.Root.GetComponentsInChildren<Light>(true))
            {
                if (l.transform.IsChildOf(world.transform) || l.transform.position.x < plane + 0.3f) continue;
                var c = new GameObject("Glass_" + l.name);
                c.transform.SetParent(world.transform, false);
                c.transform.localPosition = l.transform.position - world.transform.position;
                c.transform.localRotation = l.transform.rotation;
                Light cl = c.AddComponent<Light>();
                cl.type = l.type; cl.color = l.color; cl.intensity = l.intensity; cl.range = l.range; cl.spotAngle = l.spotAngle; cl.innerSpotAngle = l.innerSpotAngle;
                cl.shadows = LightShadows.None; cl.lightmapBakeType = LightmapBakeType.Realtime; cl.renderingLayerMask = l.renderingLayerMask; cl.enabled = l.enabled;
                real.Add(l); copies.Add(cl);
            }
            GlorifiedBody.Rendering.MirrorDouble dbl = MenuLoopSetup.EnsureComponent<GlorifiedBody.Rendering.MirrorDouble>(world);
            dbl.roomRect = new Vector4(s.X0, s.Z0, s.X1, s.Z1);
            dbl.realLights = real.ToArray();
            dbl.glassLights = copies.ToArray();
            EditorUtility.SetDirty(dbl);
            Changes.Add($"W4\tMirror\tthe Silent Hill mirror (round 290): {copied} things and {copies.Count} lamps copied behind the glass, the double of Lucy at run time");
        }

        private static Material MirrorGlass()
        {
            string path = $"{LitFolder}/M_Act1_mirror_glass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Glass()); AssetDatabase.CreateAsset(m, path); }
            m.CopyPropertiesFromMaterial(Glass());
            m.SetColor("_BaseColor", new Color(0.75f, 0.8f, 0.82f, 0.08f)); // clear, a cool cast: the room behind it is the reflection
            m.SetFloat("_Smoothness", 0.98f);
            m.SetFloat("_Blend", 1f); // premultiply: the gloss stays on a clear pane
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetFloat("_EnvironmentReflections", 0f); // the probe's room would show twice over the copy
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The stair S1: the cast concrete panels of T52 (R7) on its two long walls (the level manifest; it was the ward's black tile).</summary>
        private static void StairWalls(Room stair)
        {
            GameObject root = MenuLoopSetup.EnsureChild(stair.transform.Find("[Room]").gameObject, "[Surfaces]");
            Vector4 rc = stair.rect;
            float h = 3f + 4f, y = (3f - 4f) * 0.5f, len = rc.w - rc.y, z = (rc.y + rc.w) * 0.5f;
            Material tile = Surface("panel_concrete"); // the level manifest (S1, T52 R7): smooth cast concrete panels, as the stairwell W12
            Face(root, "Face_Wall_W", new Vector3(rc.x + 0.152f, y, z), FaceW, len, h, tile, "panel_concrete");
            Face(root, "Face_Wall_E", new Vector3(rc.z - 0.152f, y, z), FaceE, len, h, tile, "panel_concrete");
            foreach (Renderer r in stair.transform.Find("[Room]").GetComponentsInChildren<Renderer>(true))
                if (r.name == "Wall_W" || r.name == "Wall_E") r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        private static int StairLights(Room stair)
        {
            GameObject root = MenuLoopSetup.EnsureChild(stair.gameObject, "[Lights]");
            Vector4 rc = stair.rect;
            float x = (rc.x + rc.z) * 0.5f;
            Material white = Emissive("light_panel_stair", new Color(0.9f, 0.95f, 1f), 2.2f);
            GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, "Lamp_S1_Top", new Vector3(x, 3f, rc.w - 1.5f), new Color(0.9f, 0.95f, 1f), 8f, 110f, 8f, null, new Vector3(0.9f, 0.025f, 0.9f), white, null);
            GlorifiedBody.Editor.Destruction.BreakableAssets.Lamp(root, "Lamp_S1_Foot", new Vector3(x, -1.0f, rc.y + 1.5f), new Color(0.9f, 0.95f, 1f), 8f, 110f, 8f, null, new Vector3(0.9f, 0.025f, 0.9f), white, null);
            // The ward's electric purple and blue (round 278) wash the two long walls.
            Act1Details.Washer(root, "Wash_S1_W", new Vector3(x + 1f, 2.75f, (rc.y + rc.w) * 0.5f), Quaternion.LookRotation(new Vector3(-1f, -1.2f, 0f)), new Color(0.62f, 0.22f, 1f), 7f, 12f);
            Act1Details.Washer(root, "Wash_S1_E", new Vector3(x - 1f, 0.35f, rc.y + 3f), Quaternion.LookRotation(new Vector3(1f, -0.6f, 0f)), new Color(0.12f, 0.45f, 1f), 7f, 12f);
            return 4;
        }

        /// <summary>Light probes over the floor (2.5 m apart, at 0.5, 1.4 and 2.4 m): they light the figures and the props in the bounce.</summary>
        private static void Probes(DemoRoom r, RoomSpec s)
        {
            if (s.Id == "HT") return;
            GameObject obj = MenuLoopSetup.EnsureChild(r.Root, "[Probes]");
            LightProbeGroup group = MenuLoopSetup.EnsureComponent<LightProbeGroup>(obj);
            var points = new List<Vector3>();
            int nx = Mathf.Max(2, Mathf.CeilToInt(s.Width / 2.5f) + 1), nz = Mathf.Max(2, Mathf.CeilToInt(s.Depth / 2.5f) + 1);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    foreach (float y in new[] { 0.5f, 1.4f, 2.4f })
                        points.Add(new Vector3(Mathf.Lerp(s.X0 + 0.4f, s.X1 - 0.4f, i / (nx - 1f)), Mathf.Min(y, s.Height - 0.3f), Mathf.Lerp(s.Z0 + 0.4f, s.Z1 - 0.4f, j / (nz - 1f))));
            group.probePositions = points.ToArray();
        }

        /// <summary>
        /// A reflection probe over the room, box projected: the glossy tile and the glass reflect the room's own light panels. Round
        /// 286: a Custom probe whose cubemap Act1World.BakeProbes renders alone (no lightmap bake, round 280): a Baked probe with
        /// no lighting data reflected black.
        /// </summary>
        private static void Reflection(DemoRoom r, RoomSpec s)
        {
            GameObject obj = MenuLoopSetup.EnsureChild(r.Root, "[Reflection]");
            obj.transform.position = new Vector3((s.X0 + s.X1) * 0.5f, s.Height * 0.5f, (s.Z0 + s.Z1) * 0.5f);
            ReflectionProbe probe = MenuLoopSetup.EnsureComponent<ReflectionProbe>(obj);
            probe.mode = ReflectionProbeMode.Custom; // round 286: baked alone (Act1World.BakeProbes), no lightmap bake
            probe.boxProjection = true;
            probe.size = new Vector3(s.Width, s.Height + 0.2f, Mathf.Max(s.Depth, 2.4f));
            probe.resolution = 128;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor; // round 399: the default sky colour (navy) showed on every metal
            probe.backgroundColor = new Color(0.1f, 0.1f, 0.105f);
            probe.importance = 1;
            probe.blendDistance = 0.5f;
        }

        /// <summary>The hall of the Hold: matte black panels, unlit by the box's own light (the cull draws it with the tube).</summary>
        private static void Hall(GameObject world, Dictionary<string, RoomSpec> s)
        {
            Transform hall = world.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "[Hall]");
            if (hall == null) return;
            Material black = Surface("black_panel", "HT", new Color(0.14f, 0.17f, 0.22f), null, "hall"); // round 290: a touch of cold blue
            foreach (Renderer r in hall.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Hall_")) r.sharedMaterial = black;
                else if (r.name.StartsWith("Cable_")) r.sharedMaterial = Surface("chrome");
        }
    }
}
#endif
