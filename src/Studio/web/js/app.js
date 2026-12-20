// Titans Mod Studio — point d'entrée de l'interface : navigation, état global, mises à jour.
import { call, on } from './api.js';
import { h, clear, icon, btn, toast } from './ui.js';
import * as Home from './pages/home.js';
import * as Mods from './pages/mods.js';
import * as Library from './pages/library.js';
import * as Create from './pages/create.js';
import * as SettingsPage from './pages/settings.js';

export const state = { info: null, status: null, update: null, mods: null };

const routes = [
  { id: 'home', label: 'Accueil', icon: 'home', page: Home },
  { id: 'library', label: 'Bibliothèque', icon: 'library', page: Library },
  { id: 'mods', label: 'Mes mods', icon: 'box', page: Mods },
  { id: 'create', label: 'Créer', icon: 'brush', page: Create },
  { sep: true },
  { id: 'settings', label: 'Paramètres', icon: 'settings', page: SettingsPage },
];

let current = null;
let cleanup = null;

export function go(path) { location.hash = '#/' + path; }

async function render() {
  const hash = location.hash.replace(/^#\/?/, '') || 'home';
  if (hash === 'capture') return;
  const [id, ...rest] = hash.split('/');
  const r = routes.find(x => x.id === id) || routes[0];
  document.querySelectorAll('.nav a').forEach(a => a.classList.toggle('active', a.dataset.id === r.id));
  if (cleanup) { try { cleanup(); } catch { } cleanup = null; }
  const old = document.getElementById('view');
  const view = h('div#view.page');
  old.replaceWith(view);
  current = r.id;
  try { cleanup = await r.page.render(view, rest.map(decodeURIComponent)) || null; }
  catch (e) { clear(view, h('div.empty', icon('x'), h('h3', 'Erreur'), h('p', e.message))); console.error(e); }
}

function renderNav() {
  const nav = document.getElementById('nav');
  clear(nav, routes.map(r => r.sep ? h('div.nav-sep') :
    h('a', { 'data-id': r.id, onclick: () => go(r.id) }, icon(r.icon), r.label, r.id === 'mods' ? h('span.badge#mods-count', { style: { display: 'none' } }) : null)));
}

export async function refreshStatus() {
  try { state.status = await call('game.status'); } catch { state.status = { found: false }; }
  const s = state.status;
  const foot = document.getElementById('foot');
  const ok = s.found && s.bepinex && s.runtime && s.runtime.content;
  clear(foot,
    h('div.row', h('span.dot.' + (ok ? 'ok' : s.found ? 'warn' : 'err')), h('b', { style: { color: 'var(--text-2)' } }, ok ? 'Jeu prêt' : s.found ? 'Installation incomplète' : 'Jeu introuvable')),
    h('div', { style: { marginTop: '4px' } }, s.found ? (s.running ? 'Le jeu est lancé' : 'Titans Tamer') : 'Choisis son dossier dans Paramètres'),
    s.found ? btn('Lancer le jeu', { cls: 'sm primary', icon: 'play', onclick: async () => { try { await call('game.launch'); toast('Le jeu démarre…', 'ok'); } catch (e) { toast(e.message, 'err'); } } }) : null,
  );
  const b = foot.querySelector('button'); if (b) b.style.cssText = 'margin-top:10px;width:100%';
  return s;
}

async function checkUpdate() {
  if (!state.info.settings.CheckUpdates) return;
  try {
    const u = await call('update.check');
    state.update = u;
    if (!u.available) return;
    const banner = document.getElementById('banner');
    clear(banner, icon('sparkles'), h('div', h('b', `Titans Mod Studio ${u.latest} est disponible`), h('span.muted', ` (tu as la ${u.current})`)),
      h('div.spacer'),
      btn('Nouveautés', { cls: 'sm ghost', onclick: () => call('shell.open', { url: u.url }) }),
      btn('Mettre à jour maintenant', { cls: 'sm primary', icon: 'download', onclick: async e => {
        e.currentTarget.disabled = true;
        e.currentTarget.textContent = 'Téléchargement…';
        try { await call('update.install'); } catch (err) { toast(err.message, 'err'); e.currentTarget.disabled = false; e.currentTarget.textContent = 'Réessayer'; }
      } }));
    banner.querySelector('svg').style.cssText = 'width:20px;height:20px;color:#fff';
    banner.classList.add('show');
  } catch { /* hors ligne ou dépôt pas encore publié : silencieux */ }
}

async function boot() {
  renderNav();
  try { state.info = await call('app.info'); }
  catch (e) { clear(document.getElementById('view'), h('div.empty', h('h3', 'Moteur indisponible'), h('p', e.message))); window.__ready = true; return; }
  document.getElementById('ver').textContent = 'version ' + state.info.version;
  if (state.info.settings.ReduceMotion) document.body.classList.add('reduce-motion');
  await refreshStatus();
  on('progress', d => window.dispatchEvent(new CustomEvent('tms-progress', { detail: d })));
  window.addEventListener('hashchange', render);
  await render();
  window.__ready = true;
  if (new URLSearchParams(location.search).has('updated')) toast(`Titans Mod Studio est à jour (version ${state.info.version}) !`, 'ok', 6000);
  checkUpdate();
  setInterval(refreshStatus, 15000);
}

boot();
