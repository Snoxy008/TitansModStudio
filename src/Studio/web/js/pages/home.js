import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast, timeAgo } from '../ui.js';
import { state, go, refreshStatus } from '../app.js';
import { newProjectDialog, TEMPLATES } from './create.js';

export async function render(view) {
  const s = await refreshStatus();
  const alerts = h('div');
  const recent = h('div');
  const lib = h('div');
  const mine = h('p.small.muted', { style: { margin: '10px 2px 0' } });

  // Problèmes à régler en premier (et seulement s'il y en a)
  if (!s.found) {
    alerts.append(alert('bad', 'folder', 'Le Studio ne trouve pas le jeu', 'Indique le dossier qui contient « Titans Tamer.exe ».',
      btn('Choisir le dossier', { cls: 'sm', onclick: async () => { try { if (await call('game.pick')) { toast('Jeu trouvé.', 'ok'); render(view); } } catch (e) { toast(e.message, 'err'); } } })));
  } else {
    if (!(s.bepinex && s.runtime.content && s.runtime.modManager))
      alerts.append(alert('', 'plug', 'Il manque des fichiers dans le jeu', 'BepInEx ou les plugins du Studio ne sont pas installés.',
        busyBtn('Réparer', { cls: 'sm', busyLabel: 'Réparation…' }, async () => { await call('game.repair'); toast('Installation réparée.', 'ok'); render(view); })));
    if (!s.exportReady)
      alerts.append(alert('', 'layers', 'Les modèles des persos ne sont pas encore prêts', 'Les éditeurs en ont besoin. Le jeu tourne 30 secondes en arrière-plan, sans fenêtre.',
        busyBtn('Préparer les modèles', { cls: 'sm', busyLabel: 'Export…' }, async () => { await exportModels(); render(view); })));
  }

  const tiles = h('div.template-grid', { style: { gridTemplateColumns: 'repeat(5, 1fr)', margin: '0 0 34px' } },
    TEMPLATES.map(([k, ic, t, d]) => h('div.template', { tabindex: 0, onclick: () => newProjectDialog(k), onkeydown: e => e.key === 'Enter' && newProjectDialog(k) }, icon(ic), h('b', t), h('span', d))));

  clear(view,
    alerts,
    h('div.home',
      h('div',
        h('h1.home-title', 'Créer un mod'),
        h('p.home-lead', 'Un mod peut mélanger des personnages, des skins, des accessoires et du code. Choisis par quoi commencer, tu pourras ajouter le reste ensuite.'),
        tiles,
        h('div.row', { style: { marginBottom: '10px' } }, h('h2', { style: { margin: 0 } }, 'Reprendre un projet'), h('div.spacer'), btn('Tous les projets', { cls: 'sm ghost', onclick: () => go('create') })),
        recent),
      h('div',
        h('div.row', { style: { marginBottom: '10px', marginTop: '10px' } }, h('h2', { style: { margin: 0 } }, 'Arrivés dans la bibliothèque'), h('div.spacer'), btn('Ouvrir', { cls: 'sm ghost', onclick: () => go('library') })),
        lib, mine)));

  call('projects.list').then(list => {
    if (!list.length) { clear(recent, h('p.muted', 'Tes projets apparaîtront ici.')); return; }
    clear(recent, h('div.stack', list.slice(0, 5).map(p => h('div.list-item.link', { onclick: () => go('create/' + p.id) },
      h('div.li-thumb', p.preview ? h('img', { src: p.preview }) : icon('box')),
      h('div.li-main', h('b', p.name), h('span', `Version ${p.version}, modifié ${timeAgo(p.modified)}`))))));
  }).catch(e => clear(recent, h('p.muted', e.message)));

  call('library.fetch', {}).then(l => {
    const mods = (l.mods || []).slice().sort((a, b) => (b.updated || '').localeCompare(a.updated || '')).slice(0, 5);
    if (!mods.length) { clear(lib, h('p.muted', 'La bibliothèque est vide pour l\'instant. Le premier mod publié apparaîtra ici.')); return; }
    clear(lib, h('div.stack', mods.map(m => h('div.list-item.link', { onclick: () => go('library/' + m.id) },
      h('div.li-thumb', m.preview ? h('img', { src: m.preview }) : icon('box')),
      h('div.li-main', h('b', m.name), h('span', `par ${m.author}`)),
      m.updateAvailable ? h('span.badge.accent', 'mise à jour') : m.installedVersion ? h('span.badge.green', 'installé') : null))));
  }).catch(() => clear(lib, h('p.muted', 'Bibliothèque injoignable : vérifie ta connexion.')));

  if (s.found) call('mods.list').then(d => {
    const off = d.packages.filter(p => !p.enabled).length;
    mine.textContent = d.packages.length ? `${d.packages.length} mod${d.packages.length > 1 ? 's' : ''} installé${d.packages.length > 1 ? 's' : ''} dans le jeu${off ? `, dont ${off} désactivé${off > 1 ? 's' : ''}` : ''}.` : 'Aucun mod installé dans le jeu pour l\'instant.';
  }).catch(() => { });
}

function alert(kind, ic, title, text, action) {
  return h('div.alert' + (kind ? '.' + kind : ''), icon(ic), h('div', h('b', title), h('span', text)), h('div.act', action));
}

/** Exporte les modèles (jeu en arrière-plan) avec un toast de progression. */
export async function exportModels() {
  const t = h('div.toast.info', h('span.spin'), h('div.t-body', 'Préparation des modèles…'));
  document.getElementById('toasts').appendChild(t);
  const onProg = e => { if (e.detail.task === 'export') t.querySelector('.t-body').textContent = e.detail.message; };
  window.addEventListener('tms-progress', onProg);
  try { await call('game.export'); toast('Modèles prêts.', 'ok'); }
  finally { window.removeEventListener('tms-progress', onProg); t.remove(); }
}
