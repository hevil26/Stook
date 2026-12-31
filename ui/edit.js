// Stook: the tools that work on one big page. Adding, signing, black boxes, crop and forms, and the ones that show their result first.
'use strict';
Object.assign(TOOLS, {
  add: ['Add text or images', 'Add something, then drag it where you want it.'],
  numbers: ['Page numbers', 'Page numbers, or your own words, at the top or bottom of every page.'],
  mark: ['Watermark', 'Large, pale words across every page.'],
  crop: ['Crop pages', 'Drag over the part you want to keep.'],
  form: ['Fill in a form', 'Type in the boxes on the page.'],
  info: ['Title and author', 'The details other programs show about this PDF.'],
  black: ['Black out information', 'Drag over anything private. It is really removed, not just covered.'],
  sign: ['Sign', 'Make your signature, then drag it into place.'],
  cert: ['Digital certificate', 'Proves who signed the PDF, and that nothing changed since.'],
});
const DESK = ['add', 'sign', 'crop', 'black', 'form', 'numbers', 'mark'], INKS = [['#000000', 'Black'], ['#1F3FA8', 'Blue'], ['#C8102E', 'Red'], ['#666666', 'Grey'], ['#FFFFFF', 'White']], FONTS = ['Arial', 'Times New Roman', 'Georgia', 'Verdana', 'Courier New'];
const E = {}; // what is being made on this PDF
let later = 0, turnOf = 0, drag = null;
function clean() { clearTimeout(later); turnOf++; drag = null; if (E.made) let_go(E.made); Object.assign(E, { items: [], on: -1, boxes: [], box: null, every: 'all', fields: null, values: {}, info: null, made: null, pending: false, error: '', cert: E.cert || null, word: '', cut: null }); }
const LOOK = { style: '1', own: '', place: 'bc', size: 11, first: 1, start: 1, text: 'DRAFT', strength: 25, slant: true, colour: '#C8102E' }; // kept from one PDF to the next
clean();

function deskBegin() {
  const t = S.tool, d = S.doc, n = S.round; const got = (key) => (r) => { if (n === S.round && S.tool === t && !E[key]) { E[key] = key === 'fields' ? r.fields : r; E.was = JSON.stringify(r); if (t === 'form') drawDesk(); drawSide(); } };
  if (t === 'form') call('form', { id: d.id }).then(got('fields'), (e) => { S.warn = e.message; drawSide(); }); if (t === 'info') call('info', { id: d.id }).then(got('info')); if ((t === 'numbers' || t === 'mark') && !E.made && !S.done) trial(0);
}
// page numbers and watermarks are made at once, so what is shown is what is saved
function trial(wait = 350) {
  clearTimeout(later); const turn = ++turnOf, d = S.doc, n = S.round, t = S.tool; E.pending = true; if (S.done) { S.done = null; reside(); } later = setTimeout(async () => {
    const L = LOOK; let r; const q = t === 'mark' ? { kind: 'mark', text: L.text, strength: L.strength, slant: L.slant, colour: L.colour, size: 75 } : { kind: 'numbers', style: L.style, text: L.own, place: L.place, size: L.size, first: L.first, start: L.start };
    try { r = await call('stamp', { id: d.id, ...q }); } catch (e) { r = { error: e.message }; }
    if (n !== S.round || turn !== turnOf) { if (r.made) let_go(r.made); return; } const old = E.made; E.pending = false; E.made = r.made || null; E.error = r.error || ''; drawDesk(); drawGo(); if (old) let_go(old);
  }, wait); drawGo();
}
const reside = () => stay(drawSide); // draws the panel again without losing the place
function drawGo() { const g = plan(), b = $('#go'); if (b && g) { b.textContent = g[0]; b.disabled = !g[1]; } const w = $('#warn'); if (w) { w.textContent = S.warn || E.error; w.hidden = !w.textContent; } }

