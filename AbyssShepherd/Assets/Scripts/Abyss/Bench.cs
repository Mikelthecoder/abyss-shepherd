using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Labs.Common;
using UnityEngine;

namespace Abyss
{
    /// <summary>Автоматические измерения. Каждая серия запускается отдельно: -bench stages|ablation|scale|sweep|shots</summary>
    public static class Bench
    {
        public static bool Running;
        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string Arg(string key, string def) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, key); return i >= 0 && i + 1 < a.Length ? a[i + 1] : def; }
        static readonly string CostHead = ";sim_ms;obstacles_ms;fishdraw_ms;kelp_ms;ai_ms;hud_ms;effects_ms";
        static string Line(PerfSample s, float[] c) => s.Csv + ";" + string.Join(";", c.Select(F));

        public static IEnumerator Run(AbyssGame g)
        {
            string part = Arg("-bench", "stages"), tag = Arg("-tag", ""); yield return new WaitForSecondsRealtime(1.5f);
            LabShell.Log($"bench {part} {SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} | {SystemInfo.graphicsDeviceType} | {Screen.width}x{Screen.height} | burst={Unity.Burst.BurstCompiler.IsEnabled} | tris {g.Shoal.Tris[0]}/{g.Shoal.Tris[1]}/{g.Shoal.Tris[2]}");
            switch (part)
            {
                case "startup": yield return Startup(g, tag); break;
                case "run": yield return Route(g, tag); break;
                case "capture": yield return Capture(g, tag); break;
                case "ablation": yield return Ablation(g, tag); break;
                case "scale": yield return Scale(g, tag); break;
                case "sweep": yield return Sweep(g, tag); break;
                case "shots": yield return Shots(g); break;
                case "uitest": yield return UiTest(g); Loader.Test(); yield break;      // 8. A/B-тест загрузки дважды перезапускает сцену и дописывает результат
                default: yield return Stages(g, false, tag); break;
            }
            yield return new WaitForSecondsRealtime(0.4f); Application.Quit();
        }

        /// <summary>Один запуск: время старта, загрузки сцены, размер памяти после загрузки. Серия набирается повторными запусками программы.</summary>
        static IEnumerator Startup(AbyssGame g, string tag)
        {
            yield return null; var pk = Boot.Peak(); string file = System.IO.Path.Combine(LabShell.OutDir, $"startup{tag}.csv");
            if (!System.IO.File.Exists(file)) System.IO.File.WriteAllText(file, "first_frame_ms;ready_ms;scene_ms;longest_ms;used_mb;used_peak_mb;peak_ws_mb;peak_private_mb;surface_tex_mb;steps\n");
            System.IO.File.AppendAllText(file, string.Join(";", F((float)Boot.FirstFrameMs), F((float)Boot.ReadyMs), F((float)Boot.SceneMs), F((float)Boot.LongestMs), F(PerfStats.I.TotalUsedMB), F(PerfStats.I.UsedPeakMB), F(pk.ws), F(pk.priv), F(Surfaces.TextureMB), string.Join(", ", Boot.Steps.Select(s => s.name + " " + s.ms.ToString("0")))) + "\n");
        }

        /// <summary>Порядок включения. Метод 14 сам меняет настройки, метод 17 действует только при загрузке: в покадровых сравнениях их нет.</summary>
        static readonly int[] Order = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 15, 16 };

        struct Res { public PerfSample s; public float[] c; }
        static IEnumerator Take(AbyssGame g, string name, float warm, float dur, Action<Res> done)
        {
            g.Restart(true); yield return new WaitForSecondsRealtime(warm); PerfStats.I.BeginSample(name); Cost.BeginSample(); yield return new WaitForSecondsRealtime(dur);
            done(new Res { s = PerfStats.I.EndSample(), c = Cost.EndSample() });
        }

        /// <summary>Контрольный замер сборки: конфигурация запуска, автопилот по одному и тому же маршруту, 2 с прогрева и 12 с измерения.</summary>
        static IEnumerator Route(AbyssGame g, string tag)
        {
            Running = g.Busy = true; g.Auto = true; Load.Fish.Val = 1500; Res r = default; yield return Take(g, g.ConfigName(), 2, 12, x => r = x);
            LabShell.WriteCsv($"run{tag}.csv", PerfSample.CsvHeader + CostHead, new[] { Line(r.s, r.c) });
        }

        /// <summary>Данные для Unity Profiler и Memory Profiler (только Development Build).</summary>
        static IEnumerator Capture(AbyssGame g, string tag)
        {
            Running = g.Busy = true; g.Auto = true; Load.Fish.Val = 1500; g.Restart(true); yield return new WaitForSecondsRealtime(3);
            UnityEngine.Profiling.Profiler.logFile = System.IO.Path.Combine(LabShell.OutDir, $"profiler{tag}.raw"); UnityEngine.Profiling.Profiler.enableBinaryLog = true; UnityEngine.Profiling.Profiler.enabled = true;
            for (int i = 0; i < 40; i++) yield return null;
            UnityEngine.Profiling.Profiler.enabled = false; UnityEngine.Profiling.Profiler.logFile = ""; yield return new WaitForSecondsRealtime(0.5f);
            var rows = Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Select(o => (type: o.GetType().Name, name: o.name, mb: UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o) / 1048576f)).ToList();
            System.IO.File.WriteAllLines(System.IO.Path.Combine(LabShell.OutDir, $"objects{tag}.csv"), new[] { "type;name;count;mb" }.Concat(rows.GroupBy(r => r.type).Select(k => (k.Key, "*", k.Count(), k.Sum(r => r.mb))).Concat(rows.GroupBy(r => (r.type, r.name)).Select(k => (k.Key.type, k.Key.name, k.Count(), k.Sum(r => r.mb)))).Where(r => r.Item4 > 0.2f).OrderByDescending(r => r.Item4).Select(r => $"{r.Item1};{r.Item2};{r.Item3};{F(r.Item4)}")));
            bool done = false; Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot(System.IO.Path.Combine(LabShell.OutDir, $"memory{tag}.snap"), (p, ok) => { done = true; LabShell.Log("snapshot " + ok + " " + p); });
            for (float t = 0; !done && t < 40; t += Time.unscaledDeltaTime) yield return null;
        }

        /// <summary>Методы включаются по одному с накоплением: видно, какой ценой получен каждый шаг.</summary>
        public static IEnumerator Stages(AbyssGame g, bool ui, string tag = "")
        {
            Running = g.Busy = true; var saved = M.Get(); float fish = Load.Fish.Val; bool auto = g.Auto; g.Auto = true; if (!ui) Load.Fish.Val = 1500; else Load.Fish.Val = Mathf.Min(fish, 1500);
            var list = new List<Res>(); if (ui) LabShell.I.Toast(Loc.S("Бенчмарк: 16 конфигураций, около 50 секунд", "Benchmark: 16 configurations, about 50 seconds"), Theme.Accent, 5);
            for (int k = 0; k <= Order.Length; k++)
            {
                var v = new bool[M.All.Count]; for (int i = 0; i < k; i++) v[Order[i] - 1] = true; g.SetConfig(v); string n = k == 0 ? "Исходное состояние" : "+ " + M.All[Order[k - 1] - 1].Name;
                yield return Take(g, n, 0.8f, 2.1f, list.Add); if (ui) LabShell.I.Toast(Loc.Tr(n) + $": {list[k].s.avgFps:0} FPS", Theme.TextDim, 2);
            }
            LabShell.WriteCsv($"stages{tag}.csv", PerfSample.CsvHeader + CostHead, list.Select(r => Line(r.s, r.c)));
            Load.Fish.Val = fish; g.Auto = auto; g.SetConfig(saved); g.Restart(); Running = g.Busy = false;
            if (!ui) yield break; LabShell.I.Complete(8);
            var body = LabShell.I.Modal(Loc.S("Результаты бенчмарка", "Benchmark results"), 1500, 900); var sr = UI.Scroll(body, out var c); sr.RT().Fill(); UI.VStack(c, 0, 12);
            UI.Table(c, new[] { Loc.S("Конфигурация", "Configuration"), "FPS", Loc.S("Кадр, мс", "Frame, ms"), "p95", "GPU", Loc.S("Мусор, КБ", "Garbage, KB"), "Batches", "SetPass", Loc.S("Треуг., тыс.", "Tris, k") }, list.Select(r => new[] { Loc.Tr(r.s.name), r.s.avgFps.ToString("0"), r.s.avgMs.ToString("0.0"), r.s.p95Ms.ToString("0.0"), r.s.gpuMs.ToString("0.0"), r.s.gcKBPerFrame.ToString("0.0"), r.s.batches.ToString("0"), r.s.setPass.ToString("0"), (r.s.tris / 1000).ToString("0") }).ToList(), new[] { 2.8f, 0.8f, 1, 0.8f, 0.8f, 1, 1, 1, 1 });
            UI.BarChart(c, Loc.S("Время кадра, мс (меньше: лучше)", "Frame time, ms (lower is better)"), list.Select((r, i) => (Loc.Tr(r.s.name), r.s.avgMs, Color.Lerp(Theme.Bad, Theme.Good, i / (float)Order.Length))).ToList(), v => v.ToString("0.0"), true);
        }

        /// <summary>Исключение по одному: вклад метода в полностью оптимизированной версии.</summary>
        static IEnumerator Ablation(AbyssGame g, string tag)
        {
            Running = g.Busy = true; Load.Fish.Val = 1500; var list = new List<Res>();
            foreach (int k in new[] { 0 }.Concat(Order))
            {
                var v = new bool[M.All.Count]; foreach (int i in Order) v[i - 1] = i != k; g.SetConfig(v);
                yield return Take(g, k == 0 ? "Все методы" : "без: " + M.All[k - 1].Name, 0.8f, 1.9f, list.Add);
            }
            LabShell.WriteCsv($"ablation{tag}.csv", PerfSample.CsvHeader + CostHead, list.Select(r => Line(r.s, r.c)));
        }

        static IEnumerator Scale(AbyssGame g, string tag)
        {
            Running = g.Busy = true; var list = new List<Res>();
            foreach (var n in new[] { 500, 1000, 2000, 4000 }) { Load.Fish.Val = n; g.SetAll(false, false); yield return Take(g, "base " + n, 1.2f, 2.2f, list.Add); }
            foreach (var n in new[] { 500, 1000, 2000, 4000, 8000, 12000, 20000 }) { Load.Fish.Val = n; g.SetAll(true, false); yield return Take(g, "opt " + n, 1f, 2.2f, list.Add); }
            LabShell.WriteCsv($"scale{tag}.csv", PerfSample.CsvHeader + CostHead, list.Select(r => Line(r.s, r.c)));
        }

        /// <summary>Влияние параметров: ячейка сетки, потоки, компилятор, порция, пакет, LOD, регулятор.</summary>
        static IEnumerator Sweep(AbyssGame g, string tag)
        {
            Running = g.Busy = true; Load.Fish.Val = 8000; g.SetAll(true, false); M.Slice.On = false; var outp = new List<string>();
            IEnumerator One(string what, Param p, float v)
            {
                float old = p.Val; p.Val = v; p.Changed?.Invoke(); Res r = default; yield return Take(g, what, 0.4f, 0.8f, x => r = x); outp.Add($"{what};{F(v)};{F(r.c[0])};{F(r.c[2])};{F(r.s.avgMs)};{F(r.s.gpuMs)};{F(r.s.tris)};{F(r.s.batches)}"); p.Val = old; p.Changed?.Invoke();
            }
            foreach (var v in new[] { 1.5f, 2f, 3f, 4.5f, 6f, 9f, 12f }) yield return One("cell", M.Grid.Ps[0], v);
            int mw = (int)M.Jobs.Ps[0].Max; foreach (var v in new[] { 1, 2, 4, 8, 12, 15 }.Where(x => x <= mw)) yield return One("workers_burst", M.Jobs.Ps[0], v);
            M.Jobs.Ps[2].Val = 0; foreach (var v in new[] { 1, 2, 4, 8, 12, 15 }.Where(x => x <= mw)) yield return One("workers_mono", M.Jobs.Ps[0], v); M.Jobs.Ps[2].Val = 1;
            foreach (var v in new[] { 1, 8, 64, 512 }) yield return One("jobbatch", M.Jobs.Ps[1], v);
            foreach (var v in new[] { 16, 64, 256, 511, 1023 }) yield return One("instbatch", M.Instancing.Ps[0], v);
            foreach (var v in new[] { 5, 16, 30, 60 }) yield return One("lod1", M.Lod.Ps[0], v);
            M.Slice.On = true; foreach (var v in new[] { 2, 4, 8 }) yield return One("slice", M.Slice.Ps[0], v);
            LabShell.WriteCsv($"sweep{tag}.csv", "param;value;sim_ms;fishdraw_ms;frame_ms;gpu_ms;tris;batches", outp);
        }

        /// <summary>Проверка интерфейса: события отправляются настоящим элементам управления.</summary>
        static IEnumerator UiTest(AbyssGame g)
        {
            var log = new List<string>(); int fail = 0; void Check(bool ok, string s) { if (!ok) fail++; log.Add((ok ? "OK   " : "FAIL ") + s); }
            var ev = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            void Click(GameObject o) => UnityEngine.EventSystems.ExecuteEvents.Execute(o, ev, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            bool Sane() { var p = g.Shoal.Centroid; for (int i = 0; i < g.Shoal.Count; i += 37) { var q = g.Shoal.At(i); if (float.IsNaN(q.x) || float.IsNaN(q.y) || Mathf.Abs(q.x) > 89) return false; } return !float.IsNaN(p.x); }
            // 1. лента методов
            for (int i = 0; i < M.All.Count; i++) { bool a = M.All[i].On; Click(g.Console.Chip(i).gameObject); yield return null; yield return null; bool b = M.All[i].On; Click(g.Console.Chip(i).gameObject); yield return null; Check(a != b && M.All[i].On == a && Sane(), "chip " + (i + 1)); }
            // 2. карточки: переключатели и крайние положения ползунков
            for (int t = 0; t < 5; t++)
            {
                g.Console.SelectTab(t); yield return null; yield return null;
                foreach (var tg in g.Console.ListRoot.GetComponentsInChildren<PillToggle>()) { bool a = tg.IsOn; Click(tg.gameObject); yield return null; bool b = tg.IsOn; Click(tg.gameObject); yield return null; Check(a != b && tg.IsOn == a, "toggle tab" + t + " " + tg.label.text.Split('\n')[0]); }
                foreach (var s in g.Console.ListRoot.GetComponentsInChildren<UnityEngine.UI.Slider>()) { float v = s.value; s.value = s.minValue; yield return new WaitForSecondsRealtime(0.32f); bool a = Sane(); s.value = s.maxValue; yield return new WaitForSecondsRealtime(0.32f); bool b = Sane(); s.value = v; yield return new WaitForSecondsRealtime(0.05f); Check(a && b, $"slider tab{t} {s.transform.parent.name} [{s.minValue}..{s.maxValue}]"); }
            }
            // 3. сравнение, сохранение и загрузка
            yield return new WaitForSecondsRealtime(0.4f); var set = M.Get(); g.Flip(); yield return null; Check(M.CountOn == 0, "flip to initial"); g.Flip(); yield return null; Check(M.Get().SequenceEqual(set), "flip back");
            string old = PlayerPrefs.GetString("abyss_set", ""); M.Grid.Ps[0].Val = 4.5f; M.Lod.On = false; g.Console.TestSave(); M.Grid.Ps[0].Val = 3; M.Lod.On = true; g.Console.TestLoad(); Check(Mathf.Abs(M.Grid[0] - 4.5f) < 0.01f && !M.Lod.On, "save/load set"); M.Grid.Ps[0].Val = 3; M.Lod.On = true; PlayerPrefs.SetString("abyss_set", old);
            // 4. предел полного перебора
            Load.Fish.Val = 20000; M.Grid.Set(true); g.ApplyAll(); yield return null; Check(g.Shoal.Count == 20000, "20000 fish"); M.Grid.Set(false); yield return null; Check(g.Shoal.Count == Load.BruteLimit, "brute force cap"); M.Grid.Set(true); yield return null; Check(g.Shoal.Count == 20000, "cap released");
            // 5. регулятор качества
            M.Governor.Ps[0].Val = 240; M.Governor.Set(true); yield return new WaitForSecondsRealtime(5); log.Add($"     governor 20000 fish, target 240: quality {g.Quality:0.00}, fps {PerfStats.I.Fps:0}"); Check(g.Quality < 0.98f, "governor lowers quality"); M.Governor.Ps[0].Val = 30; yield return new WaitForSecondsRealtime(4); Check(g.Quality > 0.98f, "governor restores quality"); M.Governor.Set(false); M.Governor.Ps[0].Val = 60;
            // 6. испытания проходимы
            int[][] sol = { new[] { 1, 2, 4, 5, 10 }, new[] { 4, 9, 11, 12, 13, 1 }, new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13 } };
            for (int c = 0; c < 3; c++) { g.Console.TestChallenge(c); yield return null; foreach (var id in sol[c]) M.All[id - 1].Set(true); yield return new WaitForSecondsRealtime(6f); log.Add($"     challenge {c + 1}: fps {PerfStats.I.Fps:0}, gc {PerfStats.I.GcAllocFrame} B"); Check(g.Console.ChallengeDone(c), "challenge " + (c + 1) + " passable"); }
            // 7. A/B-тесты памяти
            g.SetAll(true, false); yield return new WaitForSecondsRealtime(1);
            foreach (var m in new[] { M.Tex, M.Buffer }) { yield return g.AB(m); log.Add("     A/B " + m.Id + ": " + m.LastAB); Check(m.LastAB.Contains("−") && m.On, "A/B test of method " + m.Id + " saves memory"); }
            foreach (int v in new[] { 1, 2, 0 }) { M.Tex.Ps[0].Val = v; M.Tex.Ps[0].Changed(); yield return null; log.Add($"     mip limit {v}: {Surfaces.TextureMB:0.0} MB"); }
            log.Insert(0, $"fails: {fail} of {log.Count(l => !l.StartsWith("     "))}"); System.IO.File.WriteAllLines(System.IO.Path.Combine(LabShell.OutDir, "uitest.txt"), log);
        }

        static IEnumerator Shots(AbyssGame g)
        {
            var sh = LabShell.I; g.Busy = true;
            IEnumerator Shot(string n, float w = 0.5f) { yield return new WaitForSecondsRealtime(w); sh.Screenshot(n); yield return null; yield return null; }
            g.SetAll(false, false); g.Restart(); g.Busy = true; yield return Shot("01_base", 6);
            g.SetAll(true, false); g.Restart(); yield return Shot("02_optimized", 6);
            g.Console.SelectTab(1); yield return Shot("03_render"); g.Console.SelectTab(2); yield return Shot("04_memory"); g.Console.SelectTab(3); yield return Shot("05_logic"); g.Console.SelectTab(4); yield return Shot("05b_loading");
            Load.Fish.Val = 12000; g.ApplyAll(); g.Console.SelectTab(5); yield return Shot("06_load12000", 4);
            Load.Fish.Val = 1500; g.ApplyAll(); g.Console.SelectTab(0); g.Console.ShowTheory(M.Grid); yield return Shot("07_theory", 1); sh.CloseTopModal();
            g.Busy = false; yield return g.AB(M.Grid); g.Busy = true; yield return Shot("08_ab"); g.Console.ShowChallenges(); yield return Shot("09_challenges", 1); sh.CloseTopModal();
            sh.ShowIntro(); yield return Shot("10_intro", 1); sh.CloseTopModal();
            sh.Content.gameObject.SetActive(false); yield return Shot("11_scene", 3); yield return Shot("12_scene2", 7); sh.Content.gameObject.SetActive(true);
            Loc.Set(true); g.Console.SelectTab(1); yield return Shot("13_english", 1); Loc.Set(false);
        }
    }
}
