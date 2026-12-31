# Faults found by the review of 31 December 2026: private answers left after blacking out, tick boxes, choices, stamped scans, and big files.
# Standard library only. Needs test/out/Server.exe (server.ps1), and the samples check6.py makes.
import os,sys,shutil,subprocess,struct,time,random
sys.dont_write_bytecode=True
import samples, check5 as c5
from check5 import T,part,post,call,doc,save,read,Img,changed,found,words,SECRET

S=os.path.join(samples.WORK,'seven'); V=os.path.join(S,'out'); D=os.path.join(S,'data'); TMP=os.path.join(samples.WORK,'tmp')
c5.B='http://127.0.0.1:8130'; c5.V=V
src=lambda n: os.path.join(S,n+'.pdf'); JPG=os.path.join(samples.WORK,'six','clean.jpg'); A4='/MediaBox [0 0 595 842]'
fields=lambda i: call('/api/form',{'id':i})['fields']

def pages(b,per):
    """per: the annotations of each page"""
    r=[]
    for n,l in enumerate(per):
        s=b.st('',f'BT /F 14 Tf 60 700 Td (PUBLICWORDS page {n+1}) Tj ET'.encode()); r.append(b.add(f'<< /Type /Page /Parent 2 0 R {A4} /Resources << /Font << /F 3 0 R >> >> /Contents {s} 0 R /Annots [{" ".join(f"{a} 0 R" for a in l)}] >>'))
    return r
def look(b,t): return b.st('/Type /XObject /Subtype /Form /BBox [0 0 220 30] /Resources << /Font << /F 3 0 R >> >>',f'BT /F 12 Tf 4 8 Td ({t}) Tj ET'.encode())
def box(b,up,y,more,name=''): return b.add(f'<< /Type /Annot /Subtype /Widget /Parent {up} 0 R {name} /DA (/F 12 Tf 0 g) /Rect [60 {y} 280 {y+30}] /F 4 {more} >>')
def tick(b,up,y,state,on,name=''): return b.add(f'<< /Type /Annot /Subtype /Widget /Parent {up} 0 R {name} /Rect [60 {y} 80 {y+20}] /F 4 /AS {state if on else "/Off"} /AP << /N << {state} {look(b,"X")} 0 R /Off {look(b,"")} 0 R >> >> >>')
def branch(b,at,kids,more): b.o[at-1]=f'<< {more} /Kids [{" ".join(f"{k} 0 R" for k in kids)}] >>'.encode()
def form(b,name,per,roots): b.save(src(name),pages(b,per),f'/AcroForm << /Fields [{" ".join(f"{r} 0 R" for r in roots)}] /DR << /Font << /F 3 0 R >> >> >>')

def tree_sample():
    """every box hangs under one root, as in government forms; the answers on page 2 are private"""
    b=samples.B(); b.add(samples.F); root,one,two,pay,both=[b.add('x') for _ in range(5)]; el=b.add('x')
    who=box(b,one,600,f'/FT /Tx /V (Asha) /AP << /N {look(b,"Asha")} 0 R >>','/T (who)'); r1=tick(b,pay,550,'/cash',True); r2=tick(b,pay,520,'/card',False); b1=box(b,both,480,f'/AP << /N {look(b,"shared")} 0 R >>'); b2=box(b,both,480,f'/AP << /N {look(b,"shared")} 0 R >>')
    acct=box(b,two,600,f'/FT /Tx /V ({SECRET}) /AP << /N {look(b,SECRET)} 0 R >>','/T (acct)'); link=b.add(f'<< /Type /Annot /Subtype /Link /Rect [60 400 200 420] /A << /S /GoTo /D [0 /Fit] /SD [{el} 0 R /Fit] >> >>')
    b.o[el-1]=f'<< /Type /StructElem /S /P /ActualText ({SECRET} heading) >>'.encode()
    branch(b,root,[one,two],'/T (form1)'); branch(b,one,[who,pay,both],f'/T (page1) /Parent {root} 0 R'); branch(b,two,[acct],f'/T (page2) /Parent {root} 0 R'); branch(b,pay,[r1,r2],f'/T (pay) /FT /Btn /Ff 49152 /V /cash /Parent {one} 0 R'); branch(b,both,[b1,b2],f'/T (both) /FT /Tx /V (shared) /Parent {one} 0 R')
    form(b,'tree',[[who,r1,r2,b1,link],[acct,b2]],[root])
