// Créer : liste des projets + espace de travail d'un projet (arbre à gauche, éditeur à droite).
import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast, modal, confirmBox, promptBox, timeAgo } from '../ui.js';
import { state, go } from '../app.js';
import { report } from './mods.js';
import * as ModInfo from '../editors/modinfo.js';
import * as CharEditor from '../editors/character.js';
import * as AccEditor from '../editors/accessory.js';
import * as CodeEditor from '../editors/code.js';
import * as Publish from '../editors/publish.js';

const TEMPLATES = [
  ['character', 'user', 'Personnage', 'Un nouveau perso basé sur Jinx, Raven ou Starfire'],
  ['skin', 'shirt', 'Skin', 'Change les vêtements ou les couleurs d\'un perso'],
  ['accessory', 'gem', 'Accessoire', 'Chapeau, bijou, lunettes… à équiper en jeu'],
  ['code', 'code', 'Code C#', 'Un plugin qui modifie le jeu (Harmony, menus…)'],
  ['empty', 'box', 'Vide', 'Pars de zéro et ajoute ce que tu veux'],
];

export function newProjectDialog() {
  let template = 'character';
  return modal(close => {
    const name = h('input.input', { placeholder: 'Ex : Séléné, Tenue de plage, Mode facile…' });
    const author = h('input.input', { value: state.info.settings.Author || '', placeholder: 'Ton pseudo' });
    const grid = h('div.template-grid');
    const draw = () => clear(grid, TEMPLATES.map(([k, ic, t, d]) => h('div.template' + (k === template ? '.active' : ''), { onclick: () => { template = k; draw(); } }, icon(ic), h('b', t), h('span', d))));
    draw();
    const create = async () => {
      if (!name.value.trim()) { name.focus(); return; }
      try {
        const p = await call('projects.create', { name: name.value.trim(), author: author.value.trim(), template });
        state.info.settings.Author = author.value.trim();
        close(p); go('create/' + p.id);
      } catch (e) { toast(e.message, 'err'); }
    };
    name.addEventListener('keydown', e => { if (e.key === 'Enter') create(); });
    return [h('h2', 'Nouveau mod'), h('p.sub', { style: { marginBottom: '14px' } }, 'Choisis un point de départ : tu pourras tout ajouter ensuite (persos, skins, accessoires et code dans le même mod).'),
      h('div.kv', h('label.field', 'Nom du mod', name), h('label.field', 'Auteur', author)), grid,
      h('div.foot', btn('Annuler', { cls: 'ghost', onclick: () => close() }), btn('Créer le mod', { cls: 'primary', icon: 'sparkles', onclick: create }))];
  }, { wide: true });
}

export async function render(view, [id, ...sel]) {
  if (id) return workspace(view, id, sel.join('/'));
  const grid = h('div.grid.auto');
  clear(view,
    h('div.page-head', h('div', h('h1', 'Créer'), h('p.sub', 'Tes projets de mods. Teste-les dans le jeu, exporte-les ou publie-les dans la bibliothèque.')),
      h('div.actions', btn('Ouvrir le dossier', { icon: 'folder', onclick: () => call('projects.openRoot') }), btn('Nouveau mod', { cls: 'primary', icon: 'create', onclick: () => newProjectDialog() }))),
    grid);
  const list = await call('projects.list');
  if (!list.length) { clear(grid, h('div.empty', { style: { gridColumn: '1/-1' } }, icon('brush'), h('h3', 'Aucun projet pour l\'instant'), h('p', 'Un mod peut contenir des personnages, des skins, des accessoires et du code.'), btn('Créer mon premier mod', { cls: 'primary', icon: 'create', onclick: () => newProjectDialog() }))); return; }
  clear(grid, h('div.card.hover', { style: { display: 'grid', placeItems: 'center', minHeight: '230px', borderStyle: 'dashed' }, onclick: () => newProjectDialog() }, h('div.col', { style: { alignItems: 'center', color: 'var(--text-2)' } }, icon('create'), h('b', 'Nouveau mod'))),
    list.map(p => h('div.card.hover.mod-card', { onclick: () => go('create/' + p.id) },
      h('div.thumb', p.preview ? h('img', { src: p.preview }) : icon('brush', 'ph')),
      h('div.body', h('div.row', h('div.title', p.name), h('div.spacer'), h('span.badge', 'v' + p.version)), h('div.small.muted', `${p.id} · ${timeAgo(p.modified)}`), h('div.desc', p.description || 'Pas encore de description.')))));
  grid.firstChild.querySelector('svg').style.cssText = 'width:30px;height:30px';
}

