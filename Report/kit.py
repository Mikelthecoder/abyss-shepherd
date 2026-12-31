# -*- coding: utf-8 -*-
"""Оформление пояснительной записки: A4, Times New Roman 14, интервал 1,5, поля 30/10/20/20 мм."""
import os, re
from docx import Document
from docx.shared import Pt, Cm, Mm, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH as AL, WD_BREAK, WD_COLOR_INDEX, WD_TAB_ALIGNMENT
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.section import WD_SECTION
from docx.oxml.ns import qn
from docx.oxml import OxmlElement
FONT, MONO = "Times New Roman", "Consolas"
def E(tag, **kw):
    e = OxmlElement(tag)
    for k, v in kw.items(): e.set(qn("w:" + k), str(v))
    return e

class Doc:
    def __init__(s):
        s.d = Document(); s.fig = s.tab = 0; s.lst = 0
        sec = s.d.sections[0]; s.page(sec)
        st = s.d.styles["Normal"]; st.font.name = FONT; st.font.size = Pt(14); st.element.rPr.rFonts.set(qn("w:eastAsia"), FONT)
        st.paragraph_format.space_after = Pt(0); st.paragraph_format.space_before = Pt(0)
        for i, (sz, b, a) in enumerate(((14, 0, 12), (14, 10, 6)), 1):
            h = s.d.styles[f"Heading {i}"]; h.font.name = FONT; h.font.size = Pt(sz); h.font.bold = True; h.font.italic = False; h.font.color.rgb = RGBColor(0, 0, 0)
            rf = h.element.rPr.rFonts
            for k in list(rf.attrib): del rf.attrib[k]
            for k in ("ascii", "hAnsi", "eastAsia", "cs"): rf.set(qn("w:" + k), FONT)
            pf = h.paragraph_format; pf.space_before = Pt(b); pf.space_after = Pt(a); pf.alignment = AL.CENTER; pf.line_spacing = 1.5 if i == 1 else 1.15; pf.keep_with_next = True
        s.d.styles["Heading 1"].paragraph_format.page_break_before = True
        for i in (1, 2):
            t = s.d.styles.add_style(f"TOC {i}", 1); t.base_style = st; t.font.size = Pt(14); t.paragraph_format.line_spacing = 1.5; t.paragraph_format.left_indent = Mm(0 if i == 1 else 7); t.paragraph_format.tab_stops.add_tab_stop(Mm(170), WD_TAB_ALIGNMENT.RIGHT, 1)
    def page(s, sec):
        sec.page_width = Mm(210); sec.page_height = Mm(297); sec.left_margin = Mm(30); sec.right_margin = Mm(10); sec.top_margin = Mm(20); sec.bottom_margin = Mm(20); sec.footer_distance = Mm(10); sec.header_distance = Mm(10)
    def runs(s, p, text, size=14, bold=False, italic=False):
        text = re.sub(r"(\d) (мс|FPS|МБ|КБ|млн|м|с|%|раз|раза|рыб|рыбах)(?![а-яёa-z])", "\\1\u00a0\\2", text)
        for part in re.split(r"(\*\*[^*]+\*\*|`[^`]+`|==[^=]+==|<https?://[^>]+>)", text):
            if not part: continue
            r = None
            if part.startswith("<http"): s.link(p, part[1:-1], size); continue
            if part.startswith("**"): r = p.add_run(part[2:-2]); r.bold = True
            elif part.startswith("`"): r = p.add_run(part[1:-1]); r.font.name = MONO; r.font.size = Pt(size - 2); r._element.rPr.rFonts.set(qn("w:cs"), MONO); continue
            elif part.startswith("=="): r = p.add_run(part[2:-2]); r.font.highlight_color = WD_COLOR_INDEX.YELLOW
            else: r = p.add_run(part)
            r.font.size = Pt(size); r.bold = bold or r.bold; r.italic = italic
        return p
    def link(s, p, url, size):
        h = OxmlElement("w:hyperlink"); h.set(qn("r:id"), s.d.part.relate_to(url, "http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink", is_external=True))
        r = p.add_run(url); r.font.size = Pt(size); r.font.underline = True; r.font.color.rgb = RGBColor(0x05, 0x63, 0xC1); h.append(r._element); p._p.append(h)
    def p(s, text, size=14, align=AL.JUSTIFY, indent=12.5, sp=1.5, before=0, after=0, bold=False, italic=False, left=0):
        p = s.d.add_paragraph(); f = p.paragraph_format; f.first_line_indent = Mm(indent); f.left_indent = Mm(left); f.line_spacing = sp; f.space_before = Pt(before); f.space_after = Pt(after); p.alignment = align
        return s.runs(p, text, size, bold, italic)
    def items(s, xs, num=False):
        for i, x in enumerate(xs, 1): s.p((f"{i}) " if num else "– ") + x)
    def h1(s, t): return s.d.add_paragraph(t, style="Heading 1")
    def h2(s, t): return s.d.add_paragraph(t, style="Heading 2")
    def image(s, path, cap, w=165):
        s.fig += 1; p = s.d.add_paragraph(); p.alignment = AL.CENTER; p.paragraph_format.keep_with_next = True; p.paragraph_format.space_before = Pt(6)
        p.add_run().add_picture(path, width=Mm(w)); s.p(f"Рисунок {s.fig}. – {cap}", 12, AL.CENTER, 0, 1.0, 4, 10)
    def borders(s, t, color="000000"):
        b = E("w:tblBorders")
        for e in ("top", "left", "bottom", "right", "insideH", "insideV"): b.append(E("w:" + e, val="single", sz=4, color=color, space=0))
        t._tbl.tblPr.append(b); m = E("w:tblCellMar")
        for k, w in (("top", 20), ("left", 70), ("bottom", 20), ("right", 70)): m.append(E("w:" + k, w=w, type="dxa"))
        t._tbl.tblPr.append(m)
    def table(s, head, rows, cap, widths, size=11, left=(0,), boldrows=(), keep=False):
        s.tab += 1; c = s.p(f"Таблица {s.tab}. – {cap}", 12, AL.LEFT, 0, 1.0, 6, 3); c.paragraph_format.keep_with_next = True
        t = s.d.add_table(rows=1, cols=len(head)); t.alignment = WD_TABLE_ALIGNMENT.CENTER; t.autofit = False; s.borders(t)
        t.rows[0]._tr.get_or_add_trPr().append(E("w:tblHeader", val="true"))
        for k, r in enumerate([head] + rows):
            row = t.rows[0] if k == 0 else t.add_row(); row._tr.get_or_add_trPr().append(E("w:cantSplit", val="true"))
            for i, v in enumerate(r):
                cell = row.cells[i]; cell.width = Mm(170 * widths[i] / sum(widths)); cell.vertical_alignment = 1; q = cell.paragraphs[0]; q.alignment = AL.CENTER if k == 0 or i not in left else AL.LEFT; q.paragraph_format.line_spacing = 1.0
                if k < 3 or (keep and k < len(rows)): q.paragraph_format.keep_with_next = True
                s.runs(q, str(v), size, bold=k == 0 or (k - 1) in boldrows)
                if k == 0: cell._tc.get_or_add_tcPr().append(E("w:shd", val="clear", color="auto", fill="E8EEF6"))
        s.p("", 6, sp=1.0)
    def code(s, ch, text, cap, size=9):
        s.lst += 1; c = s.p(f"Листинг {s.lst}. – {cap}", 12, AL.LEFT, 0, 1.0, 6, 3); c.paragraph_format.keep_with_next = True
        t = s.d.add_table(rows=1, cols=1); t.alignment = WD_TABLE_ALIGNMENT.CENTER; s.borders(t, "999999"); t.rows[0]._tr.get_or_add_trPr().append(E("w:cantSplit", val="true")); q = t.rows[0].cells[0].paragraphs[0]; q.paragraph_format.line_spacing = 1.0
        ls = text.strip("\n").split("\n")
        for i, l in enumerate(ls):
            r = q.add_run(l); r.font.name = MONO; r.font.size = Pt(size); r._element.rPr.rFonts.set(qn("w:cs"), MONO)
            if i < len(ls) - 1: r.add_break()
        s.p("", 6, sp=1.0)
    def field(s, p, instr, txt=""):
        for kind in ("begin", None, "separate", "t", "end"):
            r = p.add_run()
            if kind is None: x = OxmlElement("w:instrText"); x.set(qn("xml:space"), "preserve"); x.text = instr; r._r.append(x)
            elif kind == "t": r.text = txt
            else: r._r.append(E("w:fldChar", fldCharType=kind))
    def toc(s):
        p = s.p("СОДЕРЖАНИЕ", align=AL.CENTER, indent=0, after=12, bold=True); q = s.d.add_paragraph(); s.field(q, 'TOC \\o "1-2" \\h \\z \\u', "Содержание"); return p
    def numbered_section(s):
        sec = s.d.add_section(WD_SECTION.NEW_PAGE); s.page(sec); sec.footer.is_linked_to_previous = False; p = sec.footer.paragraphs[0]; p.alignment = AL.CENTER; s.field(p, "PAGE", "3")
