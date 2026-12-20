import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast, sw, field, debounce } from '../ui.js';
import { state, refreshStatus } from '../app.js';
import { exportModels } from './home.js';

export async function render(view) {
  const s = await refreshStatus();
  const set = async patch => { try { state.info.settings = await call('settings.set', patch); } catch (e) { toast(e.message, 'err'); } };
  const author = h('input.input', { value: state.info.settings.Author || '', placeholder: 'Ton pseudo' });
  const saveAuthor = debounce(() => set({ author: author.value.trim() }), 500);
  author.addEventListener('input', saveAuthor);

  const row = (ic, title, text, right) => h('div.list-item', h('div.li-thumb', icon(ic)), h('div.li-main', h('b', title), h('span', text)), right);

  clear(view,
    h('div.page-head', h('div', h('h1', 'Paramètres'), h('p.sub', 'Jeu, dossiers, mises à jour.'))),
    h('div', { style: { maxWidth: '900px' } },
      h('h2', 'Jeu'),
      h('div.col',
        row('folder', 'Dossier du jeu', s.found ? s.path : 'Introuvable', h('div.row', s.found ? btn('Ouvrir', { cls: 'sm ghost', onclick: () => call('game.openFolder') }) : null,
          btn('Changer', { cls: 'sm', onclick: async () => { try { if (await call('game.pick')) { toast('Dossier du jeu enregistré.', 'ok'); render(view); } } catch (e) { toast(e.message, 'err'); } } }))),
        row('plug', 'Installation dans le jeu', s.found ? `BepInEx ${s.bepinex || 'absent'}, plugins du Studio ${s.runtime?.content ? 'installés' : 'absents'}${s.tmsVersion ? ' (version ' + s.tmsVersion + ')' : ''}` : '—',
          busyBtn('Réparer', { cls: 'sm', busyLabel: 'Réparation…', disabled: !s.found }, async () => { await call('game.repair'); toast('Installation réparée.', 'ok'); render(view); })),
        row('layers', 'Modèles des persos', s.exportReady ? 'Exportés (sprites et positions des 3 persos)' : 'À préparer pour les éditeurs',
          busyBtn(s.exportReady ? 'Refaire' : 'Préparer', { cls: 'sm', busyLabel: 'Export…', disabled: !s.found }, async () => { await exportModels(); render(view); })),
        row('file', 'Journal du jeu', 'BepInEx\\LogOutput.log : utile si un mod ne marche pas', btn('Ouvrir', { cls: 'sm ghost', disabled: !s.logFile, onclick: () => call('game.openLog') }))),

      h('h2', { style: { marginTop: '30px' } }, 'Création'),
      h('div.col',
        row('user', 'Pseudo', 'Utilisé comme auteur de tes nouveaux mods', h('div', { style: { width: '240px' } }, author)),
        row('folder', 'Dossier des projets', state.info.projectsDir, h('div.row', btn('Ouvrir', { cls: 'sm ghost', onclick: () => call('projects.openRoot') }),
          btn('Changer', { cls: 'sm', onclick: async () => { const p = await call('settings.pickProjects'); if (p) { await set({ projectsPath: p }); state.info = await call('app.info'); toast('Dossier des projets changé.', 'ok'); render(view); } } })))),

      h('h2', { style: { marginTop: '30px' } }, 'Application'),
      h('div.col',
        row('sparkles', 'Mises à jour automatiques', 'Vérifie s\'il y a une nouvelle version à chaque lancement', sw(state.info.settings.CheckUpdates, v => set({ checkUpdates: v }))),
        row('refresh', `Version ${state.info.version}`, state.update ? (state.update.available ? `Version ${state.update.latest} disponible` : 'Tu as la dernière version') : 'Pas encore vérifié',
          busyBtn('Vérifier', { cls: 'sm' }, async () => { const u = await call('update.check'); state.update = u; toast(u.available ? `Version ${u.latest} disponible : le bandeau en haut permet de l'installer.` : 'Tu as la dernière version.', u.available ? 'info' : 'ok'); if (u.available) location.reload(); else render(view); })),
        row('eye', 'Réduire les animations', 'Interface plus sobre', sw(state.info.settings.ReduceMotion, v => { set({ reduceMotion: v }); document.body.classList.toggle('reduce-motion', v); })),
        row('github', 'Projet open source', `github.com/${state.info.repo}`, h('div.row',
          btn('Dépôt', { cls: 'sm ghost', icon: 'external', onclick: () => call('shell.open', { url: `https://github.com/${state.info.repo}` }) }),
          btn('Signaler un bug', { cls: 'sm ghost', onclick: () => call('shell.open', { url: `https://github.com/${state.info.repo}/issues/new?template=bug.yml` }) }))))));
}
