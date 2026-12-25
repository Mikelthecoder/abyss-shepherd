using System.Collections.Generic;
using System.Linq;
using Labs.Common;
using Unity.Mathematics;
using UnityEngine;

namespace Abyss
{
    public enum SharkState { Patrol, Hunt, Attack, Stunned, Flee }

    /// <summary>Стая акул: конечный автомат поведения и навигация (метод 13).</summary>
    public class SharkPack : MonoBehaviour
    {
        public class Shark { public Transform tr; public Vector3 vel; public SharkState state; public float timer; public int seed; public Vector2 dir; public Material mat; }
        public readonly List<Shark> List = new List<Shark>();
        const int Res = 80; const float Cell = Kernel.World * 2 / Res;
        readonly bool[] blocked = new bool[Res * Res];
        readonly Vector2[] flow = new Vector2[Res * Res]; readonly bool[] seen = new bool[Res * Res]; readonly int[] queue = new int[Res * Res];
        float nextFlow; Mesh mesh; public int PathNodes; public float FlowMs; public int Recalcs;
        static readonly int[] NX = { 1, -1, 0, 0, 1, 1, -1, -1 }, NY = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public void Init(Reef reef)
        {
            mesh = Meshes.Fish("Shark", 30, 20, 0.5f, 0.58f, 5.2f, new Color(0.22f, 0.3f, 0.38f), new Color(0.75f, 0.8f, 0.82f), new Color(0.2f, 0.27f, 0.34f), true);
            for (int y = 0; y < Res; y++) for (int x = 0; x < Res; x++)
                {
                    var p = Center(x, y);
                    foreach (var r in reef.Rocks) if ((p.x - r.x) * (p.x - r.x) + (p.y - r.z) * (p.y - r.z) < (r.r + 1.6f) * (r.r + 1.6f)) blocked[x + y * Res] = true;
                }
        }

        static Vector2 Center(int x, int y) => new Vector2(-Kernel.World + (x + 0.5f) * Cell, -Kernel.World + (y + 0.5f) * Cell);
        static int CellOf(float x, float z) => Mathf.Clamp((int)((x + Kernel.World) / Cell), 0, Res - 1) + Res * Mathf.Clamp((int)((z + Kernel.World) / Cell), 0, Res - 1);

