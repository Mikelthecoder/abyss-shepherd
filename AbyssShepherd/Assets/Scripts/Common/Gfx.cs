using System;
using System.Collections.Generic;
using UnityEngine;

namespace Labs.Common
{
    /// <summary>Общая цветовая палитра интерфейса всех лабораторных.</summary>
    public static class Theme
    {
        public static Color Bg = new Color(0.035f, 0.045f, 0.08f, 0.985f);
        public static Color Panel = new Color(0.075f, 0.09f, 0.15f, 0.985f);
        public static Color PanelLight = new Color(0.13f, 0.155f, 0.24f, 1f);
        public static Color PanelHover = new Color(0.18f, 0.21f, 0.32f, 1f);
        public static Color Stroke = new Color(1f, 1f, 1f, 0.07f);
        public static Color Text = new Color(0.93f, 0.95f, 1f);
        public static Color TextDim = new Color(0.6f, 0.65f, 0.78f);
        public static Color Accent = new Color(0.2f, 0.85f, 1f);
        public static Color Good = new Color(0.35f, 0.95f, 0.55f);
        public static Color Bad = new Color(1f, 0.36f, 0.42f);
        public static Color Warn = new Color(1f, 0.76f, 0.26f);

        public static Color WithA(this Color c, float a) { c.a = a; return c; }
        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>Процедурная генерация спрайтов (SDF) с кэшированием по ключу.</summary>
    public static class Gfx
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string key, Func<Sprite> make)
        {
            if (!cache.TryGetValue(key, out var s) || s == null) { s = make(); s.name = key; cache[key] = s; }
            return s;
        }

        public static Sprite Rounded(int radius = 14) => Get("rr" + radius, () => MakeRounded(radius * 2 + 8, radius));
        public static Sprite Circle => Get("circle", () => FromSDF(128, p => p.magnitude - 0.94f, 1.5f));
        public static Sprite Glow => Get("glow", () => Radial(128, 2.4f));
        public static Sprite SoftGlow => Get("softglow", () => Radial(128, 1.3f));
        public static Sprite Ring => Get("ring", () => FromSDF(128, p => Mathf.Abs(p.magnitude - 0.82f) - 0.08f, 1.5f));
        public static Sprite Square => Get("square", () => FromSDF(16, p => -1f, 0.01f));
        public static Sprite Triangle => Get("tri", () => FromSDF(128, p => SdTriangle(p), 1.5f));
        public static Sprite Diamond => Get("diamond", () => FromSDF(128, p => (Mathf.Abs(p.x) + Mathf.Abs(p.y)) * 0.7071f - 0.62f, 1.5f));

        public static float SdTriangle(Vector2 p)
        {
            // Равнобедренный треугольник, вершиной вверх
            const float k = 1.7320508f;
            p.y += 0.25f;
            p.x = Mathf.Abs(p.x) - 0.8f;
            p.y = p.y + 0.8f / k;
            if (p.x + k * p.y > 0f) p = new Vector2(p.x - k * p.y, -k * p.x - p.y) / 2f;
            p.x -= Mathf.Clamp(p.x, -1.6f, 0f);
            return -p.magnitude * Mathf.Sign(p.y);
        }

