import sys,io,json
# usage: sub.py file  (reads JSON list of [a,b] pairs from stdin)
path=sys.argv[1]; pairs=json.load(sys.stdin)
s=io.open(path,encoding='utf-8-sig').read()
for a,b in pairs:
    if s.count(a)!=1: raise SystemExit("count %d in %s: %s"%(s.count(a),path,a[:80]))
    s=s.replace(a,b)
io.open(path,'w',encoding='utf-8',newline='').write(s); print("ok",path)
