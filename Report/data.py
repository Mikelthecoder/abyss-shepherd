# -*- coding: utf-8 -*-
"""Средние по повторам измерений (Data/<сборка>/*_N.csv) с наименьшим и наибольшим значением."""
import csv, glob, os
from statistics import mean
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, ".."); DATA = os.path.join(ROOT, "Data"); PROF = os.path.join(ROOT, "Profiling"); SHOTS = os.path.join(DATA, "After")

def rows(path):
    with open(path, encoding="utf-8-sig") as f: return list(csv.DictReader(f, delimiter=";"))
def merge(rs):
    r = {}
    for k in rs[0]:
        try: v = [float(x[k]) for x in rs]; r[k] = mean(v); r[k + "_min"] = min(v); r[k + "_max"] = max(v)
        except (ValueError, TypeError): r[k] = rs[0][k]
    if "fps" in r and "ms" in r: r["fps"] = 1000 / r["ms"]          # средняя частота по среднему времени кадра
    r["n"] = len(rs); return r
def load(kind, build="After"):
    runs = [rows(p) for p in sorted(glob.glob(os.path.join(DATA, build, kind + "_[0-9].csv")))]
    return [merge(x) for x in zip(*runs)], len(runs)

STAGES, N_ST = load("stages"); ABL, N_AB = load("ablation"); SCALE, N_SC = load("scale"); SWEEP, N_SW = load("sweep")
# счётчик «GC Allocated In Frame» есть только в Development Build: память по этапам берётся оттуда
GCST, N_GC = load("stages", "After_dev")
for a, b in zip(STAGES, GCST): assert a["config"] == b["config"]; a["gc"] = b["gc_kb_frame"]
RB, RA = load("run", "Before")[0][0], load("run", "After")[0][0]; N_RUN = RB["n"]
DB, DA = load("run", "Before_dev")[0][0], load("run", "After_dev")[0][0]; N_DEV = DB["n"]
SB, SA = merge(rows(os.path.join(DATA, "Before", "startup_all.csv"))), merge(rows(os.path.join(DATA, "After", "startup_all.csv"))); N_START = SB["n"]
def size_mb(b):
    s = 0
    for d, _, fs in os.walk(os.path.join(ROOT, "Builds", b)):
        if "DoNotShip" not in d and "Results" not in d: s += sum(os.path.getsize(os.path.join(d, f)) for f in fs)
    return s / 1048576
_c = os.path.join(DATA, "build_size.csv")
if os.path.isdir(os.path.join(ROOT, "Builds", "Before")) and os.path.isdir(os.path.join(ROOT, "Builds", "After")):
    with open(_c, "w", encoding="utf-8") as f: f.write(f"build;mb\nBefore;{size_mb('Before'):.2f}\nAfter;{size_mb('After'):.2f}\n")
SIZE_B, SIZE_A = (float(r["mb"]) for r in rows(_c))

def n(v, d=1):
    s = f"{v:,.{d}f}" if abs(v) >= 10000 else f"{v:.{d}f}"
    return s.replace(",", "\u00a0").replace(".", ",")
def sweep(p): return [r for r in SWEEP if r["param"] == p]

# сводка «до / после»: показатель, единица, до, после, (мин, макс) до и после, цель, выполнено, направление
def _m(a, b, k): return a[k], b[k], (a[k + "_min"], a[k + "_max"]), (b[k + "_min"], b[k + "_max"])
SUM = [
    ("Время кадра", "мс", *_m(RB, RA, "ms"), "≤ 16,7 мс (60 FPS)", RA["ms"] <= 16.67, 1),
    ("Процессор, главный поток", "мс", *_m(RB, RA, "cpu_work_ms"), "≤ 16,7 мс", RA["cpu_work_ms"] <= 16.67, 1),
    ("Мусор за кадр*", "КБ", *_m(DB, DA, "gc_kb_frame"), "в 3 раза меньше", DA["gc_kb_frame"] * 3 <= DB["gc_kb_frame"], 1),
    ("Видеокарта", "мс", *_m(RB, RA, "gpu_ms"), "в 2 раза меньше", RA["gpu_ms"] * 2 <= RB["gpu_ms"], 2),
    ("Пакеты отрисовки (Batches)", "", *_m(RB, RA, "batches"), "в 2 раза меньше", RA["batches"] * 2 <= RB["batches"], 2),
    ("Пик памяти процесса", "МБ", *_m(RB, RA, "peak_private_mb"), "на 30 % меньше", RA["peak_private_mb"] <= .7 * RB["peak_private_mb"], 3),
    ("Загрузка сцены", "мс", *_m(SB, SA, "scene_ms"), "в 2 раза быстрее", SA["scene_ms"] * 2 <= SB["scene_ms"], 4),
    ("До первого кадра", "мс", *_m(SB, SA, "first_frame_ms"), "на 25 % быстрее", SA["first_frame_ms"] <= .75 * SB["first_frame_ms"], 4),
    ("Запуск до начала игры", "мс", *_m(SB, SA, "ready_ms"), "на 25 % быстрее", SA["ready_ms"] <= .75 * SB["ready_ms"], 5),
    ("Размер сборки", "МБ", SIZE_B, SIZE_A, (SIZE_B, SIZE_B), (SIZE_A, SIZE_A), "на 30 % меньше", SIZE_A <= .7 * SIZE_B, 5)]
