// Petits outils d'interface : création d'éléments, icônes, toasts, fenêtres.

/** h('div.card#id', {onclick}, enfants...) */
export function h(tag, props, ...children) {
  if (props == null || typeof props !== 'object' || props instanceof Node || Array.isArray(props)) { children.unshift(props); props = {}; }
  const m = tag.match(/^([a-z0-9-]+)?((?:[.#][\w-]+)*)$/i);
  const el = document.createElement(m[1] || 'div');
  (m[2].match(/[.#][\w-]+/g) || []).forEach(t => t[0] === '.' ? el.classList.add(t.slice(1)) : el.id = t.slice(1));
  for (const [k, v] of Object.entries(props)) {
    if (v == null || v === false) continue;
    if (k.startsWith('on')) el.addEventListener(k.slice(2).toLowerCase(), v);
    else if (k === 'style' && typeof v === 'object') Object.assign(el.style, v);
    else if (k === 'class') el.className += ' ' + v;
    else if (k === 'html') el.innerHTML = v;
    else if (k in el && k !== 'list' && typeof v !== 'string') el[k] = v;
    else el.setAttribute(k, v === true ? '' : v);
  }
  append(el, children);
  return el;
}

function append(el, kids) {
  for (const c of kids.flat(Infinity)) {
    if (c == null || c === false) continue;
    el.appendChild(c instanceof Node ? c : document.createTextNode(String(c)));
  }
}

export function clear(el, ...kids) { el.replaceChildren(); append(el, kids); return el; }

// Icônes (traits simples, 24×24)
const P = {
  home: 'M3 11.5 12 4l9 7.5M5.5 9.5V20h13V9.5M10 20v-5.5h4V20',
  box: 'M12 3 3.5 7.5v9L12 21l8.5-4.5v-9L12 3Zm0 0v18m8.5-13.5L12 12 3.5 7.5',
  library: 'M4 4h4v16H4zM10 4h4v16h-4zM16.2 4.6l3.8 1 -3.9 14.8-3.8-1',
  create: 'M12 5v14M5 12h14',
  brush: 'M18.4 3.6a2 2 0 0 1 2.8 2.8L11 16.6 7.4 13 18.4 3.6ZM7 14c-2.4 0-4 1.6-4 4v2h2c2.4 0 4-1.6 4-4',
  settings: 'M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6Zm7.4-3a7.4 7.4 0 0 0-.1-1.3l2-1.6-2-3.4-2.4 1a7.6 7.6 0 0 0-2.2-1.3L14.4 3h-4l-.4 2.4a7.6 7.6 0 0 0-2.2 1.3l-2.4-1-2 3.4 2 1.6a7.4 7.4 0 0 0 0 2.6l-2 1.6 2 3.4 2.4-1a7.6 7.6 0 0 0 2.2 1.3l.4 2.4h4l.4-2.4a7.6 7.6 0 0 0 2.2-1.3l2.4 1 2-3.4-2-1.6c.1-.4.1-.9.1-1.3Z',
  play: 'M7 4.5v15l12.5-7.5L7 4.5Z',
  user: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm-7.5 8a7.5 7.5 0 0 1 15 0',
  shirt: 'M8 3 3 6l2 4 2-1v12h10V9l2 1 2-4-5-3c-.5 1.7-2.1 3-4 3S8.5 4.7 8 3Z',
  gem: 'M6 3h12l3 6-9 12L3 9l3-6Zm-3 6h18M9 3l3 18M15 3l-3 18',
  code: 'm8 8-5 4 5 4m8-8 5 4-5 4M14 4l-4 16',
  file: 'M14 3H6v18h12V7l-4-4Zm0 0v4h4',
  info: 'M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18Zm0-5v-5m0-3h.01',
  upload: 'M12 16V4m0 0-5 5m5-5 5 5M4 16v4h16v-4',
  download: 'M12 4v12m0 0-5-5m5 5 5-5M4 16v4h16v-4',
  folder: 'M3 6h6l2 2h10v11H3V6Z',
  search: 'M11 18a7 7 0 1 0 0-14 7 7 0 0 0 0 14Zm9 3-4.3-4.3',
  trash: 'M4 7h16M9 7V4h6v3m-8 0 1 13h8l1-13',
  refresh: 'M20 11a8 8 0 0 0-14.6-4.5L4 8m0-4v4h4M4 13a8 8 0 0 0 14.6 4.5L20 16m0 4v-4h-4',
  check: 'm5 12.5 4.5 4.5L19 7.5',
  x: 'M6 6l12 12M18 6 6 18',
  image: 'M4 5h16v14H4zM4 16l5-5 4 4 2-2 5 5M15.5 9.5h.01',
  wand: 'M15 4V2m0 10v-2m-5-3H8m14 0h-2m-2.2-2.8L19.2 3.8m-8.4 8.4L4 19l1 1 6.8-6.8M17.8 9.8l1.4 1.4M12.2 4.2 10.8 2.8',
  palette: 'M12 21a9 9 0 1 1 9-9c0 2-1.5 3-3 3h-2a2 2 0 0 0-1.5 3.3A1.6 1.6 0 0 1 12 21ZM7.5 11.5h.01M10 7.5h.01M14.5 7.5h.01M17 11h.01',
  undo: 'M9 14 4 9l5-5M4 9h11a5 5 0 0 1 0 10h-3',
  github: 'M9 19c-4 1.5-4-2-6-2.5m12 5v-3.5c0-1 .1-1.4-.5-2 2.8-.3 5.5-1.4 5.5-6a4.6 4.6 0 0 0-1.3-3.2 4.2 4.2 0 0 0-.1-3.2s-1-.3-3.4 1.3a11.6 11.6 0 0 0-6 0C6.8 2.4 5.8 2.7 5.8 2.7a4.2 4.2 0 0 0-.1 3.2A4.6 4.6 0 0 0 4.4 9c0 4.6 2.7 5.7 5.5 6-.6.6-.6 1.2-.5 2V21',
  send: 'M21 3 10 14m11-11-7 18-4-7-7-4 18-7Z',
  zap: 'M13 2 4 14h7l-1 8 9-12h-7l1-8Z',
  layers: 'm12 3 9 5-9 5-9-5 9-5Zm-9 9 9 5 9-5M3 16l9 5 9-5',
  external: 'M14 4h6v6m0-6-9 9M18 14v6H4V6h6',
  sparkles: 'M12 3l1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8L12 3Zm7 12 .8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8L19 15Z',
  shield: 'M12 3 4 6v6c0 4.5 3.4 8.3 8 9 4.6-.7 8-4.5 8-9V6l-8-3Zm-3.5 9 2.5 2.5 4.5-5',
  move: 'M12 3v18M3 12h18M12 3 9 6m3-3 3 3m-3 15-3-3m3 3 3-3M3 12l3-3m-3 3 3 3m15-3-3-3m3 3-3 3',
  eye: 'M2 12s3.6-7 10-7 10 7 10 7-3.6 7-10 7S2 12 2 12Zm10 3a3 3 0 1 0 0-6 3 3 0 0 0 0 6Z',
  hammer: 'M14 6l4 4M3 21l9-9m1.5-8.5 7 7-3 3-7-7 3-3Z',
  plug: 'M9 2v6m6-6v6M6 8h12v3a6 6 0 0 1-12 0V8Zm6 9v5',
  tag: 'M3 12V3h9l9 9-9 9-9-9Zm5-4.5h.01',
};

export function icon(name, cls = '') {
  const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  s.setAttribute('viewBox', '0 0 24 24');
  s.setAttribute('fill', 'none');
  s.setAttribute('stroke', 'currentColor');
  s.setAttribute('stroke-width', '1.8');
  s.setAttribute('stroke-linecap', 'round');
  s.setAttribute('stroke-linejoin', 'round');
  if (cls) s.setAttribute('class', cls);
  const p = document.createElementNS('http://www.w3.org/2000/svg', 'path');
  p.setAttribute('d', P[name] || P.info);
  s.appendChild(p);
  return s;
}

export function btn(label, opts = {}) {
  const b = h('button.btn' + (opts.cls ? '.' + opts.cls.split(' ').join('.') : ''), { onclick: opts.onclick, title: opts.title, disabled: opts.disabled });
  if (opts.icon) b.appendChild(icon(opts.icon));
  if (label) b.appendChild(document.createTextNode(label));
  return b;
}

/** Bouton qui affiche un spinner pendant une action asynchrone. */
export function busyBtn(label, opts, action) {
  const b = btn(label, opts);
  b.onclick = async () => {
    const old = [...b.childNodes];
    b.disabled = true;
    b.replaceChildren(h('span.spin'), document.createTextNode(opts.busyLabel || label));
    try { await action(b); }
    catch (e) { toast(e.message, 'err'); }
    finally { b.disabled = false; b.replaceChildren(...old); }
  };
  return b;
}

export function toast(message, kind = 'info', ms = 4200) {
  const t = h('div.toast.' + kind, icon(kind === 'ok' ? 'check' : kind === 'err' ? 'x' : 'info'), h('div.t-body', message));
  t.querySelector('svg').style.cssText = 'width:18px;height:18px;flex:none;margin-top:1px;color:' + (kind === 'ok' ? 'var(--green)' : kind === 'err' ? 'var(--red)' : 'var(--accent)');
  document.getElementById('toasts').appendChild(t);
  setTimeout(() => { t.style.transition = 'opacity .3s, transform .3s'; t.style.opacity = 0; t.style.transform = 'translateX(20px)'; setTimeout(() => t.remove(), 300); }, kind === 'err' ? Math.max(ms, 7000) : ms);
}

/** Fenêtre modale. content : élément ou fonction(close) => élément. Renvoie une promesse résolue à la fermeture. */
export function modal(content, { wide = false } = {}) {
  return new Promise(resolve => {
    const bg = h('div.modal-bg');
    const close = v => { bg.remove(); document.removeEventListener('keydown', esc); resolve(v); };
    const esc = e => { if (e.key === 'Escape') close(null); };
    const box = h('div.modal' + (wide ? '.wide' : ''), typeof content === 'function' ? content(close) : content);
    bg.appendChild(box);
    bg.addEventListener('mousedown', e => { if (e.target === bg) close(null); });
    document.addEventListener('keydown', esc);
    document.body.appendChild(bg);
    const f = box.querySelector('input, textarea, select');
    if (f) setTimeout(() => f.focus(), 50);
  });
}

export function confirmBox(title, text, okLabel = 'Confirmer', danger = false) {
  return modal(close => [
    h('h2', title), h('p.sub', { style: { marginBottom: '0' } }, text),
    h('div.foot', btn('Annuler', { cls: 'ghost', onclick: () => close(false) }), btn(okLabel, { cls: danger ? 'danger' : 'primary', onclick: () => close(true) })),
  ]);
}

export function promptBox(title, label, value = '', okLabel = 'OK') {
  return modal(close => {
    const inp = h('input.input', { value });
    inp.addEventListener('keydown', e => { if (e.key === 'Enter') close(inp.value.trim()); });
    return [h('h2', title), h('label.field', { style: { marginTop: '14px' } }, label, inp),
      h('div.foot', btn('Annuler', { cls: 'ghost', onclick: () => close(null) }), btn(okLabel, { cls: 'primary', onclick: () => close(inp.value.trim()) }))];
  });
}

export function field(label, input, hint) {
  return h('label.field', label, input, hint ? h('span.hint', hint) : null);
}

export function sw(checked, onchange) {
  const i = h('input', { type: 'checkbox', checked });
  i.addEventListener('change', () => onchange(i.checked));
  return h('label.switch', i, h('i'));
}

export function tabs(items, active, onchange) {
  const el = h('div.tabs');
  const render = a => clear(el, items.map(([k, l]) => h('button' + (k === a ? '.active' : ''), { onclick: () => { render(k); onchange(k); } }, l)));
  render(active);
  return el;
}

export function debounce(fn, ms = 400) {
  let t;
  const d = (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); };
  d.flush = (...a) => { clearTimeout(t); fn(...a); };
  return d;
}

export function timeAgo(d) {
  const s = (Date.now() - new Date(d).getTime()) / 1000;
  if (s < 60) return 'à l\'instant';
  if (s < 3600) return `il y a ${Math.floor(s / 60)} min`;
  if (s < 86400) return `il y a ${Math.floor(s / 3600)} h`;
  if (s < 86400 * 30) return `il y a ${Math.floor(s / 86400)} j`;
  return new Date(d).toLocaleDateString('fr-FR');
}

export function esc(s) { return String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c])); }
