# Adding, stamping, cropping, document details, forms, blacking out and certificate signing.
# Standard library only. Needs test/out/Server.exe (server.ps1).
import json,urllib.request,urllib.error,subprocess,os,shutil,re,hashlib,sys,struct,zlib
sys.dont_write_bytecode=True
import samples
HERE=samples.HERE
S=os.path.join(samples.WORK,'five'); V=os.path.join(S,'out'); D=os.path.join(S,'data'); TMP=os.path.join(samples.WORK,'tmp')
B='http://127.0.0.1:8126'; LOCKED=os.path.join(samples.PDF,'Locked.pdf')
PFX=os.path.join(S,'signer.pfx'); PNG=os.path.join(S,'stamp.png'); PFXPW='test only 5'
SECRET='Zebrasecret'; HINDI='अनु राज ₹500'

# ---- samples
def matrix(rot,box):
    """visible coordinates (origin bottom left, as the reader sees the page) to the page's own"""
    x0,y0,x1,y1=box
    return {0:(1,0,0,1,x0,y0),90:(0,1,-1,0,x1,y0),180:(-1,0,0,-1,x1,y1),270:(0,-1,1,0,x0,y1)}[rot]
A4=(0,0,595,842); BIG=(0,0,700,900); CUT=(60,80,560,780)
# name: (MediaBox, /Rotate, CropBox or None, pages)
KINDS={'plain':(A4,0,None,3),'turn90':(A4,90,None,2),'turn180':(A4,180,None,2),'turn270':(A4,270,None,2),'crop':(BIG,0,CUT,2),'crop90':(BIG,90,CUT,2)}
def visible(kind):
    media,rot,cut,_=KINDS[kind]; x0,y0,x1,y1=cut or media
    return (y1-y0,x1-x0) if rot in (90,270) else (x1-x0,y1-y0)
def page(b,media,rot,cut,body,annots=''):
    """body is written in visible coordinates"""
    s=b.st('',('q %d %d %d %d %d %d cm\n'%matrix(rot,cut or media)+body+'\nQ').encode('latin-1'))
    more=(f'/Rotate {rot} ' if rot else '')+('/CropBox [%d %d %d %d] '%cut if cut else '')+(f'/Annots [{annots}]' if annots else '')
    return b.add('<< /Type /Page /Parent 2 0 R /MediaBox [%d %d %d %d] '%media+f'/Resources << /Font << /F 3 0 R >> >> /Contents {s} 0 R {more} >>')
def text_at(x,y,s,size=14): return f'0 0 0 rg BT /F {size} Tf {x:.1f} {y:.1f} Td ({s}) Tj ET\n'
src=lambda n: os.path.join(S,n+'.pdf')

def plain_sample(kind):
    media,rot,cut,n=KINDS[kind]; w,h=visible(kind); b=samples.B(); b.add(samples.F); kids=[]
    for i in range(n):
        body=(f'1 0 0 rg {.2*w:.1f} {.64*h:.1f} {.1*w:.1f} {.06*h:.1f} re f\n'     # red mark: x .2-.3, y .30-.36 from the top
              f'0.6 0.8 1 rg 220 {h-370} 120 120 re f\n'                          # blue patch behind the photo
              +text_at(60,.22*h,f'KEEPWORDS Page marker {i+1}'))
        kids.append(page(b,media,rot,cut,body))
    b.save(src(kind),kids)

def black_sample(name,media,rot,cut,full):
    """page 2 holds the secret; with full it is also in the title, a bookmark, a note and a filled box"""
    x0,y0,x1,y1=cut or media; w,h=(y1-y0,x1-x0) if rot in (90,270) else (x1-x0,y1-y0)
    b=samples.B(); b.add(samples.F)
    link=b.add('x'); one=page(b,media,rot,cut,text_at(60,.8*h,'PUBLICWORDS page one'),f'{link} 0 R'); annots=[]; extra=''
    body=text_at(60,.65*h,f'{SECRET} account')+text_at(60,.1*h,'OUTSIDEWORDS stay visible')
    if full:
        def form(t):
            return b.st('/Type /XObject /Subtype /Form /BBox [0 0 220 30] /Resources << /Font << /F 3 0 R >> >>',f'BT /F 12 Tf 4 8 Td ({t}) Tj ET'.encode())
        note=b.add(f'<< /Type /Annot /Subtype /FreeText /Contents ({SECRET} note) /DA (/F 12 Tf 0 g) /AP << /N {form(SECRET+" note")} 0 R >> /Rect [300 480 520 510] /F 4 >>')
        box=b.add(f'<< /Type /Annot /Subtype /Widget /FT /Tx /T (acct) /V ({SECRET}) /DA (/F 12 Tf 0 g) /AP << /N {form(SECRET)} 0 R >> /Rect [60 420 280 450] /F 4 >>')
        annots=[f'{note} 0 R',f'{box} 0 R']; extra=f'/AcroForm << /Fields [{box} 0 R] /DR << /Font << /F 3 0 R >> >> >>'
    two=page(b,media,rot,cut,body,' '.join(annots))
    b.o[link-1]=f'<< /Type /Annot /Subtype /Link /Rect [60 400 200 420] /Dest [{two} 0 R /Fit] >>'.encode()
    info=None
    if full:
        root=b.add('x'); mark=b.add(f'<< /Title ({SECRET} chapter) /Parent {root} 0 R /Dest [{two} 0 R /Fit] >>')
        b.o[root-1]=f'<< /Type /Outlines /First {mark} 0 R /Last {mark} 0 R /Count 1 >>'.encode()
        info=b.add(f'<< /Title ({SECRET} report) >>'); extra+=f' /Outlines {root} 0 R'
    b.save(src(name),[one,two],extra)
    if info:  # the trailer comes after the xref table, so no offset moves
        d=read(src(name)).replace(b'/Root 1 0 R >>',b'/Root 1 0 R /Info %d 0 R >>'%info)
        with open(src(name),'wb') as f: f.write(d)

