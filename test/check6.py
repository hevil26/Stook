# Making scans searchable, and comparing two PDFs.
# Standard library only. Needs test/out/Server.exe (server.ps1); the scans are drawn by PowerShell's System.Drawing.
import os,sys,shutil,subprocess,threading,time,hashlib,collections
sys.dont_write_bytecode=True
import samples, check5 as c5
from check5 import T,part,post,call,nxt,opened,doc,save,read,Img,changed,matrix

S=os.path.join(samples.WORK,'six'); V=os.path.join(S,'out'); D=os.path.join(S,'data'); TMP=os.path.join(samples.WORK,'tmp')
c5.B='http://127.0.0.1:8128'; c5.V=V   # check5's helpers then talk to our server and save into our folder
LONG=os.path.join(samples.PDF,'Long book.pdf'); PW='scan 7'
src=lambda n: os.path.join(S,n+'.pdf')

# ---- scanned pages
LINES=['The morning train left the station at half past seven.',
       'A tall lighthouse stands near the old stone harbour.',
       'Please bring your ticket and a warm coat for the journey.',
       'Our garden grows apples, carrots and sweet yellow corn.',
       'Price list for the small shop on the corner',
       'Bread 45.50     Butter 128.00     Honey 260.75',
       'Coffee 310.00     Sugar 52.25     Lemons 18.40',
       'The meeting was held on 14 March 2026 in the library.',
       'Children played football while their parents watched.',
       'Every evening the river turns gold under the bridge.']
# word by word as a path, so the ink box of every word is known exactly (the noisy page is turned 1 degree)
DRAW=r'''$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$d=$PSScriptRoot; $W=1654; $H=2339
$lines=[IO.File]::ReadAllLines("$d\lines.txt")
$font=New-Object Drawing.FontFamily 'Times New Roman'
$fmt=[Drawing.StringFormat]::GenericTypographic
$codec=[Drawing.Imaging.ImageCodecInfo]::GetImageEncoders()|?{$_.MimeType -eq 'image/jpeg'}
$q=New-Object Drawing.Imaging.EncoderParameters 1
$q.Param[0]=New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality),([long]85)
$truth=New-Object Collections.Generic.List[string]
foreach($name in 'clean','noisy','blank'){
  $b=New-Object Drawing.Bitmap $W,$H,([Drawing.Imaging.PixelFormat]::Format24bppRgb)
  $g=[Drawing.Graphics]::FromImage($b); $g.SmoothingMode='AntiAlias'; $g.Clear([Drawing.Color]::White)
  $turn=New-Object Drawing.Drawing2D.Matrix
  if($name -eq 'noisy'){
    $g.Clear([Drawing.Color]::FromArgb(232,232,232)); $r=New-Object Random 5
    foreach($i in 1..40000){$v=$r.Next(185,225); $br=New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb($v,$v,$v)); $g.FillRectangle($br,$r.Next($W),$r.Next($H),2,2); $br.Dispose()}
    $turn.RotateAt(1,(New-Object Drawing.PointF ($W/2),($H/2)))
  }
  if($name -ne 'blank'){
    $n=0
    foreach($line in $lines){
      $size=40+($n%3)*5; $x=[single]150; $y=[single](180+$n*190)
      foreach($word in ($line -split ' +')){
        $p=New-Object Drawing.Drawing2D.GraphicsPath
        $p.AddString($word,$font,0,$size,(New-Object Drawing.PointF $x,$y),$fmt)
        $x=$p.GetBounds().Right+$size*0.3
        $p.Transform($turn); $g.FillPath([Drawing.Brushes]::Black,$p); $k=$p.GetBounds()
        $truth.Add([string]::Format([Globalization.CultureInfo]::InvariantCulture,"{0}`t{1}`t{2}`t{3}`t{4}`t{5}",$name,$word,$k.X/$W,$k.Y/$H,$k.Width/$W,$k.Height/$H))
      }
      $n++
    }
  }
  $b.Save("$d\$name.jpg",$codec,$q); $g.Dispose(); $b.Dispose()
}
[IO.File]::WriteAllLines("$d\truth.txt",$truth)
'''
TRUTH={}
def draw():
    with open(os.path.join(S,'lines.txt'),'w') as f: f.write('\n'.join(LINES))
    ps=os.path.join(S,'draw.ps1')
    with open(ps,'w') as f: f.write(DRAW)
    subprocess.run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',ps],check=True)
    with open(os.path.join(S,'truth.txt'),encoding='utf-8-sig') as f:
        for line in f.read().splitlines():
            n,w,*box=line.split('\t'); TRUTH.setdefault(n,[]).append((w,[float(v) for v in box]))

