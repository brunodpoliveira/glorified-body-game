using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GlorifiedBody.Editor;
using GlorifiedBody.Enemy;
using GlorifiedBody.UI;

namespace GlorifiedBody.Tests.EditMode
{
    /// <summary>
    /// The game-over content (Bruno, 2026-10-25: "killed by assault_rifle_guard", tested in code before the assets):
    /// a killer id names the class and the weapon, the lookup falls back from the whole id to the class to the
    /// fallback, the writer's CSV reads with its quotes and commas, and the built asset has an entry for every killer
    /// id of the test rooms.
    /// </summary>
    public class DeathScreenContentTests
    {
        [Test]
        public void KillerId_NamesTheClassAndTheWeapon()
        {
            Assert.AreEqual("soldier_rifle", DummyShooter.KillerIdFor("soldier", DummyShooter.Weapon.Rifle));
            Assert.AreEqual("guard_pistol", DummyShooter.KillerIdFor("guard", DummyShooter.Weapon.Pistol));
            Assert.AreEqual("soldier_gas", DummyShooter.KillerIdFor("soldier", DummyShooter.Weapon.GasLauncher));
            Assert.AreEqual("power_armour_launchers", DummyShooter.KillerIdFor("power_armour", DummyShooter.Weapon.ArmourLaunchers));
        }

        [Test]
        public void Find_TheWholeId_ThenTheClass_ThenTheFallback()
        {
            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            var soldier = new DeathScreenContent.Entry { killerId = "soldier", hint = "class" };
            var rifle = new DeathScreenContent.Entry { killerId = "soldier_rifle", hint = "rifle" };
            var armour = new DeathScreenContent.Entry { killerId = "power_armour", hint = "armour" };
            content.entries = new List<DeathScreenContent.Entry> { soldier, rifle, armour };
            Assert.AreSame(rifle, content.Find("soldier_rifle"), "the whole id first");
            Assert.AreSame(soldier, content.Find("soldier_gas"), "then the class");
            Assert.AreSame(armour, content.Find("power_armour_launchers"), "a class with an underscore");
            Assert.AreSame(content.fallback, content.Find("scientist_pistol"), "no class entry: the fallback");
            Assert.AreSame(content.fallback, content.Find(""), "no killer: the fallback");
            Object.DestroyImmediate(content);
        }

        [Test]
        public void ReadCsv_KeepsQuotedCommasAndQuotes()
        {
            string text = "enemy,picture,voice_line,hint\r\nguard,\"the guard, the goggles\",\"COMPUTER: \"\"Subject contained.\"\"\",\"Step out, then fire.\"\nfire,a,b,c";
            List<string[]> rows = DeathScreenSetup.ReadCsv(text);
            Assert.AreEqual(3, rows.Count);
            Assert.AreEqual(4, rows[1].Length);
            Assert.AreEqual("the guard, the goggles", rows[1][1]);
            Assert.AreEqual("COMPUTER: \"Subject contained.\"", rows[1][2]);
            Assert.AreEqual("Step out, then fire.", rows[1][3]);
            Assert.AreEqual("c", rows[2][3]);
        }