def boxes_sample():
    b=samples.B(); b.add(samples.F); yn,pa,pb,ga,gb,ac=[b.add('x') for _ in range(6)]
    y=tick(b,yn,700,'/0',False); n=tick(b,yn,670,'/1',True); branch(b,yn,[y,n],'/T (agree) /FT /Btn /V /1')
    a=[tick(b,ga,640,'/m',False),tick(b,ga,610,'/f',False)]; c=[tick(b,gb,580,'/m',False),tick(b,gb,550,'/f',False)]
    branch(b,ga,a,f'/T (gender) /FT /Btn /Ff 49152 /Parent {pa} 0 R'); branch(b,gb,c,f'/T (gender) /FT /Btn /Ff 49152 /Parent {pb} 0 R'); branch(b,pa,[ga],'/T (applicant)'); branch(b,pb,[gb],'/T (spouse)')
    u=tick(b,ac,500,'/ausgew#e4hlt',False); w=tick(b,ac,470,'/nein',True); branch(b,ac,[u,w],'/T (wahl) /FT /Btn /V /nein')
    st=b.add(f'<< /Type /Annot /Subtype /Widget /FT /Ch /Ff 131072 /T (state) /V (KA) /Opt [[(MH) (Maharashtra)] [(KA) (Karnataka)] [(KL) (Kerala)]] /I [1] /DA (/F 12 Tf 0 g) /Rect [60 400 280 430] /F 4 /AP << /N {look(b,"Karnataka")} 0 R >> >>')
    form(b,'boxes',[[y,n,*a,*c,u,w,st]],[yn,pa,pb,ac,st])
def picture(name,w,h,top,n=1):
    b=samples.B(); b.add(samples.F); d=read(JPG); p=b.st('/Type /XObject /Subtype /Image /Width 1654 /Height 2339 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode',d); kids=[]
    for _ in range(n): s=b.st('',(f'q {w} 0 0 {h} 0 0 cm /P Do Q\n'+(f'BT /F 8 Tf 20 {h-16} Td ({top}) Tj ET' if top else '')).encode()); kids.append(b.add(f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w} {h}] /Resources << /Font << /F 3 0 R >> /XObject << /P {p} 0 R >> >> /Contents {s} 0 R >>'))
    b.save(src(name),kids)
def editions():
    """two editions of a long book with thousands of small edits"""
    r=random.Random(3); names=[f'w{i}' for i in range(4000)]; old=[[[r.choice(names) for _ in range(12)] for _ in range(40)] for _ in range(300)]
    for name,change in (('old',False),('new',True)):
        q=random.Random(4); b=samples.B(); b.add(samples.F); kids=[]
        for p in old:
            t='BT /F 9 Tf 40 800 Td 18 TL '+''.join('('+' '.join('edited' if change and q.random()<.07 else w for w in l)+") ' " for l in p)+'ET'; s=b.st('',t.encode()); kids.append(b.add(f'<< /Type /Page /Parent 2 0 R {A4} /Resources << /Font << /F 3 0 R >> >> /Contents {s} 0 R >>'))
        b.save(src(name),kids)

def after(label,q,kept):
    T(f'{label}: private answers are gone from the file',not found(q,SECRET),found(q,SECRET)); z=doc(q); f=fields(z['id']); T(f'{label}: the kept page keeps its boxes',len([x for x in f if x['page']==kept])==4,f); by={(x['name'].split('.')[-1].split('_')[-1],x.get('mark')):x for x in f}; return z,f
def private():
    d=doc(src('tree')); T('sample really holds the secret',found(src('tree'),SECRET)); one=Img(d['id'])
    z,f=after('black out',save('tree black.pdf','black',id=d['id'],boxes=[{'page':2,'x':.05,'y':.2,'w':.9,'h':.2}]),0); T('black out: the kept page looks the same',not changed(one,Img(z['id'])))
    text=[x for x in f if x['kind']=='text' and x['value']=='Asha']; radio=[x for x in f if x['kind']=='radio']; T('black out: answers on the kept page stay',len(text)==1 and [x['on'] for x in radio]==[True,False],f)
    y=doc(save('tree refilled.pdf','form',id=z['id'],values={str(text[0]['n']):'Ravi',str(radio[1]['n']):True})); g=fields(y['id']); T('black out: the kept page can still be filled in',[x['on'] for x in g if x['kind']=='radio']==[False,True] and any(x['value']=='Ravi' for x in g),g)
    after('extract',save('tree page.pdf','extract',id=d['id'],pages=[1]),0)
    q=os.path.join(V,'tree whole.pdf'); q=save('tree whole.pdf','extract',id=d['id'],pages=[1,2]); T('every page kept: nothing is lost',len(fields(doc(q)['id']))==6,fields(doc(q)['id']))
