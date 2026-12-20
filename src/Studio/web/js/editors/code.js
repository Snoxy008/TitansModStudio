// Éditeur de code C# (Monaco, le moteur de VS Code) : onglets, sauvegarde auto, compilation intégrée,
// erreurs cliquables, autocomplétion avec les classes du jeu, de Unity, de BepInEx et Harmony.
import { call } from '../api.js';
import { h, clear, icon, btn, busyBtn, toast, debounce, modal } from '../ui.js';

let monacoReady = null;
let symbols = null;
let completionRegistered = false;

function loadMonaco() {
  if (monacoReady) return monacoReady;
  monacoReady = new Promise((resolve, reject) => {
    const s = document.createElement('script');
    s.src = 'vendor/monaco/vs/loader.js';
    s.onload = () => {
      window.require.config({ paths: { vs: 'vendor/monaco/vs' }, 'vs/nls': { availableLanguages: { '*': 'fr' } } });
      window.require(['vs/editor/editor.main'], () => {
        const m = window.monaco;
        m.editor.defineTheme('tms', {
          base: 'vs-dark', inherit: true,
          rules: [
            { token: 'keyword', foreground: 'ff8a4c' }, { token: 'string', foreground: 'b9dba6' }, { token: 'number', foreground: 'f2c45a' },
            { token: 'comment', foreground: '8b939c', fontStyle: 'italic' }, { token: 'type', foreground: '9cc9e8' }, { token: 'annotation', foreground: 'f2c45a' },
          ],
          colors: { 'editor.background': '#2f333a', 'editor.lineHighlightBackground': '#363b43', 'editorLineNumber.foreground': '#69707a', 'editorLineNumber.activeForeground': '#dfe7dc', 'editor.selectionBackground': '#ee6a2455', 'editorCursor.foreground': '#ee6a24', 'editorWidget.background': '#3b3f47', 'editorSuggestWidget.selectedBackground': '#4a505a', 'editorGutter.background': '#2f333a' },
        });
        resolve(m);
      }, reject);
    };
    s.onerror = () => reject(new Error('Éditeur de code introuvable (web/vendor/monaco).'));
    document.head.appendChild(s);
  });
  return monacoReady;
}

async function ensureCompletion(m) {
  if (completionRegistered) return;
  completionRegistered = true;
  try { symbols = JSON.parse(await call('code.symbols')); } catch (e) { symbols = []; console.warn(e); }
  const byName = new Map();
  for (const t of symbols) if (!byName.has(t.n) || t.g) byName.set(t.n, t);
  const K = m.languages.CompletionItemKind;
  const kindOf = k => ({ m: K.Method, p: K.Property, f: K.Field, e: K.Event }[k] || K.Value);
  m.languages.registerCompletionItemProvider('csharp', {
    triggerCharacters: ['.'],
    provideCompletionItems(model, pos) {
      const line = model.getLineContent(pos.lineNumber).slice(0, pos.column - 1);
      const word = model.getWordUntilPosition(pos);
      const range = { startLineNumber: pos.lineNumber, endLineNumber: pos.lineNumber, startColumn: word.startColumn, endColumn: word.endColumn };
      const dot = line.match(/([A-Za-z_][\w]*)\.\w*$/);
      if (dot) {
        let t = byName.get(dot[1]);
        if (!t) {
          // variable déclarée « Type nom » ou « var nom = new Type » dans le fichier
          const text = model.getValue();
          const decl = text.match(new RegExp(`([A-Z][\\w]*)(?:<[^>]*>)?\\s+${dot[1]}\\b`)) || text.match(new RegExp(`${dot[1]}\\s*=\\s*(?:new\\s+|FindAnyObjectByType<|GetComponent<)([A-Z][\\w]*)`));
          if (decl) t = byName.get(decl[1]);
        }
        if (!t) return { suggestions: [] };
        return { suggestions: t.m.map(x => ({ label: x.n, kind: kindOf(x.k), detail: (x.s ? 'static ' : '') + (x.a ? '' : '(privé) ') + x.d, insertText: x.n + (x.k === 'm' ? '(' : ''), range, sortText: (x.a ? '0' : '1') + x.n })) };
      }
      if (word.word.length < 2) return { suggestions: [] };
      const w = word.word.toLowerCase();
      const sug = [];
      for (const t of byName.values()) if (t.n.toLowerCase().startsWith(w)) sug.push({ label: t.n, kind: t.k === 'enum' ? K.Enum : t.k === 'interface' ? K.Interface : K.Class, detail: `${t.ns ? t.ns + '.' : ''}${t.n} (${t.g ? 'jeu' : t.asm})`, insertText: t.n, range, sortText: (t.g ? '0' : '1') + t.n });
      return { suggestions: sug.slice(0, 200) };
    },
  });
}

