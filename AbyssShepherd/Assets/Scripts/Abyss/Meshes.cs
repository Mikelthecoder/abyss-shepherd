using System;
using System.Collections.Generic;
using UnityEngine;

namespace Abyss
{
    /// <summary>Процедурные модели: рыбы трёх уровней детализации, акула, скат, кораллы, скалы, водоросли.</summary>
    public static class Meshes
    {
        class B
        {
            public List<Vector3> v = new List<Vector3>(); public List<Color> c = new List<Color>(); public List<int> t = new List<int>();
            public int Add(Vector3 p, Color col) { v.Add(p); c.Add(col); return v.Count - 1; }
            public void Tri(int a, int b, int d) { t.Add(a); t.Add(b); t.Add(d); }
            public void Quad(int a, int b, int d, int e) { Tri(a, b, d); Tri(a, d, e); }
            public Mesh Done(string name)
            {
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
                var b = m.bounds; b.Expand(1.5f); m.bounds = b;   // запас на деформацию в шейдере
                return m;
            }
        }

        /// <summary>Тело вращения вдоль Z с эллиптическим сечением и плавниками.</summary>
        public static Mesh Fish(string name, int rings, int radial, float width, float height, float len, Color back, Color belly, Color fin, bool shark)
        {
            var b = new B();
            float R(float u) => Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.62f))), 0.85f) * (1 - 0.25f * u) + 0.045f * Mathf.Clamp01(u * 3) * Mathf.Clamp01((1 - u) * 14);
            for (int i = 0; i <= rings; i++)
            {
                float u = i / (float)rings, z = (0.5f - u) * len, r = R(u);
                for (int j = 0; j < radial; j++)
                {
                    float a = j / (float)radial * Mathf.PI * 2;
                    float y = Mathf.Cos(a) * r * height, x = Mathf.Sin(a) * r * width;
                    b.Add(new Vector3(x, y, z), Color.Lerp(belly, back, Mathf.SmoothStep(0.25f, 0.75f, Mathf.Cos(a) * 0.5f + 0.5f)));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < radial; j++)
                {
                    int a = i * radial + j, c = i * radial + (j + 1) % radial;
                    b.Quad(a, c, c + radial, a + radial);
                }
            float tz = -0.5f * len;
            int F(float x, float y, float z) => b.Add(new Vector3(x, y, z), fin);
            // хвост
            int o = F(0, 0, tz + 0.06f * len), u1 = F(0, height * 1.25f, tz - 0.24f * len), d1 = F(0, -height * (shark ? 0.7f : 1.25f), tz - 0.22f * len), mid = F(0, 0, tz - 0.08f * len);
            b.Tri(o, u1, mid); b.Tri(o, mid, d1);
            if (rings > 4)
            {
                b.Tri(F(0, height * 0.8f, 0.14f * len), F(0, height * (shark ? 2.0f : 1.6f), -0.12f * len), F(0, height * 0.6f, -0.14f * len));
                for (int s = -1; s <= 1; s += 2)
                    b.Tri(F(s * width * 0.7f, -height * 0.25f, 0.16f * len), F(s * width * (shark ? 3.4f : 2.4f), -height * 0.6f, -0.06f * len), F(s * width * 0.7f, -height * 0.3f, 0.0f));
            }
            return b.Done(name);
        }

        public static Mesh Manta()
        {
            var b = new B(); const int nx = 28, nz = 16;
            for (int s = 0; s < 2; s++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = (i / (float)nx * 2 - 1), ax = Mathf.Abs(x);
                    float front = 0.95f - 1.0f * Mathf.Pow(ax, 1.6f), back = -0.75f + 0.45f * Mathf.Pow(ax, 0.7f);
                    if (front < back) front = back;
                    for (int j = 0; j <= nz; j++)
                    {
                        float w = j / (float)nz, z = Mathf.Lerp(front, back, w);
                        float th = 0.26f * Mathf.Pow(1 - ax, 1.4f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(w * 0.96f + 0.02f));
                        var col = s == 0 ? Color.Lerp(new Color(0.05f, 0.16f, 0.24f), new Color(0.1f, 0.85f, 0.8f), Mathf.Pow(ax, 3) + (Mathf.Abs(ax - 0.32f) < 0.04f ? 0.8f : 0)) : new Color(0.75f, 0.85f, 0.88f);
                        b.Add(new Vector3(x * 2.3f, s == 0 ? th : -th * 0.6f, z * 1.5f), col);
                    }
                }
            int row = nz + 1, half = (nx + 1) * row;
            for (int s = 0; s < 2; s++)
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        int a = s * half + i * row + j;
                        if (s == 0) b.Quad(a, a + row, a + row + 1, a + 1); else b.Quad(a, a + 1, a + row + 1, a + row);
                    }
            var tc = new Color(0.1f, 0.6f, 0.6f);
            int p0 = b.Add(new Vector3(-0.05f, 0, -1.0f), tc), p1 = b.Add(new Vector3(0.05f, 0, -1.0f), tc), p2 = b.Add(new Vector3(0, 0.05f, -3.4f), tc);
            b.Tri(p0, p1, p2);
            return b.Done("Manta");
        }

        /// <summary>Скала: сфера, вытянутая и искажённая шумом.</summary>
        public static Mesh Rock(int seed)
        {
            var src = Labs.Common.MeshGen.Icosphere(3); var v = src.vertices; var c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var p = v[i] * 2; // единичный радиус
                float n = Mathf.PerlinNoise(p.x * 1.4f + seed * 7.3f + 20, p.z * 1.4f + p.y + 20) * 0.45f + Mathf.PerlinNoise(p.y * 3f + seed + 40, p.x * 3f + p.z * 2 + 40) * 0.3f + Mathf.PerlinNoise(p.y * 7f + 60, p.x * 7f - p.z * 6 + 60) * 0.16f;
                v[i] = p * (0.72f + n * 0.5f);
                c[i] = Color.Lerp(new Color(0.09f, 0.13f, 0.17f), new Color(0.2f, 0.32f, 0.33f), n * 1.6f) * (0.8f + 0.3f * p.y);
            }
            var m = new Mesh { name = "Rock" + seed }; m.vertices = v; m.triangles = src.triangles; m.colors = c; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>Кораллы трёх видов: ветвистый, трубчатый, «мозговик».</summary>
        public static Mesh Coral(int kind)
        {
            var b = new B(); var rnd = new System.Random(kind * 31 + 5);
            float Rnd(float a, float z) => a + (float)rnd.NextDouble() * (z - a);
            void Cone(Vector3 p, Vector3 d, float len, float r0, float r1, int sides, float g0, float g1)
            {
                var ax = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var ay = Vector3.Cross(d, ax);
                int s0 = b.v.Count;
                for (int k = 0; k <= 1; k++)
                    for (int j = 0; j < sides; j++)
                    {
                        float a = j / (float)sides * Mathf.PI * 2; float r = k == 0 ? r0 : r1; float g = k == 0 ? g0 : g1;
                        b.Add(p + d * len * k + (ax * Mathf.Cos(a) + ay * Mathf.Sin(a)) * r, new Color(g, g, g, 1));
                    }
                for (int j = 0; j < sides; j++) { int n = (j + 1) % sides; b.Quad(s0 + j, s0 + n, s0 + sides + n, s0 + sides + j); }
                int tip = b.Add(p + d * (len + r1 * 0.6f), new Color(g1, g1, g1, 1));
                for (int j = 0; j < sides; j++) b.Tri(s0 + sides + j, s0 + sides + (j + 1) % sides, tip);
            }
            void Branch(Vector3 p, Vector3 d, float len, float r, int depth)
            {
                Cone(p, d, len, r, r * 0.65f, 6, 0.35f + 0.2f * (3 - depth), 0.5f + 0.25f * (3 - depth));
                if (depth == 0) return;
                for (int i = 0; i < 3; i++) Branch(p + d * len * 0.92f, (d + new Vector3(Rnd(-0.8f, 0.8f), Rnd(0, 0.5f), Rnd(-0.8f, 0.8f))).normalized, len * 0.72f, r * 0.62f, depth - 1);
            }
            if (kind == 0) for (int i = 0; i < 3; i++) Branch(Vector3.zero, new Vector3(Rnd(-0.5f, 0.5f), 1, Rnd(-0.5f, 0.5f)).normalized, 0.55f, 0.12f, 2);
            else if (kind == 1) for (int i = 0; i < 9; i++) Cone(new Vector3(Rnd(-0.55f, 0.55f), 0, Rnd(-0.55f, 0.55f)), new Vector3(Rnd(-0.2f, 0.2f), 1, Rnd(-0.2f, 0.2f)).normalized, Rnd(0.5f, 1.5f), 0.1f, 0.16f, 9, 0.35f, 1.1f);
            else
            {
                var s = Labs.Common.MeshGen.Icosphere(2); var v = s.vertices; int o = b.v.Count;
                foreach (var q in v) { var p = q * 2; float w = 0.5f + 0.5f * Mathf.Sin(p.x * 11 + Mathf.Sin(p.z * 9) * 2); b.Add(new Vector3(p.x, Mathf.Max(p.y, -0.2f) * 0.75f, p.z) * (0.7f + 0.06f * w), Color.white * (0.35f + 0.6f * w)); }
                foreach (var t in s.triangles) b.t.Add(o + t);
            }
            return b.Done("Coral" + kind);
        }

        /// <summary>Куст водорослей: ленты, альфа вершины хранит гибкость (0 у корня, 1 на конце).</summary>
        public static Mesh Kelp(int blades, int segments)
        {
            var b = new B(); var rnd = new System.Random(3);
            for (int k = 0; k < blades; k++)
            {
                float a = k * 2.4f, r = 0.25f + 0.5f * (float)rnd.NextDouble(), h = 7f + 7f * (float)rnd.NextDouble(), w = 0.16f + 0.1f * (float)rnd.NextDouble();
                var root = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                int s0 = b.v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float u = i / (float)segments; float ww = w * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 0.9f + 0.1f)) * (1 + 0.35f * Mathf.Sin(u * 30));
                    var col = Color.Lerp(new Color(0.05f, 0.22f, 0.13f), new Color(0.35f, 0.75f, 0.28f), u); col.a = u;
                    b.Add(root + Vector3.up * h * u - side * ww, col); b.Add(root + Vector3.up * h * u + side * ww, col);
                }
                for (int i = 0; i < segments; i++) { int q = s0 + i * 2; b.Quad(q, q + 2, q + 3, q + 1); }
            }
            return b.Done("Kelp");
        }

        public static Mesh SeabedMesh(int res)
        {
            var b = new B(); float size = Kernel.World * 2 + 80;
            for (int z = 0; z <= res; z++) for (int x = 0; x <= res; x++)
                {
                    float px = (x / (float)res - 0.5f) * size, pz = (z / (float)res - 0.5f) * size, h = Kernel.Seabed(px, pz);
                    float edge = Mathf.Max(0, Mathf.Max(Mathf.Abs(px), Mathf.Abs(pz)) - Kernel.World) * 0.5f;
                    float n = Mathf.PerlinNoise(px * 0.08f + 50, pz * 0.08f + 50);
                    b.Add(new Vector3(px, h + edge, pz), Color.Lerp(new Color(0.1f, 0.2f, 0.24f), new Color(0.32f, 0.38f, 0.32f), n * 0.8f + h * 0.05f));
                }
            int r = res + 1;
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) { int a = z * r + x; b.Quad(a, a + r, a + r + 1, a + 1); }
            return b.Done("Seabed");
        }
    }
}