        public void SetCount(int n)
        {
            while (List.Count > n) { var s = List[List.Count - 1]; Destroy(s.mat); Destroy(s.tr.gameObject); List.RemoveAt(List.Count - 1); }
            while (List.Count < n)
            {
                var g = new GameObject("Shark", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(transform);
                g.GetComponent<MeshFilter>().sharedMesh = mesh; var m = Reef.Lit(Color.white, 0.05f, 0.5f); m.SetFloat("_Wobble", 0.16f); m.SetFloat("_Rim", 0.6f); g.GetComponent<MeshRenderer>().sharedMaterial = m;
                List.Add(new Shark { tr = g.transform, mat = m, seed = List.Count });
                Place(List.Count - 1);
            }
        }

        void Place(int i) { float a = i * 2.4f; var s = List[i]; s.tr.position = new Vector3(Mathf.Cos(a) * 62, 14, Mathf.Sin(a) * 62); s.vel = Vector3.zero; s.state = SharkState.Patrol; s.timer = 1.5f + i * 0.7f; }
        public void ResetAll() { for (int i = 0; i < List.Count; i++) Place(i); nextFlow = 0; }

        public int Stun(Vector3 p, float r)
        {
            int n = 0;
            foreach (var s in List) if ((s.tr.position - p).sqrMagnitude < r * r) { s.state = SharkState.Stunned; s.timer = 1.2f; n++; }
            return n;
        }

        public void Tick(Shoal shoal, float dt)
        {
            Cost.Begin(Sys.AI);
            Vector3 target = shoal.Centroid; PathNodes = 0;
            if (M.Flow.On && Time.time >= nextFlow) { nextFlow = Time.time + M.Flow[0]; BuildFlow(CellOf(target.x, target.z)); }
            for (int i = 0; i < List.Count; i++)
            {
                var s = List[i]; var p = s.tr.position; s.timer -= dt; Vector3 want; float speed;
                float dist = (target - p).magnitude;
                switch (s.state)       // конечный автомат
                {
                    case SharkState.Patrol: if (s.timer <= 0) s.state = SharkState.Hunt; break;
                    case SharkState.Hunt: if (dist < 15) { s.state = SharkState.Attack; s.timer = 3.5f; } break;
                    case SharkState.Attack: if (s.timer <= 0) { s.state = SharkState.Flee; s.timer = 4f; } break;
                    case SharkState.Stunned: if (s.timer <= 0) { s.state = SharkState.Flee; s.timer = 6f; } break;
                    case SharkState.Flee: if (s.timer <= 0) { s.state = SharkState.Patrol; s.timer = 1.5f + (s.seed % 3); } break;
                }
                // путь ищется всегда: так затраты не зависят от фазы боя
                s.dir = M.Flow.On ? flow[CellOf(p.x, p.z)] : AStar(CellOf(p.x, p.z), CellOf(target.x, target.z));
                switch (s.state)
                {
                    case SharkState.Hunt: want = new Vector3(s.dir.x, Mathf.Clamp((target.y - p.y) * 0.2f, -0.5f, 0.5f), s.dir.y); speed = 8.5f; break;
                    case SharkState.Attack: want = (shoal.At((s.seed * 97) % Mathf.Max(1, shoal.Count)) - p); speed = 11.5f; break;
                    case SharkState.Stunned: want = Vector3.zero; speed = 0; break;
                    case SharkState.Flee: want = new Vector3(p.x - target.x, 6, p.z - target.z); speed = 10; break;
                    default: float a = Time.time * 0.2f + s.seed * 2.1f; want = new Vector3(Mathf.Cos(a) * 58 - p.x, 14 - p.y, Mathf.Sin(a) * 58 - p.z); speed = 5; break;
                }
                s.vel = Vector3.Lerp(s.vel, want.normalized * speed, 1 - Mathf.Exp(-2.2f * dt));
                p += s.vel * dt; int c = CellOf(p.x, p.z);
                if (blocked[c] && s.state != SharkState.Hunt) { var q = Center(c % Res, c / Res); var o = new Vector2(p.x - q.x, p.z - q.y).normalized * 4 * dt; p.x += o.x; p.z += o.y; }
                p.x = Mathf.Clamp(p.x, -84, 84); p.z = Mathf.Clamp(p.z, -84, 84); p.y = Mathf.Clamp(p.y, Kernel.Seabed(p.x, p.z) + 1.5f, 34);
                s.tr.position = p; if (s.vel.sqrMagnitude > 0.05f) s.tr.rotation = Quaternion.Slerp(s.tr.rotation, Quaternion.LookRotation(s.vel), 6 * dt);
                shoal.Sharks[i] = new float4(p.x, p.y, p.z, s.state == SharkState.Attack ? 1 : 0);
            }
            Cost.End(Sys.AI);
        }

        // ---------- «до»: A* со списками и линейным поиском минимума ----------
        class Node { public int cell; public float g, f; public Node parent; }
        Vector2 AStar(int from, int to)
        {
            if (from == to) return Vector2.zero;
            var open = new List<Node> { new Node { cell = from } }; var closed = new HashSet<int>(); var best = new Dictionary<int, float> { [from] = 0 };
            int tx = to % Res, ty = to / Res;
            while (open.Count > 0)
            {
                int bi = 0; for (int i = 1; i < open.Count; i++) if (open[i].f < open[bi].f) bi = i;
                var n = open[bi]; open.RemoveAt(bi); if (!closed.Add(n.cell)) continue; PathNodes++;
                if (n.cell == to) { while (n.parent != null && n.parent.cell != from) n = n.parent; return (Center(n.cell % Res, n.cell / Res) - Center(from % Res, from / Res)).normalized; }
                int x = n.cell % Res, y = n.cell / Res;
                for (int k = 0; k < 8; k++)
                {
                    int cx = x + NX[k], cy = y + NY[k]; if (cx < 0 || cy < 0 || cx >= Res || cy >= Res) continue; int c = cx + cy * Res;
                    if ((blocked[c] && c != to) || closed.Contains(c)) continue;
                    float g = n.g + (k < 4 ? 1f : 1.414f); if (best.TryGetValue(c, out float old) && old <= g) continue; best[c] = g;
                    open.Add(new Node { cell = c, g = g, f = g + Mathf.Sqrt((cx - tx) * (cx - tx) + (cy - ty) * (cy - ty)), parent = n });
                }
            }
            return Vector2.zero;
        }

        // ---------- «после»: один поиск в ширину на всю стаю ----------
        void BuildFlow(int target)
        {
            var sw = System.Diagnostics.Stopwatch.GetTimestamp();
            System.Array.Clear(seen, 0, seen.Length); int head = 0, tail = 0; queue[tail++] = target; seen[target] = true; flow[target] = Vector2.zero;
            while (head < tail)
            {
                int c = queue[head++], x = c % Res, y = c / Res;
                for (int k = 0; k < 8; k++)
                {
                    int cx = x + NX[k], cy = y + NY[k]; if (cx < 0 || cy < 0 || cx >= Res || cy >= Res) continue; int n = cx + cy * Res;
                    if (seen[n]) continue; seen[n] = true; flow[n] = new Vector2(-NX[k], -NY[k]).normalized;
                    if (!blocked[n]) queue[tail++] = n;
                }
            }
            FlowMs = (float)((System.Diagnostics.Stopwatch.GetTimestamp() - sw) * 1000.0 / System.Diagnostics.Stopwatch.Frequency); Recalcs++;
        }

        public string StateSummary()
        {
            int a = 0, h = 0; foreach (var s in List) { if (s.state == SharkState.Attack) a++; else if (s.state == SharkState.Hunt) h++; }
            return Loc.S($"охотятся {h}, атакуют {a}", $"hunting {h}, attacking {a}");
        }
    }
}