const SNIPPETS = [
  ['Patch Harmony (après une méthode)', `[HarmonyPatch(typeof(DayTimer), "resetTime")]
internal static class MonPatch
{
    // __instance = l'objet ; ___nomDuChamp = un champ privé
    private static void Postfix() { }
}
`],
  ['Patch Harmony (remplacer une valeur)', `[HarmonyPatch(typeof(TitansMoneyCalculator), "calcMoneyMade")]
internal static class PlusDArgent
{
    private static void Postfix(ref int __result) => __result *= 2;
}
`],
  ['Réglage modifiable dans le menu MODS', `internal static ConfigEntry<float> Multiplicateur;
// dans Awake() :
// Multiplicateur = Config.Bind("Général", "Multiplicateur", 2f, new ConfigDescription("Description", new AcceptableValueRange<float>(0.5f, 10f)));
`],
  ['Raccourci clavier', `if (Input.GetKeyDown(KeyCode.F8))
{
    Logger.LogInfo("F8 !");
}
`],
  ['Petite fenêtre (IMGUI)', `private Rect fenetre = new Rect(40, 40, 320, 160);
private void OnGUI()
{
    fenetre = GUI.Window(4242, fenetre, id =>
    {
        GUILayout.Label("Mon menu");
        if (GUILayout.Button("Action")) Logger.LogInfo("Clic !");
        GUI.DragWindow();
    }, "Mon mod");
}
`],
  ['Lire un champ privé (Traverse)', `var valeur = Traverse.Create(objet).Field("nomDuChamp").GetValue<int>();
Traverse.Create(objet).Field("nomDuChamp").SetValue(42);
`],
];

export function pluginTemplate(manifest) {
  const ns = (manifest.name || 'MonMod').normalize('NFD').replace(/[^\w]/g, '') || 'MonMod';
  return `using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace ${/^\d/.test(ns) ? 'Mod' + ns : ns}
{
    [BepInPlugin("${manifest.id}", "${(manifest.name || '').replace(/"/g, "'")}", "${manifest.version || '1.0.0'}")]
    public class Plugin : BaseUnityPlugin
    {
        // Unity 6.5 : pas de Start() ni de coroutine dans un plugin. Awake = config + Harmony.
        private void Awake()
        {
            new Harmony("${manifest.id}").PatchAll();
            Logger.LogInfo("Chargé !");
        }

        private void Update()
        {
        }
    }
}
`;
}

