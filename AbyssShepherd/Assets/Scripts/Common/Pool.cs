using System;
using System.Collections.Generic;
using UnityEngine;

namespace Labs.Common
{
    /// <summary>
    /// Универсальный пул объектов. Объекты не уничтожаются, а деактивируются и переиспользуются,
    /// что убирает затраты на Instantiate/Destroy и аллокации (а значит и паузы сборщика мусора).
    /// </summary>
    public class Pool<T> where T : Component
    {
        readonly Func<T> factory;
        readonly Stack<T> free;
        readonly Action<T> onGet, onRelease;
        public int Created { get; private set; }
        public int Active { get; private set; }
        public int Peak { get; private set; }
        public int Reused { get; private set; }
        public int MaxSize = int.MaxValue;     // жёсткий предел (защита от бесконтрольного роста)
        public bool AutoExpand = true;         // автоматическое расширение пула
        public int FreeCount => free.Count;
        public string Name;

        public Pool(string name, Func<T> factory, int prewarm = 0, Action<T> onGet = null, Action<T> onRelease = null)
        {
            Name = name;
            this.factory = factory; this.onGet = onGet; this.onRelease = onRelease;
            free = new Stack<T>(Mathf.Max(16, prewarm));
            Prewarm(prewarm);
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var t = factory(); Created++;
                t.gameObject.SetActive(false);
                free.Push(t);
            }
        }

        public T Get()
        {
            T t;
            if (free.Count > 0) { t = free.Pop(); Reused++; }
            else
            {
                if (!AutoExpand || Created >= MaxSize) return null;
                t = factory(); Created++;
            }
            Active++;
            if (Active > Peak) Peak = Active;
            t.gameObject.SetActive(true);
            onGet?.Invoke(t);
            return t;
        }

        public void Release(T t)
        {
            if (t == null || !t.gameObject.activeSelf) return;
            onRelease?.Invoke(t);
            t.gameObject.SetActive(false);
            free.Push(t);
            Active--;
        }

        /// <summary>Сократить простаивающий запас (освобождение памяти после пиковой нагрузки).</summary>
        public int Trim(int keep)
        {
            int removed = 0;
            while (free.Count > keep)
            {
                var t = free.Pop();
                if (t) UnityEngine.Object.Destroy(t.gameObject);
                Created--; removed++;
            }
            return removed;
        }

        public string Stats => $"{Name}: активно {Active}, свободно {FreeCount}, создано {Created}, пик {Peak}";
    }

    /// <summary>Простой генератор мешей (икосфера с уровнями детализации и т.п.).</summary>
    public static class MeshGen
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        public static Mesh Icosphere(int subdiv)
        {
            string key = "ico" + subdiv;
            if (cache.TryGetValue(key, out var m) && m) return m;
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new List<Vector3> {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized * 0.5f;
            var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            for (int s = 0; s < subdiv; s++)
            {
                var mid = new Dictionary<long, int>();
                var nf = new List<int>(f.Count * 4);
                int Mid(int a, int b)
                {
                    long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (mid.TryGetValue(k, out int idx)) return idx;
                    v.Add(((v[a] + v[b]) * 0.5f).normalized * 0.5f);
                    return mid[k] = v.Count - 1;
                }
                for (int i = 0; i < f.Count; i += 3)
                {
                    int a = f[i], b = f[i + 1], c = f[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                f = nf;
            }
            m = new Mesh { name = key };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetTriangles(f, 0);
            var n = new List<Vector3>(v.Count);
            foreach (var p in v) n.Add(p.normalized);
            m.SetNormals(n);
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }
    }
}