        /// <summary>
        /// The writer's file as the game reads it (2026-11-13, the brain row check): every row has the header's column
        /// count, and the brain row gives the game its whole hint. The game uses columns 0 to 3 (enemy, picture,
        /// voice_line, hint); speaker and outcome are for the writer. An unquoted comma in a cell splits it, and the
        /// game keeps only the part before the first comma. The log prints what the game stores for the brain.
        /// </summary>
        [Test]
        public void TheWritersFile_EveryRowHasTheHeadersColumns_AndTheBrainHintIsWhole()
        {
            string path = System.IO.Path.GetFullPath(DeathScreenSetup.WriterCsv);
            if (!System.IO.File.Exists(path)) Assert.Ignore("no writer file at " + path);
            List<string[]> rows = DeathScreenSetup.ReadCsv(System.IO.File.ReadAllText(path));
            int columns = rows[0].Length;
            var bad = new List<string>();
            for (int i = 1; i < rows.Count; i++)
                if (rows[i].Length != columns) bad.Add($"{rows[i][0]} (line {i + 1}: {rows[i].Length} columns)");

            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            DeathScreenSetup.Fill(content);
            DeathScreenContent.Entry brain = content.Exact("brain");
            string[] raw = rows.Find(r => r[0].Trim() == "brain");
            Debug.Log($"[DeathScreenCsv] header columns {columns}; brain row columns {(raw != null ? raw.Length : 0)}");
            if (raw != null)
                for (int c = 0; c < raw.Length; c++)
                    Debug.Log($"[DeathScreenCsv] brain column {c} ({(c < columns ? rows[0][c] : "EXTRA")}): '{raw[c]}'");
            if (brain != null)
            {
                Debug.Log($"[DeathScreenCsv] game entry brain.pictureNote = '{brain.pictureNote}'");
                Debug.Log($"[DeathScreenCsv] game entry brain.voiceText   = '{brain.voiceText}'");
                Debug.Log($"[DeathScreenCsv] game entry brain.hint        = '{brain.hint}'");
            }
            Object.DestroyImmediate(content);
            Assert.IsEmpty(bad, $"rows with a column count other than the header's {columns}: " + string.Join(", ", bad)
                + ". Put a cell with a comma in double quotes.");
        }

        [Test]
        public void TheHumanShieldHint_IsOneOfTheSoldiersHints_NotTheGuards()
        {
            // Round 163, CANON: "They will not shoot through a living person. Lift one, and keep it low." One of the possible
            // hints of the soldier's death screen; the guard does not get it; the screen picks a hint at random.
            if (!System.IO.File.Exists(System.IO.Path.GetFullPath(DeathScreenSetup.WriterCsv))) Assert.Ignore("no writer file");
            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            DeathScreenSetup.Fill(content);
            foreach (string id in new[] { "soldier", "soldier_rifle", "soldier_shotgun" })
            {
                DeathScreenContent.Entry e = content.Exact(id);
                Assert.IsNotNull(e, id);
                CollectionAssert.Contains(e.moreHints, DeathScreenSetup.HumanShieldHint, id + " can show the hint of the human shield");
                Assert.AreNotEqual(DeathScreenSetup.HumanShieldHint, e.hint, id + " keeps its own hint");
            }
            foreach (string id in new[] { "guard", "soldier_grenades", "soldier_gas" })
            {
                DeathScreenContent.Entry e = content.Exact(id);
                if (e != null) CollectionAssert.DoesNotContain(e.moreHints, DeathScreenSetup.HumanShieldHint, id + " does not hold fire for a held person");
            }
            DeathScreenContent.Entry soldier = content.Exact("soldier");
            var seen = new System.Collections.Generic.HashSet<string>();
            string last = "";
            for (int i = 0; i < 40; i++)
            {
                string hint = DeathMenuUI.PickHint(soldier);
                Assert.AreNotEqual(last, hint, "never the same hint twice in a row");
                seen.Add(last = hint);
            }
            Assert.AreEqual(2, seen.Count, "both hints show");
            Object.DestroyImmediate(content);
        }

