# Journal des versions

## 0.1.3 — 28/11/2026
- Correction : une date absente (batterie, BIOS, installation) s'affichait comme un objet vide dans le rapport.
- En préparation (non distribuée) : version `.exe` en C# dans `src/`, compilée par `build.ps1` avec le compilateur intégré à Windows. Elle doit être signée pour ne pas être bloquée par le Contrôle intelligent des applications de Windows 11.

## 0.1.2 — 28/11/2026
- Bouton « Copier le résumé du test » : résultats à envoyer par message, sans numéro de série.
- Guide des testeurs réécrit ; zip de test (`outils/creer-zip.ps1`).

## 0.1.1 — 28/11/2026
- Carte graphique : reconnaissance des noms contenant (R) ou (TM) (ex. Intel Iris Xe).
- Référence « 100 » du processeur relevée (PC portable haut de gamme 2026).
- Correction d'une valeur vide dans les données de chauffe.

## 0.1.0 — 28/11/2026
- Première version PowerShell : batterie, disque (SMART, NVMe), chaleur, processeur, mémoire, graphique, écran, ports, pièces d'origine, âge, Windows.
- Score d'usure et score de performance, verdict et points à négocier.
- Rapport HTML hors ligne, mode clair et sombre, export PDF.