# name: (MediaBox, /Rotate, CropBox): the reader always sees an upright 595 x 842 page
CUT=(60,80,655,922); BIG=(0,0,700,950); SIDE=(0,0,842,595); A4=(0,0,595,842)
KINDS={'turn90':(SIDE,90,None),'turn180':(A4,180,None),'turn270':(SIDE,270,None),'crop':(BIG,0,CUT),'crop90':((0,0,950,700),90,(60,80,902,675))}
def scan_pdf(name,pages,kind=(A4,0,None)):
    """pages: 'clean', 'noisy', 'blank' (a full-page JPEG) or 'text' (real words)"""
    media,rot,cut=kind; b=samples.B(); b.add(samples.F); kids=[]
    for p in pages:
        res='/Font << /F 3 0 R >>'
        if p=='text': body='BT /F 14 Tf 60 760 Td (This page already has real words) Tj ET'
        else:
            with open(os.path.join(S,p+'.jpg'),'rb') as f: j=f.read()
            im=b.st('/Type /XObject /Subtype /Image /Width 1654 /Height 2339 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Filter /DCTDecode',j)
            res+=f' /XObject << /I {im} 0 R >>'; body='q 595 0 0 842 0 0 cm /I Do Q'
        c=b.st('',('q %d %d %d %d %d %d cm\n'%matrix(rot,cut or media)+body+'\nQ').encode())
        more=(f'/Rotate {rot} ' if rot else '')+('/CropBox [%d %d %d %d]'%cut if cut else '')
        kids.append(b.add('<< /Type /Page /Parent 2 0 R /MediaBox [%d %d %d %d] '%media+f'/Resources << {res} >> /Contents {c} 0 R {more} >>'))
    b.save(src(name),kids)

# ---- reading words
norm=lambda w: w.strip('.,;:!?"\'()').casefold()
words=lambda id,p=0: [[w[0].strip()]+w[1:] for w in call('/api/words',{'id':id,'page':p})['words'] if w[0].strip()]
box=lambda b: [b[k] for k in 'xywh'] if isinstance(b,dict) else list(b)[:4]
def recognised(label,got,truth,need):
    have=collections.Counter(norm(w[0]) for w in got); want=collections.Counter(norm(w) for w,_ in truth)
    share=sum((have&want).values())/sum(want.values())
    T(f'{label}: at least {need:.0%} of the words are read',share>=need,(f'{share:.1%}',list((want-have))[:12]))
    T(f'{label}: no words added twice or invented',len(got)<=1.1*len(truth),(len(got),len(truth)))
def on_picture(label,got,truth):
    off=[]; n=0
    for w,(x,y,ww,h) in truth:
        same=[g for g in got if norm(g[0])==norm(w)]
        if not same: continue
        g=min(same,key=lambda g: abs(g[1]-x)+abs(g[2]-y)); n+=1
        # sides and middle line: a text box is as tall as its font, not as its ink
        if abs(g[1]-x)>.012 or abs(g[1]+g[3]-x-ww)>.012 or abs(g[2]+g[4]/2-y-h/2)>.01 or not .5*h<g[4]<3*h: off.append((w,[round(v,3) for v in g[1:5]],[round(v,3) for v in (x,y,ww,h)]))
    T(f'{label}: every box sits on its word',n>0 and not off,(n,len(off),off[:4]))
def same_look(label,a,b,p=0):
    x,y=Img(a,p),Img(b,p); c=changed(x,y,24)
    T(f'{label}: page {p+1} looks unchanged',len(c)<=.0002*x.w*x.h,len(c))
def scanned(name,out=None):
    d=doc(src(name)); q=save((out or name+' searchable')+'.pdf','scan',id=d['id']); return d,doc(q),q

def scan_page(name,need):
    d,z,_=scanned(name); T(f'{name}: sample has no words',not words(d['id']))
    T(f'{name}: same pages and sizes',z['pages']==1 and all(abs(a-b)<1 for a,b in zip(z['sizes'],d['sizes'])),(d['sizes'],z['sizes']))
    same_look(name,d['id'],z['id']); got=words(z['id'])
    recognised(name,got,TRUTH[name],need); on_picture(name,got,TRUTH[name])
    r=call('/api/find',{'id':z['id'],'text':'lighthouse','from':0}); at=next(b for w,b in TRUTH[name] if w=='lighthouse')
    hit=[box(b) for h in r.get('hits',[]) if h['page']==0 for b in h['boxes']]
    T(f'{name}: search finds the word where it is',any(abs(b[0]-at[0])<.015 and abs(b[1]+b[3]/2-at[1]-at[3]/2)<.015 for b in hit),(r,at))
