// Éditeur d'accessoire : réglages + placement à la souris sur le perso.
import { call } from '../api.js';
import { h, clear, icon, btn, toast, confirmBox, debounce, field, sw } from '../ui.js';
import { CharacterStage, loadMeta, loadTabs, attachPoints, exportUrl, forget, loadImage } from './renderer.js';
import * as img from './imageops.js';
import { exportModels } from '../pages/home.js';

const LEWD = [['None', 'Aucune réaction'], ['Generic', 'Réaction normale'], ['Lewd', 'Réaction coquine']];

export async function render(body, ctx, item) {
  const d = Object.assign({ name: '', character: '*', tab: 'Hats', cost: 0, image: 'image.png', attachTo: 'head', position: { x: 0, y: 6 }, scale: 1, rotation: 0, pixelsPerUnit: 0, sortLike: '', sortingOrderOffset: 1, lewdness: 'Generic', flipX: false }, item.data || {});
  d.position = d.position || { x: 0, y: 0 };
  let imgVersion = Date.now();
  const hasImage = () => item.sprites.includes(d.image);

  const save = debounce(async () => {
    try { await call('projects.writeText', { id: ctx.id, path: `${item.path}/${item.file}`, text: JSON.stringify(d, null, 2) }); ctx.reload(); }
    catch (e) { toast(e.message, 'err'); }
  }, 450);

  const form = h('div.pane');
  const stageHost = h('div.stage');
  clear(body, h('div.editor2', form, stageHost));

  // persos possibles : tous, ceux du jeu, et les persos du projet
  const customChars = ctx.project.items.filter(i => i.kind === 'Characters').map(i => i.data || {});
  const previewBase = () => {
    if (['Jinx', 'Raven', 'Starfire'].includes(d.character)) return d.character;
    const c = customChars.find(c => c.name === d.character);
    return c ? c.base : 'Jinx';
  };
  const customItem = () => ctx.project.items.find(i => i.kind === 'Characters' && i.data?.name === d.character);

  let stage = null, nodes = [], tabsList = [];

  function imageUrl() { return `${ctx.project.baseUrl}${item.path.split('/').map(encodeURIComponent).join('/')}/${encodeURIComponent(d.image)}?v=${imgVersion}`; }

  async function setupStage() {
    if (stage) { stage.destroy(); stageHost.replaceChildren(); stage = null; }
    const base = previewBase();
    try { await loadMeta(base); }
    catch {
      clear(stageHost, h('div.note', h('div.col', { style: { alignItems: 'center' } }, h('h3', 'Modèles du jeu à préparer'), h('p.muted', 'Nécessaire pour l\'aperçu (environ 30 s, en arrière-plan).'),
        btn('Préparer les modèles', { cls: 'primary', icon: 'zap', onclick: async () => { try { await exportModels(); setupStage(); } catch (e) { toast(e.message, 'err'); } } }))));
      return;
    }
    const ci = customItem();
    stage = new CharacterStage(stageHost, {
      base,
      resolve: n => ci && ci.sprites.includes(`${n.texture}/${n.sprite}.png`) ? `${ctx.project.baseUrl}${ci.path.split('/').map(encodeURIComponent).join('/')}/${encodeURIComponent(n.texture)}/${encodeURIComponent(n.sprite)}.png` : exportUrl(base, n.texture, n.sprite),
      onAccessoryMove: (x, y) => { d.position = { x: +x.toFixed(3), y: +y.toFixed(3) }; px.value = d.position.x.toFixed(2); py.value = d.position.y.toFixed(2); save(); },
    });
    await stage.load();
    nodes = attachPoints(stage.meta, base);
    tabsList = await loadTabs(base);
    stageHost.append(h('div.tools', btn('', { cls: 'sm icon', icon: 'refresh', title: 'Recentrer sur l\'accessoire', onclick: () => focusAcc() })),
      );
    drawForm();
    await updateOverlay();
    focusAcc();
  }

  function findAttach(want) {
    if (!want) return null;
    want = want.replace(/\\/g, '/').replace(/^\/|\/$/g, '');
    return nodes.filter(n => n.path.split('/').pop().toLowerCase() === want.toLowerCase() || n.path.toLowerCase().endsWith('/' + want.toLowerCase())).sort((a, b) => a.path.length - b.path.length)[0] || null;
  }

  function attachValue(n) {
    const parts = n.path.split('/');
    for (let k = 1; k <= parts.length; k++) { const v = parts.slice(parts.length - k).join('/'); if (findAttach(v) === n) return v; }
    return n.path;
  }

  async function updateOverlay() {
    if (!stage) return;
    const n = findAttach(d.attachTo);
    const im = hasImage() ? await loadImage(imageUrl()) : null;
    const s = n ? stage.sprites.get(n.texture + '/' + n.sprite) : null;
    stage.accessory = n && im ? { img: im, attach: n, x: d.position.x, y: d.position.y, rot: d.rotation, scale: d.scale, ppu: d.pixelsPerUnit > 0 ? d.pixelsPerUnit : s?.ppu || 61.32, flipX: d.flipX } : null;
    stage.draw();
  }

  function focusAcc() {
    const n = findAttach(d.attachTo);
    if (!n || !stage) return;
    const r = n.rot * Math.PI / 180, lx = d.position.x * n.sx, ly = d.position.y * n.sy;
    const wx = n.x + lx * Math.cos(r) - ly * Math.sin(r), wy = n.y + lx * Math.sin(r) + ly * Math.cos(r);
    stage.focus((n.x + wx) / 2, (n.y + wy) / 2, /Head/i.test(n.path) ? 2.4 : 1.8);
  }

  // champs
  const num = (val, step, onv) => { const i = h('input.input.mono', { type: 'number', step, value: val }); i.addEventListener('input', () => { const v = parseFloat(i.value); if (!isNaN(v)) { onv(v); save(); updateOverlay(); } }); return i; };
  const px = num(d.position.x, 0.05, v => d.position.x = v);
  const py = num(d.position.y, 0.05, v => d.position.y = v);

  function drawForm() {
    const name = h('input.input', { value: d.name }); name.addEventListener('input', () => { d.name = name.value; save(); });
    const who = h('select.input', h('option', { value: '*' }, 'Tous les persos'), ['Jinx', 'Raven', 'Starfire'].map(b => h('option', { value: b }, b)), customChars.filter(c => c.name).map(c => h('option', { value: c.name }, c.name + ' (ton perso)')));
    who.value = d.character; if (who.selectedIndex < 0) who.value = '*';
    who.addEventListener('change', () => { d.character = who.value; save(); setupStage(); });
    const tab = h('select.input', tabsList.map(t => h('option', { value: t.title }, t.title)));
    tab.value = d.tab; if (tab.selectedIndex < 0 && tabsList[0]) { tab.value = tabsList[0].title; }
    tab.addEventListener('change', () => { d.tab = tab.value; save(); });
    const cost = h('input.input.mono', { type: 'number', min: 0, value: d.cost }); cost.addEventListener('input', () => { d.cost = Math.max(0, parseInt(cost.value) || 0); save(); });
    const attach = h('select.input', nodes.map((n, i) => h('option', { value: i }, `${n.path.split('/').pop()}  —  ${n.path.split('/').slice(-3, -1).join('/')}`)));
    const cur = findAttach(d.attachTo); if (cur) attach.value = nodes.indexOf(cur);
    attach.addEventListener('change', () => { d.attachTo = attachValue(nodes[+attach.value]); save(); updateOverlay(); focusAcc(); });
    const scale = h('input', { type: 'range', min: 0.05, max: 4, step: 0.01, value: d.scale });
    const scaleOut = h('output', (+d.scale).toFixed(2));
    scale.addEventListener('input', () => { d.scale = +scale.value; scaleOut.textContent = d.scale.toFixed(2); save(); updateOverlay(); });
    const rot = h('input', { type: 'range', min: -180, max: 180, step: 1, value: d.rotation });
    const rotOut = h('output', d.rotation + '°');
    rot.addEventListener('input', () => { d.rotation = +rot.value; rotOut.textContent = d.rotation + '°'; save(); updateOverlay(); });
    const sortLike = h('select.input', h('option', { value: '' }, '(automatique)'), [...new Set(tabsList.flatMap(t => t.items))].map(n => h('option', { value: n }, n)));
    sortLike.value = d.sortLike || ''; if (sortLike.selectedIndex < 0) { sortLike.append(h('option', { value: d.sortLike }, d.sortLike)); sortLike.value = d.sortLike; }
    sortLike.addEventListener('change', () => { d.sortLike = sortLike.value; save(); });
    const off = h('input.input.mono', { type: 'number', value: d.sortingOrderOffset }); off.addEventListener('input', () => { d.sortingOrderOffset = parseInt(off.value) || 0; save(); });
    const lewd = h('select.input', LEWD.map(([k, l]) => h('option', { value: k }, l))); lewd.value = d.lewdness;
    lewd.addEventListener('change', () => { d.lewdness = lewd.value; save(); });

    const imgBox = h('div', { style: { width: '110px', height: '110px', borderRadius: '12px', border: '1px solid var(--line)', display: 'grid', placeItems: 'center', background: 'repeating-conic-gradient(rgba(255,255,255,.05) 0 25%, transparent 0 50%) 0 0 / 14px 14px', flex: 'none' } },
      hasImage() ? h('img', { src: imageUrl(), style: { maxWidth: '96px', maxHeight: '96px' } }) : icon('image'));

    clear(form,
      h('h3', 'Accessoire'),
      h('div.col',
        field('Nom dans le menu', name),
        h('div.kv', field('Pour', who), field('Onglet', tab)),
        field('Prix', cost, '0 = gratuit et déjà possédé ; sinon il s\'achète dans la boutique du jeu.'),
        h('div.section-title', 'Image'),
        h('div.row', { style: { alignItems: 'flex-start', gap: '14px' } }, imgBox,
          h('div.col', { style: { gap: '8px' } },
            btn('Choisir une image', { cls: 'primary sm', icon: 'upload', onclick: pickImage }),
            btn('Ouvrir le fichier', { cls: 'sm', icon: 'folder', disabled: !hasImage(), onclick: () => call('projects.openFolder', { id: ctx.id, path: `${item.path}/${d.image}` }) }),
            h('span.small.muted', 'PNG transparent conseillé. Un fond uni est retiré tout seul.'))),
        h('div.section-title', 'Placement'),
        field('Accroché à', attach, 'La partie du corps qu\'il suit quand le perso bouge.'),
        h('p.small.muted', { style: { margin: 0 } }, 'Le plus simple : glisse l\'accessoire directement sur le perso, à droite. Molette pour zoomer, clic droit pour déplacer la vue.'),
        h('div.kv', field('Position X', px), field('Position Y', py)),
        h('div.slider-row', h('span', 'Taille'), scale, scaleOut),
        h('div.slider-row', h('span', 'Rotation'), rot, rotOut),
        h('div.row', sw(d.flipX, v => { d.flipX = v; save(); updateOverlay(); }), h('span', 'Miroir (gauche/droite)')),
        h('div.section-title', 'Affichage et réaction'),
        h('div.kv', field('Devant / derrière', sortLike, 'Se dessine comme cet objet.'), field('Décalage', off, '+1 devant, -1 derrière.')),
        field('Réaction du perso', lewd)));
    const ph = imgBox.querySelector('svg'); if (ph) ph.style.cssText = 'width:30px;height:30px;color:var(--text-3)';
  }

  async function pickImage() {
    const f = await call('files.pickImage', { title: 'Image de l\'accessoire' });
    if (!f) return;
    let c = img.toCanvas(await img.fromDataUrl(f.data));
    const bg = img.hasSolidBackground(c);
    if (bg && await confirmBox('Retirer le fond ?', 'L\'image n\'est pas transparente. Retirer le fond uni ?', 'Retirer le fond')) c = img.removeBackground(c, bg);
    else c = img.trim(c);
    c = img.fit(c, 1024);
    d.image = 'image.png';
    forget(imageUrl());
    await call('projects.writeImage', { id: ctx.id, path: `${item.path}/image.png`, data: c.toDataURL('image/png') });
    if (!item.sprites.includes('image.png')) item.sprites.push('image.png');
    imgVersion = Date.now();
    // taille de départ : environ 60 % de la largeur de la tête
    const n = findAttach(d.attachTo), s = n && stage ? stage.sprites.get(n.texture + '/' + n.sprite) : null;
    if (s && /head/i.test(n.sprite) && d.scale === 1) d.scale = +Math.min(4, Math.max(0.05, s.w * 0.6 / c.width)).toFixed(2);
    save(); drawForm(); await updateOverlay(); focusAcc();
    toast('Image ajoutée : glisse-la sur le perso pour la placer.', 'ok');
  }

  drawForm();
  await setupStage();
  const cleanup = () => { save.flush(); stage && stage.destroy(); };
  cleanup.flush = async () => save.flush();
  return cleanup;
}
