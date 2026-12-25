using System;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace Labs.Common
{
    /// <summary>Результат замера за интервал.</summary>
    [Serializable]
    public struct PerfSample
    {
        public string name;
        public int frames;
        public float avgFps, avgMs, worstMs, p95Ms, cpuMs, gpuMs;
        public float gcKBPerFrame, gcReservedMB, totalUsedMB, textureMB, meshMB;
        public int gcCollections;
        public float batches, drawCalls, setPass, tris, verts, shadowCasters, cpuWorkMs, cpuRenderMs, usedPeakMB, peakWsMB, peakPrivMB;

        public static string CsvHeader => "config;frames;fps;ms;p95_ms;worst_ms;cpu_main_ms;gpu_ms;gc_kb_frame;gc_collections;gc_reserved_mb;total_used_mb;texture_mb;mesh_mb;batches;drawcalls;setpass;tris;verts;cpu_work_ms;cpu_render_ms;used_peak_mb;peak_ws_mb;peak_private_mb";
        public string Csv => string.Join(";", name, frames, F(avgFps), F(avgMs), F(p95Ms), F(worstMs), F(cpuMs), F(gpuMs), F(gcKBPerFrame), gcCollections, F(gcReservedMB), F(totalUsedMB), F(textureMB), F(meshMB), F(batches), F(drawCalls), F(setPass), F(tris), F(verts), F(cpuWorkMs), F(cpuRenderMs), F(usedPeakMB), F(peakWsMB), F(peakPrivMB));
        static string F(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Сбор метрик через ProfilerRecorder (те же счётчики, что показывает Unity Profiler).
    /// Работает в Development Build и в редакторе.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class PerfStats : MonoBehaviour
    {
        public static PerfStats I;

        ProfilerRecorder mainThread, gcAlloc, gcReserved, totalUsed, texMem, meshMem, batches, drawCalls, setPass, tris, verts, shadowCasters;
        readonly FrameTiming[] timings = new FrameTiming[1];

        public float Fps, FrameMs, SmoothMs, CpuMs, GpuMs, CpuWorkMs, CpuRenderMs, UsedPeakMB; long gcLast;
        public long GcAllocFrame;
        public float GcReservedMB, TotalUsedMB, TextureMB, MeshMB;
        public long Batches, DrawCalls, SetPass, Tris, Verts, ShadowCasters;
        public int GcCollections => GC.CollectionCount(0);
        public readonly float[] History = new float[240];
        public int HistoryHead;

        // накопление
        bool sampling; PerfSample acc; List<float> sampleMs = new List<float>(4096); int gcStart;

        public static PerfStats Ensure()
        {
            if (I) return I;
            var go = new GameObject("PerfStats");
            DontDestroyOnLoad(go);
            return I = go.AddComponent<PerfStats>();
        }

        void OnEnable()
        {
            I = this;
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            gcReserved = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory");
            totalUsed = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            texMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
            meshMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Mesh Memory");
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            verts = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Vertices Count");
            shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
        }

        void OnDisable()
        {
            mainThread.Dispose(); gcAlloc.Dispose(); gcReserved.Dispose(); totalUsed.Dispose(); texMem.Dispose(); meshMem.Dispose();
            batches.Dispose(); drawCalls.Dispose(); setPass.Dispose(); tris.Dispose(); verts.Dispose(); shadowCasters.Dispose();
        }

        static long Last(ProfilerRecorder r) => r.Valid ? r.LastValue : 0;

        void Update()
        {
            FrameMs = Time.unscaledDeltaTime * 1000f;
            SmoothMs = Mathf.Lerp(SmoothMs <= 0 ? FrameMs : SmoothMs, FrameMs, 0.08f);
            Fps = 1000f / Mathf.Max(0.01f, SmoothMs);
            CpuMs = mainThread.Valid ? Last(mainThread) * 1e-6f : FrameMs;
            // в релизной сборке счётчика «GC Allocated In Frame» нет: берётся прирост управляемой кучи
            long heap = GC.GetTotalMemory(false); GcAllocFrame = gcAlloc.Valid && Debug.isDebugBuild ? Last(gcAlloc) : heap >= gcLast ? heap - gcLast : GcAllocFrame; gcLast = heap;
            GcReservedMB = Last(gcReserved) / 1048576f;
            TotalUsedMB = Last(totalUsed) / 1048576f;
            UsedPeakMB = Mathf.Max(UsedPeakMB, TotalUsedMB);
            TextureMB = Last(texMem) / 1048576f;
            MeshMB = Last(meshMem) / 1048576f;
            Batches = Last(batches); DrawCalls = Last(drawCalls); SetPass = Last(setPass);
            Tris = Last(tris); Verts = Last(verts); ShadowCasters = Last(shadowCasters);

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0 && timings[0].gpuFrameTime > 0 && timings[0].gpuFrameTime < 1000) { GpuMs = (float)timings[0].gpuFrameTime; CpuWorkMs = (float)(timings[0].cpuMainThreadFrameTime - timings[0].cpuMainThreadPresentWaitTime); CpuRenderMs = (float)timings[0].cpuRenderThreadFrameTime; }

            History[HistoryHead] = FrameMs;
            HistoryHead = (HistoryHead + 1) % History.Length;

            if (sampling && Time.frameCount > 2)
            {
                acc.frames++;
                sampleMs.Add(FrameMs);
                acc.avgMs += FrameMs; acc.cpuMs += CpuMs; acc.gpuMs += GpuMs; acc.cpuWorkMs += CpuWorkMs; acc.cpuRenderMs += CpuRenderMs;
                acc.worstMs = Mathf.Max(acc.worstMs, FrameMs);
                acc.gcKBPerFrame += GcAllocFrame / 1024f;
                acc.batches += Batches; acc.drawCalls += DrawCalls; acc.setPass += SetPass; acc.tris += Tris; acc.verts += Verts; acc.shadowCasters += ShadowCasters;
                acc.gcReservedMB = GcReservedMB; acc.totalUsedMB = TotalUsedMB; acc.textureMB = TextureMB; acc.meshMB = MeshMB;
            }
        }

        public void BeginSample(string name)
        {
            acc = new PerfSample { name = name };
            sampleMs.Clear();
            gcStart = GcCollections;
            sampling = true;
        }

        public PerfSample EndSample()
        {
            sampling = false;
            var s = acc;
            int n = Mathf.Max(1, s.frames);
            s.avgMs /= n; s.cpuMs /= n; s.gpuMs /= n; s.cpuWorkMs /= n; s.cpuRenderMs /= n; s.usedPeakMB = UsedPeakMB; (s.peakWsMB, s.peakPrivMB) = Boot.Peak(); s.gcKBPerFrame /= n;
            s.batches /= n; s.drawCalls /= n; s.setPass /= n; s.tris /= n; s.verts /= n; s.shadowCasters /= n;
            s.avgFps = 1000f / Mathf.Max(0.001f, s.avgMs);
            s.gcCollections = GcCollections - gcStart;
            if (sampleMs.Count > 0) { sampleMs.Sort(); s.p95Ms = sampleMs[Mathf.Min(sampleMs.Count - 1, (int)(sampleMs.Count * 0.95f))]; }
            return s;
        }

        public static string Fmt(long v)
        {
            if (v >= 1_000_000) return (v / 1_000_000f).ToString("0.0") + "M";
            if (v >= 10_000) return (v / 1000f).ToString("0.0") + "k";
            return v.ToString();
        }
    }

    /// <summary>Панель производительности с графиком времени кадра.</summary>
    public class PerfHud : MonoBehaviour
    {
        public enum Row { Fps, Cpu, Gpu, GcAlloc, GcReserved, TotalMem, TextureMem, Batches, DrawCalls, SetPass, Tris, GcCount }
        Text text;
        RawImage graph;
        Texture2D tex;
        Color32[] px;
        Row[] rows;
        readonly StringBuilder sb = new StringBuilder(512);
        float nextText;
        Color accent;
        const int GW = 240, GH = 70;
        public float spikeMs = 33.3f;
        public Func<string> extra;

        public static PerfHud Create(Transform parent, Color accent, Vector2 anchor, Vector2 pos, params Row[] rows)
        {
            PerfStats.Ensure();
            var panel = UI.Panel(parent, Theme.Panel, 14, "PerfHud");
            panel.raycastTarget = false;
            panel.RT().At(anchor, pos, new Vector2(272, 10), anchor);
            UI.VStack(panel, 14, 6);
            UI.FitHeight(panel);
            var hud = panel.gameObject.AddComponent<PerfHud>();
            hud.rows = rows; hud.accent = accent;
            UI.Header(panel.transform, "Профилирование", accent, 13);
            hud.tex = new Texture2D(GW, GH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            hud.px = new Color32[GW * GH];
            var gbg = UI.Panel(panel.transform, Theme.Bg, 8, "GraphBg"); gbg.Size(GH + 8);
            hud.graph = new GameObject("Graph", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            hud.graph.transform.SetParent(gbg.transform, false);
            hud.graph.RT().Fill(4, 4, 4, 4);
            hud.graph.texture = hud.tex; hud.graph.raycastTarget = false;
            hud.text = UI.Label(panel.transform, "", 14, Theme.Text);
            hud.text.font = UI.Mono;
            hud.text.lineSpacing = 1.1f;
            return hud;
        }

        void Update()
        {
            var s = PerfStats.I;
            if (!s) return;
            DrawGraph(s);
            if (Time.unscaledTime < nextText) return;
            nextText = Time.unscaledTime + 0.25f;
            sb.Clear();
            string dim = Theme.Hex(Theme.TextDim);
            foreach (var r in rows)
            {
                switch (r)
                {
                    case Row.Fps:
                        var c = s.Fps >= 55 ? Theme.Good : s.Fps >= 30 ? Theme.Warn : Theme.Bad;
                        sb.Append("<color=#").Append(dim).Append(">FPS        </color><b><color=#").Append(Theme.Hex(c)).Append('>').Append(s.Fps.ToString("0")).Append("</color></b>  <color=#").Append(dim).Append('>').Append(s.SmoothMs.ToString("0.0")).Append(" мс</color>\n"); break;
                    case Row.Cpu: Line("CPU       ", s.CpuWorkMs.ToString("0.00") + " мс"); break;
                    case Row.Gpu: Line("GPU       ", s.GpuMs > 0 ? s.GpuMs.ToString("0.00") + " мс" : "н/д"); break;
                    case Row.GcAlloc:
                        string col = s.GcAllocFrame > 1024 ? Theme.Hex(Theme.Bad) : Theme.Hex(Theme.Good);
                        sb.Append("<color=#").Append(dim).Append(">GC/кадр   </color><color=#").Append(col).Append('>').Append((s.GcAllocFrame / 1024f).ToString("0.0")).Append(" КБ</color>\n"); break;
                    case Row.GcReserved: Line("GC heap   ", s.GcReservedMB.ToString("0.0") + " МБ"); break;
                    case Row.TotalMem: Line("Память    ", s.TotalUsedMB.ToString("0") + " МБ"); break;
                    case Row.TextureMem: Line("Текстуры  ", s.TextureMB.ToString("0.0") + " МБ"); break;
                    case Row.Batches: Line("Batches   ", PerfStats.Fmt(s.Batches)); break;
                    case Row.DrawCalls: Line("DrawCalls ", PerfStats.Fmt(s.DrawCalls)); break;
                    case Row.SetPass: Line("SetPass   ", PerfStats.Fmt(s.SetPass)); break;
                    case Row.Tris: Line("Треугольн.", PerfStats.Fmt(s.Tris)); break;
                    case Row.GcCount: Line("GC сборок ", s.GcCollections.ToString()); break;
                }
            }
            if (extra != null) sb.Append(extra());
            if (sb.Length > 0 && sb[sb.Length - 1] == '\n') sb.Length--;
            text.text = sb.ToString();

            void Line(string k, string v) => sb.Append("<color=#").Append(dim).Append('>').Append(k).Append("</color>").Append(v).Append('\n');
        }

        void DrawGraph(PerfStats s)
        {
            var bg = new Color32(0, 0, 0, 0);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            float max = 50f;
            int n = s.History.Length;
            // линии 16.6 и 33.3 мс
            int y60 = (int)(16.6f / max * (GH - 1)), y30 = (int)(33.3f / max * (GH - 1));
            for (int x = 0; x < GW; x += 2) { px[y60 * GW + x] = new Color32(80, 200, 120, 90); px[y30 * GW + x] = new Color32(255, 190, 60, 90); }
            Color32 ca = accent;
            for (int x = 0; x < GW; x++)
            {
                int idx = (s.HistoryHead - GW + x + n * 4) % n;
                float ms = s.History[idx];
                int h = Mathf.Clamp((int)(ms / max * (GH - 1)), 0, GH - 1);
                Color32 c = ms > spikeMs ? new Color32(255, 80, 90, 255) : ca;
                for (int y = 0; y <= h; y++)
                {
                    var cc = c; cc.a = (byte)(y == h ? 255 : 70);
                    px[y * GW + x] = cc;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false);
        }
    }
}
