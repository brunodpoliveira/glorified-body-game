using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GlorifiedBody.Saving
{
    /// <summary>The result of one challenge run (round 378: "the performance is timed and tracked").</summary>
    [Serializable]
    public sealed class ChallengeResult
    {
        public string map = "";
        public string outfit = "";
        public string loadout = "";
        public string date = "";
        public float seconds;
        public int kills;
        public int enemies;
        public float damage;
        public float mk;
        public float maxHp;
        public bool cleared;
        public string grade = "";
    }

    /// <summary>
    /// The challenge results on disk (round 378: the result is kept), a small JSON beside the saves (SaveSystem.Folder, so the
    /// tests and the bots never touch the player's file): the best run for each map and outfit, and the count of runs.
    /// The grade and the order of two runs are PROPOSED (DEMO_PLAN §13b).
    /// </summary>
    public static class ChallengeRecords
    {
        public const string FileName = "challenge.json";
        /// <summary>The par time of a map: a clear in this time or less is an A (act 1: 20 minutes, PROPOSED).</summary>
        public static float ParSeconds(string map) => 1200f;

        [Serializable]
        private sealed class Book
        {
            public int runs;
            public List<ChallengeResult> best = new List<ChallengeResult>();
        }

        public static string PathOf => Path.Combine(SaveSystem.Folder, FileName);

        private static Book Read()
        {
            try
            {
                if (File.Exists(PathOf)) return JsonUtility.FromJson<Book>(File.ReadAllText(PathOf)) ?? new Book();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ChallengeRecords] {PathOf} does not read: {ex.Message}");
            }
            return new Book();
        }

        private static void Write(Book book)
        {
            Directory.CreateDirectory(SaveSystem.Folder);
            File.WriteAllText(PathOf, JsonUtility.ToJson(book, true));
        }

        /// <summary>The runs on disk, all maps.</summary>
        public static int Runs => Read().runs;

        /// <summary>The best run of the map in the outfit, or null.</summary>
        public static ChallengeResult Best(string map, string outfit) => Read().best.Find(r => r.map == map && r.outfit == outfit);

        /// <summary>
        /// The grade (PROPOSED). A clear: S in three quarters of the par time or less with less damage than her full HP, A in the par
        /// time, B in one and a half times the par, else C. No clear: D with half the enemies down or more, else E.
        /// </summary>
        public static string Grade(ChallengeResult r)
        {
            if (r == null) return "";
            float par = ParSeconds(r.map);
            if (r.cleared)
            {
                if (r.seconds <= par * 0.75f && r.damage < Mathf.Max(1f, r.maxHp)) return "S";
                if (r.seconds <= par) return "A";
                if (r.seconds <= par * 1.5f) return "B";
                return "C";
            }
            return r.enemies > 0 && r.kills * 2 >= r.enemies ? "D" : "E";
        }

        /// <summary>A beats b (PROPOSED): a clear beats no clear; two clears, the faster (then the less damage); no clears, more kills (then less time).</summary>
        public static bool Better(ChallengeResult a, ChallengeResult b)
        {
            if (b == null) return a != null;
            if (a == null) return false;
            if (a.cleared != b.cleared) return a.cleared;
            if (a.cleared)
            {
                if (!Mathf.Approximately(a.seconds, b.seconds)) return a.seconds < b.seconds;
                return a.damage < b.damage;
            }
            if (a.kills != b.kills) return a.kills > b.kills;
            return a.seconds < b.seconds;
        }

        /// <summary>Counts the run and keeps it when it beats the best of its map and outfit. True when it is the new best.</summary>
        public static bool Submit(ChallengeResult result)
        {
            if (result == null) return false;
            if (string.IsNullOrEmpty(result.grade)) result.grade = Grade(result);
            if (string.IsNullOrEmpty(result.date)) result.date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            Book book = Read();
            book.runs++;
            int at = book.best.FindIndex(r => r.map == result.map && r.outfit == result.outfit);
            bool best = at < 0 || Better(result, book.best[at]);
            if (best)
            {
                if (at >= 0) book.best[at] = result;
                else book.best.Add(result);
            }
            Write(book);
            Debug.Log($"[ChallengeRecords] run {book.runs}: {result.map} {result.outfit} {Clock(result.seconds)} kills {result.kills}/{result.enemies} grade {result.grade}{(best ? ", the new best" : "")} ({PathOf})");
            return best;
        }

        /// <summary>The time as the screens show it: 12:34.56.</summary>
        public static string Clock(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            int m = Mathf.FloorToInt(seconds / 60f);
            float s = seconds - m * 60f;
            return m.ToString("00") + ":" + s.ToString("00.00", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Tests only: the file goes.</summary>
        public static void Clear()
        {
            if (File.Exists(PathOf)) File.Delete(PathOf);
        }
    }
}
