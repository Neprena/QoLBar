# Fork QoLBar (Neprena) : design

Date : 2026-12-02. Dépôt : `Neprena/QoLBar`, fork de `UnknownX7/QoLBar`.
Clone local : `~/Projects/QoLBar` (remotes `origin` = fork, `upstream` = UnknownX7).

## Intention

QoLBar ne se charge plus depuis le patch 7.58hf1 (2026-12-01) et Dalamud a banni la
version 2.3.3.9 et les précédentes. L'auteur publie peu. Yann veut un fork qu'il maîtrise :
qui se charge, qui résiste mieux aux patchs suivants, et qui sert mieux son usage.

Son usage réel (lu dans `pluginConfigs/QoLBar.json`) : une seule barre « Neprena » de
11 boutons, chacun lance une commande de plugin (`/weatherman`, `/autoduty`, `/penumbra`,
`/glamourer`, `/snowcloak`, `/customize`, `/heels`, `/cammy`, `/honorific`, `/select`,
`/tweaks`). Aucun menu radial (pie), aucune condition d'affichage, aucune macro.
C'est un lanceur de plugins.

Yann a choisi de faire trois pistes :

1. Résister aux prochains patchs.
2. Un vrai lanceur de plugins : un nouveau type de bouton « Plugin » (option A).
3. Reprendre les contributions utiles des autres forks et des PR en attente.

## Point de départ

- Branche `fix/7.58hf1-macro-signature`, commit `2541cd7`, au-dessus de `upstream/master` (`eb1da5f`).
- Ce commit remplace la signature `48 8D 77 70 BF ?? 00 00 00` (0 occurrence dans le jeu
  `2026.11.25.0000.0000`) par `48 8D ?? 70 ?? ?? 00 00 00 ?? ?? ?? ?? ?? ?? ?? ?? ?? 49 8D 14 36`
  (1 occurrence, octet `0F` à +0x5) et passe la version à 2.3.3.10.
