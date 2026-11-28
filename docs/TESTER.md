# Tester PCScope TRUST

Merci de tester PCScope TRUST. Vos résultats servent à régler les scores sur de vrais PC.

## Faire le test (environ 2 minutes)

1. Décompressez le zip (clic droit → « Extraire tout »), sur une clé USB ou sur le bureau.
2. **Branchez le chargeur** du PC.
3. Double-cliquez sur `Lancer PCScope.cmd`.
   - Si Windows affiche « Windows a protégé votre ordinateur » : « Informations complémentaires » puis « Exécuter quand même ».
   - Acceptez la demande d'autorisation (droits administrateur) : sans elle, l'état du disque n'est pas lu.
4. Ne touchez à rien pendant le test du processeur (30 secondes). Le rapport s'ouvre ensuite dans le navigateur.

Rien n'est installé et rien n'est envoyé sur Internet. Le rapport est enregistré dans le dossier `rapports`.

## Envoyer votre résultat

1. Dans le rapport, cliquez sur **« Copier le résumé du test »**. Ce résumé ne contient aucun numéro de série.
2. Collez-le dans un message à la personne qui vous a donné l'outil.
3. Ajoutez en une phrase ce qui vous paraît faux ou manquant (par exemple : « la batterie tient 2 h, pas 5 h »), et l'année d'achat du PC si vous la connaissez.

**N'envoyez pas le rapport complet** (fichier .html) sur un site public : il contient les numéros de série de votre machine.

## Problèmes connus

- Certains PC ne fournissent ni les cycles de batterie, ni la température : c'est indiqué « non mesuré ».
- La température affichée vient d'une sonde générale de Windows : elle est plus basse que celle du processeur lui-même.
