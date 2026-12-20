// Aperçu d'un perso reconstitué à partir de l'export du jeu (meta.json) : chaque morceau est placé
// comme dans le jeu, avec les sprites remplacés du projet. Zoom molette, déplacement clic droit,
// glisser l'accessoire au clic gauche.
import { GAME } from '../api.js';

const metaCache = new Map();
const imgCache = new Map();

export async function loadMeta(base) {
  if (metaCache.has(base)) return metaCache.get(base);
  const p = fetch(`${GAME}export/Titans${base}/meta.json`).then(r => { if (!r.ok) throw new Error('Modèles absents'); return r.json(); });
  metaCache.set(base, p);
  try { return await p; } catch (e) { metaCache.delete(base); throw e; }
}

export async function loadTabs(base) {
  try {
    const txt = await fetch(`${GAME}export/Titans${base}/accessories.txt`).then(r => r.ok ? r.text() : '');
    const tabs = [];
    let cur = null;
    for (const line of txt.split(/\r?\n/)) {
      const t = line.match(/^\[(.+?)\]/);
      if (t) { cur = { title: t[1], items: [] }; tabs.push(cur); continue; }
      const it = line.match(/^\s+(.+?)\s+prix\s+(\d+)/);
      if (it && cur) cur.items.push(it[1]);
    }
    return tabs.length ? tabs : ['Hats', 'Accessories', 'Tops', 'Bottoms', 'Underwear', 'Toys'].map(t => ({ title: t, items: [] }));
  } catch { return []; }
}

export const MAIN_TEXTURE = { Jinx: 'jinx', Raven: 'ravees', Starfire: 'stars' };
export const exportUrl = (base, tex, sprite) => `${GAME}export/Titans${base}/${encodeURIComponent(tex)}/${encodeURIComponent(sprite)}.png`;

export function loadImage(url) {
  if (imgCache.has(url)) return imgCache.get(url);
  const p = new Promise(res => { const i = new Image(); i.crossOrigin = 'anonymous'; i.onload = () => res(i); i.onerror = () => res(null); i.src = url; });
  imgCache.set(url, p);
  return p;
}
export function forget(url) { imgCache.delete(url); }

/** Morceaux visibles du perso, vue de face. */
export function bodyNodes(meta, base) {
  const mgr = '/' + base + 'Manager/';
  // Les morceaux « masqués » ne sont visibles qu'à travers un masque dans le jeu : on garde seulement
  // les pupilles (dans les yeux) et on ignore les zones techniques (cercles d'interaction, ombres masquées).
  return meta.nodes.filter(n => n.visible && n.path.includes(mgr) && !/BackView/i.test(n.path)
    && n.sprite !== 'Circle' && (!n.masked || (/EyeManager/.test(n.path) && /pupil/i.test(n.sprite))));
}

export function attachPoints(meta, base) {
  const seen = new Set();
  return bodyNodes(meta, base).filter(n => !seen.has(n.path) && seen.add(n.path));
}

export class CharacterStage {
  constructor(host, { base, resolve, onAccessoryMove, onPick }) {
    this.host = host;
    this.base = base;
    this.resolve = resolve;              // (node) => url du sprite à afficher
    this.overrides = new Map();          // "tex/sprite" -> canvas temporaire (aperçu en direct)
    this.onAccessoryMove = onAccessoryMove;
    this.onPick = onPick;
    this.highlight = new Set();
    this.accessory = null;               // { img, attach, x, y, rot, scale, ppu, flipX }
    this.zoom = 1; this.center = null;
    this.canvas = document.createElement('canvas');
    host.appendChild(this.canvas);
    this.ctx = this.canvas.getContext('2d');
    this.images = new Map();
    this.ro = new ResizeObserver(() => this.draw());
    this.ro.observe(host);
    this.bind();
  }

  async load() {
    this.meta = await loadMeta(this.base);
    this.sprites = new Map(this.meta.sprites.map(s => [s.texture + '/' + s.name, s]));
    this.nodes = bodyNodes(this.meta, this.base).map((n, i) => ({ ...n, i })).sort((a, b) => a.layer - b.layer || a.order - b.order || a.i - b.i);
    this.bounds = this.computeBounds();
    await this.refreshImages();
  }

