// Traitements d'images faits dans l'interface (canvas) : recoloration, fond uni retiré, recadrage.

export function toCanvas(img, w = img.width, h = img.height) {
  const c = document.createElement('canvas');
  c.width = Math.max(1, Math.round(w)); c.height = Math.max(1, Math.round(h));
  const x = c.getContext('2d');
  x.imageSmoothingQuality = 'high';
  x.drawImage(img, 0, 0, c.width, c.height);
  return c;
}

export function fromDataUrl(url) {
  return new Promise((res, rej) => { const i = new Image(); i.onload = () => res(i); i.onerror = () => rej(new Error('Image illisible.')); i.src = url; });
}

export function rgbToHsv(r, g, b) {
  const max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min;
  let h = 0;
  if (d) {
    if (max === r) h = 60 * (((g - b) / d) % 6);
    else if (max === g) h = 60 * ((b - r) / d + 2);
    else h = 60 * ((r - g) / d + 4);
  }
  if (h < 0) h += 360;
  return [h, max ? d / max : 0, max];
}

export function hsvToRgb(h, s, v) {
  const c = v * s, x = c * (1 - Math.abs((h / 60) % 2 - 1)), m = v - c;
  const [r, g, b] = h < 60 ? [c, x, 0] : h < 120 ? [x, c, 0] : h < 180 ? [0, c, x] : h < 240 ? [0, x, c] : h < 300 ? [x, 0, c] : [c, 0, x];
  return [r + m, g + m, b + m];
}

export const inRange = (h, a, b) => a <= b ? h >= a && h <= b : h >= a || h <= b;

/**
 * Recolore : s = { all, from, to, hue, mode: 'set'|'shift', sat, bri, minSat }
 * - teintes entre from et to (ou toutes) -> nouvelle teinte, saturation et luminosité en %.
 */
export function recolor(src, s) {
  const c = toCanvas(src);
  const x = c.getContext('2d');
  const id = x.getImageData(0, 0, c.width, c.height), d = id.data;
  const minSat = (s.minSat ?? 12) / 100, sat = (s.sat ?? 100) / 100, bri = (s.bri ?? 100) / 100;
  for (let i = 0; i < d.length; i += 4) {
    if (!d[i + 3]) continue;
    let [hh, ss, vv] = rgbToHsv(d[i] / 255, d[i + 1] / 255, d[i + 2] / 255);
    if (ss < minSat) continue;
    if (!s.all && !inRange(hh, s.from, s.to)) continue;
    hh = s.mode === 'shift' ? (hh + s.hue + 360) % 360 : s.hue;
    const [r, g, b] = hsvToRgb(hh, Math.min(1, ss * sat), Math.min(1, vv * bri));
    d[i] = r * 255; d[i + 1] = g * 255; d[i + 2] = b * 255;
  }
  x.putImageData(id, 0, 0);
  return c;
}

/** Teinte dominante (pour pré-régler la recoloration). */
export function dominantHue(src) {
  const c = toCanvas(src, Math.min(96, src.width), Math.min(96, src.height));
  const d = c.getContext('2d').getImageData(0, 0, c.width, c.height).data;
  const hist = new Array(36).fill(0);
  for (let i = 0; i < d.length; i += 4) {
    if (d[i + 3] < 128) continue;
    const [h, s, v] = rgbToHsv(d[i] / 255, d[i + 1] / 255, d[i + 2] / 255);
    if (s < .2 || v < .2) continue;
    hist[Math.floor(h / 10) % 36]++;
  }
  const best = hist.indexOf(Math.max(...hist));
  return hist[best] ? best * 10 + 5 : -1;
}

/** L'image a-t-elle un fond uni opaque (ex: image générée par une IA) ? */
export function hasSolidBackground(src) {
  const c = toCanvas(src);
  const x = c.getContext('2d');
  const px = (a, b) => x.getImageData(a, b, 1, 1).data;
  const cs = [px(0, 0), px(c.width - 1, 0), px(0, c.height - 1), px(c.width - 1, c.height - 1)];
  if (cs.some(p => p[3] < 250)) return null;
  const near = (p, q) => Math.abs(p[0] - q[0]) + Math.abs(p[1] - q[1]) + Math.abs(p[2] - q[2]) < 40;
  return cs.every(p => near(p, cs[0])) ? [cs[0][0], cs[0][1], cs[0][2]] : null;
}

/** Retire un fond uni (vert incrusté : traitement spécial avec suppression du reflet vert). */
export function removeBackground(src, key) {
  const c = toCanvas(src);
  const x = c.getContext('2d');
  const id = x.getImageData(0, 0, c.width, c.height), d = id.data;
  const green = key[1] > 180 && key[0] < 100 && key[2] < 100;
  for (let i = 0; i < d.length; i += 4) {
    const r = d[i], g = d[i + 1], b = d[i + 2];
    let a;
    if (green) {
      const dom = g - Math.max(r, b);
      a = Math.min(1, Math.max(0, 1 - (dom - 30) / 90));
      if (a < 1) d[i + 1] = Math.min(g, Math.max(r, b));
    } else {
      const dist = Math.sqrt((r - key[0]) ** 2 + (g - key[1]) ** 2 + (b - key[2]) ** 2);
      a = Math.min(1, Math.max(0, (dist - 25) / 35));
    }
    d[i + 3] = d[i + 3] * a;
  }
  x.putImageData(id, 0, 0);
  return trim(c);
}

/** Coupe les bords transparents. */
export function trim(c) {
  const x = c.getContext('2d');
  const d = x.getImageData(0, 0, c.width, c.height).data;
  let x0 = c.width, y0 = c.height, x1 = -1, y1 = -1;
  for (let y = 0; y < c.height; y++) for (let xx = 0; xx < c.width; xx++) if (d[(y * c.width + xx) * 4 + 3] > 8) { if (xx < x0) x0 = xx; if (xx > x1) x1 = xx; if (y < y0) y0 = y; if (y > y1) y1 = y; }
  if (x1 < 0) return c;
  x0 = Math.max(0, x0 - 2); y0 = Math.max(0, y0 - 2); x1 = Math.min(c.width - 1, x1 + 2); y1 = Math.min(c.height - 1, y1 + 2);
  const o = document.createElement('canvas'); o.width = x1 - x0 + 1; o.height = y1 - y0 + 1;
  o.getContext('2d').drawImage(c, x0, y0, o.width, o.height, 0, 0, o.width, o.height);
  return o;
}

/** Limite la taille (côté max). */
export function fit(c, max) {
  const k = Math.min(1, max / Math.max(c.width, c.height));
  return k < 1 ? toCanvas(c, c.width * k, c.height * k) : c;
}