def scan_kind(kind):
    scan_pdf(kind,['clean'],KINDS[kind]); scan_pdf(kind+' upright',['clean'])
    d,z,_=scanned(kind)
    T(f'{kind}: sample shows upright, like the plain scan',len(changed(Img(d['id']),Img(doc(src(kind+' upright'))['id']),60))<2000)
    same_look(kind,d['id'],z['id']); got=words(z['id'])
    recognised(kind,got,TRUTH['clean'],.95); on_picture(kind,got,TRUTH['clean'])
def scan_mixed():
    d,z,q=scanned('mixed'); T('mixed: all pages kept',z['pages']==3,z)
    for p in range(3): same_look('mixed',d['id'],z['id'],p)
    T('mixed: the scanned page gets words',len(words(z['id'],0))>.9*len(TRUTH['clean']),len(words(z['id'],0)))
    was,now=words(d['id'],1),words(z['id'],1)
    T('mixed: the page with words stays as it was, not twice',was and [w[0].strip() for w in was]==[w[0].strip() for w in now],(was,now))
    T('mixed: the blank picture page stays without words',not words(z['id'],2),words(z['id'],2))
    again=os.path.join(V,'twice.pdf'); n=len(words(z['id'],0)); nxt(again); r=call('/api/run',{'op':'scan','id':z['id']})
    # its blank page still has no words, so a second run may save or say there is nothing to do
    T('mixed: a second run adds no words twice',len(words(doc(r['path'])['id'],0))==n if 'path' in r else r.get('code')=='hastext',r)
def refused(label,path,code):
    d=doc(path); q=os.path.join(V,label+'.pdf'); nxt(q)
    st,body=post('/api/run',{'op':'scan','id':d['id']})
    T(f'{label}: HTTP 400, code "{code}", nothing saved',st==400 and f'"{code}"'.encode() in body and not os.path.exists(q),(st,body[:200]))
def has_text():
    scan_pdf('words only',['text','text']); refused('every page has words',src('words only'),'hastext')
    _,z,q=scanned('noisy','once'); refused('an already searchable scan',q,'hastext')
def progress():
    good=lambda r: all(isinstance(r.get(k),int) for k in ('done','total')) and 0<=r['done']<=r['total']
    r=call('/api/progress',{}); T('progress answers before a scan',good(r),r)
    scan_pdf('six pages',['clean']*6); d=doc(src('six pages')); q=os.path.join(V,'six searchable.pdf'); nxt(q); res={}
    def go():
        try: res.update(call('/api/run',{'op':'scan','id':d['id']}))
        except Exception as e: res['failed']=repr(e)
    t=threading.Thread(target=go); t.start(); seen=[]
    while t.is_alive():
        r=call('/api/progress',{})
        if t.is_alive(): seen.append(r)
        time.sleep(.05)
    t.join(); T('the six-page scan is saved','path' in res and doc(res['path'])['pages']==6,res)
    T('progress answers while a scan runs',seen and all(map(good,seen)) and any(r['total']>0 for r in seen),seen[:5])
    r=call('/api/progress',{}); T('progress answers after a scan',good(r),r)
def locked_scan():
    d=doc(src('clean')); q=save('locked scan.pdf','lock',id=d['id'],password=PW)
    shutil.copy(q,src('locked'))
    k=doc(src('locked'),PW); p=save('locked searchable.pdf','scan',id=k['id'])
    r=opened(p); z=doc(p,PW)
    T('a locked scan keeps its password',r.get('code')=='password' and len(words(z['id']))>.9*len(TRUTH['clean']),(r,z))
def original():
    d=doc(src('clean')); was=read(src('clean')); nxt(src('clean')); st,body=post('/api/run',{'op':'scan','id':d['id']})
    T('refuses to save onto the source',st==400 and b'"original"' in body and read(src('clean'))==was,(st,body[:200]))

# ---- comparing
def text_pdf(name,pages,font='Helvetica',size=13):
    """pages: lists of rows; a row is a string or a list of table cells"""
    b=samples.B(); b.add(samples.F.replace('Helvetica',font)); kids=[]
    for rows in pages:
        s=''
        for k,row in enumerate(rows):
            for i,cell in enumerate([row] if isinstance(row,str) else row):
                s+=f'BT /F {size} Tf {60+i*160} {790-k*24} Td ({samples.esc(cell)}) Tj ET\n'
        kids.append(samples.page(b,'',s))
    b.save(src(name),kids)
