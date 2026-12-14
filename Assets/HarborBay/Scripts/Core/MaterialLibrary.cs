using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Shared, cached materials. Colors are reused so static batching and GPU instancing stay effective.
    /// The base materials live in Resources so the Standard shader (and its emission variant) is included in builds.
    /// </summary>
    public static class MaterialLibrary
    {
        static Material baseLit, baseEmissive;
        static readonly Dictionary<Color, Material> lit = new Dictionary<Color, Material>();
        static readonly Dictionary<Color, Material> neon = new Dictionary<Color, Material>();
        static float neonIntensity = 1.5f;

        // Neon-and-sunset palette
        public static readonly Color HotPink = new Color(1f, 0.18f, 0.6f);
        public static readonly Color Cyan = new Color(0.1f, 0.9f, 1f);
        public static readonly Color Violet = new Color(0.62f, 0.25f, 1f);
        public static readonly Color Sunset = new Color(1f, 0.5f, 0.12f);
        public static readonly Color Lime = new Color(0.45f, 1f, 0.35f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
        public static readonly Color WarmWindow = new Color(1f, 0.78f, 0.45f);
        public static readonly Color[] NeonColors = { HotPink, Cyan, Violet, Sunset, Lime, Gold };

        public static readonly Color[] WallColors =
        {
            new Color(0.93f, 0.62f, 0.55f), new Color(0.55f, 0.45f, 0.75f), new Color(0.35f, 0.62f, 0.7f),
            new Color(0.95f, 0.86f, 0.72f), new Color(0.32f, 0.3f, 0.42f), new Color(0.85f, 0.45f, 0.55f),
            new Color(0.26f, 0.22f, 0.36f), new Color(0.98f, 0.72f, 0.5f)
        };

        public static readonly Color[] CarColors =
        {
            new Color(0.95f, 0.3f, 0.45f), new Color(0.2f, 0.7f, 0.85f), new Color(0.98f, 0.85f, 0.3f),
            new Color(0.9f, 0.9f, 0.92f), new Color(0.15f, 0.15f, 0.2f), new Color(0.55f, 0.3f, 0.85f),
            new Color(0.95f, 0.55f, 0.2f), new Color(0.3f, 0.75f, 0.45f)
        };

        static void Init()
        {
            if (baseLit) return;
            baseLit = Resources.Load<Material>("HB_Lit");
            baseEmissive = Resources.Load<Material>("HB_Emissive");
            if (!baseLit)
            {
                var sh = Shader.Find("Standard");
                if (!sh) sh = Shader.Find("Universal Render Pipeline/Lit");
                baseLit = new Material(sh);
            }
            if (!baseEmissive)
            {
                baseEmissive = new Material(baseLit);
                baseEmissive.EnableKeyword("_EMISSION");
            }
        }

        public static Material Lit(Color c)
        {
            Init();
            if (lit.TryGetValue(c, out var m) && m) return m;
            m = new Material(baseLit) { color = c, enableInstancing = true };
            m.SetFloat("_Glossiness", 0.25f);
            lit[c] = m;
            return m;
        }

        public static Material Neon(Color c)
        {
            Init();
            if (neon.TryGetValue(c, out var m) && m) return m;
            m = new Material(baseEmissive) { color = c * 0.35f, enableInstancing = true };
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", c * neonIntensity);
            neon[c] = m;
            return m;
        }

        /// <summary>Called by the day/night cycle: neon glows harder at night.</summary>
        public static void SetNeonIntensity(float k)
        {
            if (Mathf.Abs(k - neonIntensity) < 0.02f) return;
            neonIntensity = k;
            foreach (var kv in neon)
                if (kv.Value) kv.Value.SetColor("_EmissionColor", kv.Key * k);
        }
    }

    /// <summary>Procedurally generated UI textures (no image assets needed).</summary>
    public static class UITextures
    {
        static Texture2D white, circle, star, arrow;

        public static Texture2D White => white ? white : (white = Make(4, (x, y) => 1f));

        public static Texture2D Circle => circle ? circle : (circle = Make(128, (x, y) =>
        {
            float d = new Vector2(x - 0.5f, y - 0.5f).magnitude * 2f;
            return Mathf.Clamp01((1f - d) * 40f);
        }));

        public static Texture2D Star => star ? star : (star = Make(64, (x, y) =>
        {
            // 5-point star via polar test
            float dx = x - 0.5f, dy = y - 0.5f;
            float a = Mathf.Atan2(dx, dy);
            float r = new Vector2(dx, dy).magnitude * 2f;
            float k = Mathf.Cos(Mathf.Repeat(a, Mathf.PI * 2f / 5f) - Mathf.PI / 5f);
            float edge = 0.42f / Mathf.Max(0.1f, Mathf.Lerp(0.45f, 1f, Mathf.Pow(k, 8f)));
            return Mathf.Clamp01((Mathf.Min(edge, 0.95f) - r) * 30f);
        }));

        public static Texture2D Arrow => arrow ? arrow : (arrow = Make(64, (x, y) =>
        {
            // upward pointing triangle (texture v=1 is drawn at the top)
            bool inside = y > 0.05f && y < 0.95f && Mathf.Abs(x - 0.5f) < (1f - y) * 0.45f;
            return inside ? 1f : 0f;
        }));

        static Texture2D Make(int size, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = alpha((x + 0.5f) / size, (y + 0.5f) / size);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
