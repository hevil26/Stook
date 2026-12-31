# Turns the approved theme designs into the app's home screens, colours and fonts.
import re,json,shutil,os,sys
SRC,FNT=sys.argv[1:3]; s=open(SRC,encoding='utf-8').read()
os.makedirs('ui/fonts',exist_ok=True)
FONTS=[('Anton','anton-latin-400',400),('Titan One','titan-one-latin-400',400),('Bowlby One','bowlby-one-latin-400',400),('Gloock','gloock-latin-400',400),('Silkscreen','silkscreen-latin-400',400),('Silkscreen','silkscreen-latin-700',700),('Alfa Slab One','alfa-slab-one-latin-400',400),('UnifrakturCook','unifrakturcook-latin-700',700),('Archivo Black','archivo-black-latin-400',400),
('Schibsted Grotesk','schibsted-grotesk-latin-wght','400 900'),('Overpass','overpass-latin-wght','100 900'),('Hanken Grotesk','hanken-grotesk-latin-wght','100 900'),('Bricolage Grotesque','bricolage-grotesque-latin-wght','200 800'),('Playfair Display','playfair-display-latin-wght','400 900')]
css='/* Fonts packed with Stook. Each one is free under the SIL Open Font License; see licences. */\n'; lic=''
seen=set()
for fam,f,w in FONTS:
    pkg=re.split('-latin',f)[0]; d=f"{FNT}/@fontsource{'-variable' if 'wght' in f else ''}/{pkg}"
    shutil.copy(f'{d}/files/{f}-normal.woff2',f'ui/fonts/{f}.woff2')
    css+=f"@font-face{{font-family:'{fam}';src:url('{f}.woff2') format('woff2');font-weight:{w};font-display:block}}\n"
    if pkg not in seen: seen.add(pkg); lic+=f"===== {fam} =====\n"+open(f'{d}/LICENSE',encoding='utf-8').read().strip()+'\n\n'
open('ui/fonts/fonts.css','w').write(css); os.makedirs('licences',exist_ok=True); open('licences/Fonts.txt','w',encoding='utf-8').write(lic)
themes=re.findall(r'^\.(mix|notes|sun|blocks|toon|glow|clay|console|pins|news|chalk)(\{--.*\})$',s,re.M); assert len(themes)==11
open('ui/themes.css','w').write('/* The colours, letters and corners of every theme. Change a value here to change the look. */\n'+'\n'.join('.'+a+b for a,b in themes)+'\n')
js=s[s.index('<script type="text/x-dc"'):]
def grab(n): i=js.index('const '+n+' = ')+len('const '+n+' = '); j=js.index(';\n',i); return js[i:j]
IDS=[(g,re.findall(r"^\['(\w+)', '([^']+)'",b,re.M)) for g,b in re.findall(r"\['([^']+)', \[\n(.*?)\]\]\]",grab('G'),re.S)]
assert sum(len(x[1]) for x in IDS)==31
pal={}
for k,v in re.findall(r"^(\w+): (\[\[.*?\]\]),?$",grab('TH'),re.M): pal[k]=json.loads(v.replace("'",'"'))
icons=json.loads(grab('IC').replace("'",'"'))
hello=dict(re.findall(r"(\w+): '([^']+)'",grab('CLASSIC')))
def clean(h):
    h=re.sub(r'\s*onClick="\{\{go\.(\w+)\}\}"',r' data-go="\1"',h); h=re.sub(r'\s*onClick="\{\{g(\d)\.open\}\}"',r' data-group="\1"',h)
    h=h.replace('onClick="{{openSample}}"','data-act="open"').replace('onClick="{{openSettings}}"','data-act="settings"').replace('Open the sample PDF','Open a PDF')
    assert '{{' not in h,re.findall(r'\{\{.*?\}\}',h)[:4]
    return h.strip()
homes={}
for k,h in re.findall(r'<sc-if value="\{\{home_(\w+)\}\}"[^>]*>\n(.*?)\n</sc-if>\n',s,re.S): homes[k]=clean(h)
GEAR='<svg width="22" height="22" viewBox="0 0 22 22" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true" style="margin-right: 9px"><path d="M3 6h9M17 6h2M3 16h3M11 16h8M14.5 6a2.5 2.5 0 1 0-.01 0M8.5 16a2.5 2.5 0 1 0-.01 0"/></svg>'
for k in ('blocks','console','pins','news'):
    pic=re.search(r'<sc-if value="\{\{is_'+k+r'\}\}"[^>]*>(<svg.*?</svg>)</sc-if>',s,re.S).group(1)
    cols=''
    for c in range(4):
        cols+='<div class="col">'
        for g in (c*2,c*2+1):
            bg,fg=pal[k][g][:2]
            cols+=f'<section class="sheet" style="color: {fg}"><div class="drop" aria-hidden="true"><div class="lay"><i style="background: {bg}"></i></div></div><div class="pin" aria-hidden="true"></div><div class="over"><h2>{IDS[g][0]}<svg width="34" height="34" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="{icons[g]}"/></svg></h2>'+''.join(f'<button type="button" class="tl" data-go="{a}">{b}</button>' for a,b in IDS[g][1])+'</div></section>'
        if c==3: cols+='<p style="margin: 0; padding: 4px 24px 0; color: var(--soft)">You can also drop a file anywhere in this window.</p>'
        cols+='</div>'
    homes[k]=f'<div class="classic"><button type="button" class="quiet" data-act="settings" style="position: absolute; top: 24px; right: 36px; z-index: 2">{GEAR}Settings</button><div class="top"><div class="lead"><div class="mark">Stook</div><h1>{hello[k]}</h1><div class="start"><button type="button" class="paper" data-act="open"><span class="lay"><i style="background: var(--accent)"></i></span><span class="over">Open a PDF</span></button><span>Your files stay on this laptop.</span></div></div><div class="pic">{pic}</div></div><div class="cols">{cols}</div></div>'
assert len(homes)==11
for k,h in homes.items(): assert len(set(re.findall(r'data-go="(\w+)"',h)))==31,k
looks=json.loads(grab('LOOKS'))
D=lambda o:json.dumps(o,ensure_ascii=False)
open('ui/homes.js','w',encoding='utf-8').write('// The eleven home screens, one for each theme. Made from the approved designs.\nwindow.HOMES = {\n'+',\n'.join(D(k)+': '+D(h) for k,h in homes.items())+'\n};\nwindow.PALETTES = '+D(pal)+';\nwindow.ICONS = '+D(icons)+';\nwindow.LOOKS = '+D(looks)+';\nwindow.GROUPS = '+D(IDS)+';\n')
print({k:len(v) for k,v in homes.items()}, sum(os.path.getsize('ui/fonts/'+f) for f in os.listdir('ui/fonts'))//1024,'KB fonts')
