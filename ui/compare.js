// Stook: reading scans, and comparing two PDFs side by side.
'use strict';
Object.assign(TOOLS, { scan: ['Read a scanned PDF', 'Reads the words in scanned pages, so you can search and copy them.'], compare: ['Compare two PDFs', 'Shows which words changed from one PDF to the other.'] });
const C = { two: null, r: null, error: '', at: 0, pages: [0, 0], turn: 0 }; // the second PDF, and what is different
function forget() { const d = C.two; Object.assign(C, { two: null, r: null, error: '', at: 0, pages: [0, 0] }); C.turn++; if (d) drop(d); }
async function second(path) { const d = await openPath(path, true); if (!d) return draw(); const old = C.two; C.two = d; if (old) drop(old); C.r = null; C.error = ''; C.pages = [0, 0]; draw(); compareNow(); }
async function compareNow() {
  const a = S.doc, b = C.two, n = ++C.turn; if (!a || !b) return; let r; try { r = await call('compare', { a: a.id, b: b.id }); } catch (e) { r = { error: e.message }; }
  if (n !== C.turn) return; C.r = r.error ? null : r; C.error = r.error || ''; C.at = 0; if (S.screen === 'work' && S.tool === 'compare') { if (C.r && C.r.changes.length) goChange(0); else { drawCompare(); drawSide(); } }
}
function goChange(i) {
  const l = C.r.changes, c = l[C.at = (i + l.length) % l.length];
  [c.a, c.b].forEach((s, k) => { if (s.length) { C.pages[k] = s[0].page; return; } const near = l.slice(0, C.at).reverse().map((o) => [o.a, o.b][k]).find((o) => o.length), other = [c.a, c.b][1 - k]; C.pages[k] = Math.min(near ? near[near.length - 1].page : other[0].page, (k ? C.two : S.doc).pages - 1); });
  drawCompare(true); drawSide();
}
function drawCompare(show) {
  const area = $('.area'), two = [S.doc, C.two], n = C.r ? C.r.changes.length : 0, back = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"');
  if (!C.two) { $('.bar').innerHTML = back + who('the older one'); area.innerHTML = '<div class="empty" style="margin-top: 14vh"><h2>And the newer one?</h2><p>Choose the PDF to compare it with, or drop it anywhere in this window.</p><button type="button" class="go" data-act="second">Choose a PDF</button></div>'; return; }
  $('.bar').innerHTML = back + `<div class="who"><b>${!C.r ? C.error ? 'Not compared' : 'Comparing…' : n ? 'Change ' + (C.at + 1) + ' of ' + n : 'No changed words'}</b></div><div class="tools"><button type="button" class="quiet" data-act="before" ${n > 1 ? '' : 'disabled'}>Earlier change</button><span style="width: 8px"></span><button type="button" class="quiet" data-act="after" ${n > 1 ? '' : 'disabled'}>Next change</button></div>`;
  area.innerHTML = '<div class="twin">' + two.map((d, k) => `<div class="half"><h2 title="${esc(d.path)}">${k ? 'Newer' : 'Older'}: ${esc(d.name)}</h2><div class="see" tabindex="0" aria-label="${k ? 'Newer' : 'Older'} PDF"><div class="pg"></div></div><div class="tools">${sq('side', 'minus', 'Earlier page', `data-k="${k}" data-by="-1" ${C.pages[k] ? '' : 'disabled'}`)}<span>Page ${C.pages[k] + 1} of ${d.pages}</span>${sq('side', 'plus', 'Next page', `data-k="${k}" data-by="1" ${C.pages[k] < d.pages - 1 ? '' : 'disabled'}`)}</div></div>`).join('') + '</div>';
  $$('.half .see').forEach((s, k) => {
    const d = two[k], p = C.pages[k], w = Math.max(120, s.clientWidth - 18), h = w * d.sizes[p * 2 + 1] / d.sizes[p * 2], pg = $('.pg', s); pg.style.width = Math.round(w) + 'px'; pg.style.height = Math.round(h) + 'px'; let first = null, marks = '';
    if (C.r) C.r.changes.forEach((c, i) => (k ? c.b : c.a).forEach((b) => { if (b.page !== p) return; if (i === C.at && first === null) first = b.y; marks += `<div class="diff ${k ? 'new' : 'old'}${i === C.at ? ' now' : ''}" style="${css({ left: b.x * 100 + '%', top: b.y * 100 + '%', width: b.w * 100 + '%', height: b.h * 100 + '%' })}"></div>`; }));
    pg.innerHTML = `<img alt="Page ${p + 1}" src="${pageSrc(d, p, Math.min(4000, w * dpr()))}">` + marks; if (show && first !== null) s.scrollTop = first * h - s.clientHeight / 3;
  });
}
function compareSide() {
  const short = (s) => esc(s.length > 160 ? s.slice(0, 160) + '…' : s); let h = C.error ? `<p class="warn" role="alert">${esc(C.error)}</p>` : '';
  if (C.r) {
    const l = C.r.changes, c = l[C.at]; h += `<div class="sum" role="status"><b>${l.length}</b><span>${l.length === 1 ? 'change' : 'changes'}${l.length ? '' : '. Every word is the same.'}</span></div>`;
    if (c && c.old) h += `<div class="stack"><span>${c.new ? 'Before' : 'Taken out'}</span><span class="was">${short(c.old)}</span></div>`; if (c && c.new) h += `<div class="stack"><span>${c.old ? 'After' : 'Added'}</span><span class="is">${short(c.new)}</span></div>`; h += '<p class="note">Only words are compared, not pictures or fonts.</p>';
  }
  return h + (C.two ? '<button type="button" class="quiet" data-act="swapthem">Swap older and newer</button><button type="button" class="quiet" data-act="second">Compare with another</button>' : '');
}
Object.assign(ACT, {
  second: async () => { const r = await call('pick', { kind: 'pdf' }); if (r.paths.length) await second(r.paths[0]); }, before: () => goChange(C.at - 1), after: () => goChange(C.at + 1),
  side: (b) => { C.pages[+b.dataset.k] += +b.dataset.by; drawCompare(); }, swapthem: () => { [S.doc, C.two] = [C.two, S.doc]; C.r = null; C.pages = [0, 0]; draw(); compareNow(); },
});
let watchScan = 0; // says how far the reader is
function scanning(on) { clearInterval(watchScan); if (on) watchScan = setInterval(async () => { const r = await call('progress').catch(() => null), b = $('#go'); if (r && r.total && b && S.busy) b.textContent = `Page ${Math.min(r.done + 1, r.total)} of ${r.total}`; }, 400); }