# name: (x0, y0, x1, y1) in points on the 595 x 842 form, origin bottom left
FORM={'who':(60,700,360,726),'naam':(60,650,360,676),'ok':(60,600,80,620),'pick1':(60,550,80,570),'pick2':(100,550,120,570),'colour':(60,490,260,514),'ro':(60,440,360,466)}
def form_sample():
    b=samples.B(); b.add(samples.F)
    ap=lambda w,h,c: b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 {w} {h}] /Resources << /Font << /F 3 0 R >> >>',c.encode())
    on=ap(20,20,'0 g 4 4 12 12 re f'); off=ap(20,20,'')
    rect=lambda n: '/Type /Annot /Subtype /Widget /F 4 /Rect [%d %d %d %d]'%FORM[n]
    tx=lambda n,more='': b.add(f'<< {rect(n)} /FT /Tx /T ({n}) /DA (/F 14 Tf 0 g) {more} >>')
    who=tx('who'); naam=tx('naam')
    ok_=b.add(f'<< {rect("ok")} /FT /Btn /T (ok) /V /Off /AS /Off /AP << /N << /Yes {on} 0 R /Off {off} 0 R >> >> >>')
    group=b.add('x')
    kids=[b.add(f'<< {rect(n)} /Parent {group} 0 R /AS /{a} /AP << /N << /{s} {on} 0 R /Off {off} 0 R >> >> >>') for n,s,a in (('pick1','A','A'),('pick2','B','Off'))]
    b.o[group-1]=f'<< /FT /Btn /Ff 49152 /T (pick) /V /A /Kids [{kids[0]} 0 R {kids[1]} 0 R] >>'.encode()
    colour=b.add(f'<< {rect("colour")} /FT /Ch /Ff 131072 /T (colour) /Opt [(Red) (Green) (Blue)] /DA (/F 14 Tf 0 g) >>')
    ro=tx('ro',f'/Ff 1 /V (fixed) /AP << /N {ap(300,26,"BT /F 14 Tf 2 8 Td (fixed) Tj ET")} 0 R >>')
    annots=[who,naam,ok_,*kids,colour,ro]; fields=[who,naam,ok_,group,colour,ro]
    s=page(b,A4,0,None,text_at(60,760,'KEEPWORDS form'),' '.join(f'{a} 0 R' for a in annots))
    b.save(src('form'),[s],f'/AcroForm << /Fields [{" ".join(f"{a} 0 R" for a in fields)}] /NeedAppearances true /DR << /Font << /F 3 0 R >> >> >>')
    # one box on a turned page: visible 842 x 595, box at x 60-360, 100-126 from the top
    b=samples.B(); b.add(samples.F)
    f=b.add('<< /Type /Annot /Subtype /Widget /F 4 /FT /Tx /T (side) /DA (/F 14 Tf 0 g) /MK << /R 90 >> /Rect [100 60 126 360] >>')
    b.save(src('formturn'),[page(b,A4,90,None,text_at(60,100,'KEEPWORDS turned form'),f'{f} 0 R')],f'/AcroForm << /Fields [{f} 0 R] /NeedAppearances true /DR << /Font << /F 3 0 R >> >> >>')

def png_sample():
    """white with a black square in the middle"""
    raw=b''.join(b'\0'+b''.join(b'\0\0\0' if 30<=x<70 and 30<=y<70 else b'\xff\xff\xff' for x in range(100)) for y in range(100))
    part=lambda t,d: struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
    with open(PNG,'wb') as f: f.write(b'\x89PNG\r\n\x1a\n'+part(b'IHDR',struct.pack('>IIBBBBB',100,100,8,2,0,0,0))+part(b'IDAT',zlib.compress(raw))+part(b'IEND',b''))

def make_pfx():
    """self-signed, made in memory: no Windows certificate store is touched"""
    ps=("$ErrorActionPreference='Stop';$r=[Security.Cryptography.RSA]::Create(2048);"
        "$q=New-Object Security.Cryptography.X509Certificates.CertificateRequest('CN=Stook Test',$r,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1);"
        "$c=$q.CreateSelfSigned([DateTimeOffset]::Now.AddDays(-1),[DateTimeOffset]::Now.AddDays(30));"
        "[IO.File]::WriteAllBytes($env:STOOK_PFX,$c.Export('Pfx',$env:STOOK_PFXPW))")
    subprocess.run(['powershell','-NoProfile','-Command',ps],check=True,env=dict(os.environ,STOOK_PFX=PFX,STOOK_PFXPW=PFXPW))