  async refreshImages() {
    const urls = await Promise.all(this.nodes.map(async n => [n, await this.resolve(n)]));
    await Promise.all(urls.map(async ([n, url]) => this.images.set(n.texture + '/' + n.sprite, await loadImage(url))));
    this.draw();
  }

  computeBounds() {
    const xs = this.nodes.map(n => n.x).sort((a, b) => a - b), ys = this.nodes.map(n => n.y).sort((a, b) => a - b);
    if (!xs.length) return { x: -5, y: -5, w: 10, h: 10 };
    const q = (a, f) => a[Math.min(a.length - 1, Math.max(0, Math.floor(a.length * f)))];
    const pad = 2.8;
    const x0 = q(xs, .02) - pad, x1 = q(xs, .98) + pad, y0 = q(ys, .02) - pad, y1 = q(ys, .98) + pad * 1.2;
    return { x: x0, y: y0, w: x1 - x0, h: y1 - y0 };
  }

  baseScale() { const r = this.host.getBoundingClientRect(); return Math.min((r.width - 30) / this.bounds.w, (r.height - 30) / this.bounds.h); }
  centerPt() { return this.center || { x: this.bounds.x + this.bounds.w / 2, y: this.bounds.y + this.bounds.h / 2 }; }
  focus(x, y, z) { this.center = { x, y }; this.zoom = z; this.draw(); }
  reset() { this.center = null; this.zoom = 1; this.draw(); }

  worldMatrix() {
    const r = this.host.getBoundingClientRect();
    const k = this.baseScale() * this.zoom, c = this.centerPt();
    return new DOMMatrix().translate(r.width / 2 - c.x * k, r.height / 2 + c.y * k).scale(k, -k);
  }

  nodeMatrix(w2s, n, s) {
    return w2s.translate(n.x, n.y).rotate(n.rot).scale(n.sx / s.ppu * (n.flipX ? -1 : 1), n.sy / s.ppu * (n.flipY ? -1 : 1)).translate(-s.pivotX, s.h - s.pivotY).scale(1, -1);
  }

  draw() {
    if (!this.nodes) return;
    const dpr = window.devicePixelRatio || 1, r = this.host.getBoundingClientRect();
    if (this.canvas.width !== Math.round(r.width * dpr) || this.canvas.height !== Math.round(r.height * dpr)) { this.canvas.width = Math.round(r.width * dpr); this.canvas.height = Math.round(r.height * dpr); }
    const ctx = this.ctx;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.clearRect(0, 0, this.canvas.width, this.canvas.height);
    ctx.imageSmoothingQuality = 'high';
    const w2s = new DOMMatrix().scale(dpr, dpr).multiply(this.worldMatrix());
    this.drawBoard(ctx, w2s, dpr);
    const hl = [];
    for (const n of this.nodes) {
      const key = n.texture + '/' + n.sprite, s = this.sprites.get(key);
      if (!s || !s.ppu) continue;
      const img = this.overrides.get(key) || this.images.get(key);
      if (!img) continue;
      const m = this.nodeMatrix(w2s, n, s);
      ctx.setTransform(m);
      ctx.globalAlpha = n.a ?? 1;
      if ((n.r ?? 1) < .99 || (n.g ?? 1) < .99 || (n.b ?? 1) < .99) ctx.drawImage(tinted(img, n), 0, 0, s.w, s.h);
      else ctx.drawImage(img, 0, 0, s.w, s.h);
      ctx.globalAlpha = 1;
      if (this.highlight.has(key)) hl.push([m, s]);
    }
    for (const [m, s] of hl) {
      ctx.setTransform(m);
      const px = 1 / Math.hypot(m.a, m.b);
      ctx.lineWidth = 2 * px * dpr; ctx.strokeStyle = 'rgba(255, 200, 90, .95)'; ctx.setLineDash([6 * px * dpr, 4 * px * dpr]);
      ctx.strokeRect(0, 0, s.w, s.h); ctx.setLineDash([]);
    }
    this.attachM = null;
    const a = this.accessory;
    if (a && a.img && a.attach) {
      const n = a.attach;
      const am = w2s.translate(n.x, n.y).rotate(n.rot).scale(n.sx, n.sy);
      this.attachM = new DOMMatrix().multiply(this.worldMatrix()).translate(n.x, n.y).rotate(n.rot).scale(n.sx, n.sy);
      const s = (a.scale || 1) / (a.ppu || 61.32);
      const m = am.translate(a.x, a.y).rotate(a.rot || 0).scale(s * (a.flipX ? -1 : 1), s).translate(-a.img.width / 2, a.img.height / 2).scale(1, -1);
      ctx.setTransform(m);
      ctx.drawImage(a.img, 0, 0);
      const px = 1 / Math.hypot(m.a, m.b);
      ctx.lineWidth = 1.5 * px * dpr; ctx.strokeStyle = 'rgba(160, 200, 255, .7)'; ctx.setLineDash([5 * px * dpr, 4 * px * dpr]);
      ctx.strokeRect(0, 0, a.img.width, a.img.height); ctx.setLineDash([]);
      const p = am.transformPoint(new DOMPoint(0, 0));
      ctx.setTransform(1, 0, 0, 1, 0, 0);
      ctx.fillStyle = 'rgba(255, 90, 140, .9)';
      ctx.beginPath(); ctx.arc(p.x, p.y, 4 * dpr, 0, Math.PI * 2); ctx.fill();
    }
    ctx.setTransform(1, 0, 0, 1, 0, 0);
  }

