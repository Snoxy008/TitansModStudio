#!/usr/bin/env python3
"""
Outils de la bibliothèque Titans Mod Studio (utilisés par les workflows GitHub).

  python tools/tms.py validate <dossier ou .zip> [--markdown]     vérifie un mod
  python tools/tms.py build [--out dist/library]                    paquets + index.json de library/mods
  python tools/tms.py import-issue <fichier du corps de l'issue>    importe un mod soumis dans library/mods


Aucun code des mods n'est exécuté : tout est lu comme du texte.
"""
import hashlib
import io
import json
import os
import re
import shutil
import sys
import tempfile
import urllib.request
import zipfile
from datetime import datetime, timezone

REPO = os.environ.get("GITHUB_REPOSITORY", "Snoxy008/TitansModStudio")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LIB = os.path.join(ROOT, "library", "mods")

ALLOWED = {".json", ".png", ".jpg", ".jpeg", ".cs", ".md", ".txt"}
MAX_FILE = 8 * 1024 * 1024
MAX_TOTAL = 40 * 1024 * 1024
ID_RE = re.compile(r"^[a-z0-9][a-z0-9._-]{2,63}$")
BASES = {"Jinx", "Raven", "Starfire"}
SUSPICIOUS = [
    (r"\bSystem\.Diagnostics\.Process\b|\bProcess\.Start\b", "lance des programmes"),
    (r"\bSystem\.Net\b|\bHttpClient\b|\bWebClient\b|\bUnityWebRequest\b|\bSocket\b", "accède à Internet"),
    (r"\bMicrosoft\.Win32\b|\bRegistry\b", "touche au registre Windows"),
    (r"\bFile\.Delete\b|\bDirectory\.Delete\b", "supprime des fichiers"),
    (r"\bAssembly\.Load|\bActivator\.CreateInstance\b|\bDllImport\b|\bMarshal\.", "charge du code externe"),
    (r"\bEnvironment\.GetFolderPath\b|\bAppData\b", "lit des dossiers personnels"),
    (r"\bPlayerPrefs\.DeleteAll\b", "efface les sauvegardes"),
]


class Report:
    def __init__(self):
        self.issues = []
        self.manifest = None
        self.files = 0
        self.bytes = 0
        self.has_code = False
        self.has_bin = False
        self.characters, self.skins, self.accessories = [], [], []

    def add(self, level, file, msg):
        self.issues.append({"level": level, "file": file, "message": msg})

    @property
    def ok(self):
        return not any(i["level"] == "error" for i in self.issues)

    def markdown(self):
        m = self.manifest or {}
        icon = {"error": "❌", "warning": "⚠️", "info": "ℹ️"}
        out = [f"### {'✅ Vérification réussie' if self.ok else '❌ Vérification échouée'} — {m.get('name', '?')} {m.get('version', '')}", ""]
        out.append(f"`{m.get('id', '?')}` · par **{m.get('author', '?')}** · {self.files} fichier(s), {self.bytes / 1024 / 1024:.2f} Mo")
        parts = []
        if self.characters: parts.append("persos : " + ", ".join(self.characters))
        if self.skins: parts.append("skins : " + ", ".join(self.skins))
        if self.accessories: parts.append("accessoires : " + ", ".join(self.accessories))
        if self.has_code: parts.append("**contient du code** (relecture humaine obligatoire)")
        if parts: out.append("Contenu : " + " · ".join(parts))
        out.append("")
        for i in self.issues:
            out.append(f"- {icon[i['level']]} {('`' + i['file'] + '` : ') if i['file'] else ''}{i['message']}")
        if not self.issues:
            out.append("- Aucun problème trouvé.")
        return "\n".join(out)


def read_json(path, rep, rel):
    if not os.path.isfile(path):
        rep.add("error", rel, "Fichier absent.")
        return None
    try:
        with open(path, encoding="utf-8-sig") as f:
            return json.load(f)
    except Exception as e:
        rep.add("error", rel, f"JSON invalide : {e}")
        return None


