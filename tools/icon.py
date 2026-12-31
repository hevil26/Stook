import sys; from playwright.sync_api import sync_playwright; from PIL import Image; import io
def sheaf(n,w,ears=True):
    o=''; R=range(-n,n+1); k=6/n
    for i in R:
        a=i*k; o+=f'<path d="M{a*9.5} 0Q{a*2.6} -52 {a*1.9} -76Q{a*3} -112 {a*9} -{146-abs(a)*4}" fill="none" stroke="{"#F2A51E" if i%2==0 else "#C9740B"}" stroke-width="{w}"/>'
    for i in R:
        a=i*k; o+=f'<ellipse transform="translate({a*9.4} {-(156-abs(a)*4.4)}) rotate({a*7})" rx="{5.6*k*.95:.1f}" ry="{19 if n>3 else 22}" fill="{"#FFD067" if i%2==0 else "#F2A51E"}"/>'
    return o+'<path d="M-19 -86q19 8 38 0v18q-19 8-38 0z" fill="#3F0D1B"/>'
def svg(px):
    n,w=(6,6.5) if px>=64 else (4,9.5) if px>=32 else (3,13)
    return f'<svg xmlns="http://www.w3.org/2000/svg" width="{px}" height="{px}" viewBox="-100 -190 200 200" style="display:block"><circle cx="0" cy="-90" r="96" fill="#DE3A17"/><g transform="translate(0 {-6 if px>=32 else -2}) scale(1.02)">{sheaf(n,w)}</g></svg>'
ims=[]
with sync_playwright() as p:
    b=p.chromium.launch(); 
    for px in (256,128,64,48,40,32,24,20,16):
        g=b.new_page(viewport={'width':px,'height':px}); g.set_content(f'<body style="margin:0;background:transparent">{svg(px)}'); ims.append(Image.open(io.BytesIO(g.screenshot(omit_background=True))).convert('RGBA'))
ims[0].save(sys.argv[1],format='ICO',sizes=[i.size for i in ims],append_images=ims[1:])
s=Image.new('RGBA',(520,280),'#2b2b2b'); x=8
for i in ims:
    s.alpha_composite(i,(x if i.width>=128 else x, 8 if i.width>=64 else 160)) if x+i.width<520 else s.alpha_composite(i,(280+(256-i.width)//4+ims.index(i)*22-60,200)); x+=i.width+6 if x+i.width<520 else 0
s.save('icon-check.png')
