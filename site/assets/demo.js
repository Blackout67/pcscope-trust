/* PCScope TRUST — démo interactive du site.
   Tout se passe dans la page : aucune donnée envoyée, aucun cookie, aucune bibliothèque.
   Le bureau est dessiné à 1120 × 700 px puis mis à l'échelle (variable CSS --k).
   L'application et son rapport restent en français dans les deux langues : c'est le cas du vrai logiciel. */
(function () {
  'use strict';
  var root = document.getElementById('demo');
  if (!root) return;

  var EN = (document.documentElement.lang || '').slice(0, 2) === 'en';
  var W = 1120;
  var ZIP = root.getAttribute('data-zip') || '#';
  var now = new Date();
  function z(n) { return (n < 10 ? '0' : '') + n; }
  var stamp = now.getFullYear() + '-' + z(now.getMonth() + 1) + '-' + z(now.getDate()) + '_' + z(now.getHours()) + z(now.getMinutes());
  var REPORT = 'E:\\PCScope TRUST\\rapports\\PCScope_EXEMPLE-Latitude-5420_' + stamp + '.html';

  /* ---------- Textes ---------- */
  var T = EN ? {
    bar: 'interactive demo',
    aria: 'Interactive demo of PCScope TRUST on a Windows desktop (fictitious machine and values)',
    pc: 'This PC', usb: 'USB Drive (E:)', bin: 'Recycle Bin',
    path: 'USB Drive (E:) \u203A PCScope TRUST', name: 'Name', type: 'Type', items: '7 items',
    files: [['app', 'File folder', 'dir'], ['src', 'File folder', 'dir'], ['COMMENT TESTER.txt', 'Text Document', 'txt'],
      ['Lancer PCScope.cmd', 'Windows Command Script', 'cmd'], ['LICENSE', 'File', 'doc'], ['README.md', 'MD File', 'doc'], ['TRADEMARK.md', 'MD File', 'doc']],
    uacT: 'User Account Control', uacQ: 'Do you want to allow this app to make changes to your device?',
    uacPub: 'Verified publisher: Microsoft Windows', uacMore: 'Show more details', yes: 'Yes', no: 'No',
    toastT: 'Charger connected', toastD: 'Battery charging',
    time: now.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit' }),
    date: now.toLocaleDateString('en-US'),
    tab: 'PCScope TRUST report',
    label: 'Interactive demo', count: 'Step {n} of 6', done: 'Done',
    again: 'Restart the demo', cont: 'Continue', dl: 'Download PCScope TRUST',
    steps: [
      { t: 'Plug in the charger', d: 'On battery, Windows throttles the processor and skews the test. Click the battery icon, bottom right.' },
      { t: 'Open the USB stick', d: 'PCScope TRUST runs from the stick: nothing gets installed on the seller\u2019s PC.' },
      { t: 'Run \u00AB\u00A0Lancer PCScope\u00A0\u00BB', d: 'In real life, double-click it. Here, one click is enough.' },
      { t: 'Accept the Windows prompt', d: 'It allows a complete disk check. If you decline, the check still runs.' },
      { t: 'Let the check run', d: '9 steps, about 2 minutes in real life. Don\u2019t touch anything during the processor test. Sped up here.' },
      { t: 'Read the verdict', d: '\u00AB\u00A0\u00C0 n\u00E9gocier\u00A0\u00BB means negotiate: the machine works, but 3 points bring the price down. The app is in French for now. Open the report.' }
    ],
    end: { t: 'The report stays on the stick', d: 'Export it to PDF or copy the summary, without serial numbers, to send by message.' }
  } : {
    bar: 'démo interactive',
    aria: 'Démo interactive de PCScope TRUST sur un bureau Windows (machine et valeurs fictives)',
    pc: 'Ce PC', usb: 'Clé USB (E:)', bin: 'Corbeille',
    path: 'Clé USB (E:) \u203A PCScope TRUST', name: 'Nom', type: 'Type', items: '7 éléments',
    files: [['app', 'Dossier de fichiers', 'dir'], ['src', 'Dossier de fichiers', 'dir'], ['COMMENT TESTER.txt', 'Document texte', 'txt'],
      ['Lancer PCScope.cmd', 'Script de commandes Windows', 'cmd'], ['LICENSE', 'Fichier', 'doc'], ['README.md', 'Fichier MD', 'doc'], ['TRADEMARK.md', 'Fichier MD', 'doc']],
    uacT: 'Contrôle de compte d\u2019utilisateur', uacQ: 'Voulez-vous autoriser cette application à apporter des modifications à votre appareil ?',
    uacPub: 'Éditeur vérifié : Microsoft Windows', uacMore: 'Afficher plus de détails', yes: 'Oui', no: 'Non',
    toastT: 'Chargeur branché', toastD: 'Batterie en charge',
    time: z(now.getHours()) + ':' + z(now.getMinutes()),
    date: z(now.getDate()) + '/' + z(now.getMonth() + 1) + '/' + now.getFullYear(),
    tab: 'Rapport PCScope TRUST',
    label: 'Démo interactive', count: 'Étape {n} sur 6', done: 'Terminé',
    again: 'Recommencer la démo', cont: 'Continuer', dl: 'Télécharger PCScope TRUST',
    steps: [
      { t: 'Branchez le chargeur', d: 'Sur batterie, Windows bride le processeur et fausse le test. Cliquez sur l\u2019icône de batterie, en bas à droite.' },
      { t: 'Ouvrez la clé USB', d: 'PCScope TRUST se lance depuis la clé : rien ne s\u2019installe sur le PC du vendeur.' },
      { t: 'Lancez \u00AB\u00A0Lancer PCScope\u00A0\u00BB', d: 'En vrai, double-cliquez dessus. Ici, un clic suffit.' },
      { t: 'Acceptez l\u2019autorisation Windows', d: 'Elle permet de lire l\u2019état complet du disque. Si vous refusez, l\u2019analyse se fait quand même.' },
      { t: 'Laissez faire l\u2019analyse', d: '9 étapes, environ 2 minutes en vrai. Ne touchez à rien pendant le test du processeur. Ici, c\u2019est accéléré.' },
      { t: 'Lisez le verdict', d: '\u00AB\u00A0À négocier\u00A0\u00BB : la machine est utilisable, mais 3 points font baisser le prix. Ouvrez le rapport.' }
    ],
    end: { t: 'Le rapport reste sur la clé', d: 'Exportez-le en PDF ou copiez le résumé, sans numéro de série, pour l\u2019envoyer par message.' }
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

  /* ---------- Icônes ---------- */
  function use(id) { return '<svg aria-hidden="true"><use href="#' + id + '"/></svg>'; }
  var I = {
    pc: '<svg viewBox="0 0 48 48" aria-hidden="true"><rect x="5" y="8" width="38" height="26" rx="3" fill="#1F6FD8"/><rect x="8" y="11" width="32" height="20" rx="1.5" fill="#86C5FF"/><rect x="19" y="34" width="10" height="5" fill="#9AA8BA"/><rect x="13" y="39" width="22" height="3" rx="1.5" fill="#D2D9E3"/></svg>',
    usb: '<svg viewBox="0 0 48 48" aria-hidden="true"><rect x="5" y="15" width="38" height="20" rx="4" fill="#EEF2F7"/><rect x="5.75" y="15.75" width="36.5" height="18.5" rx="3.3" fill="none" stroke="#8E9CB0" stroke-width="1.5"/><rect x="10" y="28" width="28" height="3" rx="1.5" fill="#2BB673"/><path d="M24 18.5v7M24 18.5l-1.6 2M24 18.5l1.6 2M21 22.5l3 1.6 3-2.2" fill="none" stroke="#4A586B" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    bin: '<svg viewBox="0 0 48 48" aria-hidden="true"><path d="M13 15h22l-2 25a3 3 0 0 1-3 2.8H18A3 3 0 0 1 15 40z" fill="#E7ECF3" stroke="#8E9CB0" stroke-width="1.5"/><rect x="10" y="10" width="28" height="5" rx="2" fill="#C8D1DC"/><path d="M20 21v15M24 21v15M28 21v15" stroke="#8E9CB0" stroke-width="1.5"/></svg>',
    dir: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2.5 6.5a2 2 0 0 1 2-2h4.6l2 2h8.4a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z" fill="#E9A923"/><path d="M2.5 9h19v8.5a2 2 0 0 1-2 2h-15a2 2 0 0 1-2-2z" fill="#FFC94A"/></svg>',
    txt: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 2.5h8l5 5v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-17a1 1 0 0 1 1-1z" fill="#fff" stroke="#8E9CB0"/><path d="M14 2.5v5h5" fill="none" stroke="#8E9CB0"/><path d="M8 12h8M8 15h8M8 18h5" stroke="#8E9CB0"/></svg>',
    doc: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 2.5h8l5 5v13a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-17a1 1 0 0 1 1-1z" fill="#fff" stroke="#8E9CB0"/><path d="M14 2.5v5h5" fill="none" stroke="#8E9CB0"/></svg>',
    cmd: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="2.5" y="4" width="19" height="16" rx="2" fill="#1B2433"/><path d="M6 9l3 3-3 3M11 15h5" fill="none" stroke="#fff" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    ps: '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="2" y="3" width="20" height="18" rx="3" fill="#2B5797"/><path d="M6.5 8l4 4-4 4M12 16h5" fill="none" stroke="#fff" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    search: '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6" fill="none" stroke="#1B2433" stroke-width="1.8"/><path d="M15 15l5 5" stroke="#1B2433" stroke-width="1.8" stroke-linecap="round"/></svg>',
    web: '<svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="9" fill="#2F8BF0"/><path d="M3 12h18M12 3c3 3.2 3 14.8 0 18M12 3c-3 3.2-3 14.8 0 18" fill="none" stroke="#fff" stroke-width="1.4"/></svg>',
    wifi: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M2.5 9a14 14 0 0 1 19 0M5.8 12.4a9.3 9.3 0 0 1 12.4 0M9.1 15.8a4.6 4.6 0 0 1 5.8 0" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round"/><circle cx="12" cy="19" r="1.4" fill="currentColor"/></svg>',
    vol: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4z" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round"/><path d="M15.5 9a4.5 4.5 0 0 1 0 6M18 6.5a8 8 0 0 1 0 11" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>',
    bat0: '<svg class="b0" viewBox="0 0 24 24" aria-hidden="true"><rect x="2.5" y="7" width="17" height="10" rx="2.2" fill="none" stroke="currentColor" stroke-width="1.6"/><rect x="4.5" y="9" width="7" height="6" rx="1" fill="currentColor"/><path d="M21.5 10.5v3" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/></svg>',
    bat1: '<svg class="b1" viewBox="0 0 24 24" aria-hidden="true"><rect x="2.5" y="7" width="17" height="10" rx="2.2" fill="none" stroke="currentColor" stroke-width="1.6"/><path d="M21.5 10.5v3" stroke="currentColor" stroke-width="1.6" stroke-linecap="round"/><path d="M12.2 8.2 8.4 12.6h3l-1.2 3.4 4.2-4.8h-3.1z" fill="currentColor"/></svg>',
    plug: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M9 3v5M15 3v5M6.5 8h11v3a5.5 5.5 0 0 1-11 0zM12 16.5V21" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    tick: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M5 12.5l4.5 4.5L19 7.5" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    again: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4.5 12a7.5 7.5 0 1 0 2.2-5.3M4.5 4v4.2h4.2" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/></svg>',
    hand: '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 3.5l12.5 7.2-5.6 1.4-2.6 5.4z" fill="currentColor"/></svg>'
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
    '<div class="lap"><div class="fbar" aria-hidden="true"><span class="dots"><i></i><i></i><i></i></span><b>PCScope TRUST</b><span class="r">' + T.bar + '</span></div><div class="scr" role="group" aria-label="' + T.aria + '">' +
      '<div class="desk">' +
        '<div class="d-icons">' +
          '<button type="button" class="d-icon">' + I.pc + '<span>' + T.pc + '</span></button>' +
          '<button type="button" class="d-icon" data-k="usb">' + I.usb + '<span>' + T.usb + '</span></button>' +
          '<button type="button" class="d-icon">' + I.bin + '<span>' + T.bin + '</span></button>' +
        '</div>' +

        '<div class="d-win d-exp" data-w="exp">' +
          '<div class="d-bar">' + I.dir.replace('<svg', '<svg width="16" height="16"') + '<span>PCScope TRUST</span><span class="ctl"><i>&#8212;</i><i>&#9744;</i><i>&#10005;</i></span></div>' +
          '<div class="addr">&#8592; &#8594; &#8593;<span>' + T.path + '</span></div>' +
          '<div class="cols"><span>' + T.name + '</span><span>' + T.type + '</span></div>' +
          '<div class="list">' + rows() + '</div>' +
          '<div class="foot">' + T.items + '</div>' +
        '</div>' +

        '<div class="d-win d-app" data-w="app">' +
          '<div class="d-bar">' + use('logo-d') + '<span>PCScope TRUST</span><span class="ctl"><i>&#8212;</i><i>&#10005;</i></span></div>' +
          '<div class="in">' +
            '<div class="d-head">' + use('logo-d') + '<span class="nm">PC<b>Scope</b> <span>TRUST</span></span><span class="ver">version 0.3.1</span></div>' +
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
      '</div>' +

      '<div class="d-ov"><button type="button" class="d-again">' + I.again + T.again + '</button>' +
        '<div class="d-guide" aria-live="polite">' +
          '<div class="gh"><b>' + I.hand + T.label + '</b><span class="cnt"></span></div>' +
          '<div class="gb"><span class="n"></span><div><div class="t"></div><div class="d"></div></div></div>' +
          '<div class="go"></div>' +
        '</div>' +
      '</div>' +
    '</div></div>';

  /* ---------- Références ---------- */
  function q(s, el) { return (el || root).querySelector(s); }
  function qa(s, el) { return Array.prototype.slice.call((el || root).querySelectorAll(s)); }
  var scr = q('.scr'), desk = q('.desk'), ov = q('.d-ov'), guide = q('.d-guide');
  var gCnt = q('.cnt', guide), gN = q('.n', guide), gT = q('.t', guide), gD = q('.d', guide), gGo = q('.go', guide);
  var win = { exp: q('[data-w=exp]'), app: q('[data-w=app]'), web: q('[data-w=web]') };
  var veil = q('.d-veil'), toast = q('.d-toast'), usbIcon = q('[data-k=usb]');
  var lis = qa('.d-steps li'), cnt = q('.d-run .cnt');

  var TARGET = { 1: 'bat', 2: 'usb', 3: 'cmd', 4: 'yes', 6: 'open' };
  var PLACE = { 1: ['above', 'left'], 4: ['below', 'above', 'left', 'right'], 5: ['right', 'left'], 7: ['inside'] };
  var S = 1, admin = true, timers = [], tick = null, narrow = false;

  function later(fn, ms) { timers.push(setTimeout(fn, ms)); }
  function stopAll() { timers.forEach(clearTimeout); timers = []; if (tick) { clearInterval(tick); tick = null; } }
  function tb(name, run, act) {
    var el = q('[data-tb=' + name + ']');
    if (name === 'app') el.hidden = !run;
    el.classList.toggle('run', !!run);
    el.classList.toggle('act', !!act);
  }
  function openWin(name) {
    for (var k in win) win[k].style.zIndex = k === name ? 3 : 2;
    win[name].classList.add('on');
    ['exp', 'app', 'web'].forEach(function (n) { if (n !== name && win[n].classList.contains('on')) tb(n, true, false); });
    tb(name, true, true);
  }

  /* Seule la cible de l'étape en cours est cliquable au clavier */
  function setHot() {
    qa('.desk button').forEach(function (b) {
      var k = b.getAttribute('data-k');
      var on = (k && k === TARGET[S]) || (S === 4 && k === 'no');
      b.classList.toggle('hot', !!(k && k === TARGET[S]));
      b.tabIndex = on ? 0 : -1;
      if (on) b.removeAttribute('aria-disabled'); else b.setAttribute('aria-disabled', 'true');
    });
  }

  function renderGuide() {
    var end = S > 6, st = end ? T.end : T.steps[S - 1];
    guide.classList.toggle('end', end);
    gCnt.textContent = end ? T.done : T.count.replace('{n}', S);
    gN.innerHTML = end ? I.tick : String(S);
    gT.textContent = st.t;
    gD.textContent = st.d;
    if (end) {
      gGo.innerHTML = '<a class="btn btn-primary" href="' + ZIP + '">' + use('i-dl').replace('<svg', '<svg width="16" height="16"') + T.dl + '</a>' +
        '<button type="button" class="btn btn-ghost" data-restart>' + T.again + '</button>';
    } else {
      narrow = root.clientWidth < 640;
      var again = (narrow && S > 1) ? '<button type="button" class="btn btn-ghost" data-restart>' + T.again + '</button>' : '';
      gGo.innerHTML = (TARGET[S] ? '<button type="button" class="btn btn-primary" data-next>' + T.cont + '</button>' : '') + again;
    }
    guide.classList.remove('nudge');
  }

  function go(n, fromKey) {
    S = n;
    setHot();
    renderGuide();
    place();
    later(place, 260);
    if (fromKey) {
      later(function () {
        var t = q('.desk .hot') || q('a,button', gGo);
        if (t) t.focus({ preventScroll: true });
      }, 280);
    }
  }

  /* ---------- Placement de la bulle ---------- */
  function anchorEl() {
    if (S === 5) return win.app;
    if (S > 6) return win.web;
    return q('[data-k=' + TARGET[S] + ']');
  }
  function place() {
    var k = scr.clientWidth / W;
    scr.style.setProperty('--k', k);
    narrow = root.clientWidth < 640;
    root.classList.toggle('narrow', narrow);
    guide.classList.toggle('tap', narrow && !!TARGET[S]);
    if (narrow) { if (guide.parentNode !== root) root.appendChild(guide); return; }
    if (guide.parentNode !== ov) ov.appendChild(guide);
    var a = anchorEl(); if (!a) return;
    var sr = scr.getBoundingClientRect(), r = a.getBoundingClientRect();
    var x0 = r.left - sr.left, y0 = r.top - sr.top, x1 = x0 + r.width, y1 = y0 + r.height;
    var gw = guide.offsetWidth, gh = guide.offsetHeight, Wd = sr.width, Hd = sr.height, m = 10, gap = 16;
    var order = PLACE[S] || ['right', 'left', 'below', 'above'], x = 0, y = 0, ok = false;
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

  /* ---------- Analyse (accélérée) ---------- */
  function runAnalysis() {
    var i = 0;
    function startStep() {
      if (i >= STEPS.length) { win.app.classList.add('fin'); later(function () { go(6); }, 250); return; }
      var li = lis[i], bar = q('.bar i', li), pc = q('.pc', li), t0 = Date.now();
      li.classList.add('cur');
      cnt.textContent = 'Étape ' + (i + 1) + ' sur 9';
      q('.det', li).textContent = (i === 2 && !admin) ? NO_ADMIN : DETAILS[i];
      tick = setInterval(function () {
        var p = Math.min(100, Math.round((Date.now() - t0) / DUR[i] * 100));
        bar.style.width = p + '%';
        pc.textContent = p + ' %';
        if (p >= 100) {
          clearInterval(tick); tick = null;
          li.classList.remove('cur'); li.classList.add('done');
          q('.c', li).innerHTML = I.tick;
          i++;
          later(startStep, 110);
        }
      }, 50);
    }
    startStep();
  }

  /* ---------- Actions ---------- */
  function act(k, fromKey) {
    if (S === 1 && k === 'bat') {
      desk.classList.add('plug');
      toast.classList.add('on');
      later(function () { toast.classList.remove('on'); }, 2600);
      go(2, fromKey);
    } else if (S === 2 && k === 'usb') {
      usbIcon.classList.add('sel');
      openWin('exp');
      go(3, fromKey);
    } else if (S === 3 && k === 'cmd') {
      veil.classList.add('on');
      go(4, fromKey);
    } else if (S === 4 && (k === 'yes' || k === 'no')) {
      admin = k === 'yes';
      veil.classList.remove('on');
      openWin('app');
      go(5, false);
      runAnalysis();
    } else if (S === 6 && k === 'open') {
      openWin('web');
      go(7, fromKey);
    } else {
      return false;
    }
    return true;
  }

  function nudge() {
    guide.classList.remove('nudge');
    void guide.offsetWidth;
    guide.classList.add('nudge');
  }

  scr.addEventListener('click', function (e) {
    if (e.target.closest('.d-guide') || e.target.closest('.d-again')) return;
    var b = e.target.closest('[data-k]');
    var fromKey = e.detail === 0;
    if (b && act(b.getAttribute('data-k'), fromKey)) return;
    if (narrow && TARGET[S]) { act(TARGET[S], fromKey); return; }
    if (S !== 5) nudge();
  });
  guide.addEventListener('click', function (e) {
    if (e.target.closest('[data-next]')) act(TARGET[S], e.detail === 0);
    else if (e.target.closest('[data-restart]')) restart(e.detail === 0);
  });
  q('.d-again').addEventListener('click', function (e) { restart(e.detail === 0); });

  function restart(fromKey) {
    stopAll();
    admin = true;
    desk.classList.remove('plug');
    toast.classList.remove('on');
    veil.classList.remove('on');
    usbIcon.classList.remove('sel');
    for (var k in win) win[k].classList.remove('on');
    win.app.classList.remove('fin');
    ['exp', 'web', 'app'].forEach(function (n) { tb(n, false, false); });
    lis.forEach(function (li) {
      li.classList.remove('cur', 'done');
      q('.c', li).innerHTML = '';
      q('.bar i', li).style.width = '0';
      q('.pc', li).textContent = '0 %';
    });
    cnt.textContent = 'Étape 1 sur 9';
    go(1, fromKey);
  }

  /* ---------- Mise à l'échelle ---------- */
  if (window.ResizeObserver) new ResizeObserver(place).observe(root);
  else window.addEventListener('resize', place);
  restart(false);
})();
