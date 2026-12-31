# Faults found by the hunt of 31 December 2026: what removed pages leave behind, hidden layers, links, flattening, odd locks, long names, settings.
# Standard library only. Needs test/out/Server.exe (server.ps1), or another build's folder in STOOK_OUT. Makes its own samples.
import os,sys,shutil,subprocess,struct,ctypes,json,re,threading
sys.dont_write_bytecode=True
import samples, check5 as c5
from check5 import T,part,call,doc,save,read,Img,changed,found,words,SECRET,nxt

S=os.path.join(samples.WORK,'eight'); V=os.path.join(S,'out'); D=os.path.join(S,'data'); O=os.environ.get('STOOK_OUT') or os.path.join(samples.HERE,'out')
c5.B='http://127.0.0.1:8132'; c5.V=V
src=lambda n: os.path.join(S,n+'.pdf'); fields=lambda i: call('/api/form',{'id':i})['fields']; run=lambda _to,_op,**k: (nxt(_to if os.path.isabs(_to) else os.path.join(V,_to)),call('/api/run',dict(k,op=_op)))[1]
text=lambda s,x=60,y=700,z=14: f'BT /F {z} Tf {x} {y} Td ({s}) Tj ET\n'
def new(): b=samples.B(); b.add(samples.F); return b
def page(b,body,more='',res='',box='/MediaBox [0 0 595 842]'):
    s=b.st('',body.encode('latin-1')); return b.add(f'<< /Type /Page /Parent 2 0 R {box} /Resources << /Font << /F 3 0 R >> {res} >> /Contents {s} 0 R {more} >>')
def look(b,t): return b.st('/Type /XObject /Subtype /Form /BBox [0 0 220 30] /Resources << /Font << /F 3 0 R >> >>',text(t,4,8,12).encode())
def field(b,name,value,more='',y=600): return b.add(f'<< /Type /Annot /Subtype /Widget /FT /Tx /T ({name}) /V ({value}) /DA (/F 12 Tf 0 g) /Rect [60 {y} 280 {y+30}] /F 4 /AP << /N {look(b,value)} 0 R >> {more} >>')
def form(roots,more=''): return f'/AcroForm << /Fields [{" ".join(f"{r} 0 R" for r in roots)}] /DR << /Font << /F 3 0 R >> >> {more} >>'
refs=lambda l: '['+' '.join(f'{x} 0 R' for x in l)+']'
def pdf(name,b,kids,extra=''): b.save(src(name),kids,extra); return src(name)
WIPE=[{'page':2,'x':0,'y':0,'w':1,'h':1}]
def without(d,name):
    """page 2 taken out in every way there is: what is done, the new file"""
    yield 'black out',save(name+' black.pdf','black',id=d['id'],boxes=WIPE); yield 'extract',save(name+' extract.pdf','extract',id=d['id'],pages=[1]); yield 'remove',save(name+' remove.pdf','remove',id=d['id'],pages=[1])
    r=run(V,'split',id=d['id'],groups=[[1],[2]]); yield 'split',os.path.join(r['path'],sorted(os.listdir(r['path']))[0])
def flat(p,pw=None):
    """the PDF as plain text, made with the project's own qpdf"""
    t=os.path.join(S,'flat.tmp'); a=[x.encode() for x in ('qpdf',*(['--password='+pw] if pw else []),'--decrypt','--qdf','--stream-data=uncompress','--object-streams=disable',p,t)]; Q.qpdfjob_run_from_argv((ctypes.c_char_p*(len(a)+1))(*a,None)); d=read(t).decode('latin-1'); os.remove(t); return d
def lead(p):
    """where the links lead: link name to page number, or None"""
    u=flat(p); num={m[2]:int(m[1]) for m in re.finditer(r'%% Page (\d+)\n(?:%% Original.*\n)?(\d+) 0 obj',u)}; r={}
    for m in re.finditer(r'\d+ 0 obj\n(.*?)\nendobj',u,re.S):
        n=re.search(r'/Contents \((link \w+)\)',m[1]); 
        if n: t=re.search(r'/D(?:est)? \[\s*(\d+) 0 R',m[1]); r[n[1]]=num.get(t[1]) if t else 'a name' if re.search(r'/D(?:est)? [(/]',m[1]) else None
    return r

# ---- 1, 2, 5: private things on a page that goes
def buttons():
    b=new(); f=field(b,'acct',SECRET); keep=field(b,'who','Asha','',540); up=b.add('x'); g=field(b,'inner','Ravi',f'/Parent {up} 0 R',500); h=field(b,'inner2',SECRET,f'/Parent {up} 0 R',500); b.o[up-1]=f'<< /T (group) /Kids [{g} 0 R {h} 0 R] >>'.encode()
    acts=[f'/A << /S /ResetForm /Fields [{f} 0 R {keep} 0 R {up} 0 R] >>',f'/A << /S /SubmitForm /F (x) /Fields [{f} 0 R] >>',f'/A << /S /Hide /T {f} 0 R >>',f'/A << /S /Named /N /NextPage /Next [<< /S /ResetForm /Fields [{f} 0 R] >>] >>',f'/AA << /D << /S /ResetForm /Fields [{f} 0 R] >> >>']
    k=[b.add(f'<< /Type /Annot /Subtype /Widget /FT /Btn /Ff 65536 /T (b{i}) /Rect [60 {400-30*i} 120 {420-30*i}] /F 4 {a} >>') for i,a in enumerate(acts)]
    d=doc(pdf('buttons',b,[page(b,text('PUBLIC'),f'/Annots {refs([keep,g,*k])} /AA << /O << /S /ResetForm /Fields [{f} 0 R] >> >>'),page(b,text('two'),f'/Annots {refs([f,h])}')],form([f,keep,up,*k])))
    T('sample holds the answer',found(src('buttons'),SECRET))
    for n,q in without(d,'buttons'):
        T(f'{n}: a button brings no answers along',not found(q,SECRET),found(q,SECRET)); z=fields(doc(q)['id']); T(f'{n}: the kept boxes stay',sorted(x['value'] for x in z if x['kind']=='text')==['Asha','Ravi'],z)
    u=flat(os.path.join(V,'buttons extract.pdf')); m=re.search(r'/Fields \[([^\]]*)\]\s*/S /ResetForm',u); T('the button still clears the two boxes that stay',m and len(re.findall(r'\d+ 0 R',m[1]))==2,m and m[1])
