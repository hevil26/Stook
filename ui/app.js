// Stook: the screens. Every request goes to the program itself, never to the internet.
'use strict';
const $ = (q, el) => (el || document).querySelector(q), $$ = (q, el) => [...(el || document).querySelectorAll(q)];
const esc = (s) => String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);
const app = $('#app'), shell = window.chrome && window.chrome.webview;
const plural = (n, w) => n + ' ' + w + (n === 1 ? '' : 's');
const size = (b) => b >= 1048576 ? (b / 1048576).toFixed(1) + ' MB' : Math.max(1, Math.round(b / 1024)) + ' KB';

const TOOLS = {
  read: ['Read and select text', 'Search with the box above the page. Drag over any words to select and copy them.'],
  merge: ['Merge PDFs', 'The files join from top to bottom. Drag them, or use the arrows, to change the order.', 'Merge'],
  split: ['Split a PDF', 'Break one PDF into several smaller ones.', 'Split'],
  remove: ['Remove pages', 'Click the pages you want to take out.', 'Remove'],
  extract: ['Extract pages', 'Click the pages you want in a new PDF.', 'Extract'],
  order: ['Reorder pages', 'Drag a page to a new place. Or click one and move it with the buttons.', 'Save new order'],
  rotate: ['Rotate pages', 'Click pages, then turn them. With none chosen, every page turns.', 'Save rotation'],
  compress: ['Compress', 'Makes the photos inside a PDF smaller. Words stay as sharp as they are.'],
  repair: ['Repair', 'Rebuilds a broken PDF from what can still be read.'],
  flatten: ['Flatten', 'Form boxes and notes become part of the page, so they can’t be filled in or moved.'],
  images: ['Images to PDF', 'Each picture becomes a page. Drag them, or use the arrows, to change the order.'],
  img: ['PDF to images', 'Click the pages you want as pictures. With none chosen, you get every page.'],
  lock: ['Lock with a password', 'The new PDF opens only with the password.'],
  unlock: ['Unlock', 'Saves a copy that opens without its password. You need to know the password first.'],
  office: ['Word, Excel, PowerPoint', 'Turns a Word, Excel or PowerPoint file into a PDF.'],
  web: ['Saved web page', 'Turns a web page you saved from your browser into a PDF.'],
  word: ['PDF to Word', 'Words, headings, tables and pictures become a Word file you can edit.'],
  excel: ['PDF to Excel', 'Tables become sheets. Everything else is left out.'],
  ppt: ['PDF to PowerPoint', 'Every page becomes a picture on its own slide.'],
  text: ['PDF to plain text', 'Just the words, with no fonts, colours or pictures.'],
};
const nameOf = (id) => GROUPS.flatMap((g) => g[1]).find((t) => t[0] === id)[1];
const groupOf = (id) => GROUPS.findIndex((g) => g[1].some((t) => t[0] === id));
const KEYS = { open: ['Open a PDF', 'Ctrl+O'], find: ['Search the PDF', 'Ctrl+F'], save: ['Finish and save', 'Ctrl+S'], home: ['All tools', 'Ctrl+H'], settings: ['Settings', 'Ctrl+,'], zoomin: ['Bigger page', 'Ctrl+='], zoomout: ['Smaller page', 'Ctrl+-'], fit: ['Fit the page to the window', 'Ctrl+0'] };

const S = { screen: 'home', tool: 'read', set: null, doc: null, files: [], sel: new Set(), last: 0, order: [], turns: {}, split: 'every', every: 2, zoom: 1, busy: false, done: null, spent: {}, warn: '', back: 'home', isDefault: null, listed: false, typed: '',
  pics: [], src: null, page: 'a4', kind: 'png', dpi: 150, level: '', small: {}, peek: 1, look: 0, fix: null, marks: null, word: '', word2: '' };
const PHOTO = /\.(jpe?g|png|bmp|gif|tiff?)$/i;
const OFFICE = /\.(docx?|docm|rtf|odt|xlsx?|xlsm|csv|pptx?|pptm)$/i, WEB = /\.(html?|mht|mhtml)$/i, noPdf = (t) => ['images', 'office', 'web'].includes(t); // tools that start from something else
const MAKES = { word: 'Word file', excel: 'Excel file', ppt: 'PowerPoint file', text: 'text file' };
const list = () => S.tool === 'images' ? S.pics : S.files; // the files or pictures being put in order
const ids = (l) => l.map((f) => f.id).join(); // S.spent keeps this for each list that is saved, so one that has changed since is known

// ---------- talking to the program
async function call(what, data) {
  const r = await fetch('/api/' + what, { method: 'POST', body: JSON.stringify(data || {}) });
  const o = await r.json(); if (!r.ok) throw Object.assign(new Error(o.error), { code: o.code }); return o;
}
const pageSrc = (d, n, w) => `/page/${d.id}/${n}/${Math.round(w)}`;

// ---------- opening files
async function openPath(path, offer, password) { // offer: say that Repair may help. key: its password, kept only in this page and only while it is open
  for (;;) {
    try { const d = await call('open', { path, password }); if (d.word) d.key = password; return d; }
    catch (e) {
      if (e.code === 'damaged' && offer) { if (await ask(`<form method="dialog"><h2>That didn’t open</h2><p>${esc(e.message)}</p><button class="go" value="fix" autofocus>Try to repair it</button><button class="quiet" value="no">Not now</button></form>`) === 'fix') { S.tool = 'repair'; S.screen = 'work'; fresh(); draw(); mend({ path }); } return null; }
      if (e.code !== 'password' && e.code !== 'wrong') { await tell('That didn’t open', e.message); return null; }
      password = await askPassword(path.split(/[\\/]/).pop(), e.code === 'wrong'); if (password === null) return null;
    }
  }
}
// While a file opens, the screen behind it takes no clicks or typing, because the new file would wipe them away.
async function hold(f) {
  const a = document.activeElement; taking = true; app.inert = true;
  try { return await f(); } finally { taking = app.inert = false; if (a && a.isConnected && document.activeElement === document.body) a.focus({ preventScroll: true }); }
}
const take = (paths, older) => hold(() => bring(paths, older));
async function bring(paths, older) { // files chosen, dropped, or passed in by Windows. older: for Compare, this one takes the place of the first PDF
  if (!paths || !paths.length) return;
  if (dirty() && paths.some((p) => /\.pdf$/i.test(p) || PHOTO.test(p) || OFFICE.test(p) || WEB.test(p))) { if (await leave() !== 'leave') return; paths = [...paths, ...inbox.splice(0)]; } // more may have come while the question was open
  const others = paths.filter((p) => OFFICE.test(p) || WEB.test(p)), photos = paths.filter((p) => PHOTO.test(p)), pdfs = paths.filter((p) => /\.pdf$/i.test(p)), odd = paths.filter((p) => ![...others, ...photos, ...pdfs].includes(p));
  if (odd.length === paths.length) return tell('Stook can’t open that', 'It opens PDFs, pictures, saved web pages, and Word, Excel and PowerPoint files.');
  const pics = photos.length && (!pdfs.length || S.screen === 'work' && S.tool === 'images'), left = pics ? [...pdfs, ...others] : pdfs.length ? [...photos, ...others] : others.slice(1);
  const names = (l) => l.slice(0, 4).map((p) => p.split(/[\\/]/).pop()).join(', ') + (l.length > 4 ? ` and ${l.length - 4} more` : '');
  if (left.length || odd.length) await tell('Some files were left out', [left.length && `Open ${left.length > 1 ? 'these' : 'this one'} separately: ${names(left)}.`, odd.length && `Stook can’t open ${names(odd)}.`].filter(Boolean).join(' '));
  await sortOut(pdfs, pics ? photos : [], others[0], older);
}
async function sortOut(paths, photos, other, older) { // one kind of file at a time
  if (photos.length) {
    if (S.screen !== 'work' || S.tool !== 'images') { S.tool = 'images'; S.screen = 'work'; emptyList(); draw(); } const bad = []; let n = 0;
    for (const path of photos) { const i = $('.bar .info'); if (i) i.textContent = `Reading ${++n} of ${photos.length}`; try { S.pics.push(await call('picture/add', { path })); } catch (e) { bad.push(e.message); } }
    fresh(); draw(); if (bad.length) await tell(bad.length > 1 ? 'Some pictures didn’t open' : 'That didn’t open', bad.slice(0, 4).join(' ')); return;
  }
  if (!paths.length && other) { S.tool = OFFICE.test(other) ? 'office' : 'web'; S.screen = 'work'; fresh(); try { S.src = await call('source', { path: other }); } catch (e) { S.src = null; await tell('That didn’t open', e.message); } draw(); return; }
  if (S.screen === 'work' && S.tool === 'compare' && S.doc && !C.two && paths.length === 1 && !older) return second(paths[0]);
  if (S.screen === 'work' && S.tool === 'compare' && paths.length === 2) { const d = await openPath(paths[0], true); if (!d) return; const old = S.doc; S.doc = d; if (old) drop(old); forget(); return second(paths[1]); }
  if (S.screen === 'work' && S.tool === 'repair') { fresh(); draw(); mend({ path: paths[0] }); return; }
  if (S.screen === 'work' && S.tool === 'merge' || paths.length > 1) {
    if (!(S.screen === 'work' && S.tool === 'merge')) { S.tool = 'merge'; S.screen = 'work'; emptyList(); }
    for (const p of paths) { const d = await openPath(p); if (d) S.files.push(d); }
    fresh(); draw(); return refresh();
  }
  const d = await openPath(paths[0], true); if (!d) return refresh(); show(d);
}
function show(d) { // the PDF to work on from now
  const old = S.doc; S.doc = d; if (old) drop(old); forget();
  if (S.screen !== 'work' || noPdf(S.tool)) S.tool = 'read'; S.screen = 'work'; fresh(); draw(); begin(); refresh();
}
const drop = (d) => { if (d !== S.doc && d !== C.two && !S.files.includes(d)) { delete d.key; call('close', { id: d.id }).catch(() => {}); } };
function emptyList() { const old = list(); if (S.tool === 'images') { S.pics = []; old.forEach((p) => call('picture/close', { id: p.id }).catch(() => {})); } else { S.files = []; old.forEach(drop); } }
async function refresh() { S.set = await call('settings', {}); }
async function pick(many, kind, older) { if (S.busy || taking) return; S.busy = true; try { const r = await call('pick', { many: !!many, kind }); S.busy = false; await take(r.paths, older); } catch (e) { tell('That didn’t work', e.message); } finally { S.busy = false; } }

