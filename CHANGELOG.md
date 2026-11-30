# Journal des versions

## 0.3.3 — 30/11/2026
- Zip : les fichiers sont à la racine. « Extraire tout » donne un seul dossier `PCScope-TRUST`, au lieu de `PCScope-TRUST\PCScope TRUST`.
- « Lancer PCScope » ouvert depuis l'intérieur du zip, sans extraire : au lieu d'une erreur PowerShell, PCScope TRUST retrouve le zip (fenêtre de l'explorateur, Téléchargements, Bureau ou clé USB) et propose de l'extraire lui-même dans un dossier neuf à côté, puis lance l'analyse. Le zip n'est extrait que s'il est identique au zip publié (liste et empreintes SHA-256 de tous ses fichiers) : un zip modifié du même nom est refusé. Un dossier existant n'est jamais modifié ni effacé. Zip introuvable ou refus : message clair en 3 étapes (« Extraire tout »). Reconnaît le dossier temporaire de Windows 10 (`Temp1_…zip`) et celui de Windows 11 récent (`<GUID>_…zip.e29`).
- Site : « Pas besoin de WinRAR ni de 7-Zip ». Démo : un seul dossier sur la clé.

## 0.3.2 — 30/11/2026
- Testé sous Windows 10 sur un PC de bureau (Dell OptiPlex 790, Core i5-2400, 4 Go) : l'analyse et le rapport fonctionnent.
- Usage « Bureautique » : un PC ancien mais suffisant pour Word, Excel, le navigateur et la messagerie n'est plus marqué « non adapté ». Il faut maintenant un score de performance de 8 (au lieu de 20) et au moins 4 Go de mémoire.
- PC fixe sans batterie : les 2 contrôles de batterie ne comptent plus comme « non faits » (« 8 sur 10 » au lieu de « 8 sur 12 »). Sur un portable, une batterie absente reste signalée.
- Site : démo en lecture automatique, du téléchargement au rapport (extraction du zip et copie sur la clé comprises).
- Licence : passage de MIT à **GPL-3.0** (les versions modifiées et redistribuées doivent rester libres et citer le projet). Règle d'usage du nom et du logo : [TRADEMARK.md](TRADEMARK.md).

## 0.3.1 — 28/11/2026
- Chaleur : une température en charge jusqu'à 95 °C n'est plus un défaut quand le processeur garde sa vitesse (portables récents conçus pour ça). Défaut seulement si le processeur ralentit, dépasse 95 °C, ou chauffe déjà au repos (70 °C et plus).
- Disque mesuré même sans droits administrateur : usure, heures, données écrites et température des disques NVMe, et vitesse de lecture (lecture non mise en cache de fichiers de Windows déjà présents, rien n'est écrit).
- Nouveau contrôle « Propriété et verrouillage » (lu sur le PC, hors ligne) : PC encore géré par une entreprise (Intune, Autopilot), relié à un domaine ou à Microsoft Entra ID, chiffrement BitLocker. Un PC géré passe en « Risque élevé ».
- Lanceur : message clair (et fenêtre gardée ouverte) si une stratégie d'entreprise bloque PowerShell ; contrôle des empreintes SHA-256 des fichiers du zip avant de demander les droits ; rapport ouvert dès la fin de l'analyse quand l'autorisation est donnée par un autre compte ; terminal de l'utilisateur jamais caché ; fichier de diagnostic sans le nom du compte Windows.
- Chauffe : un ralentissement mesuré sur batterie n'est plus compté comme une surchauffe. La question « Branchez le chargeur » dit quoi faire sans chargeur, et la fin d'analyse signale un score mesuré sur batterie.
- Disque : alerte de température NVMe temporaire non comptée comme une panne ; « SMART bon » au lieu de « Non mesuré » quand seul l'état SMART a pu être lu ; texte du point à négocier corrigé pour les disques sans compteur d'usure ; lecture SMART limitée à 20 s.
- Batterie : toutes les batteries sont lues (ThinkPad avec batterie interne et amovible).
- Licence : les licences complémentaires (mises à jour étendues ESU) ne faussent plus l'activation. Rapport : types de licence en mots simples et avertissement quand l'édition d'usine diffère de l'édition installée.
- Carte graphique : Radeon dédiées d'entrée de gamme (530, R7 M445…) et Intel Arc A reconnues comme cartes dédiées.
- PC fixe : Wi-Fi ou webcam absents ne sont plus un défaut.
- Rapport et fenêtre : couleur de l'usure selon son niveau, « Vitesse de la mémoire » au lieu de « Test mémoire », chaleur décrite en mots (« Stable », « Ralentit »), noms des emplacements mémoire traduits, écran externe retiré des pièces, mention du n° de série transmis à Dell, conseils sur une ligne quand la place manque.

## 0.3.0 — 28/11/2026
- Un seul programme, en C# (`src/`), pour les deux éditions :
  - **édition PowerShell** : `Lancer PCScope.cmd` → `app/lancer.ps1` demande les droits administrateur, compile `src/*.cs` en mémoire avec le compilateur intégré à Windows et ouvre la fenêtre de PCScope TRUST. Aucun `.exe` n'est écrit ni lancé : compatible avec le Contrôle intelligent des applications de Windows 11, même pour un zip téléchargé ;
  - **édition .exe** : `build.ps1` → `dist\PCScope TRUST.exe` (à signer avant distribution).
- Fenêtre de suivi des 9 étapes, avec verdict, points à négocier et scores à la fin, à la place de la console.
- Textes de suivi accordés (« 1 emplacement libre », « âge estimé 3,2 ans ») au lieu de « emplacement(s) libre(s) », « an(s) ».
- Données absentes notées « non mesuré » (et non 0 ou vide), requête de licence Windows limitée dans le temps, état de disque inconnu traité comme non mesuré.
- Clé USB protégée en écriture : rapport enregistré dans `Documents\PCScope TRUST\rapports`.
- Élévation avec un autre compte (session utilisateur standard) : le rapport s'ouvre quand même dans la session.
- Le mode automatique (`--auto`, pour les tests) ne demande plus les droits administrateur.
- `build.ps1` ne lance plus aucun `.exe` (icône dessinée en mémoire) ; `outils/creer-zip.ps1 -Tester` vérifie le zip comme après un vrai téléchargement.
- Retirés : `app/pcscope.ps1` et `app/native.cs` (version 0.1, conservés dans l'historique git).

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