BASE=['The ferry crosses the bay every morning.','Fishermen mend their nets beside the harbour.',
      'Tickets are sold at a wooden kiosk.','Gulls follow the boat looking for bread.','The captain rings a brass bell before leaving.']
TABLE=[['Item','Count','Price'],['Apples','12','45'],['Pears','30','60'],['Plums','8','75']]
NEW='Nobody expected heavy snow during April.'
ENTRY=[f'{a} {b} reported {c} yesterday.' for a,b,c in zip('Alice Bruno Carla Deepak Elena Farid Grace Hassan Irene Jonas Kiran Lucia'.split(),
    'Ahmed Baker Costa Dutta Evans Fischer Gupta Haddad Ivanov Jensen Kapoor Lopez'.split(),'rain fog hail frost thunder drizzle sleet sunshine mist wind dew cloud'.split())]
EXTRA=['Surveyors measured quarry walls.','Painters varnished seven wardrobes.','Nurses counted spare blankets.']
def compare_samples():
    text_pdf('base',[BASE])
    shutil.copy(src('base'),src('same'))
    allw=' '.join(BASE).split(); text_pdf('reflow',[[' '.join(allw[i:i+3]) for i in range(0,12,3)],[' '.join(allw[i:i+5]) for i in range(12,len(allw),5)]],'Times-Roman',17)
    text_pdf('replaced',[[BASE[0],BASE[1].replace('harbour','lagoon')]+BASE[2:]])
    text_pdf('added',[BASE[:2]+[NEW]+BASE[2:]]); text_pdf('removed',[BASE[:2]+BASE[3:]])
    text_pdf('case',[BASE[:2]+[BASE[2].replace('wooden','Wooden')]+BASE[3:]])
    text_pdf('table',[TABLE]); text_pdf('table2',[[TABLE[0],TABLE[1],['Pears','31','60'],TABLE[3]]])
    cut=lambda rows: [rows[i:i+8] for i in range(0,len(rows),8)]
    text_pdf('moved',cut(ENTRY)); text_pdf('moved2',cut(EXTRA+ENTRY))
    text_pdf('other',[[f'{w} {w} quartz violin.' for w in ('Zebra','Mango','Copper','Velvet')]]*3)
    with open(LONG,'rb') as f: chunks=f.read().split(b'endstream')   # chunk i holds page i's words
    for p,old,new in LONGCHANGES:  # same length, so no offset in the file moves
        at=chunks[p].index(b'(Line 5:'); chunks[p]=chunks[p][:at]+chunks[p][at:].replace(old.encode(),new.encode(),1)
    with open(src('long changed'),'wb') as f: f.write(b'endstream'.join(chunks))
LONGCHANGES=[(2,'oranges','peaches'),(76,'smelled','reminds'),(199,'train','coach'),(310,'dust','smog'),(418,'warm','damp')]

toks=lambda s: [norm(w) for w in (s or '').split() if norm(w)]
def compare(a,b,pa=None,pb=None):
    x=doc(pa or src(a)); y=doc(pb or src(b)); t=time.time(); r=call('/api/compare',{'a':x['id'],'b':y['id']})
    if 'changes' not in r: raise RuntimeError(f'no changes list: {r}')
    return r,x['id'],y['id'],time.time()-t
def boxed(id,boxes):
    """the words whose middle lies under the boxes, in reading order"""
    out=[]; pages={}
    for p in sorted({b['page'] for b in boxes}):
        for w in words(id,p):
            cx,cy=w[1]+w[3]/2,w[2]+w[4]/2
            if any(b['page']==p and b['x']-.003<=cx<=b['x']+b['w']+.003 and b['y']-.003<=cy<=b['y']+b['h']+.003 for b in boxes): out+=toks(w[0])
    return out
def one(label,a,b,kind,old,new):
    r,x,y,_=compare(a,b); c=r['changes']
    ok=len(c)==1 and r.get('same') is False and c[0]['kind']==kind and toks(c[0].get('old'))==toks(old) and toks(c[0].get('new'))==toks(new)
    T(f'{label}: exactly one "{kind}" change with the right words',ok,r)
    if len(c)!=1: T(f'{label}: boxes lie on the changed words',False,'not one change'); return
    got=[boxed(i,c[0].get(k) or []) for i,k,w in ((x,'a',old),(y,'b',new)) if w]
    T(f'{label}: boxes lie on the changed words',got==[toks(w) for w in (old,new) if w],(got,c[0]))