        [Test]
        public void TheArmourGuns_HaveTheirOwnDeathScreen_FromTheWritersRow()
        {
            // Round 122 (PROPOSED by the writer: one new death screen for the guns of the armour, and three death lines).
            Assert.AreEqual("power_armour_guns", DummyShooter.KillerIdFor("power_armour", DummyShooter.Weapon.ArmourGuns));
            Assert.AreEqual("soldier_shotgun", DummyShooter.KillerIdFor("soldier", DummyShooter.Weapon.Shotgun));
            if (!System.IO.File.Exists(System.IO.Path.GetFullPath(DeathScreenSetup.WriterCsv))) Assert.Ignore("no writer file");
            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            DeathScreenSetup.Fill(content);
            DeathScreenContent.Entry guns = content.Exact("power_armour_guns");
            Assert.IsNotNull(guns, "the writer's row power_armour_guns");
            StringAssert.StartsWith("POWER ARMOUR:", guns.voiceText);
            StringAssert.Contains("sweep", guns.hint);
            DeathScreenContent.Entry shotgun = content.Exact("soldier_shotgun");
            Assert.IsNotNull(shotgun, "round 125: the writer's row soldier_shotgun");
            StringAssert.Contains("wedge", shotgun.hint);
            Assert.AreEqual(2, shotgun.moreLines.Count, "the two other lines of death_lines.csv (the first is the row's)");
            Assert.IsTrue(shotgun.moreLines.TrueForAll(l => l.StartsWith("SOLDIER: ")), "with the row's speaker");
            Assert.IsNotNull(content.Exact("soldier_grenades"), "the grenadiers of G18 take the row soldier_grenades");
            Assert.AreEqual("soldier_grenades", DummyShooter.KillerIdFor("soldier", DummyShooter.Weapon.GrenadeLauncher));
            string last = "";
            for (int i = 0; i < 30; i++)
            {
                string line = DeathMenuUI.PickLine(shotgun);
                Assert.AreNotEqual(last, line, "never the same line twice in a row");
                last = line;
            }
            Debug.Log($"[DeathScreenCsv] soldier_shotgun: '{shotgun.hint}' / {1 + shotgun.moreLines.Count} lines");
            Debug.Log($"[DeathScreenCsv] power_armour_guns: '{guns.voiceText}' / '{guns.hint}'");
            Object.DestroyImmediate(content);
        }

        [Test]
        public void TheDeathLines_FollowTheKillersPersonality_AndTheFontHasEveryCharacter()
        {
            // Round 138: game/death_lines.csv, the personality is the first word of the direction.
            Assert.AreEqual("overconfident", DeathScreenSetup.PersonalityOf("overconfident; too loud; CANON (round 138)"));
            Assert.AreEqual("", DeathScreenSetup.PersonalityOf("the PA; CANON"), "a hazard has no personality");
            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            DeathScreenSetup.Fill(content);
            DeathScreenContent.Entry guard = content.Find("guard_pistol");
            if (guard.moreLines.Count == 0) Assert.Ignore("no writer file");
            Assert.AreEqual(guard.moreLines.Count, guard.linePersonalities.Count, "one personality for each line");
            int overconfident = guard.linePersonalities.FindAll(p => p == "overconfident").Count;
            Debug.Log($"[DeathScreenCsv] guard: {guard.moreLines.Count} lines, {overconfident} overconfident");
            Assert.GreaterOrEqual(overconfident, 3, "three or more for each personality (round 138)");
            for (int i = 0; i < 20; i++)
            {
                string line = DeathMenuUI.PickLine(guard, "overconfident");
                int at = guard.moreLines.IndexOf(line);
                Assert.IsTrue(at >= 0 && guard.linePersonalities[at] == "overconfident", "an overconfident killer says his own lines: " + line);
            }
            Assert.IsNotEmpty(DeathMenuUI.PickLine(guard, "nobody"), "no line of that personality: any line");
            // 23 lines use an em dash: the subtitle and caption font (LegacyRuntime.ttf) must have every character.
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var missing = new HashSet<char>();
            foreach (DeathScreenContent.Entry e in content.entries)
                foreach (string line in e.moreLines)
                    foreach (char c in line)
                        if (!font.HasCharacter(c)) missing.Add(c);
            Assert.IsEmpty(missing, "characters the font does not have: " + string.Join(" ", missing));
            Assert.IsTrue(font.HasCharacter('\u2014'), "the em dash");
            Object.DestroyImmediate(content);
        }