// ---------- the big page
let K = 1; // dots on the screen for one point of the page
function drawDesk() {
  if (S.screen !== 'work') return; // an answer that came while Settings was open
  const d = (S.tool === 'numbers' || S.tool === 'mark') && E.made || S.doc, area = $('.area'), at = [area.scrollLeft, area.scrollTop], p = S.look, pw = d.sizes[p * 2], ph = d.sizes[p * 2 + 1];
  $('.bar').innerHTML = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"') + who(plural(d.pages, 'page')) +
    `<div class="tools"><button type="button" class="quiet" data-act="pagedown" ${p ? '' : 'disabled'}>Earlier page</button><span style="padding: 0 12px">Page ${p + 1} of ${d.pages}</span><button type="button" class="quiet" data-act="pageup" ${p < d.pages - 1 ? '' : 'disabled'}>Next page</button></div><div class="tools">${sq('zoomout', 'minus', 'Smaller page', S.peek > 1 ? '' : 'disabled')}${sq('zoomin', 'plus', 'Bigger page', S.peek < 4 ? '' : 'disabled')}</div>`;
  const w = Math.max(200, Math.min(area.clientWidth - 48, (area.clientHeight - 46) * pw / ph)) * S.peek; K = w / pw;
  area.innerHTML = `<div class="pages"><div class="pg desk ${S.tool}" style="width: ${Math.round(w)}px; height: ${Math.round(w * ph / pw)}px"><img alt="Page ${p + 1}" src="${pageSrc(d, p, Math.min(4000, w * dpr()))}"><div class="glass"></div></div></div>`; area.scrollLeft = at[0]; area.scrollTop = at[1]; drawTop();
}
const css = (o) => Object.entries(o).map(([k, v]) => k + ':' + v).join(';');
function drawTop() {
  const top = $('.glass'); if (!top) return; const p = S.look, t = S.tool; let h = '';
  if (t === 'add' || t === 'sign') h = E.items.map((i, n) => i.page === p + 1 ? shape(i, n) : '').join('');
  if (t === 'black') h = E.boxes.map((b, n) => b.page === p + 1 ? `<div class="blot" style="${css({ left: b.x * 100 + '%', top: b.y * 100 + '%', width: b.w * 100 + '%', height: b.h * 100 + '%' })}"><button type="button" class="sq" data-act="unblot" data-i="${n}" aria-label="Take this box away" title="Take this box away">${ic('x')}</button></div>` : '').join('');
  if (t === 'crop' && E.box) { const b = E.box; h = `<div class="keep" style="${css({ left: b.x * 100 + '%', top: b.y * 100 + '%', width: b.w * 100 + '%', height: b.h * 100 + '%' })}"></div>`; }
  if (t === 'form' && E.fields) h = E.fields.filter((f) => f.page === p).map(input).join('');
  top.innerHTML = h; $$('.item.text', top).forEach((e) => { const i = E.items[+e.dataset.i]; i.w = e.offsetWidth / K; i.h = e.offsetHeight / K; });
}
function shape(i, n) {
  const s = { left: i.x * K + 'px', top: i.y * K + 'px', width: i.w * K + 'px', height: i.h * K + 'px' }, line = Math.max(1, (i.width || 1) * K); let inner = '';
  if (i.kind === 'text') { delete s.width; delete s.height; Object.assign(s, { 'font-family': `'${i.font}', 'Nirmala UI', sans-serif`, 'font-size': i.size * K + 'px', 'font-weight': i.bold ? 700 : 400, 'font-style': i.italic ? 'italic' : 'normal', color: i.colour }); inner = esc(i.text || ' '); }
  if (i.kind === 'photo') inner = `<img alt="" draggable="false" src="/cutout/${i.photo}/${i.clear ? 1 : 0}">`;
  const W = Math.max(1, i.w * K), H = Math.max(1, i.h * K), svg = (x) => `<svg width="${W}" height="${H}" style="overflow: visible; display: block" fill="none" stroke="${i.colour}" stroke-width="${line}" stroke-linecap="round" stroke-linejoin="round">${x}</svg>`;
  if (i.kind === 'line') inner = svg(i.up ? `<path d="M0 ${H}L${W} 0"/>` : `<path d="M0 0L${W} ${H}"/>`); if (i.kind === 'box') inner = svg(`<rect width="${W}" height="${H}" stroke-linejoin="miter" ${i.fill ? `fill="${i.colour}" stroke="none"` : ''}/>`); if (i.kind === 'oval') inner = svg(`<ellipse cx="${W / 2}" cy="${H / 2}" rx="${W / 2}" ry="${H / 2}" ${i.fill ? `fill="${i.colour}" stroke="none"` : ''}/>`);
  if (i.kind === 'ink') inner = svg(i.points.map((l) => `<path d="M${l.map((v, k) => (k % 2 ? ' ' : k ? 'L' : '') + v * K).join('')}${l.length < 4 ? 'h.1' : ''}"/>`).join(''));
  return `<div class="item ${i.kind}${n === E.on ? ' on' : ''}" data-i="${n}" tabindex="0" role="group" aria-label="${esc({ text: 'Text: ' + i.text, photo: 'Picture', line: 'Line', box: 'Box', oval: 'Circle', ink: 'Signature' }[i.kind])}" style="${esc(css(s))}">${inner}${n === E.on ? '<i class="grip" title="Drag to change the size"></i>' : ''}</div>`;
}
function input(f) {
  const v = E.values[f.n] !== undefined ? E.values[f.n] : f.kind === 'check' || f.kind === 'radio' ? f.on : f.value, at = css({ left: f.x * 100 + '%', top: f.y * 100 + '%', width: f.w * 100 + '%', height: f.h * 100 + '%', 'font-size': Math.max(8, Math.min(f.many ? 11 * K : 16 * K, f.h * S.doc.sizes[S.look * 2 + 1] * K * .62)) + 'px' }), c = `data-f="${f.n}" aria-label="${esc(f.name || 'Box')}" title="${esc(f.name)}" style="${at}" ${f.locked ? 'disabled' : ''}`;
  if (f.kind === 'check' || f.kind === 'radio') return `<input type="${f.kind === 'radio' ? 'radio' : 'checkbox'}" class="fill" name="${f.kind === 'radio' ? 'r' + f.group : 'c' + f.n}" ${c} ${v ? 'checked' : ''}>`;
  if (f.kind === 'choice') return `<select class="fill" ${c}><option value=""></option>${(f.options.includes(v) || !v ? f.options : [v, ...f.options]).map((o) => `<option ${o === v ? 'selected' : ''}>${esc(o)}</option>`).join('')}</select>`;
  return f.many ? `<textarea class="fill" ${c}>${esc(v)}</textarea>` : `<input type="text" class="fill" autocomplete="off" ${f.most ? `maxlength="${f.most}"` : ''} ${c} value="${esc(v)}">`;
}

