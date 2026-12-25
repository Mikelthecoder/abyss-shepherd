using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Abyss
{
    /// <summary>Параметры шага симуляции косяка (передаются в Job по значению).</summary>
    public struct SimParams
    {
        public int count, useGrid, reach, maxCheck, slice, frame, sharkCount, useField, fieldRes;
        public float3 gridMin, cam, shepherd;
        public int3 dims;
        public float cell, radius, dt, near2, callR, callIn, callPow, fieldMin, fieldCell, time;
    }

    /// <summary>Указатели на неуправляемые массивы: общий код для главного потока, Job System и Burst.</summary>
    public unsafe struct SimPtrs
    {
        [NativeDisableUnsafePtrRestriction] public float3* pos, vel, nPos, nVel, sPos, sVel, avoid;
        [NativeDisableUnsafePtrRestriction] public int* start, cellOf;
        [NativeDisableUnsafePtrRestriction] public float4* field, sharks;
        [NativeDisableUnsafePtrRestriction] public byte* eaten;
    }

    public struct RenderParams2
    {
        public int count, frustum, lodOn;
        public float3 cam;
        public float view2, lod1, lod2;                       // квадраты расстояний
        public float4 p0, p1, p2, p3, p4, p5;                 // плоскости пирамиды видимости
    }

    public unsafe struct RenderPtrs
    {
        [NativeDisableUnsafePtrRestriction] public float3* pos, vel;
        [NativeDisableUnsafePtrRestriction] public float4x4* mats, sorted;
        [NativeDisableUnsafePtrRestriction] public byte* key;
        [NativeDisableUnsafePtrRestriction] public int* groupStart;
    }

    /// <summary>Вычислительное ядро. Один и тот же код выполняется в C# на главном потоке, в Job и в Burst.</summary>
    public static unsafe class Kernel
    {
        public const float World = 88f, Ceiling = 38f;
        public const int Species = 3, Lods = 3, Groups = Species * Lods;

        /// <summary>Высота морского дна (аналитическая функция, без Raycast).</summary>
        public static float Seabed(float x, float z)
        {
            return 3.2f * math.sin(x * 0.045f + 1.3f) * math.cos(z * 0.052f) + 1.6f * math.sin(x * 0.11f - z * 0.09f) + 0.6f * math.sin(x * 0.27f + z * 0.31f);
        }

        // ---------------- сетка: сортировка подсчётом, O(n) ----------------
        public static void BuildGrid(ref SimParams p, ref SimPtrs d)
        {
            int cells = p.dims.x * p.dims.y * p.dims.z;
            UnsafeUtility.MemClear(d.start, (long)(cells + 1) * sizeof(int));
            float inv = 1f / p.cell;
            for (int i = 0; i < p.count; i++)
            {
                float3 q = d.pos[i];
                int cx = math.clamp((int)((q.x - p.gridMin.x) * inv), 0, p.dims.x - 1);
                int cy = math.clamp((int)((q.y - p.gridMin.y) * inv), 0, p.dims.y - 1);
                int cz = math.clamp((int)((q.z - p.gridMin.z) * inv), 0, p.dims.z - 1);
                int c = cx + p.dims.x * (cy + p.dims.y * cz);
                d.cellOf[i] = c;
                d.start[c + 1]++;
            }
            for (int c = 0; c < cells; c++) d.start[c + 1] += d.start[c];
            // раскладываем с конца: после прохода start[c] снова указывает на начало ячейки
            for (int i = p.count - 1; i >= 0; i--)
            {
                int c = d.cellOf[i];
                int slot = --d.start[c + 1];
                d.sPos[slot] = d.pos[i];
                d.sVel[slot] = d.vel[i];
            }
            // start[c+1] теперь хранит начало ячейки c: сдвигаем на один элемент
            for (int c = 0; c < cells; c++) d.start[c] = d.start[c + 1];
            d.start[cells] = p.count;
        }

        // ---------------- шаг одной рыбы ----------------
        public static void Step(int i, ref SimParams p, ref SimPtrs d)
        {
            float3 pos = d.pos[i], vel = d.vel[i];
            d.eaten[i] = 0;
            float px = pos.x, py = pos.y, pz = pos.z;
            float sinkY = Seabed(px, pz);
            int step = 1;
            bool think = true;
            if (p.slice > 1)
            {
                float cx = px - p.cam.x, cy = py - p.cam.y, cz = pz - p.cam.z;
                if (cx * cx + cy * cy + cz * cz > p.near2) { step = p.slice; think = (i + p.frame) % p.slice == 0; }
            }

            // акулы проверяются всегда: игровая логика не зависит от частоты обновления
            float fleeX = 0, fleeY = 0, fleeZ = 0; bool panic = false;
            for (int s = 0; s < p.sharkCount; s++)
            {
                float4 sh = d.sharks[s];
                float dx = px - sh.x, dy = py - sh.y, dz = pz - sh.z;
                float d2 = dx * dx + dy * dy + dz * dz;
                if (d2 < 100f)
                {
                    if (sh.w > 0.5f && d2 < 2.2f) d.eaten[i] = 1;
                    float dist = math.sqrt(d2) + 0.01f, k = (1f - dist / 10f) * 46f / dist;
                    fleeX += dx * k; fleeY += dy * k; fleeZ += dz * k; panic = true;
                }
            }

            // рыбы расступаются перед камерой
            {
                float dx = px - p.cam.x, dy = py - p.cam.y, dz = pz - p.cam.z, d2 = dx * dx + dy * dy + dz * dz;
                if (d2 < 49f) { float dist = math.sqrt(d2) + 0.01f, k = (7f - dist) * 14f / dist; fleeX += dx * k; fleeY += dy * k; fleeZ += dz * k; }
            }

            if (think)
            {
                float sx = 0, sy = 0, sz = 0, ax = 0, ay = 0, az = 0, mx = 0, my = 0, mz = 0;
                int n = 0;
                float r2 = p.radius * p.radius;
                if (p.useGrid == 0)
                {
                    // полный перебор: O(n) на рыбу, O(n^2) на косяк
                    for (int j = 0; j < p.count; j++)
                    {
                        float3* q = d.pos + j;
                        float dx = px - q->x, dy = py - q->y, dz = pz - q->z;
                        float d2 = dx * dx + dy * dy + dz * dz;
                        if (d2 > r2 || d2 < 1e-8f) continue;
                        float inv = 1f / (d2 + 0.05f);
                        sx += dx * inv; sy += dy * inv; sz += dz * inv;
                        float3* w = d.vel + j;
                        ax += w->x; ay += w->y; az += w->z;
                        mx += q->x; my += q->y; mz += q->z;
                        n++;
                    }
                }
                else
                {
                    float invC = 1f / p.cell;
                    int cx = math.clamp((int)((px - p.gridMin.x) * invC), 0, p.dims.x - 1);
                    int cy = math.clamp((int)((py - p.gridMin.y) * invC), 0, p.dims.y - 1);
                    int cz = math.clamp((int)((pz - p.gridMin.z) * invC), 0, p.dims.z - 1);
                    int x0 = math.max(cx - p.reach, 0), x1 = math.min(cx + p.reach, p.dims.x - 1);
                    int y0 = math.max(cy - p.reach, 0), y1 = math.min(cy + p.reach, p.dims.y - 1);
                    int z0 = math.max(cz - p.reach, 0), z1 = math.min(cz + p.reach, p.dims.z - 1);
                    int total = 0;
                    for (int z = z0; z <= z1; z++)
                        for (int y = y0; y <= y1; y++)
                        {
                            int row = p.dims.x * (y + p.dims.y * z);
                            total += d.start[row + x1 + 1] - d.start[row + x0];
                        }
                    // равномерная выборка соседей: лимит не создаёт смещения в сторону первых ячеек
                    int stride = math.max(1, total / p.maxCheck);
                    int phase = stride > 1 ? (i + p.frame) % stride : 0;
                    for (int z = z0; z <= z1; z++)
                        for (int y = y0; y <= y1; y++)
                        {
                            int row = p.dims.x * (y + p.dims.y * z);
                            int e = d.start[row + x1 + 1];
                            for (int j = d.start[row + x0] + phase; j < e; j += stride)
                            {
                                float3* q = d.sPos + j;
                                float dx = px - q->x, dy = py - q->y, dz = pz - q->z;
                                float d2 = dx * dx + dy * dy + dz * dz;
                                if (d2 > r2 || d2 < 1e-8f) continue;
                                float inv = 1f / (d2 + 0.05f);
                                sx += dx * inv; sy += dy * inv; sz += dz * inv;
                                float3* w = d.sVel + j;
                                ax += w->x; ay += w->y; az += w->z;
                                mx += q->x; my += q->y; mz += q->z;
                                n++;
                            }
                        }
                }

                float fx = 0, fy = 0, fz = 0;
                if (n > 0)
                {
                    float k = 1f / n;
                    fx = sx * k * 24f + (ax * k - vel.x) * 1.5f + (mx * k - px) * 1.0f;
                    fy = sy * k * 24f + (ay * k - vel.y) * 1.5f + (my * k - py) * 1.0f;
                    fz = sz * k * 24f + (az * k - vel.z) * 1.5f + (mz * k - pz) * 1.0f;
                }

                // зов пастыря
                float tx = p.shepherd.x - px, ty = p.shepherd.y - py, tz = p.shepherd.z - pz;
                float td = math.sqrt(tx * tx + ty * ty + tz * tz) + 0.01f;
                if (td < p.callR && td > p.callIn)
                {
                    float k = p.callPow * math.min(1f, (td - p.callIn) / 6f) / td;
                    fx += tx * k; fy += ty * k; fz += tz * k;
                }

                // блуждание
                float a = i * 1.618f + p.time * 0.35f;
                fx += math.sin(a) * 1.6f; fz += math.cos(a * 1.13f) * 1.6f; fy += math.sin(a * 0.71f) * 0.9f;

                // препятствия: поле расстояний или результат физического запроса
                if (p.useField != 0)
                {
                    int ix = math.clamp((int)((px - p.fieldMin) / p.fieldCell), 0, p.fieldRes - 1);
                    int iz = math.clamp((int)((pz - p.fieldMin) / p.fieldCell), 0, p.fieldRes - 1);
                    float4 f = d.field[ix + iz * p.fieldRes];
                    if (f.z < 3f && py < f.w + 1.5f) { float k = (3f - f.z) * 12f; fx += f.x * k; fz += f.y * k; }
                }
                else { float3 o = d.avoid[i]; fx += o.x; fy += o.y; fz += o.z; }

                // дно, поверхность, границы
                if (py < sinkY + 2.5f) fy += (sinkY + 2.5f - py) * 14f;
                if (py > Ceiling - 6f) fy -= (py - Ceiling + 6f) * 6f;
                if (px > World - 8f) fx -= (px - World + 8f) * 5f; else if (px < -World + 8f) fx -= (px + World - 8f) * 5f;
                if (pz > World - 8f) fz -= (pz - World + 8f) * 5f; else if (pz < -World + 8f) fz -= (pz + World - 8f) * 5f;
                fy -= vel.y * 0.8f;

                float h = p.dt * step;
                vel.x += fx * h; vel.y += fy * h; vel.z += fz * h;
            }
            vel.x += fleeX * p.dt; vel.y += fleeY * p.dt; vel.z += fleeZ * p.dt;

            float sp = math.sqrt(vel.x * vel.x + vel.y * vel.y + vel.z * vel.z) + 1e-5f;
            float maxV = panic ? 15f : 9.5f, minV = 3f;
            float c2 = sp > maxV ? maxV / sp : sp < minV ? minV / sp : 1f;
            vel.x *= c2; vel.y *= c2; vel.z *= c2;
            pos.x = math.clamp(px + vel.x * p.dt, -World, World);
            pos.y = math.clamp(py + vel.y * p.dt, sinkY + 0.4f, Ceiling);
            pos.z = math.clamp(pz + vel.z * p.dt, -World, World);
            d.nPos[i] = pos; d.nVel[i] = vel;
        }

        // ---------------- отсечение, выбор LOD, матрица ----------------
        static bool Outside(in float4 pl, float x, float y, float z) => pl.x * x + pl.y * y + pl.z * z + pl.w < -1.2f;

        public static void Instance(int i, ref RenderParams2 r, ref RenderPtrs d)
        {
            float3 p = d.pos[i];
            float dx = p.x - r.cam.x, dy = p.y - r.cam.y, dz = p.z - r.cam.z;
            float d2 = dx * dx + dy * dy + dz * dz;
            if (r.frustum != 0)
            {
                if (d2 > r.view2 || Outside(r.p0, p.x, p.y, p.z) || Outside(r.p1, p.x, p.y, p.z) || Outside(r.p2, p.x, p.y, p.z)
                    || Outside(r.p3, p.x, p.y, p.z) || Outside(r.p4, p.x, p.y, p.z) || Outside(r.p5, p.x, p.y, p.z)) { d.key[i] = 255; return; }
            }
            int lod = r.lodOn == 0 ? 0 : d2 < r.lod1 ? 0 : d2 < r.lod2 ? 1 : 2;
            d.key[i] = (byte)(i % Species * Lods + lod);
            float3 v = d.vel[i];
            float inv = 1f / (math.sqrt(v.x * v.x + v.y * v.y + v.z * v.z) + 1e-5f);
            float fx = v.x * inv, fy = v.y * inv, fz = v.z * inv;
            float rl = 1f / (math.sqrt(fx * fx + fz * fz) + 1e-5f);
            float rx = fz * rl, rz = -fx * rl;                                  // right = up × forward
            float ux = fy * rz, uy = fz * rx - fx * rz, uz = -fy * rx;          // up = forward × right
            float s = 0.5f + (i * 7919 % 100) * 0.004f;
            d.mats[i] = new float4x4(
                new float4(rx * s, 0, rz * s, 0), new float4(ux * s, uy * s, uz * s, 0),
                new float4(fx * s, fy * s, fz * s, 0), new float4(p.x, p.y, p.z, 1));
        }

        public static void Compact(ref RenderParams2 r, ref RenderPtrs d)
        {
            int* cnt = stackalloc int[Groups];
            for (int g = 0; g < Groups; g++) cnt[g] = 0;
            for (int i = 0; i < r.count; i++) if (d.key[i] != 255) cnt[d.key[i]]++;
            int acc = 0;
            for (int g = 0; g < Groups; g++) { d.groupStart[g] = acc; acc += cnt[g]; cnt[g] = d.groupStart[g]; }
            d.groupStart[Groups] = acc;
            for (int i = 0; i < r.count; i++) { int k = d.key[i]; if (k != 255) d.sorted[cnt[k]++] = d.mats[i]; }
        }

        // ---------------- сводка по косяку для игровой логики ----------------
        public static void Tally(int count, float3* pos, byte* eaten, float3 spring, float springR2, float3 shepherd, int* outI, float* outF)
        {
            float x = 0, y = 0, z = 0; int inside = 0, follow = 0, ate = 0;
            for (int i = 0; i < count; i++)
            {
                float3 p = pos[i];
                x += p.x; y += p.y; z += p.z;
                float dx = p.x - spring.x, dz = p.z - spring.z;
                if (dx * dx + dz * dz < springR2) inside++;
                dx = p.x - shepherd.x; dz = p.z - shepherd.z;
                if (dx * dx + dz * dz < 484f) follow++;
                if (eaten[i] != 0 && ate < 32) outI[4 + ate++] = i;
            }
            outI[0] = inside; outI[1] = follow; outI[2] = ate;
            float k = 1f / math.max(1, count);
            outF[0] = x * k; outF[1] = y * k; outF[2] = z * k;
        }
    }

    /// <summary>Карта расстояний до скал, строка за строкой.</summary>
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public struct FieldJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float4> rocks; [NativeDisableParallelForRestriction] public NativeArray<float4> field; public int res; public float cell;
        public void Execute(int iz)
        {
            for (int ix = 0; ix < res; ix++)
            {
                float x = -Kernel.World + (ix + 0.5f) * cell, z = -Kernel.World + (iz + 0.5f) * cell, best = 1e9f; var f = new float4(0, 0, 1e9f, -100);
                for (int k = 0; k < rocks.Length; k++)
                {
                    var r = rocks[k]; float dx = x - r.x, dz = z - r.y, len = math.sqrt(dx * dx + dz * dz) + 0.001f, d = len - r.z;
                    if (d < best) { best = d; f = new float4(dx / len, dz / len, d, r.w); }
                }
                field[ix + iz * res] = f;
            }
        }
    }

    // ================== обёртки: обычный Job и Job, компилируемый Burst ==================
    public struct StepJob : IJobParallelFor { public SimParams p; public SimPtrs d; public void Execute(int i) => Kernel.Step(i, ref p, ref d); }
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public struct StepJobBurst : IJobParallelFor { public SimParams p; public SimPtrs d; public void Execute(int i) => Kernel.Step(i, ref p, ref d); }

    public struct GridJob : IJob { public SimParams p; public SimPtrs d; public void Execute() => Kernel.BuildGrid(ref p, ref d); }
    [BurstCompile]
    public struct GridJobBurst : IJob { public SimParams p; public SimPtrs d; public void Execute() => Kernel.BuildGrid(ref p, ref d); }

    public struct InstanceJob : IJobParallelFor { public RenderParams2 r; public RenderPtrs d; public void Execute(int i) => Kernel.Instance(i, ref r, ref d); }
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public struct InstanceJobBurst : IJobParallelFor { public RenderParams2 r; public RenderPtrs d; public void Execute(int i) => Kernel.Instance(i, ref r, ref d); }

    public struct CompactJob : IJob { public RenderParams2 r; public RenderPtrs d; public void Execute() => Kernel.Compact(ref r, ref d); }
    [BurstCompile]
    public struct CompactJobBurst : IJob { public RenderParams2 r; public RenderPtrs d; public void Execute() => Kernel.Compact(ref r, ref d); }
}
