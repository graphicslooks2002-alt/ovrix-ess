# -*- coding: utf-8 -*-
"""Editable scope document (.docx) — Retail Store + Atta Chakki system.
Buyer = local shop owner. Believable one-time price under PKR 300,000. De-branded."""
from docx import Document
from docx.shared import Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

OUT = r"d:\Ovrix\ess\Retail_AttaChakki_Scope_Document.docx"
PROJECT = "Retail Store & Atta Chakki Management System"   # rename freely
NAVY = RGBColor(0x0f, 0x27, 0x47)
BLUE = RGBColor(0x1f, 0x5f, 0xbf)
GREY = RGBColor(0x5a, 0x64, 0x73)
WHITE = RGBColor(255,255,255)

doc = Document()
doc.styles["Normal"].font.name = "Calibri"; doc.styles["Normal"].font.size = Pt(10.5)

def shade(cell, hexc):
    tcPr = cell._tc.get_or_add_tcPr(); sh = OxmlElement("w:shd")
    sh.set(qn("w:val"),"clear"); sh.set(qn("w:fill"),hexc); tcPr.append(sh)
def setcell(cell, text, bold=False, color=None, align=None, size=9):
    cell.text=""; p=cell.paragraphs[0]
    if align: p.alignment=align
    r=p.add_run(text); r.bold=bold; r.font.size=Pt(size)
    if color: r.font.color.rgb=color
def h1(t):
    p=doc.add_paragraph(); r=p.add_run(t); r.bold=True; r.font.size=Pt(15); r.font.color.rgb=NAVY
def h2(t):
    p=doc.add_paragraph(); r=p.add_run(t); r.bold=True; r.font.size=Pt(12); r.font.color.rgb=BLUE
def body(t):
    p=doc.add_paragraph(); p.add_run(t).font.size=Pt(10.5); return p
def bullet(t):
    doc.add_paragraph(style="List Bullet").add_run(t).font.size=Pt(10)

# ---------- TITLE ----------
p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
r=p.add_run(PROJECT); r.bold=True; r.font.size=Pt(24); r.font.color.rgb=NAVY
p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
r=p.add_run("Scope Document, Delivery Timeline & Cost"); r.font.size=Pt(13); r.font.color.rgb=GREY

meta=doc.add_table(rows=4, cols=2); meta.style="Light List Accent 1"; meta.alignment=WD_TABLE_ALIGNMENT.CENTER
for i,(k,v) in enumerate([
    ("Prepared for","Retail Store & Atta Chakki (parallel operations)"),
    ("Version / Date","1.0  —  14 July 2026"),
    ("Currency","PKR (Pakistani Rupee)"),
    ("Price type","One-time custom build (instalments available — see §4)"),
]):
    setcell(meta.cell(i,0),k,bold=True,size=9.5); setcell(meta.cell(i,1),v,size=9.5)
doc.add_paragraph()

# ---------- 1 OVERVIEW ----------
h1("1.  Project Overview")
body("A single, tailored software system to run two parallel businesses from one place: a Retail Store "
     "(inventory, POS billing, delivery, warehouse & packing, customer records, ledger) and an Atta Chakki "
     "(grinding of wheat / chilli / besan / barley, own-brand atta sales, and seasonal advance-wheat → "
     "gradual flour collection). Both share one customer list, one stock and one accounts view.")
body("Delivery is fully custom to the shop's real workflow — not a rented monthly app. It is built on a "
     "proven base and tailored, which keeps the one-time price low while still fitting your exact process.")

# ---------- 2 SCOPE ----------
h1("2.  What You Get (Modules)")
scope=[
 ("2.1  Inventory Management",[
   "Live stock levels with low-stock / re-order alerts; item-wise cash in / cash out.",
   "Purchase orders; supplier records & balances; expiry / batch alerts."]),
 ("2.2  Billing (POS)",[
   "Fast billing; customer ID = phone number (auto-links customer history).",
   "Barcode / QR generate & scan; product code by name.",
   "Cash reconcile: total received − total billed; payment by cash / online / on account (udhaar).",
   "Printed receipt: discount, cash received, return, closing note; tax lines (market committee, food authority, property).",
   "Hot-selling & dead-stock reports."]),
 ("2.3  Warehouse & Packing",[
   "Raw-material store; goods move warehouse → shop inventory.",
   "Daily packing sheet (weight : quantity : bag size); stock auto-reduces when packing is done."]),
 ("2.4  Delivery Management",[
   "Take orders (WhatsApp / SMS / phone); delivery slip; customer & item details.",
   "Rider assignment; status: dispatched / on-the-way / delivered / returned; return handling."]),
 ("2.5  Ledger & Reports",[
   "Daily / monthly sales, gross & net profit; supplier and customer statements.",
   "Charts + export to Excel / CSV."]),
 ("2.6  Customer Records (CRM)",[
   "Customer directory; repurchase reminders (e.g. remind atta customer near month-end).",
   "Simple retention / repeat-buyer view."]),
 ("2.7  Atta Chakki",[
   "Grinding jobs (customer brings grain — wheat / chilli / besan / barley); grinding mode (pathar / cutter).",
   "Own-brand atta sales; seasonal advance-wheat account → gradual flour collection balance per customer."]),
 ("2.8  Expenses & Owner Dashboard",[
   "Expenses: salaries, working hours, travel, utilities, rent/fixed, maintenance, wastage.",
   "One-screen owner dashboard: today's sales, cash, profit, low stock."]),
]
for title,feats in scope:
    h2(title)
    for f in feats: bullet(f)