function ask(html) {
  const d = $('#ask'), was = d.onclose; if (was) { if (d.open) d.close(); was(); } // one question at a time: an earlier one ends here, unanswered unless its answer was on the way
  d.className = S.set.theme; d.innerHTML = html; d.returnValue = ''; d.showModal();
  return new Promise((ok) => { d.onclose = () => { if (d.open) return; d.onclose = null; ok(d.returnValue); }; }); // onclose stays set until the answer is in. Still open: that was the end of the earlier one
}
const tell = (title, text) => ask(`<form method="dialog"><h2>${esc(title)}</h2><p>${esc(text)}</p><button class="go" value="ok" autofocus>OK</button></form>`);
async function askPassword(name, wrong) {
  let v = ''; const d = $('#ask');
  const p = ask(`<form method="dialog"><h2>${esc(name)} is locked</h2><p>${wrong ? 'That password didn’t open it. Try again.' : 'Type its password to open it.'}</p><input class="field" type="password" aria-label="Password" autocomplete="off" autofocus><button class="go" value="ok">Open</button><button class="quiet" type="button" value="no">Cancel</button></form>`);
  $('input', d).oninput = (e) => { v = e.target.value; }; $('[value=no]', d).onclick = () => d.close('no'); d.oncancel = () => { d.returnValue = 'no'; };
  const r = await p; d.oncancel = null; return r === 'ok' ? v : null;
}

// ---------- moving between screens
const dirty = () => !S.done && !!(E.items.length || E.boxes.length || E.box && E.box !== E.cut || Object.keys(E.values).length || E.info && JSON.stringify(E.info) !== E.was || S.order.some((n, i) => n !== i + 1) || Object.values(S.turns).some((t) => t % 360)); // work that isn’t saved yet
const kept = () => dirty() || !S.done && S.sel.size > 0 || S.pics.length > 0 && S.spent.images !== ids(S.pics) || S.files.length > 1 && S.spent.merge !== ids(S.files); // what the tray holds on to: chosen pages and lists too
const leave = () => ask('<form method="dialog"><h2>Leave without saving?</h2><p>Your changes to this PDF haven’t been saved.</p><button class="go" value="stay" autofocus>Stay</button><button class="quiet" value="leave">Leave</button></form>');
const leaving = (go) => dirty() ? leave().then((r) => { if (r === 'leave') { clean(); return go(); } }) : go();
function fresh() {
  S.sel = new Set(); S.last = 0; S.turns = {}; S.done = null; S.warn = ''; S.typed = ''; S.order = S.doc ? Array.from({ length: S.doc.pages }, (_, i) => i + 1) : [];
  Object.values(S.small).forEach((r) => r && r.made && let_go(r.made)); if (S.fix && S.fix.made) let_go(S.fix.made);
  S.small = {}; S.fix = null; S.marks = null; S.level = S.set.compression; S.peek = 1; S.look = 0; S.word = S.word2 = ''; S.round = (S.round || 0) + 1;
  clean(); find.clear();
}
const let_go = (d) => call('close', { id: d.id }).catch(() => {});
const plain = (id) => ['lock', 'unlock', 'flatten', 'word', 'excel', 'ppt', 'text', 'info', 'cert', 'scan'].includes(id); // tools that show the pages but have nothing to click on them

// ---------- compress, repair and flatten look at the file first
async function squeeze() { // makes a smaller copy, so its size and look can be seen before saving
  const d = S.doc, lv = S.level, n = S.round; if (!d || S.small[lv] !== undefined) return; S.small[lv] = null; let r;
  try { r = await call('compress', { id: d.id, level: lv }); } catch (e) { r = { error: e.message }; }
  if (n !== S.round) { if (r.made) let_go(r.made); return; } S.small[lv] = r; if (S.screen === 'work' && S.tool === 'compress' && S.level === lv) { drawTwin(); drawSide(); }
}
async function mend(from) { // from: { id } for an open PDF, or { path } for one that may not open at all
  const n = S.round, name = from.id ? S.doc.name : from.path.split(/[\\/]/).pop(); S.fix = { name }; drawMain(); drawSide(); let r, password;
  for (;;) {
    try { r = await call('repair', { ...from, password }); break; }
    catch (e) { if (n !== S.round) return; if (e.code !== 'password' && e.code !== 'wrong') { r = { error: e.message }; break; } password = await askPassword(name, e.code === 'wrong'); if (password === null) { S.fix = null; if (S.screen !== 'work') return; if (S.doc && from.path) return begin(); drawMain(); drawSide(); return; } }
  }
  if (n !== S.round) { if (r.made) let_go(r.made); return; } S.fix = { name, ...r }; if (S.screen === 'work' && S.tool === 'repair') { drawMain(); drawSide(); }
}
async function count() { const d = S.doc, n = S.round; let r; try { r = await call('marks', { id: d.id }); } catch (e) { return; } if (n === S.round && S.tool === 'flatten') { S.marks = r; drawSide(); } }
function begin() { if (S.screen !== 'work' || !S.doc) return; if (S.tool === 'compress') squeeze(); if (S.tool === 'flatten') count(); if (S.tool === 'repair' && !S.fix) mend({ id: S.doc.id }); if (DESK.includes(S.tool) || S.tool === 'info') deskBegin(); }
function goTool(id, then) { leaving(() => {
  S.tool = id; S.screen = 'work'; fresh(); if (S.spent[id] === ids(list())) emptyList(); // the last batch is already saved
  if (id === 'merge' && !S.files.length && S.doc) S.files = [S.doc];
  draw(); begin(); const a = $('.area'); if (a) a.focus({ preventScroll: true }); if (then) then();
}); }
function draw() {
  waiting = null; const t = S.set.theme; app.className = 'app ' + t; slim(); document.documentElement.style.setProperty('--z', S.set.textSize / 100);
  watch.stop(); app.style.overflow = S.screen === 'home' ? 'hidden' : '';
  if (S.screen === 'home') { app.innerHTML = '<div class="screen home">' + HOMES[t] + '</div>'; fitHome(); }
  else if (S.screen === 'settings') drawSettings();
  else drawWork();
  if (S.screen !== 'work') app.scrollTop = 0;
}

// The first page never scrolls: it keeps the columns it was designed with (1280 wide) and is made just small enough for the window.
function fitHome() {
  const s = $('.screen'), fits = (k) => { s.style.zoom = k; return app.scrollHeight <= app.clientHeight && app.scrollWidth <= app.clientWidth; };
  s.style.width = '1280px'; const grids = $$('*', s).filter((e) => getComputedStyle(e).display === 'grid').map((e) => [e, getComputedStyle(e).gridTemplateColumns.split(' ').filter((c) => c !== '0px').length]);
  s.style.width = ''; grids.forEach(([e, n]) => { e.style.gridTemplateColumns = `repeat(${n}, minmax(0, 1fr))`; }); if (fits(1)) return;
  let lo = .3, hi = 1; for (let i = 0; i < 8; i++) { const k = (lo + hi) / 2; if (fits(k)) lo = k; else hi = k; } fits(lo * .99);
}
const slim = () => app.classList.toggle('slim', innerWidth * 100 / S.set.textSize <= 980); // bigger text leaves less room, so a narrow window starts sooner
addEventListener('resize', () => { if (S.set) slim(); });
const refit = () => { if (S.screen === 'home' && S.set) draw(); };
document.fonts.addEventListener('loadingdone', refit); addEventListener('resize', refit);

