// Infos du mod : nom, version, auteur, description, catégories, image.
import { call } from '../api.js';
import { h, clear, icon, btn, toast, debounce, field } from '../ui.js';
import * as img from './imageops.js';

const TAGS = ['personnage', 'skin', 'accessoire', 'code', 'gameplay', 'interface', 'humour'];

export async function render(body, ctx) {
  const m = JSON.parse(JSON.stringify(ctx.project.manifest));
  m.tags = m.tags || [];
  const save = debounce(async () => {
    try { await call('projects.writeText', { id: ctx.id, path: 'mod.json', text: JSON.stringify(m, null, 2) }); await ctx.reload(); }
    catch (e) { toast(e.message, 'err'); }
  }, 500);

  const inp = (k, ph) => { const i = h('input.input', { value: m[k] || '', placeholder: ph || '' }); i.addEventListener('input', () => { m[k] = i.value; save(); }); return i; };
  const version = h('input.input.mono', { value: m.version });
  version.addEventListener('input', () => { const ok = /^\d+\.\d+\.\d+$/.test(version.value); version.style.borderColor = ok ? '' : 'var(--red)'; if (ok) { m.version = version.value; save(); } });
  const bump = (i) => { const p = m.version.split('.').map(Number); p[i]++; for (let j = i + 1; j < 3; j++) p[j] = 0; m.version = p.join('.'); version.value = m.version; save(); };
  const desc = h('textarea.input', { value: m.description || '', placeholder: 'Ce que fait ton mod, comment l\'utiliser…', style: { minHeight: '120px' } });
  desc.addEventListener('input', () => { m.description = desc.value; save(); });
  const chips = h('div.chips');
  const drawChips = () => clear(chips, TAGS.map(t => h('button.chip' + (m.tags.includes(t) ? '.active' : ''), { onclick: () => { m.tags = m.tags.includes(t) ? m.tags.filter(x => x !== t) : [...m.tags, t]; drawChips(); save(); } }, t)));
  drawChips();

  const preview = h('div', { style: { width: '100%', aspectRatio: '1', borderRadius: '16px', border: '1px solid var(--line)', overflow: 'hidden', display: 'grid', placeItems: 'center', background: 'linear-gradient(135deg,#2a2236,#1a1622)' } });
  const drawPreview = () => clear(preview, ctx.project.preview ? h('img', { src: ctx.project.preview, style: { width: '100%', height: '100%', objectFit: 'cover' } }) : h('div.col', { style: { alignItems: 'center', color: 'var(--text-3)' } }, icon('image'), h('span.small', 'Pas encore d\'image')));
  drawPreview();

  const counts = k => ctx.project.items.filter(i => i.kind === k).length;
  const code = ctx.project.files.filter(f => f.startsWith('src/')).length;

  clear(body, h('div.pane', { style: { height: '100%', padding: '28px 34px' } },
    h('div', { style: { display: 'grid', gridTemplateColumns: 'minmax(0,1fr) 300px', gap: '34px', maxWidth: '1100px' } },
      h('div.col', { style: { gap: '16px' } },
        h('h2', { style: { margin: 0 } }, 'Infos du mod'),
        field('Nom', inp('name')),
        h('div.kv', field('Auteur', inp('author', 'Ton pseudo')),
          field('Version', h('div.row', version, btn('+1', { cls: 'sm', title: 'Petite correction (1.0.0 → 1.0.1)', onclick: () => bump(2) }), btn('+0.1', { cls: 'sm', title: 'Nouveautés (1.0.0 → 1.1.0)', onclick: () => bump(1) })), 'Augmente-la à chaque nouvelle publication.')),
        field('Description', desc, 'Affichée dans la bibliothèque.'),
        h('label.field', 'Catégories', chips),
        h('div.card', h('div.row', { style: { gap: '22px' } },
          stat('user', counts('Characters'), 'personnage(s)'), stat('shirt', counts('Skins'), 'skin(s)'), stat('gem', counts('Accessories'), 'accessoire(s)'), stat('code', code, 'fichier(s) de code'))),
        h('p.small.muted', `Identifiant : ${m.id} (ne change jamais, c'est lui qui relie les mises à jour)`)),
      h('div.col', { style: { gap: '10px' } },
        h('h3', 'Image du mod'), preview,
        btn('Choisir une image', { icon: 'upload', onclick: async () => {
          const f = await call('files.pickImage', { title: 'Image du mod (carrée de préférence)' });
          if (!f) return;
          const src = await img.fromDataUrl(f.data);
          const s = Math.min(src.width, src.height);
          const c = document.createElement('canvas'); c.width = c.height = Math.min(640, s);
          c.getContext('2d').drawImage(src, (src.width - s) / 2, (src.height - s) / 2, s, s, 0, 0, c.width, c.height);
          await call('projects.writeImage', { id: ctx.id, path: 'preview.png', data: c.toDataURL('image/png') });
          await ctx.reload(); drawPreview(); toast('Image mise à jour.', 'ok');
        } }),
        h('p.small.muted', 'Astuce : dans l\'éditeur d\'un perso, le bouton image de l\'aperçu utilise ce que tu vois comme image du mod.')))));
  body.querySelectorAll('.card svg').forEach(s => s.style.cssText = 'width:20px;height:20px;color:var(--accent)');
  const cleanup = () => save.flush();
  cleanup.flush = async () => save.flush();
  return cleanup;
}

function stat(ic, n, label) { return h('div.row', icon(ic), h('div', h('b', { style: { fontSize: '18px' } }, n), ' ', h('span.small.muted', label))); }
