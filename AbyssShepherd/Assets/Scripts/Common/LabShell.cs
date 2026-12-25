using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Labs.Common
{
    public class LabTask
    {
        public string Title;     // формулировка задания
        public string How;       // где и как выполняется в игре
        public bool Done;
        public LabTask(string title, string how) { Title = title; How = how; }
    }

    /// <summary>
    /// Общая «оболочка» лабораторной: верхняя панель, вступительный экран с целью работы,
    /// список заданий с отметками выполнения, всплывающие уведомления, модальные окна, экспорт результатов.
    /// </summary>
    public class LabShell : MonoBehaviour
    {
        public static LabShell I;
        public Canvas Canvas;
        public RectTransform Root, Content;
        public Color Accent;
        public int Number;
        public string Title, Subtitle, Goal, Controls;
        public readonly List<LabTask> Tasks = new List<LabTask>();
        public bool ModalOpen => modalStack.Count > 0 || introOpen;
        public Action OnBenchmark;

        RectTransform taskDrawer, toastRoot;
        readonly List<(Image badge, Text text, Image bg)> taskViews = new List<(Image, Text, Image)>();
        readonly List<GameObject> modalStack = new List<GameObject>();
        bool drawerOpen, introOpen;
        Text progressText;
        Image progressFill;

        public static bool HasArg(string a) => Array.IndexOf(Environment.GetCommandLineArgs(), a) >= 0;
        public static bool AutoBench => HasArg("-bench");

        public static string OutDir
        {
            get
            {
                var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-out");
                string d = i >= 0 && i + 1 < a.Length ? a[i + 1] : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Results"));
                Directory.CreateDirectory(d);
                return d;
            }
        }

        public static LabShell Create(int number, string title, string subtitle, Color accent, string goal, string controls, params LabTask[] tasks)
        {
            Theme.Accent = accent;
            var go = new GameObject("LabShell");
            var s = go.AddComponent<LabShell>();
            I = s;
            s.Number = number; s.Title = title; s.Subtitle = subtitle; s.Accent = accent; s.Goal = goal; s.Controls = controls;
            s.Tasks.AddRange(tasks);
            s.Build();
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            return s;
        }

        void Build()
        {
            Loc.Init();
            Canvas = UI.CreateCanvas("UI", 10);
            Root = Canvas.RT();
            Content = UI.Make("Content", Root).Fill(0, 0, 0, 64);

            // ---------- верхняя панель ----------
            var bar = UI.Panel(Root, Theme.Bg, 0, "TopBar");
            bar.RT().Stretch(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -64), Vector2.zero);
            var badge = UI.Panel(bar.transform, Accent, 10, "Badge");
            badge.RT().At(new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(84, 40), new Vector2(0, 0.5f));
            UI.Label(badge.transform, "КП", 20, Theme.Bg, TextAnchor.MiddleCenter, FontStyle.Bold).RT().Fill();
            var title = UI.Label(bar.transform, $"<b>{Title}</b>   <color=#{Theme.Hex(Theme.TextDim)}><size=16>{Subtitle}</size></color>", 22);
            title.RT().Stretch(new Vector2(0, 0), new Vector2(0.62f, 1), new Vector2(116, 0), Vector2.zero);
            var line = UI.Panel(bar.transform, Accent.WithA(0.6f), 0, "Line");
            line.RT().Stretch(new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 2));

            var btns = UI.Make("Buttons", bar.transform);
            btns.Stretch(new Vector2(0.45f, 0), new Vector2(1, 1), new Vector2(0, 12), new Vector2(-14, -12));
            var hs = UI.HStack(btns, 0, 8); hs.childAlignment = TextAnchor.MiddleRight; hs.childForceExpandHeight = true;
            langBtn = UI.Btn(btns, "", () => { Loc.Set(!Loc.En); RefreshLang(); Toast(Loc.S("Язык: русский", "Language: English"), Accent, 2); }, Theme.PanelLight, 15);
            langBtn.Size(-1, 104);
            RefreshLang();
            UI.Btn(btns, "☰  Этапы  F1", () => ToggleDrawer(), Accent.WithA(0.25f), 15).Size(-1, 150);
            UI.Btn(btns, "▶  Бенчмарк", () => { if (OnBenchmark != null) OnBenchmark(); else Toast("Бенчмарк недоступен", Theme.Warn); }, Theme.PanelLight, 15).Size(-1, 136);
            UI.Btn(btns, "Цель и управление", () => ShowIntro(), Theme.PanelLight, 15).Size(-1, 176);
            UI.Btn(btns, "Скрин F12", () => Screenshot(), Theme.PanelLight, 15).Size(-1, 112);
            UI.Btn(btns, "✕", () => ConfirmQuit(), Theme.Bad.WithA(0.55f), 18).Size(-1, 44);

            // ---------- выдвижная панель заданий ----------
            taskDrawer = UI.Panel(Root, Theme.Bg.WithA(0.97f), 16, "Tasks").RT();
            taskDrawer.Stretch(new Vector2(0, 0), new Vector2(0, 1), new Vector2(-470, 16), new Vector2(0, -80));
            var tv = UI.VStack(taskDrawer, 20, 10);
            UI.Label(taskDrawer, "Этапы курсового проекта", 22, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold).Size(30);
            var prog = UI.Make("Progress", taskDrawer); prog.Size(34);
            var ptrack = UI.Panel(prog, Theme.PanelLight, 8, "Track"); ptrack.RT().Stretch(new Vector2(0, 0.5f), new Vector2(0.72f, 0.5f), new Vector2(0, -6), new Vector2(0, 6));
            progressFill = UI.Panel(ptrack.transform, Accent, 8, "Fill"); progressFill.RT().Fill();
            progressText = UI.Label(prog, "", 15, Theme.TextDim, TextAnchor.MiddleRight); progressText.RT().Stretch(new Vector2(0.72f, 0), Vector2.one, Vector2.zero, Vector2.zero);
            var sr = UI.Scroll(taskDrawer, out var content);
            sr.Size(-1, -1, 1, 1);
            UI.VStack(content, 0, 10);
            for (int i = 0; i < Tasks.Count; i++)
            {
                var t = Tasks[i];
                var card = UI.Panel(content, Theme.PanelLight.WithA(0.5f), 12, "Task" + i);
                var cv = UI.HStack(card, 12, 12); cv.childAlignment = TextAnchor.UpperLeft; cv.childForceExpandHeight = false;
                UI.FitHeight(card);
                var b = UI.Panel(card.transform, Theme.Bg, 16, "Badge"); b.Size(32, 32);
                UI.Label(b.transform, (i + 1).ToString(), 16, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold).RT().Fill();
                var col = UI.Make("Col", card.transform); UI.VStack(col, 0, 4); col.Size(-1, -1, 1);
                var tt = UI.Label(col, t.Title, 16, Theme.Text, TextAnchor.UpperLeft, FontStyle.Bold);
                var how = UI.Label(col, "<color=#" + Theme.Hex(Accent) + ">Как выполнить:</color> " + t.How, 14, Theme.TextDim, TextAnchor.UpperLeft);
                taskViews.Add((b, b.GetComponentInChildren<Text>(), card));
            }
            UI.Label(taskDrawer, "Этапы отмечаются автоматически по мере выполнения в игре.", 13, Theme.TextDim).Size(36);
            RefreshTasks();

            toastRoot = UI.Make("Toasts", Root);
            toastRoot.At(new Vector2(0.5f, 0), new Vector2(66, 132), new Vector2(700, 300), new Vector2(0.5f, 0));
            var tl = UI.VStack(toastRoot, 0, 8); tl.childAlignment = TextAnchor.LowerCenter; tl.childForceExpandWidth = false;
        }

        Button langBtn;
        void RefreshLang()
        {
            if (!langBtn) return;
            string on = "#" + Theme.Hex(Accent), off = "#" + Theme.Hex(Theme.TextDim);
            UI.SetBtnText(langBtn, $"<color={(Loc.En ? off : on)}>RU</color> <color={off}>|</color> <color={(Loc.En ? on : off)}>EN</color>");
        }

        void Start()
        {
            if (!AutoBench && !HasArg("-nointro")) ShowIntro();
        }

        void Update()
        {
            float target = drawerOpen ? 16 : -470;
            var p = taskDrawer.offsetMin;
            float x = Mathf.Lerp(p.x, target, Time.unscaledDeltaTime * 12);
            taskDrawer.offsetMin = new Vector2(x, 16); taskDrawer.offsetMax = new Vector2(x + 450, -80);

            if (Input.GetKeyDown(KeyCode.F1)) ToggleDrawer();
            if (Input.GetKeyDown(KeyCode.F12)) Screenshot();
            if (Input.GetKeyDown(KeyCode.F11)) Screen.fullScreen = !Screen.fullScreen;
            if (Input.GetKeyDown(KeyCode.M)) { Sfx.ToggleMute(); Toast(Sfx.Muted ? "Звук выключен" : "Звук включён", Theme.TextDim); }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (modalStack.Count > 0) CloseTopModal();
                else if (drawerOpen) drawerOpen = false;
                else ConfirmQuit();
            }
        }

        public void ToggleDrawer() { drawerOpen = !drawerOpen; Sfx.Play("toggle"); }

        /// <summary>Курсор над интерфейсом — игровой ввод мышью игнорируется.</summary>
        public static bool PointerOverUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        public static bool Blocked => I != null && (I.ModalOpen || PointerOverUI);

        // ---------- задания ----------
        public void Complete(int index)
        {
            if (index < 0 || index >= Tasks.Count || Tasks[index].Done) return;
            Tasks[index].Done = true;
            RefreshTasks();
            Sfx.Play("success", 0.8f);
            Toast($"✔  Этап {index + 1} выполнен: {Short(Loc.Tr(Tasks[index].Title))}", Theme.Good);
        }

        static string Short(string s) => s.Length > 60 ? s.Substring(0, 57) + "…" : s;

        void RefreshTasks()
        {
            int done = 0;
            for (int i = 0; i < Tasks.Count; i++)
            {
                var v = taskViews[i];
                bool d = Tasks[i].Done;
                if (d) done++;
                v.badge.color = d ? Theme.Good : Theme.Bg;
                v.text.text = d ? "✓" : (i + 1).ToString();
                v.text.color = d ? Theme.Bg : Theme.Text;
                v.bg.color = d ? Theme.Good.WithA(0.12f) : Theme.PanelLight.WithA(0.5f);
            }
            progressText.text = $"{done} / {Tasks.Count}";
            progressFill.RT().anchorMax = new Vector2(Tasks.Count == 0 ? 0 : (float)done / Tasks.Count, 1);
        }

        // ---------- уведомления ----------
        public void Toast(string msg, Color c, float seconds = 3f)
        {
            if (!toastRoot) return;
            var p = UI.Panel(toastRoot, Theme.Bg.WithA(0.95f), 12, "Toast");
            var h = UI.HStack(p, 0, 10); h.padding = new RectOffset(14, 18, 10, 10); h.childForceExpandHeight = false; h.childAlignment = TextAnchor.MiddleLeft;
            var fit = p.gameObject.AddComponent<ContentSizeFitter>(); fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UI.Panel(p.transform, c, 3, "Dot").Size(22, 5);
            UI.Label(p.transform, msg, 17, Theme.Text).horizontalOverflow = HorizontalWrapMode.Overflow;
            p.gameObject.AddComponent<FadeIn>().from = Vector2.zero;
            StartCoroutine(KillLater(p.gameObject, seconds));
            if (toastRoot.childCount > 4) Destroy(toastRoot.GetChild(0).gameObject);
        }

        IEnumerator KillLater(GameObject g, float s)
        {
            yield return new WaitForSecondsRealtime(s);
            var cg = g ? g.GetComponent<CanvasGroup>() : null;
            for (float t = 0; t < 0.3f && g; t += Time.unscaledDeltaTime) { if (cg) cg.alpha = 1 - t / 0.3f; yield return null; }
            if (g) Destroy(g);
        }

        // ---------- модальные окна ----------
        public RectTransform Modal(string title, float width = 900, float height = 640, Action onClose = null)
        {
            var dim = UI.Panel(Root, new Color(0.01f, 0.015f, 0.03f, 0.9f), 0, "Modal");
            dim.RT().Fill();
            var win = UI.Panel(dim.transform, Theme.Panel.WithA(0.99f), 18, "Window");
            win.RT().At(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, height));
            win.gameObject.AddComponent<FadeIn>();
            var head = UI.Make("Head", win.transform);
            head.Stretch(new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -64), new Vector2(-24, -8));
            UI.Label(head, title, 24, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold).RT().Fill(0, 0, 60, 0);
            var close = UI.Btn(head, "✕", () => { CloseTopModal(); onClose?.Invoke(); }, Theme.PanelLight, 18);
            close.RT().At(new Vector2(1, 0.5f), Vector2.zero, new Vector2(44, 40), new Vector2(1, 0.5f));
            var acc = UI.Panel(win.transform, Accent, 0, "Accent");
            acc.RT().Stretch(new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -68), new Vector2(-24, -66));
            var body = UI.Make("Body", win.transform);
            body.Fill(24, 20, 24, 80);
            modalStack.Add(dim.gameObject);
            Sfx.Play("toggle");
            return body;
        }

        public void CloseTopModal()
        {
            if (modalStack.Count == 0) return;
            var g = modalStack[modalStack.Count - 1];
            modalStack.RemoveAt(modalStack.Count - 1);
            if (g) Destroy(g);
            if (g == introGo) introOpen = false;
        }

        GameObject introGo;
        public void ShowIntro()
        {
            if (introOpen) return;
            var body = Modal($"Курсовой проект. {Title}", 1100, 760);
            introGo = modalStack[modalStack.Count - 1];
            introOpen = true;
            var langSeg = UI.Segment(body, new[] { "Русский", "English" }, Loc.En ? 1 : 0, v => { Loc.Set(v == 1); RefreshLang(); }, Accent, 40, 15);
            langSeg.GetComponent<RectTransform>().At(new Vector2(0, 0), new Vector2(0, 6), new Vector2(260, 40), new Vector2(0, 0));
            var sr = UI.Scroll(body, out var content);
            sr.RT().Fill(0, 64, 0, 0);
            UI.VStack(content, 4, 14);
            UI.Header(content, "Цель работы", Accent);
            UI.Label(content, Goal, 18, Theme.Text);
            UI.Header(content, "Этапы работы (отмечаются автоматически)", Accent);
            for (int i = 0; i < Tasks.Count; i++)
            {
                var row = UI.Panel(content, Theme.PanelLight.WithA(0.45f), 10, "T");
                var h = UI.HStack(row, 10, 12); h.childForceExpandHeight = false; h.childAlignment = TextAnchor.UpperLeft;
                UI.FitHeight(row);
                var b = UI.Panel(row.transform, Accent, 14, "B"); b.Size(28, 28);
                UI.Label(b.transform, (i + 1).ToString(), 15, Theme.Bg, TextAnchor.MiddleCenter, FontStyle.Bold).RT().Fill();
                UI.Label(row.transform, $"<b>{Tasks[i].Title}</b>\n<color=#{Theme.Hex(Theme.TextDim)}>{Tasks[i].How}</color>", 16, Theme.Text, TextAnchor.UpperLeft).Size(-1, -1, 1);
            }
            UI.Header(content, "Управление", Accent);
            UI.Label(content, Controls + "\n<color=#" + Theme.Hex(Theme.TextDim) + ">Общие клавиши: F1 — этапы, F12 — скриншот, F11 — полный экран, M — звук, Esc — меню/выход.</color>", 17, Theme.Text);
            var start = UI.Btn(body, "Начать  ▶", () => CloseTopModal(), Accent, 20, 52);
            UI.SetBtnText(start, "<color=#" + Theme.Hex(Theme.Bg) + ">Начать  ▶</color>");
            start.RT().At(new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(280, 52), new Vector2(0.5f, 0));
        }

        void ConfirmQuit()
        {
            var body = Modal("Выйти из программы?", 520, 240);
            var row = UI.Make("Row", body); row.Fill(0, 0, 0, 60);
            UI.HStack(row, 0, 16).childForceExpandWidth = true;
            UI.Btn(row, "Остаться", () => CloseTopModal(), Theme.PanelLight, 18, 52).Size(52, -1, 1);
            UI.Btn(row, "Выйти", () => Application.Quit(), Theme.Bad.WithA(0.8f), 18, 52).Size(52, -1, 1);
        }

        // ---------- результаты и скриншоты ----------
        public void Screenshot(string name = null)
        {
            string file = Path.Combine(OutDir, (name ?? $"abyss_{DateTime.Now:yyyyMMdd_HHmmss}") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            if (name == null) { Toast("Скриншот: " + file, Theme.TextDim, 4); Sfx.Play("tick"); }
        }

        public static void WriteCsv(string file, string header, IEnumerable<string> lines)
        {
            var path = Path.Combine(OutDir, file);
            var all = new List<string> { header };
            all.AddRange(lines);
            File.WriteAllLines(path, all, new System.Text.UTF8Encoding(true));
        }

        public static void Log(string line)
        {
            File.AppendAllText(Path.Combine(OutDir, "log.txt"), $"[{DateTime.Now:HH:mm:ss}] {line}\n");
        }

        /// <summary>Небольшая панель-подсказка «ЗАДАНИЕ N» рядом с элементом управления.</summary>
        public RectTransform TaskTag(Component parent, int taskIndex, string text)
        {
            var p = UI.Panel(parent, Accent.WithA(0.16f), 8, "TaskTag");
            var h = UI.HStack(p, 0, 8); h.padding = new RectOffset(8, 8, 4, 4); h.childForceExpandHeight = false;
            UI.FitHeight(p);
            var b = UI.Panel(p.transform, Accent, 6, "N"); b.Size(22, 74);
            UI.Label(b.transform, "ЗАДАНИЕ " + (taskIndex + 1), 11, Theme.Bg, TextAnchor.MiddleCenter, FontStyle.Bold).RT().Fill();
            UI.Label(p.transform, text, 13, Theme.Text, TextAnchor.MiddleLeft).Size(-1, -1, 1);
            return p.RT();
        }
    }
}