// ---------- using a tool
const ICON = { up: 'M8 13V3M4 7l4-4 4 4', down: 'M8 3v10M4 9l4 4 4-4', x: 'm4 4 8 8M12 4l-8 8', plus: 'M8 3v10M3 8h10', minus: 'M3 8h10', back: 'M10 3 5 8l5 5' };
const ic = (n) => `<svg width="16" height="16" viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.6" aria-hidden="true"><path d="${ICON[n]}"/></svg>`;
const sq = (act, icon, label, extra) => `<button type="button" class="sq" data-act="${act}" aria-label="${esc(label)}" title="${esc(label)}" ${extra || ''}>${ic(icon)}</button>`;
function drawWork() {
  const here = groupOf(S.tool), pal = PALETTES[S.set.theme][here];
  const nav = GROUPS.map((g, i) => `<button type="button" class="row top" data-group="${i}" aria-expanded="${i === here}">${g[0]}</button>` + (i === here ? '<div class="sub">' + g[1].map((t) => `<button type="button" class="row" data-go="${t[0]}" ${t[0] === S.tool ? 'aria-current="page"' : ''}>${t[1]}</button>`).join('') + '</div>' : '')).join('');
  const help = TOOLS[S.tool][1];
  app.innerHTML = `<div class="work screen"><nav aria-label="Tools"><button type="button" class="row" data-act="home" style="color: var(--text); margin-bottom: 12px"><span style="margin-right: 10px; height: 16px">${ic('back')}</span>All tools</button>${nav}<button type="button" class="row top" data-act="settings" style="margin-top: 12px">Settings</button></nav>
<main><div class="bar"></div><div class="area" tabindex="-1"></div></main>
<aside aria-label="Tool options"><div class="sheet" style="color: ${pal[1]}"><div class="drop" aria-hidden="true"><div class="lay"><i style="background: ${pal[0]}"></i></div></div><div class="pin" aria-hidden="true"></div><div class="over"><svg width="42" height="42" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${ICONS[here]}"/></svg><h1>${nameOf(S.tool)}</h1><p>${help}</p></div></div><div id="side" style="display: contents"></div></aside></div>`;
  drawMain(); drawSide();
}
function drawMain() {
  const area = $('.area'), bar = $('.bar'); watch.stop();
  const back = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"');
  if (S.tool === 'merge' || S.tool === 'images') { bar.innerHTML = back; drawFiles(); return; }
  if (S.tool === 'office' || S.tool === 'web') { drawSource(back); return; }
  if (S.tool === 'repair' && S.fix) { drawStill(S.fix.made, S.fix.name); return; }
  if (!S.doc) {
    bar.innerHTML = back; const r = S.set.recent;
    area.innerHTML = `<div class="empty" style="margin-top: ${r.length ? 4 : 14}vh"><h2>Which PDF?</h2><p>Choose one, or drop it anywhere in this window.</p><button type="button" class="go" data-act="open">Choose a PDF</button>${r.length ? '<div class="recent"><h3>Opened lately</h3>' + r.slice(0, 8).map((f, i) => `<button type="button" data-recent="${i}"><b>${esc(f.name)}</b><span>${esc(f.folder)}</span></button>`).join('') + '</div>' : ''}</div>`; return;
  }
  if (S.tool === 'read') drawReader(); else if (S.tool === 'compress') drawTwin(); else if (DESK.includes(S.tool)) drawDesk(); else if (S.tool === 'compare') drawCompare(); else if (plain(S.tool)) drawStill(S.doc, S.doc.name); else drawGrid();
}
const who = (info) => `<div class="who" title="${esc(S.doc.path)}"><b>${esc(S.doc.name)}</b><span class="info">${info}</span></div>`;

// pictures are drawn only when they are near the window, and let go when they are not
const watch = {
  ob: null, on: new Set(),
  start(root, margin, show, hide) { this.stop(); this.ob = new IntersectionObserver((l) => l.forEach((e) => { if (e.isIntersecting) { if (!this.on.has(e.target)) { this.on.add(e.target); show(e.target); } } else if (this.on.delete(e.target)) hide(e.target); }), { root, rootMargin: margin }); return this.ob; },
  stop() { if (this.ob) this.ob.disconnect(); this.ob = null; this.on.clear(); }
};
const dpr = () => (window.devicePixelRatio || 1) * S.set.textSize / 100;

// ---------- reading
function drawReader() {
  const d = S.doc, bar = $('.bar'), area = $('.area');
  bar.innerHTML = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"') + who(plural(d.pages, 'page')) +
    `<div class="tools"><input class="field num" id="pageno" aria-label="Page number" inputmode="numeric" value="1"><span>of ${d.pages}</span>${sq('zoomout', 'minus', 'Smaller page')}<button type="button" class="sq" data-act="fit" id="zoom" style="width: 50px" title="Fit the page to the window">100%</button>${sq('zoomin', 'plus', 'Bigger page')}</div>
<div class="tools"><input class="field" id="find" type="search" aria-label="Search this PDF" placeholder="Search this PDF" value="${esc(find.text)}">${sq('prev', 'up', 'Earlier match')}${sq('next', 'down', 'Next match')}</div>`;
  area.innerHTML = '<div class="pages">' + Array.from({ length: d.pages }, (_, i) => `<div class="pg" data-p="${i}" role="group" aria-label="Page ${i + 1}"></div>`).join('') + '</div>';
  layout(); area.onscroll = () => { cancelAnimationFrame(area.raf); area.raf = requestAnimationFrame(whichPage); };
  $('#find').oninput = (e) => find.type(e.target.value);
  $('#find').onkeydown = (e) => { if (e.key === 'Enter') { e.preventDefault(); find.move(e.shiftKey ? -1 : 1); } if (e.key === 'Escape') { find.clear(); e.target.value = ''; } };
  $('#pageno').onchange = (e) => toPage((parseInt(e.target.value, 10) || 1) - 1); $('#pageno').onfocus = (e) => e.target.select();
  area.onwheel = (e) => { if (e.ctrlKey) { e.preventDefault(); zoom(e.deltaY < 0 ? 1.1 : 1 / 1.1); } };
}
function layout() {
  const area = $('.area'), d = S.doc, w = Math.max(260, Math.min(area.clientWidth - 48, 920)); let widest = 0;
  for (let i = 0; i < d.pages; i++) widest = Math.max(widest, Math.min(d.sizes[i * 2], 1000));
  $$('.pg').forEach((el, i) => { const W = Math.round(w * S.zoom * Math.min(1, d.sizes[i * 2] / widest)); el.style.width = W + 'px'; el.style.height = Math.round(W * d.sizes[i * 2 + 1] / d.sizes[i * 2]) + 'px'; el.innerHTML = ''; });
  const ob = watch.start(area, '900px 0px', showPage, (el) => { el.innerHTML = ''; }); $$('.pg').forEach((el) => ob.observe(el));
  $('#zoom').textContent = Math.round(S.zoom * 100) + '%';
}
async function showPage(el) {
  const d = S.doc, p = +el.dataset.p, w = el.offsetWidth, h = el.offsetHeight, n = el.n = (el.n || 0) + 1;
  await new Promise((r) => setTimeout(r, 80)); if (el.n !== n || !watch.on.has(el)) return; // only scrolled past
  const img = new Image(); img.alt = ''; img.src = pageSrc(d, p, w * dpr()); el.append(img); find.paint(el, p);
  let r; try { r = await call('words', { id: d.id, page: p }); } catch (e) { return; }
  if (!watch.on.has(el) || $('.words', el) || S.doc !== d) return;
  const box = document.createElement('div'); box.className = 'words'; const html = [];
  for (const [t, x, y, bw, bh, end] of r.words) {
    const W = bw * w, H = bh * h, bare = t.trimEnd(); let st;
    if (bare.length > 1 && H > W * 1.6) { const fs = Math.max(1, W); st = `left:${(x + bw) * w}px;top:${y * h}px;font-size:${fs}px;transform:rotate(90deg) scaleX(${H / (measure(bare) * fs)})`; }
    else { const fs = Math.max(1, H); st = `left:${x * w}px;top:${y * h}px;font-size:${fs}px;transform:scaleX(${W / (measure(bare) * fs) || 1})`; }
    html.push(`<span style="${st}">${esc(t)}</span>${end ? '<br>' : ''}`);
  }
  box.innerHTML = html.join(''); el.append(box);
}
const pen = document.createElement('canvas').getContext('2d'); pen.font = '100px sans-serif'; const widths = new Map();
const measure = (t) => { let v = widths.get(t); if (v === undefined) { v = pen.measureText(t).width / 100 || .5; if (widths.size > 20000) widths.clear(); widths.set(t, v); } return v; };
function whichPage() {
  const a = $('.area'); if (!a || !$('#pageno')) return; const mid = a.scrollTop + a.clientHeight * .4; let lo = 0; const l = $$('.pg');
  let hi = l.length - 1; while (lo < hi) { const m = (lo + hi + 1) >> 1; if (l[m].offsetTop - a.offsetTop <= mid) lo = m; else hi = m - 1; }
  if (document.activeElement !== $('#pageno')) $('#pageno').value = lo + 1; return lo;
}
function toPage(p, part) {
  const a = $('.area'), el = $$('.pg')[Math.max(0, Math.min(p, S.doc.pages - 1))]; if (!el) return;
  a.scrollTop = el.offsetTop - a.offsetTop + (part === undefined ? -10 : part * el.offsetHeight - a.clientHeight * .35); $('#pageno').value = +el.dataset.p + 1;
}
function zoom(by) {
  if (S.screen !== 'work' || S.tool !== 'read' || !S.doc) return; const a = $('.area'), p = whichPage() || 0, el = $$('.pg')[p];
  const part = (a.scrollTop + a.clientHeight * .35 - (el.offsetTop - a.offsetTop)) / el.offsetHeight; S.zoom = by ? Math.max(.4, Math.min(4, S.zoom * by)) : 1; layout(); toPage(p, part);
}
const find = {
  text: '', hits: [], at: -1, run: 0, timer: 0, going: false,
  clear() { this.text = ''; this.hits = []; this.at = -1; this.run++; this.going = false; clearTimeout(this.timer); $$('.hit').forEach((h) => h.remove()); this.say(); },
  type(t) { clearTimeout(this.timer); this.timer = setTimeout(() => this.start(t), 220); },
  async start(t) {
    this.clear(); t = t.trim(); if (!t || !S.doc) return; this.text = t; const run = this.run, d = S.doc, from = whichPage() || 0; let n = 0; this.going = true; this.say();
    while (n >= 0) {
      let r; try { r = await call('find', { id: d.id, text: t, from: n }); } catch (e) { return; }
      if (run !== this.run) return; this.hits.push(...r.hits); n = r.next;
      if (r.hits.length) watch.on.forEach((el) => this.paint(el, +el.dataset.p));
      if (this.at < 0) { const i = this.hits.findIndex((h) => h.page >= from); if (i >= 0) this.go(i); }
      this.going = n >= 0; this.say();
    }
    if (this.at < 0 && this.hits.length) this.go(0);
  },
  move(s) { const t = $('#find') && $('#find').value.trim(); if (t && t !== this.text) { clearTimeout(this.timer); return this.start(t); } if (this.hits.length) this.go((this.at + s + this.hits.length) % this.hits.length); },
  go(i) { this.at = i; const h = this.hits[i]; toPage(h.page, h.boxes.length ? h.boxes[0][1] : 0); watch.on.forEach((el) => this.paint(el, +el.dataset.p)); this.say(); },
  paint(el, p) {
    if (!el.classList.contains('pg')) return; $$('.hit', el).forEach((h) => h.remove());
    this.hits.forEach((h, i) => { if (h.page === p) h.boxes.forEach((b) => { const v = document.createElement('div'); v.className = 'hit' + (i === this.at ? ' now' : ''); v.style.cssText = `left:${b[0] * 100}%;top:${b[1] * 100}%;width:${b[2] * 100}%;height:${b[3] * 100}%`; el.append(v); }); });
  },
  say() { const e = $('.bar .info'); if (e && S.doc && S.tool === 'read') e.textContent = !this.text ? plural(S.doc.pages, 'page') : this.hits.length ? `${this.at + 1} of ${this.hits.length}${this.going ? ' so far' : ''}` : this.going ? 'Searching…' : 'Not found'; }
};

