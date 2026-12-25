using System.Collections;
using System.Collections.Generic;
using Labs.Common;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Abyss
{
    /// <summary>Окружение: дно, скалы, кораллы, водоросли, свет. Методы 4, 8, 9 и 10.</summary>
    public class Reef : MonoBehaviour
    {
        public struct RockInfo { public float x, z, r, top; }
        public const int LayerReef = 8, LayerRock = 10;
        public readonly List<RockInfo> Rocks = new List<RockInfo>();
        public Light Sun;
        readonly List<Light> glows = new List<Light>();
        public NativeArray<float4> Field; public int FieldRes; public float FieldCell; public float FieldBakeMs, BatchMs;
        public int ReefObjects;
        Transform decorRoot, batchRoot, kelpRoot;
        Material reefMat, kelpMat;
        readonly Mesh[] coralMesh = new Mesh[3];
        struct Decor { public Mesh mesh; public Matrix4x4 m; public Color col; public float glow; }
        readonly List<Decor> decor = new List<Decor>();

        // водоросли
        Mesh kelpMesh; Vector3[] kelpSrc; Color[] kelpCol;
        readonly List<Matrix4x4> kelpAt = new List<Matrix4x4>();
        Matrix4x4[] kelpVisible = new Matrix4x4[1023];
        class CpuKelp { public Mesh mesh; public GameObject go; public Vector3 pos; }
        readonly List<CpuKelp> cpuKelp = new List<CpuKelp>();
        readonly Plane[] planes = new Plane[6];

        public static Material Lit(Color c, float glow = 0, float smooth = 0.35f)
        {
            var m = new Material(Resources.Load<Material>("Materials/AbyssLit"));
            m.SetColor("_Color", c); m.SetFloat("_Glow", glow); m.SetFloat("_Smooth", smooth);
            return m;
        }

        public IEnumerator Build()
        {
            var bed = new GameObject("Seabed", typeof(MeshFilter), typeof(MeshRenderer));
            bed.transform.SetParent(transform); bed.GetComponent<MeshFilter>().sharedMesh = Meshes.SeabedMesh(150);
            bed.GetComponent<MeshRenderer>().sharedMaterial = Surfaces.Mat(0);

            var sunGo = new GameObject("Sun"); Sun = sunGo.AddComponent<Light>(); Sun.type = LightType.Directional;
            Sun.color = new Color(0.55f, 0.85f, 1f); Sun.intensity = 0.85f; sunGo.transform.rotation = Quaternion.Euler(62, 35, 0); Sun.shadowBias = 0.08f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.1f, 0.3f, 0.4f); RenderSettings.ambientEquatorColor = new Color(0.04f, 0.14f, 0.2f); RenderSettings.ambientGroundColor = new Color(0.02f, 0.05f, 0.08f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogColor = new Color(0.012f, 0.085f, 0.13f); RenderSettings.fogDensity = 0.0185f;

            yield return "Дно"; // скалы: неподвижные препятствия
            var rnd = new System.Random(11); var rm = Surfaces.Mat(1);
            var meshes = new Mesh[3]; for (int i = 0; i < 3; i++) { meshes[i] = Meshes.Rock(i + 1); yield return null; }
            for (int tries = 0; Rocks.Count < 34 && tries < 900; tries++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 76, z = (float)(rnd.NextDouble() * 2 - 1) * 76, r = 3.2f + (float)rnd.NextDouble() * 5f;
                if (x * x + z * z < 260) continue;
                bool ok = true;
                foreach (var o in Rocks) if ((o.x - x) * (o.x - x) + (o.z - z) * (o.z - z) < (o.r + r + 5) * (o.r + r + 5)) ok = false;
                foreach (var s in AbyssGame.SpringPos) if ((s.x - x) * (s.x - x) + (s.y - z) * (s.y - z) < (r + 11) * (r + 11)) ok = false;
                if (!ok) continue;
                float h = 7 + (float)rnd.NextDouble() * 17, y = Kernel.Seabed(x, z);
                var go = new GameObject("Rock", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider)) { layer = LayerRock };
                go.transform.SetParent(transform); go.transform.position = new Vector3(x, y + h * 0.25f, z); go.transform.localScale = new Vector3(r, h * 0.75f, r); go.transform.rotation = Quaternion.Euler(0, tries * 37, 0);
                var mesh = meshes[Rocks.Count % 3]; go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = rm;
                var mc = go.GetComponent<MeshCollider>(); mc.convex = true; mc.sharedMesh = mesh;
                Rocks.Add(new RockInfo { x = x, z = z, r = r, top = y + h }); yield return null;
            }
            yield return "Скалы";
            for (int i = 0; i < 3; i++) coralMesh[i] = Meshes.Coral(i);
            reefMat = Surfaces.Mat(2);
            kelpMat = Lit(Color.white, 0.12f, 0.4f); kelpMat.enableInstancing = true;
            kelpMesh = Meshes.Kelp(6, 14); kelpSrc = kelpMesh.vertices; kelpCol = kelpMesh.colors;

            // точечные источники у светящихся кораллов
            Color[] pal = { new Color(1f, 0.45f, 0.25f), new Color(0.25f, 0.9f, 1f), new Color(1f, 0.3f, 0.7f), new Color(0.5f, 1f, 0.45f) };
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.399f, d = 14 + i * 4.6f, x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
                var g = new GameObject("GlowCoral"); g.transform.SetParent(transform); g.transform.position = new Vector3(x, Kernel.Seabed(x, z) + 3.2f, z);
                var l = g.AddComponent<Light>(); l.type = LightType.Point; l.range = 22; l.intensity = 2.6f; l.color = pal[i % 4]; l.shadowResolution = LightShadowResolution.High; glows.Add(l);
                var c = new GameObject("Bulb", typeof(MeshFilter), typeof(MeshRenderer)); c.transform.SetParent(g.transform, false); c.transform.localPosition = Vector3.down * 3.2f; c.transform.localScale = Vector3.one * 2.4f;
                c.GetComponent<MeshFilter>().sharedMesh = coralMesh[i % 2]; var cm = Lit(pal[i % 4], 1.7f); c.GetComponent<MeshRenderer>().sharedMaterial = cm;
                Glow(g.transform, pal[i % 4].WithA(0.35f), 9); yield return null;
            }
            BakeField(); yield return "Риф"; RebuildDecor(); yield return "Водоросли"; RebuildKelp(); yield return null; ApplyLight();
        }

        public static SpriteRenderer Glow(Transform parent, Color c, float size)
        {
            var g = new GameObject("Glow"); g.transform.SetParent(parent, false); g.transform.localScale = Vector3.one * size;
            var s = g.AddComponent<SpriteRenderer>(); s.sprite = Gfx.Glow; s.sharedMaterial = Mats.SpriteAdditive; s.color = c; g.AddComponent<Billboard>();
            return s;
        }

        // ================= метод 4: поле расстояний =================
        public void BakeField()
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            int res = Mathf.Clamp(Mathf.RoundToInt(M.Field[0] / 32f) * 32, 32, 256);
            if (Field.IsCreated) Field.Dispose();
            Field = new NativeArray<float4>(res * res, Allocator.Persistent); FieldRes = res; FieldCell = Kernel.World * 2 / res;
            if (M.Loading.On && M.Loading.Ps[1].I == 1)
            {
                var rk = new NativeArray<float4>(Rocks.Count, Allocator.TempJob); for (int i = 0; i < rk.Length; i++) rk[i] = new float4(Rocks[i].x, Rocks[i].z, Rocks[i].r, Rocks[i].top);
                new FieldJob { rocks = rk, field = Field, res = res, cell = FieldCell }.Schedule(res, 8).Complete(); rk.Dispose();
            }
            else for (int iz = 0; iz < res; iz++) for (int ix = 0; ix < res; ix++)
                {
                    float x = -Kernel.World + (ix + 0.5f) * FieldCell, z = -Kernel.World + (iz + 0.5f) * FieldCell;
                    float best = 1e9f; var f = new float4(0, 0, 1e9f, -100);
                    foreach (var r in Rocks)
                    {
                        float dx = x - r.x, dz = z - r.z, len = math.sqrt(dx * dx + dz * dz) + 0.001f, d = len - r.r;
                        if (d < best) { best = d; f = new float4(dx / len, dz / len, d, r.top); }
                    }
                    Field[ix + iz * res] = f;
                }
            FieldBakeMs = (float)t0.Elapsed.TotalMilliseconds;
        }

        // ================= метод 8: объединение рифа =================
        public void RebuildDecor()
        {
            var rnd = new System.Random(5); decor.Clear();
            Color[] pal = { new Color(0.95f, 0.42f, 0.32f), new Color(0.9f, 0.65f, 0.25f), new Color(0.65f, 0.35f, 0.85f), new Color(0.25f, 0.75f, 0.7f), new Color(0.95f, 0.45f, 0.65f) };
            for (int i = 0; i < Load.Coral.I; i++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 82, z = (float)(rnd.NextDouble() * 2 - 1) * 82, s = 0.8f + (float)rnd.NextDouble() * 1.9f;
                decor.Add(new Decor { mesh = coralMesh[rnd.Next(3)], col = pal[rnd.Next(5)] * (0.65f + 0.5f * (float)rnd.NextDouble()), m = Matrix4x4.TRS(new Vector3(x, Kernel.Seabed(x, z) - 0.1f, z), Quaternion.Euler(0, rnd.Next(360), 0), Vector3.one * s) });
            }
            ApplyBatching();
        }

        public void ApplyBatching()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (decorRoot) { foreach (var r in decorRoot.GetComponentsInChildren<MeshRenderer>()) Destroy(r.sharedMaterial); Destroy(decorRoot.gameObject); }
            if (batchRoot) { foreach (var f in batchRoot.GetComponentsInChildren<MeshFilter>()) Destroy(f.sharedMesh); Destroy(batchRoot.gameObject); }
            if (!M.Batch.On)
            {
                decorRoot = new GameObject("Decor").transform; decorRoot.SetParent(transform);
                foreach (var d in decor)
                {
                    var g = new GameObject("Coral", typeof(MeshFilter), typeof(MeshRenderer)) { layer = LayerReef }; g.transform.SetParent(decorRoot);
                    g.transform.SetPositionAndRotation(d.m.GetPosition(), d.m.rotation); g.transform.localScale = d.m.lossyScale;
                    g.GetComponent<MeshFilter>().sharedMesh = d.mesh;
                    var m = new Material(reefMat); m.SetColor("_Color", d.col); g.GetComponent<MeshRenderer>().sharedMaterial = m;     // уникальный материал
                }
                ReefObjects = decor.Count;
            }
            else
            {
                batchRoot = new GameObject("ReefBatches").transform; batchRoot.SetParent(transform);
                float cs = M.Batch[0]; var map = new Dictionary<Vector2Int, List<Decor>>();
                foreach (var d in decor)
                {
                    var p = d.m.GetPosition(); var k = new Vector2Int(Mathf.FloorToInt((p.x + Kernel.World) / cs), Mathf.FloorToInt((p.z + Kernel.World) / cs));
                    if (!map.TryGetValue(k, out var l)) map[k] = l = new List<Decor>(); l.Add(d);
                }
                foreach (var kv in map)
                {
                    var parts = new CombineInstance[kv.Value.Count]; int vc = 0;
                    for (int i = 0; i < parts.Length; i++) { parts[i] = new CombineInstance { mesh = kv.Value[i].mesh, transform = kv.Value[i].m }; vc += kv.Value[i].mesh.vertexCount; }
                    var mesh = new Mesh { name = "ReefChunk", indexFormat = vc > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                    mesh.CombineMeshes(parts, true, true);
                    var cols = mesh.colors; int o = 0;
                    foreach (var d in kv.Value) { int n = d.mesh.vertexCount; for (int i = 0; i < n; i++) cols[o + i] *= d.col; o += n; }
                    mesh.colors = cols;
                    var g = new GameObject("Chunk", typeof(MeshFilter), typeof(MeshRenderer)) { layer = LayerReef }; g.transform.SetParent(batchRoot);
                    g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterial = reefMat;
                }
                ReefObjects = map.Count;
            }
            BatchMs = (float)sw.Elapsed.TotalMilliseconds;
        }

        // ================= метод 9: анимация водорослей =================
        public void RebuildKelp()
        {
            var rnd = new System.Random(8); kelpAt.Clear();
            for (int i = 0; kelpAt.Count < Load.Kelp.I && i < 20000; i++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 84, z = (float)(rnd.NextDouble() * 2 - 1) * 84;
                if (Mathf.PerlinNoise(x * 0.05f + 9, z * 0.05f + 9) < 0.45f) continue;
                kelpAt.Add(Matrix4x4.TRS(new Vector3(x, Kernel.Seabed(x, z) - 0.2f, z), Quaternion.Euler(0, rnd.Next(360), 0), Vector3.one * (0.7f + 0.7f * (float)rnd.NextDouble())));
            }
            ApplyKelp();
        }

        public void ApplyKelp()
        {
            foreach (var k in cpuKelp) { Destroy(k.mesh); Destroy(k.go); }
            cpuKelp.Clear();
            if (!M.Shader.On)
            {
                if (!kelpRoot) { kelpRoot = new GameObject("KelpCPU").transform; kelpRoot.SetParent(transform); }
                foreach (var m in kelpAt)
                {
                    var g = new GameObject("Kelp", typeof(MeshFilter), typeof(MeshRenderer)) { layer = LayerReef }; g.transform.SetParent(kelpRoot);
                    g.transform.SetPositionAndRotation(m.GetPosition(), m.rotation); g.transform.localScale = m.lossyScale;
                    var mesh = Instantiate(kelpMesh); mesh.MarkDynamic(); g.GetComponent<MeshFilter>().sharedMesh = mesh; g.GetComponent<MeshRenderer>().sharedMaterial = kelpMat;
                    cpuKelp.Add(new CpuKelp { mesh = mesh, go = g, pos = m.GetPosition() });
                }
            }
            kelpMat.SetFloat("_Sway", M.Shader.On ? M.Shader[0] : 0);
        }

        public void TickKelp(Camera cam, float viewDist)
        {
            Cost.Begin(Sys.Kelp);
            if (!M.Shader.On)
            {
                float t = Time.time;
                foreach (var k in cpuKelp)
                {
                    var v = new Vector3[kelpSrc.Length];                                   // новый массив каждый кадр
                    for (int i = 0; i < v.Length; i++)
                    {
                        var p = kelpSrc[i]; float a = kelpCol[i].a; a *= a;
                        float ph = t * 1.3f + k.pos.x * 0.2f + k.pos.z * 0.17f + p.y * 0.35f;
                        p.x += Mathf.Sin(ph) * a * 1.2f; p.z += Mathf.Cos(ph * 0.83f) * a * 0.84f; v[i] = p;
                    }
                    k.mesh.vertices = v; k.mesh.RecalculateNormals();
                }
            }
            else
            {
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
                var rp = new RenderParams(kelpMat) { layer = LayerReef, shadowCastingMode = M.Light.On ? ShadowCastingMode.Off : ShadowCastingMode.On, receiveShadows = true, worldBounds = new Bounds(Vector3.zero, Vector3.one * 400) };
                int n = 0; var c = cam.transform.position; float v2 = viewDist * viewDist;
                for (int i = 0; i < kelpAt.Count; i++)
                {
                    var p = kelpAt[i].GetPosition();
                    if (M.Cull.On)
                    {
                        if ((p - c).sqrMagnitude > v2) continue;
                        bool outside = false; p.y += 6;
                        for (int k = 0; k < 6; k++) if (planes[k].GetDistanceToPoint(p) < -11f) { outside = true; break; }
                        if (outside) continue;
                    }
                    kelpVisible[n++] = kelpAt[i];
                    if (n == 511) { Graphics.RenderMeshInstanced(rp, kelpMesh, 0, kelpVisible, n); n = 0; }
                }
                if (n > 0) Graphics.RenderMeshInstanced(rp, kelpMesh, 0, kelpVisible, n);
            }
            Cost.End(Sys.Kelp);
        }

        // ================= метод 10: бюджет освещения =================
        public void ApplyLight()
        {
            bool on = M.Light.On;
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = on ? UnityEngine.ShadowResolution.Medium : UnityEngine.ShadowResolution.VeryHigh; QualitySettings.shadowCascades = on ? 2 : 4;
            QualitySettings.pixelLightCount = on ? M.Light.Ps[0].I + 1 : 16;
            QualitySettings.shadowDistance = on ? M.Light[1] : 150;
            Sun.shadows = on ? (M.Light[1] < 1 ? LightShadows.None : LightShadows.Hard) : LightShadows.Soft;
            foreach (var l in glows) { l.shadows = on ? LightShadows.None : LightShadows.Soft; l.renderMode = LightRenderMode.ForcePixel; l.enabled = true; }
        }

        readonly List<Light> order = new List<Light>(); Vector3 sortCam; System.Comparison<Light> cmp;
        public void TickLight(Vector3 cam, float shadowScale)
        {
            if (!M.Light.On) return;
            QualitySettings.shadowDistance = M.Light[1] * shadowScale;
            if (order.Count == 0) { order.AddRange(glows); cmp = (a, b) => (a.transform.position - sortCam).sqrMagnitude.CompareTo((b.transform.position - sortCam).sqrMagnitude); }
            if (Time.frameCount % 15 != 0) return;
            sortCam = cam; order.Sort(cmp);
            for (int i = 0; i < order.Count; i++) order[i].enabled = i < M.Light.Ps[0].I;
        }

        void OnDestroy() { if (Field.IsCreated) Field.Dispose(); }
    }

    public class Billboard : MonoBehaviour
    {
        static Camera cam;
        void LateUpdate() { if (!cam) cam = Camera.main; if (cam) transform.rotation = cam.transform.rotation; }
    }
}