// ---------- adding things
function put(i) {
  const pw = S.doc.sizes[S.look * 2], ph = S.doc.sizes[S.look * 2 + 1]; i = { page: S.look + 1, colour: '#000000', w: 120, h: 80, width: 1.5, ...i }; const n = E.items.filter((o) => o.page === i.page).length % 6 * 14;
  i.x = Math.max(6, (pw - i.w) / 2 + n); i.y = Math.max(6, ph * (S.tool === 'sign' ? .7 : .4) + n - i.h / 2); E.items.push(i); E.on = E.items.length - 1; S.done = null; drawTop(); drawSide(); const f = $('#itext'); if (f) { f.focus(); f.select(); }
}
async function putPhoto(clear) {
  const r = await call('pick', { kind: 'pictures' }); for (const path of r.paths) { const p = await call('picture/add', { path }), k = Math.min(1, (clear ? 170 : 260) / Math.max(p.w, p.h) / .75) * .75; put({ kind: 'photo', photo: p.id, clear: !!clear, w: p.w * k, h: p.h * k }); }
}
async function drawInk() {
  const d = $('#ask'), all = []; let now = null;
  const p = ask('<form method="dialog"><h2>Draw your signature</h2><canvas id="pad" width="640" height="240" tabindex="0" aria-label="Signature pad. Draw with the mouse, a pen or your finger."></canvas><div class="pair"><button class="quiet" type="button" id="wipe">Start again</button><button class="quiet" value="no">Cancel</button></div><button class="go" value="ok">Use it</button></form>'); d.classList.add('wide');
  const c = $('#pad'), x = c.getContext('2d'), at = (e) => { const b = c.getBoundingClientRect(); return [(e.clientX - b.left) * c.width / b.width, (e.clientY - b.top) * c.height / b.height]; }; x.lineWidth = 4.5; x.lineCap = x.lineJoin = 'round'; x.strokeStyle = '#1F3FA8';
  c.onpointerdown = (e) => { c.setPointerCapture(e.pointerId); now = at(e); all.push(now); x.beginPath(); x.moveTo(...now); x.lineTo(now[0] + .1, now[1]); x.stroke(); };
  c.onpointermove = (e) => { if (!now) return; for (const o of e.getCoalescedEvents ? e.getCoalescedEvents() : [e]) { const q = at(o), n = now.length; if (Math.hypot(q[0] - now[n - 2], q[1] - now[n - 1]) < 2) continue; now.push(...q); x.beginPath(); x.moveTo(now[n - 2], now[n - 1]); x.lineTo(...q); x.stroke(); } }; c.onpointerup = c.onpointercancel = () => { now = null; }; $('#wipe').onclick = () => { all.length = 0; x.clearRect(0, 0, c.width, c.height); };
  const r = await p; d.classList.remove('wide'); if (r !== 'ok' || !all.length) return; const xs = all.flatMap((l) => l.filter((_, i) => !(i % 2))), ys = all.flatMap((l) => l.filter((_, i) => i % 2)), l = Math.min(...xs), t = Math.min(...ys), w = Math.max(8, Math.max(...xs) - l), h = Math.max(8, Math.max(...ys) - t), k = Math.min(170 / w, 70 / h);
  put({ kind: 'ink', colour: '#1F3FA8', width: 4.5 * k, w: w * k, h: h * k, points: all.map((s) => s.map((v, i) => +((v - (i % 2 ? t : l)) * k).toFixed(2))) });
}
function grow(i, w, h) { // changes the size of a thing, and of what is in it
  if (i.kind === 'text') { i.size = Math.max(4, Math.min(300, i.size * Math.max(.05, w / Math.max(1, i.w)))); return; } w = Math.max(i.kind === 'line' ? 0 : 6, w); h = Math.max(i.kind === 'line' ? 0 : 6, h);
  if (i.kind === 'photo' || i.kind === 'ink') { const k = Math.max(.05, w / i.w); if (i.points) { i.points = i.points.map((l) => l.map((v) => v * k)); i.width *= k; } i.w *= k; i.h *= k; } else { i.w = w; i.h = h; }
}