export async function render(body, ctx, path) {
  const files = () => ctx.project.files.filter(f => f.startsWith('src/') && f.endsWith('.cs'));
  const open = [path];
  let active = path;
  const models = new Map();
  const tabsBar = h('div.row', { style: { gap: '4px', flex: 1, overflow: 'auto' } });
  const edHost = h('div#monaco');
  const problems = h('div.problems');
  let editor, m;

  clear(body, h('div.code-wrap',
    h('div.code-bar', tabsBar,
      btn('Extraits', { cls: 'sm ghost', icon: 'sparkles', onclick: snippets }),
      btn('Aide', { cls: 'sm ghost', icon: 'info', onclick: help }),
      busyBtn('Compiler', { cls: 'sm primary', icon: 'hammer', busyLabel: 'Compilation…' }, compile)),
    edHost, problems));
  problemsIdle();

  try { m = await loadMonaco(); }
  catch (e) { clear(edHost, h('div.empty', h('h3', 'Éditeur indisponible'), h('p', e.message))); return; }
  ensureCompletion(m);

  editor = m.editor.create(edHost, {
    theme: 'tms', language: 'csharp', automaticLayout: true, fontFamily: 'Cascadia Code, Consolas, monospace', fontSize: 14, fontLigatures: true, lineHeight: 21,
    minimap: { enabled: true, scale: 1 }, smoothScrolling: true, cursorSmoothCaretAnimation: 'on', roundedSelection: true, padding: { top: 14 },
    scrollBeyondLastLine: false, renderLineHighlight: 'all', tabSize: 4, bracketPairColorization: { enabled: true }, guides: { bracketPairs: true },
  });

  const saveNow = async f => {
    const md = models.get(f);
    if (!md || !md.dirty) return;
    md.dirty = false;
    try { await call('projects.writeText', { id: ctx.id, path: f, text: md.model.getValue() }); drawTabs(); }
    catch (e) { toast(e.message, 'err'); md.dirty = true; }
  };
  const save = debounce(f => saveNow(f), 700);

  async function getModel(f) {
    if (models.has(f)) return models.get(f);
    const text = await call('projects.readText', { id: ctx.id, path: f }) ?? '';
    const model = m.editor.createModel(text, 'csharp', m.Uri.parse('file:///' + ctx.id + '/' + f));
    const md = { model, dirty: false };
    model.onDidChangeContent(() => { md.dirty = true; drawTabs(); save(f); });
    models.set(f, md);
    return md;
  }

  async function show(f) {
    active = f;
    if (!open.includes(f)) open.push(f);
    const md = await getModel(f);
    editor.setModel(md.model);
    drawTabs();
    editor.focus();
  }

  function drawTabs() {
    clear(tabsBar, open.map(f => {
      const md = models.get(f);
      return h('button.file-tab' + (f === active ? '.active' : ''), { onclick: () => show(f) }, icon('code'), f.slice(4) + (md && md.dirty ? ' •' : ''),
        open.length > 1 ? h('span.x', { onclick: e => { e.stopPropagation(); saveNow(f); open.splice(open.indexOf(f), 1); if (active === f) show(open[0]); else drawTabs(); } }, '×') : null);
    }));
    tabsBar.querySelectorAll('svg').forEach(s => s.style.cssText = 'width:14px;height:14px;opacity:.7');
  }

  function problemsIdle(text = 'Compile pour vérifier ton code (Ctrl+S enregistre, F5 compile).') {
    clear(problems, h('div.ph', icon('hammer'), 'Compilation', h('span.muted', { style: { fontWeight: 400 } }, text)));
    problems.querySelector('svg').style.cssText = 'width:15px;height:15px';
  }

  async function compile() {
    for (const f of models.keys()) await saveNow(f);
    const r = await call('projects.compile', { id: ctx.id });
    const errs = r.diagnostics.filter(d => d.severity === 'error'), warns = r.diagnostics.filter(d => d.severity === 'warning');
    // marqueurs dans l'éditeur
    for (const [f, md] of models) m.editor.setModelMarkers(md.model, 'tms', r.diagnostics.filter(d => d.file === f && d.line).map(d => ({
      severity: d.severity === 'error' ? m.MarkerSeverity.Error : m.MarkerSeverity.Warning, message: `${d.id ? d.id + ' : ' : ''}${d.message}`,
      startLineNumber: d.line, startColumn: d.col, endLineNumber: d.endLine, endColumn: Math.max(d.endCol, d.col + 1),
    })));
    clear(problems,
      h('div.ph', r.ok ? h('span.badge.green', '✓ Compilé') : h('span.badge.red', `${errs.length} erreur(s)`), warns.length ? h('span.badge.yellow', `${warns.length} avertissement(s)`) : null, h('span.muted', { style: { fontWeight: 400 } }, `en ${r.ms} ms`), h('div.spacer'),
        r.ok ? btn('Tester dans le jeu', { cls: 'sm', icon: 'play', onclick: async () => { try { const t = await call('projects.test', { id: ctx.id, launch: true }); toast(t.ok ? 'Mod installé : le jeu démarre !' : 'Erreur de compilation.', t.ok ? 'ok' : 'err'); } catch (e) { toast(e.message, 'err'); } } }) : null),
      r.diagnostics.map(d => h('div.problem', { onclick: async () => { if (!d.file) return; await show(d.file); editor.revealLineInCenter(d.line); editor.setPosition({ lineNumber: d.line, column: d.col }); editor.focus(); } },
        h('span.sev.' + d.severity), h('span', { style: { flex: 1, userSelect: 'text' } }, d.message), d.file ? h('span.loc', `${d.file}:${d.line}:${d.col}`) : null)));
    if (r.ok) toast('Code compilé sans erreur.', 'ok');
  }

  function snippets() {
    modal(close => [h('h2', 'Extraits de code'), h('p.sub', 'Clique pour insérer à la position du curseur.'),
      h('div.col', SNIPPETS.map(([t, code]) => h('div.card.hover', { onclick: () => { editor.executeEdits('snip', [{ range: editor.getSelection(), text: code, forceMoveMarkers: true }]); editor.getAction('editor.action.formatDocument')?.run(); close(); } },
        h('b', t), h('pre.mono', { style: { margin: '8px 0 0', color: 'var(--text-3)', whiteSpace: 'pre-wrap', maxHeight: '90px', overflow: 'hidden' } }, code))))], { wide: true });
  }

  function help() {
    modal(close => [h('h2', 'Coder un mod'),
      h('div.col', { style: { gap: '10px', userSelect: 'text' } },
        h('p', 'Ton code devient un plugin BepInEx compilé par le Studio, puis installé dans le jeu avec ton mod.'),
        h('div.steps',
          h('div', h('div', h('b', 'Une classe [BepInPlugin]'), h('div.small.muted', 'Avec l\'identifiant de ton mod. Awake() sert seulement à la config et à Harmony (Unity 6.5 plante si un plugin a un Start()).'))),
          h('div', h('div', h('b', 'Harmony pour changer le jeu'), h('div.small.muted', 'Prefix (avant) / Postfix (après) une méthode du jeu. Tape le nom d\'une classe du jeu : l\'autocomplétion liste ses méthodes et champs, même privés.'))),
          h('div', h('div', h('b', 'Compiler puis Tester'), h('div.small.muted', 'Les erreurs apparaissent en bas et dans le code. « Tester dans le jeu » installe le mod et lance le jeu.')))),
        h('p.small.muted', 'Les logs de ton mod sont dans BepInEx\\LogOutput.log (Paramètres › Ouvrir le journal du jeu).')),
      h('div.foot', btn('OK', { cls: 'primary', onclick: () => close() }))]);
  }

  editor.addCommand(m.KeyMod.CtrlCmd | m.KeyCode.KeyS, () => saveNow(active));
  editor.addCommand(m.KeyCode.F5, () => body.querySelector('.code-bar .btn.primary').click());

  for (const f of files().filter(f => f !== path).slice(0, 4)) open.push(f);
  await show(path);

  const cleanup = async () => { for (const f of models.keys()) await saveNow(f); for (const md of models.values()) md.model.dispose(); editor.dispose(); };
  cleanup.flush = async () => { for (const f of models.keys()) await saveNow(f); };
  return cleanup;
}
