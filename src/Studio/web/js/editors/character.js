// Éditeur de personnage et de skin : liste des morceaux, aperçu du perso en entier, recoloration
// en direct, import d'images (fond retiré tout seul), fiche du perso.
import { call } from '../api.js';
import { h, clear, icon, btn, toast, confirmBox, debounce, field, sw, tabs } from '../ui.js';
import { CharacterStage, loadMeta, loadImage, forget, exportUrl, MAIN_TEXTURE } from './renderer.js';
import * as img from './imageops.js';
import { exportModels } from '../pages/home.js';

export async function render(body, ctx, item) {
  const isChar = item.kind === 'Characters';
  const data = Object.assign(isChar ? { name: '', base: 'Jinx', age: '21', breastSize: '', crime: '', isNew: true, renameInTexts: true } : { name: '', description: '', enabled: true }, item.data || {});
  let base = isChar ? data.base : guessSkinBase(item);
  let texture = MAIN_TEXTURE[base];
  let sprites = [];
  const versions = new Map();          // "tex/sprite" -> numéro de version (cache)
  const modified = new Set(item.sprites.map(s => s.replace(/\.png$/i, '')));
  let selected = [];
  let inspectorTab = 'part';
  let filter = '', onlyMod = false;

  const save = debounce(async () => {
    updatePlacard();
    try { await call('projects.writeText', { id: ctx.id, path: `${item.path}/${item.file}`, text: JSON.stringify(data, null, 2) }); ctx.reload(); }
    catch (e) { toast(e.message, 'err'); }
  }, 500);

  // ---- structure
  const partsGrid = h('div.parts');
  const search = h('input.input', { placeholder: 'Chercher (head, eye, brow…)' });
  const texSel = h('select.input', { style: { display: isChar ? 'none' : '' } });
  const baseSel = h('select.input', ['Jinx', 'Raven', 'Starfire'].map(b => h('option', b)));
  const stageHost = h('div.stage');
  const placard = h('div.placard', h('b'), h('span'));
  const updatePlacard = () => {
    placard.querySelector('b').textContent = (data.name || 'Sans nom').toUpperCase();
    placard.querySelector('span').textContent = isChar ? (data.crime ? data.crime : `D'après ${data.base}, ${data.age || '?'} ans`) : `Skin sur ${base}`;
  };
  const inspector = h('div');
  const counter = h('span.badge.accent');

  const left = h('div.pane.dark',
    h('div.row', h('h3', { style: { margin: 0 } }, 'Morceaux'), h('div.spacer'), counter),
    h('div.search', { style: { marginTop: '10px' } }, icon('search'), search),
    h('div.row', { style: { marginTop: '8px' } }, sw(false, v => { onlyMod = v; drawParts(); }), h('span.small.muted', 'Modifiés seulement')),
    isChar ? null : h('div.col', { style: { marginTop: '10px', gap: '6px' } }, h('span.small.muted', 'Perso à habiller'), baseSel, h('span.small.muted', 'Atlas'), texSel),
    partsGrid);
  const right = h('div.pane', inspector);
  clear(body, h('div.editor3', left, stageHost, right));

  // ---- aperçu
  let stage;
  async function setupStage() {
    if (stage) { stage.destroy(); stageHost.replaceChildren(); }
    try { await loadMeta(base); }
    catch {
      clear(stageHost, h('div.note', h('div.col', { style: { alignItems: 'center', maxWidth: '380px' } }, icon('layers'), h('h3', 'Modèles du jeu à préparer'),
        h('p.muted', 'Le Studio a besoin des sprites et des positions des persos. Ça prend environ 30 secondes : le jeu tourne en arrière-plan, sans fenêtre.'),
        btn('Préparer les modèles', { cls: 'primary', icon: 'zap', onclick: async e => { e.target.disabled = true; try { await exportModels(); setupStage(); } catch (err) { toast(err.message, 'err'); e.target.disabled = false; } } }))));
      stageHost.querySelector('svg').style.cssText = 'width:40px;height:40px;opacity:.5';
      return;
    }
    updatePlacard();
    stage = new CharacterStage(stageHost, { base, resolve: n => spriteUrl(n.texture, n.sprite), onPick: (key, e) => { const [t, s] = key.split('/'); if (t !== texture && !isChar) { texture = t; texSel.value = t; } pick(s, e.ctrlKey || e.shiftKey); } });
    await stage.load();
    stageHost.append(h('div.tools',
      btn('', { cls: 'sm icon', icon: 'refresh', title: 'Recadrer', onclick: () => stage.reset() }),
      btn('', { cls: 'sm icon', icon: 'image', title: 'Utiliser comme image du mod', onclick: async () => { const c = stage.snapshot(); await call('projects.writeImage', { id: ctx.id, path: 'preview.png', data: c.toDataURL('image/png') }); toast('Image du mod mise à jour.', 'ok'); } })),
      placard,
      );
    const textures = [...new Set(stage.nodes.map(n => n.texture))];
    clear(texSel, textures.map(t => h('option', { value: t }, t)));
    if (!textures.includes(texture)) texture = textures[0] || texture;
    texSel.value = texture;
    sprites = stage.meta.sprites.filter(s => s.texture === texture).sort((a, b) => a.name.localeCompare(b.name));
    drawParts();
    // centre sur la tête au départ
    const head = stage.nodes.find(n => n.sprite === 'head') || stage.nodes.find(n => /head/i.test(n.path));
    if (head) stage.focus(head.x, head.y - 1.2, 1.9);
  }

  function spriteUrl(tex, sprite) {
    const k = tex + '/' + sprite;
    if (modified.has(k)) return `${ctx.project.baseUrl}${item.path.split('/').map(encodeURIComponent).join('/')}/${encodeURIComponent(tex)}/${encodeURIComponent(sprite)}.png?v=${versions.get(k) || 0}`;
    return exportUrl(base, tex, sprite);
  }

  function drawParts() {
    const q = filter.toLowerCase();
    const list = sprites.filter(s => (!q || s.name.toLowerCase().includes(q)) && (!onlyMod || modified.has(texture + '/' + s.name)));
    counter.textContent = `${[...modified].length} modifié(s)`;
    clear(partsGrid, list.map(s => {
      const k = texture + '/' + s.name;
      return h('div.part' + (selected.includes(s.name) ? '.sel' : '') + (modified.has(k) ? '.mod' : ''), { title: `${s.name} (${s.w}×${s.h})`, onclick: e => pick(s.name, e.ctrlKey || e.shiftKey) },
        h('div.pimg', h('img', { src: spriteUrl(texture, s.name), loading: 'lazy' })), h('div.pname', s.name));
    }));
    if (!list.length) partsGrid.append(h('p.small.muted', { style: { gridColumn: '1/-1' } }, 'Aucun morceau.'));
  }

  function pick(name, add) {
    if (add) selected = selected.includes(name) ? selected.filter(x => x !== name) : [...selected, name];
    else selected = [name];
    if (stage) { stage.highlight = new Set(selected.map(s => texture + '/' + s)); stage.draw(); }
    inspectorTab = 'part';
    drawParts(); drawInspector();
  }

  // ---- inspecteur
  function drawInspector() {
    const t = tabs([['part', 'Morceau'], ['sheet', isChar ? 'Fiche du perso' : 'Skin']], inspectorTab, k => { inspectorTab = k; drawInspector(); });
    clear(inspector, t, h('div', { style: { height: '14px' } }), inspectorTab === 'sheet' ? sheet() : partPanel());
  }

  function sheet() {
    const inp = (k, ph) => { const i = h('input.input', { value: data[k] ?? '', placeholder: ph || '' }); i.addEventListener('input', () => { data[k] = i.value; save(); }); return i; };
    if (!isChar) {
      const d = h('textarea.input', { value: data.description || '' }); d.addEventListener('input', () => { data.description = d.value; save(); });
      return h('div.col', field('Nom du skin', inp('name')), field('Description', d), h('div.row', sw(data.enabled !== false, v => { data.enabled = v; save(); }), h('span', 'Activé par défaut')),
        h('p.small.muted', 'Un skin remplace des sprites du jeu partout où ils apparaissent. Tu peux habiller plusieurs persos dans le même skin (choisis le perso à gauche).'));
    }
    const age = h('input.input', { type: 'number', min: 18, value: parseInt(data.age) || 21 });
    age.addEventListener('input', () => { const v = parseInt(age.value); if (v >= 18) { data.age = String(v); save(); age.style.borderColor = ''; } else age.style.borderColor = 'var(--red)'; });
    const crime = h('textarea.input', { value: data.crime || '' }); crime.addEventListener('input', () => { data.crime = crime.value; save(); });
    baseSel.value = data.base;
    const bs = h('select.input', ['Jinx', 'Raven', 'Starfire'].map(b => h('option', b)));
    bs.value = data.base;
    bs.addEventListener('change', async () => {
      if (modified.size && !await confirmBox('Changer de perso de base ?', 'Les morceaux déjà modifiés viennent de l\'atlas de ' + data.base + ' : ils ne s\'appliqueront pas au nouveau perso.', 'Changer')) { bs.value = data.base; return; }
      data.base = bs.value; base = data.base; texture = MAIN_TEXTURE[base]; save(); setupStage();
    });
    return h('div.col',
      field('Nom', inp('name', 'Nom affiché dans la sélection')),
      h('div.kv', field('Basé sur', bs), field('Âge', age, '18 ans minimum')),
      field('Poitrine', inp('breastSize', 'Texte libre')),
      field('Crime', crime),
      h('div.row', sw(data.isNew !== false, v => { data.isNew = v; save(); }), h('span', 'Badge « NEW! » dans la sélection')),
      h('div.row', sw(data.renameInTexts !== false, v => { data.renameInTexts = v; save(); }), h('span', `Remplacer « ${data.base} » par son nom dans les dialogues`)),
      h('p.small.muted', 'Le perso a sa propre sauvegarde. Le corps, les animations et les voix viennent du perso de base.'));
  }

  let recolorState = null;

  function partPanel() {
    if (!selected.length) return h('div.empty', { style: { padding: '30px 10px' } }, icon('layers'), h('h3', 'Choisis un morceau'), h('p.small', 'Clique dans la liste ou directement sur le perso. Ctrl+clic pour en prendre plusieurs, par exemple les cheveux et les sourcils. Molette pour zoomer, double-clic pour recadrer.'));
    const first = sprites.find(s => s.name === selected[0]);
    const before = h('div.box', h('img', { src: exportUrl(base, texture, selected[0]) }));
    const after = h('div.box', h('img', { src: spriteUrl(texture, selected[0]) }));
    const anyMod = selected.some(s => modified.has(texture + '/' + s));
    const col = h('div.col',
      h('div.row', h('b', selected.length === 1 ? selected[0] : `${selected.length} morceaux`), h('div.spacer'), first ? h('span.badge', `${first.w}×${first.h}`) : null),
      h('div.compare', h('div', before, h('div.cap', 'Original')), h('div', after, h('div.cap', 'Dans ton mod'))),
      h('div.section-title', 'Modifier'),
      h('div.grid.c2', { style: { gap: '8px' } },
        btn('Recolorer', { cls: 'primary', icon: 'palette', onclick: () => { recolorState = recolorState || defaultsFor(); drawInspector(); } }),
        btn('Importer', { icon: 'upload', title: 'Remplacer par une image', onclick: importImage, disabled: selected.length > 1 }),
        btn('Ouvrir', { icon: 'folder', title: 'Montrer le fichier dans l\'Explorateur', onclick: openFile, disabled: !anyMod || selected.length > 1 }),
        btn('Réinitialiser', { cls: 'danger', icon: 'undo', title: 'Revenir à l\'image du jeu', onclick: resetParts, disabled: !anyMod })));
    if (recolorState) col.append(recolorPanel(after));
    else col.append(h('p.small.muted', { style: { marginTop: '6px' } }, 'Astuce : pour redessiner un morceau avec une IA ou un logiciel de dessin, pars de l\'original (même cadrage) : le fond uni est retiré tout seul à l\'import.'));
    return col;
  }

  function defaultsFor() {
    const im = stage?.images.get(texture + '/' + selected[0]);
    const dom = im ? img.dominantHue(im) : -1;
    return dom < 0 ? { all: true, from: 0, to: 360, hue: 200, mode: 'set', sat: 100, bri: 100 } : { all: false, from: (dom + 325) % 360, to: (dom + 35) % 360, hue: (dom + 180) % 360, mode: 'set', sat: 100, bri: 100 };
  }

  function recolorPanel(afterBox) {
    const s = recolorState;
    const out = {};
    const slider = (k, label, min, max, cls = '') => {
      const r = h('input' + (cls ? '.' + cls : ''), { type: 'range', min, max, value: s[k] });
      out[k] = h('output', s[k] + (k === 'sat' || k === 'bri' ? '%' : '°'));
      r.addEventListener('input', () => { s[k] = +r.value; out[k].textContent = r.value + (k === 'sat' || k === 'bri' ? '%' : '°'); live(); });
      return h('div.slider-row', h('span', label), r, out[k]);
    };
    const strip = h('div', { style: { height: '10px', borderRadius: '5px', margin: '2px 0 4px 102px' } });
    const paintStrip = () => {
      const stops = [];
      for (let x = 0; x <= 360; x += 10) { const on = s.all || img.inRange(x, s.from, s.to); stops.push(`hsl(${x} ${on ? 85 : 15}% ${on ? 55 : 28}%) ${x / 3.6}%`); }
      strip.style.background = `linear-gradient(90deg, ${stops.join(',')})`;
    };
    let raf = 0;
    const live = () => {
      paintStrip();
      cancelAnimationFrame(raf);
      raf = requestAnimationFrame(() => {
        for (const name of selected) {
          const k = texture + '/' + name, src = stage?.images.get(k);
          if (!src) continue;
          stage.overrides.set(k, img.recolor(src, s));
        }
        stage?.draw();
        const c = stage?.overrides.get(texture + '/' + selected[0]);
        if (c) { const cv = img.toCanvas(c); cv.style.cssText = 'max-width:92%;max-height:120px'; afterBox.replaceChildren(cv); }
      });
    };
    const allSw = sw(s.all, v => { s.all = v; live(); });
    const panel = h('div.card', { style: { marginTop: '12px', padding: '14px' } },
      h('div.row', icon('palette'), h('b', 'Recolorer'), h('div.spacer'), allSw, h('span.small.muted', 'Toutes les couleurs')),
      h('div.col', { style: { gap: '8px', marginTop: '12px' } },
        slider('from', 'Couleurs de', 0, 360, 'hue'), slider('to', 'à', 0, 360, 'hue'), strip,
        slider('hue', 'Nouvelle teinte', 0, 360, 'hue'), slider('sat', 'Saturation', 0, 200), slider('bri', 'Luminosité', 20, 200)),
      h('div.row', { style: { marginTop: '12px', justifyContent: 'flex-end' } },
        btn('Annuler', { cls: 'sm ghost', onclick: () => { recolorState = null; selected.forEach(n => stage?.overrides.delete(texture + '/' + n)); stage?.draw(); drawInspector(); } }),
        btn('Appliquer', { cls: 'sm primary', icon: 'check', onclick: applyRecolor })));
    panel.querySelector('svg').style.cssText = 'width:18px;height:18px;color:var(--accent)';
    setTimeout(live, 0);
    return panel;
  }

  async function applyRecolor() {
    try {
      for (const name of selected) {
        const k = texture + '/' + name;
        const c = stage.overrides.get(k) || img.recolor(stage.images.get(k), recolorState);
        await writeSprite(name, c);
        stage.overrides.delete(k);
      }
      recolorState = null;
      toast(`${selected.length} morceau(x) recoloré(s).`, 'ok');
      await afterWrite();
    } catch (e) { toast(e.message, 'err'); }
  }

  async function writeSprite(name, canvas) {
    const k = texture + '/' + name;
    const path = `${item.path}/${texture}/${name}.png`;
    await call('projects.writeImage', { id: ctx.id, path, data: canvas.toDataURL('image/png') });
    modified.add(k);
    versions.set(k, Date.now());
  }

  async function afterWrite() {
    for (const n of selected) forget(spriteUrl(texture, n));
    await stage?.refreshImages();
    drawParts(); drawInspector();
    ctx.reload();
  }

  async function importImage() {
    const s = sprites.find(x => x.name === selected[0]);
    const f = await call('files.pickImage', { title: `Image pour « ${s.name} » (${s.w}×${s.h} px)` });
    if (!f) return;
    let c = img.toCanvas(await img.fromDataUrl(f.data));
    const bg = img.hasSolidBackground(c);
    if (bg && await confirmBox('Retirer le fond ?', 'Cette image a un fond uni (par exemple une image générée sur fond vert). Le rendre transparent ?', 'Retirer le fond')) {
      // on garde le cadrage : on retire le fond sans recadrer
      const keyed = img.removeBackground(c, bg);
      if (Math.abs(keyed.width / keyed.height - s.w / s.h) / (s.w / s.h) < 0.15 && keyed.width < c.width * 0.95) c = keyed; else c = untrimmedKey(c, bg);
    }
    if (Math.abs(c.width / c.height - s.w / s.h) / (s.w / s.h) > 0.08 &&
      !await confirmBox('Proportions différentes', `L'image fait ${c.width}×${c.height}, le morceau ${s.w}×${s.h}. Elle va être étirée pour remplir le même cadre. Pour un résultat propre, pars de l'original pour garder le cadrage.`, 'Continuer')) return;
    await writeSprite(s.name, img.toCanvas(c, s.w, s.h));
    toast('Image importée.', 'ok');
    await afterWrite();
  }

  function untrimmedKey(c, bg) {
    const k = img.removeBackground(c, bg); // recadré : on le replace dans le cadre d'origine
    const o = document.createElement('canvas'); o.width = c.width; o.height = c.height;
    const x = o.getContext('2d'); x.drawImage(c, 0, 0);
    const id = x.getImageData(0, 0, o.width, o.height), d = id.data;
    const green = bg[1] > 180 && bg[0] < 100 && bg[2] < 100;
    for (let i = 0; i < d.length; i += 4) {
      const r = d[i], g = d[i + 1], b = d[i + 2];
      let a = green ? Math.min(1, Math.max(0, 1 - ((g - Math.max(r, b)) - 30) / 90)) : Math.min(1, Math.max(0, (Math.sqrt((r - bg[0]) ** 2 + (g - bg[1]) ** 2 + (b - bg[2]) ** 2) - 25) / 35));
      if (green && a < 1) d[i + 1] = Math.min(g, Math.max(r, b));
      d[i + 3] *= a;
    }
    x.putImageData(id, 0, 0);
    return o;
  }

  async function openFile() { await call('projects.openFolder', { id: ctx.id, path: `${item.path}/${texture}/${selected[0]}.png` }); }

  async function resetParts() {
    const mods = selected.filter(s => modified.has(texture + '/' + s));
    if (!await confirmBox('Remettre l\'original ?', `${mods.length} morceau(x) reviennent à l'image du jeu. Les fichiers modifiés partent dans la corbeille.`, 'Remettre', true)) return;
    for (const s of mods) { await call('projects.delete', { id: ctx.id, path: `${item.path}/${texture}/${s}.png` }); modified.delete(texture + '/' + s); }
    toast('Original remis.', 'ok');
    await afterWrite();
  }

  // ---- événements
  search.addEventListener('input', () => { filter = search.value; drawParts(); });
  texSel.addEventListener('change', () => { texture = texSel.value; selected = []; sprites = stage.meta.sprites.filter(s => s.texture === texture).sort((a, b) => a.name.localeCompare(b.name)); drawParts(); drawInspector(); });
  baseSel.value = base;
  baseSel.addEventListener('change', () => { base = baseSel.value; texture = MAIN_TEXTURE[base]; selected = []; setupStage(); drawInspector(); });

  drawInspector();
  await setupStage();
  if (!item.sprites.length && isChar) { inspectorTab = 'sheet'; drawInspector(); }

  const cleanup = () => { save.flush && save.flush(); stage && stage.destroy(); };
  cleanup.flush = async () => save.flush && save.flush();
  return cleanup;
}

function guessSkinBase(item) {
  for (const [b, t] of Object.entries(MAIN_TEXTURE)) if (item.sprites.some(s => s.startsWith(t + '/'))) return b;
  return 'Jinx';
}
