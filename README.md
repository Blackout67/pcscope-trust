# PCScope TRUST

**Vérifiez un PC portable Windows d'occasion avant de l'acheter.**

PCScope TRUST se lance depuis une clé USB, chez le vendeur. En 2 minutes environ, il contrôle l'usure et la puissance réelle de la machine, puis donne un verdict clair et la liste des points à négocier.

- **Portable** : rien à installer, double-clic sur `Lancer PCScope.cmd`.
- **Hors ligne** : fonctionne sans Internet.
- **Privé** : aucune donnée n'est envoyée. Le rapport reste sur la clé.
- **Uniquement des outils intégrés à Windows** : aucun logiciel tiers, aucun pilote.

> Projet en cours de développement (v0.1). Les seuils des scores seront affinés grâce aux tests sur de vrais PC.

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
| Pièces d'origine | Numéros de série de la machine et des pièces, lien vers le site officiel du fabricant (ouvert seulement si vous cliquez) |
| Âge | Date du BIOS, de la batterie, installation de Windows, détection d'un disque plus vieux que la machine |
| Windows | Édition, activation, type de licence, activation douteuse (KMS) |

## Les deux scores

- **Usure (0 à 100)** : 0 = comme neuf, 100 = à bout. Batterie 35 %, disque 35 %, chaleur 15 %, âge 15 %.
- **Performance (0 à 100)** : 100 = PC portable neuf haut de gamme. Processeur 40 %, mémoire 20 %, disque 25 %, graphique 15 % (estimé d'après le modèle).

Un élément que la machine ne fournit pas est signalé « non mesuré » et retiré du calcul. Il n'est jamais compté comme bon.

## Utilisation

1. Copiez le dossier sur une clé USB.
2. Sur le PC à vérifier, **branchez le chargeur** (sur batterie, Windows bride le processeur).
3. Double-cliquez sur `Lancer PCScope.cmd` et acceptez la demande d'autorisation Windows. Sans cette autorisation, l'état détaillé du disque n'est pas lisible.
4. Le rapport s'ouvre dans le navigateur. Il est enregistré dans le dossier `rapports` de la clé. Bouton « Exporter en PDF » pour le garder.

## Ce que l'outil ne teste pas

- Les erreurs de la mémoire : il faut redémarrer sur [Memtest86+](https://memtest.org) (30 min minimum).
- L'écran (pixels morts), le clavier, le son et chaque port physique : à vérifier à la main.
- Un logiciel ne peut pas certifier l'historique d'une machine. Il détecte des incohérences, pas des réparations.

## Structure

```
Lancer PCScope.cmd   lanceur (double-clic)
app/pcscope.ps1      collecte des informations et calcul des scores
app/native.cs        lecture SMART NVMe et tests processeur/mémoire (compilé à la volée par Windows)
app/rapport.html     modèle du rapport
design/              planches de design
docs/                guide des testeurs
```

## Compatibilité

Windows 10 et 11, 64 bits. PowerShell 5.1 (inclus dans Windows).

## Feuille de route

- v0.x : version PowerShell, tests sur de nombreux PC, calibrage des scores.
- v1.0 : application `.exe` unique en C# (sans installation), code dans `src/`. Elle doit être signée par une autorité reconnue : sans signature, le Contrôle intelligent des applications de Windows 11 la bloque.
- Site web de téléchargement.
