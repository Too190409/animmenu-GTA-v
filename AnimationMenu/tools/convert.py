#!/usr/bin/env python3
"""Convert RP animation Lua tables into the JSON consumed by AnimationMenu."""
import re, json, pathlib, sys
ROOT=pathlib.Path(__file__).resolve().parents[1]
SRC=pathlib.Path(sys.argv[1]) if len(sys.argv)>1 else ROOT/'Source'/'AnimationList.lua'
text=SRC.read_text(encoding='utf-8')

def table_for(name):
    m=re.search(r'RP\.'+re.escape(name)+r'\s*=\s*\{', text)
    if not m: return {}
    start=m.end()-1; i=start; depth=0; quote=None; esc=False; line_comment=False; block=0
    while i<len(text):
        c=text[i]; n=text[i+1] if i+1<len(text) else ''
        if line_comment:
            if c=='\n': line_comment=False
        elif block:
            if c==']' and n==']': block-=1; i+=1
        elif quote:
            if esc: esc=False
            elif c=='\\': esc=True
            elif c==quote: quote=None
        elif c in "'\"": quote=c
        elif c=='-' and n=='-':
            if i+3<len(text) and text[i+2:i+4]=='[[': block=1; i+=3
            else: line_comment=True; i+=1
        elif c=='{': depth+=1
        elif c=='}':
            depth-=1
            if depth==0: return parse(text[start:i+1])
        i+=1
    return {}

TOK=re.compile(r'''\s+|--\[(?:.|\n)*?\]--|--[^\n]*|\[(=*)\[(?:.|\n)*?\]\1\]|"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|-?\d+(?:\.\d+)?|[A-Za-z_][A-Za-z0-9_]*|[{}\[\]=,;]''')
def tokens(s):
    out=[]
    for m in TOK.finditer(s):
        t=m.group(0)
        if t.isspace() or t.startswith('--'): continue
        out.append(t)
    return out

def parse(s):
    ts=tokens(s); p=0
    def val():
        nonlocal p
        if p>=len(ts): return None
        t=ts[p]
        if t=='{':
            p+=1; arr=[]; obj={}
            while p<len(ts) and ts[p]!='}':
                if ts[p] in ',;': p+=1; continue
                if ts[p]=='[':
                    p+=1; key=val(); p+=1 # ]
                    if p<len(ts) and ts[p]=='=': p+=1; obj[str(key)]=val()
                elif p+1<len(ts) and re.match(r'^[A-Za-z_]\w*$',ts[p]) and ts[p+1]=='=':
                    k=ts[p]; p+=2; obj[k]=val()
                else: arr.append(val())
                if p<len(ts) and ts[p] in ',;': p+=1
            if p<len(ts) and ts[p]=='}': p+=1
            if obj:
                for j,v in enumerate(arr,1): obj[str(j)]=v
                return obj
            return arr
        if t[0] in "'\"":
            p+=1
            try: return bytes(t[1:-1], 'utf-8').decode('unicode_escape')
            except: return t[1:-1]
        p+=1
        if t=='true': return True
        if t=='false': return False
        if t=='nil': return None
        try: return float(t) if '.' in t else int(t)
        except: return t
    return val()

categories=['Expressions','Walks','Shared','Dances','AnimalEmotes','Exits','Emotes','PropEmotes']
data={k:table_for(k) for k in categories}
# Drop clearly adult/explicit shared emotes by identifiers and labels.
blocked=('sex','erotic','missionary','erp','nude','strip','xxx')
shared={}
for k,v in data['Shared'].items():
    label=' '.join(str(x) for x in (v if isinstance(v,list) else v.values() if isinstance(v,dict) else [v])).lower()
    if str(k).lower().startswith(('sex','erp')) or any(re.search(r'\b'+re.escape(w)+r'\b', (str(k)+' '+label).lower()) for w in blocked): continue
    shared[k]=v
data['Shared']=shared
# Keep only named emote tables with dictionary + animation string.
for cat in ['Shared','Dances','AnimalEmotes','Emotes','PropEmotes','Exits']:
    if not isinstance(data[cat], dict): data[cat] = {}
out=ROOT/'Data'/'animations.json'; out.write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
print('Wrote',out,'entries:',{k:len(v) for k,v in data.items()})