        public static Sprite FromSDF(int size, Func<Vector2, float> sdf, float aaPixels = 1.5f, Color32? tint = null)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            Color32 c = tint ?? new Color32(255, 255, 255, 255);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    float d = sdf(p) * size * 0.5f;
                    float a = Mathf.Clamp01(0.5f - d / aaPixels);
                    px[y * size + x] = new Color32(c.r, c.g, c.b, (byte)(a * c.a));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        public static Sprite Radial(int size, float power)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).magnitude;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), power);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    float a = Mathf.Clamp01(0.5f - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(radius + 1, radius + 1, radius + 1, radius + 1));
        }

        /// <summary>Сетка-текстура для полов/фонов.</summary>
        public static Texture2D GridTexture(int size, int cells, Color bg, Color line, int lineW = 2)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[size * size];
            int step = size / cells;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool l = (x % step) < lineW || (y % step) < lineW;
                    px[y * size + x] = l ? line : bg;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }

    /// <summary>Доступ к заранее созданным материалам (лежат в Resources, чтобы шейдеры попали в билд).</summary>
    public static class Mats
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        public static Material Get(string name)
        {
            if (!cache.TryGetValue(name, out var m) || m == null)
            {
                m = Resources.Load<Material>("Materials/" + name);
                if (m == null) Debug.LogError("Material missing: " + name);
                cache[name] = m;
            }
            return m;
        }
        public static Material Std => Get("Std");
        public static Material StdInstanced => Get("StdInstanced");
        public static Material StdEmissive => Get("StdEmissive");
        public static Material Unlit => Get("Unlit");
        public static Material SpriteAdditive => Get("SpriteAdditive");
        public static Material ParticleAdd => Get("ParticleAdd");

        public static Material Make(Material template, Color c, float smooth = 0.5f, float metal = 0f)
        {
            var m = new Material(template);
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            return m;
        }
        public static Material Emissive(Color c, float intensity = 2f)
        {
            var m = new Material(StdEmissive);
            m.color = c * 0.3f;
            m.SetColor("_EmissionColor", c * intensity);
            return m;
        }
        public static Material Particle(Sprite tex)
        {
            var m = new Material(ParticleAdd);
            m.mainTexture = tex.texture;
            return m;
        }
    }

    /// <summary>Процедурный звук: клипы синтезируются один раз и кэшируются.</summary>
    public static class Sfx
    {
        static AudioSource[] sources;
        static AudioSource ambient;
        static int next;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        public static bool Muted;
        public static float Volume = 0.55f;
        const int SR = 44100;

        static void Ensure()
        {
            if (sources != null && sources[0] != null) return;
            var go = new GameObject("SFX");
            UnityEngine.Object.DontDestroyOnLoad(go);
            sources = new AudioSource[16];
            for (int i = 0; i < sources.Length; i++) { sources[i] = go.AddComponent<AudioSource>(); sources[i].playOnAwake = false; }
            ambient = go.AddComponent<AudioSource>();
            ambient.loop = true; ambient.playOnAwake = false;
        }

        public static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (Muted) return;
            Ensure();
            var s = sources[next = (next + 1) % sources.Length];
            s.pitch = pitch;
            s.PlayOneShot(Clip(name), vol * Volume);
        }

        public static void Ambient(float baseFreq, float vol = 0.18f)
        {
            Ensure();
            ambient.clip = Clip("pad" + baseFreq.ToString("0"), () => MakePad(baseFreq));
            ambient.volume = Muted ? 0 : vol;
            ambient.Play();
        }

        /// <summary>Отсчёты фонового звука считаются в другом потоке: AudioClip создаётся потом, на главном.</summary>
        public static System.Threading.Tasks.Task<float[]> AmbientAsync(float baseFreq) => System.Threading.Tasks.Task.Run(() => PadData(baseFreq));
        public static void AmbientFrom(float baseFreq, float[] data, float vol)
        {
            var clip = AudioClip.Create("pad", data.Length, 1, SR, false); clip.SetData(data, 0); clips["pad" + baseFreq.ToString("0")] = clip; Ambient(baseFreq, vol);
        }
        /// <summary>Удаляет созданные звуки: повторная загрузка сцены проходит как первая.</summary>
        public static void Forget() { if (ambient) ambient.Stop(); foreach (var c in clips.Values) if (c) UnityEngine.Object.Destroy(c); clips.Clear(); }

        public static void ToggleMute()
        {
            Muted = !Muted;
            Ensure();
            ambient.mute = Muted;
        }

        public static AudioClip Clip(string name, Func<AudioClip> custom = null)
        {
            if (clips.TryGetValue(name, out var c) && c != null) return c;
            c = custom != null ? custom() : Make(name);
            clips[name] = c;
            return c;
        }

        static AudioClip Build(string name, float seconds, Func<float, float> f)
        {
            int n = Mathf.CeilToInt(seconds * SR);
            var data = Samples(n, f);
            var clip = AudioClip.Create(name, n, 1, SR, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] Samples(int n, Func<float, float> f) { var data = new float[n]; for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)SR), -1f, 1f); return data; }

        static float Env(float t, float a, float d) => t < a ? t / a : Mathf.Exp(-(t - a) / d);
        static readonly System.Random rng = new System.Random(7);
        static float Noise() => (float)(rng.NextDouble() * 2 - 1);
        static float Sq(float ph) => Mathf.Repeat(ph, 1f) < 0.5f ? 1f : -1f;

        static AudioClip Make(string name)
        {
            switch (name)
            {
                case "click": return Build(name, 0.06f, t => Mathf.Sin(2 * Mathf.PI * 1400 * t) * Env(t, 0.002f, 0.015f) * 0.5f);
                case "hover": return Build(name, 0.03f, t => Mathf.Sin(2 * Mathf.PI * 2200 * t) * Env(t, 0.001f, 0.008f) * 0.18f);
                case "toggle": return Build(name, 0.09f, t => Mathf.Sin(2 * Mathf.PI * (t < 0.04f ? 900 : 1350) * t) * Env(t, 0.002f, 0.03f) * 0.45f);
                case "pickup": return Build(name, 0.25f, t => { float f = t < 0.07f ? 880 : t < 0.14f ? 1175 : 1568; return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Sq(f * t) * 0.08f) * Env(t, 0.003f, 0.08f); });
                case "shoot": return Build(name, 0.14f, t => { float f = 1500 - t * 7000; return (Sq(f * t) * 0.25f + Noise() * 0.1f) * Env(t, 0.001f, 0.035f); });
                case "laser": return Build(name, 0.2f, t => Mathf.Sin(2 * Mathf.PI * (2000 - t * 8000) * t) * Env(t, 0.002f, 0.06f) * 0.4f);
                case "boom":
                    {
                        float lp = 0;
                        return Build(name, 0.7f, t => { lp += (Noise() - lp) * 0.08f; return (lp * 2.2f + Mathf.Sin(2 * Mathf.PI * (90 - t * 60) * t) * 0.5f) * Env(t, 0.002f, 0.18f); });
                    }
                case "hit": return Build(name, 0.18f, t => Sq((220 - t * 600) * t) * Env(t, 0.001f, 0.05f) * 0.35f);
                case "power": return Build(name, 0.5f, t => Mathf.Sin(2 * Mathf.PI * (300 + t * 1400) * t) * Env(t, 0.01f, 0.2f) * 0.45f);
                case "success": return Build(name, 0.55f, t => { float f = t < 0.12f ? 784 : 1175; return (Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * f * t)) * Env(t, 0.005f, 0.18f) * 0.4f; });
                case "error": return Build(name, 0.3f, t => Sq(110 * t) * Env(t, 0.003f, 0.1f) * 0.25f);
                case "warp": return Build(name, 1.1f, t => (Mathf.Sin(2 * Mathf.PI * (80 + t * t * 900) * t) * 0.5f + Noise() * 0.08f) * Mathf.Sin(Mathf.PI * t / 1.1f) * 0.6f);
                case "tick": return Build(name, 0.02f, t => Noise() * Env(t, 0.0005f, 0.004f) * 0.4f);
                default: return Build(name, 0.05f, t => 0);
            }
        }

        static AudioClip MakePad(float f0) { var d = PadData(f0); var c = AudioClip.Create("pad", d.Length, 1, SR, false); c.SetData(d, 0); return c; }

        static float[] PadData(float f0)
        {
            float[] ratios = { 1f, 1.5f, 2f, 2.5f, 3f };
            const float len = 12f;
            return Samples(Mathf.CeilToInt(len * SR), t =>
            {
                float s = 0;
                for (int i = 0; i < ratios.Length; i++)
                {
                    float f = f0 * ratios[i];
                    float lfo = 0.5f + 0.5f * Mathf.Sin(2 * Mathf.PI * t / len * (i + 1));
                    s += Mathf.Sin(2 * Mathf.PI * f * t + Mathf.Sin(2 * Mathf.PI * 0.25f * t) * 0.6f) * (0.25f + 0.35f * lfo) / (i + 1);
                }
                return s * 0.35f;
            });
        }
    }
}