def cmp_same():
    for n,label in (('base','the same file'),('same','a copy'),('reflow','other line breaks, font and pages')):
        r,*_=compare('base',n); T(f'compare {label}: same, no changes',r.get('same') is True and r['changes']==[],r)
def cmp_edits():
    one('word replaced','base','replaced','changed','harbour.','lagoon.')
    one('sentence added','base','added','added','',NEW)
    one('sentence removed','base','removed','removed',BASE[2],'')
    one('upper case','base','case','changed','wooden','Wooden')
    one('number in a table row','table','table2','changed','30','31')
    one('text pushed to another page','moved','moved2','added','',' '.join(EXTRA))
def cmp_different():
    r,_,_,t=compare('base','other'); T('two different files: at least one change',r.get('same') is False and len(r['changes'])>=1,r)
    T('two different files: within 10 seconds',t<10,t)
def cmp_long():
    r,x,y,t=compare(None,'long changed',pa=LONG); c=r['changes']
    T('long files: within 20 seconds',t<20,t)
    T('long files: exactly 5 changes',len(c)==5 and r.get('same') is False,(len(c),c[:8]))
    got=[(v['kind'],toks(v.get('old')),toks(v.get('new')),{b['page'] for b in v['a']},{b['page'] for b in v['b']}) for v in c]
    want=[('changed',[o],[n],{p},{p}) for p,o,n in LONGCHANGES]
    T('long files: the right words on the right pages',got==want,got[:6])
    T('long files: boxes lie on the changed words',len(c)==5 and all(boxed(x,v['a'])==[o] and boxed(y,v['b'])==[n] for v,(_,o,n) in zip(c,LONGCHANGES)),c[:5])
def cmp_notext():
    w=doc(src('base'))['id']; e=doc(src('empty'))['id']
    for label,a,b in (('older',e,w),('newer',w,e)):
        st,body=post('/api/compare',{'a':a,'b':b}); T(f'compare, {label} file has no words: HTTP 400, code "notext"',st==400 and b'"notext"' in body,(st,body[:200]))

def main():
    if samples.missing(): samples.make_all()
    for d in (V,D): shutil.rmtree(d,ignore_errors=True)
    for d in (V,D,TMP): os.makedirs(d,exist_ok=True)
    os.environ['TEMP']=os.environ['TMP']=TMP
    draw()
    for n,p in (('clean',['clean']),('noisy',['noisy']),('mixed',['clean','text','blank']),('empty',['blank'])): scan_pdf(n,p)
    compare_samples()
    made=[src(n) for n in ('clean','noisy','mixed','empty','base','same','reflow','replaced','added','removed','case','table','table2','moved','moved2','other','long changed')]+[LONG]
    hashes=lambda: {p:hashlib.md5(read(p)).hexdigest() for p in made}
    before=hashes(); O=os.path.join(samples.HERE,'out')
    s=subprocess.Popen([os.path.join(O,'Server.exe'),os.path.join(os.path.dirname(samples.HERE),'ui'),D,'8128'],cwd=O,stdout=subprocess.PIPE); s.stdout.readline()
    try:
        part('scan, clean page',lambda: scan_page('clean',.95))
        part('scan, grey noisy crooked page',lambda: scan_page('noisy',.85))
        for k in KINDS: part('scan, '+k,lambda: scan_kind(k))
        for n,f in (('scan, mixed pages',scan_mixed),('scan, nothing to do',has_text),('scan progress',progress),('scan, locked',locked_scan),
                    ('scan onto the source',original),('compare, no change',cmp_same),('compare, edits',cmp_edits),
                    ('compare, different files',cmp_different),('compare, 420 pages',cmp_long),('compare, no words',cmp_notext)): part(n,f)
        T('samples untouched',hashes()==before,[os.path.basename(p) for p,h in hashes().items() if before[p]!=h])
        def leftovers():
            for i in c5.used: post('/api/close',{'id':i})
            left=[f for _,_,fs in os.walk(D) for f in fs if f.startswith('stook-')]; T('no leftovers',not left,left)
        part('leftovers',leftovers)
    finally: s.kill()
    print(c5.ok,'passed',c5.bad,'failed')
    sys.exit(1 if c5.bad else 0)

if __name__=='__main__': main()
