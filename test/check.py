# Engine checks on Windows, standard library only. qpdf writes, PDFium reads back. Needs test/out/Server.exe (server.ps1).
import json,urllib.request,subprocess,os,shutil,re,hashlib,time,struct,sys,zlib
sys.dont_write_bytecode=True
import samples
HERE,WORK=samples.HERE,samples.WORK
P,A,G=samples.PDF,samples.PDF3,samples.PICS
V=os.path.join(WORK,'saved'); D=os.path.join(WORK,'data'); TMP=os.path.join(WORK,'tmp'); B='http://127.0.0.1:8124'
if samples.missing(): samples.make_all()
for d in (V,D): shutil.rmtree(d,ignore_errors=True); os.makedirs(d)
os.makedirs(TMP,exist_ok=True); os.environ['TEMP']=os.environ['TMP']=TMP
O=os.path.join(HERE,'out')
s=subprocess.Popen([os.path.join(O,'Server.exe'),os.path.join(os.path.dirname(HERE),'ui'),D,'8124'],cwd=O,stdout=subprocess.PIPE); s.stdout.readline()
def call(p,d,raw=False):
    b=d.encode() if isinstance(d,str) else json.dumps(d).encode()
    try: r=urllib.request.urlopen(urllib.request.Request(B+p,data=b),timeout=60)
    except urllib.error.HTTPError as e: r=e
    x=r.read(); return x if raw else json.loads(x)
nxt=lambda x: call('/test/next',x,True)
op=lambda p,pw=None: call('/api/open',{'path':p,'password':pw})
def run(n,**k): nxt(os.path.join(V,n) if n else V); return call('/api/run',k)
def marks(p,pw=None):
    d=op(p,pw); out=[]
    for i in range(d['pages']):
        t=''.join(w[0] for w in call('/api/words',{'id':d['id'],'page':i})['words']); m=re.search(r'Page\s*marker\s*(\d+)',t); out.append(int(m[1]) if m else t[:12])
    call('/api/close',{'id':d['id']}); return out
class Img:
    def __init__(s,id,p,w=600):
        b=urllib.request.urlopen(B+f'/page/{id}/{p}/{w}').read(); s.w=struct.unpack_from('<i',b,18)[0]; s.h=-struct.unpack_from('<i',b,22)[0]; s.b=b[56:]
    def at(s,x,y): i=(int(y*s.h)*s.w+int(x*s.w))*4; return s.b[i+2],s.b[i+1],s.b[i]
def diff(a,b):
    if (a.w,a.h)!=(b.w,b.h): return 999
    n=range(0,len(a.b)-4,28); return sum(abs(a.b[i]-b.b[i])+abs(a.b[i+1]-b.b[i+1])+abs(a.b[i+2]-b.b[i+2]) for i in n)/(3*len(n))
text=lambda id,p=0: ''.join(w[0] for w in call('/api/words',{'id':id,'page':p})['words'])
def read(p):
    with open(p,'rb') as f: return f.read()
def unpacked(p):
    d=read(p); out=[d]
    for m in re.finditer(rb'stream\r?\n(.*?)endstream',d,re.S):
        try: out.append(zlib.decompressobj().decompress(m[1]))
        except zlib.error: pass
    return b'\n'.join(out)
ok=bad=0
def T(n,c,x=''):
    global ok,bad
    if c: ok+=1; print('ok  ',n)
    else: bad+=1; print('FAIL',n,ascii(x)[:500])