// ---------- mouse, pen and keys on the page
document.addEventListener('pointerdown', (e) => {
  const top = e.target.closest && e.target.closest('.glass'); if (!top || e.button || S.busy || e.target.closest('button,.fill')) return; const b = top.getBoundingClientRect(), z = b.width / top.offsetWidth, el = e.target.closest('.item'); // z: the text size setting
  if (S.tool === 'add' || S.tool === 'sign') {
    if (!el) { if (E.on >= 0) { E.on = -1; drawTop(); drawSide(); } return; } const n = +el.dataset.i, i = E.items[n], grip = !!e.target.closest('.grip'); if (E.on !== n) { E.on = n; drawTop(); drawSide(); }
    drag = { i, grip, z, x: e.clientX, y: e.clientY, was: JSON.parse(JSON.stringify(i)) };
  } else if (S.tool === 'black' || S.tool === 'crop') drag = { b, x: e.clientX, y: e.clientY, n: E.boxes.length };
  if (drag) { e.preventDefault(); top.setPointerCapture(e.pointerId); }
});
document.addEventListener('pointermove', (e) => {
  if (!drag) return; if (!e.buttons) return letDrop(); // the button came up somewhere else
  if (drag.i) { const dx = (e.clientX - drag.x) / K / drag.z, dy = (e.clientY - drag.y) / K / drag.z, i = drag.i, w = drag.was; if (drag.grip) { Object.assign(i, JSON.parse(JSON.stringify(w))); grow(i, w.w + dx, w.h + dy); } else { const pw = S.doc.sizes[S.look * 2], ph = S.doc.sizes[S.look * 2 + 1]; i.x = Math.max(8 - i.w, Math.min(pw - 8, w.x + dx)); i.y = Math.max(8 - i.h, Math.min(ph - 8, w.y + dy)); } S.done = null; drawTop(); return; }
  const b = drag.b, c = (v) => Math.max(0, Math.min(1, v)), x1 = c((drag.x - b.left) / b.width), y1 = c((drag.y - b.top) / b.height), x2 = c((e.clientX - b.left) / b.width), y2 = c((e.clientY - b.top) / b.height), r = { page: S.look + 1, x: Math.min(x1, x2), y: Math.min(y1, y2), w: Math.abs(x1 - x2), h: Math.abs(y1 - y2) };
  if (r.w * b.width < 4 || r.h * b.height < 4) return; S.done = null; if (S.tool === 'crop') E.box = r; else E.boxes[drag.n] = r; drawTop();
});
const letDrop = () => { if (drag) { drag = null; drawSide(); } }; document.addEventListener('pointerup', letDrop); document.addEventListener('pointercancel', letDrop);
document.addEventListener('keydown', (e) => {
  if (S.screen !== 'work' || E.on < 0 || !e.target.closest || !e.target.closest('.item')) return; const i = E.items[E.on], s = e.shiftKey ? 10 : 1, m = { ArrowLeft: [-s, 0], ArrowRight: [s, 0], ArrowUp: [0, -s], ArrowDown: [0, s] }[e.key];
  if (m) { e.preventDefault(); i.x += m[0]; i.y += m[1]; undone(); } else if (e.key === 'Delete' || e.key === 'Backspace') { e.preventDefault(); return ACT.dropitem(); } else return; drawTop(); const el = $(`.item[data-i="${E.on}"]`); if (el) el.focus();
});
document.addEventListener('focusin', (e) => { const el = e.target.classList && e.target.classList.contains('item') ? e.target : null; if (el && !drag && E.on !== +el.dataset.i) { E.on = +el.dataset.i; drawTop(); drawSide(); const o = $(`.item[data-i="${E.on}"]`); if (o) o.focus(); } });