- Compilé, copié en plugin dev dans `C:\Users\yann\Documents\XIVDev\QoLBar\`.
  Pas encore testé en jeu.
- Config d'origine sauvegardée : `pluginConfigs\QoLBar.json.bak-2026-12-02`.

## Objectifs

- Le plugin se charge tant que les fonctions indispensables (envoyer une commande) marchent.
- Après un patch, un script dit en quelques secondes quelles signatures ont cassé.
- Les mises à jour du fork s'installent depuis `/xlplugins`, comme un plugin normal.
- Un bouton peut ouvrir la fenêtre d'un plugin sans passer par sa commande.
- Les 11 boutons de Yann continuent de marcher sans rien toucher.

## Non-objectifs

- Traduction de l'interface en français.
- Les autres demandes ouvertes en amont (manette, conditions supplémentaires, etc.).
- Une identité séparée (autre `InternalName`) ou une cohabitation avec le QoLBar officiel.
- Une publication dans le dépôt officiel Dalamud.

## Anti-objectifs (échec même si « ça marche »)

- Perdre ou abîmer la barre existante de Yann.
- Une fonction secondaire qui casse et empêche tout le plugin de se charger.
- Casser `/qolbar`, `/qolicons`, `/qolvisible` ou l'IPC `QoLBar.*` utilisée par d'autres plugins.
- Envoyer des messages de chat sans la limite de débit actuelle (6 par seconde).
- Diverger au point de ne plus pouvoir fusionner les correctifs d'UnknownX7.

## Contraintes

- Dalamud API 15, SDK `Dalamud.NET.Sdk/15.0.0`, .NET SDK 10.0.403 sous WSL.
- Build local : `DALAMUD_HOME=/mnt/c/Users/yann/AppData/Roaming/XIVLauncher/addon/Hooks/dev/`.
  Ne pas utiliser `~/.xlcore/dalamud/Hooks/dev` : il date du 2026-11-04.
- Dalamud chargé par le jeu : 15.0.4.2 (commit `2a7b31cb`), ClientStructs `7a01d7b1`.
  Le lanceur de Yann est sur la branche **staging** de Dalamud (`DalamudBetaKind: "stg"`).
  Le 2026-12-02, staging et stable sont identiques (15.0.4.2, même commit) ; elles peuvent diverger.
- Bans Dalamud : `bannedplugin.json` associe un `InternalName` à un plafond de version
  (bloqué si version ≤ plafond). Les 145 entrées actuelles ont toutes un plafond.
  En gardant `InternalName` = `QoLBar`, le fork hérite des bans visant le QoLBar officiel.
- Exécutable du jeu : `/mnt/c/Program Files (x86)/Steam/steamapps/common/FINAL FANTASY XIV Online/game/ffxiv_dx11.exe`.
- Pas de test automatique possible dans le jeu : la vérification finale est une liste à
  cocher que Yann exécute en jeu.
- Le dépôt d'origine n'a pas de licence. Le fork reste à usage personnel : le README le dit
  « fork non officiel », crédite UnknownX, et le fork n'est proposé à aucun dépôt public.
  Partager l'URL du dépôt perso reste la décision de Yann.
- `InternalName` reste `QoLBar` : même fichier de config, mêmes commandes, même IPC.
  Le QoLBar officiel et le fork ne peuvent pas être installés en même temps.
- Garder les changements localisés (nouveaux fichiers quand c'est possible) pour fusionner
  facilement `upstream/master`.
- Style du code : celui d'UnknownX (C#, commentaires en anglais, interface en anglais).

## Approches

Pour la piste 2, deux approches ont été comparées :

- **A. Nouveau type de bouton « Plugin » (choisie par Yann).** On choisit un plugin dans une
  liste ; le clic ouvre sa fenêtre. Garde la barre telle que Yann l'a composée (choix et
  ordre des boutons).
- **B. Catégorie « Plugins » remplie automatiquement.** Zéro configuration, mais elle liste
  tous les plugins : Yann perdrait son choix de 11 boutons et leur ordre.

Écartée avant le choix : reconnaître le plugin d'un bouton « Commande » existant à partir de
sa commande. L'API Dalamud n'expose pas quel plugin a enregistré quelle commande
(`IReadOnlyCommandInfo` n'a pas de `LoaderAssemblyName` public).

Pour la piste 1, l'approche est d'utiliser les fonctions de ClientStructs quand elles existent
(l'équipe Dalamud les corrige à chaque patch) et de rendre facultatives les autres.
Alternative écartée : garder toutes les signatures maison et seulement les rendre plus robustes ;
cela laisse l'envoi de commande à la merci de chaque patch.

## Design

### Piste 1 : résister aux patchs

QoLBar cherche aujourd'hui 7 adresses lui-même (`Game.cs`). Nouveau traitement :

| Usage | Aujourd'hui | Après | Si introuvable |
|---|---|---|---|
| Envoyer une commande (`ProcessChatBox`) | signature maison | `UIModule.ProcessChatBoxEntry` de ClientStructs (même signature, maintenue par Dalamud) | — (indispensable) |
| Hook d'exécution de macro (`ExecuteMacroHook`) | signature maison | hook sur l'adresse `RaptureShellModule.MemberFunctionPointers.ExecuteMacro` de ClientStructs | — (indispensable) |
| Savoir si une commande envoie du chat (`GetCommandHandler`) | signature maison | inchangé, rendu facultatif | toute commande est traitée comme du chat, donc passe par la file limitée à 6/s : plus lent, jamais de spam |
| Lignes de macro copiées (`numCopiedMacroLinesPtr`) | `ScanText` | `TryScanText` | macros étendues limitées à 15 lignes, message d'avertissement une fois |
| Lignes de macro exécutées (`numExecutedMacroLinesPtr`) | `ScanText` | `TryScanText` | idem |
| Jouer d'un instrument (`performanceStruct`, `startPerformance`) | signatures maison | inchangé, rendu facultatif (`Fallibility.Fallible`) | `/performance` affiche une erreur au lieu de planter |

Une fonction facultative introuvable écrit un avertissement dans le log Dalamud et désactive
seulement sa fonction. Le plugin se charge.

**Script de vérification** `scripts/check-signatures.py` (Python 3, bibliothèque standard) :
- extrait toutes les signatures du code source (`[Signature("…")]`, `ScanText`, `TryScanText`, etc.) ;
- les cherche dans la section `.text` de l'exécutable du jeu (chemin en argument) ;
- affiche pour chacune : nombre d'occurrences, adresse, et si elle est facultative ;
- code de sortie non nul si une signature a 0 ou plusieurs occurrences ;
- avec en option le chemin de `bannedplugin.json` (dossier `dalamudAssets` de XIVLauncher) :
  avertit si la version du `.csproj` est sous un plafond de ban `QoLBar`.
Le script ne vérifie pas les signatures de ClientStructs (`ProcessChatBoxEntry`, `ExecuteMacro`) :
Dalamud ne se lance pas sur une version du jeu qu'il ne connaît pas, et chaque mise à jour de
Dalamud livre un ClientStructs validé pour cette version. Une panne de ce côté touche tous les
plugins et se règle par une mise à jour de Dalamud, pas du fork.
Base : le scanner déjà écrit pendant le diagnostic (même principe : PE, section `.text`,
jokers `??`).

**Compilation et distribution** :
- `.github/workflows/build.yml` : à chaque push et PR, runner Windows, .NET 10, build Release,
  le zip produit en artefact. Dalamud téléchargé depuis
  `https://goatcorp.github.io/dalamud-distrib/<piste>latest.zip`, la piste étant fixée à un seul
  endroit du workflow : `stg/` par défaut (ce que le jeu de Yann exécute), chaîne vide pour stable.
  Ainsi le plugin testé en jeu et le zip publié sont compilés contre le même ClientStructs.
