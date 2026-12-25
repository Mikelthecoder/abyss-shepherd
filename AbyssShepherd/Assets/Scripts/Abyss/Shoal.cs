using Labs.Common;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Abyss
{
    /// <summary>Косяк рыб: данные, шаг симуляции и отрисовка. Методы 1, 2, 3, 4, 5, 6, 7.</summary>
    public unsafe class Shoal : MonoBehaviour
    {
        public const int Cap = 20000, MaxCells = 700000;
        public int Count;
        NativeArray<float3> pos, vel, nPos, nVel, sPos, sVel, avoid;
        NativeArray<int> start, cellOf, groupStart;
        NativeArray<byte> eaten, key;
        NativeArray<Matrix4x4> mats, sorted;
        public NativeArray<float4> Sharks;
        public Vector3 Centroid; public int Inside, Following, Eaten; readonly int[] outI = new int[40]; readonly float[] outF = new float[4];
        public readonly int[] LodCount = new int[3]; public int Drawn, DrawGroups;
        public Vector3 Shepherd; public float CallR = 26, CallPow = 13; public Vector2 Spring; public float SpringR = 11;
        public float ViewDist = 80, LodScale = 1; public int SliceK = 1;
        public Vector3[] Nursery;
        int frame; float simTime;
        readonly Mesh[] mesh = new Mesh[3]; readonly Material[] instMat = new Material[3];
        public static readonly Color[] SpeciesCol = { new Color(1f, 0.62f, 0.2f), new Color(0.25f, 0.85f, 1f), new Color(1f, 0.38f, 0.65f) };
        public readonly int[] Tris = new int[3];

        // режим GameObject
        class FishGo { public GameObject go; public Transform tr; public MeshFilter mf; public MeshRenderer mr; public int lod; }
        FishGo[] gos; Transform goRoot; bool goPhysics, goRender; int goCount;
        readonly Plane[] planes = new Plane[6];
        public System.Action<Vector3> OnEaten;

        public void Init()
        {
            NativeArray<T> A<T>(int n) where T : struct => new NativeArray<T>(n, Allocator.Persistent);
            pos = A<float3>(Cap); vel = A<float3>(Cap); nPos = A<float3>(Cap); nVel = A<float3>(Cap); sPos = A<float3>(Cap); sVel = A<float3>(Cap); avoid = A<float3>(Cap);
            start = A<int>(MaxCells + 2); cellOf = A<int>(Cap); groupStart = A<int>(Kernel.Groups + 1); eaten = A<byte>(Cap); key = A<byte>(Cap);
            mats = A<Matrix4x4>(Cap); sorted = A<Matrix4x4>(Cap); Sharks = A<float4>(16);
            Color back = new Color(0.55f, 0.55f, 0.6f), belly = Color.white, fin = new Color(0.8f, 0.8f, 0.8f);
            mesh[0] = Meshes.Fish("FishLOD0", 26, 18, 0.16f, 0.27f, 1.3f, back, belly, fin, false);
            mesh[1] = Meshes.Fish("FishLOD1", 9, 7, 0.16f, 0.27f, 1.3f, back, belly, fin, false);
            mesh[2] = Meshes.Fish("FishLOD2", 3, 4, 0.16f, 0.27f, 1.3f, back, belly, fin, false);
            for (int i = 0; i < 3; i++) { Tris[i] = (int)mesh[i].GetIndexCount(0) / 3; instMat[i] = FishMat(i); instMat[i].enableInstancing = true; }
        }

        static Material FishMat(int s) { var m = Reef.Lit(SpeciesCol[s], 0.32f, 0.6f); m.SetFloat("_Wobble", 0.2f); m.SetFloat("_Rim", 0.7f); m.SetFloat("_Spots", 1.4f); return m; }

        public void ResetShoal(int n, int seed = 1)
        {
            Count = Mathf.Min(n, Cap); var r = new Unity.Mathematics.Random((uint)(seed * 7919 + 1)); simTime = 0; frame = 0;
            float rad = 6 + math.pow(Count, 1f / 3f) * 0.9f;
            for (int i = 0; i < Count; i++)
            {
                var p = new float3(0, 13, 0) + r.NextFloat3Direction() * rad * math.pow(r.NextFloat(), 0.33f); p.y = math.clamp(p.y, Kernel.Seabed(p.x, p.z) + 2, 32);
                pos[i] = p; vel[i] = r.NextFloat3Direction() * 4; avoid[i] = 0;
            }
            RebuildGos();
        }

        public void SetCount(int n)
        {
            n = Mathf.Min(n, Cap); var r = new Unity.Mathematics.Random((uint)(n + 17));
            for (int i = Count; i < n; i++) { pos[i] = (float3)Centroid + r.NextFloat3Direction() * 10; vel[i] = r.NextFloat3Direction() * 4; avoid[i] = 0; }
            Count = n; RebuildGos();
        }

        /// <summary>GameObject нужны, если выключен инстансинг (отрисовка) или поле расстояний (физика).</summary>
        public void RebuildGos()
        {
            goRender = !M.Instancing.On; goPhysics = !M.Field.On;
            if (goRoot) { if (gos != null) foreach (var g in gos) if (g.mr) Destroy(g.mr.sharedMaterial); Destroy(goRoot.gameObject); goRoot = null; gos = null; goCount = 0; }
            if (!goRender && !goPhysics) return;
            goRoot = new GameObject("FishObjects").transform; goRoot.SetParent(transform); gos = new FishGo[Count]; goCount = Count;
            for (int i = 0; i < Count; i++)
            {
                var g = new GameObject("Fish") { layer = 9 }; var f = new FishGo { go = g, tr = g.transform }; g.transform.SetParent(goRoot, false); g.transform.position = pos[i];
                float s = 0.5f + (i * 7919 % 100) * 0.004f; g.transform.localScale = Vector3.one * s;
                if (goRender)
                {
                    f.mf = g.AddComponent<MeshFilter>(); f.mr = g.AddComponent<MeshRenderer>(); f.mf.sharedMesh = mesh[0];
                    f.mr.sharedMaterial = FishMat(i % 3);                                          // свой материал: батчинг невозможен
                }
                if (goPhysics)
                {
                    var c = g.AddComponent<SphereCollider>(); c.radius = 0.4f; var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;
                }
                gos[i] = f;
            }
        }

        SimPtrs Ptrs() => new SimPtrs
        {
            pos = (float3*)pos.GetUnsafePtr(), vel = (float3*)vel.GetUnsafePtr(), nPos = (float3*)nPos.GetUnsafePtr(), nVel = (float3*)nVel.GetUnsafePtr(),
            sPos = (float3*)sPos.GetUnsafePtr(), sVel = (float3*)sVel.GetUnsafePtr(), avoid = (float3*)avoid.GetUnsafePtr(),
            start = (int*)start.GetUnsafePtr(), cellOf = (int*)cellOf.GetUnsafePtr(), eaten = (byte*)eaten.GetUnsafePtr(), sharks = (float4*)Sharks.GetUnsafePtr()
        };

        public void Tick(Reef reef, Vector3 cam, int sharkCount, float dt)
        {
            frame++; simTime += dt;
            // ---- препятствия через физику (метод 4 выключен) ----
            if (!M.Field.On && gos != null)
            {
                Cost.Begin(Sys.Obstacles);
                int mask = 1 << Reef.LayerRock;
                for (int i = 0; i < Count; i++)
                {
                    Vector3 p = pos[i]; float3 f = 0;
                    var hits = Physics.OverlapSphere(p, 3f, mask);                                   // массив результатов на каждую рыбу
                    foreach (var h in hits) { var q = p - h.ClosestPoint(p); float len = q.magnitude; f += (float3)(q / (len + 0.01f)) * (3f - len) * 12f; }
                    avoid[i] = f;
                }
                Cost.End(Sys.Obstacles);
            }

            Cost.Begin(Sys.Sim);
            float cell = M.Grid[0], R = 3f;
            var dims = new int3((int)math.ceil(Kernel.World * 2 / cell), (int)math.ceil(48 / cell), (int)math.ceil(Kernel.World * 2 / cell));
            var sp = new SimParams
            {
                count = Count, useGrid = M.Grid.On ? 1 : 0, cell = cell, dims = dims, gridMin = new float3(-Kernel.World, -8, -Kernel.World), reach = (int)math.ceil(R / cell - 0.001f), maxCheck = M.Grid.Ps[1].I,
                radius = R, dt = dt, slice = M.Slice.On ? SliceK : 1, frame = frame, near2 = M.Slice[1] * M.Slice[1], cam = cam, shepherd = Shepherd, callR = Mathf.Max(CallR, 14 + 0.8f * Mathf.Pow(Count, 1f / 3f) * 1.4f), callIn = 2f + 0.62f * Mathf.Pow(Count, 1f / 3f), callPow = CallPow,
                sharkCount = sharkCount, useField = M.Field.On ? 1 : 0, fieldRes = reef.FieldRes, fieldMin = -Kernel.World, fieldCell = reef.FieldCell, time = simTime
            };
            var d = Ptrs(); d.field = (float4*)reef.Field.GetUnsafeReadOnlyPtr();
            bool jobs = M.Jobs.On, burst = M.Jobs.Ps[2].I == 1; int batch = Mathf.Max(1, M.Jobs.Ps[1].I);
            if (!jobs)
            {
                if (sp.useGrid != 0) Kernel.BuildGrid(ref sp, ref d);
                for (int i = 0; i < Count; i++) Kernel.Step(i, ref sp, ref d);
            }
            else if (burst)
            {
                JobHandle h = default;
                if (sp.useGrid != 0) h = new GridJobBurst { p = sp, d = d }.Schedule();
                new StepJobBurst { p = sp, d = d }.Schedule(Count, batch, h).Complete();
            }
            else
            {
                JobHandle h = default;
                if (sp.useGrid != 0) h = new GridJob { p = sp, d = d }.Schedule();
                new StepJob { p = sp, d = d }.Schedule(Count, batch, h).Complete();
            }
            (pos, nPos) = (nPos, pos); (vel, nVel) = (nVel, vel);
            fixed (int* oi = outI) fixed (float* of = outF)
                Kernel.Tally(Count, (float3*)pos.GetUnsafePtr(), (byte*)eaten.GetUnsafePtr(), new float3(Spring.x, 0, Spring.y), SpringR * SpringR, Shepherd, oi, of);
            Inside = outI[0]; Following = outI[1]; Centroid = new Vector3(outF[0], outF[1], outF[2]);
            for (int k = 0; k < outI[2]; k++)
            {
                int i = outI[4 + k]; Eaten++; OnEaten?.Invoke(pos[i]);
                var n = Nursery[(i + frame) % Nursery.Length]; pos[i] = new float3(n.x + math.sin(i) * 3, n.y + math.cos(i * 2.1f) * 2, n.z + math.cos(i) * 3); vel[i] = new float3(0, 0, 4);
            }
            Cost.End(Sys.Sim);
        }

        // ================= отрисовка =================
        public void Draw(Camera cam)
        {
            Cost.Begin(Sys.FishDraw);
            Vector3 cp = cam.transform.position; float l1 = M.Lod[0] * LodScale, l2 = Mathf.Max(M.Lod[1], M.Lod[0] + 1) * LodScale;
            LodCount[0] = LodCount[1] = LodCount[2] = 0; Drawn = 0; DrawGroups = 0;
            if (gos != null)
            {
                float v2 = ViewDist * ViewDist; bool lod = M.Lod.On, cull = M.Cull.On;
                for (int i = 0; i < goCount && i < Count; i++)
                {
                    var g = gos[i]; Vector3 p = pos[i];
                    g.tr.SetPositionAndRotation(p, Quaternion.LookRotation(vel[i]));
                    if (!goRender) continue;
                    float d2 = (p - cp).sqrMagnitude; bool vis = !cull || d2 < v2;
                    if (g.mr.enabled != vis) g.mr.enabled = vis;
                    int l = !lod ? 0 : d2 < l1 * l1 ? 0 : d2 < l2 * l2 ? 1 : 2;
                    if (l != g.lod) { g.lod = l; g.mf.sharedMesh = mesh[l]; }
                    if (vis) { LodCount[l]++; Drawn++; }
                }
            }
            if (!goRender) DrawInstanced(cam, cp, l1, l2);
            Cost.End(Sys.FishDraw);
        }

        void DrawInstanced(Camera cam, Vector3 cp, float l1, float l2)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            float4 Pl(int i) => new float4(planes[i].normal.x, planes[i].normal.y, planes[i].normal.z, planes[i].distance);
            var r = new RenderParams2 { count = Count, frustum = M.Cull.On ? 1 : 0, lodOn = M.Lod.On ? 1 : 0, cam = cp, view2 = ViewDist * ViewDist, lod1 = l1 * l1, lod2 = l2 * l2, p0 = Pl(0), p1 = Pl(1), p2 = Pl(2), p3 = Pl(3), p4 = Pl(4), p5 = Pl(5) };
            var d = new RenderPtrs { pos = (float3*)pos.GetUnsafePtr(), vel = (float3*)vel.GetUnsafePtr(), mats = (float4x4*)mats.GetUnsafePtr(), sorted = (float4x4*)sorted.GetUnsafePtr(), key = (byte*)key.GetUnsafePtr(), groupStart = (int*)groupStart.GetUnsafePtr() };
            int batch = Mathf.Max(1, M.Jobs.Ps[1].I);
            if (!M.Jobs.On) { for (int i = 0; i < Count; i++) Kernel.Instance(i, ref r, ref d); Kernel.Compact(ref r, ref d); }
            else if (M.Jobs.Ps[2].I == 1) new CompactJobBurst { r = r, d = d }.Schedule(new InstanceJobBurst { r = r, d = d }.Schedule(Count, batch)).Complete();
            else new CompactJob { r = r, d = d }.Schedule(new InstanceJob { r = r, d = d }.Schedule(Count, batch)).Complete();

            int max = Mathf.Clamp(M.Instancing.Ps[0].I, 1, 1023); var b = new Bounds(Vector3.zero, Vector3.one * 400);
            for (int g = 0; g < Kernel.Groups; g++)
            {
                int s = groupStart[g], e = groupStart[g + 1], lod = g % 3; if (e == s) continue;
                LodCount[lod] += e - s; Drawn += e - s;
                var rp = new RenderParams(instMat[g / 3]) { layer = 9, worldBounds = b, receiveShadows = true, shadowCastingMode = M.Light.On && lod > 0 ? ShadowCastingMode.Off : ShadowCastingMode.On };
                for (; s < e; s += max) { Graphics.RenderMeshInstanced(rp, mesh[lod], 0, sorted, Mathf.Min(max, e - s), s); DrawGroups++; }
            }
        }

        public void ApplyWorkers()
        {
            JobsUtility.JobWorkerCount = Mathf.Clamp(M.Jobs.Ps[0].I, 1, JobsUtility.JobWorkerMaximumCount);
        }

        public Vector3[] CopyPositions() { var a = new Vector3[Count]; for (int i = 0; i < Count; i++) a[i] = pos[i]; return a; }
        public Vector3 At(int i) => pos[i];

        void OnDestroy()
        {
            void D<T>(NativeArray<T> a) where T : struct { if (a.IsCreated) a.Dispose(); }
            D(pos); D(vel); D(nPos); D(nVel); D(sPos); D(sVel); D(avoid); D(start); D(cellOf); D(groupStart); D(eaten); D(key); D(mats); D(sorted); D(Sharks);
        }
    }
}
