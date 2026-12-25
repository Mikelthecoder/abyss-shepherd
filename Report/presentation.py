# -*- coding: utf-8 -*-
"""Презентация к защите: 9 слайдов, диаграммы и таблицы PowerPoint по данным Data/."""
import os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from data import *
from pptx import Presentation
from pptx.util import Inches as I, Pt
from pptx.dml.color import RGBColor
from pptx.enum.dml import MSO_THEME_COLOR as TC
from pptx.enum.text import PP_ALIGN as AL, MSO_ANCHOR as AN
from pptx.enum.shapes import MSO_SHAPE as SH
from pptx.enum.chart import XL_CHART_TYPE as CT, XL_LEGEND_POSITION as LP, XL_LABEL_POSITION as DP
from pptx.chart.data import CategoryChartData
from pptx.oxml.ns import qn
from lxml import etree
INK, BG, DEEP, PALE, TEAL, CORAL = TC.TEXT_1, TC.BACKGROUND_1, TC.TEXT_2, TC.BACKGROUND_2, TC.ACCENT_1, TC.ACCENT_2
P = Presentation(); P.slide_width, P.slide_height = I(13.333), I(7.5)
# тема: цвета и шрифт
part = next(r.target_part for r in P.slide_master.part.rels.values() if r.reltype.endswith("/theme")); th = part.blob.decode("utf-8")
for k, v in dict(dk1="14262F", lt1="FFFFFF", dk2="0A2A36", lt2="E8F1F2", accent1="0E7C7B", accent2="E4572E", accent3="7A8E96", accent4="C98A00", accent5="3D5A80", accent6="5FB49C").items(): th = re.sub(rf"<a:{k}>.*?</a:{k}>", f'<a:{k}><a:srgbClr val="{v}"/></a:{k}>', th, flags=re.S)
part._blob = th.encode("utf-8")
LT = P.slide_layouts[5]                                  # Title Only: положение и вид заголовка заданы в макете
for sh in list(LT.placeholders):
    if sh.placeholder_format.type != 1: sh._element.getparent().remove(sh._element)
t = LT.placeholders[0]; t.left, t.top, t.width, t.height = I(.6), I(.4), I(12.1), I(.85); t.text_frame.vertical_anchor = AN.MIDDLE
t.text_frame.margin_left = 0; bp = t._element.txBody; ls = bp.find(qn("a:lstStyle")); ls.append(etree.fromstring('<a:lvl1pPr xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main" algn="l"><a:defRPr sz="3400" b="1"><a:solidFill><a:schemeClr val="tx2"/></a:solidFill></a:defRPr></a:lvl1pPr>'))

def text(s, x, y, w, h, runs, size=16, color=INK, bold=False, al=AL.LEFT, an=AN.TOP, gap=6):
    b = s.shapes.add_textbox(I(x), I(y), I(w), I(h)); f = b.text_frame; f.word_wrap = True; f.vertical_anchor = an; f.margin_left = f.margin_right = f.margin_top = f.margin_bottom = 0
    for i, r in enumerate(runs if isinstance(runs, list) else [runs]):
        p = f.paragraphs[0] if i == 0 else f.add_paragraph(); p.alignment = al; p.space_after = Pt(gap)
        for q, piece in enumerate(r.split("**")):
            if piece: z = p.add_run(); z.text = piece; z.font.size = Pt(size); z.font.bold = bold or q % 2 == 1; z.font.color.theme_color = color
    return b
def card(s, x, y, w, h, color=PALE):
    c = s.shapes.add_shape(SH.ROUNDED_RECTANGLE, I(x), I(y), I(w), I(h)); c.adjustments[0] = min(.12, .12 / h); c.fill.solid(); c.fill.fore_color.theme_color = color; c.line.fill.background(); c.shadow.inherit = False; return c
def slide(title, notes, dark=False):
    s = P.slides.add_slide(LT); s.shapes.title.text = title; s.notes_slide.notes_text_frame.text = notes
    if dark:
        s.background.fill.solid(); s.background.fill.fore_color.theme_color = DEEP
        for r in s.shapes.title.text_frame.paragraphs[0].runs: r.font.color.theme_color = BG
    if len(P.slides) > 1: text(s, 12.2, 7.02, .55, .3, str(len(P.slides)), 11, BG if dark else TC.ACCENT_3, al=AL.RIGHT)
    return s
