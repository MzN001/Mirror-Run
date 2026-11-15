// Texture Import Fixer
// Place anywhere under a folder named "Editor" (this file lives in Assets/Editor/).
//
//  - TextureImportPostprocessor: applies the rules automatically whenever a texture is imported.
//  - Tools > Texture Import Fixer: scans the project, lists every setting that is wrong, fixes it in one click.
//  - Right-click a texture > Texture Fixer > Mark as ...: assigns a profile to a single texture.
//
// How a texture gets its profile (first match wins):
//  1. A tag set with the right-click menu (stored in the .meta file's userData, so it survives git).
//  2. A folder or file-name rule in PathRules below (e.g. anything in a "PixelArt" folder).
//  3. Otherwise it is left alone: 3D textures, normal maps and lightmaps are never touched.

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace TextureTools
{
    public enum TexProfile { Ignore, PixelArt, SmoothSprite, UI, Critical }

    public static class TextureRules
    {
        // ------------------------------------------------------------------ edit these for your project
        // Tokens are matched against the lowercase asset path. First match wins.
        static readonly (string token, TexProfile profile)[] PathRules =
        {
            ("/pixelart/", TexProfile.PixelArt),
            ("/sprites/mina/", TexProfile.Critical),    // Mina and Eli: pre-downscaled, smooth filtering, no compression
            ("/sprites/eli/", TexProfile.Critical),
            ("/sprites/hug/", TexProfile.Critical),     // the ending reunion frames
            ("/sprites/duo/", TexProfile.Critical),     // the opening pull-back frames
            ("_px.",       TexProfile.PixelArt),      // hero_px.png
            ("/critical/", TexProfile.Critical),
            ("_hq.",       TexProfile.Critical),      // logo_hq.png
            ("/ui/",       TexProfile.UI),
            ("/sprites/",  TexProfile.SmoothSprite),
        };

        // Files ending in these hold data, not colour, so they must not be sRGB-decoded.
        static readonly string[] DataSuffixes = { "_mask", "_data", "_flow", "_noise", "_height" };

        // Per-platform formats. RGBA32 = no compression at all.
        static (string platform, TextureImporterFormat format)[] Formats(TexProfile p)
        {
            switch (p)
            {
                case TexProfile.PixelArt:   // block compression smears single pixels; pixel art is small anyway
                case TexProfile.Critical:   // logos, key art, text baked into images
                    return new[] { ("Standalone", TextureImporterFormat.RGBA32), ("Android", TextureImporterFormat.RGBA32),
                                   ("iPhone", TextureImporterFormat.RGBA32), ("WebGL", TextureImporterFormat.RGBA32) };
                case TexProfile.UI:         // sharp edges and gradients: highest-quality block formats
                    return new[] { ("Standalone", TextureImporterFormat.BC7), ("Android", TextureImporterFormat.ASTC_4x4),
                                   ("iPhone", TextureImporterFormat.ASTC_4x4),
                                   ("WebGL", TextureImporterFormat.RGBA32) }; // swap to DXT5 if download size matters more
                default:                    // smooth sprites: good quality at a reasonable size
                    return new[] { ("Standalone", TextureImporterFormat.BC7), ("Android", TextureImporterFormat.ASTC_6x6),
                                   ("iPhone", TextureImporterFormat.ASTC_6x6), ("WebGL", TextureImporterFormat.DXT5) };
            }
        }

        // Bump this after changing the rules: Unity then reimports every texture with the new rules.
        public const uint RulesVersion = 1;
        public static bool LogChanges = true;
        // ------------------------------------------------------------------

        const string Tag = "TexFix:";
        const string PrefKey = "TextureImportFixer.AutoApply";

        public static bool AutoApply
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        // ---- tags stored in .meta userData:  "TexFix:profile=PixelArt;gamma=0.8"
        public static Dictionary<string, string> ReadTags(AssetImporter imp)
        {
            var d = new Dictionary<string, string>();
            string u = imp.userData;
            if (string.IsNullOrEmpty(u) || !u.StartsWith(Tag)) return d;
            foreach (var part in u.Substring(Tag.Length).Split(';'))
            {
                var kv = part.Split('=');
                if (kv.Length == 2) d[kv[0].Trim()] = kv[1].Trim();
            }
            return d;
        }

        public static bool OwnsUserData(AssetImporter imp) =>
            string.IsNullOrEmpty(imp.userData) || imp.userData.StartsWith(Tag);

        public static void WriteTags(AssetImporter imp, Dictionary<string, string> tags)
        {
            var parts = new List<string>();
            foreach (var kv in tags) parts.Add(kv.Key + "=" + kv.Value);
            imp.userData = parts.Count == 0 ? "" : Tag + string.Join(";", parts);
        }

        public static TexProfile Classify(string path, TextureImporter imp)
        {
            if (imp == null || !path.StartsWith("Assets/")) return TexProfile.Ignore;
            switch (imp.textureType)
            {
                case TextureImporterType.NormalMap:
                case TextureImporterType.Lightmap:
                case TextureImporterType.DirectionalLightmap:
                case TextureImporterType.Shadowmask:
                    return TexProfile.Ignore;
            }
            if (ReadTags(imp).TryGetValue("profile", out var tagged) && Enum.TryParse(tagged, out TexProfile tp))
                return tp;

            string p = "/" + path.ToLowerInvariant();
            foreach (var (token, profile) in PathRules)
                if (p.Contains(token)) return profile;
            return TexProfile.Ignore;
        }

        public static float Gamma(TextureImporter imp) =>
            ReadTags(imp).TryGetValue("gamma", out var g) &&
            float.TryParse(g, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : 1f;

        static bool IsData(string path)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            foreach (var s in DataSuffixes) if (name.EndsWith(s)) return true;
            return false;
        }

        // Max size = smallest power of two that holds the source, so Unity never downscales it (the #1 cause of blur).
        static int FitSize(TextureImporter imp, int fallback)
        {
            imp.GetSourceTextureWidthAndHeight(out int w, out int h);
            if (w <= 0 || h <= 0) return fallback;            // source size unknown yet; keep current
            return Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(w, h)), 32, 16384);
        }

        // Computes every change the profile needs. write=false is a dry run (used by the scan window).
        public static List<string> Apply(TextureImporter imp, TexProfile p, bool write)
        {
            var log = new List<string>();
            if (p == TexProfile.Ignore) return log;

            void Set<T>(string name, T cur, T want, Action<T> assign)
            {
                if (EqualityComparer<T>.Default.Equals(cur, want)) return;
                log.Add($"{name}: {cur} -> {want}");
                if (write) assign(want);
            }

            bool pixel = p == TexProfile.PixelArt;
            bool lossless = pixel || p == TexProfile.Critical;

            // 1. Texture type
            Set("Texture Type", imp.textureType, TextureImporterType.Sprite, v => imp.textureType = v);
            if (imp.spriteImportMode == SpriteImportMode.None)   // keep "Multiple" on sprite sheets
                Set("Sprite Mode", imp.spriteImportMode, SpriteImportMode.Single, v => imp.spriteImportMode = v);

            // 4. Colour space: colour art is sRGB; masks/data are linear.
            Set("sRGB", imp.sRGBTexture, !IsData(imp.assetPath), v => imp.sRGBTexture = v);
            // Fills transparent pixels with neighbouring colour so bilinear filtering doesn't pull in dark halos.
            if (imp.DoesSourceTextureHaveAlpha())
                Set("Alpha Is Transparency", imp.alphaIsTransparency, true, v => imp.alphaIsTransparency = v);

            // 3. Filtering. Mipmaps make 2D art blurry whenever it is drawn even slightly smaller than 1:1.
            Set("Filter Mode", imp.filterMode, pixel ? FilterMode.Point : FilterMode.Bilinear, v => imp.filterMode = v);
            Set("Generate Mipmaps", imp.mipmapEnabled, false, v => imp.mipmapEnabled = v);
            Set("Wrap Mode", imp.wrapMode, TextureWrapMode.Clamp, v => imp.wrapMode = v);
            Set("Non-Power of 2", imp.npotScale, TextureImporterNPOTScale.None, v => imp.npotScale = v);

            // 2. Size and compression (Default tab)
            int size = FitSize(imp, imp.maxTextureSize);
            int quality = p == TexProfile.SmoothSprite ? 50 : 100;
            Set("Max Size", imp.maxTextureSize, size, v => imp.maxTextureSize = v);
            Set("Compression", imp.textureCompression,
                lossless ? TextureImporterCompression.Uncompressed
                : p == TexProfile.UI ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed,
                v => imp.textureCompression = v);
            Set("Crunch", imp.crunchedCompression, false, v => imp.crunchedCompression = v);
            Set("Compression Quality", imp.compressionQuality, quality, v => imp.compressionQuality = v);

            // 2. Per-platform overrides
            foreach (var (platform, format) in Formats(p))
            {
                var ps = imp.GetPlatformTextureSettings(platform);
                int before = log.Count;
                Set($"{platform} override", ps.overridden, true, v => ps.overridden = v);
                Set($"{platform} format", ps.format, format, v => ps.format = v);
                Set($"{platform} max size", ps.maxTextureSize, size, v => ps.maxTextureSize = v);
                Set($"{platform} quality", ps.compressionQuality, quality, v => ps.compressionQuality = v);
                Set($"{platform} crunch", ps.crunchedCompression, false, v => ps.crunchedCompression = v);
                if (write && log.Count > before) imp.SetPlatformTextureSettings(ps);
            }

            // Pixel art: full-rect meshes so a tight outline never clips edge pixels.
            // (Read the settings last: SetTextureSettings writes back every field, including the ones set above.)
            if (pixel)
            {
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                if (s.spriteMeshType != SpriteMeshType.FullRect)
                {
                    log.Add($"Mesh Type: {s.spriteMeshType} -> FullRect");
                    if (write) { s.spriteMeshType = SpriteMeshType.FullRect; imp.SetTextureSettings(s); }
                }
            }
            return log;
        }
    }

    // Runs on every texture import.
    public class TextureImportPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => TextureRules.RulesVersion;

        void OnPreprocessTexture()
        {
            if (!TextureRules.AutoApply) return;
            var imp = (TextureImporter)assetImporter;
            var changes = TextureRules.Apply(imp, TextureRules.Classify(assetPath, imp), true);
            if (changes.Count > 0 && TextureRules.LogChanges)
                Debug.Log($"[TextureFixer] {assetPath}\n  " + string.Join("\n  ", changes));
        }

        // Optional colour curve applied to the raw pixels before Unity compresses them.
        // Tag a texture with gamma=0.8 (darker midtones < 1 < brighter) via its .meta userData.
        void OnPostprocessTexture(Texture2D tex)
        {
            var imp = (TextureImporter)assetImporter;
            float g = TextureRules.Gamma(imp);
            if (Mathf.Approximately(g, 1f)) return;
            float inv = 1f / g;
            for (int m = 0; m < tex.mipmapCount; m++)
            {
                var c = tex.GetPixels(m);
                for (int i = 0; i < c.Length; i++)
                    c[i] = new Color(Mathf.Pow(c[i].r, inv), Mathf.Pow(c[i].g, inv), Mathf.Pow(c[i].b, inv), c[i].a);
                tex.SetPixels(c, m);
            }
            tex.Apply(false);
        }
    }

    // Right-click menu: Assets > Texture Fixer > Mark as ...
    static class TextureFixerMenu
    {
        [MenuItem("Assets/Texture Fixer/Mark as Pixel Art")] static void A() => Mark(TexProfile.PixelArt);
        [MenuItem("Assets/Texture Fixer/Mark as Smooth Sprite")] static void B() => Mark(TexProfile.SmoothSprite);
        [MenuItem("Assets/Texture Fixer/Mark as UI")] static void C() => Mark(TexProfile.UI);
        [MenuItem("Assets/Texture Fixer/Mark as Critical (uncompressed)")] static void D() => Mark(TexProfile.Critical);
        [MenuItem("Assets/Texture Fixer/Never Touch")] static void E() => Mark(TexProfile.Ignore);
        [MenuItem("Assets/Texture Fixer/Clear Tag (use folder rules)")] static void F() => Mark(null);

        static void Mark(TexProfile? profile)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in Selection.assetGUIDs)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                    if (!TextureRules.OwnsUserData(imp))
                    {
                        Debug.LogWarning($"[TextureFixer] {path} userData is used by another tool; skipped.");
                        continue;
                    }
                    var tags = TextureRules.ReadTags(imp);
                    if (profile.HasValue) tags["profile"] = profile.Value.ToString(); else tags.Remove("profile");
                    TextureRules.WriteTags(imp, tags);
                    if (profile.HasValue && profile.Value != TexProfile.Ignore)
                        TextureRules.Apply(imp, profile.Value, true);
                    imp.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }
    }

    // Tools > Texture Import Fixer
    public class TextureFixerWindow : EditorWindow
    {
        class Row { public string path; public TexProfile profile; public List<string> changes; public bool open; }

        string root = "Assets";
        List<Row> rows = new List<Row>();
        int scanned;
        Vector2 scroll;

        [MenuItem("Tools/Texture Import Fixer")]
        static void Open() => GetWindow<TextureFixerWindow>("Texture Fixer").Scan();

        void Scan()
        {
            rows.Clear();
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { root });
            scanned = guids.Length;
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter imp)) continue;
                var p = TextureRules.Classify(path, imp);
                var ch = TextureRules.Apply(imp, p, false);
                if (ch.Count > 0) rows.Add(new Row { path = path, profile = p, changes = ch });
            }
        }

        void FixAll()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    EditorUtility.DisplayProgressBar("Texture Fixer", rows[i].path, (float)i / rows.Count);
                    var imp = (TextureImporter)AssetImporter.GetAtPath(rows[i].path);
                    TextureRules.Apply(imp, rows[i].profile, true);
                    imp.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); EditorUtility.ClearProgressBar(); }
            Scan();
        }

        void OnGUI()
        {
            bool linear = PlayerSettings.colorSpace == ColorSpace.Linear;
            EditorGUILayout.HelpBox(
                $"Project colour space: {PlayerSettings.colorSpace}. " +
                (linear ? "Colour textures stay sRGB (decoded to linear on the GPU); masks and data are imported as linear. "
                        + "Semi-transparent UI edges blend in linear space and can look thinner than in Photoshop."
                        : "In Gamma space the sRGB flag has no visual effect, but it is still set correctly so a switch to Linear just works."),
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                root = EditorGUILayout.TextField("Folder", root);
                if (GUILayout.Button("Scan", GUILayout.Width(80))) Scan();
            }
            TextureRules.AutoApply = EditorGUILayout.Toggle("Auto-apply on import", TextureRules.AutoApply);

            EditorGUILayout.LabelField($"{scanned} textures scanned, {rows.Count} need fixing.", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(rows.Count == 0))
                if (GUILayout.Button($"Fix all ({rows.Count})", GUILayout.Height(28))) FixAll();

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var r in rows)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    r.open = EditorGUILayout.Foldout(r.open, $"{r.path}   [{r.profile}, {r.changes.Count} changes]", true);
                    if (GUILayout.Button("Ping", GUILayout.Width(44)))
                        EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Texture2D>(r.path));
                }
                if (r.open)
                    foreach (var c in r.changes) EditorGUILayout.LabelField("      " + c, EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
