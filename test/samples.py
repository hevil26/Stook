# Makes every sample under test/t: plain-Python PDFs, photos (mkpics.ps1), and a locked PDF written with the project's own qpdf.
import sys, os, ctypes, struct, zlib, random, math, subprocess

HERE = os.path.dirname(os.path.abspath(__file__))
PARTS = os.path.join(os.path.dirname(HERE), 'parts')
WORK = os.path.join(HERE, 't')
PDF, PDF3, PICS = (os.path.join(WORK, n) for n in ('pdf', 'pdf3', 'pics'))
HINDI = 'टिकट और café résumé.pdf'
NEEDED = ([os.path.join(PDF, n) for n in ('Sample trip.pdf', 'Long book.pdf', 'Wide map.pdf', HINDI, 'Damaged.pdf', 'Not a pdf.pdf', 'Empty.pdf', 'Locked.pdf')]
    + [os.path.join(PDF3, n) for n in ('Pictures inside.pdf', 'Form and note.pdf', 'Bad index.pdf', 'Cut short.pdf', 'Nonsense.pdf')]
    + [os.path.join(PICS, n) for n in ['Photo.jpg', 'Screen.png', 'Clear.png', 'Two pages.tif', 'Broken.jpg'] + [f'Turn {o}.jpg' for o in range(1, 9)]])
F = '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>'

def missing(): return [p for p in NEEDED if not os.path.exists(p)]

def esc(s): return s.replace('\\','\\\\').replace('(','\\(').replace(')','\\)')

class B:
    def __init__(s): s.o=[None,None]
    def add(s,b): s.o.append(b if isinstance(b,bytes) else b.encode('latin-1')); return len(s.o)
    def st(s,d,b): return s.add(b'<< '+d.encode()+b' /Length %d >>\nstream\n'%len(b)+b+b'\nendstream')
    def save(s,path,pages,extra=''):
        s.o[0]=f'<< /Type /Catalog /Pages 2 0 R {extra} >>'.encode(); s.o[1]=('<< /Type /Pages /Count %d /Kids [%s] >>'%(len(pages),' '.join(f'{p} 0 R' for p in pages))).encode()
        d=b'%PDF-1.7\n%\xe2\xe3\xcf\xd3\n'; off=[]
        for i,x in enumerate(s.o,1): off.append(len(d)); d+=b'%d 0 obj\n'%i+x+b'\nendobj\n'
        x=len(d); d+=b'xref\n0 %d\n0000000000 65535 f \n'%(len(s.o)+1)+b''.join(b'%010d 00000 n \n'%i for i in off)+b'trailer << /Size %d /Root 1 0 R >>\nstartxref\n%d\n%%%%EOF\n'%(len(s.o)+1,x)
        with open(path,'wb') as f: f.write(d)

