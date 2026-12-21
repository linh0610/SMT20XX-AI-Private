"""Print a slice of decoded SMT20XX txtres entries. Usage: show_txtres.py <start> <end>"""
import json, sys
sys.stdout.reconfigure(encoding="utf-8")
a, b = int(sys.argv[1]), int(sys.argv[2])
data = json.load(open("extracted/SMT20XX/parsed/txtres_tagged.json", encoding="utf-8"))
for r in data[a:b]:
    print(f"[{r['id']:03d}] {r['offset']} ({r['len']}B) | " + r["ja"].replace("\n", "\\n"))
