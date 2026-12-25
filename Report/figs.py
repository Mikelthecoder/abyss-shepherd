# -*- coding: utf-8 -*-
import os
import matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyBboxPatch
from data import *
F = os.path.join(HERE, "fig")
C = ["#257de0", "#f47230", "#00b894", "#f2a600", "#ee7fac", "#008a17", "#6a4ce2", "#ec4647"]
INK, INK2, GRID = "#191919", "#666666", "#e2e2e2"
plt.rcParams.update({"font.family": "Arial", "font.size": 10, "text.color": INK, "axes.labelcolor": INK2, "xtick.color": INK2, "ytick.color": INK, "axes.edgecolor": "#bbbbbb",
                     "axes.spines.top": False, "axes.spines.right": False, "axes.grid": False, "figure.dpi": 200, "savefig.bbox": "tight", "savefig.pad_inches": 0.06})
def save(fig, name): fig.savefig(os.path.join(F, name + ".png")); plt.close(fig)

def stages():
    names = [r["config"] for r in STAGES]; v = [r["ms"] for r in STAGES]
    fig, ax = plt.subplots(figsize=(7.4, 4.3)); y = range(len(v))
    ax.barh(y, v, height=0.6, color=C[0])
    for i, r in enumerate(STAGES): ax.text(r["ms"] + max(v) * .012, i, f"{n(r['ms'])} мс  ({n(r['fps'],0)} FPS)", va="center", fontsize=9, bbox=dict(fc="white", ec="none", pad=1.2), zorder=3)
    ax.axvline(16.67, color=INK2, lw=1, ls=(0, (4, 3)), zorder=1); ax.text(max(v) * 1.19, len(v) - 1, "пунктир: бюджет 16,7 мс (60 FPS)", fontsize=8.5, color=INK2, va="center", ha="right")
    ax.set_yticks(list(y)); ax.set_yticklabels(names); ax.invert_yaxis(); ax.set_ylim(len(v) - .2, -.6); ax.set_xlim(0, max(v) * 1.2); ax.set_xlabel("Среднее время кадра, мс"); ax.tick_params(axis="y", length=0)
    ax.xaxis.grid(True, color=GRID, lw=.7); ax.set_axisbelow(True); save(fig, "stages")

def ablation():
    base = ABL[0]["ms"]; rows = sorted(((r["config"].replace("без: ", ""), r["ms"] - base) for r in ABL[1:]), key=lambda t: -t[1])
    fig, ax = plt.subplots(figsize=(7.4, 3.7)); v = [q for _, q in rows]
    ax.barh(range(len(v)), v, height=.6, color=C[0]); ax.axvline(0, color="#999999", lw=1)
    for i, q in enumerate(v): ax.text(max(q, 0) + max(v) * .012, i, ("+" if q >= 0 else "−") + n(abs(q), 2), va="center", fontsize=9)
    ax.set_yticks(range(len(v))); ax.set_yticklabels([t for t, _ in rows]); ax.invert_yaxis(); ax.tick_params(axis="y", length=0); ax.set_xlim(min(min(v) * 1.3, 0), max(v) * 1.12)
    ax.set_xlabel(f"Прирост времени кадра при отключении метода, мс (все методы: {n(base, 2)} мс)"); ax.xaxis.grid(True, color=GRID, lw=.7); ax.set_axisbelow(True); save(fig, "ablation")

