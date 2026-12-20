import { call } from '../api.js';
import { h, clear, icon, btn, toast, modal, timeAgo } from '../ui.js';
import { state, go } from '../app.js';
import { report } from './mods.js';

const TAGS = [['', 'Tout'], ['personnage', 'Personnages'], ['skin', 'Skins'], ['accessoire', 'Accessoires'], ['code', 'Code'], ['gameplay', 'Gameplay']];
let filterTag = '';
let query = '';
let sort = 'recent';

export async function render(view, [openId]) {
  const grid = h('div.grid.auto');
  const search = h('input.input', { placeholder: 'Rechercher un mod, un auteur…', value: query });
  const chips = h('div.chips');
  const sortSel = h('select.input', { style: { width: '170px' } }, h('option', { value: 'recent' }, 'Plus récents'), h('option', { value: 'name' }, 'Nom (A → Z)'), h('option', { value: 'size' }, 'Plus légers'));
  sortSel.value = sort;

  clear(view,
    h('div.page-head',
      h('div', h('h1', 'Bibliothèque'), h('p.sub', 'Mods de la communauté, vérifiés avant publication. Installation et mises à jour en un clic.')),
      h('div.actions', btn('Actualiser', { icon: 'refresh', onclick: () => load(true) }), btn('Publier un mod', { cls: 'primary', icon: 'send', onclick: () => go('create') }))),
    h('div.row.wrap', { style: { marginBottom: '20px', gap: '14px' } }, h('div.search', { style: { flex: '1', minWidth: '260px' } }, icon('search'), search), sortSel),
    chips, h('div', { style: { height: '18px' } }), grid);

  let mods = [];
  const drawChips = () => clear(chips, TAGS.map(([k, l]) => h('button.chip' + (k === filterTag ? '.active' : ''), { onclick: () => { filterTag = k; drawChips(); draw(); } }, l)));
  drawChips();
  search.addEventListener('input', () => { query = search.value; draw(); });
  sortSel.addEventListener('change', () => { sort = sortSel.value; draw(); });

  function draw() {
    const q = query.trim().toLowerCase();
    let list = mods.filter(m => (!filterTag || (m.tags || []).includes(filterTag)) && (!q || [m.name, m.author, m.description, ...(m.tags || [])].join(' ').toLowerCase().includes(q)));
    list.sort(sort === 'name' ? (a, b) => a.name.localeCompare(b.name) : sort === 'size' ? (a, b) => (a.size || 0) - (b.size || 0) : (a, b) => (b.updated || '').localeCompare(a.updated || ''));
    if (!list.length) {
      clear(grid, h('div.empty', { style: { gridColumn: '1/-1' } }, icon('library'), h('h3', mods.length ? 'Aucun résultat' : 'La bibliothèque est vide'),
        h('p', mods.length ? 'Essaie un autre mot ou une autre catégorie.' : 'Les premiers mods arrivent bientôt. Crée le tien et publie-le !')));
      return;
    }
    clear(grid, list.map(m => modCard(m, () => details(m, draw))));
  }

  async function load(force) {
    clear(grid, [1, 2, 3, 4, 5, 6].map(() => h('div.skeleton', { style: { height: '270px' } })));
    try {
      const lib = await call('library.fetch', { force: !!force });
      mods = lib.mods || [];
      draw();
      if (openId) { const m = mods.find(x => x.id === openId); if (m) details(m, draw); openId = null; }
    } catch (e) {
      clear(grid, h('div.empty', { style: { gridColumn: '1/-1' } }, icon('library'), h('h3', 'Bibliothèque injoignable'), h('p', e.message), btn('Réessayer', { icon: 'refresh', onclick: () => load(true) })));
    }
  }
  await load(false);
}

function thumb(m) {
  return m.preview ? h('img', { src: m.preview, loading: 'lazy', onerror: e => e.target.replaceWith(icon('box', 'ph')) }) : icon((m.tags || []).includes('code') ? 'code' : (m.tags || []).includes('personnage') ? 'user' : (m.tags || []).includes('skin') ? 'shirt' : 'gem', 'ph');
}

