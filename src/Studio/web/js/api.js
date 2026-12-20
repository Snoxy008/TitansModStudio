// Pont avec le moteur C# (Host/Api.cs) via WebView2.
const pending = new Map();
const listeners = new Map();
let nextId = 1;
const hasHost = !!(window.chrome && window.chrome.webview);

if (hasHost) {
  window.chrome.webview.addEventListener('message', ev => {
    const msg = ev.data;
    if (msg && msg.event) {
      (listeners.get(msg.event) || []).forEach(fn => { try { fn(msg.data); } catch (e) { console.error(e); } });
      return;
    }
    const p = pending.get(msg.id);
    if (!p) return;
    pending.delete(msg.id);
    if (msg.error) p.reject(new Error(msg.error)); else p.resolve(msg.result);
  });
}

/** Appelle une fonction du moteur : await call('game.status') */
export function call(method, params = {}) {
  if (!hasHost) return Promise.reject(new Error('Moteur indisponible (ouvre l\'interface depuis TitansModStudio.exe).'));
  const id = nextId++;
  return new Promise((resolve, reject) => {
    pending.set(id, { resolve, reject });
    window.chrome.webview.postMessage({ id, method, params });
  });
}

/** Écoute un événement envoyé par le moteur (ex: 'progress'). Renvoie une fonction pour arrêter. */
export function on(event, fn) {
  if (!listeners.has(event)) listeners.set(event, []);
  listeners.get(event).push(fn);
  return () => listeners.set(event, listeners.get(event).filter(f => f !== fn));
}

// Adresses servies par le moteur
export const GAME = 'https://game.tms/';
export const PROJ = 'https://proj.tms/';