def scale():
    b = [(int(r["config"].split()[1]), r["ms"]) for r in SCALE if r["config"].startswith("base")]; o = [(int(r["config"].split()[1]), r["ms"]) for r in SCALE if r["config"].startswith("opt")]
    fig, ax = plt.subplots(figsize=(7.4, 3.5))
    for d, c, t, off in ((b, C[1], "исходное состояние", (8, 0)), (o, C[0], "методы включены", (8, 0))):
        ax.plot(*zip(*d), color=c, lw=2, marker="o", ms=6, mec="white", mew=1.2, label=t); ax.annotate(t, d[-1], xytext=off, textcoords="offset points", va="center", fontsize=9.5)
        for x, y in (d[0], d[-1]): ax.annotate(n(y), (x, y), xytext=(0, 8), textcoords="offset points", ha="center", fontsize=9)
    ax.set_xscale("log"); ax.set_yscale("log"); ax.set_xticks([500, 1000, 2000, 4000, 8000, 12000, 20000]); ax.set_xticklabels(["500", "1000", "2000", "4000", "8000", "12 000", "20 000"]); ax.set_xlim(430, 42000); ax.minorticks_off()
    yt = [2, 5, 10, 20, 50, 100, 200, 500]; ax.set_yticks(yt); ax.set_yticklabels(yt); ax.set_ylim(2, max(500, b[-1][1] * 1.6))
    ax.axhline(16.67, color=INK2, lw=1, ls=(0, (4, 3))); ax.text(8500, 18, "16,7 мс (60 FPS)", fontsize=8.5, color=INK2, va="bottom")
    ax.set_xlabel("Рыб в косяке (логарифмическая шкала)"); ax.set_ylabel("Время кадра, мс (лог. шкала)"); ax.yaxis.grid(True, color=GRID, lw=.7); ax.legend(frameon=False, loc="upper left", bbox_to_anchor=(0, 1.13), ncol=2, fontsize=9.5); save(fig, "scale")

def params():
    fig, axs = plt.subplots(1, 2, figsize=(7.4, 3.0)); ax = axs[0]
    d = [(r["value"], r["sim_ms"]) for r in sweep("cell")]; ax.plot(*zip(*d), color=C[0], lw=2, marker="o", ms=6, mec="white", mew=1.2)
    for x, y in (d[0], d[2], d[4], d[-1]): ax.annotate(n(y, 2), (x, y), xytext=(4, 8), textcoords="offset points", ha="center", fontsize=8.5)
    ax.yaxis.set_major_formatter(lambda q, _: n(q, 1)); ax.set_title("а) размер ячейки сетки", fontsize=10, loc="left"); ax.set_xlabel("Размер ячейки, м"); ax.set_ylabel("Расчёт косяка, мс"); ax.set_ylim(0, max(y for _, y in d) * 1.2); ax.set_xticks([1.5, 3, 4.5, 6, 9, 12]); ax.set_xticklabels(["1,5", "3", "4,5", "6", "9", "12"])
    ax = axs[1]
    for p, c, t in (("workers_mono", C[1], "Mono"), ("workers_burst", C[0], "Burst")):
        d = [(r["value"], r["sim_ms"]) for r in sweep(p)]; ax.plot(*zip(*d), color=c, lw=2, marker="o", ms=6, mec="white", mew=1.2, label=t)
        for x, y in (d[0], d[-1]): ax.annotate(n(y, 2), (x, y), xytext=(0, 8), textcoords="offset points", ha="center", fontsize=8.5)
    ax.set_yscale("log"); yt = [.5, 1, 2, 5, 10, 20, 50]; ax.set_yticks(yt); ax.set_yticklabels(["0,5", "1", "2", "5", "10", "20", "50"]); ax.minorticks_off(); lo = min(r["sim_ms"] for r in sweep("workers_burst")); hi = max(r["sim_ms"] for r in sweep("workers_mono")); ax.set_ylim(lo * .6, hi * 2.2)
    ax.set_title("б) число рабочих потоков", fontsize=10, loc="left"); ax.set_xlabel("Рабочих потоков"); ax.set_ylabel("мс (лог. шкала)"); ax.set_xticks([1, 2, 4, 8, 12, 15]); ax.legend(frameon=False, fontsize=9.5, ncol=2, loc="upper right")
    for a in axs: a.yaxis.grid(True, color=GRID, lw=.7); a.set_axisbelow(True)
    fig.tight_layout(w_pad=2); save(fig, "params")

