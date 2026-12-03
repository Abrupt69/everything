# Everything

La boîte à outils de la famille. Une seule fenêtre qui réunit les huit :

- **Download Everything** : récupère les vidéos, musiques et images de n'importe quel lien ;
- **Compress Everything** : réduit la taille de tes vidéos, photos, PDF et documents ;
- **Convert Everything** : change le format de tes images, vidéos, sons et documents ;
- **Clean Everything** : enlève les métadonnées de tes photos, ou nettoie ton PC (doublons) ;
- **Record Everything** : filme ton écran, une fenêtre ou une zone, avec le son et une pause ;
- **Transcribe Everything** : transforme une vidéo, un vocal ou une réunion en texte, et lit le texte des photos et des PDF (Scan), sans Internet ;
- **Share Everything** : envoie des fichiers du PC au téléphone par un QR code, en Wi-Fi, et retour ;
- **Detour Everything** : détoure une photo, on entoure l'objet à la souris et une IA trouve le contour.

Everything les ouvre, installe ceux qui manquent et met à jour ceux qui ont une nouvelle version, depuis GitHub.

Un seul `.exe` (Windows 10 et 11), sans installation : .NET voyage dedans.
© Dorian BOYER. Créé le 03/12/2026 dans l'atelier d'applis.

## S'en servir

**Télécharger l'exe** : page [Releases](https://github.com/Abrupt69/everything/releases/latest), fichier `Everything.exe`.
On le lance, c'est tout (rien à installer, rien à compiler).

- Chaque ligne dit où est l'outil sur ce PC, en quelle version, et s'il en existe une plus récente.
- **Ouvrir** lance l'outil. Un clic n'importe où sur sa ligne fait pareil.
- **Installer** (outil absent) le télécharge depuis GitHub, puis l'ouvre.
- **Mettre à jour** (en ambre, quand une version plus récente est sortie) télécharge la nouvelle version.
  Quand plusieurs outils sont en retard, **Tout mettre à jour** apparaît en bas.
- On peut **glisser des fichiers sur la ligne** de Compress, Convert, Clean, Transcribe, Share ou Detour Everything : l'outil s'ouvre avec ces
  fichiers déjà dedans.
- Quand Everything lui-même a une nouvelle version, un lien ambre apparaît en haut à droite.

Les outils téléchargés sont rangés dans `%LOCALAPPDATA%\Everything\Outils`. Everything trouve aussi ceux qui sont déjà
sur le Bureau, dans Téléchargements ou à côté de lui. S'il en trouve plusieurs copies, il prend la plus récente.

## Pour le développeur

```powershell
dotnet test tests                                     # 10 tests, dont un sur le vrai GitHub
..\..\outils\construire.ps1 . -Version 1.0.0          # l'exe dans ..\..\sorties\everything\app
pwsh -File creer-icone.ps1 [-Apercu apercu.png]       # redessine icone.ico (une caisse à outils)
$env:EVERYTHING_DOSSIERS = "C:\essai"; .\Everything.exe   # essai : ne cherche et ne range que dans ce dossier
```

- `Boite.cs` : la liste des outils (nom, dépôt GitHub, nom de l'exe, noms sous lesquels on le trouve aussi), la
  recherche sur le disque (version lue dans l'exe), la lecture de la dernière publication sur GitHub, le téléchargement.
  Il ne connaît pas la fenêtre, d'où les tests. `LigneOutil.cs` : ce qu'affiche une ligne.
- Les logos des huit outils sont copiés dans `icones\`. Ils viennent de leurs dépôts respectifs.
- La fenêtre reprend les styles du « panneau avant » de Download Everything.

**Ajouter un outil à la famille** : une ligne dans `Boite.Outils`, son logo dans `icones\`. Il faut que son dépôt
`Abrupt69/<nom>` publie l'exe dans chaque release.

### Décisions

- **Un lanceur léger, pas un exe qui contient les quatre** (03/12/2026, demande de Dorian : « un launcher Everything,
  le logo une boîte à outils »). Les quatre exe pèsent ensemble plus de 700 Mo, car chacun embarque .NET, ffmpeg ou
  Ghostscript. Les mettre dans Everything aurait donné un exe énorme, figé sur les versions du jour. Everything pèse
  59 Mo, va chercher sur GitHub la dernière version de chaque outil, et la télécharge seulement si on en a besoin.
- **Téléchargement sûr** : dans un fichier `.partiel`, puis vérifié avant de remplacer l'ancien : la taille, et
  l'empreinte SHA-256 que GitHub publie pour chaque fichier de release. Un téléchargement coupé ou abîmé laisse l'ancienne
  version intacte. Un outil ouvert n'est pas remplacé : Everything demande de le fermer d'abord. Everything tutoie (1.0.1, demande de Dorian).
- **Sans GitHub, ça marche quand même** : les outils déjà présents s'ouvrent. Seules l'installation et les mises à jour
  attendent la connexion. GitHub est interrogé une fois par lancement, sans compte (60 questions par heure permises,
  Everything en pose 9).
- **Le logo** : une caisse à outils de métal (longue poignée, couvercle aux flancs en pente, fermoir ambre), dans le
  même dessin que les autres outils : carré graphite, blanc à angles vifs, un seul ambre.
- **Record et Transcribe Everything rejoignent la boîte** (1.1.0, 03/12/2026, demande de Dorian). On peut glisser
  des fichiers sur la ligne de Transcribe ; pas sur celle de Record, qui filme l'écran et n'ouvre aucun fichier.
- **Share Everything rejoint la boîte** (1.2.0, 03/12/2026). On peut glisser des fichiers sur sa ligne :
  Share s'ouvre avec eux déjà dans la liste à partager.
- **Detour Everything rejoint la boîte** (1.3.0, 03/12/2026). Une photo glissée sur sa ligne s'ouvre dedans.
- **Transcribe sait aussi lire les images et les PDF** (1.3.1) : sa ligne accepte des photos et des PDF glissés.
- **Nom** : l'exe s'appelle `Everything.exe`, comme le moteur de recherche de fichiers de voidtools. Ce dernier n'est pas
  installé sur ce PC. S'il l'était un jour, les deux se distinguent par leur icône.

## Licence

Le code d'Everything est sous **licence MIT** (voir `LICENSE`), libre et open source. Il n'embarque aucun outil tiers.