# ---------- 3 TIMELINE + PRICE ----------
h1("3.  Timeline & Price per Module")
body("One-time build price. Modules delivered in order so you can start using early parts while later "
     "ones are built. Any cell below is editable.")
cols=["Phase","Module","Duration","Price (PKR)"]
data=[
 ("0","Setup, install & requirement lock","1 wk","15,000"),
 ("1","Inventory Management","2 wks","30,000"),
 ("2","Billing / POS (barcode, receipts, tax, reports)","3 wks","45,000"),
 ("3","Warehouse & Packing","2 wks","25,000"),
 ("4","Ledger & Reports (charts, Excel export)","2 wks","25,000"),
 ("5","Delivery Management","2 wks","25,000"),
 ("6","Customer Records (CRM + reminders)","1.5 wks","20,000"),
 ("7","Atta Chakki (grinding + seasonal ledger)","2.5 wks","35,000"),
 ("8","Expenses & Owner Dashboard","2 wks","25,000"),
 ("9","Training, deployment & 1-month support","1 wk","15,000"),
]
tbl=doc.add_table(rows=1, cols=4); tbl.style="Light Grid Accent 1"
for j,c in enumerate(cols):
    setcell(tbl.rows[0].cells[j],c,bold=True,color=WHITE,size=9.5); shade(tbl.rows[0].cells[j],"0f2747")
for row in data:
    cells=tbl.add_row().cells
    for j,val in enumerate(row):
        setcell(cells[j],val,align=(WD_ALIGN_PARAGRAPH.RIGHT if j==3 else None),size=9.5)
tr=tbl.add_row().cells
setcell(tr[1],"TOTAL",bold=True,size=9.5); setcell(tr[2],"~19 wks",bold=True,size=9.5)
setcell(tr[3],"260,000",bold=True,align=WD_ALIGN_PARAGRAPH.RIGHT,size=9.5)
for c in tr: shade(c,"dce7f7")
body("Total one-time: PKR 260,000. Delivery ~4.5 months (faster if some modules are dropped or phased later).")

body("Market context — for comparison, so the price is clear:")
bullet("Ready-made monthly POS/ERP apps: PKR 3,000–10,000 per month (≈ 36k–120k every year, forever).")
bullet("Basic ready POS one-time: PKR 40,000–150,000 — but generic, single business, not tailored to a chakki.")
bullet("This is a one-time PKR 260,000 for a fully custom, dual-business system you own — no monthly rent.")

# ---------- 4 PAYMENT ----------
h1("4.  Easy Payment Plan")
pay=[("Advance","On start (Phase 0)","30%","78,000"),
     ("Billing + Inventory ready","Phase 1–2 done","30%","78,000"),
     ("Warehouse + Ledger + Delivery","Phase 3–5 done","25%","65,000"),
     ("Chakki + Dashboard + Go-live","Phase 6–9 done","15%","39,000")]
pt=doc.add_table(rows=1, cols=4); pt.style="Light Grid Accent 1"
for j,c in enumerate(["Instalment","When","%","Amount (PKR)"]):
    setcell(pt.rows[0].cells[j],c,bold=True,color=WHITE,size=9.5); shade(pt.rows[0].cells[j],"0f2747")
for m,w,pc,amt in pay:
    cells=pt.add_row().cells
    setcell(cells[0],m,size=9.5); setcell(cells[1],w,size=9.5)
    setcell(cells[2],pc,align=WD_ALIGN_PARAGRAPH.RIGHT,size=9.5); setcell(cells[3],amt,align=WD_ALIGN_PARAGRAPH.RIGHT,size=9.5)

# ---------- 5 NOT INCLUDED ----------
h1("5.  Not Included (buy separately)")
for x in [
 "Hardware: computer/tablet, barcode scanner, receipt printer, thermal rolls, cash drawer.",
 "WhatsApp/SMS gateway charges and internet/hosting (if cloud version chosen).",
 "After the free 1-month support: yearly support & updates offered separately (~PKR 30,000/year).",
 "New features beyond this list: added on request at a small extra charge.",
]:
    bullet(x)

# ---------- 6 EDIT NOTE ----------
h1("6.  Notes")
body("This is a working, editable document — change the project name, any module, price or timeline "
     "directly. All tables are normal Word tables; edit/add/remove rows and update the TOTAL and "
     "instalment amounts after any change. AI purchase-suggestion and advanced tax automation can be "
     "added later as an upgrade (kept out to hold the price under budget).")

doc.save(OUT)
print("WROTE", OUT)