// ---------- a file that is not a PDF yet
function drawSource(back) {
  const s = S.src, web = S.tool === 'web'; $('.bar').innerHTML = back;
  $('.area').innerHTML = s ? `<div class="files"><div class="file"><span class="t"><b>${esc(s.name)}</b><span>${web ? 'Saved web page' : s.app + ' file'}, ${size(s.bytes)}</span></span>${sq('nosource', 'x', 'Take out ' + s.name)}</div></div><button type="button" class="quiet" data-act="add" style="margin-top: 20px">Choose another file</button>`
    : `<div class="empty" style="margin-top: 14vh"><h2>${web ? 'Which web page?' : 'Which file?'}</h2><p>${web ? 'Choose a page you saved from your browser (HTML or MHTML), or drop it anywhere in this window.' : 'Choose a Word, Excel or PowerPoint file, or drop it anywhere in this window.'}</p><button type="button" class="go" data-act="add">Choose a file</button></div>`;
}

// ---------- before and after, for Compress
function drawTwin() {
  const d = S.doc, r = S.small[S.level], area = $('.area'), keep = $$('.half .see').map((e) => [e.scrollLeft, e.scrollTop])[0];
  $('.bar').innerHTML = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"') + who(plural(d.pages, 'page')) +
    `<div class="tools"><button type="button" class="quiet" data-act="pagedown" ${S.look ? '' : 'disabled'}>Earlier page</button><span style="padding: 0 12px">Page ${S.look + 1} of ${d.pages}</span><button type="button" class="quiet" data-act="pageup" ${S.look < d.pages - 1 ? '' : 'disabled'}>Next page</button></div><div class="tools">${sq('zoomout', 'minus', 'Look from further away', S.peek > 1 ? '' : 'disabled')}${sq('zoomin', 'plus', 'Look closer', S.peek < 6 ? '' : 'disabled')}</div>`;
  const half = (title, doc, note) => `<div class="half"><h2>${title}</h2><div class="see" tabindex="0" aria-label="${title}">${doc ? '<div class="pg"></div>' : `<p class="note">${note}</p>`}</div></div>`;
  area.innerHTML = '<div class="twin">' + half('Now, ' + size(d.bytes), d) + half(r && r.made ? 'After, ' + size(r.bytes) : 'After', r && r.made, r && r.error ? '' : 'Working on it…') + '</div>';
  const sees = $$('.half .see'), w = Math.max(120, (sees[0].clientWidth - 4) * S.peek), h = w * d.sizes[S.look * 2 + 1] / d.sizes[S.look * 2]; let lead = null;
  sees.forEach((s, i) => {
    const p = $('.pg', s); if (p) { p.style.width = Math.round(w) + 'px'; p.style.height = Math.round(h) + 'px'; const m = new Image(); m.alt = (i ? 'The smaller copy' : 'The original') + ', page ' + (S.look + 1); m.src = pageSrc(i ? r.made : d, S.look, Math.min(4000, w * dpr())); p.append(m); if (keep) { s.scrollLeft = keep[0]; s.scrollTop = keep[1]; } }
    s.onpointerenter = s.onfocus = () => { lead = s; }; s.onscroll = () => { if (lead && lead !== s) return; const o = sees[1 - i]; o.scrollLeft = s.scrollLeft; o.scrollTop = s.scrollTop; };
  });
}
function peek(by) { S.peek = Math.max(1, Math.min(6, S.peek * by)); drawTwin(); }

// ---------- pages to look at only
function drawStill(d, name) {
  const area = $('.area'); $('.bar').innerHTML = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"') + `<div class="who"><b>${esc(name)}</b><span class="info">${d ? plural(d.pages, 'page') : ''}</span></div>`;
  if (!d) { area.innerHTML = `<div class="empty" style="margin-top: 14vh"><h2>${S.fix && S.fix.error ? 'That didn’t work' : 'Reading what’s left…'}</h2><p>${S.fix && S.fix.error ? esc(S.fix.error) : 'A big file can take a minute.'}</p></div>`; return; }
  area.innerHTML = '<div class="grid">' + Array.from({ length: d.pages }, (_, i) => { const w = d.sizes[i * 2], h = d.sizes[i * 2 + 1], k = Math.min(94 / Math.min(w, h), 124 / Math.max(w, h)); return `<div class="cell" data-n="${i + 1}"><div class="thumb"><span style="width: ${Math.round(w * k)}px; height: ${Math.round(h * k)}px"></span></div><span class="n">${i + 1}</span></div>`; }).join('') + '</div>';
  const ob = watch.start(area, '500px 0px', (el) => { const s = $('.thumb span', el), i = new Image(); i.alt = 'Page ' + el.dataset.n; i.src = pageSrc(d, el.dataset.n - 1, s.offsetWidth * dpr() * 1.25); s.append(i); }, (el) => { $('.thumb span', el).innerHTML = ''; }); $$('.cell').forEach((c) => ob.observe(c));
}

// ---------- choosing pages
function drawGrid() {
  const d = S.doc, area = $('.area');
  $('.bar').innerHTML = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"') + who('') + (S.tool === 'split' && S.split !== 'after' ? '' : S.tool === 'order' ? '<button type="button" class="quiet" data-act="reset">Put them back</button>' : '<button type="button" class="quiet" data-act="all"></button>');
  area.innerHTML = '<div class="grid">' + S.order.map((n) => {
    const w = d.sizes[n * 2 - 2], h = d.sizes[n * 2 - 1], k = Math.min(94 / Math.min(w, h), 124 / Math.max(w, h));
    return `<div class="cell" data-n="${n}"><button type="button" class="thumb" data-n="${n}" aria-label="Page ${n}" ${S.tool === 'order' ? 'draggable="true"' : ''}><span style="width: ${Math.round(w * k)}px; height: ${Math.round(h * k)}px"></span></button><span class="n">${n}</span></div>`;
  }).join('') + '</div>';
  const ob = watch.start(area, '500px 0px', (el) => { const s = $('span', el), i = new Image(); i.alt = ''; i.draggable = false; i.src = pageSrc(d, el.dataset.n - 1, s.offsetWidth * dpr() * 1.25); s.append(i); }, (el) => { $('.thumb span', el).innerHTML = ''; });
  $$('.cell').forEach((c) => ob.observe(c)); mark();
}
function cuts() { // where a split happens: page numbers that end a file
  const n = S.doc.pages, c = new Set(); if (S.split === 'each') for (let i = 1; i < n; i++) c.add(i);
  if (S.split === 'every') for (let i = S.every; i < n; i += S.every) c.add(i); if (S.split === 'after') S.sel.forEach((p) => { if (p < n) c.add(p); }); return c;
}
function mark() {
  const c = S.tool === 'split' ? cuts() : null;
  $$('.cell').forEach((el) => {
    const n = +el.dataset.n, on = S.sel.has(n) && !(S.tool === 'split' && S.split !== 'after'); el.classList.toggle('on', on); el.classList.toggle('gone', S.tool === 'remove' && on); el.classList.toggle('cut', !!c && c.has(n));
    $('.thumb', el).setAttribute('aria-pressed', on); $('.thumb span', el).style.transform = S.turns[n] ? `rotate(${S.turns[n]}deg)` : '';
  });
  const i = $('.bar .info'), k = S.tool === 'split' && S.split !== 'after' ? 0 : S.sel.size; if (i) i.textContent = plural(S.doc.pages, 'page') + (k ? ', ' + k + ' chosen' : '');
  const b = $('.bar [data-act=all]'); if (b) b.textContent = S.sel.size === S.doc.pages ? 'Clear choice' : 'Choose all';
}
const listed = () => { const a = [...S.sel].sort((x, y) => x - y), o = []; for (let i = 0; i < a.length;) { let j = i; while (a[j + 1] === a[j] + 1) j++; o.push(j > i ? a[i] + '-' + a[j] : a[i]); i = j + 1; } return o.join(', '); };
function parse(t) {
  t = t.replace(/\s*[-–]\s*/g, '-');
  const out = new Set(), n = S.doc.pages; for (const p of t.split(/[,;\s]+(?![-–])/).filter(Boolean)) { const m = p.replace(/\s/g, '').match(/^(\d+)(?:[-–](\d*))?$/); if (!m) return null; let a = +m[1], b = m[2] === undefined ? a : m[2] === '' ? n : +m[2]; if (a > b) [a, b] = [b, a]; if (a < 1 || b > n) return null; for (let i = a; i <= b; i++) out.add(i); } return out;
}
const wrong = () => !!S.typed && !parse(S.typed); // page numbers that can’t be used
function changed(keepTyped) { if (S.tool !== 'rotate' && S.tool !== 'order') S.done = null; S.warn = ''; if (!keepTyped) S.typed = listed(); mark(); drawSide(keepTyped); }

