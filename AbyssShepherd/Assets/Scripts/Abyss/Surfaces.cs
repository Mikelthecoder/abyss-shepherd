using System.Collections.Generic;
using UnityEngine;

namespace Abyss
{
    /// <summary>Материалы и текстуры поверхностей: песок, скалы, кораллы.</summary>
    public static class Surfaces
    {
        public static readonly string[] Names = { "sand", "rock", "coral" };
        static readonly Material[] mats = new Material[3];
        static readonly Texture2D[] tex = new Texture2D[6];

        public static Material Mat(int i) { if (!mats[i]) mats[i] = new Material(Resources.Load<Material>("Materials/Surface_" + Names[i])); return mats[i]; }

        /// <summary>Все шесть текстур загружаются в одном кадре, пока игра ждёт.</summary>
        public static void Load()
        {
            for (int i = 0; i < 6; i++) tex[i] = Resources.Load<Texture2D>("Textures/" + Names[i / 2] + (i % 2 == 0 ? "_c" : "_n"));
            Assign();
        }

        static void Assign() { for (int i = 0; i < 3; i++) { Mat(i).SetTexture("_MainTex", tex[i * 2]); Mat(i).SetTexture("_BumpMap", tex[i * 2 + 1]); } }

        public static float TextureMB { get { long s = 0; foreach (var t in tex) if (t) s += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t); return s / 1048576f; } }
    }
}