def check(folder, allow_bin=False):
    r = Report()
    m = read_json(os.path.join(folder, "mod.json"), r, "mod.json")
    if not isinstance(m, dict):
        if m is not None: r.add("error", "mod.json", "mod.json doit être un objet.")
        return r
    r.manifest = m
    if not ID_RE.match(str(m.get("id", ""))):
        r.add("error", "mod.json", '"id" invalide : 3 à 64 caractères, minuscules, chiffres, « . », « - » ou « _ ».')
    if not str(m.get("name", "")).strip(): r.add("error", "mod.json", '"name" est obligatoire.')
    if not re.match(r"^\d+\.\d+\.\d+$", str(m.get("version", ""))): r.add("error", "mod.json", '"version" doit être de la forme 1.0.0.')
    if not str(m.get("author", "")).strip(): r.add("error", "mod.json", '"author" est obligatoire.')
    if not str(m.get("description", "")).strip(): r.add("warning", "mod.json", "Ajoute une description : elle s'affiche dans la bibliothèque.")

    for dp, dns, fns in os.walk(folder):
        dns[:] = [d for d in dns if not d.startswith(".") and d != "build"]
        for fn in fns:
            full = os.path.join(dp, fn)
            rel = os.path.relpath(full, folder).replace("\\", "/")
            if fn.startswith(".") or os.path.islink(full):
                continue
            r.files += 1
            size = os.path.getsize(full)
            r.bytes += size
            ext = os.path.splitext(fn)[1].lower()
            if ext == ".dll" and allow_bin and rel == f"bin/{m.get('id')}.dll":
                r.has_bin = True
                continue
            if ext not in ALLOWED:
                r.add("error", rel, f"Type de fichier interdit ({ext or 'sans extension'}). Pas de .dll : le code est envoyé en source.")
                continue
            if size > MAX_FILE: r.add("error", rel, f"Fichier trop gros ({size // 1024 // 1024} Mo, max {MAX_FILE // 1024 // 1024} Mo).")
            if ext == ".json":
                try:
                    with open(full, encoding="utf-8-sig") as f: json.load(f)
                except Exception as e:
                    r.add("error", rel, f"JSON invalide : {e}")
            if ext in (".png", ".jpg", ".jpeg"):
                with open(full, "rb") as f: head = f.read(8)
                if ext == ".png" and head != b"\x89PNG\r\n\x1a\n": r.add("error", rel, "Ce n'est pas un vrai PNG.")
                if ext in (".jpg", ".jpeg") and head[:3] != b"\xff\xd8\xff": r.add("error", rel, "Ce n'est pas un vrai JPEG.")
            if ext == ".cs":
                r.has_code = True
                with open(full, encoding="utf-8", errors="replace") as f: code = f.read()
                for pat, why in SUSPICIOUS:
                    if re.search(pat, code): r.add("warning", rel, f"Le code {why} : à relire avant publication.")
    if r.bytes > MAX_TOTAL: r.add("error", "", f"Mod trop lourd ({r.bytes // 1024 // 1024} Mo, max {MAX_TOTAL // 1024 // 1024} Mo).")

    content = os.path.join(folder, "content")

    def subdirs(kind):
        d = os.path.join(content, kind)
        return sorted(os.path.join(d, x) for x in os.listdir(d) if os.path.isdir(os.path.join(d, x))) if os.path.isdir(d) else []

    for c in subdirs("Characters"):
        rel = f"content/Characters/{os.path.basename(c)}/character.json"
        j = read_json(os.path.join(c, "character.json"), r, rel)
        if not isinstance(j, dict): continue
        name = j.get("name") or os.path.basename(c)
        r.characters.append(name)
        digits = "".join(ch for ch in str(j.get("age", "")) if ch.isdigit())
        if not digits or int(digits) < 18: r.add("error", rel, f"Personnage « {name} » : l'âge doit être un nombre de 18 ou plus.")
        if j.get("base", "Jinx") not in BASES: r.add("error", rel, f"Personnage « {name} » : \"base\" doit être Jinx, Raven ou Starfire.")
        if name.lower() in {b.lower() for b in BASES}: r.add("error", rel, f"« {name} » est déjà le nom d'un perso du jeu.")
    for s in subdirs("Skins"):
        j = read_json(os.path.join(s, "skin.json"), r, f"content/Skins/{os.path.basename(s)}/skin.json")
        r.skins.append((j or {}).get("name") or os.path.basename(s))
    for a in subdirs("Accessories"):
        rel = f"content/Accessories/{os.path.basename(a)}/accessory.json"
        j = read_json(os.path.join(a, "accessory.json"), r, rel)
        if not isinstance(j, dict): continue
        r.accessories.append(j.get("name") or os.path.basename(a))
        img = j.get("image", "image.png")
        if not os.path.isfile(os.path.join(a, img)): r.add("error", rel, f"Image « {img} » introuvable.")
    if not (r.characters or r.skins or r.accessories or r.has_code):
        r.add("error", "", "Le mod est vide : ajoute un personnage, un skin, un accessoire ou du code.")
    if r.has_code: r.add("info", "src/", "Ce mod contient du code : un mainteneur le relit et le compile avant de le publier.")
    if r.has_code and allow_bin and not r.has_bin: r.add("error", "bin/", "Code pas encore compilé : lance scripts\\compiler-mod.cmd <id>.")
    return r