def left_behind():
    b=new(); root,a1,a2=b.add('x'),b.add('x'),b.add('x'); w=field(b,'who','Asha',f'/Parent {a1} 0 R'); s=field(b,'acct',SECRET,f'/Parent {a2} 0 R'); b.o[root-1]=f'<< /T (form1) /Kids [{a1} 0 R {a2} 0 R] >>'.encode()
    for o,n,k in ((a1,'p1',w),(a2,'p2',s)): b.o[o-1]=f'<< /T ({n}) /Parent {root} 0 R /Kids [{k} 0 R] >>'.encode()
    xfa=b.st('',f'<data>{SECRET} xfa</data>'.encode()); st,el,ol,bm=[b.add('x') for _ in range(4)]; one=page(b,text('PUBLIC'),f'/Annots [{w} 0 R]'); two=page(b,'/P << /MCID 0 >> BDC '+text('two')+' EMC',f'/Annots [{s} 0 R] /StructParents 0')
    b.o[st-1]=f'<< /Type /StructTreeRoot /K [{el} 0 R] /ParentTree << /Nums [0 [{el} 0 R]] >> >>'.encode(); b.o[el-1]=f'<< /Type /StructElem /S /Figure /P {st} 0 R /Pg {two} 0 R /K 0 /Alt ({SECRET} alt) >>'.encode()
    b.o[ol-1]=f'<< /Type /Outlines /First {bm} 0 R /Last {bm} 0 R /Count 1 >>'.encode(); b.o[bm-1]=f'<< /Title (Second) /Parent {ol} 0 R /SE {el} 0 R /A << /S /GoTo /D [{two} 0 R /Fit] /SD [{el} 0 R /Fit] /Next << /S /ResetForm /Fields [{s} 0 R] >> >> >>'.encode()
    d=doc(pdf('left',b,[one,two],f'/StructTreeRoot {st} 0 R /MarkInfo << /Marked true >> /Outlines {ol} 0 R '+form([root],f'/XFA [(datasets) {xfa} 0 R]')))
    q=save('left remove.pdf','remove',id=d['id'],pages=[1]); T('remove: no answers, descriptions or form data of the page that went',not found(q,SECRET),found(q,SECRET)); z=doc(q); T('remove: the kept box is there',[x['value'] for x in fields(z['id'])]==['Asha'],fields(z['id'])); T('remove: the bookmark to it went too',not found(q,'Second'))
    q=save('left order.pdf','order',id=d['id'],pages=[2,1]); u=flat(q); T('reorder keeps everything','/StructTreeRoot' in u and '/XFA' in u and SECRET+' alt' in u)
def shared():
    b=new(); im=lambda t: b.st('/Type /XObject /Subtype /Image /Width 8 /Height 8 /BitsPerComponent 8 /ColorSpace /DeviceGray',(t*8)[:64].encode()); a,c=im('PUBLICDOTS'),im('ZEBRADOTS'); res=b.add('x')
    tile=lambda i: b.st(f'/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 50 50] /XStep 50 /YStep 50 /Resources {res} 0 R',f'50 0 0 50 0 0 cm /{i} Do'.encode()); p1,p2=tile('Im1'),tile('Im2'); plain=b.st('/Type /XObject /Subtype /Form /BBox [0 0 99 99]',b'/Pattern cs /P1 scn 0 0 99 99 re f')
    b.o[res-1]=f'<< /Font << /F 3 0 R >> /XObject << /Im1 {a} 0 R /Im2 {c} 0 R /Fo {plain} 0 R >> /Pattern << /P1 {p1} 0 R /P2 {p2} 0 R >> >>'.encode(); k=[]
    for t in (text('PUBLIC')+'/Pattern cs /P1 scn 100 300 200 200 re f q 1 0 0 1 350 300 cm /Fo Do Q','/Pattern cs /P2 scn 100 300 200 200 re f'): s=b.st('',t.encode()); k.append(b.add(f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources {res} 0 R /Contents {s} 0 R >>'))
    d=doc(pdf('shared',b,k)); one=Img(d['id'])
    for n,q in without(d,'shared'): T(f'{n}: a picture only the other page used is gone',not found(q,'ZEBRADOTS')); T(f'{n}: the kept page looks the same',found(q,'PUBLICDOTS') and not changed(one,Img(doc(q)['id'])))

# ---- everything else that can lead from a kept page to a page that goes
DOTS='ZEBRAPIXELSZEBRA'
class Case:
    """page 1 stays. Page 2 goes: it has a secret line, a secret picture and a secret note"""
    def __init__(k):
        b=k.b=new(); k.p=[b.add('x'),b.add('x')]; k.body=[text('PUBLIC'),text(SECRET+'-body',60,500)+'q 90 0 0 90 60 300 cm /Sec Do Q\n']; k.more=['','']; k.an=[[],[]]; k.cat=''; k.all=None
        k.pic=b.st('/Type /XObject /Subtype /Image /Width 4 /Height 4 /BitsPerComponent 8 /ColorSpace /DeviceGray',DOTS.encode()); k.res=['',f'/XObject << /Sec {k.pic} 0 R >>']
        look_=b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 220 30] /Resources << /Font << /F 3 0 R >> /XObject << /Sec {k.pic} 0 R >> >>',b'/Sec Do '+text(SECRET+'-look',4,8).encode()); k.note=k.on(f'/Subtype /Text /Rect [60 600 80 620] /Contents ({SECRET}-note) /P {k.p[1]} 0 R /AP << /N {look_} 0 R >>',1); k.act=b.add(f'<< /S /Hide /T [{k.note} 0 R] >>')
    def on(k,s,p=0): a=k.b.add(f'<< /Type /Annot {s} >>'); k.an[p].append(a); return a
    def link(k,a): return k.on(f'/Subtype /Link /Rect [60 400 80 420] /A << {a} >>')
    def pattern(k): return k.b.st(f'/Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 9 9] /XStep 9 /YStep 9 /Resources << /XObject << /Sec {k.pic} 0 R >> >>',b'9 0 0 9 0 0 cm /Sec Do')
    def share(k,font='',pics=''): k.all=f'{k.b.add(f"<< /Font << /F 3 0 R {font} >> /XObject << /Sec {k.pic} 0 R {pics} >> /Pattern << /Pt {k.pattern()} 0 R >> >>")} 0 R'; k.body[1]+='/Pattern cs /Pt scn 0 0 90 90 re f '
    def icon(k): return k.b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 9 9] /Resources {k.all}',b'0 0 5 5 re f')
    def tree(k,first,second,title,dest):
        """two bookmarks, the second under the first"""
        o,m,n=[k.b.add('x') for _ in range(3)]; k.b.o[o-1]=f'<< /Type /Outlines /First {m} 0 R /Last {m} 0 R /Count 2 >>'.encode(); k.b.o[m-1]=f'<< /Title ({title}) /Parent {o} 0 R /First {n} 0 R /Last {n} 0 R /Count 1 {first} >>'.encode(); k.b.o[n-1]=f'<< /Title ({dest}) /Parent {m} 0 R {second} >>'.encode(); k.cat+=f' /Outlines {o} 0 R'
    def save(k,name):
        for i,p in enumerate(k.p): s=k.b.st('',k.body[i].encode()); k.b.o[p-1]=f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources {k.all or f"<< /Font << /F 3 0 R >> {k.res[i]} >>"} /Contents {s} 0 R {k.more[i]} /Annots {refs(k.an[i])} >>'.encode()
        return pdf(name,k.b,k.p,k.cat)
