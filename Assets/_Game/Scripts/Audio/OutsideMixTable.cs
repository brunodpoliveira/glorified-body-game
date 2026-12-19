using System;
using System.Collections.Generic;
using UnityEngine;

namespace GlorifiedBody.Audio
{
    /// <summary>
    /// The levels of the rain and the sirens by room (rounds 791 and 792, Bruno: "they sirens should be louder when on the entrance,
    /// the rain louder when on the skybridge. so the sound effects need to be separate so volume mixing can be done smoothly").
    /// One row for each room that hears the outside. A room with no row hears nothing. The numbers are for Bruno to tune by ear:
    /// change them in this asset (Resources/Audio/outside_mix.asset); OutsideMixSetup.Build keeps the rows that stand.
    /// </summary>
    public sealed class OutsideMixTable : ScriptableObject
    {
        public const string ResourcePath = "Audio/outside_mix";

        [Serializable]
        public sealed class Row
        {
            [Tooltip("The id of the room (Room.id).")]
            public string room = "";
            [Range(0f, 1f), Tooltip("The rain on glass (a glass roof, a window).")] public float rainGlass;
            [Range(0f, 1f), Tooltip("The rain on a wall, heard through it.")] public float rainWall;
            [Range(0f, 1f), Tooltip("The far sirens.")] public float sirens;
            [Tooltip("Why the room has this row (a glass roof, a window). Not read by the game.")]
            public string note = "";
        }

        [Tooltip("The time of a change from one room's levels to the next (seconds, real time).")]
        [Min(0.05f)] public float fadeSeconds = 2f;
        [Tooltip("The volume of each layer at 100 %. 1: the T91 loops come at one loudness (-20 LUFS), so a room's number alone is the mix.")]
        [Range(0f, 1f)] public float rainGlassVolume = 1f, rainWallVolume = 1f, sirensVolume = 1f;
        [Tooltip("The sirens start when she is, or was, in a room of one of these floors (Room.floor). Before that the siren layer is 0 in every room.")]
        public List<string> sirenFloors = new List<string>();
        [Tooltip("The single sounds (a siren burst, an ambulance, thunder) play at a random gap between these two times (seconds, game time).")]
        public Vector2 singleGap = new Vector2(30f, 90f);
        public List<Row> rows = new List<Row>();

        public Row Find(string roomId)
        {
            if (string.IsNullOrEmpty(roomId)) return null;
            foreach (Row r in rows) if (r != null && r.room == roomId) return r;
            return null;
        }
    }
}