tmp=lambda:[f for _,_,fs in os.walk(D) for f in fs if f.startswith('stook-') and f.endswith('.tmp')]
hashes=lambda *dirs:{os.path.join(p,f):hashlib.md5(read(os.path.join(p,f))).hexdigest() for p in dirs for f in os.listdir(p)}
try:
    before=hashes(P); every=hashes(A,P,G)
    print('-- pages')
    a=op(os.path.join(P,'Sample trip.pdf')); T('open',a.get('pages')==8,a); i=a['id']
    b=urllib.request.urlopen(B+f'/page/{i}/0/600').read(); T('draws a page',b[:2]==b'BM' and len(b)>1e6,len(b))
    r=run('rem.pdf',id=i,op='remove',pages=[1,3,4,6,7,8]); T('remove','path' in r and marks(r['path'])==[1,3,4,6,7,8],r)
    r=run('ext.pdf',id=i,op='extract',pages=[2,5]); T('extract','path' in r and marks(r['path'])==[2,5],r)
    r=run('ord.pdf',id=i,op='order',pages=[8,1,2,3,7,6,5,4]); T('reorder','path' in r and marks(r['path'])==[8,1,2,3,7,6,5,4],r)
    r=run('rot.pdf',id=i,op='rotate',pages=list(range(1,9)),turns=[90]+[0]*7); z=op(r['path'])['sizes'] if 'path' in r else [0]*4; T('rotate',z[0]>z[1] and z[3]>z[2],(r,z[:4]))
    r=run('',id=i,op='split',groups=[[1,2,3],[4],[5,6,7,8]]); T('split','path' in r and [marks(os.path.join(r['path'],f)) for f in sorted(os.listdir(r['path']))]==[[1,2,3],[4],[5,6,7,8]],r)
    u=op(os.path.join(P,samples.HINDI)); w=op(os.path.join(P,'Wide map.pdf')); r=run('जोड़ा हुआ.pdf',op='merge',ids=[u['id'],i,w['id']]); T('merge, Hindi and accented names','path' in r and len(marks(r['path']))==11,r)
    locked=os.path.join(P,'Locked.pdf')
    r=op(locked); T('asks for password',r.get('code')=='password',r); T('wrong password',op(locked,'x').get('code')=='wrong')
    k=op(locked,'trip123'); r=run('lk.pdf',id=k.get('id'),op='remove',pages=[2,3]); T('locked file stays locked','path' in r and op(r['path']).get('code')=='password' and marks(r['path'],'trip123')==[2,3],(k,r))
    nxt(os.path.join(P,'Sample trip.pdf')); r=call('/api/run',{'id':i,'op':'remove','pages':[1]}); T('refuses to overwrite original',r.get('code')=='original',r)
    for x in ('Not a pdf.pdf','Empty.pdf'): r=op(os.path.join(P,x)); T(x+' gives a message','error' in r,r)
    r=op(os.path.join(P,'Damaged.pdf')); T('damaged file handled',r.get('pages')==8 or 'error' in r,r)
    t0=time.time(); l=op(os.path.join(P,'Long book.pdf')); r=run('long.pdf',id=l['id'],op='extract',pages=list(range(1,420))); T('420-page book','path' in r and op(r['path'])['pages']==419,r); print('     took %.1fs'%(time.time()-t0))
    T('samples untouched',hashes(P)==before)

    print('-- lock and unlock')
    for n,pw in (('plain','secret 9'),('hindi','गुप्त शब्द'),('odd','--x="a b" @é')):
        r=run(n+' lock.pdf',id=i,op='lock',password=pw); z=op(r.get('path','')) if 'path' in r else r
        T('lock, '+n+' password',z.get('code')=='password' and op(r['path'],'nope').get('code')=='wrong' and op(r['path'],pw).get('pages')==8,(r,z))
    T('lock needs a password',run('x.pdf',id=i,op='lock',password='').get('error')=='Type a password first.')
    r=run('new lock.pdf',id=k['id'],op='lock',password='other'); T('change the password',op(r['path'],'trip123').get('code')=='wrong' and op(r['path'],'other').get('pages')==8,r)
    r=run('open.pdf',id=k['id'],op='unlock'); z=op(r['path']); T('unlock',z.get('pages')==8 and not z['locked'],(r,z))
    T('unlock with nothing to unlock','nothing to unlock' in run('y.pdf',id=i,op='unlock').get('error',''))
    print('-- flatten')
    f=op(os.path.join(A,'Form and note.pdf')); m=call('/api/marks',{'id':f['id']}); T('counts',m=={'boxes':2,'notes':1},m); T('nothing to count',call('/api/marks',{'id':i})=={'boxes':0,'notes':0})
    r=run('flat.pdf',id=f['id'],op='flatten'); z=op(r['path']); m=call('/api/marks',{'id':z['id']}); T('no boxes or notes left',m=={'boxes':0,'notes':0},m)
    a,b=Img(f['id'],0),Img(z['id'],0); d=diff(a,b); T('looks the same',d<1,d); T('filled text is part of the page','Asha' in text(z['id']),text(z['id'])); T('note is still there',b.at(360/595,1-520/842)[2]<120,b.at(360/595,1-520/842))
    u=unpacked(r['path']); found={n:n in u for n in (b'/Link',b'example.com',b'/Widget')}; T('link still works',found[b'/Link'] and found[b'example.com'] and not found[b'/Widget'],found)
    print('-- compress'); p=op(os.path.join(A,'Pictures inside.pdf')); last=1e12; was=[Img(p['id'],x) for x in range(3)]
    for lv in ('light','medium','strong'):
        t0=time.time(); c=call('/api/compress',{'id':p['id'],'level':lv}); el=time.time()-t0
        if 'made' not in c: T(lv,False,c); continue
        ds=[round(diff(was[x],Img(c['made']['id'],x)),2) for x in range(3)]; print(f"     {lv}: {c['was']/1e6:.2f} MB to {c['bytes']/1e6:.2f} MB, {c['pictures']} pictures, {el:.1f}s, page change {ds}")
        T(lv+' is smaller',c['bytes']<last and c['pictures']>=4,c); last=c['bytes']; T(lv+' looks right',max(ds)<9,ds); T(lv+' keeps text','Words stay sharp' in text(c['made']['id']))
        r=run(lv+'.pdf',id=c['made']['id'],op='compress'); T(lv+' saves what was shown',r.get('bytes')==c['bytes'] and op(r['path']).get('pages')==3,r)
    T('refuses the original',(nxt(os.path.join(A,'Pictures inside.pdf')),call('/api/run',{'id':c['made']['id'],'op':'compress'}))[1].get('code')=='original')
    c=call('/api/compress',{'id':k['id'],'level':'medium'}); r=run('lk small.pdf',id=c['made']['id'],op='compress'); T('locked stays locked',op(r['path']).get('code')=='password' and op(r['path'],'trip123').get('pages')==8,r)
    lb=op(os.path.join(P,'Long book.pdf')); t0=time.time(); c=call('/api/compress',{'id':lb['id'],'level':'medium'}); print(f"     420 pages of text: {c['was']//1000} to {c['bytes']//1000} KB, {time.time()-t0:.1f}s"); T('text book',c['made']['pages']==420 and c['bytes']<c['was'])
    print('-- repair')
    for n in ('Bad index.pdf','Cut short.pdf'):
        r=call('/api/repair',{'path':os.path.join(A,n)}); T(n+' rebuilt',r.get('faults') is True and r['made']['pages']>=1,r)
        if 'made' in r: print('     pages found:',r['made']['pages'],'first says',ascii(text(r['made']['id'])[:26])); z=run('fixed '+n,id=r['made']['id'],op='repair'); T(n+' saves',op(z.get('path','')).get('pages')==r['made']['pages'],z)
    r=call('/api/repair',{'path':os.path.join(A,'Nonsense.pdf')}); T('nonsense gets a message','rebuild' in r.get('error',''),r); r=call('/api/repair',{'path':os.path.join(P,'Empty.pdf')}); T('empty gets a message','empty' in r.get('error',''),r)
    r=call('/api/repair',{'path':locked}); T('repair asks for password',r.get('code')=='password',r); r=call('/api/repair',{'path':locked,'password':'no'}); T('repair wrong password',r.get('code')=='wrong',r)
    r=call('/api/repair',{'id':i}); T('healthy file has no faults',r.get('faults') is False,r)
    print('-- pictures to PDF')
    want={1:'TL',2:'TR',3:'BR',4:'BL',5:'TL',6:'TR',7:'BR',8:'BL'}; C={'TL':(.05,.05),'TR':(.95,.05),'BL':(.05,.95),'BR':(.95,.95)}; opp={'TL':'BR','TR':'BL','BL':'TR','BR':'TL'}
    ph=[call('/api/picture/add',{'path':os.path.join(G,f'Turn {o}.jpg')}) for o in range(1,9)]
    for size in ('fit','a4'):
        r=run(size+'.pdf',op='images',ids=[x['id'] for x in ph],page=size); z=op(r['path']); good=[]
        for o in range(1,9):
            g=Img(z['id'],o-1); w,hh=z['sizes'][o*2-2:o*2]; tall=hh>w
            def spot(c):
                x,y=C[c]
                if size=='a4': iw,ih=(2000,3000) if o>=5 else (3000,2000); q=min(.75,(w-56)/iw,(hh-56)/ih); return g.at((w/2+(x-.5)*iw*q)/w,(hh/2+(y-.5)*ih*q)/hh)
                return g.at(x,y)
            a,b=spot(want[o]),spot(opp[want[o]]); good.append(tall==(o>=5) and a[0]>200 and a[2]<70 and b[2]>200 and b[0]<70)
        T('photos the right way up, '+size,all(good),good)
    T('photo kept as it was',read(os.path.join(G,'Photo.jpg'))[2:] in read(os.path.join(V,'fit.pdf')))
    mix=[call('/api/picture/add',{'path':os.path.join(G,n)}) for n in ('Screen.png','Clear.png','Two pages.tif')]; T('a two-page TIFF counts as two',mix[2]['pages']==2,mix[2]); r=run('mix.pdf',op='images',ids=[x['id'] for x in mix],page='fit'); z=op(r['path']); T('png and tiff',z.get('pages')==4,z)
    g=Img(z['id'],1); T('see-through turns white',g.at(.02,.02)==(255,255,255) and g.at(.5,.5)[1]>100 and g.at(.5,.5)[0]<30,(g.at(.02,.02),g.at(.5,.5)))
    T('small preview',call(f"/picture/{ph[0]['id']}/120",'',True)[:2]==b'\xff\xd8'); r=call('/api/picture/add',{'path':os.path.join(G,'Broken.jpg')}); T('broken picture gets a message','error' in r,r)
    print('-- PDF to pictures')
    r=run('',id=i,op='img',pages=[1,2,3,4,5,6,7,8],kind='png',dpi=150); fs=sorted(os.listdir(r['path'])); b=read(os.path.join(r['path'],fs[0])); T('eight PNGs',len(fs)==8 and struct.unpack('>II',b[16:24])==(1240,1754),(fs[:2],struct.unpack('>II',b[16:24])))
    r=run('one.jpg',id=i,op='img',pages=[3],kind='jpg',dpi=300); b=read(r['path']); T('one JPG',b[:2]==b'\xff\xd8' and r['files']==1,r); print('     name offered:',ascii(call('/test/log','',True).decode().split('::')[-1].strip()))
    z=call('/api/picture/add',{'path':r['path']}); T('300 dots per inch',(z['w'],z['h'])==(2479,3508) or (z['w'],z['h'])==(2480,3508),z)
    print('-- faults found by the audit')
    o=os.path.join(V,'original.pdf'); shutil.copy(os.path.join(P,'Sample trip.pdf'),o); z=op(o); r=run('original.pdf',id=z['id'],op='img',pages=[1],kind='png',dpi=150); T('a picture never replaces its PDF',r.get('code')=='original' and read(o)[:4]==b'%PDF',r)
    o=os.path.join(V,'photo.jpg'); shutil.copy(os.path.join(G,'Photo.jpg'),o); y=call('/api/picture/add',{'path':o}); r=run('photo.jpg',op='images',ids=[y['id']],page='a4'); T('a PDF never replaces its photo',r.get('code')=='original' and read(o)[:2]==b'\xff\xd8',r)
    o=os.path.join(V,'other.pdf'); shutil.copy(os.path.join(P,'Wide map.pdf'),o); r=run('other.pdf',id=i,op='extract',pages=[1,2]); T('replacing another file works and leaves nothing behind',op(o).get('pages')==2 and not [f for f in os.listdir(V) if f.endswith('.old')],r)
    def form(n,v,font=samples.F):
        b=samples.B(); b.add(font); f=b.add('<< /Type /Annot /Subtype /Widget /FT /Tx /T (who) /V <'+(b'\xfe\xff'+v.encode('utf-16-be')).hex()+'> /DA (/F 14 Tf 0 g) /Rect [60 700 400 726] /F 4 >>')
        q=os.path.join(V,n); b.save(q,[samples.page(b,'','',f'/Annots [{f} 0 R]')],f'/AcroForm << /Fields [{f} 0 R] /NeedAppearances true /DR << /Font << /F 3 0 R >> >> >>'); return op(q)['id']
    for n,v in (('Hindi','अनु राज'),('rupee','₹ 500')):
        r=run('flat '+n+'.pdf',id=form('form '+n+'.pdf',v),op='flatten'); m=Img(op(r['path'])['id'],0) if 'path' in r else None; ink=sum(m.at(x/595,y/842)[0]<130 for x in range(60,200) for y in range(116,142)) if m else 0
        T('flatten draws '+n,ink>25 and call('/api/marks',{'id':op(r['path'])['id']})=={'boxes':0,'notes':0} and '?' not in text(op(r['path'])['id']),(r,ink))
    r=run('flat accent.pdf',id=form('form accent.pdf','José Peña',samples.F.replace('>>','/Encoding /WinAnsiEncoding >>')),op='flatten'); T('flatten keeps accents','path' in r and 'José' in text(op(r['path'])['id']),r)
    noise=os.urandom(240*160*3); rl=b''.join(b'\x7f'+noise[k:k+128] for k in range(0,len(noise),128))+b'\x80' # divides by 128 exactly
    smooth=bytes(v for y in range(600) for x in range(800) for v in (x%256,y%256,(x+y)//6%256))
    for n,data,w,h,f in (('RunLength',rl,240,160,'/Filter /RunLengthDecode'),('unpacked',smooth,800,600,'')):
        b=samples.B(); b.add(samples.F); m=b.st(f'/Type /XObject /Subtype /Image /Width {w} /Height {h} /BitsPerComponent 8 /ColorSpace /DeviceRGB {f}',data); q=os.path.join(V,n+'.pdf'); b.save(q,[samples.page(b,f'/XObject << /A {m} 0 R >>','q 400 0 0 300 60 300 cm /A Do Q')])
        z=op(q); c=call('/api/compress',{'id':z['id'],'level':'medium'}); dd=diff(Img(z['id'],0),Img(c['made']['id'],0)); T('compress and a picture stored as '+n,dd<9 and (c['pictures']==1)==(n=='unpacked'),(dd,c['pictures']))
    o=os.path.join(V,'edited.pdf'); shutil.copy(os.path.join(P,'Sample trip.pdf'),o); z=op(o); time.sleep(.05)
    with open(o,'r+b') as f: d=f.read(); f.seek(0); f.write(d.replace(b'Packing list',b'Packing LIST'))
    T('a change of the same size is noticed',run('e.pdf',id=z['id'],op='extract',pages=[1]).get('code')=='changed')
    b=samples.B(); b.add(samples.F); f=b.add('<< /Type /Annot /Subtype /Widget /FT /Sig /T (s) /V << /Type /Sig /Filter /Adobe.PPKLite /SubFilter /adbe.pkcs7.detached /ByteRange [0 10 20 10] /Contents <00> >> /Rect [0 0 0 0] /F 132 >>'); q=os.path.join(V,'signed.pdf'); b.save(q,[samples.page(b,'','',f'/Annots [{f} 0 R]')],f'/AcroForm << /Fields [{f} 0 R] /SigFlags 3 >>'); T('a signed PDF is recognised',op(q).get('signed') is True and op(os.path.join(P,'Sample trip.pdf')).get('signed') is False)
    u=f"/picture/{ph[1]['id']}/70"; t0=time.time(); call(u,'',True); t1=time.time(); [call(u,'',True) for _ in range(20)]; t2=time.time(); T('a small picture is made only once',(t2-t1)/20<(t1-t0)/3,(t1-t0,(t2-t1)/20))
    T('samples untouched',hashes(A,P,G)==every); T('no leftovers',not tmp() and not [f for f in os.listdir(V) if f.startswith('~')],tmp())
finally: s.kill()
print(ok,'passed',bad,'failed')
sys.exit(1 if bad else 0)
