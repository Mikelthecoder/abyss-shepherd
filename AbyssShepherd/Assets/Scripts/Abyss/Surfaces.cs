using System.Collections;
using UnityEngine;

namespace Abyss
{
    /// <summary>Материалы и текстуры поверхностей: песок, скалы, кораллы. Метод 15.</summary>
    public static class Surfaces
    {
        public static readonly string[] Names = { "sand", "rock", "coral" };
        static readonly Material[] mats = new Material[3];
        static readonly Texture2D[] tex = new Texture2D[6];
        static readonly bool[] own = new bool[6];      // распакованная копия, созданная во время игры
        static bool raw;

        public static Material Mat(int i) { if (!mats[i]) mats[i] = new Material(Resources.Load<Material>("Materials/Surface_" + Names[i])); return mats[i]; }
        static string PathOf(int i) => "Textures/" + Names[i / 2] + (i % 2 == 0 ? "_c" : "_n");

        /// <summary>Все шесть текстур загружаются в одном кадре, пока игра ждёт.</summary>
        public static void LoadNow() { Release(); for (int i = 0; i < 6; i++) tex[i] = Resources.Load<Texture2D>(PathOf(i)); Finish(); }

        /// <summary>Файлы читаются фоновым потоком движка, главный поток только проверяет готовность.</summary>
        public static ResourceRequest[] BeginLoad() { Release(); var r = new ResourceRequest[6]; for (int i = 0; i < 6; i++) r[i] = Resources.LoadAsync<Texture2D>(PathOf(i)); return r; }
        public static IEnumerator EndLoad(ResourceRequest[] r) { for (int i = 0; i < 6; i++) { while (!r[i].isDone) yield return Loader.Wait; tex[i] = (Texture2D)r[i].asset; } Finish(); }

        static void Finish() { Assign(); raw = false; Apply(); }
        static void Assign() { for (int i = 0; i < 3; i++) { Mat(i).SetTexture("_MainTex", tex[i * 2]); Mat(i).SetTexture("_BumpMap", tex[i * 2 + 1]); } }

        /// <summary>Приводит текстуры к настройкам метода 15: сжатые с пределом размера или RGBA32 с копией в оперативной памяти.</summary>
        public static void Apply()
        {
            QualitySettings.globalTextureMipmapLimit = M.Tex.On ? M.Tex.Ps[0].I : 0;
            if (raw == !M.Tex.On || !tex[0]) return; raw = !M.Tex.On;
            for (int i = 0; i < 6; i++)
            {
                var old = tex[i];
                if (raw) { tex[i] = Unpack(old, i % 2 == 1); own[i] = true; Resources.UnloadAsset(old); }
                else { tex[i] = Resources.Load<Texture2D>(PathOf(i)); own[i] = false; Object.Destroy(old); }
            }
            Assign();
        }

        static Texture2D Unpack(Texture2D src, bool linear)
        {
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB); var prev = RenderTexture.active;
            Graphics.Blit(src, rt); RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true, linear) { name = src.name + " RGBA32", wrapMode = TextureWrapMode.Repeat, anisoLevel = src.anisoLevel, ignoreMipmapLimit = true };
            t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); t.Apply(true, false); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); return t;
        }

        public static void Release()
        {
            for (int i = 0; i < 6; i++) { if (tex[i]) { if (own[i]) Object.Destroy(tex[i]); else Resources.UnloadAsset(tex[i]); } tex[i] = null; own[i] = false; }
        }

        public static float TextureMB { get { double s = 0; for (int i = 0; i < 6; i++) if (tex[i]) s += SizeMB(tex[i]); return (float)s; } }
        /// <summary>Размер по формату и числу уровней mip: релизная сборка точный размер не сообщает. Read/Write удваивает его.</summary>
        static double SizeMB(Texture2D t)
        {
            int cut = t.ignoreMipmapLimit ? 0 : QualitySettings.globalTextureMipmapLimit; double bits = t.format == TextureFormat.DXT1 ? 4 : t.format == TextureFormat.DXT5 || t.format == TextureFormat.BC7 || t.format == TextureFormat.BC5 ? 8 : 32;
            return (double)(t.width >> cut) * (t.height >> cut) * bits / 8 * 4 / 3 / 1048576 * (t.isReadable ? 2 : 1);
        }
        public static string Format => tex[0] ? tex[0].format + " / " + tex[1].format : "";
    }
}