// ---------- the panel on the right
const swatches = (key, v, list = INKS) => `<fieldset><legend>Colour</legend><div class="inks">${list.map(([c, n]) => `<label title="${n}"><input type="radio" name="${key}" data-e="${key}" value="${c}" ${c === v ? 'checked' : ''}><span style="background: ${c}"></span><b>${n}</b></label>`).join('')}</div></fieldset>`;
const choose = (key, title, v, l) => `<fieldset><legend>${title}</legend>${l.map(([x, a, b]) => `<label class="opt"><input type="radio" name="${key}" data-e="${key}" value="${x}" ${String(x) === String(v) ? 'checked' : ''}><span>${a}${b ? `<br><span style="color: var(--soft)">${b}</span>` : ''}</span></label>`).join('')}</fieldset>`;
const line = (id, title, v, more = '') => `<label class="stack"><span>${title}</span><input class="field" id="${id}" autocomplete="off" value="${esc(v)}" ${more}></label>`;
const ranOut = (c) => c.old && !(new Date(c.until) > new Date()); // old also covers one that hasn’t started yet
async function card() { // whose certificate it is, and whether it has run out
  const c = E.cert, w = E.word; if (!c || !w || c.until) return; let r = {}, bad = ''; try { r = await call('certificate', { path: c.path, password: w }); } catch (e) { bad = e.message; }
  if (E.cert !== c || E.word !== w) return; S.warn = bad; Object.assign(c, { who: r.name, until: r.until, old: r.old }); reside();
}
function deskSide() {
  const t = S.tool, i = E.items[E.on], L = LOOK; if (!S.doc) return ''; let h = '';
  if (t === 'add') h += '<div class="pair wrap"><button type="button" class="quiet" data-act="puttext">Text</button><button type="button" class="quiet" data-act="putphoto">Picture</button><button type="button" class="quiet" data-act="putline">Line</button><button type="button" class="quiet" data-act="putbox">Box</button><button type="button" class="quiet" data-act="putoval">Circle</button></div>';
  if (t === 'sign') h += '<div class="pair wrap"><button type="button" class="quiet" data-act="signdraw">Draw it</button><button type="button" class="quiet" data-act="signtype">Type it</button><button type="button" class="quiet" data-act="signphoto">Use a picture of it</button></div>';
  if ((t === 'add' || t === 'sign') && i) {
    if (i.kind === 'text') h += `<label class="stack"><span>Words</span><textarea class="field" id="itext" rows="2">${esc(i.text)}</textarea></label>` + (t === 'add' ? `<label class="stack"><span>Letters</span><select class="field" data-e="font">${FONTS.map((f) => `<option ${f === i.font ? 'selected' : ''}>${f}</option>`).join('')}</select></label><div class="pair"><label class="opt"><input type="checkbox" data-e="bold" ${i.bold ? 'checked' : ''}><span>Bold</span></label><label class="opt"><input type="checkbox" data-e="italic" ${i.italic ? 'checked' : ''}><span>Italic</span></label></div>` : '');
    if (i.kind === 'box' || i.kind === 'oval') h += `<label class="opt"><input type="checkbox" data-e="fill" ${i.fill ? 'checked' : ''}><span>Filled in</span></label>`; if (i.kind === 'line') h += `<label class="opt"><input type="checkbox" data-e="up" ${i.up ? 'checked' : ''}><span>Goes up to the right</span></label>`;
    if (i.kind === 'photo') h += `<label class="opt"><input type="checkbox" data-e="clear" ${i.clear ? 'checked' : ''}><span>White paper is see-through</span></label>`; else h += swatches('colour', i.colour);
    h += '<div class="pair"><button type="button" class="quiet" data-act="smaller">Smaller</button><button type="button" class="quiet" data-act="larger">Bigger</button></div><button type="button" class="quiet" data-act="dropitem">Take it away</button>';
  }
  if (t === 'sign' && !E.items.length) h += '<p class="note">This is a picture of your signature. To prove who signed, use Digital certificate afterwards.</p>';
  if (t === 'numbers') h += choose('style', 'What to write', L.style, [['1', '1, 2, 3'], ['page', 'Page 1'], ['of', '1 of ' + S.doc.pages], ['own', 'My own words']]) + (L.style === 'own' ? line('own', 'Your words', L.own, 'placeholder="Trip notes, page {n}"') + '<p class="note">{n} becomes the page number. Leave it out for the same words on every page.</p>' : '')
    + `<fieldset><legend>Where</legend><div class="spots">${[['tl', 'Top left'], ['tc', 'Top middle'], ['tr', 'Top right'], ['bl', 'Bottom left'], ['bc', 'Bottom middle'], ['br', 'Bottom right']].map(([v, n]) => `<label title="${n}"><input type="radio" name="place" data-e="place" value="${v}" aria-label="${n}" ${v === L.place ? 'checked' : ''}><span></span></label>`).join('')}</div></fieldset>` + choose('size', 'Size', L.size, [[9, 'Small'], [11, 'Medium'], [15, 'Large']]) + `<div class="pair">${line('first', 'Begin on page', L.first, `type="number" min="1" max="${S.doc.pages}"`)}${line('start', 'First number', L.start, 'type="number" min="0"')}</div>`;
  if (t === 'mark') h += line('mtext', 'Words', L.text, 'maxlength="60"') + choose('strength', 'Strength', L.strength, [[12, 'Light'], [25, 'Medium'], [50, 'Strong']]) + choose('slant', 'Direction', L.slant ? 1 : 0, [[1, 'Slanted'], [0, 'Straight']]) + swatches('mcolour', L.colour, INKS.slice(0, 4));
  if (t === 'crop') h += choose('every', 'Which pages', E.every, [['all', 'Every page'], ['one', 'Only this page']]) + '<p class="note">The part you cut away is hidden, not removed. To remove something private, use Black out.</p>';
  if (t === 'black') h += `<p class="note">${E.boxes.filter(Boolean).length ? `${plural(new Set(E.boxes.map((b) => b.page)).size, 'page')} will become a picture, so nothing under the boxes is left. The words on ${new Set(E.boxes.map((b) => b.page)).size > 1 ? 'those pages' : 'that page'} can’t be selected any more.` : 'Pages with a black box become pictures, so nothing under the boxes is left.'} Bookmarks and the title are removed too.</p>`;
  if (t === 'form') h += E.fields ? E.fields.length ? `<p class="note">${plural(E.fields.length, 'box').replace('boxs', 'boxes')} in this PDF${E.fields.some((f) => f.page === S.look) ? '' : ', none on this page'}. It can still be changed later.</p>` : '<p class="note">This PDF has no boxes to fill in. To write on it, use Add text or images.</p>' : '';
  if (t === 'info' && E.info) h += line('i-title', 'Title', E.info.title) + line('i-author', 'Author', E.info.author) + line('i-subject', 'Subject', E.info.subject) + line('i-keywords', 'Keywords', E.info.keywords);
  if (t === 'cert') { const c = E.cert; h += `<p class="note">You need a certificate file, ending in .pfx or .p12, from your bank, employer or a certificate company.</p>${c ? `<div class="done"><b>${esc(c.name)}</b>${c.who ? `<span>Belongs to ${esc(c.who)}</span>` : ''}${c.until ? `<span>${ranOut(c) ? 'It ran out on ' : 'Good until '}${esc(c.until)}</span>` : ''}</div>` : ''}${c && c.old && !S.done ? `<p class="warn" role="alert">${ranOut(c) ? 'This certificate has run out.' : 'This certificate can’t be used yet.'} You can still sign with it, but other programs may not trust the signature.</p>` : ''}<button type="button" class="quiet" data-act="pickcert">${c ? 'Choose another certificate' : 'Choose a certificate'}</button>${c ? `<label class="stack"><span>Its password</span><input class="field" id="certword" type="password" autocomplete="off" value="${esc(E.word)}"></label>` : ''}<p class="note">Do this last. Any change after it breaks the proof.</p>`; }
  return h;
}
function deskPlan() {
  const t = S.tool; if (t === 'add' || t === 'sign') return E.items.length ? [t === 'sign' ? 'Save the signed PDF' : 'Save', 1] : [t === 'sign' ? 'Make a signature first' : 'Add something first'];
  if (t === 'numbers' || t === 'mark') return E.error ? ['Not ready yet'] : E.made && !E.pending ? [t === 'mark' ? 'Save with the watermark' : 'Save with page numbers', 1] : ['Making it…'];
  if (t === 'crop') return E.box ? ['Crop ' + (E.every === 'one' || S.doc.pages === 1 ? 'this page' : 'every page'), 1] : ['Draw a box first']; if (t === 'black') return E.boxes.length ? ['Remove for good', 1] : ['Draw a box first'];
  if (t === 'form') return !E.fields ? ['Looking…'] : !E.fields.length ? ['Nothing to fill in'] : Object.keys(E.values).length ? ['Save the filled form', 1] : ['Fill in a box first']; if (t === 'info') return E.info ? ['Save the new details', 1] : ['Looking…'];
  if (t === 'cert') return !E.cert ? ['Choose a certificate first'] : !E.word ? ['Type its password'] : [E.cert.old ? 'Sign with it anyway' : 'Sign with it', 1];
}
function deskSend(q) { // adds what the program needs to save
  const t = S.tool; if (t === 'add' || t === 'sign') q.items = E.items.filter((i) => i.kind !== 'text' || i.text.trim()); if (t === 'numbers' || t === 'mark') q.id = E.made.id; if (t === 'crop') { q.box = E.box; q.pages = E.every === 'one' ? [S.look + 1] : S.order; } if (t === 'black') q.boxes = E.boxes; if (t === 'form') q.values = E.values;
  if (t === 'info') for (const k of ['title', 'author', 'subject', 'keywords']) q[k] = E.info[k]; if (t === 'cert') { q.file = E.cert.path; q.password = E.word; }
}
// Another page. What was saved for only one page can be saved for this one too. At the first or last page the focus goes to the other button.
function flip(by) {
  S.look += by; if (S.done && S.tool === 'crop' && E.every === 'one') { S.done = null; E.cut = E.box; } stay(() => { if (!onDesk()) return drawTwin(); E.on = -1; drawDesk(); drawSide(); });
  const o = $(`[data-act=${by > 0 ? 'pagedown' : 'pageup'}]`); if (o && document.activeElement === document.body) o.focus({ preventScroll: true });
}
const oldZoom = [ACT.zoomin, ACT.zoomout], onDesk = () => S.screen === 'work' && DESK.includes(S.tool) && S.doc;
Object.assign(ACT, {
  pageup: () => flip(1), pagedown: () => flip(-1),
  zoomin: () => { if (!onDesk()) return oldZoom[0](); S.peek = Math.min(4, S.peek * 1.4); drawDesk(); }, zoomout: () => { if (!onDesk()) return oldZoom[1](); S.peek = Math.max(1, S.peek / 1.4); drawDesk(); },
  puttext: () => put({ kind: 'text', text: 'Your words', font: 'Arial', size: 16, w: 90, h: 20 }), putphoto: () => putPhoto(false), putline: () => put({ kind: 'line', w: 160, h: 0, width: 1.5 }), putbox: () => put({ kind: 'box' }), putoval: () => put({ kind: 'oval' }),
  signdraw: () => drawInk(), signtype: () => put({ kind: 'text', text: 'Your name', font: 'Segoe Script', size: 26, colour: '#1F3FA8', w: 150, h: 30 }), signphoto: () => putPhoto(true),
  dropitem: () => { E.items.splice(E.on, 1); E.on = -1; S.done = null; drawTop(); drawSide(); }, smaller: () => { const i = E.items[E.on]; grow(i, i.w / 1.15, i.h / 1.15); undone(); drawTop(); }, larger: () => { const i = E.items[E.on]; grow(i, i.w * 1.15, i.h * 1.15); undone(); drawTop(); },
  unblot: (b) => { E.boxes.splice(+b.dataset.i, 1); S.done = null; drawTop(); drawSide(); }, pickcert: async () => { const r = await call('pick', { kind: 'cert' }); if (r.paths.length) { E.cert = { path: r.paths[0], name: r.paths[0].split(/[\\/]/).pop() }; E.word = ''; S.done = null; drawSide(); $('#certword').focus(); } },
});
document.addEventListener('change', (e) => {
  const t = e.target, k = t.dataset.e, i = E.items[E.on];
  // typed words are already kept by “input”. Drawing the panel now would take the big button away under the mouse.
  if (t.dataset.f !== undefined) { const f = E.fields[+t.dataset.f]; if (f.kind === 'text') return; if (f.kind === 'radio' || f.kind === 'check') E.fields.filter((o) => o.kind === f.kind && o.group === f.group).forEach((o) => { delete E.values[o.n]; o.on = t.checked && (o === f || f.kind === 'check' && f.mark !== undefined && o.mark === f.mark); const b = $(`[data-f="${o.n}"]`); if (b) b.checked = o.on; }); E.values[f.n] = t.type === 'checkbox' || t.type === 'radio' ? t.checked : t.value; S.done = null; return drawSide(); }
  if (t.id === 'certword') setTimeout(() => { if (!S.busy) card(); }, 250); // later, so the panel doesn’t move under a click on the big button
  if (!k) return; if (['colour', 'font', 'bold', 'italic', 'fill', 'up', 'clear'].includes(k) && i) { i[k] = t.type === 'checkbox' ? t.checked : t.value; undone(); drawTop(); return drawGo(); }
  if (k === 'every') { E.every = t.value; S.done = null; E.cut = null; return reside(); } if (k === 'mcolour') LOOK.colour = t.value; else if (k === 'slant') LOOK.slant = t.value === '1'; else LOOK[k] = k === 'size' || k === 'strength' ? +t.value : t.value; if (k === 'style') reside(); trial(0);
});
document.addEventListener('input', (e) => {
  const t = e.target, i = E.items[E.on]; if (t.id === 'itext' && i) { i.text = t.value; undone(); drawTop(); return drawGo(); }
  if (t.id === 'own' || t.id === 'mtext') { LOOK[t.id === 'own' ? 'own' : 'text'] = t.value; return trial(); } if (t.id === 'first' || t.id === 'start') { const v = parseInt(t.value, 10); if (v >= (t.id === 'first' ? 1 : 0) && (t.id === 'start' || v <= S.doc.pages)) { LOOK[t.id] = v; trial(); } return; }
  if (t.id && t.id.startsWith('i-')) { E.info[t.id.slice(2)] = t.value; if (S.done) { S.done = null; reside(); } } if (t.id === 'certword') { E.word = t.value; S.warn = ''; if (E.cert.until) { S.done = null; E.cert = { path: E.cert.path, name: E.cert.name }; reside(); } else drawGo(); }
  if (t.dataset.f !== undefined && (t.type === 'text' || t.tagName === 'TEXTAREA')) { const first = !Object.keys(E.values).length || S.done; E.values[+t.dataset.f] = t.value; if (first) { S.done = null; drawSide(); } }
});
