using System;
using System.Collections.Generic;
using System.Linq;
using Labs.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Abyss
{
    /// <summary>Пульт оптимизации: карточки методов, параметры, A/B-тест, бюджет кадра, испытания.</summary>
    public class Console : MonoBehaviour
    {
        AbyssGame g; LabShell shell; RectTransform list; Segmented tabs; int tab;
        class Card { public Method m; public PillToggle tg; public Text ab, cost; }
        readonly List<Card> cards = new List<Card>(); readonly List<Button> chips = new List<Button>(); Text chipText;
        readonly Image[] bars = new Image[Cost.N]; readonly Text[] barText = new Text[Cost.N]; Text budgetText, status, onCount; Image springFill, energyFill; float nextText;
        public bool Touched;
        static string P(string a, string b) => Loc.P(a, b);
        static readonly string[] SysName = { P("Косяк", "Shoal"), P("Препятствия", "Obstacles"), P("Отрисовка рыб", "Fish drawing"), P("Водоросли", "Kelp"), P("Акулы", "Sharks"), P("Радар", "Radar"), P("Пузыри", "Bubbles") };
        static readonly Color[] SysCol = { new Color(0.25f, 0.85f, 1f), new Color(1f, 0.45f, 0.4f), new Color(1f, 0.75f, 0.3f), new Color(0.45f, 0.9f, 0.4f), new Color(0.75f, 0.55f, 1f), new Color(1f, 0.5f, 0.8f), new Color(0.6f, 0.75f, 0.85f) };

        public void Build(AbyssGame game, LabShell sh)
        {
            g = game; shell = sh; var root = sh.Content;
            // ---------- левая панель ----------
            var left = UI.Panel(root, Theme.Panel.WithA(0.94f), 16, "Console"); left.RT().Stretch(new Vector2(0, 0), new Vector2(0, 1), new Vector2(16, 16), new Vector2(436, -16));
            var head = UI.Make("Head", left.transform); head.Stretch(new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -98), new Vector2(-14, -12)); UI.VStack(head, 0, 8);
            var hr = UI.Make("HR", head); hr.Size(28); UI.HStack(hr, 0, 8); UI.Label(hr, P("Методы оптимизации", "Optimization methods"), 20, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold).Size(28, -1, 1); onCount = UI.Label(hr, "", 18, shell.Accent, TextAnchor.MiddleRight, FontStyle.Bold); onCount.Size(28, 80);
            tabs = UI.Segment(head, M.Groups.Concat(new[] { P("Сцена", "Load") }).ToArray(), 0, i => { tab = i; Fill(); }, shell.Accent.WithA(0.6f), 38, 13); foreach (var t in tabs.GetComponentsInChildren<Text>()) t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var sr = UI.Scroll(left, out list); sr.RT().Fill(14, 154, 14, 106); var vs = UI.VStack(list, 0, 10); vs.padding = new RectOffset(0, 4, 0, 8);
            var foot = UI.Make("Foot", left.transform); foot.Stretch(Vector2.zero, new Vector2(1, 0), new Vector2(14, 12), new Vector2(-14, 146)); UI.VStack(foot, 0, 7);
            RectTransform Row() { var r = UI.Make("Row", foot); r.Size(38); UI.HStack(r, 0, 7).childForceExpandWidth = true; return r; }
            void B(RectTransform r, string t, Action a, Color? c = null) { var b = UI.Btn(r, t, () => { if (!g.Busy) a(); }, c, 14, 38); b.Size(38, 60, 1); }
            var r1 = Row(); B(r1, P("Всё выкл", "All off"), () => { Touched = true; g.SetAll(false, false); }, Theme.Bad.WithA(0.6f)); B(r1, P("Всё вкл", "All on"), () => { Touched = true; g.SetAll(true, M.Governor.On); }, new Color(0.15f, 0.55f, 0.4f)); B(r1, P("Сравнить [Tab]", "Compare [Tab]"), g.Flip);
            var r2 = Row(); B(r2, P("Сохранить набор", "Save set"), SaveSet); B(r2, P("Загрузить набор", "Load set"), LoadSet);
            var r3 = Row(); B(r3, P("Замер [P]", "Measure [P]"), () => StartCoroutine(g.Measure())); B(r3, P("Мои замеры", "My results"), ShowMeasures); B(r3, P("Испытания", "Challenges"), ShowChallenges, shell.Accent.WithA(0.35f));

            // ---------- лента методов ----------
            var strip = UI.Panel(root, Theme.Panel.WithA(0.88f), 12, "Strip"); strip.RT().At(new Vector2(0.5f, 1), new Vector2(66, -16), new Vector2(664, 78), new Vector2(0.5f, 1));
            var row = UI.Make("Chips", strip.transform); row.Stretch(new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -46), new Vector2(-10, -8)); UI.HStack(row, 0, 6).childForceExpandWidth = true;
            foreach (var m in M.All)
            {
                var mm = m; var b = UI.Btn(row, m.Id.ToString(), () => { if (!g.Busy) { Touched = true; mm.Set(!mm.On); } }, Theme.PanelLight, 15, 38); b.Size(38, 26, 1); b.GetComponent<ButtonFx>().label.horizontalOverflow = HorizontalWrapMode.Overflow; chips.Add(b); var h = b.gameObject.AddComponent<Hover>(); h.On = () => chipText.text = mm.Name; h.Off = () => chipText.text = ChipHint;
            }
            chipText = UI.Label(strip.transform, ChipHint, 14, Theme.TextDim, TextAnchor.MiddleCenter); chipText.RT().Stretch(Vector2.zero, new Vector2(1, 0), new Vector2(8, 5), new Vector2(-8, 29));

            // ---------- правая колонка ----------
            var hud = PerfHud.Create(root, shell.Accent, new Vector2(1, 1), new Vector2(-16, -16), PerfHud.Row.Fps, PerfHud.Row.Cpu, PerfHud.Row.Gpu, PerfHud.Row.GcAlloc, PerfHud.Row.TotalMem, PerfHud.Row.Batches, PerfHud.Row.SetPass, PerfHud.Row.Tris);
            hud.extra = () => Loc.S("Рыб видно ", "Fish drawn ") + g.Shoal.Drawn + "/" + g.Shoal.Count + "\nLOD 0/1/2 " + g.Shoal.LodCount[0] + "/" + g.Shoal.LodCount[1] + "/" + g.Shoal.LodCount[2] + "\n";
            var bp = UI.Panel(root, Theme.Panel, 14, "Budget"); bp.raycastTarget = false; bp.RT().At(new Vector2(1, 0), new Vector2(-16, 344), new Vector2(272, 262), new Vector2(1, 0)); UI.VStack(bp, 14, 4);
            UI.Header(bp.transform, P("Бюджет кадра", "Frame budget"), shell.Accent, 13);
            for (int i = 0; i < Cost.N; i++)
            {
                var r = UI.Make("R", bp.transform); r.Size(21); UI.Label(r, SysName[i], 13, Theme.TextDim).RT().Stretch(Vector2.zero, new Vector2(0.46f, 1), Vector2.zero, Vector2.zero);
                var tr = UI.Panel(r, Theme.Bg, 4, "T"); tr.RT().Stretch(new Vector2(0.46f, 0.25f), new Vector2(0.78f, 0.75f), Vector2.zero, Vector2.zero); bars[i] = UI.Panel(tr.transform, SysCol[i], 4, "F"); bars[i].RT().Fill(); barText[i] = UI.Label(r, "", 13, Theme.Text, TextAnchor.MiddleRight); barText[i].RT().Stretch(new Vector2(0.78f, 0), Vector2.one, Vector2.zero, Vector2.zero); Destroy(barText[i].GetComponent<LocText>());
            }
            budgetText = UI.Label(bp.transform, "", 13, Theme.TextDim); budgetText.Size(20);

            // ---------- состояние игры ----------
            var st = UI.Panel(root, Theme.Panel.WithA(0.9f), 14, "Status"); st.RT().At(new Vector2(0.5f, 0), new Vector2(66, 16), new Vector2(620, 104), new Vector2(0.5f, 0));
            status = UI.Label(st.transform, "", 17, Theme.Text, TextAnchor.MiddleCenter); status.RT().Stretch(new Vector2(0, 1), Vector2.one, new Vector2(12, -36), new Vector2(-12, -6));
            Image Bar(float x0, float x1, Color c, string t) { var tr = UI.Panel(st.transform, Theme.Bg, 6, "Bar"); tr.RT().Stretch(new Vector2(x0, 0), new Vector2(x1, 0), new Vector2(14, 36), new Vector2(-14, 56)); var f = UI.Panel(tr.transform, c, 6, "Fill"); f.RT().Fill(); UI.Label(tr.transform, t, 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).RT().Fill(); return f; }
            springFill = Bar(0, 0.6f, new Color(0.2f, 0.7f, 0.45f), P("ИСТОЧНИК", "SPRING")); energyFill = Bar(0.6f, 1, new Color(0.75f, 0.55f, 0.15f), P("ЭНЕРГИЯ", "ENERGY"));
            UI.Label(st.transform, P("E зов · F вспышка · Shift ускорение · G автопилот", "E call · F flash · Shift boost · G autopilot"), 13, Theme.TextDim, TextAnchor.MiddleCenter).RT().Stretch(Vector2.zero, new Vector2(1, 0), new Vector2(8, 6), new Vector2(-8, 30));
            Loc.Changed += () => { if (this) { Fill(); chipText.text = ChipHint; } };
            Fill();
        }
        static string ChipHint => P("Нажмите номер, чтобы включить или выключить метод", "Click a number to turn a method on or off");

        public void TestChallenge(int i) => StartChallenge(Chs[i]); public bool ChallengeDone(int i) => Chs[i].Done; public RectTransform ListRoot => list; public Button Chip(int i) => chips[i]; public void TestSave() => SaveSet(); public void TestLoad() => LoadSet();
        public void SelectTab(int i) => tabs.Select(i, true);
        public void ScrollTo(float v) { Canvas.ForceUpdateCanvases(); list.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = v; }

        void Fill()
        {
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
            cards.Clear();
            if (tab == M.Groups.Length) { FillLoad(); return; }
            foreach (var m in M.All.Where(x => x.Group == tab)) MakeCard(m);
            if (tab == 4) MakeBuildCard();
            list.anchoredPosition = Vector2.zero; Refresh();
        }

        void ParamUi(Transform p, Param q)
        {
            if (q.Options != null)
            {
                var r = UI.Make("Choice", p); r.Size(36); UI.HStack(r, 0, 8); UI.Label(r, q.Name, 15, Theme.TextDim).Size(36, -1, 1);
                UI.Segment(r, q.Options, q.I, v => { q.Val = v; Touched = true; q.Changed?.Invoke(); }, shell.Accent.WithA(0.6f), 34, 14).Size(34, 190);
            }
            else UI.Slider(p, q.Name, q.Min, q.Max, q.Val, v => { q.Val = v; Touched = true; q.Changed?.Invoke(); }, q.Fmt, shell.Accent, q.Whole);
            if (q.Hint != "") { var h = UI.Label(p, q.Hint, 12, Theme.TextDim.WithA(0.85f), TextAnchor.UpperLeft); h.gameObject.name = "Hint"; }
        }

        void MakeCard(Method m)
        {
            var box = UI.Panel(list, Theme.Bg.WithA(0.75f), 12, "Card" + m.Id); UI.VStack(box, 10, 7); UI.FitHeight(box); var c = new Card { m = m };
            c.tg = UI.Toggle(box.transform, "", m.On, v => { if (g.Busy) { c.tg.SetSilently(m.On); return; } Touched = true; m.Set(v); }, shell.Accent, "-"); c.tg.Size(66);
            foreach (var p in m.Ps) ParamUi(box.transform, p);
            c.cost = UI.Label(box.transform, "", 13, Theme.TextDim); c.cost.Size(18);
            c.ab = UI.Label(box.transform, "", 14, Theme.Text); c.ab.gameObject.SetActive(false);
            var r = UI.Make("Btns", box.transform); r.Size(34); UI.HStack(r, 0, 6).childForceExpandWidth = true;
            UI.Btn(r, P("A/B тест", "A/B test"), () => { if (!g.Busy) StartCoroutine(g.AB(m)); }, shell.Accent.WithA(0.3f), 14, 34).Size(34, 60, 1);
            UI.Btn(r, P("Как это работает", "How it works"), () => ShowTheory(m), null, 14, 34).Size(34, 90, 1.5f);
            UI.Btn(r, P("Сброс", "Reset"), () => { foreach (var p in m.Ps) { p.Val = p.Def; p.Changed?.Invoke(); } Fill(); }, null, 14, 34).Size(34, 50, 0.8f);
            cards.Add(c);
        }

        void MakeBuildCard()
        {
            var box = UI.Panel(list, Theme.Bg.WithA(0.75f), 12, "Card18"); UI.VStack(box, 12, 8); UI.FitHeight(box); var pk = Boot.Peak(); string S(double v) => (v / 1000).ToString("0.00") + Loc.S(" с", " s");
            UI.Label(box.transform, "<b>18. " + Loc.Tr(M.Build.Name) + $"</b>\n<size=13><color=#{Theme.Hex(Theme.TextDim)}>" + Loc.S("применяются при сборке программы", "applied when the program is built") + "</color></size>", 17, Theme.Text).Size(48);
            void Row(string k, string v) { var r = UI.Make("R", box.transform); r.Size(24); UI.HStack(r, 0, 6); UI.Label(r, k, 15, Theme.TextDim).Size(24, -1, 1); UI.Label(r, v, 15, Theme.Text, TextAnchor.MiddleRight, FontStyle.Bold).Size(24, 110); }
            Row(Loc.S("Размер этой сборки", "Size of this build"), Boot.BuildMB().ToString("0") + Loc.S(" МБ", " MB")); Row(Loc.S("Запуск: первый кадр", "Start: first frame"), S(Boot.FirstFrameMs)); Row(Loc.S("Запуск: можно играть", "Start: ready to play"), S(Boot.ReadyMs)); Row(Loc.S("Пик памяти процесса", "Peak process memory"), pk.priv.ToString("0") + Loc.S(" МБ", " MB"));
            UI.Btn(box, P("Как это работает", "How it works"), () => ShowTheory(M.Build), null, 14, 34).Size(34);
        }

        void FillLoad()
        {
            var box = UI.Panel(list, Theme.Bg.WithA(0.75f), 12, "Load"); UI.VStack(box, 12, 8); UI.FitHeight(box);
            UI.Label(box.transform, P("Нагрузка одинакова для любого набора методов. Увеличивайте её, чтобы найти предел каждой конфигурации.", "The load is the same for any set of methods. Raise it to find the limit of each configuration."), 14, Theme.TextDim, TextAnchor.UpperLeft);
            foreach (var p in Load.All) ParamUi(box.transform, p);
            UI.Label(box.transform, P("Без метода 1 косяк ограничен 4000 рыб: полный перебор большего числа остановил бы игру.", "Without method 1 the shoal is capped at 4000 fish: brute force on more would freeze the game."), 13, Theme.Warn, TextAnchor.UpperLeft);
            var r = UI.Make("Btns", box.transform); r.Size(36); UI.HStack(r, 0, 6).childForceExpandWidth = true;
            foreach (var n in new[] { 1500, 5000, 10000, 20000 }) { int k = n; UI.Btn(r, n.ToString(), () => { Load.Fish.Val = k; Load.Fish.Changed?.Invoke(); Fill(); }, null, 14, 36).Size(36, 40, 1); }
        }

        public void Refresh()
        {
            if (!list) return;
            foreach (var c in cards)
            {
                if (!c.tg) continue; c.tg.Set(c.m.On, false);
                c.tg.label.text = $"<b>{c.m.Id}. {Loc.Tr(c.m.Name)}</b>\n<size=13><color=#{Theme.Hex(c.m.On ? shell.Accent : Theme.Bad)}>{(c.m.On ? Loc.S("вкл: ", "on: ") : Loc.S("выкл: ", "off: "))}</color><color=#{Theme.Hex(Theme.TextDim)}>{Loc.Tr(c.m.On ? c.m.OnText : c.m.Off)}</color></size>";
                c.ab.text = c.m.LastAB; c.ab.gameObject.SetActive(c.m.LastAB != "");
            }
            for (int i = 0; i < chips.Count; i++) { bool on = M.All[i].On; UI.SetBtnColor(chips[i], on ? shell.Accent.WithA(0.9f) : Theme.PanelLight); chips[i].GetComponent<ButtonFx>().label.color = on ? Theme.Bg : Theme.TextDim; }
            onCount.text = M.CountOn + " / " + M.All.Count;
        }

        string CostLine(Method m)
        {
            string s = Loc.S(SysName[(int)m.Sys], Loc.Tr(SysName[(int)m.Sys])) + ": " + Cost.Smooth[(int)m.Sys].ToString("0.00") + Loc.S(" мс", " ms");
            if (m == M.Batch) s = Loc.S("Объектов рифа: ", "Reef objects: ") + g.Reef.ReefObjects + Loc.S(", сборка ", ", built in ") + g.Reef.BatchMs.ToString("0") + Loc.S(" мс", " ms");
            else if (m == M.Pool) s += Loc.S("; создано ", "; created ") + g.Bubbles.Created + Loc.S(", повторно ", ", reused ") + g.Bubbles.Reused;
            else if (m == M.Lod) s = "LOD0 " + g.Shoal.Tris[0] + " · LOD1 " + g.Shoal.Tris[1] + " · LOD2 " + g.Shoal.Tris[2] + Loc.S(" треуг.", " tris");
            else if (m == M.Cull) s = Loc.S("Отправлено на отрисовку: ", "Submitted: ") + g.Shoal.Drawn + " / " + g.Shoal.Count;
            else if (m == M.Light) s = "GPU: " + PerfStats.I.GpuMs.ToString("0.00") + Loc.S(" мс", " ms");
            else if (m == M.Instancing) s += Loc.S("; пакетов ", "; batches ") + g.Shoal.DrawGroups;
            else if (m == M.Field) s += Loc.S("; расчёт карты ", "; map baked in ") + g.Reef.FieldBakeMs.ToString("0.0") + Loc.S(" мс", " ms");
            else if (m == M.Flow) s += M.Flow.On ? Loc.S("; одна карта ", "; one map ") + g.Sharks.FlowMs.ToString("0.00") + Loc.S(" мс", " ms") : Loc.S("; узлов A* ", "; A* nodes ") + g.Sharks.PathNodes;
            else if (m == M.Tex) s = Surfaces.Format + ": " + Surfaces.TextureMB.ToString("0") + Loc.S(" МБ", " MB");
            else if (m == M.Loading) s = (Loader.LastStaged ? Loc.S("По шагам: ", "Staged: ") : Loc.S("В одном кадре: ", "In one frame: ")) + Loader.LastScene.ToString("0") + Loc.S(" мс, самый долгий кадр ", " ms, longest frame ") + Loader.LastLongest.ToString("0") + Loc.S(" мс", " ms");
            else if (m == M.Buffer) s = (g.Cam.allowHDR ? "ARGBHalf" : "ARGB32") + ", MSAA " + Mathf.Max(1, QualitySettings.antiAliasing) + "×, " + g.BufferMB.ToString("0") + Loc.S(" МБ", " MB") + "; GPU " + PerfStats.I.GpuMs.ToString("0.00") + Loc.S(" мс", " ms");
            else if (m == M.Governor) s = Loc.S("Качество: ", "Quality: ") + (g.Quality * 100).ToString("0") + "%";
            return s;
        }

        void Update()
        {
            springFill.RT().anchorMax = new Vector2(Mathf.Max(0.02f, g.SpringProgress / 100f), 1); energyFill.RT().anchorMax = new Vector2(Mathf.Max(0.03f, g.Energy / 100f), 1);
            if (!g.Loaded) return; TickChallenge();
            if (Time.unscaledTime < nextText) return; nextText = Time.unscaledTime + 0.25f;
            float max = 1, sum = 0; for (int i = 0; i < Cost.N; i++) { max = Mathf.Max(max, Cost.Smooth[i]); sum += Cost.Smooth[i]; }
            for (int i = 0; i < Cost.N; i++) { bars[i].RT().anchorMax = new Vector2(Mathf.Clamp(Cost.Smooth[i] / max, 0.015f, 1), 1); barText[i].text = Cost.Smooth[i].ToString("0.00"); }
            budgetText.text = Loc.S("Скрипты: ", "Scripts: ") + sum.ToString("0.0") + Loc.S(" мс из 16,7 (60 FPS)", " ms of 16.7 (60 FPS)");
            status.text = Loc.S("Очки ", "Score ") + "<b>" + g.Score + "</b>   " + Loc.S("источник ", "spring ") + (g.SpringIndex + 1) + "/5   " + Loc.S("в круге ", "inside ") + "<b>" + g.Shoal.Inside + "</b>/" + g.Shoal.Count + (g.Auto ? Loc.S("   автопилот", "   autopilot") : "");
            foreach (var c in cards) if (c.cost) c.cost.text = CostLine(c.m);
        }

        // ======================= наборы =======================
        void SaveSet()
        {
            var s = string.Join(";", M.All.Select(m => (m.On ? "1" : "0") + "," + string.Join(",", m.Ps.Select(p => p.Val.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture))))); PlayerPrefs.SetString("abyss_set", s); PlayerPrefs.Save(); shell.Toast(Loc.S("Набор методов и параметров сохранён", "Methods and parameters saved"), Theme.Good, 2);
        }
        void LoadSet()
        {
            var s = PlayerPrefs.GetString("abyss_set", ""); if (s == "") { shell.Toast(Loc.S("Сохранённого набора пока нет", "No saved set yet"), Theme.Warn, 2); return; }
            var a = s.Split(';'); for (int i = 0; i < a.Length && i < M.All.Count; i++) { var v = a[i].Split(','); M.All[i].On = v[0] == "1"; for (int k = 0; k < M.All[i].Ps.Length && k + 1 < v.Length; k++) if (float.TryParse(v[k + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f)) M.All[i].Ps[k].Val = Mathf.Clamp(f, M.All[i].Ps[k].Min, M.All[i].Ps[k].Max); }
            g.Reef.BakeField(); g.ApplyAll(); Fill(); shell.Toast(Loc.S("Набор загружен", "Set loaded"), Theme.Good, 2);
        }

        // ======================= окна =======================
        public void ShowTheory(Method m)
        {
            var body = shell.Modal($"{m.Id}. {Loc.Tr(m.Name)}", 980, 600); var sr = UI.Scroll(body, out var c); sr.RT().Fill(); UI.VStack(c, 4, 10);
            void Sec(string h, string t, Color col) { UI.Header(c, h, col); UI.Label(c, t, 17, Theme.Text, TextAnchor.UpperLeft); }
            Sec(P("Проблема", "Problem"), m.Problem, Theme.Bad); Sec(P("Решение", "Solution"), m.Solution, Theme.Good); Sec(P("Цена и ограничения", "Cost and limits"), m.Tradeoff, Theme.Warn);
            UI.Header(c, P("Сложность", "Complexity"), shell.Accent); UI.Label(c, m.Complexity, 20, shell.Accent).Size(30);
            UI.Header(c, P("Ключевой фрагмент кода", "Key code fragment"), shell.Accent); var box = UI.Panel(c, Theme.Bg, 10, "Code"); UI.VStack(box, 14, 0); UI.FitHeight(box); var t = UI.Label(box.transform, m.Code, 15, new Color(0.75f, 0.9f, 1f), TextAnchor.UpperLeft); t.font = UI.Mono; t.supportRichText = false;
            if (m.LastAB != "") Sec(P("Ваш последний A/B-тест", "Your last A/B test"), m.LastAB, shell.Accent);
        }

        void ShowMeasures()
        {
            var body = shell.Modal(P("Мои замеры", "My results"), 1300, 620); var sr = UI.Scroll(body, out var c); sr.RT().Fill(); UI.VStack(c, 0, 8);
            var rows = g.Measures.Select(m => new[] { m.name, m.avgFps.ToString("0"), m.avgMs.ToString("0.0"), m.p95Ms.ToString("0.0"), m.gpuMs.ToString("0.0"), m.gcKBPerFrame.ToString("0.0"), m.batches.ToString("0"), m.tris.ToString("0") }).ToList();
            if (rows.Count == 0) rows.Add(new[] { Loc.S("Замеров нет. Нажмите P", "No results. Press P"), "", "", "", "", "", "", "" });
            UI.Table(c, new[] { P("Набор", "Set"), "FPS", P("Кадр, мс", "Frame, ms"), "p95", "GPU", P("Мусор, КБ", "Garbage, KB"), "Batches", P("Треуг.", "Tris") }, rows, new[] { 3.4f, 0.8f, 1, 0.8f, 0.8f, 1.1f, 1, 1.2f });
        }

        // ======================= испытания =======================
        class Challenge { public string Name, Goal; public int Fish, MaxMethods; public Func<bool> Ok; public bool Done; }
        static float gcAvg; Challenge[] chs; Challenge active; float hold, nextCheck; Text chText; GameObject chPanel;
        Challenge[] Chs => chs ??= new[]
        {
            new Challenge { Name = P("Спасти кадр", "Save the frame"), Goal = P("1500 рыб, не менее 60 FPS, не более 5 методов", "1500 fish, at least 60 FPS, at most 5 methods"), Fish = 1500, MaxMethods = 5, Ok = () => PerfStats.I.Fps >= 60 },
            new Challenge { Name = P("Чистая память", "Clean memory"), Goal = P("1500 рыб, в среднем меньше 2 КБ мусора за кадр, не более 6 методов", "1500 fish, under 2 KB of garbage per frame on average, at most 6 methods"), Fish = 1500, MaxMethods = 6, Ok = () => gcAvg < 2048 },
            new Challenge { Name = P("Большая миграция", "Great migration"), Goal = P("12 000 рыб, не менее 60 FPS, методов сколько угодно", "12,000 fish, at least 60 FPS, any number of methods"), Fish = 12000, MaxMethods = M.All.Count, Ok = () => PerfStats.I.Fps >= 60 },
        };

        public void ShowChallenges()
        {
            var body = shell.Modal(P("Испытания", "Challenges"), 900, 520); UI.VStack(body, 0, 12);
            UI.Label(body, P("Все методы выключаются. Соберите набор, который выполняет условие 3 секунды подряд.", "All methods turn off. Build a set that meets the goal for 3 seconds in a row."), 16, Theme.TextDim);
            foreach (var ch in Chs)
            {
                var cc = ch; var p = UI.Panel(body, Theme.PanelLight.WithA(0.5f), 12, "Ch"); p.Size(92); var h = UI.HStack(p, 14, 12); h.childForceExpandHeight = false;
                UI.Label(p.transform, $"<b>{(ch.Done ? "✓ " : "")}{Loc.Tr(ch.Name)}</b>\n<size=15><color=#{Theme.Hex(Theme.TextDim)}>{Loc.Tr(ch.Goal)}</color></size>", 19).Size(60, -1, 1);
                UI.Btn(p.transform, P("Начать", "Start"), () => { shell.CloseTopModal(); StartChallenge(cc); }, shell.Accent.WithA(0.4f), 16, 44).Size(44, 130);
            }
        }

        void StartChallenge(Challenge ch)
        {
            active = ch; hold = 0; Load.Fish.Val = ch.Fish; g.SetAll(false, false); g.Restart(); Fill();
            if (!chPanel) { var p = UI.Panel(shell.Content, Theme.Bg.WithA(0.93f), 12, "Challenge"); p.RT().At(new Vector2(0.5f, 1), new Vector2(66, -104), new Vector2(664, 44), new Vector2(0.5f, 1)); chText = UI.Label(p.transform, "", 15, Theme.Text, TextAnchor.MiddleCenter); chText.RT().Fill(10, 0, 50, 0); UI.Btn(p.transform, "✕", () => { active = null; chPanel.SetActive(false); }, Theme.PanelLight, 14, 30).RT().At(new Vector2(1, 0.5f), new Vector2(-8, 0), new Vector2(34, 30), new Vector2(1, 0.5f)); chPanel = p.gameObject; }
            chPanel.SetActive(true);
        }

        void TickChallenge()
        {
            gcAvg = Mathf.Lerp(gcAvg, PerfStats.I.GcAllocFrame, 1 - Mathf.Exp(-3 * Time.unscaledDeltaTime));      // среднее: разовое обновление текста не сбивает отсчёт
            if (active == null) return; bool ok = active.Ok() && M.CountOn <= active.MaxMethods && !g.Busy; hold = ok ? hold + Time.unscaledDeltaTime : 0;
            if (Time.unscaledTime > nextCheck) { nextCheck = Time.unscaledTime + 0.2f; chText.text = $"<b>{Loc.Tr(active.Name)}</b>: {Loc.Tr(active.Goal)}   <color=#{Theme.Hex(ok ? Theme.Good : Theme.Bad)}>{M.CountOn}/{active.MaxMethods} · {hold:0.0} / 3 {Loc.S("с", "s")}</color>"; }
            if (hold >= 3) { active.Done = true; shell.Complete(6); shell.Toast(Loc.S("Испытание пройдено: ", "Challenge passed: ") + Loc.Tr(active.Name), Theme.Good, 5); Sfx.Play("success"); active = null; chPanel.SetActive(false); }
        }
    }

    public class Hover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Action On, Off; public void OnPointerEnter(PointerEventData e) => On?.Invoke(); public void OnPointerExit(PointerEventData e) => Off?.Invoke();
    }
}