// ---------- merging
function drawFiles() {
  const a = $('.area'), pics = S.tool === 'images', l = list(), n = l.reduce((t, f) => t + f.pages, 0);
  $('.bar').innerHTML = sq('home', 'back', 'All tools').replace('class="sq"', 'class="sq back"') + `<div class="who"><b>${pics ? 'Your pictures' : 'Your files'}</b><span class="info">${l.length ? plural(l.length, pics ? 'picture' : 'file') + (pics && n === l.length ? '' : ', ' + plural(n, 'page')) : ''}</span></div>`;
  if (!l.length && pics) { a.innerHTML = '<div class="empty" style="margin-top: 14vh"><h2>Which pictures?</h2><p>Choose JPG, PNG, BMP, GIF or TIFF files, or drop them anywhere in this window.</p><button type="button" class="go" data-act="add">Choose pictures</button></div>'; return; }
  if (!l.length) { a.innerHTML = '<div class="empty" style="margin-top: 14vh"><h2>Which PDFs?</h2><p>Choose two or more, or drop them anywhere in this window.</p><button type="button" class="go" data-act="add">Choose PDFs</button></div>'; return; }
  a.innerHTML = '<div class="files">' + l.map((f, i) => `<div class="file" draggable="true" data-i="${i}"><span class="face"><img alt="" draggable="false" src="${pics ? `/picture/${f.id}/${Math.round(70 * dpr())}` : pageSrc(f, 0, 44 * dpr() * 1.25)}"></span><span class="t"><b>${esc(f.name)}</b><span>${pics && f.pages === 1 ? f.w + ' by ' + f.h : plural(f.pages, 'page')}, ${size(f.bytes)}</span></span>${sq('up', 'up', 'Move ' + f.name + ' up', `data-i="${i}" ${i ? '' : 'disabled'}`)}${sq('down', 'down', 'Move ' + f.name + ' down', `data-i="${i}" ${i < l.length - 1 ? '' : 'disabled'}`)}${sq('out', 'x', 'Take out ' + f.name, `data-i="${i}"`)}</div>`).join('') + '</div><button type="button" class="quiet" data-act="add" style="margin-top: 20px">' + (pics ? 'Add more pictures' : 'Add more files') + '</button>';
}