def result():
    """Показатели «после» в процентах от «до» и целевые границы плана."""
    goal = {"Время кадра": None, "Процессор, главный поток": None, "Мусор за кадр*": 100 / 3, "Видеокарта": 50, "Пакеты отрисовки (Batches)": 50, "Пик памяти процесса": 70, "Загрузка сцены": 50, "До первого кадра": 75, "Запуск до начала игры": 75, "Размер сборки": 70}
    rows = [(t.replace("*", ""), b / a * 100, goal[t]) for t, _, a, b, *_ in SUM]; fig, ax = plt.subplots(figsize=(7.4, 3.5)); y = range(len(rows))
    ax.barh(y, [100] * len(rows), height=.6, color="#ececec"); ax.barh(y, [q for _, q, _ in rows], height=.6, color=C[0])
    for i, (_, q, g) in enumerate(rows):
        ax.text(q + 1.5, i, n(q, 1 if q >= 1 else 2) + " %", va="center", fontsize=9)
        if g: ax.plot([g, g], [i - .36, i + .36], color=C[1], lw=2.5, solid_capstyle="butt")
    ax.set_yticks(list(y)); ax.set_yticklabels([t for t, _, _ in rows]); ax.invert_yaxis(); ax.tick_params(axis="y", length=0); ax.set_xlim(0, 101); ax.set_xticks([0, 25, 50, 75, 100]); ax.set_xlabel("Значение после оптимизации, % от исходного")
    from matplotlib.lines import Line2D; from matplotlib.patches import Patch
    ax.legend(handles=[Patch(color=C[0], label="после"), Patch(color="#ececec", label="до (100 %)"), Line2D([], [], color=C[1], lw=2.5, label="граница цели из плана")], frameon=False, ncol=3, fontsize=9, loc="lower center", bbox_to_anchor=(.42, 1)); save(fig, "result")

STEP = [("движок", "Запуск движка"), ("интерфейс", "Интерфейс"), ("текстуры", "Текстуры"), ("мир", "Мир"), ("пульт и настройка методов", "Пульт, настройка"), ("звук", "Звук"), ("прочее", "Прочее")]
def steps(build):
    acc = {}
    rs = rows(os.path.join(DATA, build, "startup_all.csv"))
    for r in rs:
        for part in r["steps"].split(", "): k, v = part.rsplit(" ", 1); acc[k] = acc.get(k, 0) + float(v) / len(rs)
    s = SB if build == "Before" else SA; acc["движок"] = s["ready_ms"] - s["scene_ms"]; acc["текстуры"] = acc.get("текстуры", 0) + acc.pop("ожидание текстур", 0); acc["прочее"] = s["ready_ms"] - sum(acc.values()); return acc
def startup():
    fig, ax = plt.subplots(figsize=(7.4, 2.1)); data = [("До", steps("Before"), SB), ("После", steps("After"), SA)]; cols = ["#b9b9b9", C[0], C[1], C[2], C[3], C[4], "#dcdcdc"]
    for i, (t, d, tot) in enumerate(data):
        x = 0
        for (k, lab), c in zip(STEP, cols):
            w = d.get(k, 0)
            if w < 5: continue
            ax.barh(i, w - 12, left=x + 6, height=.55, color=c, label=lab if i == 0 else None)
            if w > 110: ax.text(x + w / 2, i, n(w, 0), ha="center", va="center", fontsize=8.5, color=INK if c in ("#b9b9b9", "#dcdcdc", C[3], C[4], C[1], C[2]) else "white")
            x += w
        ax.text(x + 55, i, n(tot["ready_ms"] / 1000, 2) + " с", va="center", fontsize=9.5, fontweight="bold")
        ax.plot([tot["first_frame_ms"]] * 2, [i - .38, i + .38], color=INK, lw=1.6)
    ax.set_yticks([0, 1]); ax.set_yticklabels(["До", "После"]); ax.set_ylim(1.55, -.6); ax.tick_params(axis="y", length=0); ax.set_xlim(0, SB["ready_ms"] * 1.1); ax.set_xlabel("Время от запуска программы, мс (чёрная черта: первый кадр на экране)"); ax.xaxis.grid(True, color=GRID, lw=.7); ax.set_axisbelow(True)
    ax.legend(frameon=False, ncol=7, fontsize=8, loc="lower center", bbox_to_anchor=(.47, .98), columnspacing=1, handlelength=1.1); save(fig, "startup")