- `.github/workflows/release.yml` : sur un tag `vX.Y.Z.W` égal à `<Version>` du `.csproj`
  (sinon échec), build, release GitHub avec `latest.zip`, puis mise à jour de `repo.json`
  (version, liens de téléchargement, `LastUpdate`, changelog) commitée sur `master`.
- `repo.json` à la racine, même structure que celui d'Eorzea Events
  (`~/Projects/eorzea-events-plugin/repo.json`). URL à ajouter dans Dalamud :
  `https://raw.githubusercontent.com/Neprena/QoLBar/master/repo.json`.
- Manifeste `QoLBar.json` : `Author` = `UnknownX, Neprena`, `RepoUrl` = le fork. Le nom
  affiché reste « QoL Bar ». L'icône est copiée dans le dépôt pour ne plus dépendre de
  `goatcorp/PluginDistD17`.
- README : fork non officiel, crédit à UnknownX, URL du dépôt perso, procédure d'installation,
  et procédure « après un patch » (lancer le script, corriger, taguer).

L'approbation de ce design vaut accord pour pousser sur `Neprena/QoLBar` (branches, `master`,
tags) et pour y créer les releases.

### Piste 2 : bouton « Plugin »

**Configuration** (`Configuration.cs`) :
- `ShortcutType.Plugin` ajouté à la fin de l'énumération (valeur 3 ; les valeurs existantes
  ne bougent pas).
- Nouveau champ dans `ShCfg` : le `InternalName` du plugin cible, avec une clé JSON courte
  inutilisée et une valeur par défaut vide (comme les autres champs).

**Affichage** :
- Nom du bouton renseigné : affichage comme aujourd'hui (texte, `::icône`, `##infobulle`).
- Nom vide : icône du plugin si elle est disponible, sinon le nom du plugin.
- Infobulle par défaut : le nom du plugin.
- Grisé, avec une infobulle qui dit pourquoi, quand le plugin n'est pas installé, est
  désactivé, ou n'a pas de fenêtre.
- L'état des plugins vient de `IDalamudPluginInterface.InstalledPlugins`, mis en cache et
  rafraîchi sur l'événement `ActivePluginsChanged`. Jamais d'énumération à chaque image.

**Clic** (clic gauche, raccourci clavier, catégories, menus radiaux) :
- plugin chargé avec fenêtre principale : `OpenMainUi()` ;
- sinon, plugin chargé avec fenêtre de réglages : `OpenConfigUi()` ;
- sinon : message d'erreur dans le chat (« X n'est pas chargé »), comme les autres erreurs
  de QoLBar.
- Ctrl + clic gauche : `OpenConfigUi()` si le plugin en a une.
- `OpenMainUi` n'est pas forcément une bascule : chaque plugin décide si un deuxième appel
  ferme sa fenêtre. Accepté tel quel.

