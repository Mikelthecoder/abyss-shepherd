using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Labs.Common
{
    /// <summary>Время запуска приложения и загрузки сцены, пиковая память процесса.</summary>
    public class Boot : MonoBehaviour
    {
        static Boot I; static DateTime proc; static double sceneAt, stepAt; static bool ready;
        /// <summary>От запуска процесса до первого показанного кадра и до готовности игры; время загрузки сцены; самый долгий кадр загрузки (мс).</summary>
        public static double FirstFrameMs, ReadyMs, SceneMs, LongestMs;
        public static readonly List<(string name, double ms)> Steps = new List<(string, double)>();
        static double Now => (DateTime.UtcNow - proc).TotalMilliseconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Launch()
        {
            using (var p = System.Diagnostics.Process.GetCurrentProcess()) proc = p.StartTime.ToUniversalTime();
            I = new GameObject("Boot").AddComponent<Boot>(); DontDestroyOnLoad(I.gameObject); Begin();
        }

        /// <summary>Начало загрузки сцены (первой или повторной).</summary>
        public static void Begin() { sceneAt = stepAt = Now; ready = false; LongestMs = 0; Steps.Clear(); I.StartCoroutine(I.Watch()); }
        /// <summary>Конец очередного шага загрузки.</summary>
        public static void Step(string name) { double t = Now; Steps.Add((name, t - stepAt)); stepAt = t; }
        public static event Action Done;
        /// <summary>Мир собран: загрузка закончится вместе с этим кадром.</summary>
        public static void Ready() => ready = true;

        IEnumerator Watch()
        {
            double last = Now; bool first = FirstFrameMs <= 0; var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof; double t = Now; LongestMs = Math.Max(LongestMs, t - last); last = t;
                if (first) { first = false; FirstFrameMs = t; }
                if (ready) { SceneMs = t - sceneAt; if (ReadyMs <= 0) ReadyMs = t; Done?.Invoke(); yield break; }
            }
        }

        static float buildMB;
        /// <summary>Размер сборки на диске без папки Results, МБ.</summary>
        public static float BuildMB()
        {
            if (buildMB > 0) return buildMB; long s = 0; var root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
            foreach (var f in new System.IO.DirectoryInfo(root).GetFiles("*", System.IO.SearchOption.AllDirectories)) if (!f.FullName.StartsWith(System.IO.Path.Combine(root, "Results")) && !f.FullName.Contains("DoNotShip")) s += f.Length;
            return buildMB = s / 1048576f;
        }

        // ---------- пиковая память процесса (Win32) ----------
        [StructLayout(LayoutKind.Sequential)]
        struct Counters { public uint cb, faults; public UIntPtr peakWs, ws, qpp, qp, qpnp, qn, pagefile, peakPagefile; }
        [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr h, out Counters c, uint size);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        /// <summary>Память, выделенная процессу сейчас, МБ (вместе с видеопамятью, зарезервированной драйвером).</summary>
        public static float PrivateMB() => Application.platform == RuntimePlatform.WindowsPlayer && GetProcessMemoryInfo(GetCurrentProcess(), out var c, (uint)Marshal.SizeOf<Counters>()) ? (ulong)c.pagefile / 1048576f : PerfStats.I.TotalUsedMB;
        /// <summary>Пик рабочего набора и пик выделенной памяти, МБ.</summary>
        public static (float ws, float priv) Peak()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || !GetProcessMemoryInfo(GetCurrentProcess(), out var c, (uint)Marshal.SizeOf<Counters>())) return (0, 0);
            return ((ulong)c.peakWs / 1048576f, (ulong)c.peakPagefile / 1048576f);
        }
    }
}
