import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast, confirmBox, sw, tabs } from '../ui.js';
import { state, go } from '../app.js';

let tab = 'packages';

export async function render(view) {
  const list = h('div.col');
  const restart = h('div.card', { style: { display: 'none', marginBottom: '16px', borderColor: 'rgba(251,191,36,.35)', background: 'rgba(251,191,36,.07)' } },
    h('div.row', icon('refresh'), h('div', h('b', 'Changements en attente'), h('div.small.muted', 'Les mods sont chargés au démarrage : relance le jeu pour appliquer.')), h('div.spacer'),
      btn('Lancer le jeu', { cls: 'sm', icon: 'play', onclick: () => call('game.launch').catch(e => toast(e.message, 'err')) })));
  restart.querySelector('svg').style.cssText = 'width:22px;height:22px;color:var(--yellow)';

  clear(view,
    h('div.page-head', h('div', h('h1', 'Mes mods'), h('p.sub', 'Ce qui est installé dans le jeu. Les changements s\'appliquent au prochain lancement.')),
      h('div.actions',
        busyBtn('Installer un fichier .zip', { icon: 'upload' }, async () => { const r = await call('mods.importZip'); if (r) report(r, 'Mod installé.'); load(); }),
        btn('Dossier', { icon: 'folder', onclick: () => call('game.openFolder') }))),
    restart,
    tabs([['packages', 'Paquets Titans Mod Studio'], ['plugins', 'Plugins BepInEx']], tab, t => { tab = t; draw(); }),
    h('div', { style: { height: '16px' } }), list);

  let data = null;
  let dirty = false;
  const markDirty = () => { dirty = true; restart.style.display = ''; };

  async function load() {
    if (!state.status?.found) { clear(list, h('div.empty', icon('folder'), h('h3', 'Jeu introuvable'), h('p', 'Choisis le dossier du jeu dans Paramètres.'), btn('Paramètres', { onclick: () => go('settings') }))); return; }
    clear(list, [1, 2, 3].map(() => h('div.skeleton', { style: { height: '72px' } })));
    data = await call('mods.list');
    const badge = document.getElementById('mods-count');
    if (badge) { badge.textContent = data.packages.length; badge.style.display = data.packages.length ? '' : 'none'; }
    draw();
  }

  function draw() {
    if (!data) return;
    if (tab === 'packages') {
      if (!data.packages.length) { clear(list, h('div.empty', icon('box'), h('h3', 'Aucun paquet installé'), h('p', 'Installe des mods depuis la bibliothèque ou crée le tien.'), h('div.row', { style: { justifyContent: 'center' } }, btn('Bibliothèque', { cls: 'primary', icon: 'library', onclick: () => go('library') }), btn('Créer', { icon: 'brush', onclick: () => go('create') })))); return; }
      clear(list, data.packages.map(p => {
        const pl = (n, w) => `${n} ${w}${n > 1 ? 's' : ''}`;
        const parts = [p.characters && pl(p.characters, 'perso'), p.skins && pl(p.skins, 'skin'), p.accessories && pl(p.accessories, 'accessoire'), p.hasCode && 'du code'].filter(Boolean).join(', ');
        return h('div.list-item',
          h('div.li-thumb', p.preview ? h('img', { src: p.preview }) : icon(p.hasCode ? 'code' : p.characters ? 'user' : p.skins ? 'shirt' : 'gem')),
          h('div.li-main', h('div.row', h('b', p.name), h('span.badge', 'v' + p.version), p.source === 'bibliotheque' ? h('span.badge.accent', icon('shield'), 'bibliothèque') : p.source === 'projet' ? h('span.badge.blue', 'ton projet') : null, p.hasCode && !p.compiled ? h('span.badge.red', 'code non compilé') : null),
            h('span', [p.author && 'par ' + p.author, parts].filter(Boolean).join('. '))),
          sw(p.enabled, async v => { try { await call('mods.toggle', { id: p.id, enabled: v }); p.enabled = v; markDirty(); toast(`${p.name} ${v ? 'activé' : 'désactivé'} (au prochain lancement).`, 'ok'); } catch (e) { toast(e.message, 'err'); } }),
          btn('', { cls: 'sm icon ghost', icon: 'folder', title: 'Ouvrir le dossier', onclick: () => call('mods.openFolder', { id: p.id }) }),
          btn('', { cls: 'sm icon ghost danger', icon: 'trash', title: 'Désinstaller', onclick: async () => {
            if (!await confirmBox('Désinstaller ' + p.name + ' ?', 'Les fichiers partent dans la corbeille : tu peux les récupérer.', 'Désinstaller', true)) return;
            try { await call('mods.uninstall', { id: p.id }); toast(p.name + ' désinstallé.', 'ok'); markDirty(); load(); } catch (e) { toast(e.message, 'err'); }
          } }));
      }));
      list.querySelectorAll('.badge svg').forEach(s => s.style.cssText = 'width:12px;height:12px');
    } else {
      clear(list, h('p.muted.small', 'Plugins BepInEx classiques (.dll). Les plugins de Titans Mod Studio restent toujours actifs.'),
        data.plugins.map(p => h('div.list-item',
          h('div.li-thumb', icon('plug')),
          h('div.li-main', h('div.row', h('b', p.name), h('span.badge', 'v' + p.version), p.core ? h('span.badge.accent', 'Titans Mod Studio') : null), h('span.mono', p.file)),
          p.core ? h('span.badge.green', 'toujours actif') : sw(p.enabled, async v => { try { await call('mods.togglePlugin', { file: p.file, enabled: v }); markDirty(); } catch (e) { toast(e.message, 'err'); } }))));
    }
    if (dirty) restart.style.display = '';
  }

  await load();
}

export function report(r, okText) {
  if (r.ok) {
    const warns = (r.diagnostics || []).filter(d => d.severity === 'warning');
    toast(okText + (warns.length ? ` (${warns.length} avertissement(s) de compilation)` : ''), 'ok');
  } else {
    const errs = (r.diagnostics || []).filter(d => d.severity === 'error').slice(0, 3).map(d => `${d.file}:${d.line} ${d.message}`).join('\n');
    toast('Le code ne compile pas :\n' + errs, 'err');
  }
}
