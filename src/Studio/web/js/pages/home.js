import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast, timeAgo } from '../ui.js';
import { state, go, refreshStatus } from '../app.js';
import { newProjectDialog } from './create.js';

export async function render(view) {
  const s = await refreshStatus();
  const hour = new Date().getHours();
  const hello = hour < 6 ? 'Bonne nuit' : hour < 18 ? 'Salut' : 'Bonsoir';
  const name = state.info.settings.Author;

  const hero = h('div.hero',
    h('h1', `${hello}${name ? ' ' + name : ''} 👋`),
    h('p.sub', { style: { margin: 0, maxWidth: '620px' } }, 'Crée des personnages, des skins, des accessoires et du code pour Titans Tamer, installe les mods de la communauté, et partage les tiens.'),
    h('div.row',
      btn('Nouveau mod', { cls: 'primary', icon: 'create', onclick: () => newProjectDialog() }),
      btn('Parcourir la bibliothèque', { icon: 'library', onclick: () => go('library') }),
      s.found ? btn('Lancer le jeu', { icon: 'play', onclick: async () => { try { await call('game.launch'); toast('Le jeu démarre…', 'ok'); } catch (e) { toast(e.message, 'err'); } } }) : null));

  const statusGrid = h('div.grid.c4', { style: { marginBottom: '26px' } });
  const card = (ic, title, text, level, action) => h('div.card.stat',
    h('div.ico', { style: level === 'err' ? { background: 'rgba(248,113,113,.14)', color: 'var(--red)' } : level === 'warn' ? { background: 'rgba(251,191,36,.14)', color: 'var(--yellow)' } : {} }, icon(ic)),
    h('div', { style: { minWidth: 0 } }, h('b', title), h('span', text)), action ? h('div.act', action) : null);

  if (!s.found) {
    statusGrid.append(card('folder', 'Jeu introuvable', 'Indique où est Titans Tamer', 'err', btn('Choisir', { cls: 'sm', onclick: async () => { try { const r = await call('game.pick'); if (r) { toast('Jeu trouvé !', 'ok'); render(view); } } catch (e) { toast(e.message, 'err'); } } })));
  } else {
    statusGrid.append(card('check', 'Jeu détecté', s.path.length > 34 ? '…' + s.path.slice(-32) : s.path, 'ok'));
    const rtOk = s.bepinex && s.runtime.content && s.runtime.modManager;
    statusGrid.append(card('plug', rtOk ? 'Runtime installé' : 'Runtime incomplet', rtOk ? `BepInEx ${s.bepinex}` : 'BepInEx ou plugins manquants', rtOk ? 'ok' : 'warn',
      rtOk ? null : busyBtn('Réparer', { cls: 'sm' }, async () => { await call('game.repair'); toast('Installation réparée.', 'ok'); render(view); })));
    statusGrid.append(card('layers', s.exportReady ? 'Modèles prêts' : 'Modèles à préparer', s.exportReady ? 'Sprites des 3 persos exportés' : 'Nécessaire pour les éditeurs', s.exportReady ? 'ok' : 'warn',
      s.exportReady ? null : busyBtn('Préparer', { cls: 'sm', busyLabel: '…' }, async () => { await exportModels(); render(view); })));
  }
  const u = state.update;
  statusGrid.append(card('sparkles', u && u.available ? `Version ${u.latest} dispo` : 'À jour', `Titans Mod Studio ${state.info.version}`, u && u.available ? 'warn' : 'ok'));

  const recentBox = h('div.col');
  const libBox = h('div.grid.c2');
  clear(view, hero, statusGrid,
    h('div.grid', { style: { gridTemplateColumns: '1.1fr 1fr', gap: '26px' } },
      h('div', h('div.row', { style: { marginBottom: '12px' } }, h('h2', { style: { margin: 0 } }, 'Projets récents'), h('div.spacer'), btn('Tout voir', { cls: 'sm ghost', onclick: () => go('create') })), recentBox),
      h('div', h('div.row', { style: { marginBottom: '12px' } }, h('h2', { style: { margin: 0 } }, 'Nouveautés de la communauté'), h('div.spacer'), btn('Bibliothèque', { cls: 'sm ghost', onclick: () => go('library') })), libBox)));

  call('projects.list').then(list => {
    if (!list.length) { clear(recentBox, h('div.card.empty', { style: { padding: '30px' } }, icon('brush'), h('h3', 'Aucun projet'), h('p', 'Crée ton premier mod en quelques clics.'), btn('Nouveau mod', { cls: 'primary sm', icon: 'create', onclick: () => newProjectDialog() }))); return; }
    clear(recentBox, list.slice(0, 5).map(p => h('div.list-item', { style: { cursor: 'pointer' }, onclick: () => go('create/' + p.id) },
      h('div.li-thumb', p.preview ? h('img', { src: p.preview }) : icon('box')),
      h('div.li-main', h('b', p.name), h('span', `v${p.version} · modifié ${timeAgo(p.modified)}`)),
      icon('external'))));
    recentBox.querySelectorAll('.list-item > svg').forEach(s => s.style.cssText = 'width:16px;height:16px;color:var(--text-3)');
  }).catch(e => clear(recentBox, h('p.muted', e.message)));

  call('library.fetch', {}).then(lib => {
    const mods = (lib.mods || []).slice().sort((a, b) => (b.updated || '').localeCompare(a.updated || '')).slice(0, 4);
    if (!mods.length) { clear(libBox, h('div.card.muted', { style: { gridColumn: '1/-1' } }, 'La bibliothèque est vide pour l\'instant : sois le premier à publier un mod !')); return; }
    clear(libBox, mods.map(m => h('div.card.hover', { onclick: () => go('library/' + m.id) },
      h('div.row', h('b', m.name), h('div.spacer'), m.installedVersion ? h('span.badge.green', 'installé') : null),
      h('div.small.muted', `par ${m.author} · v${m.version}`))));
  }).catch(() => clear(libBox, h('div.card.muted', { style: { gridColumn: '1/-1' } }, 'Bibliothèque hors ligne.')));
}

/** Exporte les modèles (jeu en arrière-plan) avec un toast de progression. */
export async function exportModels() {
  const t = h('div.toast.info', h('span.spin', { style: { width: '16px', height: '16px', border: '2px solid rgba(255,255,255,.3)', borderTopColor: '#fff', borderRadius: '50%', animation: 'spin .8s linear infinite', flex: 'none' } }), h('div.t-body', 'Préparation des modèles…'));
  document.getElementById('toasts').appendChild(t);
  const onProg = e => { if (e.detail.task === 'export') t.querySelector('.t-body').textContent = e.detail.message; };
  window.addEventListener('tms-progress', onProg);
  try { await call('game.export'); toast('Modèles prêts : les éditeurs sont disponibles.', 'ok'); }
  finally { window.removeEventListener('tms-progress', onProg); t.remove(); }
}
