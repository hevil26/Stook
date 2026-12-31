# Saving as text, Excel, Word and PowerPoint. Standard library only. Needs test/out/Server.exe (server.ps1).
import json,urllib.request,subprocess,os,shutil,re,hashlib,sys,zipfile,posixpath,zlib
import xml.etree.ElementTree as ET
sys.dont_write_bytecode=True
import samples
HERE=samples.HERE
S=os.path.join(samples.WORK,'four'); V=os.path.join(S,'out'); D=os.path.join(S,'data'); TMP=os.path.join(samples.WORK,'tmp')
B='http://127.0.0.1:8125'; LOCKED=os.path.join(samples.PDF,'Locked.pdf')

# ---- samples
# Helvetica advance widths for characters 32 to 126; anything else counts as a plain letter
WID=[int(x) for x in ('278 278 355 556 556 889 667 191 333 333 389 584 278 333 278 278 '+'556 '*10+'278 278 584 584 584 556 1015 '
    '667 667 722 722 667 611 778 722 278 500 667 556 833 722 778 667 778 722 667 611 722 667 944 667 667 611 278 278 278 469 556 333 '
    '556 556 500 556 556 278 556 556 222 222 500 222 833 556 556 556 556 333 500 278 556 500 722 500 500 500 334 260 334 584').split()]
width=lambda s,size: sum(WID[ord(c)-32] if 32<=ord(c)<127 else 556 for c in s)*size/1000
FONT={'':'F1','b':'F2','i':'F3'}
def show(x,y,size,*runs):
    """runs: strings, or (string, 'b' or 'i'); they follow each other on one line"""
    s=f'BT {x:.2f} {y:.2f} Td '
    for r in runs:
        t,f=(r,'') if isinstance(r,str) else r
        s+=f'/{FONT[f]} {size} Tf ({samples.esc(t)}) Tj '
    return s+'ET\n'
def wrap(text,size,w):
    lines=['']
    for word in text.split():
        t=(lines[-1]+' '+word).strip()
        if lines[-1] and width(t,size)>w: lines.append(word)
        else: lines[-1]=t
    return lines
def para(x,y,lines,styles={},size=12,lead=15):
    s=''
    for i,l in enumerate(lines):
        runs=[(p,styles[p]) if p in styles else p for p in re.split('('+'|'.join(map(re.escape,styles))+')',l) if p] if styles else [l]
        s+=show(x,y-i*lead,size,*runs)
    return s
def doc(name,pages,more=''):
    """pages: (content, width, height, image or None as (pixel w, pixel h, rgb bytes))"""
    b=samples.B()
    for f in ('Helvetica','Helvetica-Bold','Helvetica-Oblique'): b.add(f'<< /Type /Font /Subtype /Type1 /BaseFont /{f} /Encoding /WinAnsiEncoding >>')
    kids=[]
    for c,w,h,im in pages:
        x=''
        if im: m=b.st(f'/Type /XObject /Subtype /Image /Width {im[0]} /Height {im[1]} /BitsPerComponent 8 /ColorSpace /DeviceRGB /Filter /FlateDecode',zlib.compress(im[2])); x=f'/XObject << /Im {m} 0 R >>'
        n=b.st('',c.encode('cp1252'))
        kids.append(b.add(f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w} {h}] /Resources << /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R >> {x} >> /Contents {n} 0 R {more} >>'))
    b.save(os.path.join(S,name+'.pdf'),kids)
