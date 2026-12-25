using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Abyss.EditorTools
{
    /// <summary>
    /// Выгрузка данных профилирования состояний «до» и «после»: снимки окон Unity Profiler, Profile Analyzer,
    /// Memory Profiler и Frame Debugger и таблицы CSV. Исходные файлы создаёт игра: AbyssShepherd.exe -bench capture.
    /// Unity.exe -projectPath … -executeMethod Abyss.EditorTools.ProfilerExport.Run -data «папка Data» -shots «папка Profiling»
    /// </summary>
    public static class ProfilerExport
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Queue<(Action act, double wait)> steps = new Queue<(Action, double)>(); static double next; static string data, shots; static EditorWindow win;
        static string Arg(string k) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, k); return i >= 0 ? a[i + 1] : ""; }
        static void Do(double wait, Action a) => steps.Enqueue((a, wait));
        static string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        public static void Run()
        {
            data = Arg("-data"); shots = Arg("-shots"); Directory.CreateDirectory(shots); string only = Arg("-only"); bool Want(string s) => only == "" || only.Contains(s);
            Do(6, () => { });
            foreach (var t in new[] { "before", "after" })
            {
                string tag = t, raw = Path.Combine(data, (tag == "before" ? "Before" : "After") + "_dev", $"profiler_{tag}.raw");
                if (!Want("profiler")) break;
                Do(3, () => { ProfilerDriver.LoadProfile(raw, false); Markers(tag); });
                Do(2, () => OpenProfiler("CPUProfilerModule")); Do(3, () => Hierarchy()); Do(3, () => OpenProfiler("CPUProfilerModule")); Do(1, () => Grab($"profiler_cpu_{tag}"));
                Do(3, () => OpenProfiler("RenderingProfilerModule")); Do(1, () => Grab($"profiler_rendering_{tag}"));
                Do(3, () => PullToAnalyzer(tag));
            }
            if (Want("profiler")) { Do(4, () => CompareAnalyzer()); Do(1, () => Grab("profile_analyzer_compare")); Do(1, () => win.Close()); }
            if (Want("memory"))
            {
                Do(5, () => OpenMemory(false, "before")); Do(1, () => Grab("memory_before")); Do(5, () => OpenMemory(false, "after")); Do(1, () => Grab("memory_after"));
                Do(8, () => OpenMemory(true, "")); Do(1, () => Grab("memory_compare")); Do(1, () => win.Close());
            }
            if (Want("frame")) Frames();
            Do(1, () => { Debug.Log("[ProfilerExport] done"); EditorApplication.Exit(0); });
            next = EditorApplication.timeSinceStartup + 1; EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (win) win.Repaint();
            if (EditorApplication.timeSinceStartup < next || steps.Count == 0) return; var s = steps.Dequeue();
            try { s.act(); } catch (Exception e) { Debug.LogError("[ProfilerExport] " + e); }
            next = EditorApplication.timeSinceStartup + s.wait;
        }

        static T Show<T>() where T : EditorWindow => (T)Show(typeof(T));
        static EditorWindow Show(Type t, float w = 1500, float h = 850) { win = EditorWindow.GetWindow(t, false); win.minSize = new Vector2(400, 300); win.position = new Rect(30, 60, w, h); win.Show(); win.Focus(); return win; }
        static Type T(string n) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(n)).First(x => x != null);

        /// <summary>Снимок самого окна редактора, даже если его закрывают другие программы.</summary>
        static void Grab(string name)
        {
            var view = typeof(EditorWindow).GetField("m_Parent", All).GetValue(win); var vt = T("UnityEditor.GUIView"); vt.GetMethod("RepaintImmediately", All, null, Type.EmptyTypes, null).Invoke(view, null);
            float k = EditorGUIUtility.pixelsPerPoint; int w = (int)(win.position.width * k), h = (int)(win.position.height * k); var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create();
            vt.GetMethod("GrabPixels", All).Invoke(view, new object[] { rt, new Rect(0, 0, w, h) });
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = null; var px = tex.GetPixels32(); var fl = new Color32[px.Length];
            for (int y = 0; y < h; y++) Array.Copy(px, y * w, fl, (h - 1 - y) * w, w); tex.SetPixels32(fl); tex.Apply(); File.WriteAllBytes(Path.Combine(shots, name + ".png"), tex.EncodeToPNG()); Debug.Log("[ProfilerExport] shot " + name);
        }

        // ---------- Unity Profiler ----------
        static int Middle() => (ProfilerDriver.firstFrameIndex + ProfilerDriver.lastFrameIndex) / 2;
        static void OpenProfiler(string module) { var w = Show<ProfilerWindow>(); typeof(ProfilerWindow).GetProperty("selectedModule", All).SetValue(w, Module(module)); w.selectedFrameIndex = Middle(); }
        /// <summary>Модуль окна по имени типа: CPUProfilerModule, RenderingProfilerModule, MemoryProfilerModule.</summary>
        static object Module(string type)
        {
            foreach (var f in typeof(ProfilerWindow).GetFields(All)) if (f.GetValue(f.IsStatic ? null : win) is System.Collections.IEnumerable e && !(e is string)) foreach (var m in e) if (m != null && m.GetType().Name == type) return m;
            throw new Exception("module " + type);
        }
        static void Hierarchy()
        {
            object mod = Module("CPUProfilerModule");
            var p = T("UnityEditorInternal.Profiling.CPUOrGPUProfilerModule").GetProperty("ViewType", All); p.SetValue(mod, Enum.Parse(p.PropertyType, "Hierarchy"));
        }

        /// <summary>Средние по кадрам время и выделение памяти каждого участка главного потока.</summary>
        static void Markers(string tag)
        {
            var sum = new Dictionary<string, double[]>(); int n = 0; var kids = new List<int>(); var frames = new List<string> { "frame;cpu_ms;gc_kb" };
            for (int f = ProfilerDriver.firstFrameIndex + 1; f <= ProfilerDriver.lastFrameIndex; f++)
                using (var v = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false))
                {
                    if (v == null || !v.valid) continue; n++; double gc = 0; var st = new Stack<int>(); st.Push(v.GetRootItemID());
                    while (st.Count > 0)
                    {
                        int id = st.Pop(); v.GetItemChildren(id, kids); foreach (int c in kids) st.Push(c); if (id == v.GetRootItemID()) { gc = v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory); continue; }
                        string name = v.GetItemName(id); if (!sum.TryGetValue(name, out var a)) sum[name] = a = new double[4];
                        a[0] += v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime); a[1] += v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime); a[2] += v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls); a[3] += v.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory) / 1024;
                    }
                    frames.Add($"{f};{F(v.frameTimeMs)};{F(gc / 1024)}");
                }
            File.WriteAllLines(Path.Combine(shots, $"markers_{tag}.csv"), new[] { "marker;self_ms;total_ms;calls;gc_kb" }.Concat(sum.OrderByDescending(k => k.Value[0]).Take(60).Select(k => k.Key + ";" + string.Join(";", k.Value.Select(x => F(x / Math.Max(1, n)))))));
            File.WriteAllLines(Path.Combine(shots, $"frames_{tag}.csv"), frames); Debug.Log($"[ProfilerExport] {tag}: frames {n}");
        }

        // ---------- Profile Analyzer ----------
        static readonly Type PA = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UnityEditor.Performance.ProfileAnalyzer.ProfileAnalyzerWindow")).First(x => x != null);
        static object G(string f) => PA.GetField(f, All).GetValue(win);
        static void PullToAnalyzer(string tag)
        {
            Show(PA); bool left = tag == "before"; var view = G(left ? "m_ProfileLeftView" : "m_ProfileRightView");
            PA.GetMethod("PullFromProfiler", All).Invoke(win, new[] { ProfilerDriver.firstFrameIndex + 2, ProfilerDriver.lastFrameIndex + 1, view, G(left ? "m_LeftFrameTimeGraph" : "m_RightFrameTimeGraph") });
            view.GetType().GetField("path", All).SetValue(view, tag);
        }
        static void CompareAnalyzer()
        {
            Show(PA); var tf = PA.GetField("m_NextActiveTab", All); tf.SetValue(win, Enum.Parse(tf.FieldType, "Compare")); PA.GetField("m_FullCompareRequired", All).SetValue(win, true); PA.GetMethod("Compare", All, null, Type.EmptyTypes, null).Invoke(win, null);
        }

        // ---------- Memory Profiler ----------
        static void OpenMemory(bool compare, string tag)
        {
            var t = T("Unity.MemoryProfiler.Editor.MemoryProfilerWindow"); Show(t); var s = t.GetProperty("SnapshotDataService", All).GetValue(win); string Snap(string x) => Path.Combine(data, (x == "before" ? "Before" : "After") + "_dev", $"memory_{x}.snap");
            s.GetType().GetMethod("UnloadAll", All).Invoke(s, null); s.GetType().GetProperty("CompareMode", All).SetValue(s, compare); var load = s.GetType().GetMethod("Load", All);
            foreach (var x in compare ? new[] { "before", "after" } : new[] { tag }) load.Invoke(s, new object[] { Snap(x) });
        }

        // ---------- Frame Debugger: режим Play, один и тот же кадр сцены ----------
        static readonly Type FU = T("UnityEditorInternal.FrameDebuggerInternal.FrameDebuggerUtility");
        static int Count => (int)FU.GetProperty("count", All).GetValue(null);
        static void Frames()
        {
            bool old = EditorSettings.enterPlayModeOptionsEnabled; var oldO = EditorSettings.enterPlayModeOptions;
            Do(1, () => { EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload; UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Abyss.unity"); });
            Do(14, () => EditorApplication.EnterPlaymode());
            foreach (var t in new[] { "before", "after" })
            {
                string tag = t; var fw = T("UnityEditor.FrameDebuggerWindow");
                Do(4, () => { Labs.Common.LabShell.I.CloseTopModal(); AbyssGame.I.SetAll(tag == "after", false); AbyssGame.I.Restart(true); });
                Do(6, () => { Show(fw, 1300, 800); fw.GetMethod("EnableFrameDebugger", All).Invoke(win, null); });
                Do(1, () => EventTable(tag));
                Do(4, () => { int c = Count, at = PickEvent(c); fw.GetMethod("ChangeFrameEventLimit", All, null, new[] { typeof(int) }, null).Invoke(win, new object[] { at }); });
                Do(1, () => Grab("frame_debugger_" + tag)); Do(3, () => fw.GetMethod("DisableFrameDebugger", All).Invoke(win, null)); Do(1, () => win.Close());
            }
            Do(4, () => EditorApplication.ExitPlaymode()); Do(1, () => { EditorSettings.enterPlayModeOptions = oldO; EditorSettings.enterPlayModeOptionsEnabled = old; });
        }
        static string Name(int i) => (string)FU.GetMethod("GetFrameEventInfoName", All).Invoke(null, new object[] { i }) ?? "";
        static int PickEvent(int c) { for (int i = c / 4; i < c; i++) if (Name(i).Contains("Fish") || Name(i).Contains("Instanced")) return i + 1; return Mathf.Max(1, c / 2); }
        static void EventTable(string tag)
        {
            var ev = (Array)FU.GetMethod("GetFrameEvents", All).Invoke(null, null); var tf = ev.GetType().GetElementType().GetField("m_Type", All) ?? ev.GetType().GetElementType().GetField("type", All); var g = new Dictionary<string, int>();
            for (int i = 0; i < ev.Length; i++) { string name = Name(i), top = string.Join("/", name.Split('/').Take(4)); string k = tf.GetValue(ev.GetValue(i)) + ";" + top; g[k] = g.TryGetValue(k, out int q) ? q + 1 : 1; }
            File.WriteAllLines(Path.Combine(shots, $"frame_events_{tag}.csv"), new[] { "type;group;count", "TOTAL;;" + ev.Length }.Concat(g.OrderByDescending(k => k.Value).Take(80).Select(k => k.Key + ";" + k.Value))); Debug.Log($"[ProfilerExport] {tag}: events {ev.Length}");
        }
    }
}
