// Tester, exporter et publier : vérification (mêmes règles que la bibliothèque), paquet .zip, soumission.
import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast } from '../ui.js';
import { state } from '../app.js';
import { report } from '../pages/mods.js';

export async function render(body, ctx) {
  const checks = h('div.col', { style: { gap: '8px' } });
  const summary = h('div');
  let lastOk = false;
  const actions = h('div.col', { style: { gap: '10px' } });

  clear(body, h('div.pane', { style: { height: '100%', padding: '28px 34px' } },
    h('div', { style: { display: 'grid', gridTemplateColumns: 'minmax(0,1fr) 360px', gap: '34px', maxWidth: '1150px' } },
      h('div',
        h('div.row', h('h2', { style: { margin: 0 } }, 'Vérification'), h('div.spacer'), btn('Revérifier', { cls: 'sm', icon: 'refresh', onclick: run })),
        h('p.sub', { style: { margin: '6px 0 16px' } }, 'Les mêmes règles que la vérification automatique de la bibliothèque. Corrige les erreurs en rouge avant de publier.'),
        summary, checks),
      h('div.col', { style: { gap: '16px' } },
        h('div.card', h('h3', 'Tester'), h('p.small.muted', 'Installe le mod dans le jeu comme un vrai paquet (le code est compilé), puis lance le jeu.'),
          h('div.row.wrap', busyBtn('Installer et lancer', { cls: 'primary', icon: 'play', busyLabel: 'Installation…' }, async () => { const r = await call('projects.test', { id: ctx.id, launch: true }); report(r, 'Mod installé : le jeu démarre !'); }),
            busyBtn('Installer seulement', { icon: 'download' }, async () => { const r = await call('projects.test', { id: ctx.id, launch: false }); report(r, 'Mod installé dans le jeu.'); }))),
        h('div.card', h('h3', 'Partager'), actions)))));

  function drawActions() {
    clear(actions,
      h('p.small.muted', 'Exporte un fichier .zip à envoyer à tes amis : ils l\'installent avec « Mes mods › Installer un fichier .zip ».'),
      busyBtn('Exporter le .zip', { icon: 'download', disabled: !lastOk }, async () => { const z = await call('projects.export', { id: ctx.id }); toast('Paquet créé : ' + z, 'ok'); }),
      h('div.sep'),
      h('div.row', icon('shield'), h('b', 'Publier dans la bibliothèque')),
      h('div.steps.small',
        h('div', h('div', 'Le Studio crée le .zip et ouvre le formulaire de soumission sur GitHub (compte GitHub gratuit nécessaire).')),
        h('div', h('div', 'Glisse le .zip dans le formulaire (l\'Explorateur s\'ouvre dessus) et envoie.')),
        h('div', h('div', 'Le robot vérifie le mod et répond en quelques minutes ; un humain relit le contenu et le code.')),
        h('div', h('div', 'Une fois approuvé, le mod apparaît dans la bibliothèque de tout le monde.'))),
      busyBtn('Soumettre à la bibliothèque', { cls: 'primary', icon: 'send', disabled: !lastOk }, async () => { await call('projects.publish', { id: ctx.id }); toast('Formulaire ouvert dans ton navigateur : ajoute le .zip et envoie !', 'ok', 8000); }),
      h('p.small.muted', 'Règles : persos de 18 ans ou plus, pas de vraies personnes, pas d\'images explicites (règles de GitHub), pas de fichiers du jeu complets, code lisible et sans piège.'));
    actions.querySelectorAll('.row > svg').forEach(s => s.style.cssText = 'width:18px;height:18px;color:var(--accent)');
  }

  async function run() {
    clear(checks, [1, 2, 3].map(() => h('div.skeleton', { style: { height: '46px' } })));
    try {
      const r = await call('projects.validate', { id: ctx.id });
      lastOk = r.ok;
      const errors = r.issues.filter(i => i.level === 'error').length, warns = r.issues.filter(i => i.level === 'warning').length;
      clear(summary, h('div.card', { style: { marginBottom: '14px', borderColor: r.ok ? 'rgba(74,222,128,.3)' : 'rgba(248,113,113,.35)' } },
        h('div.row', h('span.badge.' + (r.ok ? 'green' : 'red'), r.ok ? '✓ Prêt à publier' : `${errors} erreur(s) à corriger`), warns ? h('span.badge.yellow', `${warns} remarque(s)`) : null, h('div.spacer'),
          h('span.small.muted', `${r.files} fichiers, ${(r.bytes / 1024 / 1024).toFixed(2)} Mo`)),
        h('div.small.muted', { style: { marginTop: '8px' } }, [r.characters.length && `Persos : ${r.characters.join(', ')}`, r.skins.length && `Skins : ${r.skins.join(', ')}`, r.accessories.length && `Accessoires : ${r.accessories.join(', ')}`, r.hasCode && 'Contient du code'].filter(Boolean).join('. '))));
      const items = r.issues.length ? r.issues : [{ level: 'ok', file: '', message: 'Tout est bon : aucun problème trouvé.' }];
      clear(checks, items.map(i => h('div.check.' + i.level, h('div.ic', { error: '!', warning: '?', info: 'i', ok: '✓' }[i.level]), h('div', h('div', i.message), i.file ? h('div.mono.muted', i.file) : null))));
    } catch (e) { clear(checks, h('div.check.error', h('div.ic', '!'), h('div', e.message))); lastOk = false; }
    drawActions();
  }

  drawActions();
  await run();
}