def make():
    os.makedirs(S,exist_ok=True)
    for k in KINDS: plain_sample(k)
    black_sample('black',A4,0,None,True); black_sample('black90',A4,90,None,False); black_sample('blackcrop',BIG,90,CUT,False)
    form_sample(); png_sample()
NAMES=[*KINDS,'black','black90','blackcrop','form','formturn']

# ---- talking to the server
ok=bad=0
def T(n,c,x=''):
    global ok,bad
    if c: ok+=1; print('ok  ',n)
    else: bad+=1; print('FAIL',n,ascii(x)[:500])
def part(n,f):
    print('--',n)
    try: f()
    except Exception as e: T(n+' could be checked',False,repr(e))
def post(p,d):
    b=d.encode() if isinstance(d,str) else json.dumps(d).encode()
    try: r=urllib.request.urlopen(urllib.request.Request(B+p,data=b),timeout=60)
    except urllib.error.HTTPError as e: r=e
    return r.status if hasattr(r,'status') else r.code, r.read()
call=lambda p,d: json.loads(post(p,d)[1])
nxt=lambda q: post('/test/next',q)
used=set()
def opened(path,pw=None):
    d=call('/api/open',{'path':path,'password':pw})
    if 'id' in d: used.add(d['id'])
    return d
def doc(path,pw=None):
    d=opened(path,pw)
    if 'id' not in d: raise RuntimeError(f'cannot open {os.path.basename(path)}: {d}')
    return d
def save(_to,_op,**k):
    q=os.path.join(V,_to); nxt(q); r=call('/api/run',dict(k,op=_op))
    if 'path' not in r or not os.path.isfile(r['path']): raise RuntimeError(f'{_op} saved nothing: {r}')
    return r['path']
def stamp(id,kind,**k):
    r=call('/api/stamp',dict(k,id=id,kind=kind))
    if 'made' not in r: raise RuntimeError(f'stamp {kind}: {r}')
    used.add(r['made']['id']); return r['made']
def words(id,p=0): return ''.join(w[0] for w in call('/api/words',{'id':id,'page':p})['words']).replace(' ','')
def read(p):
    with open(p,'rb') as f: return f.read()

# ---- pictures
class Img:
    def __init__(s,id,p=0,w=600):
        b=urllib.request.urlopen(B+f'/page/{id}/{p}/{w}',timeout=60).read(); s.w=struct.unpack_from('<i',b,18)[0]; s.h=-struct.unpack_from('<i',b,22)[0]; s.b=b[56:]
    def at(s,x,y): i=(int(y*s.h)*s.w+int(x*s.w))*4; return s.b[i+2],s.b[i+1],s.b[i]