**Icône du plugin** :
- Source : `Manifest.IconUrl` du plugin, téléchargée en HTTPS hors du thread de dessin.
- Cache : `<ConfigDirectory>/pluginIcons/<InternalName>.png`, retéléchargée si l'URL change.
- Affichage via `ITextureProvider.GetFromFile`. Échec (pas d'URL, réseau, format) : repli
  sur le nom, sans message à l'utilisateur.

**Édition** (`ConfigEditorUI.cs`) :
- quatrième bouton radio « Plugin » dans « Type » ;
- avec le type Plugin : une liste déroulante filtrable des plugins installés (nom affiché et
  `InternalName`), plugins chargés en premier ; les champs « Command » et « Mode » sont masqués ;
- en passant un bouton Commande au type Plugin, présélection du plugin dont le
  `InternalName` ou le nom correspond à la commande (`/penumbra` → Penumbra), sans distinguer
  majuscules et minuscules ; l'utilisateur confirme ;
- un texte d'aide : « Leave the name empty to show the plugin icon ».

**Import / export** (`Importing.cs`) : le nouveau champ survit à un export puis un import.

**Compatibilité** : une config contenant un bouton Plugin n'est pas comprise par le QoLBar
officiel. Le README le signale et rappelle la sauvegarde.

### Piste 3 : contributions des autres forks

Résultat de l'inventaire des 31 forks :
- Le correctif « disposition de l'interface » de Surlako (décalage `0xDC20` → `0xDC48`) est
  inutile : ClientStructs `7a01d7b1`, embarqué par Dalamud 15.0.4.2, a déjà `0xDC48`.
  Rien à reprendre.
- WayneXXDD : même correctif de signature que nous, plus une identité séparée (non voulue).
- Autres forks : adaptations au client chinois ou fusions simples. Rien à reprendre.

À fusionner, dans cet ordre, chacun dans son propre commit :
- PR #95 (Enriath, 2024-09) : conditions « niveau ≥ » et « niveau < ».
- PR #85 (nebel, 2023-06) : mise en cache des raccourcis clavier par barre.

Chaque PR est relue avant fusion. Si elle entre en conflit au-delà de son propre périmètre,
ou casse la compilation d'une façon qui demande de la réécrire, elle est abandonnée et le
README le note.

### Versions et livraison par étapes

1. Piste 1 → version **3.0.0.0**. Yann teste en jeu en plugin dev, puis première release et
   bascule vers le dépôt perso.
2. Pistes 2 et 3 → version **3.1.0.0**, même cycle.

Pourquoi la série 3.x : UnknownX numérote en 2.3.3.x depuis des années. Ses prochaines versions
(2.3.3.10, 2.3.4.0, 2.4.0.0…) seraient aussi celles du fork, et un ban visant l'une d'elles
bloquerait le fork même s'il marche. La série 3.x reste au-dessus des plafonds qu'un ban de
l'officiel posera dans un avenir prévisible. Si Dalamud bannissait un jour `QoLBar` sans
plafond, la parade serait un `InternalName` distinct avec migration de la config (ce qu'ont fait
les forks WayneXXDD et Surlako) : hors périmètre aujourd'hui.

Bascule du plugin dev vers le dépôt perso : retirer l'emplacement dev, ajouter l'URL du
dépôt dans `/xlsettings` → Expérimental, installer « QoL Bar » depuis ce dépôt.
Un plugin dev et un plugin installé avec le même `InternalName` ne se chargent pas ensemble.

### Vérification

Avant chaque remise à Yann :
- build Release sans nouvel avertissement ;
- `scripts/check-signatures.py` passe sur l'exécutable `2026.11.25.0000.0000` ;
- tests automatiques pour la logique pure, sans Dalamud : extraction et recherche des
  signatures (script Python), présélection du plugin à partir d'une commande ;
- build Debug avec une signature facultative volontairement fausse : le plugin doit se
  charger et prévenir.

Liste à cocher en jeu (Yann) :
- la barre « Neprena » apparaît, les 11 boutons ouvrent leur plugin, `/qolbar` s'ouvre ;
- un bouton converti en type Plugin ouvre la bonne fenêtre, Ctrl + clic ouvre les réglages ;
- nom vide : l'icône du plugin s'affiche ;
- plugin désactivé dans `/xlplugins` : le bouton se grise, le clic affiche le message.

## Décisions prises par Claude (à corriger si besoin)

- Garder `InternalName` = `QoLBar` plutôt qu'une identité séparée.
- Repli de `GetCommandHandler` : tout traiter comme du chat (sécurité avant vitesse).
- Ctrl + clic pour les réglages du plugin.
- Nom vide = icône du plugin ; pas d'option supplémentaire.
- Numéros de version 3.0.0.0 puis 3.1.0.0, pour rester au-dessus des bans visant l'officiel.
- CI et releases compilées contre Dalamud staging (la piste de Yann), modifiable en une ligne.
- Le script de signatures ne vérifie pas celles de ClientStructs (Dalamud s'en charge).
- Ordre de livraison : piste 1, puis pistes 2 et 3 ensemble.
- Interface ajoutée en anglais, comme le reste du plugin.

## Laissé au builder

- Clé JSON du nouveau champ, noms des classes et des fichiers.
- Détails des workflows GitHub (actions utilisées, mise en cache).
- Format exact de la sortie du script de signatures.
- Organisation des tests automatiques.
- Gestion fine du cache d'icônes (taille, nettoyage).