def glyph(k,res=''): return f'/T3 << /Type /Font /Subtype /Type3 /FontBBox [0 0 750 750] /FontMatrix [.001 0 0 .001 0 0] {res} /CharProcs << /sq {k.b.st("",b"900 0 0 0 750 750 d1 0 0 750 750 re f")} 0 R >> /Encoding << /Differences [97 /sq] >> /FirstChar 97 /LastChar 97 /Widths [900] >>'
def reply(k): k.on(f'/Subtype /Text /Rect [60 400 80 420] /Contents (hello) /IRT {k.note} 0 R')
def popup(k): pu=k.on(f'/Subtype /Popup /Rect [0 0 90 90] /Contents ({SECRET}-popup) /Parent {k.note} 0 R',1); k.on(f'/Subtype /Text /Rect [60 400 80 420] /Contents (hello) /Popup {pu} 0 R'); k.on(f'/Subtype /Popup /Rect [0 0 90 90] /Parent {k.note} 0 R')
def film(k): k.link(f'/S /Movie /Annotation {k.note} 0 R /Operation /Play'); k.link(f'/S /Rendition /OP 0 /AN {k.note} 0 R /R << /S /MR /N (x) >>'); k.link(f'/S /GoToE /D [0 /Fit] /T << /R /C /P 1 /A {k.note} 0 R >>')
def chain(k):
    x=k.act
    for _ in range(600): x=k.b.add(f'<< /S /Named /N /NextPage /Next {x} 0 R >>')
    k.link(f'/S /URI /URI (x) /Next {x} 0 R'); k.more[0]=f'/AA << /O << /S /Named /N /NextPage /Next [{k.act} 0 R] >> >>'