def changed(a,b,thr=30):
    """(x, y) of every pixel that differs"""
    if (a.w,a.h)!=(b.w,b.h): raise RuntimeError(f'page picture changed size {(a.w,a.h)} -> {(b.w,b.h)}')
    out=[]; n=a.w*4
    for y in range(a.h):
        p,q=a.b[y*n:(y+1)*n],b.b[y*n:(y+1)*n]
        if p!=q: out+=[(i//4,y) for i in range(0,n,4) if abs(p[i]-q[i])>thr or abs(p[i+1]-q[i+1])>thr or abs(p[i+2]-q[i+2])>thr]
    return out
def inside(p,box,s,m=3):
    x,y,w,h=box; return (x-m)*s<=p[0]+.5<=(x+w+m)*s and (y-m)*s<=p[1]+.5<=(y+h+m)*s
def placed(label,a,b,vw,boxes):
    """boxes: {name: (x,y,w,h) in points from the top left}; every change is in one, every one has a change"""
    s=a.w/vw; c=changed(a,b)
    stray=[p for p in c if not any(inside(p,bx,s) for bx in boxes.values())]
    T(f'{label}: nothing drawn outside its area',c and not stray,(len(c),len(stray),[(round(x/s),round(y/s)) for x,y in stray[:5]]))
    for n,bx in boxes.items(): k=sum(inside(p,bx,s) for p in c); T(f'{label}: {n} is there',k>7,k)
def pt(img,kind,x,y): vw,vh=visible(kind); return img.at(x/vw,y/vh)
like=lambda got,want,tol=45: all(abs(a-b)<=tol for a,b in zip(got,want))

# ---- add and sign
def item(kind,x,y,w,h,page=1,colour='#000000',**k): return dict(k,page=page,kind=kind,x=x,y=y,w=w,h=h,colour=colour)
def items(photo):
    return {'text':item('text',40,40,220,56,text='Hello there\nSecond line',size=16,font='Arial',bold=True,italic=False),
        'line':item('line',300,40,120,60,width=3),
        'rising line':item('line',40,140,120,60,width=3,up=True),
        'box outline':item('box',200,140,100,70,width=4,fill=False,colour='#008000'),
        'filled oval':item('oval',330,140,100,70,width=2,fill=True,colour='#800080'),
        'ink':item('ink',40,260,150,80,width=3,points=[[0,0,50,60,100,20,150,80]]),
        'photo':item('photo',230,260,100,100,photo=photo,clear=True),
        'filled box':item('box',360,260,80,60,width=1,fill=True,colour='#ff8000'),
        'Hindi text':item('text',40,400,260,56,text=HINDI,size=24,font='Arial',bold=False,italic=True)}
area=lambda i: (i['x'],i['y'],i['w'],i['h'])
def picture():
    r=call('/api/picture/add',{'path':PNG})
    if 'id' not in r: raise RuntimeError(f'picture not added: {r}')
    return r['id']

def looks(kind,a,z):
    """what each item must look like, at known points"""
    at=lambda x,y: pt(z,kind,x,y)
    was=lambda x,y: pt(a,kind,x,y)
    dark=lambda x,y: any(sum(at(x+i,y+j))<250 for i in range(-2,3) for j in range(-2,3))
    T(f'{kind}: line runs from top left to bottom right',dark(360,70) and dark(315,48) and like(at(405,48),was(405,48)),(at(360,70),at(315,48),at(405,48)))
    T(f'{kind}: "up" line runs from bottom left to top right',dark(55,192) and dark(145,148) and like(at(55,148),was(55,148)),(at(55,192),at(145,148),at(55,148)))
    T(f'{kind}: box without fill is only an outline',like(at(250,175),was(250,175)) and like(at(200,175),(0,128,0),80),(at(250,175),at(200,175)))
    T(f'{kind}: filled oval has its colour, not its corners',like(at(380,175),(128,0,128)) and like(at(334,144),was(334,144)),(at(380,175),at(334,144)))
    T(f'{kind}: filled box has its colour',like(at(400,290),(255,128,0)),at(400,290))
    T(f'{kind}: white in the photo is see-through',like(at(240,270),was(240,270)) and like(at(280,310),(0,0,0)),(at(240,270),at(280,310)))

def add_plain():
    vw,_=visible('plain'); d=doc(src('plain')); a=Img(d['id']); all_=items(picture())
    for n,it in all_.items():
        try:
            z=doc(save(f'add {n}.pdf','add',id=d['id'],items=[it]))
            placed(n,a,Img(z['id']),vw,{n:area(it)}); T(n+': words stay selectable','KEEPWORDS' in words(z['id']),words(z['id']))
        except Exception as e: T(n+' could be added',False,repr(e))
def add_kind(kind):
    vw,vh=visible(kind); d=doc(src(kind)); a=Img(d['id']); two=Img(d['id'],1); all_=items(picture())
    T(f'{kind}: sample shows the expected shape',abs(a.h/a.w-vh/vw)<.01,(a.w,a.h))
    z=doc(save(f'add {kind}.pdf','add',id=d['id'],items=list(all_.values()))); b=Img(z['id'])
    placed(kind,a,b,vw,{n:area(i) for n,i in all_.items()}); looks(kind,a,b)
    T(f'{kind}: other pages untouched',not changed(two,Img(z['id'],1)))
    T(f'{kind}: words stay selectable','KEEPWORDS' in words(z['id']),words(z['id']))
def add_more():
    vw,_=visible('plain'); d=doc(src('plain')); a,two=Img(d['id']),Img(d['id'],1); ph=picture()
    z=doc(save('add page two.pdf','add',id=d['id'],items=[item('box',60,60,100,50,page=2,fill=True,width=1)]))
    T('page numbers of items start at 1',not changed(a,Img(z['id'])) and changed(two,Img(z['id'],1)))
    z=doc(save('add solid photo.pdf','add',id=d['id'],items=[item('photo',230,260,100,100,photo=ph,clear=False)])); g=pt(Img(z['id']),'plain',240,270)
    T('without clear the white stays white',like(g,(255,255,255)),g)
    for kind in ('plain','turn90'):
        vw,_=visible(kind); d=doc(src(kind)); it=item('ink',60,80,150,80,width=3,points=[[0,80,60,0,150,40]])
        z=doc(save(f'sign {kind}.pdf','sign',id=d['id'],items=[it]))
        placed(f'sign on {kind}',Img(d['id']),Img(z['id']),vw,{'signature':area(it)}); T(f'sign on {kind}: words stay','KEEPWORDS' in words(z['id']))

# ---- page numbers and watermark
def region(kind,place):
    vw,vh=visible(kind); x={'l':0,'c':.3,'r':.6}[place[1]]; y={'t':0,'b':.85}[place[0]]
    return (x*vw,y*vh,.4*vw,.15*vh)
def numbered(kind,name,place='bc',style='1',first=1,start=1,text=''):
    d=doc(src(kind)); m=stamp(d['id'],'numbers',style=style,text=text,place=place,size=14,first=first,start=start)
    T(f'{name}: made has every page',m.get('pages')==KINDS[kind][3],m)
    z=doc(save(f'{name}.pdf','numbers',id=m['id'])); return d,z
def numbers():
    for place in ('tl','tc','tr','bl','bc','br'):
        d,z=numbered('plain','numbers at '+place,place)
        for p in range(3): placed(f'numbers at {place}, page {p+1}',Img(d['id'],p),Img(z['id'],p),595,{'number':region('plain',place)})
    T('numbers: words stay selectable','KEEPWORDS' in words(z['id']),words(z['id']))
def number_kinds():
    for kind in KINDS:
        if kind=='plain': continue
        for place in ('tl','br'):
            d,z=numbered(kind,f'numbers {kind} {place}',place)
            placed(f'numbers on {kind} at {place}',Img(d['id']),Img(z['id']),visible(kind)[0],{'number':region(kind,place)})
def number_styles():
    seen={}
    for style,t in (('1',''),('page',''),('of',''),('own','Sheet {n}')):
        d,z=numbered('plain','style '+style,style=style,text=t); g=Img(z['id']); seen[style]=g.b
        placed('style '+style,Img(d['id']),g,595,{'number':region('plain','bc')})
    T('the four styles look different',len(set(seen.values()))==4)
    d,z=numbered('plain','from page two',first=2,start=5)
    T('pages before "first" get no number',not changed(Img(d['id']),Img(z['id'])))
    T('pages from "first" on are numbered',all(changed(Img(d['id'],p),Img(z['id'],p)) for p in (1,2)))
    _,y=numbered('plain','from eight',first=2,start=8)
    T('"start" sets the number shown',changed(Img(z['id'],1),Img(y['id'],1)))

def marked(kind,name,strength=100,colour='#000000',slant=False):
    d=doc(src(kind)); m=stamp(d['id'],'mark',text='DRAFT',strength=strength,size=60,colour=colour,slant=slant)
    T(f'{name}: made has every page',m.get('pages')==KINDS[kind][3],m)
    z=doc(save(f'{name}.pdf','mark',id=m['id'])); return d,z
def box_of(c): xs,ys=[p[0] for p in c],[p[1] for p in c]; return (max(xs)-min(xs),max(ys)-min(ys)) if c else (0,0)
def marks():
    for kind in KINDS:
        d,z=marked(kind,'mark '+kind); c=[changed(Img(d['id'],p),Img(z['id'],p)) for p in range(KINDS[kind][3])]
        T(f'mark on {kind}: on all pages',all(len(x)>100 for x in c),[len(x) for x in c])
        w,h=box_of(c[0]); T(f'mark on {kind}: level as the reader sees it',w>2*h>0,(w,h))
        T(f'mark on {kind}: words stay selectable','KEEPWORDS' in words(z['id']),words(z['id']))
    d,flat_=marked('plain','mark flat'); _,sl=marked('plain','mark slanted',slant=True)
    a=Img(d['id']); f=box_of(changed(a,Img(flat_['id']))); s=box_of(changed(a,Img(sl['id'])))
    T('slant tilts the mark',s[1]>2*f[1],(f,s))
def mark_strength():
    d,z=marked('plain','mark faint',strength=10); a,b=Img(d['id']),Img(z['id'])
    c=changed(a,b,3); lo=min((sum(b.at((x+.5)/b.w,(y+.5)/b.h))/3 for x,y in c if sum(a.at((x+.5)/a.w,(y+.5)/a.h))>750),default=None)
    T('faint mark is light ink',lo is not None and lo>170,lo)
    T('faint mark leaves words readable','KEEPWORDS' in words(z['id']))
    _,y=marked('plain','mark strong'); g=Img(y['id']); c=changed(a,g)
    T('full strength is dark',any(sum(g.at((x+.5)/g.w,(y_+.5)/g.h))<300 for x,y_ in c),len(c))
    _,r=marked('plain','mark red',colour='#ff0000'); g=Img(r['id']); c=changed(a,g)
    T('mark has its colour',any(like(g.at((x+.5)/g.w,(y_+.5)/g.h),(255,0,0)) for x,y_ in c),len(c))

# ---- crop
CROP={'x':.1,'y':.2,'w':.5,'h':.4}
sized=lambda d,p: d['sizes'][2*p:2*p+2]
def shrunk(new,old,fx,fy): return abs(new[0]/old[0]-fx)<.01 and abs(new[1]/old[1]-fy)<.01
def red(id,x,y): g=Img(id).at(x,y); return g[0]>180 and g[1]<90 and g[2]<90
def crop():
    for kind in KINDS:
        n=KINDS[kind][3]; pages=[1,3] if n==3 else [1]; d=doc(src(kind))
        z=doc(save(f'crop {kind}.pdf','crop',id=d['id'],box=CROP,pages=pages))
        T(f'crop {kind}: chosen pages get smaller',z['pages']==n and all(shrunk(sized(z,p-1),sized(d,p-1),.5,.4) for p in pages),(d['sizes'],z['sizes']))
        T(f'crop {kind}: the others keep their size',all(shrunk(sized(z,p),sized(d,p),1,1) for p in range(n) if p+1 not in pages),z['sizes'])
        T(f'crop {kind}: the right part is kept',red(z['id'],.3,.325) and not red(z['id'],.7,.7),Img(z['id']).at(.3,.325))
        y=doc(save(f'crop twice {kind}.pdf','crop',id=z['id'],box={'x':.1,'y':.1,'w':.6,'h':.6},pages=[1]))
        T(f'crop {kind} twice: smaller again',shrunk(sized(y,0),sized(z,0),.6,.6),(z['sizes'],y['sizes']))
        T(f'crop {kind} twice: the right part is kept',red(y['id'],.333,.375),Img(y['id']).at(.333,.375))

# ---- document details
def info():
    d=doc(src('plain')); want={'title':'यात्रा की रिपोर्ट','author':'अनु राज','subject':'₹500 का हिसाब','keywords':'रेल, café, (brackets) \\ slash'}
    z=doc(save('info hindi.pdf','info',id=d['id'],**want)); got=call('/api/info',{'id':z['id']})
    T('details survive Hindi',{k:got.get(k) for k in want}==want,got)
    two={'title':'Second title','author':'A','subject':'','keywords':'one two'}
    y=doc(save('info again.pdf','info',id=z['id'],**two)); got=call('/api/info',{'id':y['id']})
    T('details can be changed and cleared',{k:got.get(k) for k in two}==two,got)
    T('pages and sizes unchanged',y['pages']==3 and y['sizes']==d['sizes'],y)
    T('pages look the same',all(not changed(Img(d['id'],p),Img(y['id'],p)) for p in range(3)))
    T('words unchanged',all(words(d['id'],p)==words(y['id'],p) for p in range(3)))

# ---- forms
def fields(id):
    r=call('/api/form',{'id':id})
    if 'fields' not in r: raise RuntimeError(f'no fields: {r}')
    out={}
    for f in sorted(r['fields'],key=lambda f:(-f['y'],f['x'])):
        n=f['name']
        if n=='pick': n='pick2' if 'pick1' in out else 'pick1'
        out[n]=f
    if 'pick2' in out and out['pick1']['x']>out['pick2']['x']: out['pick1'],out['pick2']=out['pick2'],out['pick1']
    return out
def ticked(f):
    on,v=f.get('on'),f.get('value')
    if isinstance(on,bool): return on
    if isinstance(v,bool): return v
    if isinstance(on,str) and on: return v==on
    return v not in (None,'','Off')
def frac(n): x0,y0,x1,y1=FORM[n]; return (x0/595,(842-y1)/842,(x1-x0)/595,(y1-y0)/842)
pts=lambda n: (FORM[n][0],842-FORM[n][3],FORM[n][2]-FORM[n][0],FORM[n][3]-FORM[n][1])
def form():
    d=doc(src('form')); f=fields(d['id'])
    T('all boxes are listed',sorted(f)==sorted(FORM),sorted(f))
    for n,k in (('who','text'),('naam','text'),('ok','check'),('pick1','radio'),('pick2','radio'),('colour','choice'),('ro','text')):
        x=f.get(n,{}); got=[x.get(a,9) for a in 'xywh']
        T(f'box {n}: kind, page and place',x.get('kind')==k and x.get('page')==0 and all(abs(a-b)<.005 for a,b in zip(got,frac(n))),(x,frac(n)))
    T('read-only box is marked locked',f['ro'].get('locked') and not any(f[n].get('locked') for n in FORM if n!='ro'),f)
    T('choice lists its options',all(o in json.dumps(f['colour'].get('options')) for o in ('Red','Green','Blue')),f['colour'])
    T('starting state',ticked(f['pick1']) and not ticked(f['pick2']) and not ticked(f['ok']) and f['ro']['value']=='fixed',f)
    val={'who':'Asha Sample','naam':HINDI,'ok':True,'pick2':True,'colour':'Green'}
    z=doc(save('filled.pdf','form',id=d['id'],values={str(f[n]['n']):v for n,v in val.items()})); g=fields(z['id'])
    for n in ('who','naam','colour'): T(f'{n} has its new value',g[n]['value']==val[n],g[n])
    T('tick box is ticked',ticked(g['ok']),g['ok'])
    T('one radio set, the other cleared',ticked(g['pick2']) and not ticked(g['pick1']),(g['pick1'],g['pick2']))
    T('form stays fillable',sorted(g)==sorted(FORM),sorted(g))
    a,b=Img(d['id']),Img(z['id'])
    # pick1 changes too: it loses its dot
    placed('filled form',a,b,595,{n:pts(n) for n in ('who','naam','ok','pick1','pick2','colour','ro')})
    T('words stay selectable','KEEPWORDS' in words(z['id']),words(z['id']))
    h=fields(z['id']); y=doc(save('filled again.pdf','form',id=z['id'],values={str(h['who']['n']):'दूसरी बार',str(h['ok']['n']):False,str(h['pick1']['n']):True})); g=fields(y['id'])
    T('can be filled a second time',g['who']['value']=='दूसरी बार' and not ticked(g['ok']) and ticked(g['pick1']) and not ticked(g['pick2']) and g['naam']['value']==HINDI,g)
    T('second filling shows',changed(b,Img(y['id'])))
def form_locked():
    d=doc(src('form')); f=fields(d['id']); q=os.path.join(V,'locked box.pdf'); nxt(q)
    r=call('/api/run',{'op':'form','id':d['id'],'values':{str(f['ro']['n']):'changed'}})
    if 'path' in r: z=doc(r['path']); g=fields(z['id']); T('read-only box is not changed',g['ro']['value']=='fixed',g['ro'])
    else: T('read-only box is not changed','error' in r,r)
def form_turned():
    d=doc(src('formturn')); f=fields(d['id'])['side']; want=(60/842,100/595,300/842,26/595)
    T('box on a turned page is placed as seen',all(abs(f[a]-b)<.005 for a,b in zip('xywh',want)),(f,want))
    z=doc(save('filled turned.pdf','form',id=d['id'],values={str(f['n']):HINDI}))
    T('turned page: value is kept',fields(z['id'])['side']['value']==HINDI)
    placed('turned page filled',Img(d['id']),Img(z['id']),842,{'value':(60,100,300,26)})

# ---- black out
def everything(path):
    """the raw bytes, every unpacked stream, and both again with octal escapes undone"""
    d=read(path); out=[d]
    for m in re.finditer(rb'stream\r?\n(.*?)endstream',d,re.S):
        try: out.append(zlib.decompressobj().decompress(m[1]))
        except zlib.error: pass
    d=b'\n'.join(out)
    return d+b'\n'+re.sub(rb'\\([0-7]{1,3})',lambda m: bytes([int(m[1],8)&255]),d)
def found(path,word):
    d=everything(path); low=d.lower(); packed=re.sub(rb'\s+',b'',low); hits=[]
    for n,x in (('plain',word.encode()),('UTF-16',word.encode('utf-16-be'))):
        if x.lower() in low: hits.append(n)
        if x.hex().encode() in packed: hits.append(n+' hex')
    return hits
BLACK={'page':2,'x':.05,'y':.25,'w':.9,'h':.3}
def black(name):
    d=doc(src(name)); one,two=Img(d['id']),Img(d['id'],1)
    T(f'{name}: sample really holds the secret',found(src(name),SECRET))
    q=save(f'{name} done.pdf','black',id=d['id'],boxes=[BLACK]); z=doc(q); a,b=Img(z['id']),Img(z['id'],1)
    T(f'{name}: secret is gone from the whole file',not found(q,SECRET),found(q,SECRET))
    T(f'{name}: page size kept',z['pages']==2 and (b.w,b.h)==(two.w,two.h),(z['sizes'],d['sizes']))
    x0,y0=int(BLACK['x']*b.w)+2,int(BLACK['y']*b.h)+2; x1,y1=int((BLACK['x']+BLACK['w'])*b.w)-2,int((BLACK['y']+BLACK['h'])*b.h)-2
    lit=sum(any(b.b[(y*b.w+x)*4:(y*b.w+x)*4+3]) for y in range(y0,y1) for x in range(x0,x1))
    T(f'{name}: area is pure black',lit==0,lit)
    out=[p for p in changed(two,b,80) if not (x0-5<=p[0]<=x1+5 and y0-5<=p[1]<=y1+5)]
    T(f'{name}: rest of the page looks the same',len(out)<.01*b.w*b.h,len(out))
    T(f'{name}: page one looks the same',not changed(one,a))
    T(f'{name}: words of the blacked page cannot be selected',words(z['id'],1)=='',words(z['id'],1))
    T(f'{name}: other pages keep their words','PUBLICWORDS' in words(z['id'],0),words(z['id'],0))

# ---- certificate
def cert():
    make_pfx(); T('a test certificate was made',os.path.getsize(PFX)>1000)
    d=doc(src('plain')); q=os.path.join(V,'wrong.pdf'); nxt(q)
    st,body=post('/api/run',{'op':'cert','id':d['id'],'file':PFX,'password':'not it'})
    T('wrong certificate password: HTTP 400, nothing saved',st==400 and not os.path.exists(q),(st,body[:200]))
    p=save('signed.pdf','cert',id=d['id'],file=PFX,password=PFXPW); z=doc(p)
    T('opens as signed',z.get('signed') is True and d.get('signed') is False,z)
    T('signed pages look the same',z['pages']==3 and not changed(Img(d['id']),Img(z['id'])),z)
    s=read(p); m=list(re.finditer(rb'/ByteRange\s*\[\s*(\d+)\s+(\d+)\s+(\d+)\s+(\d+)\s*\]',s))
    T('one /ByteRange',len(m)==1,len(m))
    a,b,c,e=map(int,m[-1].groups())
    T('range starts at 0 and ends at the file end',a==0 and c+e==len(s),(a,b,c,e,len(s)))
    gap=s[b:c]
    T('the only gap is the /Contents hex',re.fullmatch(rb'<[0-9A-Fa-f]+>',gap) and re.search(rb'/Contents\s*$',s[:b]),(s[max(0,b-20):b+10],gap[-10:]))
    sig=bytes.fromhex(gap.strip(b'<>').decode()); digest=hashlib.sha256(s[a:a+b]+s[c:c+e]).digest()
    T('message digest matches the covered bytes',digest in sig,(len(sig),digest.hex()))
    T('signature is a detached PKCS#7',sig[:1]==b'\x30' and re.search(rb'/SubFilter\s*/(adbe\.pkcs7\.detached|ETSI\.CAdES\.detached)',s),sig[:4])

# ---- locked files and originals
def locked():
    d=doc(LOCKED,'trip123'); i=d['id']
    def kept(n,q):
        r=opened(q); y=opened(q,'trip123'); T(f'locked stays locked after {n}',r.get('code')=='password' and y.get('pages')==8,(r,y))
    for n,f in (('add',lambda: save('lk add.pdf','add',id=i,items=[item('box',60,60,100,50,width=2,fill=False)])),
                ('numbers',lambda: save('lk numbers.pdf','numbers',id=stamp(i,'numbers',style='1',text='',place='bc',size=12,first=1,start=1)['id'])),
                ('mark',lambda: save('lk mark.pdf','mark',id=stamp(i,'mark',text='DRAFT',strength=30,size=50,colour='#000000',slant=True)['id'])),
                ('crop',lambda: save('lk crop.pdf','crop',id=i,box=CROP,pages=[1])),
                ('info',lambda: save('lk info.pdf','info',id=i,title='t',author='a',subject='s',keywords='k'))):
        try: kept(n,f())
        except Exception as e: T(f'locked {n} could be checked',False,repr(e))
def originals():
    if not os.path.exists(PFX): make_pfx()
    p=doc(src('plain'))['id']; f=doc(src('form'))
    def refuse(op,source,args):
        try:
            was=read(source); nxt(source); r=call('/api/run',dict(args(),op=op))
            T(op+' refuses to overwrite the source',r.get('code')=='original' and read(source)==was,r)
        except Exception as e: T(op+' refusal could be checked',False,repr(e))
    box=item('box',60,60,100,50,width=2,fill=False)
    for op,source,args in (('add',src('plain'),lambda: {'id':p,'items':[box]}),('sign',src('plain'),lambda: {'id':p,'items':[box]}),
        ('numbers',src('plain'),lambda: {'id':stamp(p,'numbers',style='1',text='',place='bc',size=12,first=1,start=1)['id']}),
        ('mark',src('plain'),lambda: {'id':stamp(p,'mark',text='DRAFT',strength=30,size=50,colour='#000000',slant=True)['id']}),
        ('crop',src('plain'),lambda: {'id':p,'box':CROP,'pages':[1]}),('info',src('plain'),lambda: {'id':p,'title':'t','author':'','subject':'','keywords':''}),
        ('form',src('form'),lambda: {'id':f['id'],'values':{str(fields(f['id'])['who']['n']):'x'}}),
        ('black',src('plain'),lambda: {'id':p,'boxes':[BLACK]}),('cert',src('plain'),lambda: {'id':p,'file':PFX,'password':PFXPW})):
        refuse(op,source,args)

def main():
    if samples.missing(): samples.make_all()
    for d in (V,D): shutil.rmtree(d,ignore_errors=True); os.makedirs(d)
    if os.path.exists(PFX): os.remove(PFX)
    os.makedirs(TMP,exist_ok=True); os.environ['TEMP']=os.environ['TMP']=TMP
    make()
    hashes=lambda: {p:hashlib.md5(read(p)).hexdigest() for p in [src(n) for n in NAMES]+[LOCKED,PNG]}
    before=hashes(); O=os.path.join(HERE,'out')
    s=subprocess.Popen([os.path.join(O,'Server.exe'),os.path.join(os.path.dirname(HERE),'ui'),D,'8126'],cwd=O,stdout=subprocess.PIPE); s.stdout.readline()
    try:
        part('add, one kind at a time',add_plain)
        for k in KINDS: part('add on '+k,lambda: add_kind(k))
        for n,f in (('add and sign',add_more),('page numbers',numbers),('page numbers on turned and cropped pages',number_kinds),
                    ('page number styles',number_styles),('watermark',marks),('watermark strength',mark_strength),('crop',crop),('details',info),
                    ('form',form),('read-only box',form_locked),('form on a turned page',form_turned),
                    ('black out',lambda: black('black')),('black out, turned',lambda: black('black90')),('black out, turned and cropped',lambda: black('blackcrop')),
                    ('certificate',cert),('locked',locked),('originals',originals)): part(n,f)
        T('samples untouched',hashes()==before)
        def leftovers():
            for i in used: post('/api/close',{'id':i})
            left=[f for _,_,fs in os.walk(D) for f in fs if f.startswith('stook-')]; T('no leftovers',not left,left)
        part('leftovers',leftovers)
    finally: s.kill()
    print(ok,'passed',bad,'failed')
    sys.exit(1 if bad else 0)

if __name__=='__main__': main()