        [Test]
        public void TheSlap_HasItsOwnDeathScreen_WithAHint_AndFallsBackToTheArmour()
        {
            // Round 310: a fatal slap of the power armour has the killer id power_armour_slap; its hint teaches the slap.
            Assert.AreEqual("power_armour_slap", DummyShooter.SlapKillerId);
            Assert.IsTrue(DummyShooter.IsArmourId(DummyShooter.KillerIdFor("power_armour", DummyShooter.Weapon.ArmourLaunchers)));
            Assert.IsTrue(DummyShooter.IsArmourId(DummyShooter.KillerIdFor("power_armour", DummyShooter.Weapon.ArmourGuns)));
            Assert.IsFalse(DummyShooter.IsArmourId(DummyShooter.KillerIdFor("soldier", DummyShooter.Weapon.Rifle)));
            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            DeathScreenSetup.Fill(content);
            DeathScreenContent.Entry slap = content.Find(DummyShooter.SlapKillerId);
            Debug.Log($"[DeathScreenCsv] power_armour_slap: '{slap.voiceText}' / '{slap.hint}' / {slap.moreHints.Count} more hints");
            Assert.AreEqual("power_armour_slap", slap.killerId, "its own entry (the writer's row, else the placeholder)");
            Assert.IsFalse(string.IsNullOrEmpty(slap.hint), "a hint");
            StringAssert.Contains("arm", slap.hint, "the hint names the arm of the slap");
            Assert.IsFalse(string.IsNullOrEmpty(slap.pictureNote), "a picture note");
            // Round 315: six death lines, two for each personality of the armour; the screen picks the killer's.
            if (System.IO.File.Exists(System.IO.Path.GetFullPath(DeathScreenSetup.WriterCsv)))
            {
                Assert.GreaterOrEqual(slap.moreLines.Count, 6, "the writer's death lines of the slap (death_lines.csv, round 315)");
                StringAssert.StartsWith("POWER ARMOUR:", slap.voiceText);
                StringAssert.DoesNotContain("PLACEHOLDER", slap.voiceText);
                foreach (string personality in new[] { "professional", "confident", "cocky" })
                {
                    string line = DeathMenuUI.PickLine(slap, personality);
                    int i = slap.moreLines.IndexOf(line);
                    Debug.Log($"[DeathScreenCsv] power_armour_slap / {personality}: {line}");
                    Assert.GreaterOrEqual(i, 0, personality + ": a line of death_lines.csv");
                    Assert.AreEqual(personality, slap.linePersonalities[i], "the killer's personality");
                    StringAssert.StartsWith("POWER ARMOUR: ", line, "with the row's speaker");
                }
            }
            // Without its entry, the id falls back to the armour's.
            content.entries.Remove(slap);
            DeathScreenContent.Entry armour = content.Find(DummyShooter.SlapKillerId);
            if (content.Exact("power_armour") != null) Assert.AreEqual("power_armour", armour.killerId, "the fallback is the armour's entry");
            Object.DestroyImmediate(content);
        }

        [Test]
        public void TheBuiltContent_HasAnEntry_ForEveryKillerOfTheTestRooms()
        {
            var content = ScriptableObject.CreateInstance<DeathScreenContent>();
            int rows = DeathScreenSetup.Fill(content);
            var ids = new List<string> { "dummy_shooter", "soldier_rifle", "soldier_gas", "power_armour_launchers" };
            // The class rows (guard, soldier) come from the writer's file, in the RFab repo next to this one.
            if (System.IO.File.Exists(System.IO.Path.GetFullPath(DeathScreenSetup.WriterCsv)))
            {
                Assert.GreaterOrEqual(rows, 6, "the writer's rows (round 28: six archetypes)");
                Assert.IsNotEmpty(content.Find("guard_pistol").voiceText, "the guard's voice line from the writer");
                ids.Add("guard_pistol");
                ids.Add("soldier_pistol");
            }
            foreach (string id in ids)
            {
                DeathScreenContent.Entry e = content.Find(id);
                Assert.AreNotSame(content.fallback, e, id + " has its own entry or its class entry");
                Assert.IsFalse(string.IsNullOrEmpty(e.hint), id + " has a hint");
                Assert.IsFalse(string.IsNullOrEmpty(e.pictureNote), id + " has a picture note");
            }
            Assert.AreEqual("soldier_rifle", content.Find("soldier_rifle").killerId, "the rifle has its own hint");
            Object.DestroyImmediate(content);
        }
    }
}