// ---------- the panel on the right
function plan() { // what the big button would do, or why it can't yet
  const t = S.tool, n = S.sel.size; if (t === 'merge') return S.files.length < 2 ? ['Add at least two files'] : [`Merge ${S.files.length} files`, 1];
  if (t === 'office' || t === 'web') return !S.src ? ['Choose a file first'] : !S.src.ready ? [S.src.app + ' isn’t on this PC'] : ['Make the PDF', 1];
  if (t === 'images') return S.pics.length ? ['Make the PDF', 1] : ['Add a picture first'];
  if (t === 'repair') return !S.fix || S.fix.error ? null : !S.fix.made ? ['Reading…'] : [S.fix.faults ? 'Save the repaired PDF' : 'Save a fresh copy', 1];
  if (t === 'read' || t === 'compare' || !S.doc) return null;
  if (wrong()) return ['Choose pages first'];
  if (t === 'scan') return ['Read the pages', 1];
  if (t === 'compress') { const r = S.small[S.level]; return !r ? ['Working out the size…'] : r.error ? null : r.bytes > r.was * .97 ? ['Nothing to gain'] : ['Save the smaller PDF', 1]; }
  if (t === 'flatten') return !S.marks ? ['Looking…'] : S.marks.boxes + S.marks.notes ? ['Flatten', 1] : ['Nothing to flatten'];
  if (t === 'lock') return !S.word ? ['Type a password'] : S.word !== S.word2 ? [S.word2 ? 'The two are different' : 'Type it again'] : ['Lock it', 1];
  if (t === 'unlock') return S.doc.word ? ['Save without the password', 1] : ['It has no password'];
  const desk = deskPlan(); if (desk) return desk;
  if (MAKES[t]) return ['Make the ' + MAKES[t], 1];
  if (t === 'img') return ['Make ' + plural(n || S.doc.pages, 'picture'), 1];
  if (t === 'remove') return !n ? ['Choose pages first'] : n === S.doc.pages ? ['Keep at least one page'] : ['Remove ' + plural(n, 'page'), 1];
  if (t === 'extract') return !n ? ['Choose pages first'] : ['Extract ' + plural(n, 'page'), 1];
  if (t === 'split') { const c = cuts().size; return S.doc.pages < 2 ? ['It has only one page'] : !c ? [S.split === 'after' ? 'Choose pages first' : 'That makes only one file'] : [`Split into ${c + 1} files`, 1]; }
  if (t === 'order') return S.order.every((x, i) => x === i + 1) ? ['Move a page first'] : ['Save new order', 1];
  if (t === 'rotate') return Object.values(S.turns).every((x) => x % 360 === 0) ? ['Turn a page first'] : ['Save rotation', 1];
}
function drawSide(keep) {
  const side = $('#side'), t = S.tool, g = plan(); if (!side) return; let h = '';
  if (keep && $('#typed')) { const b = $('#go'); if (b && g) { b.textContent = g[0]; b.disabled = !g[1]; } const w = $('#warn'); w.textContent = S.warn; const dn = $('#result'); if (dn) dn.remove(); return; }
  if (S.doc && t === 'rotate') h += '<div class="pair"><button type="button" class="quiet" data-act="left">Turn left</button><button type="button" class="quiet" data-act="right">Turn right</button></div>';
  if (S.doc && t === 'order') h += '<div class="pair"><button type="button" class="quiet" data-act="earlier">Earlier</button><button type="button" class="quiet" data-act="later">Later</button></div>';
  if (S.doc && t === 'split') h += `<fieldset><legend>Where to split</legend>${[['each', 'Every page'], ['every', 'Every few pages'], ['after', 'After the pages I click']].map(([v, l]) => `<label class="opt"><input type="radio" name="split" value="${v}" ${S.split === v ? 'checked' : ''}><span>${l}</span></label>`).join('')}</fieldset>` + (S.split === 'every' ? `<label class="stack"><span>Pages in each file</span><input class="field" id="every" type="number" min="1" max="${S.doc.pages}" value="${S.every}"></label>` : '');
  const radios = (key, title, l) => `<fieldset><legend>${title}</legend>${l.map(([v, a, b]) => `<label class="opt"><input type="radio" name="${key}" data-pick="${key}" value="${v}" ${String(S[key]) === String(v) ? 'checked' : ''}><span>${a}${b ? `<br><span style="color: var(--soft)">${b}</span>` : ''}</span></label>`).join('')}</fieldset>`;
  h += deskSide(); if (t === 'compare' && S.doc) h += compareSide();
  if (t === 'scan' && S.doc) h += '<p class="note">Reads English. The pages look the same afterwards. Clear print is read best, and handwriting mostly can’t be read. It takes a second or so for each page.</p>';
  if (t === 'office') h += S.src && !S.src.ready ? `<p class="note">Only Microsoft ${S.src.app} can turn this file into a PDF properly, and it isn’t on this PC. Every other tool in Stook works without Office.</p>` : `<p class="note">This is the only tool that uses Microsoft Office. ${S.src ? S.src.app : 'Office'} works out of sight on a copy of your file. It may contact Microsoft by itself, as it does when you open it. Stook stays offline.</p>`;
  if (t === 'web') h += '<p class="note">Pictures the page would fetch from the internet are left out, because Stook stays offline.</p>';
  if (t === 'word' && S.doc) h += '<p class="note">Drawings and charts are left out, and complicated pages may move around a little. A scanned page comes in as a picture.</p>';
  if (t === 'ppt' && S.doc) h += '<p class="note">The words on the slides can’t be edited.</p>';
  if (S.doc && S.doc.word && (MAKES[t] || t === 'img' || t === 'black')) h += '<p class="note">The new file won’t have a password.</p>';
  if (t === 'images') h += radios('page', 'Page size', [['a4', 'A4', 'Each picture fits on an A4 page'], ['fit', 'Same as the picture']]);
  if (S.doc && t === 'img') h += radios('kind', 'Kind of picture', [['png', 'PNG', 'Sharpest, bigger files'], ['jpg', 'JPG', 'Smaller files']]) + radios('dpi', 'Detail', [[150, 'Normal', 'Good on a screen'], [300, 'High', 'Good for printing']]);
  if (S.doc && t === 'compress') { const r = S.small[S.level]; h += radios('level', 'How much', [['light', 'Light', 'Best looking'], ['medium', 'Medium'], ['strong', 'Strong', 'Smallest, photos look softer']]) + `<div class="sum" role="status">${!r ? '<b>…</b><span>Working out the new size</span>' : r.error ? '' : r.bytes > r.was * .97 ? `<b>${size(r.was)}</b><span>It’s already about as small as it can be.</span>` : `<b>${size(r.bytes)}</b><span>Down from ${size(r.was)}, ${Math.round(100 - r.bytes / r.was * 100)}% smaller</span>`}</div>` + (r && r.error ? `<p class="warn" role="alert">${esc(r.error)}</p>` : ''); }
  if (t === 'repair' && S.fix && S.fix.made) h += S.fix.faults ? `<p class="note" role="status">Stook found damage and rebuilt the file. ${plural(S.fix.made.pages, 'page')} could be read. Look through ${S.fix.made.pages > 1 ? 'them' : 'it'} before you count on the new file.</p>` : '<p class="note" role="status">Stook found no damage in this PDF.</p>';
  if (S.doc && t === 'flatten' && S.marks) { const m = S.marks, w = [m.boxes && plural(m.boxes, 'form box').replace('boxs', 'boxes'), m.notes && plural(m.notes, 'note')].filter(Boolean); h += `<p class="note" role="status">${w.length ? 'Found ' + w.join(' and ') + '. Keep the original if you may need to change them later.' : 'This PDF has no form boxes or notes.'}</p>`; }
  if (S.doc && t === 'lock' && !S.done) h += `${S.doc.word ? '<p class="note">It already has a password. The new one takes its place.</p>' : ''}<label class="stack"><span>Password</span><input class="field" id="word" type="password" autocomplete="new-password" value="${esc(S.word)}"></label><label class="stack"><span>The same again</span><input class="field" id="word2" type="password" autocomplete="new-password" value="${esc(S.word2)}"></label><label class="opt"><input type="checkbox" id="showword"><span>Show what I type</span></label><p class="note">Keep it somewhere safe. If you forget it, Stook can’t open the file either.</p>`;
  if (S.doc && t === 'unlock' && !S.doc.word) h += '<p class="note">This PDF opens without a password.</p>';
  if (S.doc && S.doc.word && ['compress', 'flatten', 'add', 'sign', 'numbers', 'mark', 'crop', 'info', 'form', 'cert', 'scan'].includes(t)) h += '<p class="note">The new file keeps its password.</p>';
  if (S.doc && (t === 'remove' || t === 'extract' || t === 'rotate' || t === 'img' || t === 'split' && S.split === 'after')) h += `<label class="stack"><span>Or type page numbers</span><input class="field" id="typed" placeholder="1-3, 8" autocomplete="off" value="${esc(S.typed)}"></label>`;
  if (S.doc && S.doc.locked && (t === 'extract' || t === 'split') || t === 'merge' && S.files.some((f) => f.locked)) h += '<p class="note">One of these PDFs is locked. The new file won’t be.</p>';
  if (t === 'merge' ? S.files.some((f) => f.signed) : S.doc && S.doc.signed && !['read', 'img'].includes(t) && !noPdf(t) && !MAKES[t]) h += '<p class="note">This PDF is digitally signed. The new file won’t count as signed.</p>';
  if (t === 'merge' ? S.files.some((f) => f.attached) : S.doc && S.doc.attached && ['extract', 'split', 'black'].includes(t)) h += '<p class="note">Files attached to this PDF won’t be in the new one.</p>';
  h += `<p class="warn" id="warn" role="alert">${esc(S.warn || E.error)}</p>`;
  if (g && S.done === null) h += `<button type="button" class="go" id="go" data-act="run" ${g[1] ? '' : 'disabled'}>${g[0]}</button>`;
  if (S.done) { const r = S.done; h += `<div id="result" style="display: flex; flex-direction: column; gap: 12px"><div class="done" role="status"><b>${r.files > 1 ? plural(r.files, t === 'img' ? 'new picture' : 'new file') : 'Saved'}</b><span>${esc(r.name)}${r.files > 1 ? '' : ', ' + size(r.bytes)}</span>${r.note ? `<span>${esc(r.note)}</span>` : ''}<span style="color: var(--soft)">In ${esc(r.folder)}</span></div><button type="button" class="quiet" data-act="reveal">Show it in its folder</button>${r.files > 1 || t === 'img' || MAKES[t] ? '' : '<button type="button" class="quiet" data-act="openresult">Open it here</button>'}<button type="button" class="quiet" data-act="again">Do another</button></div>`; }
  if ((S.doc || S.fix) && t !== 'merge' && !noPdf(t)) h += '<button type="button" class="quiet" data-act="open">Open a different PDF</button>';
  side.innerHTML = h; if (!S.warn && !E.error) $('#warn').hidden = true;
}
// The open PDF was just saved over, so the one on screen is opened again as it is now.
async function renew(path, word) {
  const d = S.doc; if (!d || d.path.toLowerCase() !== path.toLowerCase()) return false; const now = await openPath(path, false, word === undefined ? d.key : word); if (!now) return false;
  const look = S.look, spent = S.spent.merge === ids(S.files); S.doc = now; S.files = S.files.map((f) => f === d ? now : f); if (spent) S.spent.merge = ids(S.files); drop(d); forget(); fresh(); S.look = look; return true;
}
// While it saves, nothing can be typed that the new file would miss. Reading a scan takes long and has nothing to type, so its pages can still be scrolled.
async function run() {
  const g = plan(); if (!g || !g[1] || S.busy || S.done) return; S.busy = true; S.warn = '';
  if (S.tool === 'cert' && !E.cert.until) { await card(); if (!E.cert.until || E.cert.old) { S.busy = false; return; } } // one that has run out is shown before it can be used
  const back = place(), b = $('#go'); if (b) { b.disabled = true; b.textContent = 'Working…'; }
  const t = S.tool, d = S.doc, q = { op: t }; const all = S.order;
  if (t === 'merge' || t === 'images') q.ids = list().map((f) => f.id); else if (t === 'compress') q.id = S.small[S.level].made.id; else if (t === 'repair') q.id = S.fix.made.id; else if (t === 'office' || t === 'web') q.path = S.src.path; else q.id = d.id;
  deskSend(q); if (t === 'images') q.page = S.page; if (t === 'lock') q.password = S.word; if (t === 'img') { q.pages = S.sel.size ? all.filter((p) => S.sel.has(p)) : all; q.kind = S.kind; q.dpi = +S.dpi; }
  if (t === 'remove') q.pages = all.filter((p) => !S.sel.has(p)); if (t === 'extract') q.pages = all.filter((p) => S.sel.has(p)); if (t === 'order') q.pages = all;
  if (t === 'rotate') { q.pages = all; q.turns = all.map((p) => S.turns[p] || 0); }
  if (t === 'split') { const c = cuts(); q.groups = [[]]; all.forEach((p) => { q.groups[q.groups.length - 1].push(p); if (c.has(p)) q.groups.push([]); }); }
  let again = false; app.inert = t !== 'scan'; if (t === 'scan') scanning(true); try { const r = await call('run', q); if (!r.cancelled) { again = await renew(r.path, t === 'lock' ? S.word : undefined); S.done = r; if (t === 'merge' || t === 'images') S.spent[t] = ids(list()); S.word = S.word2 = E.word = ''; } } catch (e) { S.warn = e.message; } finally { S.busy = app.inert = false; scanning(false); }
  if (again) { drawMain(); begin(); } if (S.screen === 'work' && S.tool === t) { drawSide(); if (S.done) { const x = $('[data-act=reveal]'); if (x) x.focus(); } else back(); }
}