# ---- plain books of text, and the broken and locked files made from them
T=['A slow train to the coast','Packing list','The first tunnel','Tea and oranges','The sea','A bench and a lamp','What it cost','Going home']
def book(name,pages,size=(595,842)):
    b=B(); b.add('<< /Type /Font /Subtype /Type1 /BaseFont /Times-Roman >>'); kids=[]
    for i in range(pages):
        t=T[i%8]+(f' ({i+1})' if pages>8 else '')
        y=size[1]-90; s=f'BT /F1 26 Tf 70 {y} Td ({esc(t)}) Tj ET\n'
        for k in range(12): s+=f'BT /F1 13 Tf 70 {y-40-k*22} Td (Line {k+1}: the train smelled of oranges and warm dust.) Tj ET\n'
        s+=f'BT /F1 10 Tf {size[0]/2-35} 40 Td (Page marker {i+1}) Tj ET'
        c=b.st('',s.encode('latin-1'))
        kids.append(b.add(f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {size[0]} {size[1]}] /Resources << /Font << /F1 3 0 R >> >> /Contents {c} 0 R >>'))
    b.save(os.path.join(PDF,name),kids)

def lock():
    dll=os.path.join(PARTS,'qpdf30.dll'); os.add_dll_directory(PARTS); q=ctypes.CDLL(dll); P=ctypes.c_void_p; C=ctypes.c_char_p; I=ctypes.c_int
    q.qpdf_init.restype=P; q.qpdf_read.argtypes=[P,C,C]; q.qpdf_init_write.argtypes=[P,C]; q.qpdf_write.argtypes=[P]
    q.qpdf_set_r6_encryption_parameters2.argtypes=[P,C,C]+[I]*8
    h=q.qpdf_init(); r=[q.qpdf_read(h,os.path.join(PDF,'Sample trip.pdf').encode(),None), q.qpdf_init_write(h,os.path.join(PDF,'Locked.pdf').encode())]
    q.qpdf_set_r6_encryption_parameters2(h,b'trip123',b'own',1,1,1,1,1,1,0,1); r.append(q.qpdf_write(h)); print('qpdf codes',r)

def books():
    book('Sample trip.pdf',8); book('Long book.pdf',420); book('Wide map.pdf',1,(842,595)); book(HINDI,2)
    with open(os.path.join(PDF,'Sample trip.pdf'),'rb') as f: b=f.read()
    with open(os.path.join(PDF,'Damaged.pdf'),'wb') as f: f.write(b[:len(b)*9//10])
    with open(os.path.join(PDF,'Not a pdf.pdf'),'w') as f: f.write('hello')
    open(os.path.join(PDF,'Empty.pdf'),'w').close()
    lock()

# ---- photos
def photos():
    subprocess.run(['powershell','-NoProfile','-ExecutionPolicy','Bypass','-File',os.path.join(HERE,'mkpics.ps1'),PICS],check=True)
    with open(os.path.join(PICS,'Photo.jpg'),'rb') as f: j=f.read()
    # the same photo with the phone's "this way up" note, all eight ways
    for o in range(1,9):
        tiff=b'MM\0*\0\0\0\x08\0\x01\x01\x12\0\x03\0\0\0\x01'+struct.pack('>H',o)+b'\0\0\0\0\0\0'; app=b'Exif\0\0'+tiff
        with open(os.path.join(PICS,f'Turn {o}.jpg'),'wb') as f: f.write(j[:2]+b'\xff\xe1'+struct.pack('>H',len(app)+2)+app+j[2:])
    with open(os.path.join(PICS,'Broken.jpg'),'wb') as f: f.write(b'hello')

def page(b,res,c,more=''): s=b.st('',c.encode()); return b.add(f'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F 3 0 R >> {res} >> /Contents {s} 0 R {more} >>')

# every kind of picture Compress must handle or leave alone
def pictures_inside():
    random.seed(3)
    with open(os.path.join(PICS,'Photo.jpg'),'rb') as f: j=f.read()
    b=B(); b.add(F); W,H=1600,1200
    raw=bytearray()
    for y in range(H):
        for x in range(W): n=random.randrange(20); raw+=bytes((min(255,int(120+60*math.sin(x/80))+n),min(255,int(100+60*math.cos(y/60))+n),90+n))
    gray=bytes(raw[1::3]); mask=bytes(255 if (x-W/2)**2/(W/2)**2+(y-H/2)**2/(H/2)**2<1 else 0 for y in range(H) for x in range(W)); idx=bytes((x//7+random.randrange(9)+y//9)%256 for y in range(H) for x in range(W))
    pal=bytes(v for i in range(256) for v in (i,255-i,(i*3)%256)).hex()
    I=f'/Type /XObject /Subtype /Image /Width {W} /Height {H} /BitsPerComponent 8 '
    jp=b.st('/Type /XObject /Subtype /Image /Width 3000 /Height 2000 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Filter /DCTDecode',j)
    sm=b.st(I+'/ColorSpace /DeviceGray /Filter /FlateDecode',zlib.compress(mask)); rg=b.st(I+f'/ColorSpace /DeviceRGB /SMask {sm} 0 R /Filter /FlateDecode',zlib.compress(bytes(raw)))
    gr=b.st(I+'/ColorSpace /DeviceGray /Filter /FlateDecode',zlib.compress(gray)); ix=b.st(I+f'/ColorSpace [/Indexed /DeviceRGB 255 <{pal}>] /Filter /FlateDecode',zlib.compress(idx))
    st=b.st('/Type /XObject /Subtype /Image /Width 800 /Height 800 /BitsPerComponent 1 /ImageMask true /Filter /FlateDecode',zlib.compress(bytes(0xF0 if (y//8)%2 else 0x0F for y in range(800) for x in range(100))))
    ck=b.st(I+'/ColorSpace /DeviceRGB /Mask [0 5 0 5 0 5] /Filter /FlateDecode',zlib.compress(bytes(raw)))
    fm=b.st(f'/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /XObject << /In {gr} 0 R >> >>',b'q 1 0 0 1 0 0 cm /In Do Q')
    t='BT /F 18 Tf 60 790 Td (Words stay sharp) Tj ET '
    p=[page(b,f'/XObject << /A {jp} 0 R /B {rg} 0 R >>',t+'q 400 0 0 267 60 480 cm /A Do Q 0.8 0.9 1 rg 60 100 400 320 re f q 400 0 0 300 60 110 cm /B Do Q'),
       page(b,f'/XObject << /A {gr} 0 R /B {ix} 0 R >>',t+'q 400 0 0 300 60 460 cm /A Do Q q 400 0 0 300 60 110 cm /B Do Q'),
       page(b,f'/XObject << /A {st} 0 R /B {ck} 0 R /C {fm} 0 R >>',t+'q 0.7 0 0 rg 200 0 0 200 60 560 cm /A Do Q q 300 0 0 225 60 300 cm /B Do Q q 260 0 0 195 60 80 cm /C Do Q')]
    b.save(os.path.join(PDF3,'Pictures inside.pdf'),p)

# a form: one box filled but not drawn, one ticked box, one note, one link
def form():
    b=B(); b.add(F); ap=b.st('/Type /XObject /Subtype /Form /BBox [0 0 20 20]',b'0 0 0 RG 1 1 18 18 re S 3 3 m 17 17 l S 3 17 m 17 3 l S'); ns=b.st('/Type /XObject /Subtype /Form /BBox [0 0 120 40]',b'1 0.9 0.2 rg 0 0 120 40 re f')
    f1=b.add('<< /Type /Annot /Subtype /Widget /FT /Tx /T (who) /V (Asha Sample) /DA (/F 14 Tf 0 g) /Rect [160 700 400 726] /F 4 >>'); f2=b.add(f'<< /Type /Annot /Subtype /Widget /FT /Btn /T (ok) /V /Yes /AS /Yes /AP << /N << /Yes {ap} 0 R >> >> /Rect [160 650 180 670] /F 4 >>')
    nt=b.add(f'<< /Type /Annot /Subtype /FreeText /Contents (note) /DA (/F 12 Tf 0 g) /AP << /N {ns} 0 R >> /Rect [300 500 420 540] /F 4 >>'); lk=b.add('<< /Type /Annot /Subtype /Link /Rect [60 400 200 420] /A << /S /URI /URI (https://example.com/) >> >>')
    b.save(os.path.join(PDF3,'Form and note.pdf'),[page(b,'','BT /F 14 Tf 60 706 Td (Name) Tj ET BT /F 14 Tf 60 405 Td (A link) Tj ET',f'/Annots [{f1} 0 R {f2} 0 R {nt} 0 R {lk} 0 R]')],f'/AcroForm << /Fields [{f1} 0 R {f2} 0 R] /NeedAppearances true /DR << /Font << /F 3 0 R >> >> >>')

def broken():
    with open(os.path.join(PDF,'Sample trip.pdf'),'rb') as f: s=f.read()
    i=s.index(b'xref\n')
    for n,d in (('Bad index.pdf',s[:i]+s[i:].replace(b'0000',b'9999')),('Cut short.pdf',s[:len(s)*6//10]),('Nonsense.pdf',os.urandom(5000))):
        with open(os.path.join(PDF3,n),'wb') as f: f.write(d)

def make_all():
    tmp=os.path.join(WORK,'tmp')
    for d in (PDF,PDF3,PICS,tmp): os.makedirs(d,exist_ok=True)
    os.environ['TEMP']=os.environ['TMP']=tmp  # PowerShell's Add-Type compiles here, not in the profile's temp folder
    books(); photos(); pictures_inside(); form(); broken()
    assert not missing(), missing()
    for d in (PDF,PDF3,PICS):
        for f in sorted(os.listdir(d)): print(os.path.getsize(os.path.join(d,f)), os.path.basename(d), ascii(f))

if __name__ == '__main__': make_all()