def ticks():
    d=doc(src('boxes')); f=fields(d['id']); run=lambda n,v: fields(doc(save(n,'form',id=d['id'],values=v))['id']); yes,no=f[0]['n'],f[1]['n']
    T('Yes instead of No',[x['on'] for x in run('yes.pdf',{str(yes):True,str(no):False})[:2]]==[True,False]); T('neither',[x['on'] for x in run('neither.pdf',{str(no):False})[:2]]==[False,False])
    r=[x for x in f if x['kind']=='radio']; T('groups with one name are told apart',len({x.get('group') for x in r})==2 and r[0].get('group')==r[1].get('group')!=r[2].get('group') and [x.get('mark') for x in r]==['m','f','m','f'],r)
    g=[x['on'] for x in run('radios.pdf',{str(r[0]['n']):True,str(r[3]['n']):True}) if x['kind']=='radio']; T('both groups are saved',g==[True,False,False,True],g)
    c=[x for x in f if x['kind']=='check'][2:]; z=doc(save('accent.pdf','form',id=d['id'],values={str(c[0]['n']):True,str(c[1]['n']):False})); g=[x['on'] for x in fields(z['id']) if x['kind']=='check'][2:]; a,b=Img(d['id']),Img(z['id'])
    T('a state with an accent is ticked',g==[True,False],g); at=lambda y: any(abs(p[1]*842/a.h-(842-y-10))<12 for p in changed(a,b)); T('and shows',at(500) and at(470))
def choices():
    d=doc(src('boxes')); f=fields(d['id'])[-1]; T('choices are shown in words',f['options']==['Maharashtra','Karnataka','Kerala'] and f['value']=='Karnataka',f)
    q=save('state.pdf','form',id=d['id'],values={str(f['n']):'Kerala'}); z=doc(q); g=fields(z['id'])[-1]; T('the chosen one is kept',g['value']=='Kerala',g); T('and the form holds its code',found(q,'KL') and not found(q,'/I [ 1 ]'))
def stamped():
    d=doc(src('stamped')); T('stamped words are there',words(d['id'])!=''); t=time.time(); z=doc(save('stamped read.pdf','scan',id=d['id'])); w=words(z['id'])
    T('a scan with a stamped line is read',all(x in w for x in ('lighthouse','journey','Bread')),w[:200]); T('the stamped line is not there twice',w.count('Envelope')==1,w.count('Envelope')); T('looks the same',not changed(Img(d['id']),Img(z['id'])))
def huge():
    d=doc(src('huge')); t=time.time(); z=doc(save('huge read.pdf','scan',id=d['id'])); t=time.time()-t; T('a giant page is read',all(x in words(z['id']) for x in ('lighthouse','journey')),words(z['id'])[:200]); T('three giant pages in time',t<20,t)
    m=int(subprocess.run(['powershell','-NoProfile','-Command',f'[int]((Get-Process -Id {server.pid}).PeakWorkingSet64/1MB)'],capture_output=True,text=True).stdout); T('without filling the memory',m<900,m); print('     giant pages:',round(t,1),'s, most memory',m,'MB')
def many():
    a,b=doc(src('old')),doc(src('new')); t=time.time(); r=call('/api/compare',{'a':a['id'],'b':b['id']}); t=time.time()-t; T('thousands of changes are found',len(r.get('changes',[]))>5000,len(r.get('changes',[]))); T('in time',t<15,t); print('     comparing:',round(t,1),'s,',len(r.get('changes',[])),'changes')

if __name__=='__main__':
    shutil.rmtree(S,ignore_errors=True)
    for f in (V,D,TMP): os.makedirs(f,exist_ok=True)
    tree_sample(); boxes_sample(); picture('stamped',595,842,'DocuSign Envelope ID: 3F25AB90-11CD'); picture('huge',3024,4276,'',3); editions(); O=os.path.join(samples.HERE,'out')
    server=subprocess.Popen([os.path.join(O,'Server.exe'),os.path.join(os.path.dirname(samples.HERE),'ui'),D,'8130'],cwd=O,stdout=subprocess.PIPE); server.stdout.readline()
    try:
        for n,f in (('private answers',private),('tick boxes',ticks),('choices',choices),('stamped scan',stamped),('many changes',many),('giant pages',huge)): part(n,f)
        for i in c5.used: post('/api/close',{'id':i})
        left=[f for _,_,fs in os.walk(D) for f in fs if f.startswith('stook-')]; T('no leftovers',not left,left)
    finally: server.kill()
    print(c5.ok,'passed',c5.bad,'failed')