def safe_extract(zip_path, dest):
    """Extrait un zip en refusant les chemins qui sortent du dossier et les archives énormes."""
    with zipfile.ZipFile(zip_path) as z:
        total = sum(i.file_size for i in z.infolist())
        if total > MAX_TOTAL * 2: raise ValueError("Archive trop grosse une fois décompressée.")
        root = os.path.realpath(dest)
        for i in z.infolist():
            target = os.path.realpath(os.path.join(dest, i.filename))
            if not target.startswith(root + os.sep) and target != root: raise ValueError(f"Chemin interdit dans l'archive : {i.filename}")
        z.extractall(dest)
    # dossier racine éventuel
    if os.path.isfile(os.path.join(dest, "mod.json")): return dest
    for d in os.listdir(dest):
        if os.path.isfile(os.path.join(dest, d, "mod.json")): return os.path.join(dest, d)
    raise ValueError("mod.json introuvable dans l'archive.")


def cmd_validate(args):
    target = args[0]
    md = "--markdown" in args
    tmp = None
    try:
        if target.lower().endswith(".zip"):
            tmp = tempfile.mkdtemp()
            target = safe_extract(target, tmp)
        r = check(target, allow_bin="--library" in args)
        print(r.markdown() if md else json.dumps({"ok": r.ok, "issues": r.issues, "manifest": r.manifest}, ensure_ascii=False, indent=2))
        return 0 if r.ok else 1
    finally:
        if tmp: shutil.rmtree(tmp, ignore_errors=True)


def zip_folder(folder, out):
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
        for dp, dns, fns in os.walk(folder):
            dns[:] = sorted(d for d in dns if not d.startswith(".") and d != "build")
            for fn in sorted(fns):
                if fn.startswith("."): continue
                full = os.path.join(dp, fn)
                rel = os.path.relpath(full, folder).replace("\\", "/")
                zi = zipfile.ZipInfo(rel, date_time=(2024, 1, 1, 0, 0, 0))  # paquet reproductible
                zi.compress_type = zipfile.ZIP_DEFLATED
                with open(full, "rb") as f: z.writestr(zi, f.read())


def last_commit_date(path):
    try:
        import subprocess
        out = subprocess.run(["git", "log", "-1", "--format=%cI", "--", path], cwd=ROOT, capture_output=True, text=True).stdout.strip()
        return out or None
    except Exception:
        return None


def cmd_build(args):
    out = args[args.index("--out") + 1] if "--out" in args else os.path.join(ROOT, "dist", "library")
    os.makedirs(out, exist_ok=True)
    mods, failed = [], []
    for mid in sorted(os.listdir(LIB)) if os.path.isdir(LIB) else []:
        folder = os.path.join(LIB, mid)
        if not os.path.isdir(folder): continue
        r = check(folder, allow_bin=True)
        if not r.ok or r.manifest.get("id") != mid:
            failed.append(mid)
            print(f"::error::{mid} : mod invalide ou id différent du dossier\n{r.markdown()}")
            continue
        m = r.manifest
        name = f"{mid}-{m['version']}.zip"
        zpath = os.path.join(out, name)
        zip_folder(folder, zpath)
        with open(zpath, "rb") as f: sha = hashlib.sha256(f.read()).hexdigest()
        mods.append({
            "id": mid, "name": m["name"], "version": m["version"], "author": m["author"],
            "description": m.get("description", ""), "tags": m.get("tags", []),
            "characters": len(r.characters), "skins": len(r.skins), "accessories": len(r.accessories), "hasCode": r.has_code,
            "size": os.path.getsize(zpath), "sha256": sha,
            "download": f"https://github.com/{REPO}/releases/download/library/{name}",
            "preview": f"https://raw.githubusercontent.com/{REPO}/main/library/mods/{mid}/preview.png" if os.path.isfile(os.path.join(folder, "preview.png")) else None,
            "source": f"https://github.com/{REPO}/tree/main/library/mods/{mid}",
            "updated": last_commit_date(folder) or datetime.now(timezone.utc).isoformat(timespec="seconds"),
        })
        print(f"OK  {mid} {m['version']}  ({os.path.getsize(zpath) // 1024} Ko)")
    index = {"generated": datetime.now(timezone.utc).isoformat(timespec="seconds"), "repo": REPO, "mods": mods}
    with open(os.path.join(out, "index.json"), "w", encoding="utf-8") as f:
        json.dump(index, f, ensure_ascii=False, indent=2)
    print(f"{len(mods)} mod(s) dans l'index, {len(failed)} refusé(s).")
    return 1 if failed else 0


