/* PCScope TRUST — démo du site, en lecture automatique.
   Tout se passe dans la page : aucune donnée envoyée, aucun cookie, aucune bibliothèque.
   Le bureau est dessiné à 1120 × 700 px puis mis à l'échelle (variable CSS --k).
   La démo se joue seule quand elle arrive à l'écran : un curseur fait les gestes, la bulle explique.
   La barre sous l'écran permet pause, étape précédente ou suivante, et accès direct à une étape.
   Chaque étape reconstruit son décor (fonction scene) : on peut avancer et reculer librement.
   Le visiteur peut aussi cliquer lui-même sur l'élément entouré : la démo avance.
   L'application et son rapport restent en français dans les deux langues : c'est le cas du vrai logiciel. */
(function () {
  'use strict';
  var root = document.getElementById('demo');
  if (!root) return;

  var EN = (document.documentElement.lang || '').slice(0, 2) === 'en';
  var W = 1120;
  var ZIP = root.getAttribute('data-zip') || '#';
  /* À mettre à jour à chaque Release, comme la version affichée sur le site */
  var VERSION = '0.3.1';
  var SIZE = EN ? '111 KB' : '111 Ko';
  var REDUCE = !!(window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches);
  var now = new Date();
  function z(n) { return (n < 10 ? '0' : '') + n; }
  var stamp = now.getFullYear() + '-' + z(now.getMonth() + 1) + '-' + z(now.getDate()) + '_' + z(now.getHours()) + z(now.getMinutes());
  var REPORT = 'E:\\PCScope-TRUST\\PCScope TRUST\\rapports\\PCScope_EXEMPLE-Latitude-5420_' + stamp + '.html';

  /* ---------- Textes ---------- */
  var T = EN ? {
    bar: 'demo',
    aria: 'Demo of PCScope TRUST on Windows, from download to report (fictitious machine and values)',
    home: 'At home', seller: 'At the seller\u2019s',
    fHome: 'At home \u00B7 your PC', fSeller: 'At the seller\u2019s \u00B7 the PC to check',
    pc: 'This PC', usb: 'USB Drive (E:)', bin: 'Recycle Bin',
    path: 'USB Drive (E:) \u203A PCScope-TRUST \u203A PCScope TRUST', name: 'Name', type: 'Type', size: 'Size', items: '7 items',
    files: [['app', 'File folder', 'dir'], ['src', 'File folder', 'dir'], ['COMMENT TESTER.txt', 'Text Document', 'txt'],
      ['Lancer PCScope.cmd', 'Windows Command Script', 'cmd'], ['LICENSE', 'File', 'doc'], ['README.md', 'MD File', 'doc'], ['TRADEMARK.md', 'MD File', 'doc']],
    sTab: 'PCScope TRUST', sUrl: 'blackout67.github.io/pcscope-trust/en/', sLinks: ['Download', 'How it works', 'FAQ'],
    sH1: 'Check a used laptop before you buy it.', sLead: 'A clear verdict and a list of points to negotiate, in 2 minutes.',
    sLead2: 'Free, offline, nothing to install.', sDemo: 'Try the demo', sDl: 'Download',
    dlH: 'Downloads', dlRun: 'Downloading\u2026', dlOk: 'Done',
    dTitle: 'Downloads', dPath: 'This PC \u203A Downloads', nav: ['Home', 'Desktop', 'Downloads', 'Documents', 'This PC'],
    tZip: 'Compressed (zipped) Folder', tFold: 'File folder', items1: '1 item', items2: '2 items',
    menu: ['Open', 'Extract All\u2026', 'Pin to Quick access', 'Copy as path', 'Properties'],
    xT: 'Extract Compressed (Zipped) Folders', xH: 'Select a Destination and Extract Files', xL: 'Files will be extracted to this folder:',
    xP: 'C:\\Users\\You\\Downloads\\PCScope-TRUST', xB: 'Browse\u2026', xC: 'Show extracted files when complete', xGo: 'Extract', xNo: 'Cancel',
    drag: '+ Copy to USB Drive (E:)', cpD: 'Copying 16 items from PCScope-TRUST to USB Drive (E:)', cpPct: '{p}% complete',
    uacT: 'User Account Control', uacQ: 'Do you want to allow this app to make changes to your device?',
    uacPub: 'Verified publisher: Microsoft Windows', uacMore: 'Show more details', yes: 'Yes', no: 'No',
    toastT: 'Charger connected', toastD: 'Battery charging',
    time: now.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' }),
    date: now.toLocaleDateString('en-US'),
    tab: 'PCScope TRUST report',
    count: 'Step {n} of 9', done: 'Done',
    prev: 'Previous step', next: 'Next step', play: 'Play', pause: 'Pause', replay: 'Replay', again: 'Restart',
    seg: 'Step {n}: {t}', dl: 'Download PCScope TRUST',
    steps: [
      { t: 'Download PCScope TRUST', d: 'At home, from the website: a single zip file, free.' },
      { t: 'Extract the zip', d: 'Right-click the file, then \u201CExtract All\u201D. Windows does it on its own, no extra software needed.' },
      { t: 'Copy the folder to a USB stick', d: 'Drag it onto the stick. At the seller\u2019s, that\u2019s all you need: nothing gets installed.' },
      { t: 'At the seller\u2019s, plug in the charger', d: 'On battery, Windows throttles the processor and skews the test.' },
      { t: 'Open the stick and run \u201CLancer PCScope\u201D', d: 'A double-click on the file is enough.' },
      { t: 'Accept the Windows prompt', d: 'It allows a complete disk check. If you decline, the check still runs.' },
      { t: 'Let the check run', d: '9 steps, about 2 minutes in real life. Don\u2019t touch anything during the processor test. Sped up here.' },
      { t: 'Read the verdict', d: '\u00AB\u00A0\u00C0 n\u00E9gocier\u00A0\u00BB means negotiate: the machine works, but 3 points bring the price down. The app is in French for now.' },
      { t: 'The report stays on the stick', d: 'Export it to PDF or copy the summary, without serial numbers, to send by message.' }
    ]
  } : {
    bar: 'démo',
    aria: 'Démo de PCScope TRUST sous Windows, du téléchargement au rapport (machine et valeurs fictives)',
    home: 'Chez vous', seller: 'Chez le vendeur',
    fHome: 'Chez vous \u00B7 votre PC', fSeller: 'Chez le vendeur \u00B7 le PC à vérifier',
    pc: 'Ce PC', usb: 'Clé USB (E:)', bin: 'Corbeille',
    path: 'Clé USB (E:) \u203A PCScope-TRUST \u203A PCScope TRUST', name: 'Nom', type: 'Type', size: 'Taille', items: '7 éléments',
    files: [['app', 'Dossier de fichiers', 'dir'], ['src', 'Dossier de fichiers', 'dir'], ['COMMENT TESTER.txt', 'Document texte', 'txt'],
      ['Lancer PCScope.cmd', 'Script de commandes Windows', 'cmd'], ['LICENSE', 'Fichier', 'doc'], ['README.md', 'Fichier MD', 'doc'], ['TRADEMARK.md', 'Fichier MD', 'doc']],
    sTab: 'PCScope TRUST', sUrl: 'blackout67.github.io/pcscope-trust/', sLinks: ['Télécharger', 'Comment ça marche', 'Questions'],
    sH1: 'Vérifiez un PC portable d\u2019occasion avant de l\u2019acheter.', sLead: 'Un verdict clair et la liste des points à négocier, en 2 minutes.',
    sLead2: 'Gratuit, hors ligne, rien à installer.', sDemo: 'Essayer la démo', sDl: 'Télécharger',
    dlH: 'Téléchargements', dlRun: 'Téléchargement\u2026', dlOk: 'Terminé',
    dTitle: 'Téléchargements', dPath: 'Ce PC \u203A Téléchargements', nav: ['Accueil', 'Bureau', 'Téléchargements', 'Documents', 'Ce PC'],
    tZip: 'Dossier compressé', tFold: 'Dossier de fichiers', items1: '1 élément', items2: '2 éléments',
    menu: ['Ouvrir', 'Extraire tout\u2026', 'Épingler à Accès rapide', 'Copier en tant que chemin d\u2019accès', 'Propriétés'],
    xT: 'Extraire des dossiers compressés (zip)', xH: 'Sélectionner une destination et extraire les fichiers', xL: 'Les fichiers seront extraits dans ce dossier :',
    xP: 'C:\\Users\\Vous\\Downloads\\PCScope-TRUST', xB: 'Parcourir\u2026', xC: 'Afficher les fichiers extraits une fois l\u2019opération terminée', xGo: 'Extraire', xNo: 'Annuler',
    drag: '+ Copier dans Clé USB (E:)', cpD: 'Copie de 16 éléments de PCScope-TRUST vers Clé USB (E:)', cpPct: '{p} % terminé',
    uacT: 'Contrôle de compte d\u2019utilisateur', uacQ: 'Voulez-vous autoriser cette application à apporter des modifications à votre appareil ?',
    uacPub: 'Éditeur vérifié : Microsoft Windows', uacMore: 'Afficher plus de détails', yes: 'Oui', no: 'Non',
    toastT: 'Chargeur branché', toastD: 'Batterie en charge',
    time: z(now.getHours()) + ':' + z(now.getMinutes()),
    date: z(now.getDate()) + '/' + z(now.getMonth() + 1) + '/' + now.getFullYear(),
    tab: 'Rapport PCScope TRUST',
    count: 'Étape {n} sur 9', done: 'Terminé',
    prev: 'Étape précédente', next: 'Étape suivante', play: 'Lecture', pause: 'Pause', replay: 'Rejouer', again: 'Recommencer',
    seg: 'Étape {n} : {t}', dl: 'Télécharger PCScope TRUST',
    steps: [
      { t: 'Téléchargez PCScope TRUST', d: 'Chez vous, sur le site : un seul fichier zip, gratuit.' },
      { t: 'Extrayez le zip', d: 'Clic droit sur le fichier, puis « Extraire tout ». Windows le fait seul, sans logiciel en plus.' },
      { t: 'Copiez le dossier sur une clé USB', d: 'Glissez-le sur la clé. Chez le vendeur, vous n\u2019aurez besoin que d\u2019elle : rien ne s\u2019installe.' },
      { t: 'Chez le vendeur, branchez le chargeur', d: 'Sur batterie, Windows bride le processeur et fausse le test.' },
      { t: 'Ouvrez la clé et lancez \u00AB\u00A0Lancer PCScope\u00A0\u00BB', d: 'Un double-clic sur le fichier suffit.' },
      { t: 'Acceptez l\u2019autorisation Windows', d: 'Elle permet de lire l\u2019état complet du disque. Si vous refusez, l\u2019analyse se fait quand même.' },
      { t: 'Laissez faire l\u2019analyse', d: '9 étapes, environ 2 minutes en vrai. Ne touchez à rien pendant le test du processeur. Ici, c\u2019est accéléré.' },
      { t: 'Lisez le verdict', d: '\u00AB\u00A0À négocier\u00A0\u00BB : la machine est utilisable, mais 3 points font baisser le prix.' },
      { t: 'Le rapport reste sur la clé', d: 'Exportez-le en PDF ou copiez le résumé, sans numéro de série, pour l\u2019envoyer par message.' }
    ]
  };

  /* Textes de l'application (en français, comme le vrai logiciel) */
  var STEPS = ['Identification de la machine', 'Batterie', 'Disques (SMART, usure, vitesse)',
    'Processeur, mémoire, carte graphique, écran', 'Âge de la machine', 'Windows et licence',
    'Vitesse de la mémoire', 'Test du processeur et de la chauffe', 'Calcul des scores'];
  var DETAILS = ['Exemple fictif : EXEMPLE Latitude 5420', 'Exemple fictif : 59 % de la capacité d\u2019origine',
    'Exemple fictif : SSD · santé 92 %', 'Exemple fictif : Intel Core i5-1145G7 · 4 cœurs · 16 Go DDR4 (1 emplacement libre)',
    'Exemple fictif : machine de 2021', 'Exemple fictif : Windows 11 Professionnel · non activé',
    'Mesure de la vitesse de la mémoire\u2026', 'Ne touchez à rien : 30 s de charge · 92 °C, le processeur ralentit',
    'Usure 25 / 100 · Performance 36 / 100'];
  var NO_ADMIN = 'Étape incomplète : une mesure n\u2019a pas pu être lue (détail dans le rapport).';
  var DUR = [700, 600, 800, 850, 500, 650, 700, 1600, 600];
  var A0 = 200, GAP = 110;

  /* ---------- Icônes ---------- */
  function use(id) { return '<svg aria-hidden="true"><use href="#' + id + '"/></svg>'; }
  function sz(svg, n) { return svg.replace('<svg', '<svg width="' + n + '" height="' + n + '"'); }
  var I = {
    pc: '<svg viewBox="0 0 48 48" aria-hidden="true"><rect x="5" y="8" width="38" height="26" rx="3" fill="#1F6FD8"/><rect x="8" y="11" width="32" height="20" rx="1.5" fill="#86C5FF"/><rect x="19" y="34" width="10" height="5" fill="#9AA8BA"/><rect x="13" y="39" width="22" height="3" rx="1.5" fill="#D2D9E3"/></svg>',
    usb: '<svg viewBox="0 0 48 48" aria-hidden="true"><rect x="5" y="15" width="38" height="20" rx="4" fill="#EEF2F7"/><rect x="5.75" y="15.75" width="36.5" height="18.5" rx="3.3" fill="none" stroke="#8E9CB0" stroke-width="1.5"/><rect x="10" y="28" width="28" height="3" rx="1.5" fill="#2BB673"/><path d="M24 18.5v7M24 18.5l-1.6 2M24 18.5l1.6 2M21 22.5l3 1.6 3-2.2" fill="none" stroke="#4A586B" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    bin: '<svg viewBox="0 0 48 48" aria-hidden="true"><path d="M13 15h22l-2 25a3 3 0 0 1-3 2.8H18A3 3 0 0 1 15 40z" fill="#E7ECF3" stroke="#8E9CB0" stroke-width="1.5"/><rect x="10" y="10" width="28" height="5" rx="2" fill="#C8D1DC"/><path d="M20 21v15M24 21v15M28 21v15" stroke="#8E9CB0" stroke-width="1.5"/></svg>',
    dir: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2.5 6.5a2 2 0 0 1 2-2h4.6l2 2h8.4a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z" fill="#E9A923"/><path d="M2.5 9h19v8.5a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z" fill="#FFC94A"/></svg>',
    zip: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2.5 6.5a2 2 0 0 1 2-2h4.6l2 2h8.4a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z" fill="#E9A923"/><path d="M2.5 9h19v8.5a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z" fill="#FFC94A"/><path d="M12 6.5v13" stroke="#7A5A12" stroke-width="2.2" stroke-dasharray="1.6 1.4"/></svg>',
    txt: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 2.5h8l5 5v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-17a1 1 0 0 1 1-1z" fill="#fff" stroke="#8E9CB0"/><path d="M14 2.5v5h5" fill="none" stroke="#8E9CB0"/><path d="M8 12h8M8 15h8M8 18h5" stroke="#8E9CB0"/></svg>',
    doc: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 2.5h8l5 5v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-17a1 1 0 0 1 1-1z" fill="#fff" stroke="#8E9CB0"/><path d="M14 2.5v5h5" fill="none" stroke="#8E9CB0"/></svg>',
    cmd: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="2.5" y="4" width="19" height="16" rx="2" fill="#1B2433"/><path d="M6 9l3 3-3 3M11 15h5" fill="none" stroke="#fff" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    ps: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="2" y="3" width="20" height="18" rx="3" fill="#2B5797"/><path d="M6.5 8l4 4-4 4M12 16h5" fill="none" stroke="#fff" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    home: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 11l8-6.5 8 6.5v8.5a1 1 0 0 1-1 1h-4.5v-6h-5v6H5a1 1 0 0 1-1-1z" fill="none" stroke="#4A586B" stroke-width="1.7" stroke-linejoin="round"/></svg>',
    dsk: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="12" rx="1.5" fill="#2F8BF0"/><path d="M9 20h6" stroke="#4A586B" stroke-width="1.7" stroke-linecap="round"/></svg>',
    dla: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 4v11M7 10.5l5 5 5-5M5 19.5h14" fill="none" stroke="#0868D8" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    search: '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6" fill="none" stroke="#1B2433" stroke-width="1.8"/><path d="M15 15l5 5" stroke="#1B2433" stroke-width="1.8" stroke-linecap="round"/></svg>',
    web: '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9" fill="#2F8BF0"/><path d="M3 12h18M12 3c3 3.2 3 14.8 0 18M12 3c-3 3.2-3 14.8 0 18" fill="none" stroke="#fff" stroke-width="1.4"/></svg>',
    wifi: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2.5 9a14 14 0 0 1 19 0M5.8 12.4a9.3 9.3 0 0 1 12.4 0M9.1 15.8a4.6 4.6 0 0 1 5.8 0" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/><circle cx="12" cy="19" r="1.4" fill="currentColor"/></svg>',
    vol: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4z" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"/><path d="M15.5 9a4.5 4.5 0 0 1 0 6M18 6.5a8 8 0 0 1 0 11" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>',
    bat0: '<svg class="b0" viewBox="0 0 24 24" aria-hidden="true"><rect x="2.5" y="7" width="17" height="10" rx="2.2" fill="none" stroke="currentColor" stroke-width="1.6"/><rect x="4.5" y="9" width="7" height="6" rx="1" fill="currentColor"/><path d="M21.5 10.5v3" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>',
    bat1: '<svg class="b1" viewBox="0 0 24 24" aria-hidden="true"><rect x="2.5" y="7" width="17" height="10" rx="2.2" fill="none" stroke="currentColor" stroke-width="1.6"/><path d="M21.5 10.5v3" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/><path d="M12.2 8.2 8.4 12.6h3l-1.2 3.4 4.2-4.8h-3.1z" fill="currentColor"/></svg>',
    plug: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 3v5M15 3v5M6.5 8h11v3a5.5 5.5 0 0 1-11 0zM12 16.5V21" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    tick: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    again: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4.5 12a7.5 7.5 0 1 0 2.2-5.3M4.5 4v4.2h4.2" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    prev: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6.5 5.5v13" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"/><path d="M18.5 6v12l-9-6z" fill="currentColor" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>',
    next: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M17.5 5.5v13" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"/><path d="M5.5 6v12l9-6z" fill="currentColor" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>',
    play: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M7.5 5v14l11.5-7z" fill="currentColor" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round"/></svg>',
    pause: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="6" y="5" width="4" height="14" rx="1" fill="currentColor"/><rect x="14" y="5" width="4" height="14" rx="1" fill="currentColor"/></svg>',
    cur: '<svg viewBox="0 0 22 30" aria-hidden="true"><path d="M2 2v23l6-5.6 4.2 9 3.6-1.6-4.1-8.8H20z" fill="#fff" stroke="#0B1626" stroke-width="1.5" stroke-linejoin="round"/></svg>'
  };

  /* ---------- Construction ---------- */
  function rows() {
    var h = '';
    for (var i = 0; i < T.files.length; i++) {
      var f = T.files[i];
      h += '<button type="button" class="row"' + (f[2] === 'cmd' ? ' data-k="cmd"' : '') + '><span class="nm">' + I[f[2]] + '<span>' + f[0] + '</span></span><span class="ty">' + f[1] + '</span></button>';
    }
    return h;
  }
  function stepsList() {
    var h = '';
    for (var i = 0; i < STEPS.length; i++) {
      h += '<li><span class="c"></span><span class="lb">' + STEPS[i] + '</span><span class="pc num">0 %</span><span class="det"></span><span class="bar"><i></i></span></li>';
    }
    return h;
  }
  function segButtons() {
    var h = '';
    for (var i = 0; i < T.steps.length; i++) {
      var lab = T.seg.replace('{n}', i + 1).replace('{t}', T.steps[i].t);
      h += '<button type="button"' + (i === 3 ? ' class="gap"' : '') + ' aria-label="' + lab + '" title="' + lab + '"><i><b></b></i></button>';
    }
    return h;
  }
  var REPORT_HTML =
    '<div class="mock">' +
      '<div class="m-head"><b>EXEMPLE Latitude 5420</b><span>exemple fictif</span></div>' +
      '<div class="m2">' +
        '<div class="m-card"><div class="t">Usure</div><div class="v num">25<small> / 100</small></div><div class="s warn">Usure moyenne</div><div class="bar6"><i style="width:25%;background:linear-gradient(90deg,#14864F,#E8A33A)"></i></div></div>' +
        '<div class="m-card"><div class="t">Performance</div><div class="v num">36<small> / 100</small></div><div class="s" style="color:var(--accent)">Correcte pour un usage courant</div><div class="bar6"><i style="width:36%;background:#0868D8"></i></div></div>' +
      '</div>' +
      '<div class="m-card m-verdict"><div class="m-badge">' + use('i-warn') + '</div><div><div class="t2">À négocier</div><div class="d">Batterie à 59 % · chauffe 92 °C · Windows non activé</div></div></div>' +
      '<div class="m3">' +
        '<div class="m-card"><div class="t">Batterie</div><div class="v num warn" style="font-size:22px">59 %</div><div class="s warn">Usée</div></div>' +
        '<div class="m-card"><div class="t">Disque</div><div class="v num ok" style="font-size:22px">92 %</div><div class="s ok">Bon état</div></div>' +
        '<div class="m-card"><div class="t">Chaleur</div><div class="v num warn" style="font-size:22px">92 °C</div><div class="s warn">Chauffe</div></div>' +
      '</div>' +
    '</div>';

  root.innerHTML =
    '<div class="lap"><div class="fbar" aria-hidden="true"><span class="dots"><i></i><i></i><i></i></span><b class="pl"></b><span class="r">' + T.bar + '</span></div><div class="scr" role="group" aria-label="' + T.aria + '">' +
      '<div class="desk home">' +
        '<div class="d-icons">' +
          '<button type="button" class="d-icon">' + I.pc + '<span>' + T.pc + '</span></button>' +
          '<button type="button" class="d-icon" data-k="usb">' + I.usb + '<span>' + T.usb + '</span></button>' +
          '<button type="button" class="d-icon">' + I.bin + '<span>' + T.bin + '</span></button>' +
        '</div>' +

        /* Chez vous : le site dans le navigateur */
        '<div class="d-win d-web d-site" data-w="site">' +
          '<div class="tabs"><div class="tab">' + use('logo') + '<span>' + T.sTab + '</span><i>&#10005;</i></div><span class="ctl"><i>&#8212;</i><i>&#9744;</i><i>&#10005;</i></span></div>' +
          '<div class="url">&#8592; &#8594; &#8635;<span>' + T.sUrl + '</span></div>' +
          '<div class="s-page">' +
            '<div class="s-top">' + use('logo-d') + '<span>PC<b>Scope</b> TRUST</span><span class="lk"><span>' + T.sLinks.join('</span><span>') + '</span></span></div>' +
            '<div class="s-hero"><span class="s-badge">Version ' + VERSION + '</span><div class="s-h1">' + T.sH1 + '</div><p>' + T.sLead + '<b>' + T.sLead2 + '</b></p>' +
              '<div class="s-btns"><span class="b1">' + T.sDemo + '</span><button type="button" class="b2" data-k="sdl">' + use('i-dl') + T.sDl + '</button></div>' +
              '<div class="s-shot"></div></div>' +
          '</div>' +
          '<div class="d-dlp"><div class="h">' + T.dlH + '</div><div class="r">' + I.zip + '<div><b>PCScope-TRUST.zip</b><span class="st"></span></div></div><div class="pr"><i></i></div></div>' +
        '</div>' +

        /* Chez vous : l'explorateur sur Téléchargements */
        '<div class="d-win d-exp d-dl" data-w="dl">' +
          '<div class="d-bar">' + sz(I.dla, 16) + '<span>' + T.dTitle + '</span><span class="ctl"><i>&#8212;</i><i>&#9744;</i><i>&#10005;</i></span></div>' +
          '<div class="addr">&#8592; &#8594; &#8593;<span>' + T.dPath + '</span></div>' +
          '<div class="bd2">' +
            '<div class="nav"><span>' + I.home + T.nav[0] + '</span><span>' + I.dsk + T.nav[1] + '</span><span class="on">' + I.dla + T.nav[2] + '</span><span>' + I.doc + T.nav[3] + '</span><hr>' +
              '<span>' + I.pc + T.nav[4] + '</span><button type="button" data-k="usbnav">' + I.usb + T.usb + '</button></div>' +
            '<div class="main"><div class="cols"><span>' + T.name + '</span><span>' + T.type + '</span><span>' + T.size + '</span></div>' +
              '<div class="list">' +
                '<button type="button" class="row" data-k="fold" hidden><span class="nm">' + I.dir + '<span>PCScope-TRUST</span></span><span class="ty">' + T.tFold + '</span><span class="sz"></span></button>' +
                '<button type="button" class="row" data-k="zip"><span class="nm">' + I.zip + '<span>PCScope-TRUST.zip</span></span><span class="ty">' + T.tZip + '</span><span class="sz num">' + SIZE + '</span></button>' +
              '</div></div>' +
          '</div>' +
          '<div class="foot"></div>' +
          '<div class="d-menu" role="menu"><span><i class="sp"></i>' + T.menu[0] + '</span><button type="button" data-k="xall">' + I.zip + T.menu[1] + '</button><hr>' +
            '<span><i class="sp"></i>' + T.menu[2] + '</span><span><i class="sp"></i>' + T.menu[3] + '</span><hr><span><i class="sp"></i>' + T.menu[4] + '</span></div>' +
        '</div>' +

        /* Chez le vendeur : l'explorateur sur la clé */
        '<div class="d-win d-exp" data-w="exp">' +
          '<div class="d-bar">' + sz(I.dir, 16) + '<span>PCScope TRUST</span><span class="ctl"><i>&#8212;</i><i>&#9744;</i><i>&#10005;</i></span></div>' +
          '<div class="addr">&#8592; &#8594; &#8593;<span>' + T.path + '</span></div>' +
          '<div class="cols"><span>' + T.name + '</span><span>' + T.type + '</span></div>' +
          '<div class="list">' + rows() + '</div>' +
          '<div class="foot">' + T.items + '</div>' +
        '</div>' +

        '<div class="d-win d-app" data-w="app">' +
          '<div class="d-bar">' + use('logo-d') + '<span>PCScope TRUST</span><span class="ctl"><i>&#8212;</i><i>&#10005;</i></span></div>' +
          '<div class="in">' +
            '<div class="d-head">' + use('logo-d') + '<span class="nm">PC<b>Scope</b> <span>TRUST</span></span><span class="ver">version ' + VERSION + '</span></div>' +
            '<div class="d-off"><i></i>Hors ligne · aucune donnée envoyée · rien n\u2019est installé</div>' +
            '<div class="d-card d-run"><div class="top"><b>Analyse en cours</b><span class="cnt num">Étape 1 sur 9</span></div><ol class="d-steps">' + stepsList() + '</ol></div>' +
            '<div class="d-res">' +
              '<div class="d-card d-verd"><div class="h"><span class="bd">' + use('i-warn') + '</span><div><div class="t">À négocier</div><div class="s">Machine utilisable, mais 3 points font baisser le prix.</div></div></div>' +
                '<ol>' +
                  '<li><em>1</em><span><b>Batterie</b> à 59 % de sa capacité d\u2019origine</span><span>batterie neuve à prévoir</span></li>' +
                  '<li><em>2</em><span><b>Chauffe</b> 92 °C en charge, le processeur ralentit</span><span>nettoyage + pâte thermique</span></li>' +
                  '<li><em>3</em><span><b>Windows 11 Professionnel</b> non activé</span><span>licence à fournir</span></li>' +
                '</ol></div>' +
              '<div class="d-sc">' +
                '<div class="d-card"><div class="l">Usure</div><div class="v num">25<small> / 100</small></div><div class="q w">Usure moyenne</div><div class="g"><i style="width:25%;background:linear-gradient(90deg,#E8A33A,#F5B84A)"></i></div><div class="f">0 = comme neuf · 100 = à bout</div></div>' +
                '<div class="d-card p"><div class="l">Performance</div><div class="v num">36<small> / 100</small></div><div class="q b">Correcte pour un usage courant</div><div class="g"><i style="width:36%;background:linear-gradient(90deg,#3D9BFF,#00D4E8)"></i></div><div class="f">100 = portable neuf haut de gamme</div></div>' +
              '</div>' +
              '<div class="d-card d-pay"><b>Avant de payer :</b> comparez le n° de série et testez clavier, écran, ports.</div>' +
              '<div class="d-path">Rapport enregistré : <span>' + REPORT + '</span></div>' +
              '<div class="d-act"><button type="button" class="cl">Fermer</button><button type="button" class="op" data-k="open">Ouvrir le rapport</button></div>' +
            '</div>' +
          '</div>' +
        '</div>' +

        '<div class="d-win d-web" data-w="web">' +
          '<div class="tabs"><div class="tab">' + use('logo') + '<span>' + T.tab + '</span><i>&#10005;</i></div><span class="ctl"><i>&#8212;</i><i>&#9744;</i><i>&#10005;</i></span></div>' +
          '<div class="url">&#8592; &#8594; &#8635;<span>' + REPORT.replace(/\\/g, '/') + '</span></div>' +
          '<div class="page"><div class="ph">' + use('logo') + '<b>Rapport PCScope TRUST</b><span class="bt"><span>Copier le résumé du test</span><span class="p">Exporter en PDF</span></span></div>' + REPORT_HTML + '</div>' +
        '</div>' +

        /* Fenêtre « Extraire tout » de Windows */
        '<div class="d-win d-xd" data-w="xd" role="dialog" aria-label="' + T.xT + '">' +
          '<div class="d-bar">' + sz(I.zip, 16) + '<span>' + T.xT + '</span><span class="ctl"><i>&#10005;</i></span></div>' +
          '<div class="xb"><div class="xh">' + T.xH + '</div><div class="xl">' + T.xL + '</div>' +
            '<div class="xi"><span>' + T.xP + '</span><i>' + T.xB + '</i></div>' +
            '<div class="xc"><i>' + I.tick + '</i>' + T.xC + '</div></div>' +
          '<div class="xf"><button type="button" class="xgo" data-k="xgo">' + T.xGo + '</button><span>' + T.xNo + '</span></div>' +
        '</div>' +

        /* Fenêtre de copie de Windows */
        '<div class="d-win d-cp" data-w="cp">' +
          '<div class="d-bar"><span class="cpt num"></span><span class="ctl"><i>&#8212;</i><i>&#10005;</i></span></div>' +
          '<div class="cb"><p>' + T.cpD + '</p><b class="cpp num"></b><div class="gr"><i></i></div></div>' +
        '</div>' +

        '<div class="d-veil"><div class="d-uac" role="dialog" aria-label="' + T.uacT + '">' +
          '<div class="hd"><small>' + T.uacT + '</small><b>' + T.uacQ + '</b></div>' +
          '<div class="bd"><div class="app">' + I.ps + '<span>Windows PowerShell</span></div><p>' + T.uacPub + '</p><p class="lnk">' + T.uacMore + '</p>' +
          '<div class="btns"><button type="button" class="yes" data-k="yes">' + T.yes + '</button><button type="button" data-k="no">' + T.no + '</button></div></div>' +
        '</div></div>' +

        '<div class="d-toast">' + I.plug + '<div><b>' + T.toastT + '</b>' + T.toastD + '</div></div>' +

        '<div class="d-task">' +
          '<div class="mid">' +
            '<span class="d-tb" style="color:#0868D8">' + use('i-win') + '</span>' +
            '<span class="d-tb">' + I.search + '</span>' +
            '<span class="d-tb" data-tb="exp">' + I.dir + '</span>' +
            '<span class="d-tb" data-tb="web">' + I.web + '</span>' +
            '<span class="d-tb" data-tb="app" hidden>' + use('logo') + '</span>' +
          '</div>' +
          '<div class="d-tray"><button type="button" class="sys" data-k="bat">' + I.wifi + I.vol + I.bat0 + I.bat1 + '</button>' +
            '<span class="d-clock num">' + T.time + '<br>' + T.date + '</span></div>' +
        '</div>' +

        '<div class="d-ghost" aria-hidden="true">' + I.dir + '<span>PCScope-TRUST</span><em>' + T.drag + '</em></div>' +
        '<div class="d-cur" aria-hidden="true">' + I.cur + '<i></i></div>' +
      '</div>' +

      '<div class="d-ov">' +
        '<div class="d-guide" aria-live="polite">' +
          '<div class="gh"><b class="gpl"></b><span class="cnt"></span></div>' +
          '<div class="gb"><span class="n"></span><div><div class="t"></div><div class="d"></div></div></div>' +
          '<div class="go"></div>' +
        '</div>' +
      '</div>' +
    '</div>' +

    '<div class="d-ctl">' +
      '<button type="button" class="c-prev">' + I.prev + '</button>' +
      '<button type="button" class="c-play"></button>' +
      '<button type="button" class="c-next">' + I.next + '</button>' +
      '<div class="d-seg">' + segButtons() + '</div>' +
      '<span class="d-num num"></span>' +
      '<button type="button" class="c-again">' + I.again + '<span>' + T.again + '</span></button>' +
    '</div></div>';

  /* ---------- Références ---------- */
  function q(s, el) { return (el || root).querySelector(s); }
  function qa(s, el) { return Array.prototype.slice.call((el || root).querySelectorAll(s)); }
  var scr = q('.scr'), desk = q('.desk'), ov = q('.d-ov'), guide = q('.d-guide');
  var gPl = q('.gpl', guide), gCnt = q('.cnt', guide), gN = q('.n', guide), gT = q('.t', guide), gD = q('.d', guide), gGo = q('.go', guide);
  var fPl = q('.fbar .pl');
  var win = { site: q('[data-w=site]'), dl: q('[data-w=dl]'), exp: q('[data-w=exp]'), app: q('[data-w=app]'), web: q('[data-w=web]'), xd: q('[data-w=xd]'), cp: q('[data-w=cp]') };
  var veil = q('.d-veil'), toast = q('.d-toast'), usbIcon = q('[data-k=usb]'), menu = q('.d-menu');
  var dlp = q('.d-dlp'), dlpSt = q('.d-dlp .st');
  var rowFold = q('[data-k=fold]'), rowZip = q('[data-k=zip]'), rowCmd = q('[data-k=cmd]'), usbNav = q('[data-k=usbnav]'), dlFoot = q('.d-dl .foot');
  var ghost = q('.d-ghost'), cur = q('.d-cur'), cpT = q('.d-cp .cpt'), cpP = q('.d-cp .cpp'), cpBar = q('.d-cp .gr i');
  var lis = qa('.d-steps li'), cnt = q('.d-run .cnt');
  var bPrev = q('.c-prev'), bPlay = q('.c-play'), bNext = q('.c-next'), bAgain = q('.c-again'), num = q('.d-num');
  var segs = qa('.d-seg button'), segFill = segs.map(function (b) { return q('b', b); });
  bPrev.setAttribute('aria-label', T.prev); bPrev.title = T.prev;
  bNext.setAttribute('aria-label', T.next); bNext.title = T.next;
  bAgain.title = T.again;

  /* ---------- Petites actions sur le décor ---------- */
  function show(w, on) { w.classList.toggle('on', !!on); }
  function isOn(w) { return w.classList.contains('on'); }
  function sel(el, on) { el.classList.toggle('sel', !!on); }
  function dlState(s) {
    dlp.classList.toggle('on', s > 0);
    if (!s) return; /* la bulle dispara\u00EEt sans changer de texte */
    dlp.classList.toggle('ok', s > 1);
    dlpSt.textContent = s > 1 ? SIZE + ' \u00B7 ' + T.dlOk : T.dlRun;
  }
  function folder(on) { rowFold.hidden = !on; dlFoot.textContent = on ? T.items2 : T.items1; }
  function tb(name, run, act) {
    var el = q('[data-tb=' + name + ']');
    if (name === 'app') el.hidden = !run;
    el.classList.toggle('run', !!run);
    el.classList.toggle('act', !!act);
  }
  function syncTask() {
    var br = isOn(win.site) || isOn(win.web), ex = isOn(win.dl) || isOn(win.exp), ap = isOn(win.app);
    var top = isOn(win.web) ? 'web' : ap ? 'app' : ex ? 'exp' : br ? 'web' : '';
    tb('web', br, top === 'web');
    tb('exp', ex, top === 'exp');
    tb('app', ap, top === 'app');
  }

  /* ---------- Scénario ----------
     Pour chaque étape : D = durée (ms), acts = gestes du curseur (k = élément visé, t0 = départ du curseur,
     t = clic, c = type : c clic, r clic droit, d double-clic, p pointer sans clic, m déplacement seul),
     ev = autres événements datés, tick = animation qui dépend du temps écoulé. */
  var admin = true;
  var SC = [
    { anchor: function () { return win.site; }, side: ['right', 'inside'], D: 6200,
      acts: [{ k: 'sdl', t0: 2000, t: 3000, c: 'c', fx: function () { dlState(1); } }],
      ev: [[3500, function () { dlState(2); }]] },
    { anchor: function () { return win.dl; }, side: ['right', 'inside'], D: 6800,
      acts: [
        { k: 'zip', t0: 2200, t: 3000, c: 'r', fx: function () { sel(rowZip, true); menu.classList.add('on'); } },
        { k: 'xall', t0: 3200, t: 3900, c: 'c', fx: function () { menu.classList.remove('on'); show(win.xd, true); } },
        { k: 'xgo', t0: 4200, t: 5100, c: 'c', fx: function () { show(win.xd, false); sel(rowZip, false); folder(true); sel(rowFold, true); } }
      ] },
    { anchor: function () { return win.dl; }, side: ['right', 'inside'], D: 7000,
      acts: [
        { k: 'fold', t0: 2200, t: 3000, c: 'p', fx: function () { sel(rowFold, true); } },
        { k: 'usbnav', t0: 3100, t: 4400, c: 'p' }
      ],
      tick: tickCopy },
    { anchor: function () { return toast; }, side: ['left', 'above'], D: 5800,
      acts: [{ k: 'bat', aim: '.d-tray .b0', t0: 2200, t: 3000, c: 'p', fx: function () { desk.classList.add('plug'); toast.classList.add('on'); } }],
      ev: [[5400, function () { toast.classList.remove('on'); }]] },
    { anchor: function () { return isOn(win.exp) ? win.exp : usbIcon; }, side: ['right', 'below'], D: 5400,
      acts: [
        { k: 'usb', t0: 1800, t: 2600, c: 'd', fx: function () { sel(usbIcon, true); } },
        { k: 'cmd', t0: 3300, t: 4300, c: 'd', fx: function () { sel(rowCmd, true); } }
      ],
      ev: [[2900, function () { show(win.exp, true); }]] },
    { anchor: function () { return q('.d-uac'); }, side: ['right', 'below', 'above'], D: 4800,
      acts: [{ k: 'yes', t0: 3300, t: 4200, c: 'c', fx: function () { veil.classList.remove('on'); show(win.app, true); } }] },
    { anchor: function () { return win.app; }, side: ['right', 'left'], D: A0 + 7000 + 9 * GAP + 500,
      acts: [{ to: [960, 560], t0: 0, t: 900, c: 'm' }],
      tick: tickAna },
    { anchor: function () { return win.app; }, side: ['right', 'left'], D: 5800,
      acts: [{ k: 'open', t0: 4200, t: 5000, c: 'c', fx: function () { show(win.web, true); } }] },
    { anchor: function () { return win.web; }, side: ['inside'], D: Infinity, acts: [] }
  ];
  var LAST = SC.length - 1;
  SC.forEach(function (st) {
    st.evs = [];
    st.acts.forEach(function (a) { if (a.c !== 'm') st.evs.push({ t: a.t, fn: function () { hit(a); } }); });
    (st.ev || []).forEach(function (e) { st.evs.push({ t: e[0], fn: e[1] }); });
    st.evs.sort(function (x, y) { return x.t - y.t; });
  });

  /* Décor complet au début de l'étape n (permet d'avancer et de reculer) */
  function scene(n) {
    var home = n <= 2, was = desk.classList.contains('home');
    desk.classList.toggle('home', home);
    if (was !== home && !REDUCE) { desk.classList.remove('swap'); void desk.offsetWidth; desk.classList.add('swap'); }
    desk.classList.toggle('plug', n >= 4);
    show(win.site, home);
    show(win.dl, n === 1 || n === 2);
    show(win.xd, false);
    show(win.cp, false);
    show(win.exp, n >= 5);
    show(win.app, n >= 6);
    show(win.web, n >= 8);
    win.app.classList.toggle('fin', n >= 7);
    dlState(0);
    menu.classList.remove('on');
    folder(n >= 2);
    ghost.classList.remove('on', 'over');
    usbNav.classList.remove('drop');
    veil.classList.toggle('on', n === 5);
    toast.classList.remove('on');
    qa('.sel', desk).forEach(function (e) { e.classList.remove('sel'); });
    if (n <= 5) admin = true;
    anaKey = '';
    tickAna(n >= 7 ? 1e9 : 0);
    syncTask();
  }

  /* Copie sur la clé : glisser-déposer puis fenêtre de copie */
  function tickCopy(t) {
    var drag = t >= 3000 && t < 4400, over = t >= 3900 && t < 4400, cpOn = t >= 4400 && t < 6300;
    ghost.classList.toggle('on', drag);
    ghost.classList.toggle('over', over);
    if (drag) ghost.style.transform = 'translate(' + (pos.x + 14).toFixed(1) + 'px,' + (pos.y + 18).toFixed(1) + 'px)';
    usbNav.classList.toggle('drop', over);
    if (cpOn !== isOn(win.cp)) show(win.cp, cpOn);
    if (cpOn) {
      var p = Math.max(0, Math.min(100, Math.round((t - 4500) / 10)));
      cpBar.style.width = p + '%';
      cpT.textContent = cpP.textContent = T.cpPct.replace('{p}', p);
    }
  }

  /* Analyse (accélérée), calculée à partir du temps écoulé */
  var anaKey = '';
  function tickAna(t) {
    var x = t - A0, ci = -1, p = 0, done = 0;
    for (var j = 0; j < STEPS.length; j++) {
      if (x < 0) { ci = j; break; }
      if (x < DUR[j]) { ci = j; p = x / DUR[j]; break; }
      x -= DUR[j] + GAP;
      done = j + 1;
    }
    var key = done + ':' + ci + ':' + admin;
    if (key !== anaKey) {
      anaKey = key;
      lis.forEach(function (li, i) {
        li.classList.toggle('done', i < done);
        li.classList.toggle('cur', i === ci);
        q('.c', li).innerHTML = i < done ? I.tick : '';
        q('.det', li).textContent = i === ci ? ((i === 2 && !admin) ? NO_ADMIN : DETAILS[i]) : '';
      });
      cnt.textContent = 'Étape ' + Math.min(9, (ci < 0 ? done : ci + 1)) + ' sur 9';
    }
    if (ci >= 0) {
      var li = lis[ci], pc = Math.round(p * 100);
      q('.bar i', li).style.width = pc + '%';
      q('.pc', li).textContent = pc + ' %';
    }
  }

  /* ---------- Curseur ---------- */
  var pos = { x: 940, y: 560 }, seg = null, from = null, to = null;
  function pt(el) {
    var k = scr.clientWidth / W, d = desk.getBoundingClientRect(), r = el.getBoundingClientRect();
    return { x: (r.left - d.left + r.width / 2) / k, y: (r.top - d.top + r.height / 2) / k };
  }
  function target(a, el) {
    if (a.to) return { x: a.to[0], y: a.to[1] };
    var e = el || q('[data-k=' + a.k + ']');
    var lab = e.classList.contains('row') ? q('.nm span', e) : (a.aim && !el ? q(a.aim) : null);
    return pt(lab || e);
  }
  function ease(u) { return u < 0.5 ? 2 * u * u : 1 - Math.pow(-2 * u + 2, 2) / 2; }
  function hit(a) {
    if (a.c === 'c' || a.c === 'r' || a.c === 'd') {
      cur.classList.remove('ck', 'dk');
      void cur.offsetWidth;
      cur.classList.add(a.c === 'd' ? 'dk' : 'ck');
    }
    if (a.fx) a.fx();
  }
  function paint() {
    var st = SC[S], a = null;
    for (var i = 0; i < st.acts.length; i++) {
      var c = st.acts[i];
      if (el >= c.t0 && el < c.t) { a = c; break; }
    }
    if (a) {
      if (seg !== a) { seg = a; from = { x: pos.x, y: pos.y }; to = target(a); }
      var u = ease(Math.min(1, (el - a.t0) / Math.max(1, a.t - 150 - a.t0)));
      pos.x = from.x + (to.x - from.x) * u;
      pos.y = from.y + (to.y - from.y) * u;
    }
    cur.style.transform = 'translate(' + pos.x.toFixed(1) + 'px,' + pos.y.toFixed(1) + 'px)';
    if (st.tick) st.tick(el);
  }

  /* ---------- Lecture ---------- */
  var S = 0, el = 0, fired = 0, playing = false, raf = 0, last = 0, userPaused = REDUCE, narrow = false;

  function update() {
    var st = SC[S], ch = false;
    while (fired < st.evs.length && st.evs[fired].t <= el) { st.evs[fired].fn(); fired++; ch = true; }
    paint();
    var p = st.D === Infinity ? 1 : Math.min(1, el / st.D);
    segFill[S].style.width = (p * 100).toFixed(1) + '%';
    if (ch) { setHot(); syncTask(); place(); setTimeout(place, 260); }
    if (el >= st.D && S < LAST) go(S + 1);
  }
  function go(n) {
    S = n; el = 0; fired = 0; seg = null;
    scene(n);
    renderGuide();
    segs.forEach(function (b, i) {
      b.classList.toggle('done', i < n);
      if (i === n) b.setAttribute('aria-current', 'step'); else b.removeAttribute('aria-current');
      segFill[i].style.width = i < n ? '100%' : '0';
    });
    num.textContent = (n + 1) + ' / ' + SC.length;
    if (n === LAST) pause();
    update();
    setHot();
    syncBtn();
    place();
    setTimeout(place, 260);
  }
  function loop(t) {
    raf = 0;
    if (!playing) return;
    var dt = last ? Math.min(100, t - last) : 16;
    last = t;
    el += dt;
    update();
    if (playing && !raf) raf = requestAnimationFrame(loop);
  }
  function play() {
    if (S === LAST) go(0);
    playing = true;
    last = 0;
    if (!raf) raf = requestAnimationFrame(loop);
    syncBtn();
  }
  function pause() {
    playing = false;
    if (raf) { cancelAnimationFrame(raf); raf = 0; }
    syncBtn();
  }
  function syncBtn() {
    var end = S === LAST, lab = playing ? T.pause : (end ? T.replay : T.play);
    bPlay.innerHTML = playing ? I.pause : (end ? I.again : I.play);
    bPlay.setAttribute('aria-label', lab);
    bPlay.title = lab;
    bPrev.disabled = S === 0;
    bNext.disabled = end;
  }

  /* Seule la prochaine cible est entourée et accessible au clavier */
  function nextAct() {
    var acts = SC[S].acts;
    for (var i = 0; i < acts.length; i++) if (acts[i].k && acts[i].t > el) return acts[i];
    return null;
  }
  function setHot() {
    var a = nextAct(), k = a ? a.k : '';
    qa('.desk [data-k]').forEach(function (b) {
      var key = b.getAttribute('data-k'), on = !!k && (key === k || (k === 'yes' && key === 'no'));
      b.classList.toggle('hot', !!k && key === k);
      b.tabIndex = on ? 0 : -1;
      if (on) b.removeAttribute('aria-disabled'); else b.setAttribute('aria-disabled', 'true');
    });
  }

  function renderGuide() {
    var end = S === LAST, st = T.steps[S], home = S <= 2;
    guide.classList.toggle('end', end);
    gPl.textContent = home ? T.home : T.seller;
    fPl.textContent = home ? T.fHome : T.fSeller;
    gCnt.textContent = end ? T.done : T.count.replace('{n}', S + 1);
    gN.innerHTML = end ? I.tick : String(S + 1);
    gT.textContent = st.t;
    gD.textContent = st.d;
    gGo.innerHTML = end ? '<a class="btn btn-primary" href="' + ZIP + '">' + sz(use('i-dl'), 16) + T.dl + '</a>' +
      '<button type="button" class="btn btn-ghost" data-restart>' + T.again + '</button>' : '';
    guide.classList.remove('nudge');
  }

  /* ---------- Placement de la bulle ---------- */
  function place() {
    var k = scr.clientWidth / W;
    scr.style.setProperty('--k', k);
    narrow = root.clientWidth < 640;
    root.classList.toggle('narrow', narrow);
    if (narrow) { if (guide.parentNode !== root) root.appendChild(guide); return; }
    if (guide.parentNode !== ov) ov.appendChild(guide);
    var a = SC[S].anchor(); if (!a) return;
    var sr = scr.getBoundingClientRect(), r = a.getBoundingClientRect();
    var x0 = r.left - sr.left, y0 = r.top - sr.top, x1 = x0 + r.width, y1 = y0 + r.height;
    var gw = guide.offsetWidth, gh = guide.offsetHeight, Wd = sr.width, Hd = sr.height, m = 10, gap = 16;
    var order = SC[S].side, x = 0, y = 0, ok = false;
    for (var i = 0; i < order.length && !ok; i++) {
      var p = order[i];
      if (p === 'right') { x = x1 + gap; y = (y0 + y1 - gh) / 2; ok = x + gw <= Wd - m; }
      else if (p === 'left') { x = x0 - gap - gw; y = (y0 + y1 - gh) / 2; ok = x >= m; }
      else if (p === 'below') { x = (x0 + x1 - gw) / 2; y = y1 + gap; ok = y + gh <= Hd - m; }
      else if (p === 'above') { x = (x0 + x1 - gw) / 2; y = y0 - gap - gh; ok = y >= m; }
      else if (p === 'inside') { x = x1 - gw - 18; y = y1 - gh - 18; ok = true; }
    }
    if (!ok) { x = x1 - gw - 18; y = y1 - gh - 18; }
    x = Math.max(m, Math.min(x, Wd - gw - m));
    y = Math.max(m, Math.min(y, Hd - gh - m));
    guide.style.left = Math.round(x) + 'px';
    guide.style.top = Math.round(y) + 'px';
  }

  /* ---------- Commandes ---------- */
  function nudge() {
    guide.classList.remove('nudge');
    void guide.offsetWidth;
    guide.classList.add('nudge');
  }
  /* Le visiteur fait lui-même le geste : la démo saute à ce geste et continue */
  function jumpTo(a, elClicked) {
    el = a.t;
    seg = a;
    to = target(a, elClicked);
    pos.x = to.x; pos.y = to.y;
    update();
    userPaused = false;
    if (!playing) play();
  }
  scr.addEventListener('click', function (e) {
    if (e.target.closest('.d-guide')) return;
    var a = nextAct(), b = e.target.closest('[data-k]');
    if (a && b) {
      var k = b.getAttribute('data-k');
      if (k === a.k || (a.k === 'yes' && k === 'no')) {
        if (a.k === 'yes') admin = k === 'yes';
        jumpTo(a, b);
        return;
      }
    }
    if (narrow && a) { jumpTo(a); return; }
    if (!playing) nudge();
  });
  guide.addEventListener('click', function (e) {
    if (e.target.closest('[data-restart]')) { userPaused = false; go(0); play(); }
  });
  bPrev.addEventListener('click', function () { if (S > 0) go(S - 1); });
  bNext.addEventListener('click', function () { if (S < LAST) go(S + 1); });
  bPlay.addEventListener('click', function () {
    if (playing) { userPaused = true; pause(); }
    else { userPaused = false; play(); }
  });
  bAgain.addEventListener('click', function () { userPaused = false; go(0); play(); });
  segs.forEach(function (b, i) { b.addEventListener('click', function () { go(i); }); });

  /* ---------- Démarrage : quand la démo arrive à l'écran ---------- */
  if (window.ResizeObserver) new ResizeObserver(place).observe(root);
  else window.addEventListener('resize', place);
  go(0);
  if ('IntersectionObserver' in window) {
    new IntersectionObserver(function (es) {
      var e = es[es.length - 1];
      if (e.isIntersecting && e.intersectionRatio >= 0.35) { if (!userPaused && !playing && S < LAST) play(); }
      else if (playing) pause();
    }, { threshold: [0, 0.35] }).observe(root);
  } else if (!userPaused) {
    play();
  }
})();
