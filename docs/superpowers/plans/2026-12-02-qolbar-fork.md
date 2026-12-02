# Fork QoLBar (Neprena) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Livrer un fork de QoLBar qui se charge malgré les patchs, se met à jour depuis un dépôt Dalamud perso, et propose un bouton « Plugin » qui ouvre directement la fenêtre d'un autre plugin.

**Architecture:** Deux livraisons. Partie A (3.0.0.0) : fonctions du jeu prises dans ClientStructs quand elles existent, signatures maison rendues facultatives, script Python de vérification des signatures, CI GitHub et dépôt `repo.json`. Partie B (3.1.0.0) : fusion des PR #95 et #85, puis type de bouton `Plugin` (logique pure testée en xunit, service Dalamud, cache d'icônes, intégration UI). Les deux parties se terminent par un test en jeu fait par Yann.

**Tech Stack:** C# / .NET 10, Dalamud.NET.Sdk 15.0.0 (API 15), FFXIVClientStructs (embarqué par Dalamud 15.0.4.2), ImGui (Dalamud.Bindings.ImGui), Python 3 (bibliothèque standard, unittest), GitHub Actions, xunit.

**Spec:** `docs/superpowers/specs/2026-12-02-qolbar-fork-design.md`

## Global Constraints

- Dalamud API 15, `Sdk="Dalamud.NET.Sdk/15.0.0"`, .NET SDK 10.0.403 sous WSL.
- Build local : `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build -c Release` (jamais `~/.xlcore/dalamud/Hooks/dev`, périmé).
- Exécutable du jeu : `/mnt/c/Program Files (x86)/Steam/steamapps/common/FINAL FANTASY XIV Online/game/ffxiv_dx11.exe` (version `2026.11.25.0000.0000`).
- Liste des bans locale : `/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/dalamudAssets/450/UIRes/bannedplugin.json`.
- Dossier plugin dev : `/mnt/c/Users/yann/Documents/XIVDev/QoLBar/` (= `C:\Users\yann\Documents\XIVDev\QoLBar\`).
- `InternalName` reste `QoLBar`. `/qolbar`, `/qolicons`, `/qolvisible`, `/performance` et l'IPC `QoLBar.*` ne changent pas.
- Versions : 3.0.0.0 (partie A), 3.1.0.0 (partie B). Tag `vX.Y.Z.W` = `<Version>` du `.csproj`.
- Le chat n'est jamais envoyé plus vite que la file actuelle (6 par seconde).
- Style UnknownX : commentaires et textes d'interface en anglais ; nouveau code dans de nouveaux fichiers quand c'est possible.
- Le projet a `<Nullable>disable</Nullable>` : tout nouveau fichier C# qui utilise `?` sur un type référence commence par `#nullable enable` (sinon avertissement CS8632). Aucun nouvel avertissement de compilation n'est accepté.
- CI : piste Dalamud fixée à un seul endroit, `DALAMUD_TRACK: "stg/"` par défaut (`""` = stable).
- URL du dépôt perso : `https://raw.githubusercontent.com/Neprena/QoLBar/master/repo.json`.
- README : « fork non officiel », crédit à UnknownX, pas de licence en amont donc usage personnel.
- Branche de travail : `fork/v3`. Pousser sur `origin` (Neprena/QoLBar), `master` et les tags est autorisé par l'approbation du design.
- Chaque commit se termine par `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Raccourci clavier avec Ctrl (ex. Ctrl+1) sur un bouton Plugin : doit ouvrir la fenêtre principale, pas les réglages (Ctrl ne compte que pour un clic souris). → Task 11, étape de vérification en jeu B5.
2. Plugin cible désinstallé ou désactivé après configuration du bouton : bouton grisé, infobulle qui dit pourquoi, message dans le chat au clic, config intacte. → Task 9 (tests `GetState`) et Task 11 (B4).
3. Icône indisponible (pas d'`IconUrl`, URL http, 404, fichier > 1 Mio, pas une image) : le nom s'affiche, aucune exception sur le thread de dessin, pas de nouvel essai en boucle. → Task 10 (tests de règles) et Task 11 (B3).
4. Signatures facultatives absentes : macro de plus de 15 lignes refusée avec un message (jamais tronquée), lignes de chat toujours limitées à 6/s. → Task 3 (build de test) et Task 6 (A2).
5. Config ou export sans le nouveau champ (export du QoLBar officiel, ancienne config) et export d'un bouton Plugin : chargement avec valeurs par défaut, aller-retour export/import qui garde le plugin. → Task 11 (B6).

---

# Partie A — 3.0.0.0 : résister aux patchs

### Task 1: Script de vérification des signatures

**Files:**
- Create: `scripts/check_signatures.py`
- Test: `scripts/test_check_signatures.py`

**Interfaces:**
- Produces (Python, module `check_signatures`) :
  - `Signature = namedtuple("Signature", "pattern optional origin")` (`origin` = `"Game.cs:120"`)
  - `extract_signatures(source: str, origin: str) -> list[Signature]`
  - `text_section(pe: bytes) -> tuple[int, bytes]` (RVA, contenu) ; `ValueError` sans section `.text`
  - `find(text: bytes, pattern: str) -> list[int]` (offsets, jokers `??`)
  - `read_version(csproj: str) -> str`
  - `ban_ceiling(banned: list[dict], internal_name: str) -> str | None`
  - `is_banned(version: str, ceiling: str | None) -> bool` (comparaison numérique à 4 composantes, banni si `version <= ceiling`)
  - CLI : `python3 scripts/check_signatures.py --exe <exe> [--banned <json>] [--root <repo>]`, parcourt `*.cs` hors `bin/`, `obj/`, `tests/` ; une ligne par signature (occurrences, RVA, `optional`/`essential`, origine) ; sortie 1 si une signature n'a pas exactement 1 occurrence ou si la version est bannie, sinon 0.

- [ ] **Step 1: Créer la branche de travail**

Run: `cd ~/Projects/QoLBar && git switch -c fork/v3`
Expected: `Switched to a new branch 'fork/v3'` (part de `fix/7.58hf1-macro-signature`, commit `cab9b48`).

- [ ] **Step 2: Écrire les tests**

`scripts/test_check_signatures.py` (unittest), avec un helper `make_pe(text: bytes, rva=0x1000) -> bytes` qui construit un PE minimal (en-tête MZ, `e_lfanew`, `PE\0\0`, 1 section `.text`, `SizeOfOptionalHeader = 0`) :

```python
def test_attribute_is_essential(self):
    sigs = extract_signatures('[Signature("48 89 5C 24 ??")]\npublic static X Y;', "f.cs")
    self.assertEqual(sigs, [Signature("48 89 5C 24 ??", False, "f.cs:1")])
def test_fallible_attribute_is_optional(self):
    src = '[Signature("E8 ?? ?? ?? ?? 66 89 06", Fallibility = Fallibility.Fallible)]'
    self.assertTrue(extract_signatures(src, "f.cs")[0].optional)
def test_scantype_argument_is_ignored(self):
    src = '[Signature("48 8D 0D ?? ?? ?? ??", ScanType = ScanType.StaticAddress)]'
    self.assertEqual(extract_signatures(src, "f.cs")[0], Signature("48 8D 0D ?? ?? ?? ??", False, "f.cs:1"))
def test_scantext_essential_tryscantext_optional(self):
    src = 'a = SigScanner.ScanText("41 83 F8 ??");\nif (!SigScanner.TryScanText("48 8D ?? 70", out p))'
    self.assertEqual([s.optional for s in extract_signatures(src, "f.cs")], [False, True])
def test_find_wildcards(self):
    self.assertEqual(find(b"\x00\x48\x8D\x77\x70\xBF\x0F\x00\x00\x00", "48 8D ?? 70 ?? ?? 00 00 00"), [1])
def test_find_reports_every_match(self):
    self.assertEqual(find(b"\xAA\xBB\xAA\xBB", "AA BB"), [0, 2])
def test_text_section(self):
    self.assertEqual(text_section(make_pe(b"\x90\xC3", rva=0x2000)), (0x2000, b"\x90\xC3"))
def test_read_version(self):
    self.assertEqual(read_version("<Version>3.0.0.0</Version>"), "3.0.0.0")
def test_bans(self):
    banned = [{"Name": "Other", "AssemblyVersion": "9.9.9.9"}, {"Name": "QoLBar", "AssemblyVersion": "2.3.3.9"}]
    self.assertEqual(ban_ceiling(banned, "QoLBar"), "2.3.3.9")
    self.assertIsNone(ban_ceiling(banned[:1], "QoLBar"))
    self.assertTrue(is_banned("2.3.3.9", "2.3.3.9"))
    self.assertFalse(is_banned("2.3.3.10", "2.3.3.9"))
    self.assertFalse(is_banned("3.0.0.0", None))
```

- [ ] **Step 3: Vérifier qu'ils échouent**

Run: `python3 -m unittest discover -s scripts -p 'test_*.py' -v`
Expected: FAIL (`ModuleNotFoundError: No module named 'check_signatures'`).

- [ ] **Step 4: Implémenter `scripts/check_signatures.py`**

Reprendre le scanner du diagnostic (`/tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/sigscan.py` : lecture PE, regex avec `.` pour `??`, `re.DOTALL`). Extraction par regex ligne par ligne : `Signature\("([0-9A-F? ]+)"([^)]*)\)` (optionnel si le reste contient `Fallibility.Fallible`) et `(Try)?Scan(Text|Data|Module)\("([0-9A-F? ]+)"` (optionnel si `Try`).

- [ ] **Step 5: Vérifier que les tests passent**

Run: `python3 -m unittest discover -s scripts -p 'test_*.py' -v`
Expected: 9 tests OK.

- [ ] **Step 6: Lancer le script sur le vrai jeu**

Run: `python3 scripts/check_signatures.py --exe "/mnt/c/Program Files (x86)/Steam/steamapps/common/FINAL FANTASY XIV Online/game/ffxiv_dx11.exe" --banned /mnt/c/Users/yann/AppData/Roaming/XIVLauncher/dalamudAssets/450/UIRes/bannedplugin.json; echo exit=$?`
Expected: 7 signatures, chacune `1` occurrence (`0x91509E` pour la signature du nombre de lignes copiées), version `2.3.3.10` non bannie, `exit=0`.

- [ ] **Step 7: Commit**

```bash
git add scripts/check_signatures.py scripts/test_check_signatures.py
git commit -m "Add signature check script for post-patch diagnosis"
```

### Task 2: Envoi de commande et macros via ClientStructs

**Files:**
- Modify: `Game.cs:62-75` (délégués et champs), `Game.cs:109-131` (`Initialize`), `Game.cs:261-285` (`ExecuteCommand`)

**Interfaces:**
- Consumes : `UIModule.ProcessChatBoxEntry(Utf8String* message, nint a4 = 0, bool saveToHistory = false)`, `RaptureShellModule.MemberFunctionPointers.ExecuteMacro` (`delegate* unmanaged<RaptureShellModule*, RaptureMacroModule.Macro*, void>`), `Utf8String.FromString(string) -> Utf8String*`, `Utf8String.Dtor(bool free)` (vérifiés dans le `FFXIVClientStructs.dll` de Dalamud 15.0.4.2).
- Produces : `Game.ExecuteMacroHook` reste un `Hook<ExecuteMacroDelegate>` avec le même délégué ; `ExecuteCommand(string, bool)` garde sa signature.

- [ ] **Step 1: Remplacer `ProcessChatBox`**

Supprimer `ProcessChatBoxDelegate` et le champ `ProcessChatBox`. Dans `ExecuteCommand`, construire la chaîne avec `Utf8String.FromString(command)`, appeler `uiModule->ProcessChatBoxEntry(str)`, libérer avec `str->Dtor(true)` dans un `finally`. La logique de file de chat (`chatQueueTimer`, `chatQueue`) ne change pas.

- [ ] **Step 2: Remplacer le hook de macro**

Retirer l'attribut `[Signature]` de `ExecuteMacroHook`. Dans `Initialize`, avant `ExecuteMacroHook.Enable()` : `ExecuteMacroHook = DalamudApi.GameInteropProvider.HookFromAddress<ExecuteMacroDelegate>((nint)RaptureShellModule.MemberFunctionPointers.ExecuteMacro, ExecuteMacroDetour);`

- [ ] **Step 3: Compiler**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build -c Release 2>&1 | tail -5`
Expected: `0 Error(s)`, pas d'autre avertissement que les 2 `CS0649` existants.

- [ ] **Step 4: Vérifier les signatures restantes**

Run: la commande de Task 1 Step 6.
Expected: 5 signatures (celles de `ProcessChatBox` et `ExecuteMacroHook` ont disparu), toutes à 1 occurrence, `exit=0`.

- [ ] **Step 5: Commit**

```bash
git add Game.cs
git commit -m "Use ClientStructs for chat box processing and macro execution"
```

### Task 3: Signatures facultatives

**Files:**
- Modify: `Game.cs` (attributs `[Signature]`, pointeurs de lignes de macro, `IsChatSendCommand`, `CreateAndExecuteMacro`, `StartPerformance`, fin de `Initialize`)
- Modify: `QoLBar.cs:147-160` (`OnPerformance`)
- Modify: `QoLBar.csproj` (constante de test)

**Interfaces:**
- Produces : `public static bool ExtendedMacrosAvailable` ; `public static bool StartPerformance(byte instrument)` (renvoie `false` si indisponible).

- [ ] **Step 1: Rendre les fonctions facultatives**

- `GetCommandHandler`, `performanceStruct`, `startPerformance` : ajouter `Fallibility = Fallibility.Fallible` à leur `[Signature]`.
- Pointeurs de lignes : `TryScanText` avec les signatures actuelles, puis `+ 0x5` (copiées) et `+ 0x3` (exécutées) seulement en cas de succès.
- Getters `NumCopiedMacroLines` / `NumExecutedMacroLines` : renvoyer `Macro.numLines` si le pointeur vaut `nint.Zero`.
- `ExtendedMacrosAvailable` = les deux pointeurs non nuls.
- `IsChatSendCommand` : renvoyer `true` si `GetCommandHandler == null` (tout passe par la file à 6/s).
- `CreateAndExecuteMacro` : si `count > Macro.numLines && !ExtendedMacrosAvailable`, `QoLBar.PrintError("Macros using more than 15 lines are unavailable until QoLBar is updated for this game version.")` puis abandon, sur le modèle de l'erreur existante sur les commandes de chat.
- `StartPerformance` renvoie `false` si `startPerformance == null || performanceStruct == nint.Zero` ; `OnPerformance` affiche alors `QoLBar.PrintError("Instrument playback is unavailable until QoLBar is updated for this game version.")`.
- Fin d'`Initialize` : un `DalamudApi.LogWarning` par fonction facultative absente, qui nomme la fonction et sa conséquence.

- [ ] **Step 2: Ajouter le mode de test « signatures absentes »**

Dans `QoLBar.csproj` : `<DefineConstants Condition="'$(QoLBarTestMissingSigs)' == 'true'">$(DefineConstants);QOLBAR_TEST_MISSING_SIGS</DefineConstants>`. À la fin d'`Initialize`, un bloc `#if QOLBAR_TEST_MISSING_SIGS` remet à zéro les 5 éléments facultatifs (avant les avertissements) et écrit `LogWarning("QOLBAR_TEST_MISSING_SIGS is active")`.

- [ ] **Step 3: Compiler les deux variantes**

Run: `export DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/; dotnet build -c Release 2>&1 | tail -3 && dotnet build -c Release -p:QoLBarTestMissingSigs=true -o /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/qolbar-missing-sigs 2>&1 | tail -3`
Expected: deux builds à `0 Error(s)`.

- [ ] **Step 4: Vérifier les signatures**

Run: la commande de Task 1 Step 6.
Expected: 5 signatures, toutes `optional`, toutes à 1 occurrence, `exit=0`.

- [ ] **Step 5: Commit**

```bash
git add Game.cs QoLBar.cs QoLBar.csproj
git commit -m "Make non-essential signatures optional so the plugin still loads"
```

### Task 4: Paquet du fork, changelog et générateur de repo.json

**Files:**
- Modify: `QoLBar.json` (`Author` = `"UnknownX, Neprena"`, `RepoUrl` = `"https://github.com/Neprena/QoLBar"`, `IconUrl` = `"https://raw.githubusercontent.com/Neprena/QoLBar/master/images/icon.png"`)
- Modify: `QoLBar.csproj` (`<Version>3.0.0.0</Version>`)
- Modify: `README.md` (section « Fork Neprena » en tête, en français)
- Create: `images/icon.png` (copie de `https://raw.githubusercontent.com/goatcorp/PluginDistD17/main/stable/QoLBar/images/icon.png`)
- Create: `CHANGELOG.md` (sections `## 3.0.0.0`)
- Create: `scripts/update_repo_json.py`
- Test: `scripts/test_update_repo_json.py`

**Interfaces:**
- Produces (module `update_repo_json`) :
  - `changelog_section(markdown: str, version: str) -> str` : texte sous `## <version>` jusqu'au `## ` suivant, sans espaces autour ; `KeyError` si absent.
  - `build_entry(manifest: dict, repo: str, changelog: str, last_update: int) -> dict`
  - CLI : `python3 scripts/update_repo_json.py --manifest <QoLBar.json du zip> --changelog CHANGELOG.md --repo Neprena/QoLBar (--out repo.json | --print-notes)`. `--out` écrit `[entry]` (indent 2, `ensure_ascii=False`, saut de ligne final) ; `--print-notes` imprime la section du changelog.

- [ ] **Step 1: Écrire les tests**

```python
MANIFEST = {"Author": "UnknownX, Neprena", "Name": "QoL Bar", "InternalName": "QoLBar",
            "AssemblyVersion": "3.0.0.0", "Punchline": "p", "Description": "d", "DalamudApiLevel": 15,
            "IconUrl": "https://raw.githubusercontent.com/Neprena/QoLBar/master/images/icon.png",
            "CategoryTags": ["UI", "utility"]}
def test_changelog_section(self):
    md = "# Changelog\n\n## 3.1.0.0\n- b\n\n## 3.0.0.0\n- a\n"
    self.assertEqual(changelog_section(md, "3.0.0.0"), "- a")
    self.assertEqual(changelog_section(md, "3.1.0.0"), "- b")
    with self.assertRaises(KeyError): changelog_section(md, "9.9.9.9")
def test_build_entry(self):
    e = build_entry(MANIFEST, "Neprena/QoLBar", "- a", 1790000000)
    link = "https://github.com/Neprena/QoLBar/releases/download/v3.0.0.0/latest.zip"
    self.assertEqual((e["DownloadLinkInstall"], e["DownloadLinkUpdate"], e["DownloadLinkTesting"]), (link, link, link))
    self.assertEqual(e["AssemblyVersion"], "3.0.0.0")
    self.assertEqual(e["InternalName"], "QoLBar")
    self.assertEqual(e["DalamudApiLevel"], 15)
    self.assertEqual(e["RepoUrl"], "https://github.com/Neprena/QoLBar")
    self.assertEqual(e["ApplicableVersion"], "any")
    self.assertEqual((e["Changelog"], e["LastUpdate"]), ("- a", 1790000000))
```

- [ ] **Step 2: Vérifier qu'ils échouent**

Run: `python3 -m unittest discover -s scripts -p 'test_*.py' -v`
Expected: FAIL (`No module named 'update_repo_json'`), les 9 tests de Task 1 OK.

- [ ] **Step 3: Implémenter `scripts/update_repo_json.py`**

Champs de l'entrée : ceux du manifeste listés dans `MANIFEST` + `ApplicableVersion`, `RepoUrl`, les trois liens, `Changelog`, `LastUpdate`. Même forme que `~/Projects/eorzea-events-plugin/repo.json`.

- [ ] **Step 4: Vérifier que les tests passent**

Run: `python3 -m unittest discover -s scripts -p 'test_*.py' -v`
Expected: 11 tests OK.

- [ ] **Step 5: Manifeste, version, icône, changelog, README**

Appliquer les changements de la liste **Files**. `CHANGELOG.md` `## 3.0.0.0` : correctif 7.58hf1 ; envoi de commande et macros via ClientStructs ; fonctions secondaires facultatives ; dépôt perso. README, section en tête : fork non officiel de UnknownX7/QoLBar, crédit, pas de licence en amont donc usage personnel, URL du dépôt et installation (`/xlsettings` → Expérimental → dépôts personnalisés), procédure après un patch (lancer `scripts/check_signatures.py`, corriger, monter la version, taguer).

- [ ] **Step 6: Vérifier le paquet et le générateur**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build -c Release 2>&1 | grep "Error(s)" ; python3 -c "import json;d=json.load(open('bin/Release/QoLBar.json'));print(d['AssemblyVersion'],d['Author'],d['RepoUrl'],d['DalamudApiLevel'])" && python3 scripts/update_repo_json.py --manifest bin/Release/QoLBar.json --changelog CHANGELOG.md --repo Neprena/QoLBar --out /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/repo.json && cat /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/repo.json`
Expected: `0 Error(s)`, puis `3.0.0.0 UnknownX, Neprena https://github.com/Neprena/QoLBar 15`, puis un tableau JSON avec les liens `.../download/v3.0.0.0/latest.zip`.

- [ ] **Step 7: Commit**

```bash
git add QoLBar.json QoLBar.csproj README.md images/icon.png CHANGELOG.md scripts/update_repo_json.py scripts/test_update_repo_json.py
git commit -m "Package the fork as 3.0.0.0 with its own repo.json generator"
```

### Task 5: Compilation et releases GitHub

**Files:**
- Create: `.github/workflows/build.yml`
- Create: `.github/workflows/release.yml`

**Interfaces:**
- Produces : artefact `QoLBar` (contient `latest.zip`) ; `build.yml` appelable par `workflow_call`.

- [ ] **Step 1: `build.yml`**

Déclencheurs : `push` (branches `master`, `fork/**`), `pull_request`, `workflow_call`. `env: DALAMUD_TRACK: "stg/"` (seul endroit où la piste est fixée). Job `build` sur `windows-latest` : checkout ; setup-dotnet `10.0.x` ; téléchargement de `https://goatcorp.github.io/dalamud-distrib/${DALAMUD_TRACK}latest.zip`, extraction dans `$RUNNER_TEMP/dalamud`, `DALAMUD_HOME` pointé dessus (avec `/` final) ; `python -m unittest discover -s scripts -p "test_*.py" -v` ; `dotnet build QoLBar.csproj -c Release` ; upload de `bin/Release/QoLBar/latest.zip` en artefact `QoLBar`.

- [ ] **Step 2: `release.yml`**

Déclencheur : tag `v*.*.*.*`. `permissions: contents: write`. Job `build` : `uses: ./.github/workflows/build.yml`. Job `release` (`needs: build`, `ubuntu-latest`) : checkout de `master` ; téléchargement de l'artefact ; extraction de `QoLBar.json` du zip ; échec si `v<AssemblyVersion>` ≠ `$GITHUB_REF_NAME` ; `gh release create "$GITHUB_REF_NAME" latest.zip --title "QoL Bar $GITHUB_REF_NAME" --notes "<sortie de --print-notes>"` ; `update_repo_json.py --out repo.json` ; commit `Update repo.json for <tag>` par `github-actions[bot]` ; push sur `master`.

- [ ] **Step 3: Pousser la branche et vérifier la CI**

Run: `git add .github/workflows && git commit -m "Add build and release workflows" && git push -u origin fork/v3 && sleep 5 && gh run watch -R Neprena/QoLBar $(gh run list -R Neprena/QoLBar --branch fork/v3 --limit 1 --json databaseId --jq '.[0].databaseId') --exit-status`
Expected: run `Build` réussi. Puis `gh run download -R Neprena/QoLBar -n QoLBar -D /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/ci-artifact && unzip -l /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/ci-artifact/latest.zip` liste `QoLBar.dll`, `QoLBar.json`, `QoLBar.deps.json`.

### Task 6: Point d'étape A — test en jeu et release 3.0.0.0

**Files:** aucun changement de code (sauf correctifs issus du test).

- [ ] **Step 1: Déployer le build normal**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build -c Release 2>&1 | grep "Error(s)" && strings -el bin/Release/QoLBar.dll | grep -c QOLBAR_TEST_MISSING_SIGS; cp bin/Release/QoLBar.dll bin/Release/QoLBar.json bin/Release/QoLBar.deps.json /mnt/c/Users/yann/Documents/XIVDev/QoLBar/`
Expected: `0 Error(s)` puis `0` (le build normal ne contient pas le mode de test).

- [ ] **Step 2: Yann teste (liste A1)**

Préalable unique : QoL Bar officiel désactivé ; `C:\Users\yann\Documents\XIVDev\QoLBar\QoLBar.dll` ajouté aux emplacements dev ; plugin dev activé.
- la barre « Neprena » apparaît, les 11 boutons ouvrent leur plugin, `/qolbar` s'ouvre ;
- un bouton de test `/e test` affiche « test » dans le chat (envoi via ClientStructs) ;
- un bouton de test `//m` / `/e un` / `/e deux` / `//m` affiche « un » puis « deux » (hook de macro via ClientStructs).
Expected: tout OK. Sinon : retour en Partie A avec superpowers:systematic-debugging.

- [ ] **Step 3: Yann teste le build « signatures absentes » (liste A2)**

Run: `strings -el /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/qolbar-missing-sigs/QoLBar.dll | grep -c QOLBAR_TEST_MISSING_SIGS && cp /tmp/claude-1000/-home-yann/cef258bc-8aac-4316-9ba7-2fe67c072163/scratchpad/qolbar-missing-sigs/QoLBar.dll /mnt/c/Users/yann/Documents/XIVDev/QoLBar/` (attendu : `1`), puis recharger le plugin dev.
- le plugin se charge ; `/xllog` montre `QOLBAR_TEST_MISSING_SIGS is active` et les avertissements ;
- un bouton `/e 1` / `/e 2` / `/e 3` affiche les 3 lignes ;
- `/performance 1` affiche le message « Instrument playback is unavailable… » ;
- une macro `//m` de 16 lignes `/e x` affiche « Macros using more than 15 lines are unavailable… » et n'exécute rien.

- [ ] **Step 4: Remettre le build normal**

Run: la commande de Step 1.

- [ ] **Step 5: Fusionner, taguer, publier**

Run: `git switch master && git merge --ff-only fork/v3 && git push origin master && git tag v3.0.0.0 && git push origin v3.0.0.0 && sleep 5 && gh run watch -R Neprena/QoLBar $(gh run list -R Neprena/QoLBar --workflow release.yml --limit 1 --json databaseId --jq '.[0].databaseId') --exit-status && git pull --ff-only && curl -s https://raw.githubusercontent.com/Neprena/QoLBar/master/repo.json | python3 -c "import json,sys;print(json.load(sys.stdin)[0]['AssemblyVersion'])"`
Expected: run `Release` réussi, release `v3.0.0.0` avec `latest.zip`, `3.0.0.0` affiché (le cache raw peut prendre quelques minutes).

- [ ] **Step 6: Yann bascule sur le dépôt perso**

Retirer l'emplacement dev ; ajouter l'URL du dépôt dans `/xlsettings` → Expérimental → dépôts personnalisés ; installer « QoL Bar » 3.0.0.0 ; la barre « Neprena » est là. Puis `git switch fork/v3 && git merge --ff-only master` (récupère le commit `repo.json` de la CI, sinon la fusion de la partie B ne sera plus en avance rapide).

# Partie B — 3.1.0.0 : PR en attente et bouton Plugin

### Task 7: PR #95, conditions de niveau

**Files:**
- Create (par fusion): `Conditions/Level.cs`

- [ ] **Step 1: Fusionner**

Run: `git fetch upstream pull/95/head:pr-95 && git merge --no-ff pr-95 -m "Merge upstream PR #95: level conditions"`
Expected: fusion sans conflit.

- [ ] **Step 2: Adapter à l'API 15**

Dans `Conditions/Level.cs`, remplacer les 4 `DalamudApi.ClientState.LocalPlayer` par `DalamudApi.ObjectTable.LocalPlayer` (modèle : `Conditions/Job.cs:11`).

- [ ] **Step 3: Compiler et committer**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build -c Release 2>&1 | tail -3 && git commit -am "Adapt level conditions to API 15"`
Expected: `0 Error(s)`.

### Task 8: PR #85, cache des raccourcis clavier

**Files:**
- Modify (par fusion): `Keybind.cs`, `Configuration.cs`, `UI/BarUI.cs`, `UI/ShortcutUI.cs`

- [ ] **Step 1: Fusionner**

Run: `git fetch upstream pull/85/head:pr-85 && git merge --no-ff pr-85 -m "Merge upstream PR #85: cache hotkeys per bar"`
Expected: conflit dans `Keybind.cs` seulement.

- [ ] **Step 2: Résoudre**

Garder les `using` actuels (`Dalamud.Bindings.ImGui`, pas `ImGuiNET` ni `Dalamud.Logging`). Garder de la PR : `disabled` calculé une fois dans `Run()`, `InvalidateCache()`, `CacheBarHotkeys`, la suppression de `AddHotkey` et des `SetupHotkeys` de `BarUI` / `ShortcutUI`. `PluginLog.LogInformation(...)` devient `DalamudApi.LogInfo(...)`.
Règle d'abandon (spec) : si la résolution touche autre chose que le périmètre de la PR, `git merge --abort` et une ligne dans le README.

- [ ] **Step 3: Compiler et conclure la fusion**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build -c Release 2>&1 | tail -3 && git add -A Keybind.cs && git commit --no-edit`
Expected: `0 Error(s)`, commit de fusion créé. Vérifier aussi `grep -rn "SetupHotkeys\|AddHotkey" --include=*.cs .` : seul `Keybind.SetupHotkeys` subsiste.

### Task 9: Bouton Plugin — modèle, logique pure et service

**Files:**
- Modify: `Configuration.cs:60-75` (énumération et champ)
- Modify: `QoLBar.csproj` (`<Compile Remove="tests/**" />`)
- Modify: `QoLBar.cs` (initialisation après `Game.Initialize()` ligne 69, libération près de `Game.Dispose()` ligne 277)
- Create: `PluginShortcutLogic.cs` (aucune dépendance Dalamud)
- Create: `PluginShortcuts.cs`
- Test: `tests/QoLBar.Tests/` (projet xunit), `tests/QoLBar.Tests/PluginShortcutLogicTests.cs`

**Interfaces:**
- Produces :
  - `ShCfg.ShortcutType.Plugin` (valeur 3, ajoutée en dernier)
  - `ShCfg.PluginInternalName` : `[JsonProperty("pI")] [DefaultValue("")] public string PluginInternalName = string.Empty;`
  - `public enum PluginShortcutState { NotInstalled, Disabled, NoWindow, Ready }` (namespace `QoLBar`, dans `PluginShortcutLogic.cs`)
  - `PluginShortcutLogic.GetState(bool installed, bool loaded, bool hasMainUi, bool hasConfigUi) -> PluginShortcutState`
  - `PluginShortcutLogic.GuessPlugin(string command, IReadOnlyList<(string InternalName, string Name)> plugins) -> string?` (renvoie un `InternalName`)
  - `public sealed record PluginEntry(string InternalName, string Name, bool IsLoaded, bool HasMainUi, bool HasConfigUi, string IconUrl)`
  - `PluginShortcuts.Initialize()`, `PluginShortcuts.Dispose()`, `PluginShortcuts.Refresh()`
  - `PluginShortcuts.Plugins -> IReadOnlyList<PluginEntry>` (chargés d'abord, puis par `Name`)
  - `PluginShortcuts.Find(string internalName) -> PluginEntry?`
  - `PluginShortcuts.GetState(string internalName) -> PluginShortcutState`
  - `PluginShortcuts.Open(string internalName, bool config) -> void`

- [ ] **Step 1: Créer le projet de tests**

Run: `dotnet new xunit -o tests/QoLBar.Tests -f net10.0 && rm tests/QoLBar.Tests/UnitTest1.cs` puis ajouter au `.csproj` de test `<Compile Include="../../PluginShortcutLogic.cs" Link="PluginShortcutLogic.cs" />`, et `<Compile Remove="tests/**" />` dans `QoLBar.csproj`.

- [ ] **Step 2: Écrire les tests**

```csharp
static readonly (string, string)[] Plugins = [("Weatherman", "Weatherman"), ("AutoDuty", "AutoDuty"),
    ("Penumbra", "Penumbra"), ("CustomizePlus", "Customize+"), ("SimpleHeels", "Simple Heels"),
    ("SimpleTweaksPlugin", "Simple Tweaks"), ("ChatTwo", "Chat 2"), ("ChatProximity", "Chat Proximity")];

[Theory]
[InlineData("/penumbra", "Penumbra")]             // exact InternalName
[InlineData("/AutoDuty", "AutoDuty")]             // casse ignorée
[InlineData("/customize", "CustomizePlus")]       // nom normalisé "customize"
[InlineData("/heels", "SimpleHeels")]             // contient
[InlineData("/tweaks", "SimpleTweaksPlugin")]     // contient
[InlineData("/penumbra toggle\n/e x", "Penumbra")]// premier mot de la première ligne
[InlineData("/chat", null)]                       // ambigu : ChatTwo et ChatProximity
[InlineData("/select", null)]                     // aucun plugin
[InlineData("penumbra", null)]                    // pas une commande
[InlineData("", null)]
public void GuessPlugin(string command, string? expected) => Assert.Equal(expected, PluginShortcutLogic.GuessPlugin(command, Plugins));

[Theory]
[InlineData(false, false, false, false, PluginShortcutState.NotInstalled)]
[InlineData(true, false, true, true, PluginShortcutState.Disabled)]
[InlineData(true, true, false, false, PluginShortcutState.NoWindow)]
[InlineData(true, true, false, true, PluginShortcutState.Ready)]
[InlineData(true, true, true, false, PluginShortcutState.Ready)]
public void GetState(bool installed, bool loaded, bool main, bool config, PluginShortcutState expected)
    => Assert.Equal(expected, PluginShortcutLogic.GetState(installed, loaded, main, config));
```

- [ ] **Step 3: Vérifier qu'ils échouent**

Run: `dotnet test tests/QoLBar.Tests 2>&1 | tail -5`
Expected: échec de compilation (`PluginShortcutLogic` introuvable).

- [ ] **Step 4: Implémenter `PluginShortcutLogic.cs`**

`GuessPlugin` : premier mot de la première ligne ; `null` s'il ne commence pas par `/` ou est vide ; normalisation = minuscules sans caractères non alphanumériques, appliquée au mot, à `InternalName` et à `Name`. Trois niveaux dans l'ordre : égalité, préfixe, contient. À chaque niveau : 1 seul `InternalName` distinct → le renvoyer ; plusieurs → `null` ; aucun → niveau suivant.

- [ ] **Step 5: Vérifier que les tests passent**

Run: `dotnet test tests/QoLBar.Tests 2>&1 | tail -3`
Expected: `Passed!  - Failed: 0, Passed: 15`.

- [ ] **Step 6: Modèle et service**

Ajouter l'énumération et le champ de **Interfaces** à `Configuration.cs`. `PluginShortcuts.cs` : liste construite depuis `DalamudApi.PluginInterface.InstalledPlugins` (`IExposedPlugin` : `InternalName`, `Name`, `IsLoaded`, `HasMainUi`, `HasConfigUi`, `Manifest.IconUrl`), reconstruite par `Refresh()` et sur `ActivePluginsChanged` ; jamais à chaque image. `Open` relit `InstalledPlugins` pour trouver l'`IExposedPlugin` : `config` → `OpenConfigUi()` si `HasConfigUi`, sinon `OpenMainUi()` ; sinon `OpenMainUi()` si `HasMainUi`, sinon `OpenConfigUi()`. Plugin non chargé ou sans fenêtre : `QoLBar.PrintError($"{name} is not loaded.")` ou `$"{name} has no window."`. `InvalidOperationException` attrapée et affichée de la même façon. Brancher `Initialize`/`Dispose` dans `QoLBar.cs`.

- [ ] **Step 7: Compiler, tester, committer**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build QoLBar.csproj -c Release 2>&1 | tail -3 && dotnet test tests/QoLBar.Tests 2>&1 | tail -2`
Expected: `0 Error(s)` et 15 tests OK. Puis :

```bash
git add Configuration.cs QoLBar.csproj QoLBar.cs PluginShortcutLogic.cs PluginShortcuts.cs tests/QoLBar.Tests
git commit -m "Add plugin shortcut model, matching logic and plugin state service"
```

### Task 10: Bouton Plugin — cache des icônes

**Files:**
- Create: `PluginIconRules.cs` (aucune dépendance Dalamud)
- Create: `PluginIconCache.cs`
- Modify: `QoLBar.cs` (libération)
- Modify: `tests/QoLBar.Tests/QoLBar.Tests.csproj` (lien vers `PluginIconRules.cs`)
- Test: `tests/QoLBar.Tests/PluginIconRulesTests.cs`

**Interfaces:**
- Consumes : `PluginEntry` (Task 9).
- Produces :
  - `PluginIconRules.MaxBytes` = `1_048_576`
  - `PluginIconRules.IsSafeFileName(string internalName) -> bool` (`^[A-Za-z0-9_.-]{1,100}$`, ni `.` ni `..`)
  - `PluginIconRules.IsAllowedUrl(string? url) -> bool` (URL absolue en `https` uniquement)
  - `PluginIconRules.NeedsDownload(string? cachedUrl, string currentUrl, bool fileExists) -> bool`
  - `PluginIconCache.Get(PluginEntry plugin) -> IDalamudTextureWrap?` (`null` tant que l'icône n'est pas prête ou en cas d'échec)
  - `PluginIconCache.Dispose()`

- [ ] **Step 1: Écrire les tests**

```csharp
[Theory] [InlineData("Penumbra", true)] [InlineData("SimpleTweaksPlugin", true)] [InlineData("../x", false)]
[InlineData("a/b", false)] [InlineData("..", false)] [InlineData("", false)]
public void IsSafeFileName(string name, bool ok) => Assert.Equal(ok, PluginIconRules.IsSafeFileName(name));

[Theory] [InlineData("https://raw.githubusercontent.com/x/icon.png", true)] [InlineData("http://example.com/i.png", false)]
[InlineData("file:///C:/x.png", false)] [InlineData("icon.png", false)] [InlineData(null, false)]
public void IsAllowedUrl(string? url, bool ok) => Assert.Equal(ok, PluginIconRules.IsAllowedUrl(url));

[Theory] [InlineData(null, "https://a/i.png", false, true)] [InlineData("https://a/i.png", "https://a/i.png", true, false)]
[InlineData("https://a/old.png", "https://a/i.png", true, true)] [InlineData("https://a/i.png", "https://a/i.png", false, true)]
public void NeedsDownload(string? cached, string current, bool exists, bool expected)
    => Assert.Equal(expected, PluginIconRules.NeedsDownload(cached, current, exists));
```

- [ ] **Step 2: Vérifier qu'ils échouent**

Run: `dotnet test tests/QoLBar.Tests 2>&1 | tail -5`
Expected: échec de compilation (`PluginIconRules` introuvable).

- [ ] **Step 3: Implémenter `PluginIconRules.cs`**

- [ ] **Step 4: Vérifier que les tests passent**

Run: `dotnet test tests/QoLBar.Tests 2>&1 | tail -3`
Expected: `Failed: 0, Passed: 30`.

- [ ] **Step 5: Implémenter `PluginIconCache.cs`**

Dossier `Path.Combine(DalamudApi.PluginInterface.ConfigDirectory.FullName, "pluginIcons")`, fichiers `<InternalName>.png` et `<InternalName>.url` (URL d'origine). `Get` : si le nom ou l'URL sont refusés par les règles → `null` ; si `NeedsDownload` → un seul téléchargement en arrière-plan par plugin et par session (`Task.Run`, `HttpClient` statique, délai 10 s, refus au-delà de `MaxBytes`, écriture dans un fichier temporaire puis déplacement), échec → `LogWarning` et plus d'essai pendant la session ; sinon `DalamudApi.TextureProvider.GetFromFileAbsolute(path).GetWrapOrDefault()` (ne pas libérer le wrap). `Dispose` annule les téléchargements en cours.

- [ ] **Step 6: Compiler, tester, committer**

Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build QoLBar.csproj -c Release 2>&1 | tail -3 && dotnet test tests/QoLBar.Tests 2>&1 | tail -2`
Expected: `0 Error(s)`, 30 tests OK. Puis :

```bash
git add PluginIconRules.cs PluginIconCache.cs QoLBar.cs tests/QoLBar.Tests
git commit -m "Add plugin icon cache with download safety rules"
```

### Task 11: Bouton Plugin — interface

**Files:**
- Create: `UI/PluginShortcutUI.cs`
- Modify: `UI/ShortcutUI.cs` (`OnClick` vers la ligne 101, dessin lignes 160-300, onglet « Shortcut » ligne 431)
- Modify: `UI/ConfigEditorUI.cs:122-140` (type et champ Command)
- Modify: `UI/PieUI.cs:97,113,134` (libellés)
- Modify: `Importing.cs:143-170` (`CleanShortcut`)
- Modify: `.github/workflows/build.yml` (étape `dotnet test tests/QoLBar.Tests`)

**Interfaces:**
- Consumes : `PluginShortcuts.*`, `PluginShortcutLogic.GuessPlugin` (Task 9), `PluginIconCache.Get` (Task 10), `ImGuiEx.IconButton(string id, IDalamudTextureWrap icon, IconSettings settings)` (existant).
- Produces (`static class PluginShortcutUI`) :
  - `GetLabel(ShCfg sh) -> string` : nom affiché du plugin, ou `InternalName` s'il n'est pas installé
  - `GetTooltip(ShCfg sh) -> string` : nom + raison (`"Plugin not installed"`, `"Plugin disabled"`, `"This plugin has no window"`) ou `"Ctrl + click: plugin settings"` si `Ready` et `HasConfigUi`
  - `IsDimmed(ShCfg sh) -> bool` : état ≠ `Ready`
  - `DrawPluginPicker(ShCfg sh, bool editing) -> void`

- [ ] **Step 1: Clic**

Dans `ShortcutUI.OnClick` : `case ShortcutType.Plugin: PluginShortcuts.Open(Config.PluginInternalName, mouse && ImGui.GetIO().KeyCtrl); break;`. Dans le dessin, la fermeture de catégorie après clic (`sh.Type == ShortcutType.Command`) inclut aussi `ShortcutType.Plugin`.

- [ ] **Step 2: Dessin**

Pour un bouton Plugin : nom vide → `GetLabel` comme texte ; si en plus `PluginIconCache.Get` renvoie une texture, dessiner avec `ImGuiEx.IconButton("icon", wrap, settings)` et les mêmes `IconSettings` que les icônes du jeu (taille, zoom, décalage, rotation, couleur, cadre = `QoLBar.Config.UseIconFrame`). Nom renseigné → comportement actuel. Infobulle : celle de `##` si présente, sinon `GetTooltip`. `IsDimmed` → `ImGui.PushStyleVar(ImGuiStyleVar.Alpha, ImGui.GetStyle().Alpha * 0.4f)` autour du bouton. Menus radiaux : libellé texte `GetLabel` quand le nom est vide, sans icône de plugin (écart assumé avec la spec : Yann n'utilise pas de menus radiaux).

- [ ] **Step 3: Édition**

`ConfigEditorUI` : quatrième bouton radio `"Plugin"` (valeur 3), positions à 1/4, 2/4, 3/4 de la largeur. Au passage vers Plugin : `sh.PluginInternalName = PluginShortcutLogic.GuessPlugin(sh.Command, …) ?? sh.PluginInternalName`. Pour Plugin, le champ « Command » est remplacé par `PluginShortcutUI.DrawPluginPicker` : liste déroulante `"Plugin##PluginPicker"` avec filtre texte, entrées `"Name (InternalName)"` suivies de `" [disabled]"` si non chargé, `PluginShortcuts.Refresh()` à l'ouverture, `QoLBar.Config.Save()` à la sélection si `editing`, et l'aide `"Leave the name empty to show the plugin icon."`. L'éditeur de mode (`ShortcutUI.cs:431`) n'apparaît pas pour Plugin.

- [ ] **Step 4: Export**

`Importing.CleanShortcut` : type ≠ Plugin → `PluginInternalName` remis à sa valeur par défaut ; type Plugin → `Command` et `Mode` remis à leur valeur par défaut (comme Spacer).

- [ ] **Step 5: Compiler, tester, CI**

Ajouter `dotnet test tests/QoLBar.Tests` à `build.yml` après les tests Python. Run: `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/ dotnet build QoLBar.csproj -c Release 2>&1 | tail -3 && dotnet test tests/QoLBar.Tests 2>&1 | tail -2 && python3 scripts/check_signatures.py --exe "/mnt/c/Program Files (x86)/Steam/steamapps/common/FINAL FANTASY XIV Online/game/ffxiv_dx11.exe"; echo exit=$?`
Expected: `0 Error(s)`, 30 tests OK, `exit=0`.

- [ ] **Step 6: Commit et CI**

```bash
git add UI/PluginShortcutUI.cs UI/ShortcutUI.cs UI/ConfigEditorUI.cs UI/PieUI.cs Importing.cs .github/workflows/build.yml
git commit -m "Add the Plugin shortcut type to bars, categories, pies and the editor"
git push origin fork/v3
```
Expected: run `Build` réussi sur `fork/v3` (`gh run watch … --exit-status`).

### Task 12: Point d'étape B — test en jeu et release 3.1.0.0

**Files:**
- Modify: `QoLBar.csproj` (`<Version>3.1.0.0</Version>`), `CHANGELOG.md` (`## 3.1.0.0`), `README.md` (boutons Plugin, conditions de niveau)

- [ ] **Step 1: Version, changelog, README, build, déploiement dev**

Changelog 3.1.0.0 : boutons Plugin, conditions de niveau (PR #95), cache des raccourcis (PR #85). README : boutons Plugin, et une config qui en contient n'est pas comprise par le QoLBar officiel (rappeler la sauvegarde `QoLBar.json.bak-2026-12-02`). Build Release, copie vers `/mnt/c/Users/yann/Documents/XIVDev/QoLBar/`. Commit `Prepare 3.1.0.0`.

- [ ] **Step 2: Yann teste (liste B)**

Préalable : désactiver le QoL Bar installé depuis le dépôt, réactiver l'emplacement dev.
- B1 : les 11 boutons existants marchent toujours ; une condition « Level ≥ » cache et montre une barre de test ; un raccourci clavier sur un bouton marche, et un raccourci modifié marche tout de suite.
- B2 : un bouton converti en Plugin (Penumbra présélectionné depuis `/penumbra`) ouvre Penumbra ; Ctrl + clic ouvre ses réglages.
- B3 : nom vide → icône du plugin ; un plugin sans icône (ex. un plugin dev) affiche son nom.
- B4 : plugin désactivé dans `/xlplugins` → bouton grisé, infobulle « Plugin disabled », clic → message dans le chat ; réactivé → normal.
- B5 : raccourci Ctrl+1 sur un bouton Plugin → fenêtre principale, pas les réglages.
- B6 : export d'un bouton Plugin puis import → même plugin ; import d'un export existant de la barre « Neprena » → identique.

- [ ] **Step 3: Fusionner, taguer, publier**

Run: même commande que Task 6 Step 5 avec `v3.1.0.0`.
Expected: release `v3.1.0.0`, `repo.json` à `3.1.0.0`.

- [ ] **Step 4: Yann revient au dépôt perso**

Retirer l'emplacement dev, réactiver QoL Bar du dépôt, appliquer la mise à jour 3.1.0.0 depuis `/xlplugins`.
