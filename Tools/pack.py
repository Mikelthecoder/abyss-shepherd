# -*- coding: utf-8 -*-
"""Архив для сдачи: проект с историей Git, сборки до и после, данные профилирования, записка, презентация."""
import os, zipfile
R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")); out = os.path.join(R, "Сдача"); os.makedirs(out, exist_ok=True); z = os.path.join(out, "Курсовой_Маказа_231-337.zip")
SKIP = {"Library", "Temp", "Logs", "obj", "UserSettings", "__pycache__", "Results"}
TOP = [".git", ".gitignore", "AbyssShepherd", "Builds/Before", "Builds/After", "Data", "Profiling", "Report", "Tools", "README.md", "Пояснительная_записка_Маказа_231-337.docx", "Пояснительная_записка_Маказа_231-337.pdf", "Презентация_Маказа_231-337.pptx"]
def walk(p):
    if os.path.isfile(p): yield p; return
    for d, ds, fs in os.walk(p):
        ds[:] = [x for x in ds if x not in SKIP and "DoNotShip" not in x]
        for f in fs:
            if not f.startswith("~$"): yield os.path.join(d, f)
with zipfile.ZipFile(z, "w", zipfile.ZIP_DEFLATED, compresslevel=5) as a:
    for t in TOP:
        p = os.path.join(R, *t.split("/"))
        if not os.path.exists(p): print("нет:", t); continue
        for f in walk(p): a.write(f, os.path.relpath(f, R))
print(z, round(os.path.getsize(z) / 1048576), "МБ")
