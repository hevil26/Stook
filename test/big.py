# How long the heavy tools take on a 420-page book. Needs the samples and test/out/Server.exe.
import json, os, subprocess, sys, time, urllib.request, shutil
sys.dont_write_bytecode = True
import samples
if samples.missing(): samples.make_all()
W = os.path.join(samples.WORK, 'big'); shutil.rmtree(W, ignore_errors=True); os.makedirs(W + '/data')
O = os.path.join(samples.HERE, 'out'); U = 'http://127.0.0.1:8135'
s = subprocess.Popen([os.path.join(O, 'Server.exe'), os.path.join(os.path.dirname(samples.HERE), 'ui'), os.path.join(W, 'data'), '8135'], cwd=O, stdout=subprocess.PIPE); s.stdout.readline()
def call(p, d):
    b = d.encode() if isinstance(d, str) else json.dumps(d).encode()
    try: r = urllib.request.urlopen(urllib.request.Request(U + p, data=b), timeout=100)
    except urllib.error.HTTPError as e: r = e
    x = r.read(); return json.loads(x) if x else None
def timed(name, f):
    t = time.time(); r = f(); print(f'{name:28}{time.time() - t:6.1f} s  {(r or {}).get("error") or ""}'); return r
def run(op, name, **k): call('/test/next', os.path.join(W, name)); return timed(op, lambda: call('/api/run', {'id': i, 'op': op, **k}))
try:
    d = timed('open', lambda: call('/api/open', {'path': os.path.join(samples.PDF, 'Long book.pdf')})); i = d['id']; P = d['pages']
    run('text', 'a.txt'); run('word', 'a.docx'); run('excel', 'a.xlsx')
    run('add', 'a.pdf', items=[{'page': p, 'kind': 'text', 'text': 'Seen ' + str(p), 'x': 50, 'y': 20, 'size': 10} for p in range(1, P + 1)])
    m = timed('page numbers', lambda: call('/api/stamp', {'id': i, 'kind': 'numbers', 'style': 'of', 'place': 'bc'})); m = timed('watermark', lambda: call('/api/stamp', {'id': i, 'kind': 'mark', 'text': 'DRAFT', 'strength': 25}))
    run('crop', 'b.pdf', box={'x': .1, 'y': .1, 'w': .8, 'h': .8}, pages=list(range(1, P + 1))); run('info', 'c.pdf', title='T', author='', subject='', keywords='')
    run('black', 'd.pdf', boxes=[{'page': p, 'x': .1, 'y': .1, 'w': .3, 'h': .1} for p in range(1, 31)])
    timed('form', lambda: call('/api/form', {'id': i}))
    e = call('/api/open', {'path': os.path.join(samples.PDF, 'Long book.pdf')}); timed('compare', lambda: call('/api/compare', {'a': i, 'b': e['id']}))
    call('/test/next', os.path.join(W, 'e.pptx')); timed('ppt', lambda: call('/api/run', {'id': i, 'op': 'ppt'}))
    print('memory at the end:', subprocess.run(['powershell', '-NoProfile', '-Command', f'[int]((Get-Process -Id {s.pid}).PrivateMemorySize64/1MB)'], capture_output=True, text=True).stdout.strip(), 'MB')
finally: s.kill()
