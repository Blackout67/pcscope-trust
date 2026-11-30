# Tester PCScope TRUST

Merci de tester PCScope TRUST. Vos résultats servent à régler les scores sur de vrais PC.

## Faire le test (environ 2 minutes)

1. Décompressez le zip (clic droit → « Extraire tout »), sur une clé USB ou sur le bureau. Pas besoin de WinRAR ni de 7-Zip : Windows le fait tout seul.
2. **Branchez le chargeur** du PC.
3. Double-cliquez sur `Lancer PCScope.cmd`.
   - Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires » puis « Exécuter quand même ».
   - Acceptez la demande d'autorisation (droits administrateur) : sans elle, le test se fait quand même, mais l'état du disque n'est pas lu.
4. Une fenêtre noire indique « Préparation de l'analyse… » pendant quelques secondes, puis la fenêtre de PCScope TRUST s'ouvre et suit les 9 étapes.
5. Ne touchez à rien pendant le test du processeur (30 secondes). À la fin, la fenêtre affiche le verdict et le rapport s'ouvre dans le navigateur.

Rien n'est installé et rien n'est envoyé sur Internet. Le rapport est enregistré dans le dossier `rapports`.

## Envoyer votre résultat

1. Dans le rapport, cliquez sur **« Copier le résumé du test »**. Ce résumé ne contient aucun numéro de série.
2. Collez-le dans un message à la personne qui vous a donné l'outil.
3. Ajoutez en une phrase ce qui vous paraît faux ou manquant (par exemple : « la batterie tient 2 h, pas 5 h »), et l'année d'achat du PC si vous la connaissez.

**N'envoyez pas le rapport complet** (fichier .html) sur un site public : il contient les numéros de série de votre machine.

## Si quelque chose ne va pas

- Un message dit que PCScope TRUST est encore dans le zip : vous l'avez lancé sans extraire le zip. Acceptez l'extraction proposée (« Oui »), ou faites clic droit sur le zip → « Extraire tout », puis double-cliquez sur `Lancer PCScope.cmd` dans le dossier qui s'ouvre.
- Un message indique que PCScope TRUST n'a pas pu se préparer : décompressez à nouveau le zip **complet** (dossiers `app` et `src` compris), puis relancez. Si le message revient, envoyez le fichier `PCScope_erreur.txt` indiqué dans la fenêtre noire **en message privé** à la personne qui vous a donné l'outil, jamais sur un site public (ticket GitHub compris) : il peut contenir des chemins de votre PC. Le nom de votre compte Windows y est remplacé par `<utilisateur>`, mais relisez-le avant de l'envoyer.
- Un message indique que les fichiers ont changé depuis la création du zip : par sécurité, l'analyse ne démarre pas. Décompressez à nouveau le zip d'origine.
- Un message parle d'une stratégie de sécurité d'entreprise : ce PC bloque PowerShell (PC géré par une entreprise). L'édition PowerShell ne peut pas fonctionner dessus.
- Le rapport n'a pas pu être enregistré : la clé est peut-être protégée en écriture. Copiez le dossier sur le bureau et relancez. (Si la clé est protégée, le rapport peut aussi être enregistré dans `Documents\PCScope TRUST\rapports` du PC analysé.)

## Problèmes connus

- Certains PC ne fournissent ni les cycles de batterie, ni la température : c'est indiqué « non mesuré ».
- La température affichée vient d'une sonde générale de Windows : elle est plus basse que celle du processeur lui-même.