ATTACH_RE = re.compile(r"https://github\.com/(?:user-attachments/files/\d+/[^\s)\]]+?\.zip|[\w.-]+/[\w.-]+/files/\d+/[^\s)\]]+?\.zip)")


def cmd_import_issue(args):
    """Télécharge le .zip joint à une issue, le vérifie et (avec --apply) le range dans library/mods."""
    body = open(args[0], encoding="utf-8").read()
    apply = "--apply" in args
    allow_code = "--allow-code" in args
    id_file = args[args.index("--id-file") + 1] if "--id-file" in args else None
    report_path = args[args.index("--report") + 1] if "--report" in args else None
    urls = ATTACH_RE.findall(body)

    def finish(text, code):
        if report_path:
            with open(report_path, "w", encoding="utf-8") as f: f.write(text)
        print(text)
        return code

    if not urls:
        return finish("❌ Aucun fichier `.zip` trouvé dans la soumission. Glisse le .zip exporté par Titans Mod Studio dans la description de l'issue (le champ « Fichier du mod »).", 1)
    tmp = tempfile.mkdtemp()
    try:
        zpath = os.path.join(tmp, "mod.zip")
        req = urllib.request.Request(urls[-1], headers={"User-Agent": "TitansModStudio-Library"})
        with urllib.request.urlopen(req, timeout=60) as resp, open(zpath, "wb") as f:
            data = resp.read(MAX_TOTAL * 2 + 1)
            if len(data) > MAX_TOTAL * 2: return finish("❌ Fichier trop gros.", 1)
            f.write(data)
        folder = safe_extract(zpath, os.path.join(tmp, "x"))
        r = check(folder)
        text = r.markdown()
        if not r.ok:
            return finish(text + "\n\nCorrige ces points, refais le .zip et remplace le fichier dans l'issue.", 1)
        mid = r.manifest["id"]
        existing = os.path.join(LIB, mid, "mod.json")
        if os.path.isfile(existing):
            old = json.load(open(existing, encoding="utf-8-sig"))
            if old.get("author", "").lower() != r.manifest.get("author", "").lower():
                return finish(text + f"\n\n❌ L'identifiant `{mid}` appartient déjà au mod de **{old.get('author')}**. Choisis un autre identifiant.", 1)
            if tuple(map(int, old["version"].split("."))) >= tuple(map(int, r.manifest["version"].split("."))):
                return finish(text + f"\n\n❌ La bibliothèque a déjà la version {old['version']} : augmente « version » dans mod.json.", 1)
        if apply and r.has_code and not allow_code:
            return finish(text + f"\n\n🧑‍💻 Ce mod contient du code : un mainteneur doit le relire puis lancer `scripts\\approuver-mod.cmd <numéro de l'issue>` (le code est compilé sur sa machine, avec le jeu).", 1)
        if apply:
            dest = os.path.join(LIB, mid)
            if os.path.isdir(dest): shutil.rmtree(dest)
            shutil.copytree(folder, dest, ignore=shutil.ignore_patterns(".*", "build"))
            text += f"\n\n📦 Ajouté à la bibliothèque : `library/mods/{mid}`."
            if id_file:
                with open(id_file, "w") as o: o.write(mid)
            if os.environ.get("GITHUB_OUTPUT"):
                with open(os.environ["GITHUB_OUTPUT"], "a") as o: o.write(f"mod_id={mid}\nmod_version={r.manifest['version']}\nmod_name={r.manifest['name']}\n")
        else:
            text += "\n\n👀 En attente de relecture par un mainteneur (label **approuvé** pour publier)."
        return finish(text, 0)
    except Exception as e:
        return finish(f"❌ Impossible de traiter le fichier : {e}", 1)
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__); sys.exit(2)
    cmd, rest = sys.argv[1], sys.argv[2:]
    sys.exit({"validate": cmd_validate, "build": cmd_build, "import-issue": cmd_import_issue}[cmd](rest))