// ------------------------------------------------------------------ espace de travail

async function workspace(view, id, selPath) {
  view.classList.add('full');
  let project;
  try { project = await call('projects.get', { id }); }
  catch (e) { clear(view, h('div.empty', icon('x'), h('h3', 'Projet introuvable'), h('p', e.message), btn('Retour', { onclick: () => go('create') }))); return; }
  call('settings.set', { lastProject: id });

  const tree = h('div.ws-tree');
  const body = h('div.ws-body');
  const nameEl = h('span.pname', project.manifest.name);
  const verEl = h('span.badge', 'v' + project.manifest.version);
  let editorCleanup = null;
  let current = selPath || 'info';

  const reload = async () => { project = await call('projects.get', { id }); nameEl.textContent = project.manifest.name; verEl.textContent = 'v' + project.manifest.version; drawTree(); };

  const ctx = {
    id, get project() { return project; }, reload,
    open: path => select(path),
    setDirty: () => { },
  };

  function treeItem(path, ic, label) {
    return h('div.tree-item' + (current === path ? '.active' : ''), { onclick: () => select(path) }, icon(ic), h('span.ti-label', label));
  }

  function group(title, kind, ic, items, addFn) {
    return h('div.tree-group', h('div.tree-title', title, addFn ? h('button', { title: 'Ajouter', onclick: addFn }, icon('create')) : null), items);
  }

  function drawTree() {
    const by = k => project.items.filter(i => i.kind === k);
    const code = project.files.filter(f => f.startsWith('src/') && f.endsWith('.cs'));
    clear(tree,
      group('Mod', null, null, [treeItem('info', 'info', 'Infos et aperçu'), treeItem('publish', 'send', 'Tester et publier')]),
      group('Personnages', 'Characters', 'user', by('Characters').map(i => treeItem(i.path, 'user', i.data?.name || i.folder)), () => addItem('Characters')),
      group('Skins', 'Skins', 'shirt', by('Skins').map(i => treeItem(i.path, 'shirt', i.data?.name || i.folder)), () => addItem('Skins')),
      group('Accessoires', 'Accessories', 'gem', by('Accessories').map(i => treeItem(i.path, 'gem', i.data?.name || i.folder)), () => addItem('Accessories')),
      group('Code', null, null, code.map(f => treeItem(f, 'code', f.slice(4))), addCode));
  }

  async function addItem(kind) {
    const label = { Characters: 'Nouveau personnage', Skins: 'Nouveau skin', Accessories: 'Nouvel accessoire' }[kind];
    let base = 'Jinx';
    const res = await modal(close => {
      const name = h('input.input', { placeholder: 'Nom' });
      const baseSel = h('select.input', ['Jinx', 'Raven', 'Starfire'].map(b => h('option', b)));
      const ok = () => name.value.trim() && close({ name: name.value.trim(), base: baseSel.value });
      name.addEventListener('keydown', e => e.key === 'Enter' && ok());
      return [h('h2', label), h('div.col', { style: { marginTop: '14px' } }, h('label.field', 'Nom', name), kind === 'Characters' ? h('label.field', 'Basé sur', baseSel, h('span.hint', 'Le corps, les animations et les voix viennent de ce perso.')) : null),
        h('div.foot', btn('Annuler', { cls: 'ghost', onclick: () => close() }), btn('Ajouter', { cls: 'primary', onclick: ok }))];
    });
    if (!res) return;
    try {
      const r = await call('projects.addItem', { id, kind, name: res.name, base: res.base });
      await reload();
      select(r.path);
    } catch (e) { toast(e.message, 'err'); }
  }

  async function addCode() {
    const has = project.files.some(f => f.startsWith('src/'));
    const name = await promptBox('Nouveau fichier de code', 'Nom du fichier', has ? 'MonPatch.cs' : 'Plugin.cs', 'Créer');
    if (!name) return;
    const file = 'src/' + name.replace(/[^\w.-]/g, '').replace(/(\.cs)?$/, '.cs');
    const cls = file.slice(4, -3).replace(/^\d/, 'C$&');
    const tpl = has
      ? `using HarmonyLib;\nusing UnityEngine;\n\nnamespace ${project.manifest.name.replace(/[^\w]/g, '') || 'MonMod'}\n{\n    internal static class ${cls}\n    {\n    }\n}\n`
      : null;
    try {
      if (tpl) await call('projects.writeText', { id, path: file, text: tpl });
      else await call('projects.writeText', { id, path: file, text: CodeEditor.pluginTemplate(project.manifest) });
      await reload(); select(file);
    } catch (e) { toast(e.message, 'err'); }
  }

  async function select(path) {
    current = path;
    drawTree();
    if (editorCleanup) { try { await editorCleanup(); } catch { } editorCleanup = null; }
    clear(body);
    history.replaceState(null, '', '#/create/' + encodeURIComponent(id) + (path && path !== 'info' ? '/' + path : ''));
    try {
      if (path === 'info') editorCleanup = await ModInfo.render(body, ctx);
      else if (path === 'publish') editorCleanup = await Publish.render(body, ctx);
      else if (path.startsWith('src/')) editorCleanup = await CodeEditor.render(body, ctx, path);
      else {
        const item = project.items.find(i => i.path === path);
        if (!item) { select('info'); return; }
        if (item.kind === 'Accessories') editorCleanup = await AccEditor.render(body, ctx, item);
        else editorCleanup = await CharEditor.render(body, ctx, item);
      }
    } catch (e) { clear(body, h('div.empty', icon('x'), h('h3', 'Erreur'), h('p', e.message))); console.error(e); }
  }

  const head = h('div.ws-head',
    btn('', { cls: 'sm icon ghost', icon: 'undo', title: 'Tous les projets', onclick: () => go('create') }),
    nameEl, verEl, h('span.muted.small.mono', id), h('div.spacer'),
    btn('Dossier', { cls: 'sm ghost', icon: 'folder', onclick: () => call('projects.openFolder', { id, path: '' }) }),
    busyBtn('Tester dans le jeu', { cls: 'sm primary', icon: 'play', busyLabel: 'Installation…' }, async () => {
      if (editorCleanup && editorCleanup.flush) await editorCleanup.flush();
      const r = await call('projects.test', { id, launch: true });
      report(r, 'Mod installé : le jeu démarre !');
      if (!r.ok) select(project.files.find(f => f.startsWith('src/')) || 'publish');
    }),
    btn('Supprimer', { cls: 'sm ghost danger', icon: 'trash', onclick: async () => {
      if (!await confirmBox('Supprimer le projet ?', `« ${project.manifest.name} » part dans la corbeille (récupérable). Le mod installé dans le jeu n'est pas touché.`, 'Supprimer', true)) return;
      await call('projects.deleteProject', { id }); toast('Projet supprimé.', 'ok'); go('create');
    } }));

  clear(view, h('div.ws', tree, h('div.ws-main', head, body)));
  drawTree();
  await select(current);
  return () => { if (editorCleanup) editorCleanup(); };
}