def whole(k): k.cat=f'/OpenAction << /S /GoTo /D [{k.p[1]} 0 R /Fit] /Next {k.act} 0 R >> /AA << /WS << /S /Named /N /NextPage /Next [{k.act} 0 R] >> >> /Names << /Renditions << /Names [(r) << /S /MR /N ({SECRET}-film) >>] >> /Templates << /Names [(t) {k.p[1]} 0 R] >> >>'
def thread(k): t,a,c=[k.b.add('x') for _ in range(3)]; k.b.o[t-1]=f'<< /F {a} 0 R /I << /Title ({SECRET}-thread) >> >>'.encode(); k.b.o[a-1]=f'<< /T {t} 0 R /N {c} 0 R /V {c} 0 R /P {k.p[0]} 0 R /R [0 0 9 9] >>'.encode(); k.b.o[c-1]=f'<< /T {t} 0 R /N {a} 0 R /V {a} 0 R /P {k.p[1]} 0 R /R [0 0 9 9] >>'.encode(); k.cat=f'/Threads [{t} 0 R]'; k.more=[f'/B [{a} 0 R]',f'/B [{c} 0 R]']; k.link(f'/S /Thread /D {t} 0 R /B {c} 0 R')
def signature(k): st=k.b.add('x'); el=k.b.add(f'<< /S /P /P {st} 0 R /K 0 /ActualText ({SECRET}-words) >>'); k.b.o[st-1]=f'<< /Type /StructTreeRoot /K [{el} 0 R] >>'.encode(); f=k.on('/Subtype /Widget /FT /Sig /T (sig) /V << /Type /Sig /Filter /Adobe.PPKLite /Contents <00> /ByteRange [0 1 2 3] /Reference [<< /Type /SigRef /TransformMethod /FieldMDP /Data 1 0 R >>] >> /Rect [60 400 180 420] /F 4'); k.cat=f'/StructTreeRoot {st} 0 R '+form([f])
def parts(k): a,c,r=[k.b.add('x') for _ in range(3)]; k.b.o[a-1]=f'<< /Type /DPart /Parent {r} 0 R /Start {k.p[0]} 0 R >>'.encode(); k.b.o[c-1]=f'<< /Type /DPart /Parent {r} 0 R /Start {k.p[1]} 0 R /DPM << /Name ({SECRET}-part) >> >>'.encode(); k.b.o[r-1]=f'<< /Type /DPart /DParts [[{a} 0 R {c} 0 R]] >>'.encode(); k.more=[f'/DPart {a} 0 R /PresSteps << /Type /NavNode /NA {k.act} 0 R >>',f'/DPart {c} 0 R /PieceInfo << /App << /Private ({SECRET}-app) >> >>']; k.cat=f'/DPartRoot << /Type /DPartRoot /DPartRootNode {r} 0 R >>'
def layer_names(k): a,c=k.b.add('<< /Type /OCG /Name (Common) >>'),k.b.add(f'<< /Type /OCG /Name ({SECRET}-layer) >>'); k.res[0]=f'/Properties << /L {a} 0 R >>'; k.res[1]+=f' /Properties << /L {c} 0 R >>'; k.body[0]+='/OC /L BDC 1 0 0 rg 100 300 90 90 re f EMC'; k.body[1]+='/OC /L BDC EMC'; k.cat=f'/OCProperties << /OCGs [{a} 0 R {c} 0 R] /D << /OFF [{a} 0 R {c} 0 R] /Order [{a} 0 R [({SECRET}-group) {c} 0 R]] /AS [<< /Event /View /Category [/View] /OCGs [{c} 0 R] >>] >> /Configs [<< /Name ({SECRET}-set) >>] >>'
def noted(k): k.share(); k.on('/Subtype /Text /Rect [60 400 80 420] /Contents (hello)')
def linked(k): k.share(); k.link('/S /URI /URI (http://a)')
def borrowed(k): k.share(pics=f'/Fx {k.b.st("/Type /XObject /Subtype /Form /BBox [0 0 99 99]",b"/Sec Do /Pattern cs /Pt scn 0 0 90 90 re f")} 0 R',font=glyph(k)); k.body[1]+='/Fx Do'
def letters(k): k.share(font=glyph(k,f'/Resources << /XObject << /Sec {k.pic} 0 R >> >>'))
def form_list(k): k.share(); f=k.on('/Subtype /Widget /FT /Tx /T (who) /V (Asha) /DA (/F 12 Tf 0 g) /Rect [60 400 180 420] /F 4'); k.cat=f'/AcroForm << /Fields [{f} 0 R] /DR {k.all} /DA (/F 12 Tf 0 g) >>'
def icons(k): k.share(); f=k.on(f'/Subtype /Widget /FT /Btn /Ff 65536 /T (b) /MK << /I {k.icon()} 0 R /RI {k.icon()} 0 R >> /AP << /N {k.icon()} 0 R /D << /On {k.icon()} 0 R >> >> /Rect [60 400 180 420] /F 4'); k.on(f'/Subtype /Redact /Rect [60 300 80 320] /RO {k.icon()} 0 R'); k.cat=form([f])
def one_name(k): k.all=f'{k.b.add(f"<< /Font << /F 3 0 R >> /XObject << /Sec {k.pic} 0 R >> /Pattern << /F {k.pattern()} 0 R >> /Properties << /F << /ActualText ({SECRET}-prop) >> >> /ColorSpace << /F [/Separation /{SECRET}-ink /DeviceGray << /FunctionType 2 /Domain [0 1] /N 1 >>] >> >>")} 0 R'
def masks(k): g=k.b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 99 99] /Group << /S /Transparency /CS /DeviceGray >> /Resources << /XObject << /Sec {k.pic} 0 R >> >>',b'/Sec Do'); k.all=f'{k.b.add(f"<< /Font << /F 3 0 R >> /XObject << /Sec {k.pic} 0 R >> /ExtGState << /G1 << /SMask << /S /Luminosity /G {g} 0 R >> >> >> >>")} 0 R'
def above(k): a=k.b.add('x'); k.an[0].append(a); s=k.on(f'/Subtype /Widget /Parent {a} 0 R /T (acct) /FT /Tx /V ({SECRET}-v) /Rect [60 400 180 420] /F 4',1); k.b.o[a-1]=f'<< /Type /Annot /Subtype /Widget /T (who) /FT /Tx /V (Asha) /AP << /N {look(k.b,"Asha")} 0 R >> /Rect [60 400 180 420] /F 4 /Kids [{s} 0 R] >>'.encode(); k.cat=form([a],f'/CO [{s} 0 R {a} 0 R]')
def marks_(k): k.tree(f'/Dest [{k.p[1]} 0 R /Fit]',f'/Dest [{k.p[1]} 0 R /Fit]',SECRET+'-title',SECRET+'-sub'); k.cat+=f' /Dests << /{SECRET}-old [{k.p[1]} 0 R /Fit] >> /Names << /Dests << /Names [(a) [{k.p[0]} 0 R /Fit] ({SECRET}-heading) << /D [{k.p[1]} 0 R /Fit] >>] >> >>'
CASES={'a reply to its note':reply,'a pop-up':popup,'film, sound and inner files':film,'a very long chain of actions':chain,'actions of the whole PDF':whole,'a reading thread':thread,'a signature':signature,'parts and steps':parts,'names of layers':layer_names,'shared pattern, page with a note':noted,'shared pattern, page with a link':linked,'a drawing that borrows the list':borrowed,'drawn letters':letters,'the list of the form':form_list,'pictures on buttons':icons,'one name for two things':one_name,'masks':masks,'a box above another':above,'bookmarks and places':marks_}
def leaks(q,pw=None): u=flat(q,pw).lower(); return [w for w in (SECRET.lower(),DOTS.lower(),SECRET.encode('utf-16-be').hex(),SECRET.encode().hex()) if w in u]
def attacks():
    for n,f in CASES.items():
        k=Case(); f(k); p=k.save('case '+n); d=doc(p); one=Img(d['id']); bad=[]; looks=[]
        for w,q in without(d,'case'): 
            if leaks(q): bad.append((w,leaks(q)))
            z=doc(q)['id']; new_=changed(one,Img(z))
            if f is above: new_=[c for c in new_ if not (60<c[0]*595/600<180 and 415<c[1]*595/600<445)] or [v['value'] for v in fields(z)]!=['Asha'] # PDFium shows this odd box only once it stands alone
            if new_: looks.append(w)
        T(f'{n}: nothing comes along',len(leaks(p))>=2 and not bad,bad); T(f'{n}: the kept page looks the same',not looks,looks)
    k=Case(); noted(k); popup(k); above(k); p=k.save('case locked'); q=save('case locked.pdf','lock',id=doc(p)['id'],password='gé'); d=doc(q,'gé'); bad=[(w,leaks(x,'gé' if w=='remove' else None)) for w,x in without(d,'case lk')]; T('a locked PDF: nothing comes along',not any(x for _,x in bad),bad)
def kept_marks():
    k=Case(); k.tree(f'/Dest [{k.p[1]} 0 R /Fit]',f'/Dest [{k.p[0]} 0 R /Fit]','Heading','Kept one'); d=doc(k.save('marks')); u=flat(save('marks.pdf','remove',id=d['id'],pages=[1])); T('a bookmark with kept ones under it stays as a title','(Heading)' in u and '(Kept one)' in u and len(re.findall(r'/Dest \[\s*\d+ 0 R',u))==1,u[:900])
