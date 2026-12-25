using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Labs.Common
{
    /// <summary>Мини-фреймворк для построения интерфейса из кода (UGUI).</summary>
    public static class UI
    {
        static Font font, bold, display;
        static Font LoadFont(string res, string[] osFallback, int size)
        {
            Font f = null;
            try { f = Resources.Load<Font>(res); } catch { }
            if (f == null) { try { f = Font.CreateDynamicFontFromOSFont(osFallback, size); } catch { } }
            if (f == null) f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return f;
        }
        /// <summary>Основной шрифт интерфейса — Exo 2 Medium (SIL OFL), кириллица + латиница.</summary>
        public static Font Font => font != null ? font : (font = LoadFont("Fonts/Exo2-Medium", new[] { "Bahnschrift", "Segoe UI", "Arial" }, 18));
        /// <summary>Жирное начертание — Exo 2 Bold.</summary>
        public static Font Bold => bold != null ? bold : (bold = LoadFont("Fonts/Exo2-Bold", new[] { "Bahnschrift", "Segoe UI", "Arial" }, 18));
        /// <summary>Заголовки — Russo One (SIL OFL).</summary>
        public static Font Display => display != null ? display : (display = LoadFont("Fonts/RussoOne-Regular", new[] { "Bahnschrift", "Segoe UI", "Arial" }, 24));
        static Font mono;
        public static Font Mono
        {
            get
            {
                if (mono == null)
                {
                    try { mono = Font.CreateDynamicFontFromOSFont(new[] { "Cascadia Mono", "Cascadia Code", "Consolas", "Courier New" }, 16); } catch { }
                    if (mono == null) mono = Font;
                }
                return mono;
            }
        }

        public static Canvas CreateCanvas(string name, int order = 0)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.6f;
            if (EventSystem.current == null && UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            return c;
        }

        public static RectTransform Make(string name, Component parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent.transform, false);
            return rt;
        }

        // ---------- позиционирование ----------
        public static RectTransform Fill(this RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }
        public static RectTransform At(this RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }
        public static RectTransform Stretch(this RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }
        public static RectTransform RT(this Component c) => (RectTransform)c.transform;
        public static T GetOrAdd<T>(this GameObject go) where T : Component { var c = go.GetComponent<T>(); return c ? c : go.AddComponent<T>(); }

        // ---------- базовые элементы ----------
        public static Image Panel(Component parent, Color c, int radius = 14, string name = "Panel")
        {
            var rt = Make(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            if (radius > 0) { img.sprite = Gfx.Rounded(radius); img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 1f; }
            return img;
        }

        public static Image Img(Component parent, Sprite s, Color c, string name = "Img")
        {
            var rt = Make(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s; img.color = c; img.raycastTarget = false;
            return img;
        }

        public static Text Label(Component parent, string text, int size = 18, Color? color = null, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal, string name = "Label")
        {
            var rt = Make(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            // начертание выбирается реальным шрифтом, а не «искусственным» жирным
            if (style == FontStyle.Bold) { t.font = size >= 22 ? Display : Bold; style = FontStyle.Normal; }
            else t.font = Font;
            t.text = text; t.fontSize = size; t.color = color ?? Theme.Text;
            t.alignment = anchor; t.fontStyle = style; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            rt.gameObject.AddComponent<LocText>();
            return t;
        }

        public static VerticalLayoutGroup VStack(Component c, int pad = 12, float spacing = 8, bool expandW = true)
        {
            var v = c.gameObject.GetOrAdd<VerticalLayoutGroup>();
            v.padding = new RectOffset(pad, pad, pad, pad);
            v.spacing = spacing;
            v.childControlHeight = true; v.childControlWidth = true;
            v.childForceExpandHeight = false; v.childForceExpandWidth = expandW;
            return v;
        }

        public static HorizontalLayoutGroup HStack(Component c, int pad = 0, float spacing = 8)
        {
            var h = c.gameObject.GetOrAdd<HorizontalLayoutGroup>();
            h.padding = new RectOffset(pad, pad, pad, pad);
            h.spacing = spacing;
            h.childControlHeight = true; h.childControlWidth = true;
            h.childForceExpandHeight = true; h.childForceExpandWidth = false;
            h.childAlignment = TextAnchor.MiddleLeft;
            return h;
        }

        public static T Size<T>(this T c, float h = -1, float w = -1, float flexW = -1, float flexH = -1) where T : Component
        {
            var le = c.gameObject.GetOrAdd<LayoutElement>();
            if (h >= 0) { le.preferredHeight = h; le.minHeight = h; }
            if (w >= 0) { le.preferredWidth = w; le.minWidth = w; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return c;
        }

        public static ContentSizeFitter FitHeight(Component c)
        {
            var f = c.gameObject.GetOrAdd<ContentSizeFitter>();
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return f;
        }

        public static RectTransform Spacer(Component parent, float h = 8)
        {
            var rt = Make("Spacer", parent);
            rt.Size(h);
            return rt;
        }

        public static Image Divider(Component parent)
        {
            var img = Panel(parent, Theme.Stroke, 0, "Divider");
            img.raycastTarget = false;
            img.Size(1);
            return img;
        }

        /// <summary>Заголовок секции с акцентной полоской.</summary>
        public static RectTransform Header(Component parent, string text, Color accent, int size = 15)
        {
            var row = Make("Header", parent);
            HStack(row, 0, 8).childForceExpandHeight = false;
            row.Size(26);
            var bar = Panel(row, accent, 3, "Bar"); bar.Size(16, 4);
            var l = Label(row, text, size, Theme.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);
            l.font = Display;
            l.GetComponent<LocText>().SetUpper();
            l.Size(26, -1, 1);
            return row;
        }

        // ---------- кнопка ----------
        public static Button Btn(Component parent, string label, Action onClick, Color? bg = null, int fontSize = 17, float h = 40)
        {
            var img = Panel(parent, bg ?? Theme.PanelLight, 10, "Btn:" + label);
            var b = img.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            var fx = img.gameObject.AddComponent<ButtonFx>();
            fx.baseColor = img.color;
            var t = Label(img.transform, label, fontSize, Theme.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.RT().Fill(10, 0, 10, 0);
            fx.label = t;
            b.onClick.AddListener(() => { Sfx.Play("click"); onClick?.Invoke(); });
            img.Size(h);
            return b;
        }

        public static void SetBtnColor(Button b, Color c)
        {
            var fx = b.GetComponent<ButtonFx>();
            if (fx) fx.baseColor = c;
            b.targetGraphic.color = c;
        }

        public static void SetBtnText(Button b, string text)
        {
            var fx = b.GetComponent<ButtonFx>();
            if (fx && fx.label) fx.label.text = text;
        }

        // ---------- переключатель ----------
        public static PillToggle Toggle(Component parent, string label, bool on, Action<bool> changed, Color accent, string sub = null)
        {
            var bg = Panel(parent, Theme.PanelLight.WithA(0.55f), 10, "Toggle:" + label);
            var tg = bg.gameObject.AddComponent<PillToggle>();
            tg.accent = accent;
            tg.bg = bg;
            var lab = Label(bg.transform, sub == null ? label : $"{label}\n<size=12><color=#{Theme.Hex(Theme.TextDim)}>{sub}</color></size>", 16, Theme.Text);
            lab.RT().Fill(14, 4, 78, 4);
            tg.label = lab;
            var track = Panel(bg.transform, Theme.Bg, 14, "Track");
            track.RT().At(new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(52, 28), new Vector2(1, 0.5f));
            var knob = Img(track.transform, Gfx.Circle, Color.white, "Knob");
            knob.RT().At(new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(22, 22), new Vector2(0.5f, 0.5f));
            tg.track = track; tg.knob = knob.RT();
            tg.onChanged = changed;
            tg.SetSilently(on);
            bg.Size(sub == null ? 46 : 68);
            return tg;
        }

        // ---------- сегментированный выбор ----------
        public static Segmented Segment(Component parent, string[] options, int selected, Action<int> changed, Color accent, float h = 36, int fontSize = 15)
        {
            var bg = Panel(parent, Theme.Bg, 10, "Segmented");
            var hs = HStack(bg, 3, 3);
            hs.childForceExpandWidth = true;
            var seg = bg.gameObject.AddComponent<Segmented>();
            seg.accent = accent;
            seg.onChanged = changed;
            for (int i = 0; i < options.Length; i++)
            {
                int idx = i;
                var b = Btn(bg.transform, options[i], () => seg.Select(idx, true), Theme.PanelLight.WithA(0f), fontSize, h - 6);
                b.Size(h - 6, -1, 1);
                seg.buttons.Add(b);
            }
            seg.Select(selected, false);
            bg.Size(h);
            return seg;
        }

        // ---------- слайдер ----------
        public static Slider Slider(Component parent, string label, float min, float max, float value, Action<float> changed, Func<float, string> fmt, Color accent, bool whole = false)
        {
            var root = Make("Slider:" + label, parent);
            root.Size(52);
            var lab = Label(root, label, 15, Theme.TextDim);
            lab.RT().Stretch(new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(2, -22), new Vector2(0, 0));
            var val = Label(root, fmt(value), 15, Theme.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            val.RT().Stretch(new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -22), new Vector2(-2, 0));

            var sRT = Make("S", root);
            sRT.Stretch(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 4), new Vector2(0, 24));
            var s = sRT.gameObject.AddComponent<Slider>();
            var track = Panel(sRT, Theme.Bg, 6, "Track"); track.RT().Stretch(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -4), new Vector2(0, 4));
            var fillArea = Make("FillArea", sRT); fillArea.Stretch(new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -4), new Vector2(0, 4));
            var fill = Panel(fillArea, accent, 6, "Fill"); fill.RT().Fill();
            var handleArea = Make("HandleArea", sRT); handleArea.Fill(9, 0, 9, 0);
            var handle = Img(handleArea, Gfx.Circle, Color.white, "Handle"); handle.raycastTarget = true;
            handle.RT().sizeDelta = new Vector2(18, -2);
            s.fillRect = fill.RT(); s.handleRect = handle.RT(); s.targetGraphic = handle;
            s.minValue = min; s.maxValue = max; s.wholeNumbers = whole; s.value = value;
            s.onValueChanged.AddListener(v => { val.text = fmt(v); changed?.Invoke(v); });
            return s;
        }

        // ---------- прокрутка ----------
        public static ScrollRect Scroll(Component parent, out RectTransform content)
        {
            var vp = Make("Viewport", parent);
            var sr = vp.gameObject.AddComponent<ScrollRect>();
            vp.gameObject.AddComponent<RectMask2D>();
            var img = vp.gameObject.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0.001f);
            content = Make("Content", vp);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            FitHeight(content);
            sr.content = content; sr.viewport = vp; sr.horizontal = false; sr.scrollSensitivity = 30; sr.movementType = ScrollRect.MovementType.Clamped;
            return sr;
        }

        /// <summary>Горизонтальная диаграмма для результатов.</summary>
        public static RectTransform BarChart(Component parent, string title, IList<(string label, float value, Color color)> rows, Func<float, string> fmt, bool lowerIsBetter)
        {
            var box = Panel(parent, Theme.PanelLight.WithA(0.45f), 10, "Chart");
            VStack(box, 12, 6);
            FitHeight(box);
            Label(box.transform, title, 16, Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold).Size(24);
            float max = 0.0001f;
            foreach (var r in rows) max = Mathf.Max(max, r.value);
            float best = lowerIsBetter ? float.MaxValue : float.MinValue;
            foreach (var r in rows) best = lowerIsBetter ? Mathf.Min(best, r.value) : Mathf.Max(best, r.value);
            foreach (var r in rows)
            {
                var row = Make("Row", box.transform); row.Size(24);
                var lab = Label(row, r.label, 14, Theme.TextDim, TextAnchor.MiddleRight);
                lab.RT().Stretch(Vector2.zero, new Vector2(0.34f, 1), Vector2.zero, new Vector2(-8, 0));
                var track = Panel(row, Theme.Bg, 5, "Track"); track.RT().Stretch(new Vector2(0.34f, 0.15f), new Vector2(0.84f, 0.85f), Vector2.zero, Vector2.zero);
                var bar = Panel(track.transform, r.color, 5, "Bar");
                bar.RT().Stretch(Vector2.zero, new Vector2(Mathf.Clamp(r.value / max, 0.015f, 1f), 1), Vector2.zero, Vector2.zero);
                bar.gameObject.AddComponent<GrowIn>();
                bool isBest = Mathf.Approximately(r.value, best);
                var v = Label(row, fmt(r.value) + (isBest ? "  ★" : ""), 14, isBest ? Theme.Good : Theme.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                v.RT().Stretch(new Vector2(0.85f, 0), Vector2.one, Vector2.zero, Vector2.zero);
            }
            return box.RT();
        }

        /// <summary>Простая таблица.</summary>
        public static RectTransform Table(Component parent, string[] header, List<string[]> rows, float[] widths = null, int fontSize = 14)
        {
            var box = Panel(parent, Theme.PanelLight.WithA(0.45f), 10, "Table");
            VStack(box, 10, 2);
            FitHeight(box);
            void Row(string[] cells, bool head, int index)
            {
                var r = Panel(box.transform, head ? Theme.Bg : (index % 2 == 0 ? Theme.PanelLight.WithA(0.25f) : new Color(0, 0, 0, 0)), 6, "Row");
                var h = HStack(r, 0, 4);
                h.padding = new RectOffset(8, 8, 2, 2);
                r.Size(head ? 30 : 26);
                for (int i = 0; i < cells.Length; i++)
                {
                    var t = Label(r.transform, cells[i], fontSize, head ? Theme.Accent : Theme.Text, i == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, head ? FontStyle.Bold : FontStyle.Normal);
                    float w = widths != null && i < widths.Length ? widths[i] : 1;
                    t.Size(-1, 10, w);
                }
            }
            Row(header, true, 0);
            for (int i = 0; i < rows.Count; i++) Row(rows[i], false, i);
            return box.RT();
        }
    }

    /// <summary>Анимация наведения/нажатия для кнопок.</summary>
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Color baseColor;
        public Text label;
        Image img;
        bool hover, down;
        float k;
        void Awake() { img = GetComponent<Image>(); }
        public void OnPointerEnter(PointerEventData e) { hover = true; Sfx.Play("hover", 0.6f); }
        public void OnPointerExit(PointerEventData e) { hover = false; down = false; }
        public void OnPointerDown(PointerEventData e) { down = true; }
        public void OnPointerUp(PointerEventData e) { down = false; }
        void Update()
        {
            k = Mathf.MoveTowards(k, hover ? 1 : 0, Time.unscaledDeltaTime * 8);
            var hc = baseColor.a < 0.1f ? new Color(1, 1, 1, 0.08f) : Color.Lerp(baseColor, Color.white, 0.12f);
            img.color = Color.Lerp(baseColor, hc, k);
            float s = down ? 0.96f : 1f + 0.015f * k;
            transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(s, s, 1), Time.unscaledDeltaTime * 20);
        }
    }

    /// <summary>Переключатель-«таблетка».</summary>
    public class PillToggle : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public Color accent;
        public Image bg, track;
        public RectTransform knob;
        public Text label;
        public Action<bool> onChanged;
        public bool IsOn { get; private set; }
        float k; bool hover;

        public void SetSilently(bool on) { IsOn = on; k = on ? 1 : 0; Apply(); }
        public void Set(bool on, bool notify = true) { if (IsOn == on) return; IsOn = on; if (notify) onChanged?.Invoke(on); }
        public void OnPointerClick(PointerEventData e) { Sfx.Play("toggle"); IsOn = !IsOn; onChanged?.Invoke(IsOn); }
        public void OnPointerEnter(PointerEventData e) { hover = true; }
        public void OnPointerExit(PointerEventData e) { hover = false; }
        void Update()
        {
            k = Mathf.MoveTowards(k, IsOn ? 1 : 0, Time.unscaledDeltaTime * 7);
            Apply();
        }
        void Apply()
        {
            float e = k * k * (3 - 2 * k);
            if (knob) knob.anchoredPosition = new Vector2(Mathf.Lerp(14, 38, e), 0);
            if (track) track.color = Color.Lerp(Theme.Bg, accent, e);
            if (bg) bg.color = Color.Lerp(Theme.PanelLight.WithA(hover ? 0.8f : 0.55f), accent.WithA(0.18f), e * 0.8f);
        }
    }

    public class Segmented : MonoBehaviour
    {
        public Color accent;
        public List<Button> buttons = new List<Button>();
        public Action<int> onChanged;
        public int Selected { get; private set; } = -1;
        public void Select(int i, bool notify)
        {
            Selected = i;
            for (int b = 0; b < buttons.Count; b++)
                UI.SetBtnColor(buttons[b], b == i ? accent.WithA(0.85f) : Theme.PanelLight.WithA(0f));
            if (notify) onChanged?.Invoke(i);
        }
    }

    /// <summary>Плавное «вырастание» элемента при появлении.</summary>
    public class GrowIn : MonoBehaviour
    {
        float t;
        Vector3 target;
        void OnEnable() { t = 0; target = Vector3.one; transform.localScale = new Vector3(0, 1, 1); }
        void Update()
        {
            t += Time.unscaledDeltaTime * 2.5f;
            float e = 1 - Mathf.Pow(1 - Mathf.Clamp01(t), 3);
            transform.localScale = new Vector3(e, 1, 1);
            if (t >= 1) enabled = false;
        }
    }

    /// <summary>Появление панелей: прозрачность + сдвиг.</summary>
    public class FadeIn : MonoBehaviour
    {
        public float delay;
        public Vector2 from = new Vector2(0, -20);
        CanvasGroup cg; RectTransform rt; Vector2 target; float t;
        void Start()
        {
            cg = gameObject.GetOrAdd<CanvasGroup>();
            rt = (RectTransform)transform; target = rt.anchoredPosition;
            cg.alpha = 0; if (from != Vector2.zero) rt.anchoredPosition = target + from;
        }
        void Update()
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((t - delay) * 4f);
            float e = 1 - Mathf.Pow(1 - k, 3);
            cg.alpha = e;
            if (from != Vector2.zero) rt.anchoredPosition = target + from * (1 - e);
            if (k >= 1) enabled = false;
        }
    }
}
