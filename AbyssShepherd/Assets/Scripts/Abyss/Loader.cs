using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Labs.Common;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Abyss
{
    /// <summary>Метод 17: загрузка по шагам с бюджетом времени на кадр, экран загрузки и проверка на перезапуске сцены.</summary>
    public static class Loader
    {
        /// <summary>Шаг ждёт асинхронную операцию: управление возвращается движку до следующего кадра.</summary>
        public static readonly object Wait = new object();
        static bool launched; static int test; static bool testWas; static readonly double[] sceneMs = new double[2], longMs = new double[2];
        public static double LastScene, LastLongest; public static bool LastStaged;

        /// <summary>Выполняет шаги загрузки. Без метода 17 все шаги проходят в одном кадре.</summary>
        public static IEnumerator Run(IEnumerator root, bool staged, float budgetMs, Screen screen)
        {
            var st = new Stack<IEnumerator>(); st.Push(root); var sw = Stopwatch.StartNew();
            while (st.Count > 0)
            {
                if (!st.Peek().MoveNext()) { st.Pop(); continue; }
                var cur = st.Peek().Current; if (cur is IEnumerator inner) { st.Push(inner); continue; }
                if (cur is string s && screen != null) screen.Set(s);
                if (staged && (cur == Wait || sw.Elapsed.TotalMilliseconds > budgetMs)) { yield return null; sw.Restart(); }
            }
        }

        /// <summary>Первый запуск берёт набор из Profile, перезапуск сцены сохраняет выбор игрока.</summary>
        public static void FirstRun() { if (launched) return; launched = true; Profile.Apply(); }

        public static void Done(AbyssGame g)
        {
            LastScene = Boot.SceneMs; LastLongest = Boot.LongestMs; LastStaged = M.Loading.On;
            if (test == 0) return; int k = M.Loading.On ? 1 : 0; sceneMs[k] = Boot.SceneMs; longMs[k] = Boot.LongestMs;
            if (test == 1) { test = 2; M.Loading.On = true; Reload(); return; }
            test = 0; M.Loading.On = testWas; string col = Theme.Hex(sceneMs[1] < sceneMs[0] ? Theme.Good : Theme.Warn);
            M.Loading.LastAB = Loc.S($"загрузка: {sceneMs[0]:0} → <color=#{col}><b>{sceneMs[1]:0} мс</b></color>, самый долгий кадр: {longMs[0]:0} → <color=#{col}><b>{longMs[1]:0} мс</b></color>", $"loading: {sceneMs[0]:0} → <color=#{col}><b>{sceneMs[1]:0} ms</b></color>, longest frame: {longMs[0]:0} → <color=#{col}><b>{longMs[1]:0} ms</b></color>");
            if (LabShell.AutoBench) { bool ok = sceneMs[1] < sceneMs[0] && g.Shoal.Count > 0; System.IO.File.AppendAllText(System.IO.Path.Combine(LabShell.OutDir, "uitest.txt"), (ok ? "OK   " : "FAIL ") + "A/B test of method 17: " + M.Loading.LastAB + "\n"); LabShell.I.StartCoroutine(Leave()); }
            g.Console.SelectTab(4); LabShell.I.Complete(4); Sfx.Play("success", 0.5f);
        }

        static IEnumerator Leave() { yield return new WaitForSecondsRealtime(1); LabShell.I.Screenshot("14_loading_ab"); yield return new WaitForSecondsRealtime(0.5f); Application.Quit(); }

        /// <summary>A/B-тест: сцена загружается дважды, без метода и с ним.</summary>
        public static void Test() { if (test != 0) return; testWas = M.Loading.On; test = 1; M.Loading.On = false; Reload(); }
        public static bool Testing => test != 0;
        public static void Reload() { Boot.Begin(); Surfaces.Release(); Sfx.Forget(); SceneManager.LoadScene(0); }

        /// <summary>Экран загрузки: появляется в первом кадре, до создания мира и интерфейса.</summary>
        public class Screen
        {
            readonly Canvas c; readonly UnityEngine.UI.Text t; readonly RectTransform bar; int n;
            public Screen()
            {
                c = UI.CreateCanvas("Loading", 100); UI.Panel(c, new Color(0.012f, 0.07f, 0.11f), 0, "Bg").RT().Fill();
                UI.Label(c, "ABYSS SHEPHERD", 54, new Color(0.2f, 0.95f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Bold).RT().At(new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(900, 80));
                var tr = UI.Panel(c, new Color(1, 1, 1, 0.1f), 0, "Track"); tr.RT().At(new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(520, 8));
                bar = UI.Panel(tr.transform, new Color(0.2f, 0.95f, 0.78f), 0, "Bar").RT(); bar.Fill(); bar.anchorMax = new Vector2(0.02f, 1);
                t = UI.Label(c, "", 18, Theme.TextDim, TextAnchor.MiddleCenter); t.RT().At(new Vector2(0.5f, 0.5f), new Vector2(0, -64), new Vector2(900, 30));
            }
            public void Set(string s) { t.text = Loc.Tr(s); bar.anchorMax = new Vector2(Mathf.Min(1, ++n / 9f), 1); }
            public void Close() => Object.Destroy(c.gameObject);
        }
    }
}
