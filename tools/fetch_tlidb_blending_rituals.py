import re, html, json
from pathlib import Path
s=open(r'tools\.cache\blending_rituals.html',encoding='utf-8',errors='ignore').read()
blocks=re.findall(r'<div class="fw-bold pb-2">(.*?)</div>\s*<div>(.*?)</div>', s, re.S)
items=[]
for b,t in blocks:
    mid=re.search(r'data-modifier-id="(\d+)"', b)
    if not mid: continue
    txt=re.sub(r'<br\s*/?>','\n',b)
    txt=re.sub(r'<[^>]+>','',txt)
    txt=html.unescape(txt).strip()
    typ=html.unescape(re.sub(r'<[^>]+>','',t)).strip()
    # tier class
    tier=re.search(r'class="tier (tier\d+)"', b)
    items.append({
        'id': 'blending.'+mid.group(1),
        'modifierId': mid.group(1),
        'text': txt,
        'type': typ,
        'tier': tier.group(1) if tier else '',
    })
print('items',len(items))
from collections import Counter
print(Counter(x['type'] for x in items))
out=Path('src/TorchlightBuild.Core/Data/blending_rituals.json')
out.write_text(json.dumps({
    'source': 'https://tlidb.com/cn/Blending_Rituals',
    'fetchedAt': '2026-12-31',
    'note': '腰带调香词缀库（调香秘仪 /97 条）：按调香配方获得的中型天赋 / 核心天赋 / 异香天赋词缀。',
    'affixes': items,
}, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print('written',out,len(items))
for x in items[-8:]: print(x)
