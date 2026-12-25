# -*- coding: utf-8 -*-
import os, sys, runpy, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
runpy.run_path(os.path.join(os.path.dirname(os.path.abspath(__file__)), "gen_report.py"), run_name="__main__")
import win32com.client as w
src = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Пояснительная_записка_Маказа_231-337.docx")); pdf = src[:-4] + "pdf"
app = w.DispatchEx("Word.Application"); app.Visible = False
try:
    d = app.Documents.Open(src); d.TablesOfContents(1).Update(); d.Fields.Update(); d.TablesOfContents(1).Update(); d.Save(); d.ExportAsFixedFormat(pdf, 17); print("pages", d.ComputeStatistics(2)); d.Close(False)
finally: app.Quit()
