#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace GlorifiedBody.Editor
{
    /// <summary>
    /// The words of the in-world signs (T59, BRIEF §2, rounds 344 to 348): TextMeshPro with a lit material, so the room light falls on
    /// them. The SDF font assets of Roboto Condensed 700 (plates, wayfinding, headings) and Arimo 600 (notices, sentences) are made
    /// here from the round 129 font files in Resources/UI/Fonts. A screen is the one sign that glows (the unlit TMP material).
    /// No best fit at run time: the build sets one size per sign, the largest that fits its plate.
    /// </summary>
    public static class SignText
    {
        public enum Face { RobotoCondensed, Arimo }

        public const string Folder = "Assets/_Game/Art/Shared/Signs";
        public const string FontFolder = Folder + "/Fonts";
        public const string SourceFolder = "Assets/_Game/Resources/UI/Fonts";
        public const string LitShader = "TextMeshPro/SRP/TMP_SDF-URP Lit";
        public const string UnlitShader = "TextMeshPro/SRP/TMP_SDF-URP Unlit";
        /// <summary>The LED clock of the save machine (CANON, rounds 221 and 348): DSEG7 Classic, SIL OFL 1.1, from the official release v0.46.</summary>
        public const string LedFontPath = SourceFolder + "/DSEG7Classic-Bold.ttf";
        /// <summary>The characters every sign asset holds from the start (the atlas is dynamic: others are added when a sign needs them).</summary>
        private const string Extra = "—–‘’“”°×é…";

        public static string SourceOf(Face f) => f == Face.Arimo ? SourceFolder + "/Arimo-wght600.ttf" : SourceFolder + "/RobotoCondensed-wght700.ttf";
        public static string NameOf(Face f) => f == Face.Arimo ? "Arimo600" : "RobotoCondensed700";
        public static string AssetPath(Face f) => $"{FontFolder}/SDF_{NameOf(f)}.asset";

        /// <summary>The SDF font asset of the face, made on first use (72 pt sampling, padding 8, a 1024 atlas, dynamic, ASCII added).</summary>
        public static TMP_FontAsset Font(Face f)
        {
            string path = AssetPath(f);
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa != null) return fa;
            Font src = AssetDatabase.LoadAssetAtPath<Font>(SourceOf(f));
            if (src == null) { Debug.LogError("[SignText] no font file " + SourceOf(f)); return null; }
            Directory.CreateDirectory(FontFolder);
            fa = TMP_FontAsset.CreateFontAsset(src, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "SDF_" + NameOf(f);
            AssetDatabase.CreateAsset(fa, path);
            fa.atlasTextures[0].name = fa.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            fa.material.name = fa.name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            var chars = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) chars.Append(c);
            chars.Append(Extra);
            fa.TryAddCharacters(chars.ToString(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[SignText] {fa.name}: no glyph for '{missing}'");
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[SignText] made the font asset {path}");
            return fa;
        }

        /// <summary>The material of the face: lit (URP Lit TMP shader graph), or unlit for a screen (it glows).</summary>
        public static Material TextMaterial(Face f, bool glow)
        {
            string path = $"{FontFolder}/M_SDF_{NameOf(f)}_{(glow ? "URPUnlit" : "URPLit")}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            TMP_FontAsset fa = Font(f);
            if (fa == null) return null;
            Shader shader = Shader.Find(glow ? UnlitShader : LitShader);
            if (shader == null) { Debug.LogError($"[SignText] no shader '{(glow ? UnlitShader : LitShader)}' (import the TMP Essential Resources)"); return fa.material; }
            if (m == null)
            {
                m = new Material(fa.material) { name = Path.GetFileNameWithoutExtension(path) };
                m.shader = shader;
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_MainTex", fa.atlasTexture);
            if (m.HasProperty("_GradientScale")) m.SetFloat("_GradientScale", fa.atlasPadding + 1);
            if (m.HasProperty("_TextureWidth")) m.SetFloat("_TextureWidth", fa.atlasWidth);
            if (m.HasProperty("_TextureHeight")) m.SetFloat("_TextureHeight", fa.atlasHeight);
            if (m.HasProperty("_FaceColor")) m.SetColor("_FaceColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The words of a sign as a TextMeshPro (3D) on the child "Words" of the sign: the box in metres on the sign's face (local -z is the
        /// reader's side), centred, wrapped, at the largest size that fits (em at most maxEm metres). No auto size is left on.
        /// </summary>
        public static TextMeshPro Make(GameObject sign, string name, string words, Vector2 box, Face face, Color colour, bool glow, bool italic, float maxEm)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(sign.transform, false);
            obj.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            obj.transform.localRotation = Quaternion.identity;
            TextMeshPro tmp = obj.AddComponent<TextMeshPro>();
            Style(tmp, face, colour, glow, italic);
            tmp.text = words;
            tmp.rectTransform.sizeDelta = box;
            Fit(tmp, maxEm);
            return tmp;
        }

        /// <summary>The face, colour and material of a sign's text; no shadow from the letters, the room light on them.</summary>
        public static void Style(TextMeshPro tmp, Face face, Color colour, bool glow, bool italic)
        {
            TMP_FontAsset fa = Font(face);
            if (fa != null) tmp.font = fa;
            Material m = TextMaterial(face, glow);
            if (m != null) tmp.fontSharedMaterial = m;
            tmp.color = colour;
            tmp.fontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.richText = false;
            tmp.margin = Vector4.zero;
            MeshRenderer mr = tmp.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            EditorUtility.SetDirty(tmp);
        }

        /// <summary>
        /// The largest size (em at most maxEm metres; a TextMeshPro em is fontSize / 10 units) at which the words fit the box, found once
        /// by TMP's own auto size at build time; then auto size is off, so nothing shrinks in play (BRIEF §2.3).
        /// </summary>
        public static void Fit(TextMeshPro tmp, float maxEm)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.05f;
            tmp.fontSizeMax = Mathf.Max(0.06f, maxEm * 10f);
            tmp.ForceMeshUpdate(true, true);
            float size = tmp.fontSize;
            tmp.enableAutoSizing = false;
            tmp.fontSize = Mathf.Floor(size * 1000f) / 1000f;
            tmp.ForceMeshUpdate(true, true);
            EditorUtility.SetDirty(tmp);
        }

        /// <summary>The height of a capital letter of the text in the world (m).</summary>
        public static float CapHeight(TMP_Text tmp)
        {
            if (tmp == null || tmp.font == null) return 0f;
            FaceInfo fi = tmp.font.faceInfo;
            float cap = fi.capLine > 0f ? fi.capLine : fi.ascentLine * 0.7f;
            return tmp.fontSize * 0.1f * cap / Mathf.Max(1f, fi.pointSize) * tmp.transform.lossyScale.y;
        }

        /// <summary>The DSEG7 Classic font of the LED clock (null with an error when the file is missing).</summary>
        public static Font LedFont()
        {
            Font f = AssetDatabase.LoadAssetAtPath<Font>(LedFontPath);
            if (f == null) Debug.LogError("[SignText] no LED font " + LedFontPath);
            return f;
        }
    }
}
#endif