def borrowing():
    """a stamp and a drawing inside a drawing that use the lists of the page"""
    b=new(); im=lambda v: b.st('/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8 /ColorSpace /DeviceGray',v); a,s=im(b'\x30'),im(b'\x31'); st=b.st('/Type /XObject /Subtype /Form /BBox [0 0 100 100]',b'q 90 0 0 90 0 0 cm /Ann Do Q'); deep=b.st('/Type /XObject /Subtype /Form /BBox [0 0 100 100]',b'q 90 0 0 90 0 0 cm /Deep Do Q'); out=b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 100 100] /Resources << /XObject << /In {deep} 0 R >> >>',b'/In Do')
    n=b.add(f'<< /Type /Annot /Subtype /Stamp /Rect [60 100 160 200] /F 4 /AP << /N {st} 0 R >> >>'); pics=f'/XObject << /Pic1 {a} 0 R /Ann {a} 0 R /Deep {a} 0 R /Out {out} 0 R /Sec {s} 0 R >>'
    d=doc(pdf('borrowing',b,[page(b,'q 1 0 0 1 300 300 cm /Out Do Q q 90 0 0 90 60 400 cm /Pic#31 Do Q '+text('one'),f'/Annots [{n} 0 R]',pics),page(b,'/Sec Do','',pics)])); one=Img(d['id']); T('sample shows its stamp and its picture',all(one.at(x/595,1-y/842)[0]<90 for x,y in ((100,150),(100,440))))
    for w,q in without(d,'borrowing'): T(f'{w}: what uses the lists of the page still shows',not changed(one,Img(doc(q)['id'])))
def work_form():
    """a form with groups, sums and links, whose second page goes"""
    b=new(); r,g=b.add('x'),b.add('x'); p=[b.add('x') for _ in range(3)]; w=lambda more,y: b.add(f'<< /Type /Annot /Subtype /Widget /DA (/F 12 Tf 0 g) /Rect [60 {y} 280 {y+30}] /F 4 {more} >>'); t=lambda n,v,y: w(f'/T ({n}) /FT /Tx /V ({v}) /Parent {r} 0 R /AP << /N {look(b,v)} 0 R >>',y); on=lambda n,s,y: w(f'/Parent {g} 0 R /AS /{s} /AP << /N << /{n} {look(b,n)} 0 R /Off {look(b,"")} 0 R >> >>',y)
    a,total=t('who','Asha',600),t('total','5',560); x,y,z=on('x','x',440),on('y','Off',400),on('z','Off',400); s=t('acct',SECRET,300); b.o[g-1]=f'<< /T (pay) /FT /Btn /Ff 49152 /V /x /Parent {r} 0 R /Kids {refs([x,y,z])} >>'.encode(); b.o[r-1]=f'<< /T (form) /Kids {refs([a,total,g,s])} >>'.encode()
    l=[b.add(f'<< /Type /Annot /Subtype /Link /Rect [60 {100+30*i} 90 {120+30*i}] /Contents (link {i}) {to} >>') for i,to in enumerate((f'/A << /S /GoTo /D [{p[2]} 0 R /Fit] >>','/Dest (three)'))]
    for i,an in enumerate(([a,total,x,y,*l],[s,z],[])): c=b.st('',text(f'page {i+1}').encode()); b.o[p[i]-1]=f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F 3 0 R >> >> /Contents {c} 0 R /Annots {refs(an)} >>'.encode()
    d=doc(pdf('work form',b,p,f'/Names << /Dests << /Names [(three) [{p[2]} 0 R /Fit]] >> >> '+form([r],f'/CO [{total} 0 R]'))); one=Img(d['id'])
    for n,q,last in (('remove',save('wf remove.pdf','remove',id=d['id'],pages=[1,3]),2),('extract',save('wf extract.pdf','extract',id=d['id'],pages=[1,3]),2),('black out',save('wf black.pdf','black',id=d['id'],boxes=WIPE),3)):
        e=doc(q); f=fields(e['id']); T(f'work form, {n}: no answers, same look, links lead to the right page',not leaks(q) and not changed(one,Img(e['id'])) and lead(q)=={'link 0':last,'link 1':last},(leaks(q),lead(q))); radio=[v for v in f if v['kind']=='radio']; h=fields(doc(save('wf filled.pdf','form',id=e['id'],values={str(radio[1]['n']):True,str(f[0]['n']):'Ravi'}))['id']); T(f'work form, {n}: it can still be filled in',[v['on'] for v in h if v['kind']=='radio']==[False,True] and h[0]['value']=='Ravi',h)
        if n=='remove': T('remove: the order of sums stays','/CO' in flat(q))
    q=save('wf same.pdf','remove',id=d['id'],pages=[1,2]); T('remove a page without boxes: the form keeps its own names',[v['name'] for v in fields(doc(q)['id'])]==[v['name'] for v in fields(d['id'])] and '(form)' in flat(q),fields(doc(q)['id']))

# ---- 3: layers that are switched off
def layered(name,dark):
    b=new(); h,s=b.add('<< /Type /OCG /Name (Answers) >>'),b.add('<< /Type /OCG /Name (Shown) >>'); body=text('PUBLIC')+'/OC /H BDC 1 0 0 rg 100 300 200 200 re f EMC /OC /S BDC 0 0 1 rg 350 300 200 200 re f EMC'
    k=[page(b,body,'',f'/Properties << /H {h} 0 R /S {s} 0 R >>') for _ in range(2)]; return pdf(name,b,k,f'/OCProperties << /OCGs [{h} 0 R {s} 0 R] /D << {f"/BaseState /OFF /ON [{s} 0 R]" if dark else f"/OFF [{h} 0 R]"} /Order [{h} 0 R {s} 0 R] >> >>')
def seen(i,p=0): g=Img(i,p); return g.at(.3,.5),g.at(.75,.5)
def layers():
    want=((255,255,255),(0,0,255)); a,b=doc(layered('layer',False)),doc(layered('layer dark',True)); T('samples hide one layer and show the other',seen(a['id'])==want and seen(b['id'])==want,(seen(a['id']),seen(b['id'])))
    for n,d in (('layer',a),('layer dark',b)):
        for w,q in without(d,n): i=doc(q)['id']; T(f'{w}, {n}: hidden stays hidden, shown stays shown',seen(i)==want,seen(i)); T(f'{w}, {n}: nothing of Stook is left',b'StkLayers' not in read(q))
    plain=doc(os.path.join(samples.PDF,'Wide map.pdf')); q=save('layers merged.pdf','merge',ids=[plain['id'],a['id'],b['id'],a['id']]); i=doc(q)['id']; g=[seen(i,p) for p in range(1,7)]; T('merge: hidden layers of several files stay hidden',g==[want]*6,g)