def picture(s, f, x, y, w, alt, crop=None):
    p = s.shapes.add_picture(f, I(x), I(y), I(w)); p._element.nvPicPr.cNvPr.set("descr", alt); return p
def style(ch, size=12, legend=False):
    ch.font.size = Pt(size); ch.font.color.theme_color = INK; ch.has_legend = legend
    if legend: ch.legend.position = LP.TOP; ch.legend.include_in_layout = False
def bars(s, x, y, w, h, cats, series, kind=CT.BAR_CLUSTERED, fmt="0.0", colors=(TEAL,), title=None, gap=45, legend=False, points=None):
    cd = CategoryChartData(); cd.categories = cats
    for nm, v in series: cd.add_series(nm, v)
    ch = s.shapes.add_chart(kind, I(x), I(y), I(w), I(h), cd).chart; style(ch, 12, legend); ch.has_title = bool(title)
    if title: ch.chart_title.text_frame.text = title; r = ch.chart_title.text_frame.paragraphs[0].runs[0]; r.font.size = Pt(14); r.font.bold = True; r.font.name = "+mn-lt"; r.font.color.theme_color = INK
    pl = ch.plots[0]; pl.gap_width = gap; pl.has_data_labels = True; pl.data_labels.number_format = fmt; pl.data_labels.number_format_is_linked = False; pl.data_labels.font.size = Pt(12)
    pl.data_labels.position = DP.OUTSIDE_END
    va = ch.value_axis; va.visible = False; va.has_major_gridlines = False; va.minimum_scale = 0; ca = ch.category_axis; ca.format.line.color.theme_color = TC.ACCENT_3; ca.tick_labels.font.size = Pt(12); ca.has_major_gridlines = False
    from pptx.enum.chart import XL_TICK_MARK as TM; ca.major_tick_mark = TM.NONE
    if kind == CT.BAR_CLUSTERED: ca.reverse_order = True
    for se, c in zip(pl.series, colors): se.format.fill.solid(); se.format.fill.fore_color.theme_color = c
    for i, c in (points or {}).items(): q = pl.series[0].points[i].format.fill; q.solid(); q.fore_color.theme_color = c
    return ch
def table(s, x, y, w, cols, rows_, size=14, rh=.42):
    tb = s.shapes.add_table(len(rows_), len(cols), I(x), I(y), I(w), I(rh * len(rows_))).table
    for j, c in enumerate(cols): tb.columns[j].width = I(w * c / sum(cols))
    for i, r in enumerate(rows_):
        tb.rows[i].height = I(rh)
        for j, v in enumerate(r):
            c = tb.cell(i, j); c.margin_top = c.margin_bottom = I(.03); c.margin_left = c.margin_right = I(.1); c.vertical_anchor = AN.MIDDLE; c.fill.solid(); c.fill.fore_color.theme_color = DEEP if i == 0 else (PALE if i % 2 == 0 else BG)
            p = c.text_frame.paragraphs[0]; p.alignment = AL.LEFT if j == 0 or cols[j] > 3 else AL.CENTER; z = p.add_run(); z.text = v; z.font.size = Pt(size); z.font.bold = i == 0 or j == 0; z.font.color.theme_color = BG if i == 0 else INK
    return tb
S = lambda k: next(r for r in SUM if r[0].startswith(k)); sec = lambda v: n(v / 1000, 2)