  /** Le mur de la photo d'identité : toise graduée derrière le perso (sert aussi d'échelle). */
  drawBoard(ctx, w2s, dpr) {
    if (!this.floor) this.floor = Math.min(...this.nodes.map(n => n.y)) - 0.6;
    const unit = 20;                       // 1 unité du jeu ≈ 20 cm sur la toise
    const k = Math.abs(w2s.d);             // pixels écran par unité
    const W = this.canvas.width, H = this.canvas.height;
    const step = [2.5, 5, 10, 20, 50].find(cm => cm / unit * k >= 9 * dpr) || 50;
    const yTop = w2s.inverse().transformPoint(new DOMPoint(0, 0)).y, yBot = w2s.inverse().transformPoint(new DOMPoint(0, H)).y;
    const cmTop = (yTop - this.floor) * unit, cmBot = (yBot - this.floor) * unit;
    ctx.save();
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.font = `${13 * dpr}px "Bahnschrift SemiBold Condensed", "Bahnschrift", sans-serif`;
    ctx.textBaseline = 'middle';
    for (let cm = Math.ceil(Math.min(cmTop, cmBot) / step) * step; cm <= Math.max(cmTop, cmBot); cm += step) {
      if (cm < 0) continue;
      const y = Math.round(w2s.transformPoint(new DOMPoint(0, this.floor + cm / unit)).y) + .5;
      const major = cm % (step * 4) === 0;
      ctx.strokeStyle = major ? 'rgba(223, 231, 220, .30)' : 'rgba(223, 231, 220, .10)';
      ctx.lineWidth = (major ? 2 : 1) * dpr;
      ctx.beginPath(); ctx.moveTo(major ? 0 : 34 * dpr, y); ctx.lineTo(W, y); ctx.stroke();
      if (major) { ctx.fillStyle = 'rgba(223, 231, 220, .55)'; ctx.fillText(String(cm), 8 * dpr, y - 9 * dpr); }
    }
    ctx.restore();
  }

  /** Morceau sous la souris (le plus en avant dont le pixel n'est pas transparent). */
  pick(cx, cy) {
    const w2s = this.worldMatrix();
    for (let i = this.nodes.length - 1; i >= 0; i--) {
      const n = this.nodes[i], key = n.texture + '/' + n.sprite, s = this.sprites.get(key);
      const img = this.overrides.get(key) || this.images.get(key);
      if (!s || !img || !s.ppu) continue;
      const p = this.nodeMatrix(w2s, n, s).inverse().transformPoint(new DOMPoint(cx, cy));
      if (p.x < 0 || p.y < 0 || p.x >= s.w || p.y >= s.h) continue;
      if (alphaAt(img, p.x / s.w, p.y / s.h) > 30) return key;
    }
    return null;
  }