# ---- 9: links by name, and attached files
def links():
    b=new(); l=lambda n,to: b.add(f'<< /Type /Annot /Subtype /Link /Rect [60 600 200 620] /Contents (link {n}) {to} >>'); a=[l('text','/A << /S /GoTo /D (two) >>'),l('name','/Dest /old'),l('gone','/A << /S /GoTo /D (three) >>'),l('gone2','/Dest (three)'),l('number','/Dest [1 /Fit]')]; three=field(b,'acct',SECRET)
    k=[page(b,text('one'),f'/Annots {refs(a)}'),page(b,text('two')),page(b,text(SECRET),f'/Annots [{three} 0 R]')]; d=doc(pdf('links',b,k,f'/Dests << /old << /D [{k[1]} 0 R /Fit] >> >> /Names << /Dests << /Kids [<< /Limits [(three) (two)] /Names [(three) [{k[2]} 0 R /Fit] (two) << /D [{k[1]} 0 R /XYZ 0 700 0] >>] >>] >> /EmbeddedFiles << /Names [(a.txt) << /Type /Filespec /F (a.txt) /EF << /F {b.st("",b"hello")} 0 R >> >>] >> >>'))
    w=doc(os.path.join(samples.PDF,'Wide map.pdf')); full={'link text':2,'link name':2,'link gone':3,'link gone2':3,'link number':2}; cut=dict(full,**{'link gone':None,'link gone2':None})
    for n,q,want in (('merge',save('links merged.pdf','merge',ids=[d['id'],w['id']]),full),('merge as the second file',save('links second.pdf','merge',ids=[w['id'],d['id']]),{x:y+1 for x,y in full.items()}),('extract every page',save('links all.pdf','extract',id=d['id'],pages=[1,2,3]),full),('extract two pages',save('links two.pdf','extract',id=d['id'],pages=[1,2]),cut),('remove',save('links removed.pdf','remove',id=d['id'],pages=[1,2]),cut)):
        T(f'{n}: links lead to the right page',lead(q)==want,lead(q)); 
        if want is cut: T(f'{n}: a link does not drag its page along',not found(q,SECRET))
    q=save('links black.pdf','black',id=d['id'],boxes=[{'page':3,'x':0,'y':0,'w':1,'h':1}]); T('black out: links between kept pages work',{x:lead(q)[x] for x in ('link text','link name','link number')}=={'link text':2,'link name':2,'link number':2},lead(q)); T('black out: nothing is dragged along',not found(q,SECRET))
    T('the screen is told about attached files',d.get('attached') is True and w.get('attached') is False,d); r=run('links note.pdf','extract',id=d['id'],pages=[1]); T('and the result says they are not in it','attached' in (r.get('note') or ''),r); r=run('links note2.pdf','remove',id=d['id'],pages=[1,2]); T('remove keeps them and says nothing',not r.get('note') and doc(r['path'])['attached'],r)

# ---- 4, 7: password boxes and flattening
def flatten():
    b=new(); an=[b.add(f'<< /Type /Annot /F 4 {m} >>') for m in ('/Subtype /Highlight /Rect [60 690 300 720] /QuadPoints [60 720 300 720 60 690 300 690] /C [1 1 0]','/Subtype /Square /Rect [60 600 160 650] /C [1 0 0] /IC [1 0 0]','/Subtype /Ink /Rect [60 500 160 550] /InkList [[60 500 160 550 60 550]] /C [0 0 1] /BS << /W 4 >>','/Subtype /Widget /FT /Tx /T (who) /V (ASHA VALUE) /DA (/F 14 Tf 0 g) /Rect [60 400 300 430]','/Subtype /Widget /FT /Tx /T (hindi) /V <FEFF09050928> /DA (/F 14 Tf 0 g) /Rect [60 360 300 390]','/Subtype /Widget /FT /Sig /T (sig) /Rect [0 0 0 0]')]; done=field(b,'total','1,234.00','',300); b.o[done-1]=b.o[done-1].replace(b'/V (1,234.00)',b'/V (1234)')
    d=doc(pdf('bare',b,[page(b,text('HIGHLIGHTED',62),f'/Annots {refs([*an,done])}'),page(b,text('two'))],form([*an[3:],done]))); a=Img(d['id']); r=run('bare flat.pdf','flatten',id=d['id']); z=doc(r['path']); m=call('/api/marks',{'id':z['id']}); T('flatten: no boxes or notes are left',m=={'boxes':0,'notes':0} and not r.get('note'),(m,r))
    g=Img(z['id']); T('flatten: the notes are still seen',all(a.at(x/595,1-y/842)==g.at(x/595,1-y/842)!=(255,255,255) for x,y in ((290,695),(110,625))),[g.at(x/595,1-y/842) for x,y in ((290,695),(110,625))]); w=words(z['id']); T('flatten: a typed value is seen','VALUE' in w,w); T('flatten: a drawing that was there stays as it was','1,234.00' in w,w); ink=sum(g.at(x/595,1-y/842)[0]<130 for x in range(60,120) for y in range(362,390)); T('flatten: a Hindi value is drawn',ink>15,ink)
    b=new(); n=[b.add('<< /Type /Annot /Subtype /Polygon /Rect [60 600 160 650] /Vertices [60 600 160 600 110 650] /C [1 0 0] /F 4 >>'),b.add('<< /Type /Annot /Subtype /Square /Rect [60 500 160 550] /C [1 0 0] /F 4 >>')]; d=doc(pdf('undrawn',b,[page(b,'',f'/Annots {refs(n)}')])); r=run('undrawn flat.pdf','flatten',id=d['id']); m=call('/api/marks',{'id':doc(r['path'])['id']}); T('flatten says so when a note stays a note',m['notes']==1 and 'still a note' in (r.get('note') or ''),(m,r))
def pin():
    b=new(); f=[b.add(f'<< /Type /Annot /Subtype /Widget /F 4 {m} >>') for m in ('/FT /Tx /T (who) /V (Asha) /DA (/F 14 Tf 0 g) /Rect [60 600 280 630]','/FT /Tx /Ff 8192 /T (pin) /V (7654321) /DA (/F 14 Tf 0 g) /Rect [60 300 280 330]','/FT /Ch /Ff 2097152 /T (many) /V [(one) (two)] /Opt [(one) (two) (three)] /DA (/F 12 Tf 0 g) /Rect [60 400 200 470]','/FT /Btn /T (ck) /V /Yes /AS /Yes /Rect [60 500 90 530] /MK << /CA (4) /BC [0] >>')]
    p=pdf('pin',b,[page(b,text('form'),f'/Annots {refs(f)}')],form(f,'/NeedAppearances true')); d=doc(p); a=Img(d['id']); other=lambda z: len([c for c in changed(a,z,90) if .36<c[1]/a.h<.6])
    stars=save('pin stars.pdf','form',id=d['id'],values={'1':'*******'}); y=Img(doc(stars)['id']); box=lambda g: [g.at(x/595,1-v/842)[0]<130 for x in range(60,180,2) for v in range(302,330,2)]
    q=save('pin filled.pdf','form',id=d['id'],values={'0':'Ravi'}); T('fill in: a password box shows stars',box(Img(doc(q)['id']))==box(y)); z=doc(save('pin flat.pdf','flatten',id=d['id'])); T('flatten: a password box shows stars','7654321' not in words(z['id']),words(z['id'])); m=call('/api/marks',{'id':z['id']}); T('flatten: the tick box is part of the page',m['boxes']==0,m); T('flatten: tick and chosen lines look the same',other(Img(z['id']))<60,other(Img(z['id'])))

