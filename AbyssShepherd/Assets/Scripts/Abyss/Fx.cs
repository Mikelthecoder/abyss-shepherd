using System.Collections.Generic;
using System.Linq;
using System.Text;
using Labs.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss
{
    /// <summary>Пузыри: метод 11 (пул объектов).</summary>
    public class Bubbles : MonoBehaviour
    {
        struct B { public Transform t; public GameObject g; public Vector3 v; public float life; }
        readonly List<B> live = new List<B>(4096); readonly Stack<Transform> free = new Stack<Transform>(2048);
        GameObject prefab; Material shared; float acc; System.Random rnd = new System.Random(1);
        public int Active => live.Count; public int Free => free.Count; public int Created, Reused; public float LastSpawnMs;

        public void Init()
        {
            prefab = new GameObject("Bubble", typeof(MeshFilter), typeof(MeshRenderer)); prefab.SetActive(false); prefab.transform.SetParent(transform);
            prefab.GetComponent<MeshFilter>().sharedMesh = MeshGen.Icosphere(1); var m = Reef.Lit(new Color(0.6f, 0.95f, 1f), 0.5f, 0.9f); m.SetFloat("_Rim", 1.5f); m.enableInstancing = true; prefab.GetComponent<MeshRenderer>().sharedMaterial = shared = m;
            prefab.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform Create() { Created++; var g = Instantiate(prefab, transform); return g.transform; }
        public void Apply()
        {
            foreach (var b in live) Kill(b.g); live.Clear();
            while (free.Count > 0) Destroy(free.Pop().gameObject);
            if (M.Pool.On) for (int i = 0; i < M.Pool.Ps[0].I; i++) free.Push(Create());
        }
        void Kill(GameObject g) { var m = g.GetComponent<MeshRenderer>().sharedMaterial; if (m != shared) Destroy(m); Destroy(g); }

        public void Spawn(Vector3 p, Vector3 v, float size, float life)
        {
            Transform t;
            if (M.Pool.On)
            {
                if (free.Count > 0) { t = free.Pop(); Reused++; } else t = Create();
            }
            else { t = Create(); t.GetComponent<MeshRenderer>().material.SetColor("_Color", new Color(0.6f, 0.95f, 1f)); }      // .material создаёт копию
            t.localPosition = p; t.localScale = Vector3.one * size; t.gameObject.SetActive(true);
            live.Add(new B { t = t, g = t.gameObject, v = v, life = life });
        }

        public void Burst(Vector3 p, int n) { for (int i = 0; i < n; i++) Spawn(p, new Vector3(R(), R() + 1, R()) * 3, 0.15f + 0.15f * (float)rnd.NextDouble(), 1.2f); }
        float R() => (float)(rnd.NextDouble() * 2 - 1);

        public void Tick(Vector3 src, List<SharkPack.Shark> sharks, float dt)
        {
            Cost.Begin(Sys.Effects);
            acc += Load.Bubbles.Val * dt; int n = Mathf.Min((int)acc, 200); acc -= (int)acc;
            for (int i = 0; i < n; i++)
            {
                var p = i % 3 == 0 && sharks.Count > 0 ? sharks[rnd.Next(sharks.Count)].tr.position : src;
                Spawn(p + new Vector3(R(), R() * 0.4f, R()) * 1.6f, new Vector3(R(), 2.2f + R(), R()), 0.1f + 0.22f * (float)rnd.NextDouble(), 2.4f);
            }
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var b = live[i]; b.life -= dt;
                if (b.life <= 0)
                {
                    if (M.Pool.On) { b.g.SetActive(false); free.Push(b.t); } else Kill(b.g);
                    live[i] = live[live.Count - 1]; live.RemoveAt(live.Count - 1); continue;
                }
                b.t.localPosition += b.v * dt; live[i] = b;
            }
            Cost.End(Sys.Effects);
        }
    }

    /// <summary>Радар и строка состояния: метод 12 (интерфейс без мусора).</summary>
    public class Radar : MonoBehaviour
    {
        const int S = 128; RawImage img; Text info; Texture2D tex; readonly Color32[] px = new Color32[S * S]; float next; readonly StringBuilder sb = new StringBuilder(256);
        public static Radar Create(Transform parent)
        {
            var p = UI.Panel(parent, Theme.Panel, 14, "Radar"); p.raycastTarget = false; p.RT().At(new Vector2(1, 0), new Vector2(-16, 16), new Vector2(272, 316), new Vector2(1, 0));
            var r = p.gameObject.AddComponent<Radar>();
            r.img = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); r.img.transform.SetParent(p.transform, false); r.img.raycastTarget = false; r.img.RT().At(new Vector2(0.5f, 1), new Vector2(0, -12), new Vector2(248, 232), new Vector2(0.5f, 1));
            r.info = UI.Label(p.transform, "", 13, Theme.Text); r.info.RT().Stretch(Vector2.zero, new Vector2(1, 0), new Vector2(14, 8), new Vector2(-10, 68)); Destroy(r.info.GetComponent<LocText>());
            return r;
        }

        static void Dot(Color32[] a, float x, float z, Color32 c, int r)
        {
            int cx = (int)((x / Kernel.World * 0.5f + 0.5f) * (S - 1)), cy = (int)((z / Kernel.World * 0.5f + 0.5f) * (S - 1));
            for (int y = -r; y <= r; y++) for (int q = -r; q <= r; q++) { int X = cx + q, Y = cy + y; if (X >= 0 && Y >= 0 && X < S && Y < S) a[Y * S + X] = c; }
        }

        void Paint(Color32[] a, AbyssGame g)
        {
            var bg = new Color32(6, 24, 34, 255); for (int i = 0; i < a.Length; i++) a[i] = bg;
            foreach (var r in g.Reef.Rocks) Dot(a, r.x, r.z, new Color32(40, 62, 72, 255), Mathf.RoundToInt(r.r * 0.7f));
            for (int i = 0; i < AbyssGame.SpringPos.Length; i++) Dot(a, AbyssGame.SpringPos[i].x, AbyssGame.SpringPos[i].y, i == g.SpringIndex ? new Color32(120, 255, 170, 255) : new Color32(40, 100, 80, 255), 3);
        }

        public void Tick(AbyssGame g)
        {
            Cost.Begin(Sys.Hud);
            if (!M.NoAlloc.On)
            {
                // «до»: новая текстура, копии массивов, LINQ, Find и склейка строк каждый кадр
                var manta = GameObject.Find("Manta"); var mp = manta.transform.position;
                if (tex) Destroy(tex); tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                var a = new Color32[S * S]; Paint(a, g);
                var all = g.Shoal.CopyPositions(); foreach (var p in all) Dot(a, p.x, p.z, new Color32(255, 190, 90, 255), 0);
                foreach (var s in g.Sharks.List) Dot(a, s.tr.position.x, s.tr.position.z, new Color32(255, 70, 90, 255), 1);
                Dot(a, mp.x, mp.z, Color.white, 1); tex.SetPixels32(a); tex.Apply(); img.texture = tex;
                var near = all.Select(p => (p - mp).magnitude).OrderBy(d => d).ToList(); int close = near.Count(d => d < 22);
                string t = Loc.S("Рядом с пастырем: ", "Near the shepherd: ") + "<b>" + close + "</b> / " + all.Length + "\n"; t += Loc.S("Акулы: ", "Sharks: ") + g.Sharks.StateSummary() + "\n"; t += Loc.S("Съедено: ", "Eaten: ") + g.Shoal.Eaten; info.text = t;
            }
            else if (Time.unscaledTime >= next)
            {
                next = Time.unscaledTime + 1f / Mathf.Max(1, M.NoAlloc[0]);
                if (!tex) tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                Paint(px, g); int n = g.Shoal.Count, st = Mathf.Max(1, n / 3000); var c = new Color32(255, 190, 90, 255);
                for (int i = 0; i < n; i += st) { var p = g.Shoal.At(i); Dot(px, p.x, p.z, c, 0); }
                var red = new Color32(255, 70, 90, 255); for (int i = 0; i < g.Sharks.List.Count; i++) { var p = g.Sharks.List[i].tr.position; Dot(px, p.x, p.z, red, 1); }
                var m = g.MantaPos; Dot(px, m.x, m.z, new Color32(255, 255, 255, 255), 1); tex.SetPixels32(px); tex.Apply(false); if (img.texture != tex) img.texture = tex;
                if ((slow++ & 3) == 0)
                {
                    sb.Clear(); sb.Append(Loc.S("Рядом с пастырем: ", "Near the shepherd: ")).Append("<b>").Append(g.Shoal.Following).Append("</b> / ").Append(n).Append('\n').Append(Loc.S("Акулы: ", "Sharks: ")).Append(g.Sharks.StateSummary()).Append('\n').Append(Loc.S("Съедено: ", "Eaten: ")).Append(g.Shoal.Eaten);
                    info.text = sb.ToString();
                }
            }
            Cost.End(Sys.Hud);
        }
        int slow;
    }
}