// ---------- settings
const opts = (key, list) => list.map(([v, l, n]) => `<label class="opt"><input type="radio" name="${key}" data-set="${key}" value="${v}" ${String(S.set[key]) === String(v) ? 'checked' : ''}><span>${l}${n ? `<br><span style="color: var(--soft)">${n}</span>` : ''}</span></label>`).join('');
const keyFor = (k) => S.set.keys[k] || KEYS[k][1];
function drawSettings() {
  const s = S.set, y = new Date(), date = `${y.getFullYear()}-${String(y.getMonth() + 1).padStart(2, '0')}-${String(y.getDate()).padStart(2, '0')}`;
  const looks = LOOKS.map((l) => `<button type="button" class="pick" data-look="${l[0]}" aria-pressed="${l[0] === s.theme}"><span class="chip" style="background: ${l[2]}"><span style="left: 7%; top: 44%; width: 30%; height: 44%; background: ${l[3]}"></span><span style="left: 37%; top: 50%; width: 27%; height: 38%; background: ${l[4]}"></span><span style="left: 66%; top: 42%; width: 28%; height: 46%; background: ${l[5]}"></span><span style="left: 7%; top: 9%; font-family: ${esc(l[7])}; font-size: 22px; line-height: 28px; font-weight: ${l[8]}; color: ${l[6]}">Stook</span></span><span style="display: flex; justify-content: space-between; gap: 8px; font-weight: 600"><span>${l[1]}</span><span style="color: var(--on)">${l[0] === s.theme ? 'In use' : ''}</span></span></button>`).join('');
  const part = (h, p, body) => `<section class="part"><div><h2>${h}</h2><p>${p}</p></div><div class="side">${body}</div></section>`;
  const fs = (label, inner) => `<fieldset aria-label="${label}">${inner}</fieldset>`;
  app.innerHTML = `<div class="screen"><div class="set"><button type="button" class="quiet" data-act="leave">Back</button><h1>Settings</h1><p style="margin: 0; color: var(--soft)">Every change is kept straight away.</p><div class="looks">${looks}</div>` +
    part('Text size', 'Makes everything in Stook bigger or smaller. PDF pages have their own zoom.', fs('Text size', opts('textSize', [[90, 'Small'], [100, 'Normal'], [115, 'Large'], [130, 'Very large']]))) +
    part('Where files are saved', 'With one folder for everything, Stook saves there without asking.', fs('Where files are saved', opts('saveMode', [['ask', 'Ask me each time'], ['folder', 'Always use one folder']])) + (s.folder ? `<span class="path">${esc(s.folder)}</span>` : '') + `<button type="button" class="quiet" data-act="folder">${s.folder ? 'Choose another folder' : 'Choose a folder'}</button>`) +
    part('Names of new files', 'You can still change the name when Stook asks where to save.', fs('Names of new files', opts('naming', [['words', 'Say what was done', 'Report, pages removed.pdf'], ['number', 'Add a number', 'Report (2).pdf'], ['date', 'Add the date', `Report ${date}.pdf`]]))) +
    part('Original files', 'When this is on, Stook refuses to save over the PDF you opened.', `<label class="opt"><input type="checkbox" data-set="protect" ${s.protect ? 'checked' : ''}><span>Never overwrite originals</span></label>`) +
    part('Compression', 'Compress starts with this. You can still change it for each file.', fs('Compression', opts('compression', [['light', 'Light', 'Best looking, least smaller'], ['medium', 'Medium'], ['strong', 'Strong', 'Smallest file, photos look softer']]))) +
    part('Recent files', 'Only the names and places are kept, on this laptop.', s.recent.length ? `<span>${plural(s.recent.length, 'file')} in the list</span><button type="button" class="quiet" data-act="forget">Clear the list</button>` : '<span>The list is empty.</span>') +
    part('Keyboard shortcuts', 'Click one, then press the keys you want.', `<table class="keys">${Object.keys(KEYS).map((k) => `<tr><td>${KEYS[k][0]}</td><td><button type="button" class="quiet key" data-key="${k}">${esc(keyFor(k))}</button></td></tr>`).join('')}</table><p class="warn" id="keywarn" role="alert"></p><button type="button" class="quiet" data-act="resetkeys">Put the usual keys back</button>`) +
    part('Open PDFs with Stook', 'Windows makes you choose this yourself. Stook adds itself to the list, then opens the right page in Windows’ settings.', `<span id="isdef">${S.isDefault ? 'PDFs open in Stook now.' : S.isDefault === false ? 'PDFs open in another app now.' : ''}</span><button type="button" class="quiet" data-act="default" ${S.isDefault ? '' : 'data-on="1"'}>${S.isDefault ? 'Stop using Stook for PDFs' : 'Use Stook for PDFs'}</button>${S.listed && !S.isDefault ? '<button type="button" class="quiet" data-act="default">Take Stook off the list</button>' : ''}`) +
    part('The cross button', 'When this is on, the cross sends Stook to the tray by the clock. When it is off, the cross closes it fully.', `<label class="opt"><input type="checkbox" data-set="tray" ${s.tray ? 'checked' : ''}><span>Keep Stook in the tray when I click the cross</span></label>`) + '</div></div>';
}
const askDefault = () => call('default', {}).then((r) => { if (r.isDefault !== S.isDefault || r.listed !== S.listed) { S.isDefault = r.isDefault; S.listed = r.listed; if (S.screen === 'settings' && !waiting) keepPlace(drawSettings); } }).catch(() => {});
addEventListener('focus', () => { if (S.screen === 'settings') askDefault(); }); // back from Windows' own settings
// Remembers which control has the focus, and gives back the way to return to it, also when it has been drawn again.
function place() {
  const a = document.activeElement, k = a && ['set', 'pick', 'e', 'key', 'look', 'act'].find((x) => a.dataset[x] !== undefined), q = a && (a.id ? '#' + a.id : k && `[data-${k}="${a.dataset[k]}"]` + (a.type === 'radio' ? `[value="${a.value}"]` : '')), at = a && a.selectionStart;
  return () => {
    const same = a && a.isConnected, b = same ? a : q && $(q); if (!b || b === document.activeElement) return; if (same) return b.focus({ preventScroll: true });
    if (b.type === 'number') { const v = b.value; b.value = ''; b.value = v; } // a number box has no other way to put the caret at its end
    b.focus({ preventScroll: true }); try { b.setSelectionRange(at, at); } catch (e) { }
  };
}
const stay = (f) => { const back = place(); f(); back(); }; // draws again and leaves the focus on the same control
const undone = () => { if (S.done) { S.done = null; stay(drawSide); } }; // something changed after saving, so the big button comes back
const keepPlace = (f) => { const y = app.scrollTop; stay(f); app.scrollTop = y; };
async function change(o) { try { S.set = await call('settings', o); } catch (e) { return tell('That wasn’t kept', e.message); } if (S.screen === 'settings') keepPlace(draw); }
let waiting = null;
function combo(e) {
  if (['Control', 'Shift', 'Alt', 'Meta'].includes(e.key)) return null; let k = e.key; if (k === ' ') k = 'Space'; if (k === '+') k = '='; if (k.length === 1) k = k.toUpperCase();
  return (e.ctrlKey ? 'Ctrl+' : '') + (e.altKey ? 'Alt+' : '') + (e.shiftKey && !(e.key === '+') ? 'Shift+' : '') + k;
}
function setKey(e) {
  e.preventDefault(); e.stopPropagation(); if (e.key === 'Escape') { waiting = null; return keepPlace(drawSettings); } const c = combo(e); if (!c) return;
  const say = (t) => { $('#keywarn').textContent = t; };
  if (!/^(Ctrl|Alt)\+/.test(c) && !/^(Shift\+)?F\d+$/.test(c)) return say('Use Ctrl or Alt with another key, or one of the F keys.');
  if (/^Ctrl\+[CVXAZ]$/.test(c) || c === 'Alt+F4') return say(c + ' already does something in every program. Try another.');
  const used = Object.keys(KEYS).find((k) => k !== waiting && keyFor(k) === c); if (used) return say(`${c} is already used for “${KEYS[used][0]}”.`);
  const keys = { ...S.set.keys, [waiting]: c }; waiting = null; change({ keys });
}

// ---------- clicks, keys and drops
const ACT = {
  open: () => { if (S.screen !== 'work' && S.set.recent.length) return leaving(() => { if (S.doc) { const o = S.doc; S.doc = null; drop(o); } S.tool = 'read'; S.screen = 'work'; fresh(); draw(); }); pick(false, undefined, true); },
  nosource: () => { S.src = null; fresh(); draw(); }, add: () => S.tool === 'office' || S.tool === 'web' ? pick(false, S.tool) : S.tool === 'images' ? pick(true, 'pictures') : pick(true), pageup: () => { S.look++; drawTwin(); }, pagedown: () => { S.look--; drawTwin(); }, home: () => leaving(() => { fresh(); S.screen = 'home'; draw(); }), settings: () => { if (S.screen !== 'settings') S.back = S.screen; S.screen = 'settings'; draw(); askDefault(); }, leave: () => { S.screen = S.back; draw(); begin(); },
  zoomin: () => S.screen === 'work' && S.tool === 'compress' && S.doc ? peek(1.5) : zoom(1.2), zoomout: () => S.screen === 'work' && S.tool === 'compress' && S.doc ? peek(1 / 1.5) : zoom(1 / 1.2), fit: () => zoom(0), next: () => find.move(1), prev: () => find.move(-1),
  find: () => { const go = () => { $('#find').focus(); $('#find').select(); }; if (S.doc) S.screen !== 'work' || S.tool !== 'read' ? goTool('read', go) : go(); }, save: () => { if (S.screen === 'work') run(); }, run,
  all: () => { S.sel = S.sel.size === S.doc.pages ? new Set() : new Set(S.order); changed(); },
  reset: () => { fresh(); drawMain(); drawSide(); }, again: () => { fresh(); if (S.tool === 'office' || S.tool === 'web') { S.src = null; return draw(); } if (S.tool === 'images' || S.tool === 'merge') emptyList(); drawMain(); drawSide(); begin(); },
  left: () => turn(-90), right: () => turn(90), earlier: () => shift(-1), later: () => shift(1),
  up: (b) => swap(+b.dataset.i, -1), down: (b) => swap(+b.dataset.i, 1), out: (b) => { const [d] = list().splice(+b.dataset.i, 1); if (S.tool === 'images') call('picture/close', { id: d.id }); else drop(d); S.done = null; drawFiles(); drawSide(); },
  reveal: () => call('reveal', { path: S.done.path }), openresult: () => hold(async () => { const d = await openPath(S.done.path); if (d) { S.tool = 'read'; show(d); } }),
  folder: async () => { S.set = await call('folder'); keepPlace(draw); }, forget: async () => { S.set = await call('recent/clear'); keepPlace(draw); }, resetkeys: () => change({ keys: {} }),
  default: async (b) => { const r = await call('default', { on: b.dataset.on === '1' }); S.isDefault = r.isDefault; S.listed = r.listed; keepPlace(draw); }
};
function turn(by) { if (wrong()) return; const l = S.sel.size ? [...S.sel] : S.order; l.forEach((p) => { S.turns[p] = (S.turns[p] || 0) + by; }); S.done = null; mark(); drawSide(); }
function moveTo(n, to) { const i = S.order.indexOf(n); if (i < 0) return; S.order.splice(i, 1); if (to > i) to--; S.order.splice(to, 0, n); const g = $('.grid'), el = $(`.cell[data-n="${n}"]`); el.remove(); g.insertBefore(el, g.children[to] || null); S.done = null; drawSide(); el.scrollIntoView({ block: 'nearest' }); }
function shift(s) { const n = [...S.sel][0]; if (!n) return; const i = S.order.indexOf(n), j = i + s; if (j < 0 || j >= S.order.length) return; moveTo(n, s > 0 ? j + 1 : j); }
function swap(i, s) { const j = i + s, l = list(); if (j < 0 || j >= l.length) return; [l[i], l[j]] = [l[j], l[i]]; S.done = null; drawFiles(); drawSide(); }