function modCard(m, open) {
  return h('div.card.hover.mod-card', { onclick: open },
    h('div.thumb', thumb(m), h('div.corner', h('span.badge.accent', icon('shield'), 'vérifié'), m.hasCode ? h('span.badge.blue', 'code') : null)),
    h('div.body',
      h('div.row', h('div.title', m.name), h('div.spacer'), h('span.badge', 'v' + m.version)),
      h('div.small.muted', 'par ' + m.author),
      h('div.desc', m.description || 'Pas de description.'),
      h('div.foot', (m.tags || []).slice(0, 3).map(t => h('span.badge', t)), h('div.spacer'), installButton(m))));
}

function installButton(m, onDone) {
  const label = m.updateAvailable ? 'Mettre à jour' : m.installedVersion ? 'Installé' : 'Installer';
  const b = btn(label, { cls: 'sm' + (m.installedVersion && !m.updateAvailable ? ' ghost' : ' primary'), icon: m.installedVersion && !m.updateAvailable ? 'check' : 'download' });
  if (m.installedVersion && !m.updateAvailable) b.disabled = true;
  b.onclick = async e => {
    e.stopPropagation();
    if (!state.status?.found) { toast('Jeu introuvable : va dans Paramètres.', 'err'); return; }
    b.disabled = true; b.replaceChildren(h('span.spin'), 'Installation…');
    try {
      const r = await call('library.install', { id: m.id });
      report(r, `${m.name} est installé ! Il sera là au prochain lancement du jeu.`);
      if (r.ok) { m.installedVersion = m.version; m.updateAvailable = false; b.replaceChildren(icon('check'), 'Installé'); b.className = 'btn sm ghost'; onDone && onDone(); }
      else { b.disabled = false; b.replaceChildren(icon('download'), label); }
    } catch (err) { toast(err.message, 'err'); b.disabled = false; b.replaceChildren(icon('download'), label); }
  };
  return b;
}

function details(m, redraw) {
  modal(close => [
    h('div', { style: { display: 'grid', gridTemplateColumns: '300px 1fr', gap: '22px' } },
      h('div.mod-card', { style: { borderRadius: '14px', overflow: 'hidden', border: '1px solid var(--line)' } }, h('div.thumb', { style: { height: '300px' } }, thumb(m))),
      h('div.col', { style: { gap: '8px' } },
        h('div.row', h('h2', { style: { margin: 0 } }, m.name), h('span.badge', 'v' + m.version), h('span.badge.accent', icon('shield'), 'vérifié')),
        h('div.muted', `par ${m.author}` + (m.updated ? ` · mis à jour ${timeAgo(m.updated)}` : '')),
        h('p', { style: { whiteSpace: 'pre-wrap', margin: '6px 0' } }, m.description || 'Pas de description.'),
        h('div.chips', (m.tags || []).map(t => h('span.badge', t))),
        h('div.kv', { style: { marginTop: '8px' } },
          info('Contenu', [m.characters && `${m.characters} personnage(s)`, m.skins && `${m.skins} skin(s)`, m.accessories && `${m.accessories} accessoire(s)`, m.hasCode && 'du code (relu par un humain)'].filter(Boolean).join(', ') || '—'),
          info('Taille', m.size ? (m.size / 1024 / 1024).toFixed(1) + ' Mo' : '—'),
          info('Installé', m.installedVersion ? 'v' + m.installedVersion : 'non'),
          info('Identifiant', m.id)),
        h('div.row', { style: { marginTop: 'auto', paddingTop: '14px' } }, installButton(m, redraw), m.source ? btn('Voir la source', { cls: 'sm ghost', icon: 'github', onclick: () => call('shell.open', { url: m.source }) }) : null, h('div.spacer'), btn('Fermer', { cls: 'sm ghost', onclick: () => close() })))),
  ], { wide: true });
}

function info(k, v) { return h('div', h('div.small.muted', k), h('div', { style: { fontWeight: 600, wordBreak: 'break-word' } }, v)); }