a4=lambda c,im=None: (c,595,842,im)
picture=lambda w,h: (w,h,bytes(v for y in range(h) for x in range(w) for v in (x*255//w,y*255//h,90)))

HEAD='A week along the northern coast'
P1=('We left the harbour before sunrise and followed the narrow road north while the fog lifted slowly from the fields. '
    'The first village had one bakery, two boats and a remarkable view across the water. Nobody there was in any hurry, '
    'so we stayed for a second cup of coffee and watched the fishermen mend their nets beside the old stone wall.')
P2=('By the afternoon the weather had turned and the rain came sideways over the hills. We found shelter in a small '
    'museum where a patient guide explained how the lighthouse was built. It took nine years of careful work, and the '
    'keepers lived inside it through many winters that were colder than anything we could honestly imagine today.')
ACCENTS='Crème brûlée, façade, naïve, jalapeño, Zürich and São Paulo.'
ABOVE='The figures below were counted at the end of the month.'; BELOW='Please return the signed sheet to the office by Friday.'
WRAPPED=('Ships in two boxes, check','both before signing')
RULED=[['Item','Code','Amount','Notes'],['Widget','007','1,240','Plain'],['Gadget','1234567890123456','12.50',''],
       ['Bracket','042','-3',' '.join(WRAPPED)],['Hinge','A17','3','Spare'],['Washer','B02','200','Last']]
OPEN_=[['Fruit','Boxes','Price'],['Apples','12','3.50'],['Pears','7','4.25'],['Plums','130','2.10'],['Figs','4','11.00'],['Grapes','58','6.75'],['Melons','9','1.20'],['Quinces','21','5.40']]
LEFT=('Gardeners in the valley begin their year long before the frost has gone. They sort seeds at the kitchen table, mend the handles '
      'of spades and argue politely about which beans did best. When the soil is finally warm enough to crumble in the hand, the first '
      'rows of peas go in, followed by onions and a hopeful line of early lettuce. Much can still go wrong. A late cold night will take '
      'the tender leaves, and the pigeons are always watching from the fence. Still, most people plant a little more than they need, '
      'because a neighbour is sure to run short, and sharing the extra is half of the pleasure of growing anything at all in a place '
      'where summers are brief and the evenings turn cool without much warning to anyone who works outside in them. By the end of the month the plots are neat and green, the water butts are '
      'half empty and somebody has already begun to talk about next year and which corner should be left to rest.')
RIGHT=('Meanwhile the town library has started lending tools as well as books. A member may borrow a drill for three days or a sewing '
       'machine for a full week, provided it comes back clean and in working order. The idea seemed odd to some readers at first, yet '
       'the shelves in the back room are now rarely full. Volunteers check every item on return and keep a careful card for each one. '
       'Ladders are popular in autumn, when gutters fill with leaves, while the jam pans disappear in August. The librarians say the '
       'scheme has brought in people who had not visited for years, and several of them have since stayed to browse, to sit by the '
       'window or to join the reading group that meets on alternate Thursdays in the small room upstairs near the old stairs. Nobody planned any of this, the head librarian admits, but she has no wish to stop it now and '
       'has asked the council for one more cupboard and a better lock for the shed behind the building.')
LL=wrap(LEFT,11,215)[:20]; RL=wrap(RIGHT,11,215)[:20]
LONG_HEAD=['No','Station','Reading']; LONG=[[str(i),f'Station {chr(65+i%26)}{i}',f'{i*3+100}'] for i in range(1,76)]
FIRST='This report begins before the picture and ends this first paragraph here.'; SECOND='The second paragraph follows underneath the picture on the same page.'
WIDE='The wide page comes first.'; TALL='The tall page comes second.'

# a bank statement with lines between the columns, under the header and at the bottom, and none between the rows
BANK_X=[40,100,270,345,415,485,555]
BANK=[['Date','Narration','Ref','Debit','Credit','Balance'],['','Opening balance','','','','1,24,000.00']]+[
    [f'{i:02d}/04/2026',f'UPI payment {i}'+(' to the grocer near the old station' if i%6==3 else ''),f'{7000+i}' if i%4 else '',*((f'{i*1000+500:,}.00','') if i%3 else ('',f'{i*100:,}.00')),f'1,{i+10},500.00'] for i in range(1,31)]+[['','Closing balance','','','','1,40,500.00']]
def bank(rows,middle=False):
    """middle: the other cells stand halfway down a narration of two lines, with a little room between rows"""
    y=780; s=''.join(show(BANK_X[c]+4,y,9,(v,'b')) for c,v in enumerate(rows[0])); ys=[y+14,y-6]; y-=18
    for r in rows[1:]:
        n=wrap(r[1],9,160); s+=''.join(show(BANK_X[1]+4,y-k*12,9,l) for k,l in enumerate(n)); at=y-(len(n)-1)*6 if middle else y
        s+=''.join(show(BANK_X[c]+4 if c<3 else BANK_X[c+1]-4-width(v,9),at,9,v) for c,v in enumerate(r) if v and c!=1); y-=len(n)*12+(5 if middle else 0)
    ys.append(y+6); return '0.5 w\n'+''.join(f'{BANK_X[0]} {q} m {BANK_X[-1]} {q} l S\n' for q in ys)+''.join(f'{x} {ys[0]} m {x} {ys[-1]} l S\n' for x in BANK_X)+s
# every row has its lines, and one row has cells of several lines, two of them amounts
INV_X=[60,90,215,270,310,360,430,490]
INV=[['No','Description','Price','Rate','Kind','Tax','Total'],['1','Desk lamp with a|long arm, brass','500.00','9%|9%','CGST|SGST','12,500.00|13,200.00','590.00'],['2','Shade','100.00','18%','IGST','18.00','118.00'],['','Total','','','','108.00','708.00']]
COMMAS=[['Kind','Value','Note'],['Size','12,50','a'],['Set','10,11,12','b'],['Lakh','1,24,000','c'],['Crore','1,00,00,000.50','d'],['West','1,240,000','e'],['Odd','1,23,45','f']]
def boxed(xs,top,rows,size=9):
    ys=[top]; s=''
    for r in rows:
        for c,v in enumerate(r): s+=''.join(show(xs[c]+4,ys[-1]-12-k*12,size,l) for k,l in enumerate(v.split('|')) if l)
        ys.append(ys[-1]-6-12*max(v.count('|')+1 for v in r))
    return s+'0.5 w\n'+''.join(f'{xs[0]} {y} m {xs[-1]} {y} l S\n' for y in ys)+''.join(f'{x} {ys[0]} m {x} {ys[-1]} l S\n' for x in xs)
# a browser writes 16 unit letters upside down under a scale of 0.75
CHROME='Printed from a browser at twelve points'
def browser(turn=False):
    lines=[(CHROME,16),('Large heading',32)]; s='q .75 0 0 -.75 0 842 cm\n' if not turn else 'q 0 .75 .75 0 0 0 cm\n'
    return s+''.join(f'BT /F1 {z} Tf 1 0 0 -1 96 {100+k*60} Tm ({t}) Tj ET\n' for k,(t,z) in enumerate(lines))+'BT /F1 16 Tf 0 -1 -1 0 40 500 Tm (Sideways) Tj ET\nQ\n'
BAND='q 0.1 0.2 0.4 rg 60 760 475 40 re f Q\n1 1 1 rg '+show(72,774,16,('White heading','b'))+'0.97 0.97 0.9 rg '+show(300,774,16,'Cream words')+'0.8 0 0 rg '+show(72,700,12,'Red words')+'1 1 0 rg '+show(300,700,12,'Yellow words')+'0.6 g '+show(72,670,12,'Grey words')+'0 g '+show(72,640,12,'Black words')
# lines as they are read, and their words as they stand on the page from left to right
HINDI_LINE='यह रिपोर्ट सोमवार को तैयार हुई'
RTL=[('تم دفع 12,500.00 ريال إلى Microsoft Office 2019 في دبي','دبي في Microsoft Office 2019 إلى ريال 12,500.00 دفع تم'),('שלום לכל הקוראים של הספר החדש','החדש הספר של הקוראים לכל שלום'),
    ('یہ رپورٹ 15 جون 2026 کو تیار ہوئی','ہوئی تیار کو 2026 جون 15 رپورٹ یہ'),(HINDI_LINE,HINDI_LINE),('Plain English stays as it is','Plain English stays as it is')]
isrtl=lambda s: any('\u0590'<=c<='\u08ff' for c in s)
def rtl(name,spaces=True):
    """spaces: real spaces between the words, or only distance"""
    b=samples.B(); every=sorted({c for l,_ in RTL for c in l}); code={c:i+33 for i,c in enumerate(every)}; hx=lambda t: ''.join(f'{code[c]:02x}' for c in t)
    u=b.st('',('/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /U def /CMapType 2 def 1 begincodespacerange <00> <ff> endcodespacerange\n'+f'{len(every)} beginbfchar\n'+''.join(f'<{code[c]:02x}> <{ord(c):04x}>\n' for c in every)+'endbfchar endcmap end end').encode())
    f=b.add(f'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /FirstChar 33 /LastChar {32+len(every)} /Widths [{" ".join("250" if c==" " else "500" for c in every)}] /ToUnicode {u} 0 R >>'); s=''
    for k,(line,seen) in enumerate(RTL):
        words=[w[::-1] if isrtl(w) else w for w in seen.split()]; x=523-sum(len(w)*6+3 for w in words)+3 if isrtl(line) else 72
        for i,w in enumerate(words): t=w+(' ' if spaces and i<len(words)-1 else ''); s+=f'BT /F 12 Tf {x} {780-k*40} Td <{hx(t)}> Tj ET\n'; x+=len(w)*6+3
    n=b.st('',s.encode()); b.save(os.path.join(S,name+'.pdf'),[b.add(f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F {f} 0 R >> >> /Contents {n} 0 R >>')])
POSTER=[['Room','Seats'],['Hall','120'],['Attic','14']]

def grid(xs,top,heights,rows):
    ys=[top]
    for h in heights: ys.append(ys[-1]-h)
    s='0.5 w\n'+''.join(f'{xs[0]} {y} m {xs[-1]} {y} l S\n' for y in ys)+''.join(f'{x} {ys[0]} m {x} {ys[-1]} l S\n' for x in xs)
    for r,row in enumerate(rows):
        for c,v in enumerate(row):
            for k,l in enumerate(WRAPPED if v==' '.join(WRAPPED) else (v,)):
                if l: s+=show(xs[c]+5,ys[r]-15-k*14,11,l)
    return s

def make():
    os.makedirs(S,exist_ok=True)
    one,two=wrap(P1,12,451),wrap(P2,12,451); assert all(len(x) in (4,5) for x in (one,two)),(len(one),len(two))
    y=780; y2=y-45-len(one)*15-20; y3=y2-len(two)*15-20
    doc('prose',[a4(show(72,y,22,(HEAD,'b'))+para(72,y-45,one,{'remarkable':'b'})+para(72,y2,two,{'patient':'i'})+show(72,y3,12,ACCENTS))])
    doc('ruled',[a4(show(72,780,12,ABOVE)+grid([72,170,300,370,523],740,[24,24,24,38,24,24],RULED)+show(72,540,12,BELOW))])
    s=''
    for r,row in enumerate(OPEN_):
        y=760-r*20; s+=show(72,y,12,row[0])+''.join(show(x-width(v,12),y,12,v) for x,v in ((320,row[1]),(450,row[2])))
    doc('open',[a4(s)])
    assert len(LL)==len(RL)==20,(len(LL),len(RL))
    doc('columns',[a4(para(60,770,LL,size=11,lead=14)+para(320,770,RL,size=11,lead=14))])
    doc('long',[a4(grid([72,150,380,523],800,[26]*26,[LONG_HEAD]+LONG[p*25:p*25+25])) for p in range(3)])
    doc('photo',[a4(show(72,770,12,FIRST)+'q 300 0 0 200 72 500 cm /Im Do Q\n'+show(72,460,12,SECOND),picture(150,100))])
    doc('scan',[a4('q 595 0 0 842 0 0 cm /Im Do Q\n',picture(298,421))])
    doc('turned',[(show(72,500,14,WIDE),842,595,None),a4(show(72,760,14,TALL))])
    doc('bank',[a4(bank(BANK))]); doc('bank2',[a4(bank(BANK,True))]); doc('invoice',[a4(boxed(INV_X,780,INV)+boxed([60,150,300,400],600,COMMAS))])
    doc('browser',[a4(browser())]); doc('browser90',[a4(browser(True))],'/Rotate 90'); doc('band',[a4(BAND)]); rtl('rtl'); rtl('rtl2',False)
    doc('poster',[(show(200,3100,96,'Poster')+grid([200,1000,2000],2800,[100]*3,POSTER)+'q 1200 0 0 800 200 1200 cm /Im Do Q\n',2384,3370,picture(150,100)),a4(show(72,760,14,TALL))])
NAMES='prose ruled open columns long photo scan turned bank bank2 invoice browser browser90 band rtl rtl2 poster'.split()

# ---- reading what was saved
W='{http://schemas.openxmlformats.org/wordprocessingml/2006/main}'; X='{http://schemas.openxmlformats.org/spreadsheetml/2006/main}'
PN='{http://schemas.openxmlformats.org/presentationml/2006/main}'; R='{http://schemas.openxmlformats.org/officeDocument/2006/relationships}'
def read(p):
    with open(p,'rb') as f: return f.read()
def xml(z,n): return ET.fromstring(z.read(n))
def rels(z,part):
    """id -> (part name, external) for one part ('' is the package itself)"""
    d,n=posixpath.split(part); r=posixpath.join(d,'_rels',n+'.rels')
    if r not in z.namelist(): return {}
    return {e.get('Id'):(e.get('Target'),True) if e.get('TargetMode')=='External' else
        (posixpath.normpath(e.get('Target').lstrip('/') if e.get('Target').startswith('/') else posixpath.join(d,e.get('Target'))),False) for e in xml(z,r)}
def faults(p):
    with zipfile.ZipFile(p) as z:
        names=set(z.namelist()); bad=[]
        if z.testzip(): bad.append('crc')
        for n in names:
            if n.endswith(('.xml','.rels')):
                try: xml(z,n)
                except ET.ParseError as e: bad.append(f'{n}: {e}')
        if bad: return bad
        types=xml(z,'[Content_Types].xml'); ext={e.get('Extension','').lower() for e in types if e.tag.endswith('Default')}
        over={e.get('PartName').lstrip('/') for e in types if e.tag.endswith('Override')}
        bad+=['missing part '+n for n in over-names]
        bad+=['no content type '+n for n in names if not n.endswith('/') and n!='[Content_Types].xml' and n not in over and n.rsplit('.',1)[-1].lower() not in ext]
        for n in names:
            if n.endswith('.rels'):
                d,f=posixpath.split(n); part=posixpath.join(posixpath.dirname(d),f[:-5])
                bad+=[f'{n} -> {t}' for t,outside in rels(z,part).values() if not outside and t not in names]
    return bad

def sheets(p):
    """every sheet in workbook order as rows of (value, is a number); empty cells are ('', False)"""
    with zipfile.ZipFile(p) as z:
        shared=[''.join(t.text or '' for t in si.iter(X+'t')) for si in xml(z,'xl/sharedStrings.xml')] if 'xl/sharedStrings.xml' in z.namelist() else []
        r=rels(z,'xl/workbook.xml'); out=[]
        for sh in xml(z,'xl/workbook.xml').iter(X+'sheet'):
            rows={}
            for i,row in enumerate(xml(z,r[sh.get(R+'id')][0]).iter(X+'row')):
                cells={}
                for j,c in enumerate(row.findall(X+'c')):
                    col=j
                    if c.get('r'):
                        col=0
                        for ch in re.match('[A-Z]+',c.get('r'))[0]: col=col*26+ord(ch)-64
                        col-=1
                    t=c.get('t','n'); v=c.findtext(X+'v')
                    if t=='s': val=(shared[int(v)],False)
                    elif t=='inlineStr': val=(''.join(x.text or '' for x in c.iter(X+'t')),False)
                    elif v is None: val=('',False)
                    else: val=(float(v),True) if t=='n' else (v,False)
                    if val[0]!='': cells[col]=val
                if cells: rows[int(row.get('r',i+1))]=cells
            n=max((max(c) for c in rows.values()),default=-1)+1
            out.append([[rows[k].get(c,('',False)) for c in range(n)] for k in sorted(rows)])
    return out
flat=lambda s: ' '.join(str(s).split())
def expect(rows,want):
    """plain numbers must be numbers, everything else (codes included) the same text"""
    def cell(v):
        if re.fullmatch(r'-?(\d{1,3}(,\d{3})+|\d{1,2}(,\d\d)+,\d{3}|[1-9]\d{0,14}|0)(\.\d+)?',v): return (float(v.replace(',','')),True)
        return (v,False)
    got=[[(v,n) if n else (flat(v),n) for v,n in r] for r in rows]; exp=[[cell(v) for v in r] for r in want]
    return got==exp, next((x for x in zip(got,exp) if x[0]!=x[1]),(len(got),len(exp)))

class Word:
    def __init__(s,p):
        with zipfile.ZipFile(p) as z:
            s.names=z.namelist(); s.root=xml(z,'word/document.xml'); st=xml(z,'word/styles.xml') if 'word/styles.xml' in s.names else ET.Element('x')
        s.body=s.root.find(W+'body'); s.styles={e.get(W+'styleId'):e for e in st.findall(W+'style')}; s.base=st.find(f'{W}docDefaults/{W}rPrDefault/{W}rPr')
        s.default=next((k for k,e in s.styles.items() if e.get(W+'type')=='paragraph' and e.get(W+'default') in ('1','true')),None)
        s.paras=list(s.body.iter(W+'p')); s.tables=list(s.body.iter(W+'tbl'))
    def text(s,e):
        return ''.join((x.text or '') if x.tag==W+'t' else '\t' if x.tag==W+'tab' and x.get(W+'pos') is None else '¶' if x.tag==W+'br' and x.get(W+'type') is None else '' for x in e.iter())
    def all(s): return flat(' '.join(s.text(p) for p in s.paras))
    def prop(s,p,r,name):
        """the w:<name> element in force for a run: its own, its style's, its paragraph style's, the default"""
        def chain(i):
            seen=set()
            while i in s.styles and i not in seen:
                seen.add(i); yield s.styles[i].find(W+'rPr'); b=s.styles[i].find(W+'basedOn'); i=None if b is None else b.get(W+'val')
        own=r.find(W+'rPr'); rs=None if own is None else own.find(W+'rStyle'); ps=p.find(f'{W}pPr/{W}pStyle')
        for pr in [own,*chain(None if rs is None else rs.get(W+'val')),*chain(s.default if ps is None else ps.get(W+'val')),s.base]:
            if pr is not None and pr.find(W+name) is not None: return pr.find(W+name)
    def run(s,word):
        return next(((p,r) for p in s.paras for r in p.iter(W+'r') if word in s.text(r)),None)
    def on(s,word,name):
        f=s.run(word); e=f and s.prop(*f,name); return e is not None and e.get(W+'val') not in ('0','false','off','none')
    def size(s,word):
        f=s.run(word)
        if not f: return 0
        e=s.prop(*f,'sz'); return 20 if e is None else int(e.get(W+'val'))
    def rows(s,t): return [[flat(' '.join(s.text(p) for p in c.iter(W+'p')).replace('¶',' ')) for c in r.findall(W+'tc')] for r in t.findall(W+'tr')]
    def breaks(s):
        n=sum(x.get(W+'type')=='page' for x in s.root.iter(W+'br'))+sum(x.get(W+'val') not in ('0','false') for x in s.root.iter(W+'pageBreakBefore'))
        for sec in s.body.findall(f'{W}p/{W}pPr/{W}sectPr'):
            t=sec.find(W+'type'); n+=t is None or t.get(W+'val')!='continuous'
        return n
    def sizes(s):
        return [(int(e.get(W+'w')),int(e.get(W+'h'))) for e in s.root.iter(W+'pgSz')]
    def media(s): return [n for n in s.names if n.startswith('word/media/')]
    def pictures(s): return sum(x.tag.endswith(('}blip','}imagedata')) for x in s.root.iter())
near=lambda got,want,tol=40: len(got)==len(want) and all(abs(a-b)<=tol for g,w in zip(got,want) for a,b in zip(g,w))

def slides(p):
    with zipfile.ZipFile(p) as z:
        pres=xml(z,'ppt/presentation.xml'); r=rels(z,'ppt/presentation.xml'); size=pres.find(PN+'sldSz'); out=[]
        for i in pres.iter(PN+'sldId'):
            n=r[i.get(R+'id')][0]; s=xml(z,n); sr=rels(z,n); pics=[x for x in s.iter() if x.tag==PN+'pic']
            media=[sr[b.get(R+'embed')][0] for x in pics for b in x.iter() if b.tag.endswith('}blip')]
            out.append((len(pics),[m for m in media if m.startswith('ppt/media/') and len(z.read(m))>100]))
        return (int(size.get('cx')),int(size.get('cy'))),out

# ---- the run
ok=bad=0
def T(n,c,x=''):
    global ok,bad
    if c: ok+=1; print('ok  ',n)
    else: bad+=1; print('FAIL',n,ascii(x)[:500])
def part(n,f):
    print('--',n)
    try: f()
    except Exception as e: T(n+' could be checked',False,repr(e))
def call(p,d,raw=False):
    b=d.encode() if isinstance(d,str) else json.dumps(d).encode()
    try: r=urllib.request.urlopen(urllib.request.Request(B+p,data=b),timeout=60)
    except urllib.error.HTTPError as e: r=e
    x=r.read(); return x if raw else json.loads(x)
src=lambda n: os.path.join(S,n+'.pdf')
ids={}
def opened(n):
    if n not in ids: ids[n]=call('/api/open',{'path':LOCKED if n=='locked' else src(n),'password':'trip123' if n=='locked' else None})['id']
    return ids[n]
EXT={'text':'.txt','excel':'.xlsx','word':'.docx','ppt':'.pptx'}
def save(n,op):
    """run one conversion, check the answer and the package, return the path"""
    i=opened(n); q=os.path.join(V,n+EXT[op]); call('/test/next',q,True); r=call('/api/run',{'op':op,'id':i})
    good='path' in r and os.path.isfile(r['path']) and r['path'].lower().endswith(EXT[op]) and r.get('files')==1 and r.get('bytes')==os.path.getsize(r['path'])
    T(f'{n} saves as {op}',good,r)
    if not good: raise RuntimeError('nothing saved')
    if op!='text': f=faults(r['path']); T(f'{n}{EXT[op]} is a sound package',not f,f)
    return r['path']
def refused(n,op,code):
    i=opened(n); q=os.path.join(V,'none-'+n+EXT[op]); call('/test/next',q,True); r=call('/api/run',{'op':op,'id':i})
    T(f'{n} as {op}: {code}',r.get('code')==code and r.get('error') and not os.path.exists(q),r)
def txt(n):
    d=read(save(n,'text')); T(n+' text is UTF-8 with BOM',d[:3]==b'\xef\xbb\xbf',d[:8]); return d.decode('utf-8-sig').replace('\r\n','\n')
def ordered(t,*bits):
    at=[t.find(b) for b in bits]; return -1 not in at and at==sorted(at)

def prose():
    t=flat(txt('prose')); T('prose text in reading order',ordered(t,HEAD,P1,P2,ACCENTS),t)
    w=Word(save('prose','word')); ps=[w.text(p).strip() for p in w.paras]; ps=[' '.join(p.split(' ')) for p in ps if p]
    T('wrapped lines are one paragraph',all(x in [re.sub(' +',' ',p) for p in ps] for x in (P1,P2)),ps)
    T('word in reading order',ordered(w.all(),HEAD,P1,P2,ACCENTS),w.all())
    T('bold is kept',w.on('remarkable','b') and not w.on('harbour','b'))
    T('italic is kept',w.on('patient','i') and not w.on('harbour','i'))
    T('heading is larger',w.size('northern')>w.size('harbour')>0,(w.size('northern'),w.size('harbour')))
    T('prose is no table and one page',not w.tables and w.breaks()==0,(len(w.tables),w.breaks()))
    T('A4 kept',near(w.sizes(),[(11906,16838)]),w.sizes())
    refused('prose','excel','notables')

def ruled():
    s=sheets(save('ruled','excel')); T('one sheet',len(s)==1,len(s)); g=s[0]
    T('6 rows of 4',len(g)==6 and all(len(r)==4 for r in g),g)
    T('numbers, codes, empty and wrapped cells',*expect(g,RULED))
    for n,v in (('leading zeros stay text','007'),('16 digits stay text','1234567890123456')): T(n,any((v,False) in r for r in g),g)
    every=flat(' '.join(str(v) for sh in s for r in sh for v,_ in r)); T('sentences are not in the spreadsheet','figures below' not in every and 'signed sheet' not in every,every)
    w=Word(save('ruled','word')); got=[w.rows(t) for t in w.tables]; T('a real Word table',got==[RULED],got)
    out=flat(' '.join(w.text(p) for p in w.body.findall(W+'p'))); T('sentences stay outside the table',ordered(out,ABOVE,BELOW),out)
    kids=[k.tag for k in w.body if k.tag==W+'tbl' or w.text(k).strip()]; T('table sits between the sentences',kids==[W+'p',W+'tbl',W+'p'],kids)
    t=flat(txt('ruled')); T('table text in reading order',ordered(t,ABOVE,'Widget','007','Gadget','1234567890123456','Washer',BELOW),t)

def borderless():
    s=sheets(save('open','excel')); T('table without lines: one sheet',len(s)==1,len(s)); T('8 rows of 3 with numbers',*expect(s[0],OPEN_))
    w=Word(save('open','word')); got=[w.rows(t) for t in w.tables]; T('table without lines in Word',got==[OPEN_],got)

def columns():
    left,right=' '.join(LL),' '.join(RL)
    t=flat(txt('columns')); T('left column is read before the right',ordered(t,left,right),t)
    refused('columns','excel','notables')
    w=Word(save('columns','word')); a=w.all().replace('¶',' '); T('two columns are not a table',not w.tables,len(w.tables)); T('Word reads left then right',ordered(flat(a),left,right),a)

def long():
    s=sheets(save('long','excel')); T('a table over 3 pages is one sheet',len(s)==1,len(s))
    T('76 rows, header once',*expect(s[0],[LONG_HEAD]+LONG))
    t=txt('long'); T('every row is in the text, in order',ordered(flat(t),*[' '.join(r[1:]) for r in LONG]),t[:300])
    for a,b in ((LONG[24],LONG_HEAD),(LONG[49],LONG_HEAD)):
        pat=re.escape(a[1])+r'\s+'+a[2]+r'[ \t]*\n[ \t]*\n\s*'+b[0]+r'\b'; T(f'empty line after row {a[0]} at the page end',re.search(pat,t),t[t.find(a[1]):][:80])
    w=Word(save('long','word')); rows=[r for x in w.tables for r in w.rows(x) if r!=LONG_HEAD]; T('Word tables hold all 75 rows',rows==LONG,(len(rows),rows[:2]))
    T('each PDF page starts a new page',w.breaks()==2,w.breaks())

def photo():
    w=Word(save('photo','word')); T('picture is in word/media',len(w.media())==1 and w.pictures()==1,w.media())
    order=[]
    for x in w.body.iter():
        if x.tag==W+'t' and x.text: order.append(x.text)
        elif x.tag.endswith(('}blip','}imagedata')): order.append('[picture]')
    T('picture between the paragraphs',ordered(flat(''.join(order)),'This report','[picture]','underneath'),order)
    t=flat(txt('photo')); T('text around the picture',ordered(t,FIRST,SECOND),t)

def scan():
    refused('scan','excel','notables'); refused('scan','text','notext')
    w=Word(save('scan','word')); T('a page with no text keeps its picture',len(w.media())>=1 and w.pictures()>=1,w.media())

def turned():
    w=Word(save('turned','word')); T('both page sizes kept',near(w.sizes(),[(16840,11900),(11900,16840)]),w.sizes())
    T('second page starts a new page',w.breaks()==1,w.breaks()); T('pages in order',ordered(w.all(),WIDE,TALL),w.all())
    t=txt('turned'); T('pages separated by an empty line',re.search(re.escape(WIDE)+r'[ \t]*\n[ \t]*\n\s*'+re.escape(TALL),t),t)

def bankish():
    for n in ('bank','bank2'):
        s=sheets(save(n,'excel')); T(n+': one sheet, one row a transaction',len(s)==1 and len(s[0])==len(BANK),[len(x) for x in s]); T(n+': every cell',*expect(s[0],BANK))
        w=Word(save(n,'word')); got=[w.rows(t) for t in w.tables]; T(n+' in Word',got==[BANK],got)
        t=txt(n); T(n+' in text',[l.split('\t') for l in t.strip().split('\n')]==BANK,t)
def invoice():
    want=[[v.replace('|',' ') for v in r] for r in INV]
    s=sheets(save('invoice','excel')); T('cells of several lines stay one row',*expect(s[0],want)); T('numbers with commas',*expect(s[1],COMMAS))
    w=Word(save('invoice','word')); got=[w.rows(t) for t in w.tables]; T('both tables in Word',got==[want,COMMAS],got)

def scaled():
    for n in ('browser','browser90'):
        w=Word(save(n,'word')); T(n+': letter sizes',(w.size('Printed'),w.size('Large'),w.size('Sideways'))==(24,48,24),(w.size('Printed'),w.size('Large'),w.size('Sideways'))); T(n+': words',CHROME in w.all() and 'Large heading' in w.all(),w.all())
def band():
    w=Word(save('band','word')); c={k:getattr(w.prop(*w.run(k),'color'),'attrib',{}).get(W+'val') for k in ('White','Cream','Red','Yellow','Grey','Black')}; T('light letters lose their colour, others keep it',c=={'White':None,'Cream':None,'Red':'CC0000','Yellow':'FFFF00','Grey':'999999','Black':None},c)

def right_to_left():
    for n in ('rtl','rtl2'):
        t=txt(n); got=[l for l in t.split('\n') if l.strip()]; T(n+': words in the order they are read',got==[l for l,_ in RTL],got)
        w=Word(save(n,'word')); ps=[p for p in w.paras if w.text(p).strip()]; T(n+' in Word',[w.text(p) for p in ps]==[l for l,_ in RTL],[w.text(p) for p in ps])
        T(n+': w:bidi only on right-to-left paragraphs',[p.find(f'{W}pPr/{W}bidi') is not None for p in ps]==[isrtl(l) for l,_ in RTL])
        runs=[(w.text(r).strip(),r.find(f'{W}rPr/{W}rtl') is not None) for r in w.root.iter(W+'r')]; T(n+': w:rtl on the right runs',('Microsoft Office 2019',False) in runs and all(v==isrtl(x) for x,v in runs),runs)
        T(n+': starts at the right margin',all(p.find(f'{W}pPr/{W}jc') is None and abs(int(p.find(f'{W}pPr/{W}ind').get(W+'left'))+int(w.root.find(f'.//{W}pgMar').get(W+'right'))-1440)<40 for p in ps if p.find(f'{W}pPr/{W}bidi') is not None))

def poster():
    w=Word(save('poster','word')); k=31680/3370/20; T('a page over 22 inches is scaled to fit',near(w.sizes(),[(2384*20*k,31680),(11900,16840)],2),w.sizes())
    T('its letters too',abs(w.size('Poster')-96*2*k)<=1 and w.size('tall')==28,(w.size('Poster'),w.size('tall')))
    g=[int(e.get(W+'w')) for e in w.root.iter(W+'gridCol')]; T('its table too',near([g],[(800*20*k,1000*20*k)],2) and w.rows(w.tables[0])==POSTER,g)
    e=[(int(x.get('cx')),int(x.get('cy'))) for x in w.root.iter() if x.tag.endswith('}extent')]; T('its picture too',near(e,[(1200*12700*k,800*12700*k)],12700),e)
    m=[int(x.get(W+'left')) for x in w.root.iter(W+'pgMar')]; T('its margins too',near([m],[(72*20*k,72*20)],2),m)

def ppt():
    for n,pages,w,h in (('turned',2,842,595),('long',3,595,842),('scan',1,595,842),('photo',1,595,842)):
        size,s=slides(save(n,'ppt'))
        T(n+': one slide a page',len(s)==pages,len(s)); T(n+': one picture a slide',all(c==1 and len(m)==1 for c,m in s),s)
        T(n+': slide size of the first page',near([size],[(w*12700,h*12700)],12700),size)

def locked():
    for op in ('text','word'):
        p=save('locked',op); t=flat(read(p).decode('utf-8-sig')) if op=='text' else Word(p).all()
        T('locked PDF converts to '+op,ordered(t,'A slow train to the coast','Packing list','Page marker 8'),t[:200])

def originals():
    i=opened('ruled'); was=read(src('ruled'))
    for op in EXT:
        call('/test/next',src('ruled'),True); r=call('/api/run',{'op':op,'id':i}); T(op+' refuses to overwrite the PDF',r.get('code')=='original' and read(src('ruled'))==was,r)

def main():
    global call
    if samples.missing(): samples.make_all()
    for d in (V,D): shutil.rmtree(d,ignore_errors=True); os.makedirs(d)
    make(); os.makedirs(TMP,exist_ok=True); os.environ['TEMP']=os.environ['TMP']=TMP
    hashes=lambda: {p:hashlib.md5(read(p)).hexdigest() for p in [src(n) for n in NAMES]+[LOCKED]}
    before=hashes(); O=os.path.join(HERE,'out')
    s=subprocess.Popen([os.path.join(O,'Server.exe'),os.path.join(os.path.dirname(HERE),'ui'),D,'8125'],cwd=O,stdout=subprocess.PIPE); s.stdout.readline()
    try:
        for n,f in (('prose',prose),('ruled table',ruled),('table without lines',borderless),('two columns',columns),('long table',long),('picture',photo),
                    ('no text',scan),('landscape and portrait',turned),('bank statement',bankish),('invoice',invoice),('browser',scaled),('dark band',band),('right to left',right_to_left),('big page',poster),('PowerPoint',ppt),('locked',locked),('originals',originals)): part(n,f)
        T('samples untouched',hashes()==before)
        left=[f for _,_,fs in os.walk(D) for f in fs if f.startswith('stook-') and f.endswith('.tmp')]; T('no leftovers',not left,left)
    finally: s.kill()
    print(ok,'passed',bad,'failed')
    sys.exit(1 if bad else 0)

if __name__=='__main__': main()
