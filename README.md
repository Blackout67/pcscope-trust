# PCScope TRUST

**Site et téléchargement : https://blackout67.github.io/pcscope-trust/** · [English](https://blackout67.github.io/pcscope-trust/en/)

**Vérifiez un PC portable Windows d'occasion avant de l'acheter.**

PCScope TRUST se lance depuis une clé USB, chez le vendeur. En 2 minutes environ, il contrôle l'usure et la puissance réelle de la machine, puis donne un verdict clair et la liste des points à négocier.

- **Portable** : rien à installer, double-clic sur `Lancer PCScope.cmd`.
- **Hors ligne** : fonctionne sans Internet.
- **Privé** : aucune donnée n'est envoyée. Le rapport est enregistré sur la clé (ou, si elle est protégée en écriture, dans `Documents\PCScope TRUST\rapports` du PC analysé).
- **Uniquement des outils intégrés à Windows** : aucun logiciel tiers, aucun pilote.

> Projet en cours de développement (v0.3.1). Les seuils des scores seront affinés grâce aux tests sur de vrais PC.

## Deux éditions, un seul programme

Le programme est écrit une seule fois, en C#, dans `src/`. Il existe sous deux formes :

| Édition | Lancement | Pour qui |
|---|---|---|
| **PowerShell** (distribuée aujourd'hui) | `Lancer PCScope.cmd` → `app/lancer.ps1` compile `src/*.cs` en mémoire avec le compilateur intégré à Windows, puis ouvre la fenêtre de PCScope TRUST | Testeurs et utilisateurs, dès maintenant |
| **.exe** (en préparation) | `PCScope TRUST.exe`, construit par `build.ps1` | Plus tard, une fois signé |

Les deux éditions exécutent exactement le même code : tester l'une revient à tester l'autre.

## Utilisation

1. Copiez le dossier sur une clé USB.
2. Sur le PC à vérifier, **branchez le chargeur** (sur batterie, Windows bride le processeur).
3. Double-cliquez sur `Lancer PCScope.cmd` et acceptez la demande d'autorisation Windows. Sans cette autorisation, l'analyse se fait quand même, mais l'état détaillé du disque n'est pas lisible.
4. Une fenêtre suit les 9 étapes de l'analyse, puis affiche le verdict et les deux scores.
5. Le rapport s'ouvre dans le navigateur. Il est enregistré dans le dossier `rapports` de la clé (ou, si la clé est protégée en écriture, dans `Documents\PCScope TRUST\rapports`). Bouton « Exporter en PDF » pour le garder.

Le rapport contient les numéros de série de la machine : ne le publiez pas. Pour partager un résultat, utilisez le bouton « Copier le résumé du test », qui n'en contient aucun.

## Ce qui est vérifié

| Élément | Ce que PCScope TRUST mesure |
|---|---|
| Batterie | Capacité d'origine et actuelle, % d'usure, cycles de charge, date de fabrication si fournie |
| Disque | État SMART, % de durée de vie consommée, heures d'utilisation, données écrites, erreurs, température, vitesse de lecture |
| Chaleur | Température au repos et en charge, ralentissement du processeur pendant un test de 30 s |
| Processeur | Modèle exact, cœurs, fréquence, test de puissance |
| Mémoire | Quantité, type, nombre de barrettes, emplacements libres, débit |
| Carte graphique, écran | Modèle, mémoire vidéo, résolution, taille et fabricant de la dalle |
| Ports et réseau | Wi-Fi, Bluetooth, webcam, Ethernet, lecteur SD, Thunderbolt/USB4 |
| Pièces d'origine | Numéros de série de la machine et des pièces, lien vers le site officiel du fabricant (ouvert seulement si vous cliquez ; pour Dell, le lien contient le n° de série, qui est alors transmis à Dell) |
| Âge | Date du BIOS, de la batterie, installation de Windows, détection d'un disque plus vieux que la machine |
| Windows | Édition, activation, type de licence, activation douteuse (KMS), licence d'usine différente de l'édition installée |
| Propriété | PC encore géré par une entreprise (Intune, Autopilot), relié à un domaine ou à Microsoft Entra ID, chiffrement BitLocker |

## Les deux scores

- **Usure (0 à 100)** : 0 = comme neuf, 100 = à bout. Batterie 35 %, disque 35 %, chaleur 15 %, âge 15 %.
- **Performance (0 à 100)** : 100 = PC portable neuf haut de gamme. Processeur 40 %, mémoire 20 %, disque 25 %, graphique 15 % (estimé d'après le modèle).

Un élément que la machine ne fournit pas est signalé « non mesuré » et retiré du calcul. Il n'est jamais compté comme bon.

## Ce que l'outil ne teste pas

- Les erreurs de la mémoire : il faut redémarrer sur [Memtest86+](https://memtest.org) (30 min minimum).
- L'écran (pixels morts), le clavier, le son et chaque port physique : à vérifier à la main.
- Un logiciel ne peut pas certifier l'historique d'une machine. Il détecte des incohérences, pas des réparations.
- Certains PC ne fournissent ni les cycles de batterie, ni la température : c'est indiqué « non mesuré ».

## Édition .exe et Contrôle intelligent des applications

Sur Windows 11, le **Contrôle intelligent des applications** (Smart App Control) bloque tout `.exe` qui n'est pas signé par une autorité reconnue. `PCScope TRUST.exe` ne sera donc utilisable qu'une fois signé. L'édition PowerShell n'est pas concernée : au lancement, le compilateur intégré à Windows (`csc.exe`, signé par Microsoft) compile le code en mémoire. Seuls des programmes signés par Microsoft sont lancés ; Windows crée seulement une bibliothèque temporaire dans `%TEMP%`.

Ne désactivez pas le Contrôle intelligent des applications pour lancer l'outil : il protège le PC.

## Limites et sécurité

- **PC verrouillés par une entreprise** : si une stratégie AppLocker ou WDAC met PowerShell en mode restreint (*Constrained Language Mode*), l'édition PowerShell ne peut pas fonctionner. Le lanceur l'explique et s'arrête ; seule l'édition `.exe` signée pourra servir sur ces PC. Même chose si une stratégie impose des scripts signés.
- **Intégrité des fichiers** : la clé reste inscriptible (les rapports y sont enregistrés) et elle est branchée sur des PC inconnus. Le zip contient les empreintes SHA-256 du code : le lanceur refuse de démarrer si un fichier a été modifié, ajouté ou retiré. Ce contrôle arrête une modification simple ou accidentelle, pas une personne qui modifierait aussi le lanceur. Par prudence, décompressez à nouveau le zip d'origine avant chaque série d'analyses, et n'utilisez pas une copie restée sur un PC inconnu. La vraie protection viendra du `.exe` signé.
- **Empreinte du zip** : `creer-zip.ps1` écrit l'empreinte SHA-256 du zip dans `dist\PCScope-TRUST-v<version>.zip.sha256.txt`, à publier avec le lien de téléchargement.
- **Traces sur le PC analysé** : en cas d'erreur, un fichier de diagnostic `%TEMP%\PCScope_erreur.txt` reste sur ce PC (sans le nom du compte Windows).

## Construire (dépôt source uniquement)

Cette partie concerne le dépôt source : `build.ps1`, `outils/`, `design/` et `docs/` ne sont pas dans le zip des testeurs. Rien à installer : le compilateur C# de .NET Framework 4 est inclus dans Windows.

```
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1               → dist\PCScope TRUST.exe
powershell -NoProfile -ExecutionPolicy Bypass -File outils\creer-zip.ps1    → dist\PCScope-TRUST-v<version>.zip
powershell -NoProfile -ExecutionPolicy Bypass -File outils\creer-zip.ps1 -Tester
```

- `build.ps1` dessine l'icône avec le code du logo compilé en mémoire (aucun `.exe` lancé), puis compile le `.exe` en une fois, avec l'icône et le modèle du rapport intégrés.
- `creer-zip.ps1` écrit les empreintes SHA-256 de `src/*.cs` et `app/rapport.html` dans la copie de `app/lancer.ps1` placée dans le zip.
- `creer-zip.ps1 -Tester` décompresse le zip dans le dossier temporaire, marque chaque fichier « téléchargé depuis Internet », lance l'analyse automatique, vérifie qu'un rapport est produit, puis vérifie qu'un fichier ajouté dans `src` est refusé.

Options de test du lanceur (aussi acceptées par le `.exe`) :

```
powershell -NoProfile -ExecutionPolicy Bypass -File app\lancer.ps1 --auto --no-open --cpu-seconds 10
```

`--auto` : sans fenêtre, sans question ni demande de droits · `--no-open` : n'ouvre pas le rapport · `--cpu-seconds N` : durée du test processeur (5 à 120 s) · `--no-elevate` : sans droits administrateur.

Règles du code : C# 5 (compilateur intégré à Windows), Windows PowerShell 5.1, fichiers `.cs` et `.ps1` en UTF-8 avec BOM.

## Structure (dépôt source)

```
Lancer PCScope.cmd   lanceur (double-clic)
app/lancer.ps1       droits administrateur, compilation en mémoire de src/, lancement
app/rapport.html     modèle du rapport (intégré au .exe lors de la construction)
src/                 le programme (C#) : collecte, tests, scores, fenêtre, rapport
build.ps1            construction de l'édition .exe
outils/creer-zip.ps1 zip pour les testeurs
design/              planches de design
docs/                guide des testeurs
```

## Compatibilité

Windows 10 et 11, 64 bits. PowerShell 5.1 et .NET Framework 4.x (inclus dans Windows).

## Feuille de route

- v0.x : tests sur de nombreux PC, calibrage des scores (édition PowerShell).
- v1.0 : `PCScope TRUST.exe` signé par une autorité reconnue.
- Site web de téléchargement.

## Licence

Copyright © 2026 Blackout67.

Logiciel libre sous [licence GPL-3.0](LICENSE) : vous pouvez l'utiliser, l'étudier, le modifier et le redistribuer. Toute version modifiée et redistribuée doit rester sous GPL-3.0, avec son code source, et citer le projet d'origine.

Le nom « PCScope TRUST » et le logo ne sont pas couverts par la licence : une version modifiée doit porter un autre nom et un autre logo. Voir [TRADEMARK.md](TRADEMARK.md).