# ---- 6, 11: compress
def compress():
    W,H=1240,1754; raw=bytes(0 if (x//6+y//6)%2 else 255 for y in range(H) for x in range(W)); small=lambda i: call('/api/compress',{'id':i,'level':'medium'}); size=lambda n,c: [int(x) for x in re.findall(r'/(?:Width|Height) (\d+)',flat(save(n,'compress',id=c['made']['id'])))]
    for n,crop,scale in (('whole','/MediaBox [0 0 595 842]',1),('cropped','/MediaBox [0 0 595 842] /CropBox [200 300 350 450]',1),('drawn small','/MediaBox [0 0 595 842]',.25)):
        b=new(); im=b.st(f'/Type /XObject /Subtype /Image /Width {W} /Height {H} /BitsPerComponent 8 /ColorSpace /DeviceGray',raw); fo=b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 595 842] /Resources << /XObject << /I {im} 0 R >> >>',b'q 595 0 0 842 0 0 cm /I Do Q'); s=b.st('',f'q {scale} 0 0 {scale} 0 0 cm /Fo Do Q'.encode())
        d=doc(pdf('form '+n,b,[b.add(f'<< /Type /Page /Parent 2 0 R {crop} /Resources << /XObject << /Fo {fo} 0 R >> >> /Contents {s} 0 R >>')])); c=small(d['id']); z=size(f'form {n} small.pdf',c); T(f'a picture inside a drawing, {n}, keeps its sharpness' if scale==1 else 'one drawn small is made smaller',sorted(z)==[W,H] if scale==1 else max(z)<700,z)
    j=read(os.path.join(samples.PICS,'Photo.jpg')); k=j.find(b'\xff\xe0'); j=j[:k]+j[k+2+struct.unpack('>H',j[k+2:k+4])[0]:]; b=new(); im=b.st('/Type /XObject /Subtype /Image /Width 3000 /Height 2000 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Filter /DCTDecode /DecodeParms << /ColorTransform 0 >>',j); d=doc(pdf('odd colours',b,[page(b,'q 500 0 0 333 40 300 cm /I Do Q','',f'/XObject << /I {im} 0 R >>')])); c=small(d['id']); x,y=Img(d['id']).at(.5,.5),Img(c['made']['id']).at(.5,.5); T('a photo with its own way of keeping colour looks the same',max(abs(p-q) for p,q in zip(x,y))<6,(x,y))

# ---- 8, 10
def halves():
    b=new(); cm=b.st('',b'/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n/CMapName /X def\n/CMapType 2 def\n1 begincodespacerange\n<00> <FF>\nendcodespacerange\n2 beginbfchar\n<41> <D835DC65>\n<42> <D83DDE00>\nendbfchar\nendcmap\nend\nend'); b.o[2]=f'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode {cm} 0 R >>'.encode(); d=doc(pdf('maths',b,[page(b,text('A B AB'))]))
    t=open(save('maths.txt','text',id=d['id']),encoding='utf-8-sig').read(); T('maths letters and emoji reach the text file',t.split()==['\U0001d465','\U0001f600','\U0001d465\U0001f600'],t); import zipfile; x=zipfile.ZipFile(save('maths.docx','word',id=d['id'])).read('word/document.xml').decode(); T('and the Word file','\U0001d465' in x and '\U0001f600' in x)
def opened():
    for n,c in (('a measure set, then a state left open','0.5 0 0 0.5 0 0 cm q '+text('BODY',200,900)),('two states left open','q 0.5 0 0 0.5 0 0 cm q 1 0 0 1 9 9 cm '+text('BODY',200,900)),('one closed too often','Q 0.5 0 0 0.5 0 0 cm '+text('BODY',200,900)),('q inside words, a note and a small picture','0.5 0 0 0.5 0 0 cm q (q q \\) q) pop % q q\n BI /W 8 /H 1 /BPC 8 /CS /G ID q q EIq EI Q')):
        b=new(); d=doc(pdf('open',b,[page(b,c.replace(' pop',' Tj'))])); g=Img(doc(save('open added.pdf','add',id=d['id'],items=[{'page':1,'kind':'box','fill':True,'colour':'#ff0000','x':300,'y':400,'w':100,'h':100}]))['id']); T(f'{n}: a new box is where it was put',g.at(305/595,405/842)==g.at(395/595,495/842)==(255,0,0)!=g.at(290/595,390/842),[g.at(305/595,405/842),g.at(395/595,495/842)])

# ---- 12 to 16
def locks():
    p=os.path.join(S,'accent.pdf'); a=[b'qpdf',b'--allow-weak-crypto',b'--password-mode=bytes',b'--encrypt','café'.encode('latin-1'),b'own',b'128',b'--use-aes=y',b'--',os.path.join(samples.PDF,'Sample trip.pdf').encode(),p.encode()]; Q.qpdfjob_run_from_argv((ctypes.c_char_p*(len(a)+1))(*a,None)); d=doc(p,'café')
    for o,k in (('extract',{'pages':[1]}),('crop',{'pages':[1],'box':{'x':.1,'y':.1,'w':.5,'h':.5}}),('info',{'title':'x'}),('remove',{'pages':[1]}),('flatten',{})): r=run('accent.pdf',o,id=d['id'],**k); T(f'an older lock with an accent: {o}','path' in r,r)
    r=call('/api/compress',{'id':d['id'],'level':'medium'}); T('an older lock with an accent: compress','made' in r,r)
def held():
    k=ctypes.windll.kernel32; k.CreateFileW.restype=ctypes.c_void_p; k.CloseHandle.argtypes=[ctypes.c_void_p]; p=os.path.join(S,'held.pdf'); shutil.copy(os.path.join(samples.PDF,'Sample trip.pdf'),p); d=doc(p); h=k.CreateFileW(p,0x80000000,0,None,3,0,None)
    try:
        for o,q in (('extract',{'pages':[1]}),('crop',{'pages':[1],'box':{'x':.1,'y':.1,'w':.5,'h':.5}}),('flatten',{})): r=run('held.pdf',o,id=d['id'],**q); T(f'held by another program: {o} says so','Another program' in r.get('error','').replace('held out',''),r)
        r=call('/api/form',{'id':d['id']}); T('held by another program: the form says so','Another program' in r.get('error',''),r)
    finally: k.CloseHandle(h)
def messages():
    p=os.path.join(samples.PDF3,'Bad index.pdf'); d=doc(p)
    for o,q in (('extract',{'pages':[1]}),('info',{'title':'x'}),('lock',{'password':'a'}),('flatten',{})): r=run('bad.pdf',o,id=d['id'],**q); T(f'a broken index: {o} points to Repair','Try Repair' in r.get('error','') and 'WARNING' not in r['error'],r)
    p=os.path.join(S,'my password list.pdf'); s=read(os.path.join(samples.PDF,'Sample trip.pdf')).replace(b'/Type /Pages',b'/Type /Pagez').replace(b'/Kids',b'/Kidz'); open(p,'wb').write(s); d=doc(p); r=run('pw.pdf','extract',id=d['id'],pages=[1]); T('a file called password is not taken for a locked one','password' not in r.get('error','') and 'Try Repair' in r.get('error',''),r)
    d=doc(os.path.join(samples.PDF,'Sample trip.pdf')); t=os.path.join(V,'read only.pdf'); shutil.copy(p,t); os.chmod(t,0o444); r=run(t,'extract',id=d['id'],pages=[1]); os.chmod(t,0o666); T('a read-only file is named as the reason','read-only' in r.get('error',''),r)
    f=os.path.join(S,'nowrite'); os.makedirs(f,exist_ok=True); me=os.environ['USERNAME']; subprocess.run(['icacls',f,'/deny',me+':(WD,AD)'],capture_output=True); r=run(os.path.join(f,'x.pdf'),'crop',id=d['id'],pages=[1],box={'x':.1,'y':.1,'w':.5,'h':.5}); subprocess.run(['icacls',f,'/remove:d',me],capture_output=True); T('crop into a closed folder says so','folder' in r.get('error',''),r)
def long():
    p=os.path.join(S,'A long report name '*6+'end.pdf'); shutil.copy(os.path.join(samples.PDF,'Sample trip.pdf'),p); d=doc(p); f=os.path.join(S,'long home'); os.makedirs(f)
    for o,q in (('split',{'groups':[[1],[2,3]]}),('img',{'pages':[1,2],'kind':'png'})): r=run(f,o,id=d['id'],**q); T(f'a long name: {o} works','path' in r and len(os.listdir(r['path']))==2 and all(x.startswith('A long report name') for x in os.listdir(r['path'])),r)
    deep=os.path.join(f,'d'*(236-len(f))); os.makedirs('\\\\?\\'+deep); r=run(deep,'split',id=d['id'],groups=[[1],[2]]); T('a folder too deep: a plain message','path' in r or 'too long' in r['error'] and 'inside Stook' not in r['error'],r); T('and no empty folder is left','path' in r or not os.listdir('\\\\?\\'+deep),os.listdir('\\\\?\\'+deep))
    r=call('/api/open',{'path':os.path.join(deep,'n'*60+'.pdf')}); T('opening a path that is too long: a plain message','inside Stook' not in r.get('error','inside Stook'),r)
def start():
    global server
    server=subprocess.Popen([os.path.join(O,'Server.exe'),os.path.join(os.path.dirname(samples.HERE),'ui'),D,'8132'],cwd=O,stdout=subprocess.PIPE); server.stdout.readline()
def stop(): server.kill(); server.wait()
def settings():
    f=os.path.join(D,'settings.json'); stop(); keep=read(f) if os.path.exists(f) else b'{}'
    for bad in ('D:\\bad|name.pdf','','D:\\'+'x'*300+'.pdf'):
        with open(f,'w') as o: json.dump({'textSize':120,'recent':[bad,'D:\\good.pdf']},o)
        start(); r=call('/api/start',{}); T('starts with a bad name in the list: '+(bad[:12] or 'empty'),r.get('settings',{}).get('textSize')==120 and [x['name'] for x in r['settings']['recent']]==['good.pdf'],r); stop()
    os.replace(f,f+'.new'); start(); r=call('/api/start',{}); T('settings survive a power cut while saving',r.get('settings',{}).get('textSize')==120,r); call('/api/settings',{'textSize':100}); T('and are saved again',b'100' in read(f)); stop()
    with open(f,'wb') as o: o.write(keep)
    start()
def race():
    p=os.path.join(samples.PDF,'Sample trip.pdf'); bad=[]; end=[False]
    def opens():
        while not end[0]: r=call('/api/open',{'path':p}); 'error' in r and bad.append(r)
    t=[threading.Thread(target=opens) for _ in range(6)]; [x.start() for x in t]
    for _ in range(150): r=call('/api/start',{}); 'error' in r and bad.append(r)
    end[0]=True; [x.join() for x in t]; call('/api/start',{}); T('starting over while files open',not bad,bad[:2])

if __name__=='__main__':
    shutil.rmtree('\\\\?\\'+S,ignore_errors=True)
    for f in (V,D,c5.TMP): os.makedirs(f,exist_ok=True)
    if samples.missing(): samples.make_all()
    os.add_dll_directory(samples.PARTS); Q=ctypes.CDLL(os.path.join(samples.PARTS,'qpdf30.dll')); start()
    try:
        for n,f in (('buttons that name boxes',buttons),('what a removed page leaves',left_behind),('shared lists',shared),('every other way',attacks),('bookmarks',kept_marks),('borrowed lists',borrowing),('a work form',work_form),('hidden layers',layers),('links and attached files',links),('flatten',flatten),('password box',pin),('compress',compress),('maths letters',halves),('pages left open',opened),('older locks',locks),('held files',held),('messages',messages),('long names',long),('settings',settings),('starting over',race)): part(n,f)
        left=[f for _,_,fs in os.walk(D) for f in fs if f.startswith('stook-')]; T('no leftovers',not left,left)
    finally: stop()
    print(c5.ok,'passed',c5.bad,'failed')