# 1
s = slide("Abyss Shepherd: комплексная оптимизация игры на Unity", "Здравствуйте! Меня зовут Маказа Эдмайр Тариро, группа 231-337. Тема курсового проекта: комплексная оптимизация производительности трёхмерной игры Abyss Shepherd с крупным косяком рыб. Это трек А, собственный проект.", True)
t = s.shapes.title; t.left, t.top, t.width, t.height = I(.6), I(1.55), I(5.6), I(2.6); t.text_frame.paragraphs[0].runs[0].font.size = Pt(40); t.text_frame.word_wrap = True
text(s, .6, 4.5, 5.6, 1.6, ["Курсовой проект по дисциплине «Методы оптимизации игровых проектов»", "**Маказа Эдмайр Тариро**, группа 231-337", "Московский Политех, 2026"], 18, BG)
picture(s, os.path.join(HERE, "fig", "q1.png"), 6.75, 1.55, 6.0, "Кадр игры: манта ведёт косяк рыб")
# 2
s = slide(f"Проблема: исходная версия работает при {n(RB['fps'],0)} FPS", f"Манта ведёт косяк из 1500 рыб между источниками и защищает его от акул. В исходной версии кадр занимает {n(RB['ms'])} мс при бюджете 16,7. Почти всё это время занят главный поток процессора. Игра также долго запускается и расходует много памяти. Показатели сняты на релизной сборке, {N_RUN} проходов маршрута и {N_START} запусков.")
for i, (v, l) in enumerate([(f"{n(RB['ms'],0)} мс", "время кадра при бюджете 16,7 мс"), (n(RB['batches'], 0), "пакетов отрисовки в кадре"), (f"{n(DB['gc_kb_frame'],0)} КБ", "мусора за каждый кадр"), (f"{n(RB['peak_private_mb'],0)} МБ", "пик памяти процесса"), (f"{sec(SB['ready_ms'])} с", "от запуска до начала игры"), (f"{n(SIZE_B,0)} МБ", "размер сборки")]):
    X, Y = .6 + (i % 2) * 2.95, 1.6 + (i // 2) * 1.75; card(s, X, Y, 2.7, 1.5); text(s, X + .2, Y + .17, 2.4, .65, v, 30, CORAL, True); text(s, X + .2, Y + .86, 2.35, .55, l, 14)
picture(s, os.path.join(DATA, "Before", "01_base.png"), 6.75, 1.6, 6.0, "Исходная версия игры"); text(s, 6.75, 5.15, 6.0, 1.4, ["1500 рыб, 6 акул, 450 кораллов, 160 водорослей, 14 источников света", f"Релизная сборка, RX 580, 1600×900, среднее по {N_RUN} проходам и {N_START} запускам"], 14)
# 3
two = (RB["sim_ms"] + RB["obstacles_ms"]) / RB["cpu_work_ms"] * 100; names = [("Косяк", "sim_ms"), ("Препятствия", "obstacles_ms"), ("Водоросли", "kelp_ms"), ("Акулы", "ai_ms"), ("Радар", "hud_ms"), ("Рыбы: отрисовка", "fishdraw_ms"), ("Пузыри", "effects_ms")]
s = slide(f"Узкое место: две задачи занимают {n(two,0)} % времени", "Маркеры профилировщика показали, что главный поток тратит время на перебор пар рыб и на запросы к физике. Для каждого из пяти направлений найдена своя причина потерь.")
bars(s, .6, 1.5, 6.4, 5.3, [a for a, _ in names] + ["Движок"], [("мс", [round(RB[k], 2) for _, k in names] + [round(RB["cpu_work_ms"] - sum(RB[k] for _, k in names), 2)])], colors=(TC.ACCENT_3,), points={0: CORAL, 1: CORAL}, title="Главный поток до оптимизации, мс")
for i, (h, b) in enumerate([("Процессор", "2,25 млн проверок пар рыб и запрос OverlapSphere на каждую рыбу"), ("Рендеринг", f"{n(RB['setpass'],0)} смен состояния на {n(RB['batches'],0)} пакетов: у каждого объекта свой материал"), ("Память", "шесть текстур RGBA32 с копиями занимают 240 МБ"), ("Загрузка", f"всё создаётся в одном кадре длиной {n(SB['longest_ms']/1000,1)}\u00a0с"), ("Сборка", "текстуры без сжатия и неиспользуемые библиотеки")]):
    Y = 1.5 + i * 1.07; card(s, 7.4, Y, 5.35, .93); text(s, 7.6, Y, 1.5, .93, h, 16, TEAL, True, an=AN.MIDDLE, gap=0); text(s, 9.15, Y, 3.45, .93, b, 14, an=AN.MIDDLE, gap=0)
# 4
s = slide("План: пять направлений и измеримые цели", "Для каждой причины выбран метод и задано целевое значение. Всего 18 методов. Метод 14, адаптивное качество, в сравнениях не участвует: он сам меняет настройки.")
table(s, .6, 1.6, 12.15, [2.6, 3.6, 5.2, 3.6], [["Направление", "Причина потерь", "Методы", "Цель"],
    ["Процессор", "перебор пар, физика, A*, мусор", "сетка, Job System + Burst, поле расстояний, поле направлений, пул, интерфейс без мусора", "кадр ≤ 16,7 мс; мусор в 3 раза меньше"],
    ["Рендеринг", "вызов на каждый объект, тени", "GPU Instancing, LOD, отсечение, объединение рифа, анимация в шейдере, бюджет света", "пакеты и время GPU в 2 раза меньше"],
    ["Память", "RGBA32 с копиями, буфер HDR", "сжатие DXT без Read/Write, экономный буфер кадра", "пик на 30 % меньше"],
    ["Загрузка", "одна длинная операция", "шаги с бюджетом времени, LoadAsync, фоновые задания", "сцена в 2 раза быстрее"],
    ["Сборка", "лишний код и данные", "Managed Stripping, LZ4HC, без Direct3D 12", "размер на 30 % меньше, запуск на 25 % быстрее"]], 15, .82)
# 5
st = STAGES; s = slide("Решающими стали два метода из пятнадцати", f"Методы включались по очереди. Поле расстояний убрало запросы к физике, инстансинг сократил пакеты и вывел игру за 60 FPS. Честный результат: разделение по кадрам при 1500 рыбах выигрыша не дало. Обратная проверка подтверждает вывод: без поля расстояний кадр длится {n(ABL[4]['ms'])} мс, без инстансинга {n(ABL[5]['ms'])} мс.")
assert ABL[4]["config"] == "без: Поле расстояний" and ABL[5]["config"] == "без: GPU Instancing"
lab = ["Исходное состояние", "+ сетка", "+ Job System и Burst", "+ разделение по кадрам", "+ поле расстояний", "+ GPU Instancing", "+ LOD", "+ отсечение", "+ объединение рифа", "+ анимация в шейдере", "+ бюджет освещения", "+ пул объектов", "+ интерфейс без мусора", "+ поле направлений", "+ сжатие текстур", "+ буфер кадра"]
ch = bars(s, .6, 1.4, 7.7, 5.5, lab, [("мс", [round(r["ms"], 1) for r in st])], points={4: CORAL, 5: CORAL}, title="Время кадра при последовательном включении, мс", gap=35)
for i, (h, b) in enumerate([("Поле расстояний", f"{n(st[3]['ms'])} → {n(st[4]['ms'])} мс. Чтение ячейки вместо запроса к физике"), ("GPU Instancing", f"{n(st[4]['ms'])} → {n(st[5]['ms'])} мс. Пакетов {n(st[5]['batches'],0)} вместо {n(st[4]['batches'],0)}, бюджет 60 FPS выполнен"), ("Не помогло", "Разделение по кадрам при 1500 рыбах: разница в пределах разброса")]):
    Y = 1.6 + i * 1.75; card(s, 8.7, Y, 4.05, 1.5); text(s, 8.9, Y + .15, 3.7, .35, h, 18, CORAL if i < 2 else INK, True); text(s, 8.9, Y + .57, 3.7, .85, b, 14)
# 6
s = slide("Память, загрузка и сборка сократились в 2–2,6 раза", f"Текстуры переведены в DXT без копии для чтения: 24 мегабайта вместо 240. Загрузка разбита на шаги, поэтому экран загрузки появляется через {n(SA['first_frame_ms']/1000,2)} секунды. Из сборки удалены неиспользуемый код и библиотеки Direct3D 12.")
for i, (tt, a, b, f, note) in enumerate([("Пик памяти, МБ", RB["peak_private_mb"], RA["peak_private_mb"], "0", "Текстуры DXT без Read/Write: 24 МБ вместо 240. Буфер кадра: 16 вместо 33"), ("Загрузка сцены, с", SB["scene_ms"] / 1000, SA["scene_ms"] / 1000, "0.00", f"Шаги по 25 мс и фоновое чтение. Экран загрузки виден через {sec(SA['first_frame_ms'])} с вместо {sec(SB['first_frame_ms'])} с"), ("Размер сборки, МБ", SIZE_B, SIZE_A, "0", f"Managed Stripping, LZ4HC, сжатые текстуры. Запуск: {sec(SA['ready_ms'])} с вместо {sec(SB['ready_ms'])} с")]):
    X = .6 + i * 4.15; bars(s, X, 1.5, 3.85, 3.7, ["До", "После"], [("значение", [round(a, 2), round(b, 2)])], CT.COLUMN_CLUSTERED, f, points={0: CORAL, 1: TEAL}, title=tt, gap=60); card(s, X, 5.35, 3.85, 1.45); text(s, X + .2, 5.35, 3.45, 1.45, note, 14, an=AN.MIDDLE, gap=0)
# 7
s = slide(f"Результат: {n(RA['fps'],0)} FPS, все цели достигнуты", f"Повторные измерения выполнены на релизных сборках по тому же маршруту: {N_RUN} проходов и {N_START} запусков, приведены средние. Мусор измерен на сборках для разработчиков, потому что в релизной сборке такого счётчика нет. Все десять целей плана достигнуты.")
f2 = lambda v: n(v, 0 if v >= 100 else 2 if v < 10 else 1)
table(s, .6, 1.5, 12.15, [4.0, 2, 2, 2.4, 3.6], [["Показатель", "До", "После", "Меньше в", "Цель"]] + [[t_.replace("*", "") + (f", {u}" if u else ""), f2(a), f2(b), (n(a / b, 1 if a / b < 10 else 0) + " раза" if a / b < 1000 else "почти до нуля"), g] for t_, u, a, b, _, _, g, ok, _ in SUM], 15, .46)
text(s, .6, 6.68, 11.3, .35, f"Среднее по {N_RUN} проходам и {N_START} запускам релизной сборки. Мусор измерен на Development Build, {N_DEV} прохода.", 12, TC.ACCENT_3)
# 8
s = slide("Каждый метод можно проверить прямо в игре", f"Методы вынесены на игровой экран. У каждого есть переключатель, параметры, A/B-тест и объяснение. Клавиша Tab сравнивает исходную и оптимизированную версии. Качество изображения сохранено: поверхности, цвета и сглаживание те же. Интерфейс прошёл 68 автоматических проверок.")
picture(s, os.path.join(SHOTS, "04_memory.png"), .6, 1.5, 7.6, "Карточки методов во время игры")
text(s, .6, 5.98, 7.6, .8, ["Переключатель, параметры, A/B-тест и описание у 17 методов; Tab сравнивает две версии"], 14)
for i, (f, c) in enumerate((("q0.png", "Методы выключены"), ("q1.png", "Методы включены"))):
    Y = 1.5 + i * 2.75; s.shapes.add_picture(os.path.join(HERE, "fig", f), I(8.6), I(Y), height=I(2.3))._element.nvPicPr.cNvPr.set("descr", c); text(s, 8.6, Y + 2.35, 3.6, .3, c, 14)
# 9
s = slide("Выводы", "Главный вывод: эффект зависит от текущего узкого места, поэтому сначала измерение, потом оптимизация. Дальше можно перенести отсечение на видеокарту, разделить создание интерфейса на шаги и собрать игру через IL2CPP. Спасибо за внимание!", True)
for i, (v, l) in enumerate([(f"{n(RB['fps'],0)} → {n(RA['fps'],0)}", "кадров в секунду"), (f"{n(SCALE[-1]['fps'],0)} FPS", "при 20 000 рыб"), ("10 из 10", "целей плана достигнуто")]): text(s, .6, 1.65 + i * 1.7, 4.6, .8, v, 44, BG, True); text(s, .6, 2.45 + i * 1.7, 4.6, .4, l, 16, PALE)
for i, (h, b) in enumerate([("Сначала профилирование", f"Две подсистемы занимали {n(two,0)} % времени процессора"), ("Методы зависят друг от друга", "LOD и отсечение помогают кадру только после разгрузки процессора"), ("Не каждый метод полезен", "Разделение по кадрам при 1500 рыбах выигрыша не дало"), ("Дальнейшее развитие", "Отсечение на видеокарте, интерфейс по шагам, сборка IL2CPP")]):
    Y = 1.6 + i * 1.27; card(s, 5.9, Y, 6.85, 1.08, BG); text(s, 6.15, Y + .13, 6.4, .35, h, 17, TEAL, True); text(s, 6.15, Y + .54, 6.4, .45, b, 14)
P.core_properties.title = "Abyss Shepherd: комплексная оптимизация игры на Unity"; P.core_properties.author = "Маказа Эдмайр Тариро"
o = os.path.abspath(os.path.join(ROOT, "Презентация_Маказа_231-337.pptx")); P.save(o); print(o, len(P.slides))