# ---------- схемы ----------
def box(ax, x, y, w, h, t, sub="", fill="#ffffff", ec="#444444"):
    ax.add_patch(FancyBboxPatch((x, y), w, h, boxstyle="round,pad=0,rounding_size=0.8", fc=fill, ec=ec, lw=1.1))
    ax.text(x + w / 2, y + h / 2 + (1.55 if sub else 0), t, ha="center", va="center", fontsize=9.5, fontweight="bold")
    if sub: ax.text(x + w / 2, y + h / 2 - 1.6, sub, ha="center", va="center", fontsize=8, color=INK2, linespacing=1.15)
def arrow(ax, a, b, t="", rad=0, tp=None, ls="-"):
    ax.annotate("", b, a, arrowprops=dict(arrowstyle="-|>", lw=1.1, color="#444444", connectionstyle=f"arc3,rad={rad}", shrinkA=1, shrinkB=1, ls=ls))
    if t: ax.text(*tp, t, fontsize=8, ha="center", va="center", color=INK, bbox=dict(fc="white", ec="none", pad=1))
def canvas(w, h, sx, sy):
    fig, ax = plt.subplots(figsize=(w, h)); ax.set_xlim(0, sx); ax.set_ylim(0, sy); ax.axis("off"); return fig, ax

def architecture():
    fig, ax = canvas(7.4, 4.5, 100, 60); L = "#eaf2fc"
    box(ax, 2, 49, 29, 9, "Console", "карточки методов,\nползунки, A/B, испытания"); box(ax, 36, 49, 28, 9, "M, Load", "реестр методов, параметры,\nнагрузка сцены", L); box(ax, 69, 49, 29, 9, "Loader, Bench", "загрузка по шагам,\nсерии измерений")
    box(ax, 28, 34, 44, 8.5, "AbyssGame", "игровой цикл, правила, регулятор качества", L)
    for i, (t, s) in enumerate((("SharkPack", "автомат,\nA*, поле путей"), ("Shoal", "косяк:\nданные, отрисовка"), ("Reef", "риф, водоросли,\nсвет, поле скал"), ("Bubbles", "пузыри,\nпул объектов"), ("Radar", "карта и\nстрока состояния"))):
        box(ax, 1 + i * 20, 18, 18, 9.5, t, s); arrow(ax, (50, 34), (10 + i * 20, 27.5))
    box(ax, 13, 3, 34, 8.5, "Kernel", "сетка, шаг рыбы, матрицы:\nC#, Job или Burst", L); box(ax, 53, 3, 34, 8.5, "Cost, PerfStats", "время подсистем, FPS, GPU,\nмусор, вызовы отрисовки")
    arrow(ax, (31, 53.5), (36, 53.5)); arrow(ax, (69, 53.5), (64, 53.5)); arrow(ax, (50, 49), (50, 42.5)); arrow(ax, (30, 18), (30, 11.5))
    for i in (0, 2, 3, 4): arrow(ax, (10 + i * 20, 18), (62 + i * 4 if i else 57, 11.5), ls=(0, (3, 2)))
    save(fig, "architecture")

if __name__ == "__main__":
    architecture()
    for f in (stages, ablation, scale, params, result, startup):
        try: f()
        except Exception as e: print(f.__name__, repr(e))