document.addEventListener('click', (e) => {
  const b = e.target.closest('button'); if (!b || b.disabled || S.busy && !b.closest('dialog')) return; const d = b.dataset;
  if (d.go) return goTool(d.go); if (d.group) { const g = GROUPS[+d.group][1]; return goTool(g[0][0]); }
  if (d.recent) return take([S.set.recent[+d.recent].path]);
  if (d.look) { return change({ theme: d.look }); }
  if (d.key) { waiting = d.key; $$('.key').forEach((k) => { k.classList.toggle('wait', k === b); k.textContent = k === b ? 'Press the keys…' : keyFor(k.dataset.key); }); return; }
  if (b.classList.contains('thumb')) {
    const n = +d.n; if (S.tool === 'split' && S.split !== 'after') { S.split = 'after'; drawMain(); }
    if (S.tool === 'order') S.sel = new Set(S.sel.has(n) ? [] : [n]);
    else if (e.shiftKey && S.last) { const on = S.sel.has(S.last); for (let i = Math.min(n, S.last); i <= Math.max(n, S.last); i++) on ? S.sel.add(i) : S.sel.delete(i); } else S.sel.has(n) ? S.sel.delete(n) : S.sel.add(n);
    S.last = n; return changed();
  }
  if (d.act && ACT[d.act]) Promise.resolve(ACT[d.act](b)).catch((x) => tell('That didn’t work', x.message));
});
document.addEventListener('change', (e) => {
  const t = e.target; if (t.dataset.set) { const k = t.dataset.set; if (k === 'saveMode' && t.value === 'folder' && !S.set.folder) return ACT.folder(); return change({ [k]: t.type === 'checkbox' ? t.checked : k === 'textSize' ? +t.value : t.value }); }
  if (t.dataset.pick) { const k = t.dataset.pick; S[k] = k === 'dpi' ? +t.value : t.value; S.done = null; S.warn = ''; if (k === 'level') { squeeze(); drawTwin(); } drawSide(); const r = $(`[data-pick="${k}"][value="${t.value}"]`); if (r) r.focus(); return; }
  if (t.id === 'showword') { $$('#word,#word2').forEach((x) => { x.type = t.checked ? 'text' : 'password'; }); return; }
  if (t.name === 'split') { S.split = t.value; S.sel = new Set(); S.typed = ''; S.done = null; S.warn = ''; drawGrid(); drawSide(); }
});
document.addEventListener('input', (e) => {
  if (e.target.id === 'word' || e.target.id === 'word2') { S[e.target.id] = e.target.value; const g = plan(), b = $('#go'); if (b) { b.textContent = g[0]; b.disabled = !g[1]; } }
  if (e.target.id === 'every') { const v = parseInt(e.target.value, 10); if (v >= 1) { S.every = v; undone(); mark(); const g = plan(), b = $('#go'); if (b) { b.textContent = g[0]; b.disabled = !g[1]; } } }
  if (e.target.id === 'typed') { S.typed = e.target.value; const p = parse(S.typed); if (S.tool !== 'rotate') S.done = null; const hadGo = !!$('#go'); if (p) { S.sel = p; S.warn = ''; } else S.warn = `Use numbers from 1 to ${S.doc.pages}, like 1-3, 8.`; mark(); $('#warn').hidden = !S.warn; $('#warn').textContent = S.warn; if (hadGo) drawSide(true); else if (!S.done) { const at = e.target.selectionStart; drawSide(); $('#typed').focus(); $('#typed').setSelectionRange(at, at); } }
});
document.addEventListener('keydown', (e) => {
  if ($('#ask').open) return; if (waiting) return setKey(e); if (e.key === 'Enter' && /^(word2?|certword)$/.test(e.target.id)) { e.preventDefault(); return run(); } const c = combo(e); if (!c) return;
  const k = Object.keys(KEYS).find((x) => keyFor(x) === c); if (k && !S.busy && !taking) { e.preventDefault(); return ACT[k](); }
  if (/^Ctrl\+(P|S|O|F|R|U|G|J|\+|-|=|0)$/.test(c) || c === 'F5') e.preventDefault();
}, true);

let held = null; // the page or file being dragged inside Stook
const outside = (e) => !held && e.dataTransfer && [...e.dataTransfer.types].includes('Files');
document.addEventListener('dragstart', (e) => { const t = e.target.closest && e.target.closest('.thumb[draggable],.file'); if (!t) { if (!String(getSelection())) e.preventDefault(); return; } held = t; e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', ' '); });
document.addEventListener('dragend', () => { held = null; $$('.here').forEach((x) => x.classList.remove('here')); });
document.addEventListener('dragover', (e) => {
  if (outside(e)) { e.preventDefault(); $('#dropping').hidden = false; return; } if (!held) return; const t = e.target.closest('.cell,.file'); $$('.here').forEach((x) => { if (x !== t) x.classList.remove('here'); }); if (t) { e.preventDefault(); t.classList.add('here'); }
});
document.addEventListener('dragleave', (e) => { if (!e.relatedTarget) $('#dropping').hidden = true; });
document.addEventListener('drop', (e) => {
  e.preventDefault(); $('#dropping').hidden = true;
  if (outside(e)) { if (shell && e.dataTransfer.files.length) shell.postMessageWithAdditionalObjects('drop', e.dataTransfer.files); return; }
  const t = held && e.target.closest('.cell,.file'); if (!t) return;
  const moved = held; held = null; // a row that is drawn again is gone from the page, so its dragend never gets here
  if (moved.classList.contains('file')) { const from = +moved.dataset.i; let to = +t.dataset.i; if (from === to) return; const [f] = list().splice(from, 1); list().splice(to, 0, f); S.done = null; drawFiles(); drawSide(); }
  else { const n = +moved.dataset.n, to = S.order.indexOf(+t.dataset.n), from = S.order.indexOf(n); if (from !== to) moveTo(n, to > from ? to + 1 : to); }
});
let inbox = [], post = 0, taking = false;
function arrive(paths) { inbox.push(...paths); clearTimeout(post); post = setTimeout(sort, 300); } // several chosen at once come one by one
async function sort() { if (S.busy || taking || $('#ask').onclose) { post = setTimeout(sort, 300); return; } const p = inbox; inbox = []; await take(p); }
function rest() { if (S.busy || taking || $('#ask').onclose || kept()) return; const d = S.doc; S.doc = null; forget(); S.tool = 'merge'; emptyList(); if (d) drop(d); S.tool = 'images'; emptyList(); S.src = null; S.tool = 'read'; S.screen = 'home'; fresh(); draw(); }
if (shell) shell.addEventListener('message', (e) => { if (e.data && e.data.rest) rest(); if (e.data && e.data.files) arrive(e.data.files); });
window.stookTake = take; // used by the tests
let wide = innerWidth; addEventListener('resize', () => { clearTimeout(window.rs); window.rs = setTimeout(() => { if (S.screen === 'work' && DESK.includes(S.tool) && S.doc) drawDesk(); if (S.screen === 'work' && S.tool === 'compare' && S.doc) drawCompare(); if (innerWidth !== wide && S.screen === 'work' && S.tool === 'compress' && S.doc) { wide = innerWidth; drawTwin(); } if (innerWidth !== wide && S.screen === 'work' && S.tool === 'read' && S.doc) { wide = innerWidth; const p = whichPage(); layout(); toPage(p || 0); } }, 150); });

call('start').then((r) => { S.set = r.settings; draw(); if (r.files.length) arrive(r.files); }).catch((e) => { document.body.textContent = 'Stook could not start. ' + e.message; });