  bind() {
    const c = this.canvas;
    let mode = null, last = null, moved = false;
    c.addEventListener('contextmenu', e => e.preventDefault());
    c.addEventListener('wheel', e => {
      e.preventDefault();
      const r = this.host.getBoundingClientRect(), mx = e.clientX - r.left, my = e.clientY - r.top;
      const k0 = this.baseScale() * this.zoom, c0 = this.centerPt();
      const wx = c0.x + (mx - r.width / 2) / k0, wy = c0.y - (my - r.height / 2) / k0;
      this.zoom = Math.min(30, Math.max(.35, this.zoom * (e.deltaY < 0 ? 1.18 : 1 / 1.18)));
      const k1 = this.baseScale() * this.zoom;
      this.center = { x: wx - (mx - r.width / 2) / k1, y: wy + (my - r.height / 2) / k1 };
      this.draw();
    }, { passive: false });
    c.addEventListener('mousedown', e => {
      last = { x: e.clientX, y: e.clientY }; moved = false;
      mode = e.button === 0 && this.accessory && this.attachM ? 'acc' : 'pan';
      c.classList.add('grabbing');
    });
    window.addEventListener('mousemove', this._mm = e => {
      if (!mode) return;
      const dx = e.clientX - last.x, dy = e.clientY - last.y;
      last = { x: e.clientX, y: e.clientY };
      if (Math.abs(dx) + Math.abs(dy) > 0) moved = true;
      if (mode === 'pan') {
        const k = this.baseScale() * this.zoom, c0 = this.centerPt();
        this.center = { x: c0.x - dx / k, y: c0.y + dy / k };
      } else if (this.attachM) {
        const inv = this.attachM.inverse();
        const p0 = inv.transformPoint(new DOMPoint(0, 0)), p1 = inv.transformPoint(new DOMPoint(dx, dy));
        this.accessory.x += p1.x - p0.x; this.accessory.y += p1.y - p0.y;
        this.onAccessoryMove && this.onAccessoryMove(this.accessory.x, this.accessory.y);
      }
      this.draw();
    });
    window.addEventListener('mouseup', this._mu = e => {
      if (mode === 'pan' && !moved && e.button === 0 && this.onPick) {
        const r = this.host.getBoundingClientRect();
        const key = this.pick(e.clientX - r.left, e.clientY - r.top);
        if (key) this.onPick(key, e);
      }
      mode = null; c.classList.remove('grabbing');
    });
    c.addEventListener('dblclick', () => this.reset());
  }

  destroy() { this.ro.disconnect(); window.removeEventListener('mousemove', this._mm); window.removeEventListener('mouseup', this._mu); }

  snapshot(size = 512) {
    const out = document.createElement('canvas');
    out.width = size; out.height = size;
    out.getContext('2d').drawImage(this.canvas, (this.canvas.width - Math.min(this.canvas.width, this.canvas.height)) / 2, (this.canvas.height - Math.min(this.canvas.width, this.canvas.height)) / 2, Math.min(this.canvas.width, this.canvas.height), Math.min(this.canvas.width, this.canvas.height), 0, 0, size, size);
    return out;
  }
}

const alphaCache = new WeakMap();
function alphaAt(img, u, v) {
  let d = alphaCache.get(img);
  if (!d) {
    const w = Math.min(128, img.width), hh = Math.min(128, img.height);
    const c = document.createElement('canvas'); c.width = w; c.height = hh;
    const x = c.getContext('2d'); x.drawImage(img, 0, 0, w, hh);
    d = { w, h: hh, data: x.getImageData(0, 0, w, hh).data };
    alphaCache.set(img, d);
  }
  const x = Math.floor(u * d.w), y = Math.floor(v * d.h);
  return d.data[(y * d.w + x) * 4 + 3];
}

const tintCache = new WeakMap();
function tinted(img, n) {
  const key = `${n.r},${n.g},${n.b}`;
  let m = tintCache.get(img);
  if (!m) tintCache.set(img, m = new Map());
  if (m.has(key)) return m.get(key);
  const c = document.createElement('canvas'); c.width = img.width; c.height = img.height;
  const x = c.getContext('2d');
  x.drawImage(img, 0, 0);
  x.globalCompositeOperation = 'multiply';
  x.fillStyle = `rgb(${n.r * 255},${n.g * 255},${n.b * 255})`;
  x.fillRect(0, 0, c.width, c.height);
  x.globalCompositeOperation = 'destination-in';
  x.drawImage(img, 0, 0);
  m.set(key, c);
  return c;
}
