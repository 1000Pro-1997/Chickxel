# Changes

Ceci est une traduction de CHANGELOG.md (original en anglais) avec les mêmes titres de version.

## v1.14.182 (2027-01-02)

### Raccourcis de taille du canevas et de transformation affichés sur le canevas
- Pendant que vous changez la taille du canevas ou transformez, des indications s'affichent en bas à gauche du canevas : glisser une poignée étire aussi le dessin, et la glisser avec le bouton droit change seulement la taille.
- Quand des pixels sont sélectionnés, les raccourcis pour redimensionner et pivoter s'affichent au même endroit : Ctrl+T pour la sélection et Alt+Shift+C pour la sélection dans toutes les frames. Les raccourcis modifiés s'affichent tels que vous les avez définis.

### D'autres façons d'ouvrir la taille du canevas
- De nouveaux boutons, **Taille du canevas** et **Transformer tout le calque**, se trouvent en bas de la barre d'outils de gauche. Ils n'apparaissent que si la fenêtre est assez haute.
- Vous pouvez aussi choisir **Taille du canevas…** dans le menu du clic droit de l'aperçu et des onglets de document.

### L'outil Zone s'appelle désormais Hitbox
- L'outil, la fenêtre et les menus s'appellent maintenant **Hitbox**. Le fonctionnement, vos raccourcis et les fichiers enregistrés ne changent pas.
- Le guide d'utilisation emploie aussi le nouveau nom, avec une nouvelle image d'une frame d'attaque.

## v1.14.181 (2027-01-02)

### Poser des os et animer en le demandant à l’IA
- Demandez dans le chat IA, par exemple « Pose des os à ce personnage et fais des animations de marche et de course », et l’IA pose des os dans un dessin de profil et crée des animations de repos, de marche et de course dans un nouveau document. Le dessin d’origine ne change pas.
- Avant de créer l’animation, l’IA peut voir les os et les images de l’animation, puis corriger les parties mal découpées et les articulations mal placées.
- Cette fonction est encore en cours d’amélioration ; son nom porte donc la mention bêta : **Édition > Poser des os et animer (bêta)…**

## v1.14.180 (2027-01-02)

### Poser des os sur un seul dessin de profil et le faire marcher et courir
- **Édition > Poser des os et animer…** trouve le corps, la queue, les bras, les jambes et les os dans un seul dessin de profil et crée le mouvement choisi (Repos, Marche ou Course) dans un nouveau document. Avec **Créer les trois** coché, il crée les trois dans un même document avec les tags `idle`, `walk` et `run`, prêts à essayer dans le Test de mouvement.
- Il reconnaît seul un personnage à quatre ou deux pattes et le côté vers lequel il regarde, et recopie la jambe proche, assombrie, quand la jambe éloignée n'est pas dessinée. Faites glisser les articulations ou peignez les parties pour corriger le résultat.
- Il déplace les pixels d'origine sans créer de nouvelles couleurs, et les pieds posés ne glissent pas. Les résultats de la vérification montrent glissements, pieds en l'air et coupures, ainsi que la vitesse à donner au personnage dans un jeu (px par seconde).

![Marche et course faites à partir d'un poussin de profil](https://1000pro-1997.github.io/Chickxel/assets/changelog/sprite-rig.gif)

### Mouvements intégrés et planches par direction à l'import de modèles 3D
- Le bouton **Mouvements** de la fenêtre d'import applique des mouvements intégrés comme la marche, la course et les attaques à un modèle au squelette humanoïde, même si ses os portent d'autres noms. Sans modèle, il commence avec le mannequin.
- **Directions** (1–16) rend le même mouvement sous plusieurs directions avec un tag par direction (`walk_down`, `walk_left` …), et la planche s'exporte avec une ligne par direction. Nouveau préréglage **Planche de marche en 8 directions, 64 px**.
- **Sur place** garde sur place les mouvements qui avancent, et **Nombre de frames fixe** répartit un cycle également sur ce nombre de frames, sans répéter la première à la fin.

![Marche du mannequin en 8 directions](https://1000pro-1997.github.io/Chickxel/assets/changelog/model-directions.gif)

### Le guide présente les nouveautés et liste les effets et pinceaux officiels de la boutique
- Le guide (site et F1) présente désormais Poser des os et animer, les mouvements 3D intégrés et les planches par direction, et liste les effets et pinceaux officiels de la boutique, avec de nouvelles images et animations.
- Le texte du guide affiche les mêmes icônes que les boutons de l'app, dans les mêmes couleurs, pour trouver facilement les boutons sans texte.

### Autres corrections et améliorations
- Les noms de boutons et de menus ont été revus dans de nombreuses langues.
- L'en-tête du panneau IA dans Atelier, Modèle 3D et VFX tient maintenant sur deux lignes, et le titre ne chevauche plus les sélecteurs d'IA et de modèle.
- Les commentaires du code de départ d'un nouveau script sont maintenant dans la langue de l'interface.
- La fenêtre d'état de l'IA ne repousse plus ses lignes du bas hors de vue avec quatre cartes de CLI ; seule la liste des cartes défile.
- Le message d'installation d'Antigravity ne répète plus le possessif devant le compte (« votre votre compte Google » et équivalents dans d'autres langues).

## v1.14.179 (2027-01-02)

### Google Antigravity dans la liste des IA (bêta)
- Choisissez **Antigravity (bêta)** dans la liste des IA pour dessiner et retoucher avec votre compte Google (gratuit ou avec un forfait comme Google AI Pro ou Ultra). Aucune clé d'API n'est nécessaire.
- Il utilise la CLI Antigravity (`agy`) installée sur votre ordinateur. Si elle n'y est pas encore, la fenêtre de chat vous aide à l'installer et à vous connecter.
- Choisissez le modèle (Gemini, Claude et d'autres proposés par votre compte) et l'effort. L'anneau en haut indique quelle part de la limite de votre forfait est utilisée.
- Il ne peut utiliser que les outils de Chickxel et, quand vous le demandez, la recherche web. Il ne peut ni toucher à vos fichiers ni exécuter de commandes, et vos propres réglages et votre historique Antigravity restent séparés.

### 20 nouveaux effets officiels dans la boutique
- La boutique en ligne propose 20 nouveaux effets de script officiels : Étoiles d'étourdissement, Zzz endormi, Émote surgissante, Aura de soin, Étincelle d'impact, Pouf de fumée, Poussière d'atterrissage, Lignes de vitesse, Bulle bouclier, Cercle magique, Âme qui s'envole, Enseigne néon, Tri de pixels, Flou de mouvement, Palette rétro, Cycle jour-nuit, Pointillés animés, Horloge de recharge, Lianes qui poussent et Les pieds dans l'eau.
- Chacun a ses propres réglages (position, taille, vitesse et couleurs transformables en dégradés) ainsi que son nom, sa description et ses réglages dans toutes les langues de l'application.
- Ils s'installent et fonctionnent aussi dans la version précédente.

![Des poussins avec des effets officiels de la boutique](https://1000pro-1997.github.io/Chickxel/assets/changelog/store-effects.gif)

### Les effets de script avec des tables de nombres sont plus rapides
- Les effets de script qui rangent des nombres dans des littéraux de tableau, comme une table de couleurs en haut (`const PALETTE = [0x1d2b53, …]`) ou `[x, y, -1]` dans `render`, passent désormais par le chemin rapide au lieu de l'interpréteur plus lent, avec le même résultat.
- Des effets comme Palette rétro, Émote surgissante et Étoiles d'étourdissement se dessinent 30 à 300 fois plus vite.

## v1.14.178 (2027-01-01)

### Faire glisser les calques imbriqués hors de leur groupe
- Faire glisser un calque sous la fin de son groupe, ou au-dessus, le sort du groupe ; en continuant, il sort d'autres niveaux.
- Faire glisser vers la gauche le sort toujours d'un niveau, et continue maintenant tant que le pointeur est hors du bloc de chaque parent.

![Faire glisser un calque hors de son groupe](https://1000pro-1997.github.io/Chickxel/assets/changelog/layer-drag-out.gif)

### Bouton **Modifier l'image** sous les captures du chat IA
- Les captures du canevas et les images terminées du chat IA ont maintenant un bouton **Modifier l'image** à côté d'Insérer l'image.
- Il ouvre l'image pour l'annoter : dessinez ou ajoutez des commentaires, puis demandez à l'IA de modifier ces parties (comme en cliquant sur l'image).

![Modifier une image terminée dans le chat IA](https://1000pro-1997.github.io/Chickxel/assets/changelog/chat-edit-image.gif)

### Guide F1 en indonésien, vietnamien et thaï, et guide mis à jour
- Le guide F1 et le guide du site existent maintenant aussi en indonésien, vietnamien et thaï.
- Pages nouvelles et mises à jour : chapitre VFX, régions, modes de fusion et masques d'écrêtage, récupération, fichiers Aseprite et PSD, timelapse, couleurs indexées, export par lot, le terminal et la CLI, et les jeux de pinceaux et de stylos de forme.
- F1 sur l'outil Région et dans le Gestionnaire de ressources ouvre la bonne page.

### Les pinceaux reçus apparaissent dans la liste
- Les pinceaux reçus de la boutique ne laissent plus la liste des pinceaux vide lorsqu'ils finissent de se charger après l'ouverture du panneau.

## v1.14.177 (2026-12-30)

### Utiliser Chickxel dans le terminal avec la commande `chickxel`
- Après un premier lancement de Chickxel, la commande `chickxel` fonctionne dans les nouveaux terminaux (PowerShell, cmd, terminaux macOS et Linux), y compris pour l'application téléchargée en ZIP.
- Taper simplement `chickxel` ouvre l'écran du terminal : le poussin et le logo, les commandes pour démarrer, des liens vers le site, Discord, GitHub et la boutique de ressources, et une zone de saisie en bas.
- `/export` et `/pixelate` demandent le fichier et le format étape par étape. `/help` affiche toutes les commandes par groupes, et `/help call` l'utilisation complète d'une commande.
- Les textes suivent la langue choisie dans Chickxel.

![L'écran d'accueil de Chickxel dans un terminal](https://1000pro-1997.github.io/Chickxel/assets/changelog/terminal-home.png)

### Voir et modifier projets et VFX sans la fenêtre
- `chickxel call <fichier> <outil>` lance n'importe lequel des 87 outils d'édition du chat IA et de MCP sans la fenêtre : dessin et remplissage, calques et images, effets, tilemaps, préréglages et émetteurs VFX. Les modifications sont enregistrées.
- `chickxel batch` lance plusieurs outils dans l'ordre et enregistre une seule fois ; si l'un échoue, rien n'est enregistré. `chickxel view` dessine une image, les images d'animation ou un aperçu VFX dans le terminal avec des blocs.
- Des agents IA comme Claude Code ou Codex peuvent voir l'état actuel et le modifier sans ouvrir Chickxel. `chickxel tools` liste les outils et leurs arguments, et `--json` donne les résultats en JSON.
- Les cibles sont des projets .chickxel, des images comme PNG (enregistrées à côté en .chickxel), des fichiers JSON de VFX et vos VFX (`vfx:<nom>`, listés par `chickxel vfx-list`). `chickxel new` crée un projet vide.

## v1.14.176 (2026-12-28)

### VFX : créez des effets de particules pour les moteurs de jeu
- La nouvelle page **VFX** de l'onglet Atelier (juste après Effets) crée des effets de jeu (explosions, impacts, coups d'épée, feu, soins, auras, météo …) à partir d'émetteurs, comme les systèmes de particules de Unity et de Godot, et les joue en direct pendant que vous modifiez les valeurs.
- Chaque émetteur a son émission (taux, rafales, délai), sa durée de vie, sa forme d'apparition, sa direction et sa vitesse, la gravité et d'autres forces, le frottement, le bruit, la rotation, la taille et la couleur au fil de la vie, une image de particule (formes intégrées, calque actuel, images du document ou PNG, avec animation d'images), une lueur additive, des traînées et des sous-émetteurs.
- **Exporter** écrit des assets natifs du moteur : un prefab Unity avec un Particle System par émetteur, une scène Godot 4 avec des nœuds GPUParticles2D, ou une feuille de sprites précalculée. Réexporter conserve les références des fichiers.
- 30 effets par défaut (explosion, étincelles d'impact, feu, soin, pluie, neige …) sont intégrés comme VFX reçus dans la liste des VFX, le volet VFX de l'onglet Animation et le Gestionnaire d'assets. En modifier un enregistre votre propre copie ; **Restaurer les VFX par défaut** dans le Gestionnaire d'assets ramène ceux qui ont été supprimés. Un panneau IA construit et ajuste aussi les effets en regardant l'aperçu.
- Les VFX sont des assets : ils apparaissent dans le Gestionnaire d'assets et peuvent être partagés sous forme de fichiers ou publiés sur la boutique en ligne.
- Ouvrir un VFX depuis le Gestionnaire d'assets ou l'onglet Animation vous amène à cette page. Détacher l'onglet Atelier dans sa propre fenêtre emporte la page VFX, avec son propre bouton IA.

![La page VFX de l'onglet Atelier](https://1000pro-1997.github.io/Chickxel/assets/changelog/vfx-page.png)

### Traînées, effets de mouvement et images rémanentes
- Les nouveaux émetteurs **Ruban** dessinent le chemin parcouru par l'effet (coups d'épée, traînées de ruée) ; **Taux par distance** émet à mesure que l'effet se déplace (poussière de course, étincelles de pas) ; l'image **Acteur (image rémanente)** crée des images rémanentes de l'objet auquel l'effet est attaché.
- L'aperçu des VFX peut déplacer l'effet le long d'un trajet de coup, de ruée, de cercle ou de marche pour montrer ces effets sans faire glisser ; les VFX par défaut Traînée d'épée, Image rémanente de ruée, Poussière de course, Traînée magique et Étincelles de pas s'ouvrent avec leur trajet.
- Le personnage de l'aperçu est désormais le poussin par défaut de Chickxel Village : il marche en bougeant les pattes et regarde dans le sens du déplacement, et pendant un coup il tient une arme à la main (épée courte, épée longue, katana, hache, lance ou bâton magique) avec la traînée à la pointe de la lame. Les images rémanentes copient le poussin. Un réglage de vitesse (0,25–3×) ralentit ou accélère la marche, le coup, la ruée et le cercle ; les deux sont enregistrés avec l'effet.

### Onglet Animation : ajoutez des VFX aux objets
- Le volet d'effets de l'onglet Animation liste vos VFX : déposez-en un sur un objet pour l'ajouter comme effet qui suit l'objet (avec un point d'attache, une plage d'images et devant/derrière), ou maintenez Alt ou déposez-le sur une ligne de la hiérarchie pour ajouter un objet VFX enfant avec ses propres clés.
- Le volet ne liste plus que des VFX ; l'effet Traînée de coup a disparu. Utilisez à la place le VFX Traînée d'épée (il s'attache par défaut à la pointe de l'arme). Les traînées de coup des fichiers d'animation existants sont abandonnées à l'ouverture.
- Les VFX d'une animation sont exportés avec elle : dessinés dans les GIF, APNG, PNG d'images et MP4, et envoyés vers Unity et Godot comme le décrivent les deux sections suivantes.

![Une animation d'attaque avec VFX jouée dans l'onglet Animation](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx.gif)

### Unity : les VFX tournent dans le jeu exactement comme dans Chickxel
- Exporter l'animation vers Unity a un nouveau mode VFX par défaut, Runtime Chickxel : la simulation de particules de Chickxel tourne dans Unity et dessine le VFX à partir du mouvement réel de l'objet, si bien qu'un VFX en mouvement a le même aspect dans Unity que dans Chickxel. Les VFX de traînée et de ruban restent des traînées, avec les mêmes pixels.
- Chickxel place une fois le runtime (ChickxelVfxRuntime.dll et le script ChickxelVfx) dans le projet Unity, sous Assets/Chickxel/VfxRuntime, et écrit un fichier d'effet (.bytes) par VFX. Dans le prefab, chaque VFX est un nœud ChickxelVfx sous son objet ; les clips d'animation le démarrent et activent ou coupent l'émission.
- Comme il suit le mouvement réel, un VFX réagit aussi quand votre jeu déplace, tourne ou met à l'échelle l'objet, et pas seulement pendant le clip exporté.
- Les émetteurs d'images rémanentes fonctionnent aussi ; ils lisent le sprite du propriétaire, Chickxel active donc Read/Write pour l'atlas qu'il écrit.
- Images en pixels et Particules du moteur restent disponibles dans la liste VFX de la ligne d'export. Godot n'a pas encore de runtime et reçoit des images en pixels.

![La même animation dans Unity avec le Runtime Chickxel](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity.gif)

![La même animation dans Unity pendant que le code du jeu déplace le personnage](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity-move.gif)

### Godot et Unity : VFX en images de pixels, et exports plus proches de l'onglet Animation
- Les VFX peuvent être envoyés vers Unity et Godot en images de pixels : chaque VFX est précalculé exactement comme l'onglet Animation le dessine, un sprite par image de la scène, si bien que les traînées en pixels restent pixelisées et que des effets comme les pics de glace s'affichent aussi quand vous parcourez la fenêtre Animation de Unity ou l'éditeur Godot. Godot l'obtient par défaut ; dans Unity, choisissez « Images en pixels » dans la liste VFX de la fenêtre d'export à la place du Runtime Chickxel par défaut. « Particules du moteur » garde l'ancien export en système de particules (modifiable dans le moteur, mais d'aspect différent).
- Les objets rapprochés de la caméra (Position Z) sont dessinés devant dans Unity et Godot aussi, comme dans l'onglet Animation : une épée et sa traînée ne se cachent plus derrière le corps. Dans Godot, l'ordre suit également Z quand il change pendant une animation.
- Un tag d'image, une position ou une autre valeur qui reste identique tout au long d'une animation mais diffère ailleurs est désormais conservé dans cette animation : le moteur n'affiche plus l'image d'épée de la première animation ni une valeur restée de l'animation précédente.
- Les traînées en ruban ne laissent plus de point rond à la pointe quand l'arme ralentit. Dans Godot, elles s'affinent et s'estompent aussi avec l'âge comme dans Chickxel et n'ont plus une image de retard.
- Les temps des clés des clips Unity sont écrits exactement : se placer sur une image dans la fenêtre Animation affiche le sprite de cette image et non, parfois, le précédent.

![La même animation dans Godot 4 avec des VFX en images de pixels](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-godot.gif)

### Voyez les VFX tels que Unity ou Godot les affichent
- Un nouveau sélecteur Chickxel / Unity / Godot en haut de l'aperçu des VFX et de l'onglet Animation montre les effets tels que l'effet exporté apparaît dans ce moteur. Les deux onglets partagent le réglage ; les exports et les feuilles de sprites ne sont pas concernés.
- Rendu Unity : les traînées en ruban s'affinent sur leur longueur et non avec l'âge, la fusion se fait en couleur linéaire comme dans un projet URP (les parties translucides paraissent plus claires), les formes larges orientées dans une direction s'étalent comme le système de particules exporté, et l'onglet Animation garde l'ordre de dessin de la première image.
- Rendu Godot : l'émission par distance disparaît dans les exports de VFX (ou devient un taux constant dans les exports d'animation), les traînées de particules remplacent l'image de particule, et le frottement et la vitesse vers l'extérieur se comportent comme dans la scène exportée.
- Les deux rendus de moteur masquent les émetteurs d'images rémanentes (les moteurs n'ont pas cette fonction) et affichent une rafale à l'image où elle est prévue, y compris au temps 0. Les particules utilisent toujours des nombres aléatoires différents dans chaque moteur : seuls le style, le rythme et les formes correspondent.

### Aperçu fluide du moteur dans Exporter l'animation
- Pour les exports Unity et Godot, l'aperçu de la fenêtre Exporter l'animation joue désormais comme le moteur : les sprites se déplacent, tournent et changent d'échelle entre les cases de pixels à 50 images par seconde au lieu de sauter d'un pixel entier à la fois.
- Les exports GIF, PNG et feuille de sprites affichent toujours en aperçu exactement les images écrites dans le fichier.

### L'export de VFX écrit aussi la version pixel et fonctionne tout de suite
- Exporter un VFX vers Unity ou Godot écrit désormais aussi la **version pixel** par défaut : l'effet précalculé en images de pixels comme l'aperçu, sous forme de feuille de sprites découpée avec une animation et un objet prêt à placer (un prefab Unity avec SpriteRenderer et Animator, ou une scène Godot AnimatedSprite2D). Ses fichiers se terminent par `_pixelart`.
- Désactivez-la avec **Exporter aussi la version pixel** dans la fenêtre d'export, où vous réglez aussi sa cadence. Les fichiers de particules sont écrits comme avant.
- À la première utilisation, le dossier d'export est prérempli : Assets/VFX de votre projet Unity le plus récent, le dossier vfx de votre projet Godot le plus récent, ou Documents/Chickxel/VFX. Un dossier manquant est maintenant signalé par un avertissement.
- Changer de cible d'export ne conserve plus parfois la liste de fichiers de la cible précédente.

### Marqueurs d'événement et de son dans l'onglet Animation
- La timeline a une ligne d'événements en haut. Double-cliquez sur un endroit vide, utilisez le menu clic droit ou le bouton drapeau de la barre de lecture pour ajouter un marqueur ; faites glisser les marqueurs comme des clés, et sélectionnez-en plusieurs pour les copier, les coller ou les supprimer (annulable).
- L'inspecteur règle le nom du marqueur sélectionné, sa valeur (texte, entier ou décimal), son type (événement ou son) et son fichier son (WAV, OGG ou MP3).
- Pendant la lecture, les marqueurs s'allument au passage de la tête de lecture et les marqueurs de son jouent leur son. Le bouton haut-parleur de la barre de lecture coupe le son (formats audibles : WAV sous Windows, WAV et MP3 sous macOS, WAV et OGG sous Linux).
- L'export vers Unity écrit les Animation Events du clip et un script récepteur `{name}Events.cs` sur le prefab (il signale chaque nom et chaque valeur via EventFired et onEvent, et joue les marqueurs de son avec un AudioSource). Les fichiers son sont copiés dans le dossier d'export.
- L'export vers Godot fait émettre au nœud racine de la scène le signal `anim_event(event_name, value)`, et les marqueurs de son sont joués par une piste audio AudioStreamPlayer. Les exports GIF, APNG, PNG et MP4 ne contiennent ni marqueurs ni son.

![Marqueurs d'événement et de son sur la timeline de l'onglet Animation](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-events.png)

### Animation : rouvrez les animations Unity et Godot
- **Ouvrir un fichier de moteur** dans l'onglet Animation ouvre l'animation d'un prefab, d'un clip ou d'un contrôleur Unity, ou d'une scène Godot 4 (.tscn), comme nouvelle animation. Double-cliquer sur le fichier dans le navigateur de fichiers ou le déposer fonctionne aussi.
- Sont repris l'arborescence des objets, les clés de position, de rotation, d'échelle, d'activation et d'opacité, les changements de sprite et les animations multiples. La forme entre les clés devient l'interpolation correspondante, ou une courbe ajustée à la main quand il n'y en a pas.
- Les Animation Events des clips et les pistes de méthode et audio de Godot arrivent comme marqueurs d'événement et de son. Les fichiers exportés depuis Chickxel retrouvent leurs noms de marqueur, leurs valeurs et leurs fichiers son ; les événements créés dans le moteur apportent leur nom de fonction et un argument.
- Fonctionne pour les fichiers exportés depuis Chickxel et pour les prefabs et scènes 2D créés dans le moteur. Les fichiers d'origine ne sont pas modifiés ; enregistrer crée un fichier d'animation Chickxel.
- Ce qui ne peut pas être repris, comme les particules, le skinning par os, la teinte des sprites et les valeurs de script, est ignoré et listé une fois. Les VFX exportés en images de pixels reviennent comme un simple objet qui change d'image.

### Animation : bouton d'enregistrement
- La barre de lecture a un bouton rouge **Enregistrement**, activé à l'ouverture de l'onglet. Tant qu'il est activé, déplacer, tourner ou mettre à l'échelle un objet sur la scène ou dans l'inspecteur crée une clé à l'image actuelle, comme avant.
- Désactivez-le pour préparer la pose de départ sans créer de clés : les valeurs sans clé changent leur valeur de départ, et les valeurs qui ont déjà des clés décalent toute leur animation d'autant.

### Volet d'import de l'onglet Animation : onglet Récents et onglets à icônes
- Les boutons au-dessus du volet d'import sont maintenant des onglets à icône seule : Fichiers, Animations, Documents ouverts et le nouveau Récents. Survolez un onglet pour voir son nom et ce qu'il fait.
- Récents liste les images et documents que vous avez ajoutés dans l'onglet Animation et les fichiers d'animation que vous y avez ouverts ou enregistrés, suivis des fichiers ouverts récemment dans l'écran Dessin.
- Dans Récents, double-cliquez sur un fichier pour l'ouvrir, ou faites-le glisser sur la scène ou appuyez sur Ajouter pour l'ajouter comme objet.

![L'onglet Récents du volet d'import de l'onglet Animation](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-import-recent.png)

### Envois vers la galerie depuis l'onglet Animation : GIF fluide et fichier d'animation
- L'envoi vers la galerie depuis l'onglet Animation commence désormais par un GIF de toutes les images, dessiné de façon fluide entre les clés jusqu'à 50 images par seconde. Les longues animations utilisent moins d'images par seconde pour que tout tienne dans la limite d'images de la galerie.
- **Partager aussi le fichier d'animation modifiable (.chickxel-anim)** envoie le fichier d'animation, avec toutes ses animations, à la place d'un fichier de dessin. Les chemins de dossiers de cet ordinateur sont retirés.
- La page de l'image sur chickxel.com propose l'image (PNG/GIF) et le fichier d'animation en téléchargements séparés. Le fichier d'animation a sa propre icône et une note indiquant qu'il s'ouvre dans l'onglet Animation de Chickxel.

### VFX dans la boutique : aperçus animés, publication avec le bouton de la boutique
- Publier un VFX crée désormais un aperçu animé : l'effet est joué une fois (ou une boucle), avec le poussin d'aperçu quand l'effet a un mouvement d'aperçu ou une image rémanente (comme sur la page VFX), cadré pour que tout l'effet soit visible. Les VFX intégrés passent en version 1.0.3 avec ces aperçus.
- Dans l'onglet Atelier (y compris sa page VFX), le bouton de la boutique à côté de votre compte publie ce sur quoi vous travaillez (le VFX, l'effet, la forme de pinceau ou le pinceau), comme le bouton de publication de cet écran. Son infobulle indique ce qu'il va envoyer.
- Dans les onglets d'outils sans rien à publier (Pixel to 3D, Modèle 3D, Pixelate), et quand l'élément actuel ne peut pas être publié, le bouton est désactivé.

### Ouvrez les fichiers Aseprite (.aseprite, .ase)
- Import Aseprite (.aseprite, .ase) : ouvrir un document Aseprite depuis Ouvrir, par glisser-déposer ou depuis le navigateur de fichiers crée un nouveau document qui conserve les calques et les groupes, les durées d'image, les cels liés, les tags (nom, plage, direction, couleur), la visibilité, les verrous, l'opacité et les cels qui dépassent du canevas. Le fichier d'origine reste intact ; enregistrer écrit un nouveau fichier .chickxel.
- Les 19 modes de fusion de calque sont tous conservés, ainsi que le mode de fusion et l'opacité des groupes.
- Les documents indexés s'ouvrent comme documents indexés, la palette du document correspondant case pour case à la palette du fichier. La palette d'un document RGBA devient la palette du document (une liste de couleurs). Les documents en niveaux de gris sont convertis en RGBA, et les calques de tilemap sont aplatis en pixels.
- Les slices deviennent des zones (hitbox) : nom, couleur, position et taille par image, centre 9-slice, pivot et données utilisateur. L'export JSON au format Aseprite écrit les mêmes slices que l'original. Les données utilisateur des calques et des tags sont conservées aussi.
- Tout ce qui n'a pas pu être importé tel quel (z-index des cels, calques de référence, pixels semi-transparents des documents indexés, données utilisateur attachées au document ou aux cels, etc.) est listé une fois juste après l'ouverture.
- Les fichiers Aseprite apparaissent dans le navigateur de fichiers avec une miniature de la première image (modes de fusion compris), et Détails affiche leur taille et leur nombre d'images. En déposer un sur le canevas ajoute l'image aplatie comme calque.

![Un fichier Aseprite ouvert avec ses calques et ses tags](https://1000pro-1997.github.io/Chickxel/assets/changelog/aseprite-open.png)

### Ouvrez les documents Photoshop (PSD)
- Fichier > Ouvrir, le dépôt sur la fenêtre et le navigateur de fichiers ouvrent désormais les fichiers .psd et .psb comme nouveau document qui conserve les calques. Les groupes deviennent des calques avec enfants, et les noms de calque, la visibilité, l'opacité et le dessin hors du canevas sont repris tels quels.
- Les modes de fusion (18 d'entre eux, comme Produit, Superposition et Incrustation) deviennent des modes de fusion de calque, les masques d'écrêtage deviennent « Écrêter sur le calque du dessous », et les masques de calque deviennent des calques de masque juste au-dessus du calque qu'ils masquent (masques de groupe, densité de masque et masques désactivés compris). Les modes de fusion que Chickxel n'a pas sont remplacés par le plus proche, et les calques concernés sont listés.
- Les calques de texte, d'objet dynamique et de remplissage sont importés sous forme des pixels stockés dans le fichier, et les calques de réglage sont ignorés. Tout ce qui ne peut pas être repris tel quel, comme les styles de calque et le contour progressif des masques, est listé une fois après l'ouverture.
- Les documents RVB, en niveaux de gris, indexés et bitmap sont lus tels quels, les couches 16 et 32 bits sont réduites à 8 bits, et CMJN et Lab sont convertis en couleurs proches sans profil de couleur.
- Les grands documents affichent leur progression pendant l'ouverture et peuvent être annulés. Un côté du canevas peut atteindre 16384 pixels.
- Le PSD d'origine n'est jamais modifié. L'enregistrement demande où placer le fichier .chickxel.
- Le navigateur de fichiers affiche les miniatures des PSD, et déposer un PSD sur le canevas ajoute l'image aplatie comme calque.

![Un document Photoshop ouvert avec ses calques](https://1000pro-1997.github.io/Chickxel/assets/changelog/psd-open.png)

### Modes de fusion de calque, écrêtage et calques de masque
- Modes de fusion de calque : Produit, Superposition, Incrustation, Obscurcir, Éclaircir, Densité couleur -, Densité couleur +, Lumière crue, Lumière tamisée, Différence, Exclusion, Addition, Soustraction, Division, Teinte, Saturation, Couleur et Luminosité. Choisissez-en un dans la fenêtre « Fusion et opacité… » (clic droit sur un nom de calque dans la timeline) et le canevas se met à jour pendant votre choix. Un calque avec enfants fusionne toute son arborescence d'un coup.
- Écrêter sur le calque du dessous : n'affiche un calque que là où le calque juste en dessous est dessiné (clic droit sur un nom de calque, ou Frame·Calque > Fusion, écrêtage, masque). Des calques écrêtés consécutifs partagent la même base.
- Calques de masque : « Ajouter un masque » crée un calque de masque au-dessus du calque sélectionné ; gommez pour masquer, dessinez pour révéler. N'importe quel calque peut aussi devenir un masque avec « Utiliser comme calque de masque », et l'opacité du masque est sa force.
- Les lignes de calque affichent des repères de fusion, d'écrêtage et de masque ainsi que le nom du mode de fusion.
- Les outils d'IA peuvent lire et modifier le mode de fusion, l'écrêtage et le rôle de masque d'un calque (`get_document`, `set_layer`).
- La fenêtre « Opacité… » des calques devient « Fusion et opacité… » et prévisualise les changements sur le canevas pendant vos réglages (Annuler les rétablit).
- Les documents qui utilisent des modes de fusion, l'écrêtage ou des masques sont enregistrés avec une version de fichier plus récente et ne s'ouvrent pas dans les versions antérieures de Chickxel (les documents qui ne les utilisent pas ne sont pas concernés).

![La fenêtre Fusion et opacité avec la liste des modes de fusion](https://1000pro-1997.github.io/Chickxel/assets/changelog/blend-modes.png)

### Mode couleurs indexées : modifiez une couleur de la palette et le dessin suit
- Édition > Mode de couleur peut passer un document en couleurs indexées. Le dessin n'est stocké que dans la palette du document (jusqu'à 256 couleurs), et dessiner avec une autre couleur donne la couleur de palette la plus proche.
- Double-cliquez sur une case de la palette du document en haut du panneau de couleurs pour changer sa couleur ; tout ce qui a été dessiné avec elle change sur tous les calques et toutes les images en une seule étape d'annulation. Faites glisser les cases pour les réordonner.
- À la conversion, choisissez la palette parmi les couleurs du dessin, un nombre de couleurs réduit ou l'une de vos palettes de l'app, avec un tramage facultatif.
- La palette du document est enregistrée dans le fichier et peut être copiée vers et depuis les palettes de l'app.

![La palette du document d'un document en couleurs indexées](https://1000pro-1997.github.io/Chickxel/assets/changelog/indexed-color.png)

### Nettoyage de la palette
- Voyez combien de pixels utilisent chaque couleur, puis retirez les couleurs inutilisées, fusionnez les couleurs proches ou triez par teinte (Édition > Mode de couleur > Nettoyer la palette…).

### Export PNG indexé et import de PNG à palette
- Les documents indexés exportent les feuilles et les PNG d'images en PNG indexé (à palette) sur 1, 2, 4 ou 8 bits, avec des numéros de case identiques à ceux de la palette du document. Vous pouvez le désactiver dans la fenêtre d'export.
- L'export GIF utilise la palette du document comme palette globale.
- Ouvrir un PNG à palette crée un document indexé avec cette palette.

### Hitbox et points d'action (zones)
- Les documents de dessin peuvent désormais contenir des zones nommées : des boîtes à utiliser comme hitbox, et des points à utiliser comme points d'action, par exemple la bouche d'un canon ou la position d'une main. Avec le nouvel outil Zone, faites glisser dans un espace vide du canevas pour en créer une, faites-la glisser pour la déplacer, et faites glisser un coin pour la redimensionner (aimantation aux pixels ; les zones peuvent se trouver hors du canevas).
- La forme d'une zone se règle par image avec des clés. Une clé vaut de son image jusqu'à la clé suivante, et « Aucune à partir de cette frame » permet à une hitbox de n'exister que sur les images d'attaque. Les zones suivent quand vous ajoutez, déplacez ou dupliquez des images, et quand vous redimensionnez, retournez ou faites pivoter le canevas.
- Frame·Calque > Zones (hitbox, points d'action)… ouvre une fenêtre pour modifier le nom, le type, la couleur, les données utilisateur et les coordonnées, plus un centre 9-slice et un pivot facultatifs. La timeline marque les images qui portent une clé pour la zone sélectionnée. Affichage > Afficher les zones active ou désactive leur affichage.
- Les zones, les tags et les calques peuvent porter des données utilisateur (texte libre que le code de votre jeu peut lire).
- Export : `meta.slices` et `data` des tags et calques dans le JSON au format Aseprite, objets BoxCollider2D en trigger (déplacés et activés ou désactivés à chaque image par les clips) et objets point dans les prefabs Unity, et nœuds Area2D, CollisionShape2D et Marker2D qui suivent l'image affichée dans les scènes Godot.

![Une hitbox et un point d'action sur le canevas avec la fenêtre Zones](https://1000pro-1997.github.io/Chickxel/assets/changelog/regions.png)

### Exportez les tilemaps vers Tiled, Unity et Godot
- Fichier > Exporter a un nouveau choix de moteur, Tiled. Les calques de tilemap sont écrits sous forme de carte JSON Tiled (.tmj) avec ses tilesets (.tsj + PNG de feuille de tuiles).
- Avec Unity ou Godot sélectionné, vous pouvez activer « Exporter aussi les tilemaps ». Unity reçoit les sprites de la feuille de tuiles, des assets de tuile et un prefab avec une Grid et des Tilemaps ; Godot (4.3 ou plus récent) reçoit une ressource TileSet et une scène avec des nœuds TileMapLayer.
- Les retournements et la rotation, les grandes tuiles, les tuiles animées, les étages libres, les tilesets multiples et les étages masqués ou translucides sont repris : la carte a le même aspect dans le moteur que dans Chickxel.
- La marge entre tuiles et l'extrusion des bords de la feuille de tuiles évitent que des jointures apparaissent entre les tuiles dans le moteur.
- « Exporter le tileset… » dans le gestionnaire de tilesets exporte seulement un tileset, sans carte.
- Exporter à nouveau conserve les guid et les références Unity.
- Les règles d'auto-tile et les formes de collision ne sont pas exportées (la carte contient les tuiles obtenues).

![Les options d'export de tilemap dans la fenêtre Exporter](https://1000pro-1997.github.io/Chickxel/assets/changelog/tilemap-export.png)

### Export et conversion en ligne de commande
- Exportez sans ouvrir de fenêtre, depuis un terminal, un fichier batch ou une CI : `Chickxel export <file|folder>…`. Sans format, la commande produit la liste d'export enregistrée dans chaque projet (même résultat qu'un export dans l'app, y compris les fichiers de tilemap Tiled, Unity et Godot pour les lignes dont l'export de tilemap est activé) ; avec `--format` (sheet, png, jpg, tga, bmp, atlas, frames, gif, apng, json, unity, godot, godot-scene, mp4), elle écrit ce seul format dans le dossier `--out`. `--scale`, `--tag`, `--frames`, `--recursive`, `--on-save`, `--dry-run`, `--quiet`, `--json` et `--log` sont disponibles, et les documents d'animation (.chickxel-anim) sont acceptés aussi.
- `Chickxel pixelate <image|folder>… --preset <name|file>` convertit un dossier d'images avec un préréglage Pixelate (PNG ou .chickxel). `--list-presets` affiche les noms et `--export-preset` écrit un préréglage dans un fichier pour l'utiliser sur un autre ordinateur. Les préréglages à optimisation automatique avec limite de temps peuvent donner des résultats légèrement différents d'une exécution à l'autre (`--list-presets` les signale) ; mettez `"Seconds"` à 0 dans le fichier de préréglage quand il vous faut le même résultat à chaque fois.
- Les codes de sortie sont 0 (réussite), 1 (un élément a échoué ou a été ignoré) et 2 (mauvaise utilisation). Les lignes dont l'emplacement d'export enregistré pointe hors du dossier du projet ne sont écrites qu'avec `--allow-outside`. `Chickxel --help` explique comment lancer la commande depuis chaque shell.

### Exporter un dossier par lot
- Fichier > Exporter un dossier par lot… : trouve les projets d'un dossier (et, au choix, de ses sous-dossiers) et produit en une fois leurs listes d'export enregistrées. Chaque fichier indique son nombre de lignes d'export ; choisissez ceux que vous voulez et lancez, avec barre de progression, annulation, résumé du résultat et liste des échecs.

![La fenêtre Exporter un dossier par lot](https://1000pro-1997.github.io/Chickxel/assets/changelog/batch-export.png)

### Timelapse du dessin
- Enregistrez votre processus de dessin et exportez-le en GIF, APNG ou MP4 (**Fichier > Exporter le timelapse…**). Quand l'enregistrement est activé, une capture de l'image en cours d'édition est conservée à chaque modification du document, et les actions annulées n'apparaissent pas dans la vidéo.
- Dans la fenêtre d'export, réglez la durée totale (secondes) ou un temps par image (ms), l'échelle, la durée de maintien de la dernière image et l'arrière-plan (transparent ou une couleur), et vérifiez le résultat dans l'aperçu. Le MP4 nécessite ffmpeg.
- L'enregistrement est stocké dans le fichier de projet (.chickxel) — jusqu'à 4 000 captures et 16 MB ; au-delà, il est éclairci régulièrement. Il n'est pas inclus dans le fichier modifiable envoyé vers la galerie.
- L'enregistrement est désactivé par défaut, car il alourdit les fichiers de projet. Activez-le pour un document dans la fenêtre d'export (où vous pouvez aussi effacer son enregistrement), ou pour tous les nouveaux documents dans **Préférences > Général > Timelapse**.

![La fenêtre Exporter le timelapse](https://1000pro-1997.github.io/Chickxel/assets/changelog/timelapse.png)

### Les documents jamais enregistrés sont gardés en copies de récupération
- Les nouveaux documents que vous n'avez pas encore enregistrés, et les images importées pas encore enregistrées en .chickxel, sont désormais sauvegardés à part dans le dossier des réglages de l'app dès que l'édition marque une pause. Si l'app se ferme de façon inattendue (plantage, arrêt forcé, coupure de courant), le démarrage suivant propose de restaurer les documents qui étaient ouverts.
- Les documents que vous fermez sans enregistrer sont gardés aussi, pendant 7 jours par défaut. Restaurez-les ou supprimez-les dans Fichier > Afficher les copies de récupération….
- Les documents restaurés s'ouvrent comme de nouveaux documents jamais enregistrés : aucun fichier n'est écrasé tant que vous n'avez pas choisi où enregistrer.
- Désactivez la fonction ou changez la durée de conservation dans Préférences > Général > Récupération (activée par défaut).
- Quand une erreur force l'app à quitter, les documents modifiés qu'elle sauvegarde à ce moment apparaissent maintenant dans la même fenêtre au démarrage suivant.

![La fenêtre des copies de récupération](https://1000pro-1997.github.io/Chickxel/assets/changelog/recovery.png)

### Stylo à formes : choisissez plusieurs formes, puis au hasard ou dans l'ordre
- Les vignettes de formes commencent par une vignette de mélange pour toutes les formes, sélectionnée par défaut. Cliquez sur une forme pour n'utiliser que celle-là, ou Ctrl+clic (⌘ sur Mac) pour en choisir plusieurs, même non voisines.
- **Ordre** (Aléatoire ou Dans l'ordre) décide désormais seulement comment le tampon suivant est choisi parmi les formes retenues. C'est un réglage unique du stylo à formes, qui fonctionne aussi avec les jeux reçus ; l'ancien ordre « Sélectionnée » a disparu.

### Chat IA : une seule conversation pour toutes les IA, nouveau sélecteur de modèle
- L'IA et le modèle se choisissent maintenant dans un seul sélecteur : recherchez dans tous les modèles, choisissez une IA à gauche et son modèle à droite, et réglez l'**Effort** de réflexion (Claude et Codex) avec le curseur du bas.
- Le bouton du sélecteur affiche l'IA, le modèle et l'effort (par ex. « Claude Opus 4.8 Moyen »), et un anneau à côté se remplit selon la part du contexte de la conversation utilisée. Survolez-le pour voir le nombre de tokens et vos limites d'utilisation sur 5 heures et sur la semaine (Claude et Codex).
- Changer d'IA en cours de discussion conserve la même conversation. La nouvelle IA reçoit un récapitulatif de ce qu'elle n'a pas encore vu, et revenir à la précédente reprend la session propre à cette IA.
- Les IA auxquelles vous n'êtes pas connecté affichent dans le sélecteur un bouton **Se connecter** (ou Installer / Connecter) à la place des modèles.
- Les discussions passées de toutes les IA sont dans une seule liste, qui indique quelle IA et quel modèle ont répondu en dernier. Les discussions existantes sont fusionnées automatiquement.
- Les panneaux IA des onglets d'outils (Atelier, Modèle 3D, VFX …) utilisent le même sélecteur.
- Ces panneaux IA s'ouvrent désormais au départ. Si vous en fermez un, il reste fermé à la prochaine ouverture de cet outil jusqu'à ce que vous le rouvriez.

![Le sélecteur d'IA et de modèle dans le chat IA](https://1000pro-1997.github.io/Chickxel/assets/changelog/ai-model-picker.png)

### L'IA range les variantes d'un même type dans des skins
- Quand l'IA crée un ensemble d'éléments d'un même type qui partagent les mêmes images, par exemple cinq cultures avec quatre stades de croissance chacune, elle dessine les stades une fois comme images et place chaque variante dans son propre skin : la timeline ne s'allonge plus à chaque variante.
- Nouvel exemple de demande dans l'aide du chat IA : des sprites de croissance pour cinq cultures, avec les stades en images et un skin par culture.

### Le Gestionnaire d'assets tient en un seul écran, les mises à jour sont vérifiées une fois par jour
- Les onglets Installés, Boutique et Mises à jour du Gestionnaire d'assets sont réunis en un seul écran. Parcourez la boutique sur le site web avec Parcourir la boutique dans la barre d'outils ; Ouvrir dans Chickxel sur le site ouvre une fenêtre avec ce seul paquet, où vous voyez son aperçu et ses détails et pouvez l'installer. Après l'installation, l'asset est sélectionné dans le Gestionnaire d'assets.
- Les assets qui ont une version plus récente l'indiquent dans leur ligne et ont un bouton de mise à jour dans les détails. La barre au-dessus de la liste les installe tous d'un coup avec Tout mettre à jour (avec progression et annulation) et ignore les assets que vous avez modifiés après les avoir reçus.
- Activez Mise à jour automatique (désactivée par défaut) pour installer, après la vérification quotidienne, les nouvelles versions des assets que vous n'avez pas modifiés ; vous êtes informé de ce qui a été mis à jour.
- Les mises à jour sont vérifiées automatiquement au plus une fois par jour (au démarrage, à l'ouverture du Gestionnaire d'assets, et dans l'onglet Atelier et l'Effect Maker). Appuyez sur Rechercher des mises à jour pour vérifier tout de suite. S'il n'y a rien de nouveau, une vérification ne prend qu'une seule requête.
- Les assets installés qui sont sur la boutique en ligne (reçus, intégrés ou publiés par vous) ont un bouton **Voir sur le site web** qui ouvre leur page sur chickxel.com.

### Ajouter un effet à certaines images seulement ne recalcule que ces images
- Ajouter, modifier ou retirer un effet qui ne couvre que certaines images ne recalcule plus que les images dont le résultat change, sur le canevas, dans les miniatures de la timeline et dans l'aperçu de la fenêtre d'effet. Les autres images gardent leur rendu déjà terminé.
- Les effets qui dessinent d'autres images, comme Image rémanente, recalculent toujours toutes les images quand un effet qu'ils voient change. Modifier seulement l'image rémanente elle-même ne recalcule que ses images.

### Pixelate : le bouton Nettoyer arrête un nettoyage en cours
- Pendant un nettoyage ou une optimisation, le bouton vert Nettoyer à côté de la liste des préréglages devient un bouton rouge Arrêter ; cliquez dessus pour arrêter l'exécution, y compris les préréglages restants.

### Autres corrections et améliorations
- Chat IA : ouvrir le chat ne laisse plus « Vérification… » dans l'en-tête ni le bouton « Nouvelle discussion » désactivé une fois la vérification de connexion terminée. L'en-tête affiche le compte connecté, et « Nouvelle discussion » ouvre la liste des discussions passées.
- Ouvrir une image dont le fichier .meta Unity contient un crochet non apparié ne bloque plus l'app pendant que la mémoire ne cesse de croître.
- Un GIF qui déclare une taille d'image impossible est désormais signalé comme fichier endommagé au lieu de provoquer une erreur inattendue.

## v1.14.175 (2026-12-26)

### VFX (bêta)
- Créez des effets de particules dans l’atelier et prévisualisez-les en temps réel.
- Ajoutez des VFX aux animations et exportez-les vers Unity ou Godot sous forme d’images pixelisées ou de particules du moteur.

### Bugs connus
- Une erreur peut survenir lors de l’exportation des VFX.

## v1.14.174 (2026-12-24)

### Les effets lourds ne figent plus l'app
- Ajouter un effet lent (comme un effet de script) ou modifier ses valeurs ne fait plus ne plus répondre l'app ; la miniature d'un document non enregistré dans la liste des fichiers est créée sur un thread de travail.
- Pendant le calcul d'une image, sa partie de la barre d'effets de la timeline est sombre et se remplit depuis la gauche au fil de la progression.
- L'écran d'enregistrement et d'exportation a un bouton **Annuler** (ou Échap). Un enregistrement annulé laisse le fichier précédent tel quel et le document reste marqué comme modifié.
- L'enregistrement réutilise comme miniature la première image déjà calculée par l'éditeur, pour ne pas recalculer les effets lourds une seconde fois.
- Un effet de script lourd mais qui se termine (comme Lignes en tourbillon sur un grand canevas rempli) n'est plus arrêté en cours de route pour avoir exécuté trop d'instructions : les calculs du canevas, de l'enregistrement et de l'exportation, qui affichent leur progression et peuvent être annulés, autorisent 10 fois plus d'instructions.

### Réglages de performances : mémoire, calcul en parallèle et cache disque
- Les Préférences ont un nouvel onglet **Performances**. Aucune option ne change les images obtenues.
- **Réutiliser les grands tableaux et rendre la mémoire inutilisée** : les effets de script réutilisent leurs grands tableaux de nombres au lieu d'en créer à chaque image, et après 2 secondes sans calcul l'app rend au système la mémoire qu'elle n'utilise pas.
- **Calcul en parallèle** définit combien d'images et de miniatures sont calculées à la fois. Automatique tient maintenant compte de la mémoire (une tâche par 2 Go), si bien que les ordinateurs avec peu de mémoire calculent moins à la fois au lieu d'en manquer.
- Le **cache disque** garde dans le dossier temporaire les images qui ne tiennent plus dans le budget mémoire et les relit au lieu de les recalculer. Il a une taille maximale et un bouton pour le vider, et il est supprimé à la fermeture de l'app.

### Autres corrections et améliorations
- Sur les installations Windows datant de Gpixel, le navigateur demandait d'ouvrir « Gpixel » pour les liens Chickxel ; il indique maintenant Chickxel.

## v1.14.173 (2026-12-24)

### Moteurs de pinceau, accumulation, modes de fusion et courbes d'entrée
- Les pinceaux ont un **Moteur** : Tampon, Poils (qui s'assèchent), Ruban (un bec plat continu), Croquis (traits en plus vers les points proches) et Particules (étincelles qui volent et retombent).
- **Accumulation** fonce les chevauchements selon le flux, et **Aérographe** continue de pulvériser quand vous restez immobile. Chaque pinceau peut utiliser un mode de fusion (Produit, Superposition claire, Incrustation, Addition, Obscurcir, Éclaircir, Derrière, Couleur) et **Mélange de peinture** entraîne la couleur en dessous.
- Les motifs peuvent être mis à l'échelle, tournés et inversés (des lignes tournées font des hachures) ou venir d'une image. Un pinceau peut tamponner plusieurs formes dans l'ordre ou au hasard, et le **Pinceau double** ne peint que là où un second tampon chevauche, ou l'évide.
- Les **Liaisons d'entrée** relient pression, vitesse, distance, fondu, direction du trait, aléatoire, inclinaison ou rotation du stylet à la taille, l'opacité, le flux, l'angle, la rondeur, la dispersion, la teinte, la saturation, la luminosité ou la couleur secondaire via une courbe. Cliquez sur la petite courbe pour l'éditer en grand.
- Les paquets de pinceaux qui utilisent ces réglages demandent l'application 1.14.173 ou plus récente.

### IA de pinceaux et pinceaux par défaut comme reçus du site
- Atelier › **Pinceaux** a un panneau **IA** : décrivez un pinceau et l'IA règle ses valeurs puis les affine en regardant des traits d'essai.
- Les sept pinceaux par défaut sont désormais des pinceaux officiels reçus (icône globe), comme ceux du site, et peuvent être mis à jour. Les pinceaux par défaut non modifiés des versions précédentes sont remplacés par eux ; **Restaurer les pinceaux par défaut** dans le gestionnaire de ressources ramène ceux supprimés.
- 21 nouveaux pinceaux officiels sur le site utilisent les nouveaux moteurs : poils secs, ruban d'encre, crayon de croquis, étincelles, lavis, feuilles qui tombent, prairie, hachures, trame BD et plus.

### Menus clic droit dans les listes de l'Atelier
- Les listes de pinceaux, formes de pinceau, jeux de stylo à formes et dégradés de l'Atelier, ainsi que la liste des jeux à côté du canevas pendant l'édition d'un jeu, ont un menu clic droit.
- Utiliser dans l'outil, renommer, dupliquer, exporter, publier, copier dans vos ressources, **Mettre à jour vers la dernière version** pour les ressources du site, afficher dans le gestionnaire de ressources et supprimer.
- Changer de dégradé, de forme de pinceau ou de jeu dans l'Atelier ne demande plus d'enregistrer des modifications que vous n'avez pas faites.

## v1.14.172 (2026-12-22)

### Atelier : pinceaux, jeux de stylo à formes et dégradés
- L'onglet **Atelier IA** devient **Atelier**, avec les pages **Effets**, **Formes de pinceau**, **Pinceaux**, **Stylo à formes** et **Dégradés**.
- **Pinceaux** : choisissez et modifiez un pinceau, essayez-le sur une zone de test (pression et vitesse comptent). Renommer, exporter et publier se font aussi ici ; les changements sont enregistrés aussitôt.
- **Stylo à formes** : créez un jeu depuis le canevas, une sélection, une cellule ou des PNG, réordonnez ou supprimez les formes, voyez l'aperçu du trait, utilisez-le dans l'outil ou publiez-le.
- **Dégradés** : modifiez les points de couleur et d'opacité, l'interpolation, l'espace colorimétrique et le tramage avec une bande et des échantillons en pixels, puis enregistrez, utilisez-le dans l'outil Dégradé ou publiez-le.
- Au premier enregistrement d'un nouvel élément, le bouton Publier de la page brille une fois pour le suggérer. L'outil Pinceau a **Créer un pinceau…** et la ligne de forme personnalisée **Créer une forme de pinceau…**, qui ouvrent l'Atelier.

### Autres corrections et améliorations
- Si le système ne peut pas ouvrir la fenêtre de choix de fichier, la raison est désormais affichée au lieu que rien ne se passe (sous Linux, avec une indication sur le portail de bureau).

## v1.14.171 (2026-12-22)

### L'effilage du début et de la fin peut être désactivé
- Le groupe Dynamique de l'outil Pinceau a une case **Effiler début et fin**. Désactivée, l'épaisseur ne suit que la pression et la vitesse : en relâchant en appuyant fort, la fin reste épaisse.
- La réactiver rétablit les dernières longueurs d'effilage.

### Les assets reçus ne peuvent pas être exportés tels quels
- Les effets, dégradés, jeux de tampons et pinceaux reçus du site ou d'un fichier paquet ne peuvent plus être exportés sans modification, ni leurs copies seulement renommées. Une fois modifiés, vous pouvez les exporter comme les vôtres.
- Lors d'un export multiple, les assets reçus non modifiés sont exclus et leur nombre est indiqué.

### Le chat IA trouve et utilise des effets et pinceaux du site
- Avec **Chercher des assets sur le site** activé (outils disponibles des réglages de dessin IA, activé par défaut), l'IA cherche un effet ou un pinceau du site adapté à la demande et affiche une carte au-dessus du champ de saisie : aperçu, pourquoi il convient, **Télécharger** / **Non merci** et **Voir sur le site**.
- Une fois téléchargé, l'IA dessine avec (ajoute l'effet ou peint des traits au pinceau). Ces téléchargements comptent dans les téléchargements et les vues de l'asset.
- À la fin, une carte demande **L'asset vous a plu ?** ; **J'aime** l'aime sur le site (connexion requise).
- L'IA peut aussi peindre avec vos pinceaux (le même moteur que l'outil Pinceau).

### Formes, bandes, blocs et dégradés sales pour l'outil Dégradé
- L'outil Dégradé a de nouveaux groupes : **Forme** (linéaire, réfléchi, radial, losange, carré, angle ; répéter, répéter en miroir, inverser les couleurs), **Bandes et blocs** (paliers de couleur nets ; une couleur par bloc carré), **Sale** (force, taille des taches, style grain/nuage/rayure, graine avec bouton de nouveau motif) et **Où peindre**.
- **Où peindre** limite le remplissage au rectangle tracé, garde les zones transparentes (peindre seulement sur le dessin existant en gardant son opacité) et mélange par-dessus au lieu de remplacer.
- **Désactiver tous les effets** revient à un dégradé linéaire simple.

### Formes de pinceau personnalisées
- Le groupe Pinceau du Crayon (utilisé aussi par le crayon dégradé, éclaircir/assombrir, tramage, pinceau de remplacement de couleur et contours de formes ; pas par la Gomme) et le groupe Pointe de l'outil Pinceau ont une quatrième forme, **Personnalisé** : choisissez une forme d'image dessous et le pinceau tamponne cette forme à la taille du pinceau. **Utiliser la transparence** décide si les parties semi-transparentes peignent plus clair ou pleinement.
- **Créer une forme** transforme la sélection, la cellule actuelle ou un fichier PNG en forme personnelle (64 px de côté au plus) ; publiez-la depuis **Gérer les formes…** (Gestionnaire de ressources › Pinceaux) comme les autres assets.
- Le site a un nouvel onglet de formes de pinceau avec 12 formes officielles. Un pinceau qui utilise une forme personnalisée l'emporte avec lui quand il est partagé.
- 12 formes par défaut sont fournies : étoile, cœur, feuille, touffe d'herbe, éclaboussure, nuage doux, scintillement, poils, grain de craie, anneau, goutte de pluie et flocon. L'aperçu montre la forme à côté de traits continus horizontal, ondulé et vertical tracés avec elle.

### Atelier IA : formes de pinceau
- L'onglet **Effect Maker** devient **Atelier IA**, avec les pages **Effets** et **Formes de pinceau**.
- Dans **Formes de pinceau**, dessinez une forme pixel par pixel (bouton gauche pour peindre, droit pour effacer, Opacité pour les pixels semi-transparents, 64 px de côté au plus). Partez de la cellule du dessin ouvert ou choisissez une forme reçue ou enregistrée à modifier.
- Demandez au panneau IA par exemple « une petite feuille d'érable » : l'IA dessine la forme et l'affine en regardant un trait d'essai. Annuler rétablit la forme précédente.
- **Enregistrer** l'ajoute à la liste des formes du Crayon et du Pinceau ; **Utiliser sur le Crayon** l'applique tout de suite et **Publier…** l'envoie sur le site.

## v1.14.170 (2026-12-22)

### Outil Pinceau avec pinceaux personnalisés
- Le nouvel outil **Pinceau** (dans l'emplacement du Crayon) peint avec les pinceaux que vous réglez : forme de la pointe, taille, espacement et texture (points de bombe aléatoires ou motif Bayer fixe), opacité et bord doux.
- Les pinceaux peuvent s'effiler au début et à la fin du trait, changer de taille et d'opacité avec la pression du stylet et de taille avec la vitesse, et varier position, taille, teinte, saturation et luminosité. La couleur peut être la principale, la secondaire, l'une des deux au hasard ou changer le long du trait.
- Six pinceaux de départ sont fournis. **Gérer les pinceaux…** ouvre le nouveau filtre Pinceaux du Gestionnaire d'assets, où vous créez, dupliquez, renommez, importez et exportez des pinceaux (`.chickxel-brush`) et les partagez avec **Publier en ligne**.
- La boutique d'assets du site a un onglet Pinceaux avec 26 pinceaux officiels (les six de départ plus feutre fin, marqueur, craie, fusain, aérographe, tramages, pinceaux de dispersion et d'autres), chacun avec un aperçu du trait et une courte description.

![Traits avec les six pinceaux de départ](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Stabilisateur, Remplissage au lasso et Doigt
- Le **Stabilisateur** (0–10) lisse les traits du Crayon, du Pinceau, de la Gomme et des autres outils de glissement ; la ligne rattrape le pointeur à l'arrêt et finit là où vous relâchez.
- **Remplissage au lasso** (dans l'emplacement Remplissage) remplit l'intérieur de la forme que vous tracez.
- **Doigt** (dans l'emplacement Éclaircir/assombrir) fonctionne comme dans Photoshop : il prend la couleur et l'entraîne, plus loin avec plus de force et de taille, et la pression du stylet réduit la force. **Pousser les pixels** déplace les pixels sans créer de nouvelles couleurs, comme Fluidité.

![Doigt sur quatre bandes de couleur](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Remplissage au lasso avec les boutons gauche et droit](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Points de forme et poignées dans le graphe d'animation
- Dans la vue graphe, de petits cercles creux (points de forme) apparaissent sur la courbe entre les clés. Faites-en glisser un pour façonner ce segment ; avec Maj, il ne bouge que dans une direction.
- Cliquez sur une clé ou un point de forme pour afficher ses poignées, puis faites glisser une extrémité pour changer la pente et la longueur, comme dans l'éditeur de courbes d'Unity ou Blender. Maj garde la longueur, Alt ne bouge que ce côté.
- Les poignées peuvent être libres, alignées, symétriques ou (pour les points de forme) automatiques. Le sous-menu **Poignées** de la clé les lisse, les aplatit ou les redresse aussi.
- Clic droit sur la courbe pour **Ajouter un point de forme ici**, clic droit sur un point de forme pour le supprimer ou réinitialiser le segment. L'export Unity garde la forme, l'export Godot la convertit en une clé par frame.

### Plus de formes de courbe et défilement de la timeline
- Les formes du menu de la clé sont passées dans le sous-menu **Courbe**, avec six nouvelles : entrée, sortie et entrée-sortie cubiques, recul et dépassement, départ élastique et départ rebondissant.
- La molette sur les clés fait maintenant défiler horizontalement ; Maj+molette fait défiler verticalement, Ctrl (Cmd)+molette zoome les frames et Alt+molette les valeurs du graphe.
- Glisser avec le bouton du milieu déplace la timeline.

### Les images vides ne sont pas publiées
- **Publier dans la galerie** s'arrête avec un message si une image est vide (tous les pixels transparents ou d'une seule couleur, dans toutes les frames d'un GIF), pour ne pas publier par erreur un canevas neuf.
- **Publier en ligne** affiche une erreur si l'aperçu de la liste est vide. Un aperçu animé passe dès qu'une frame montre quelque chose.

### Textes en indonésien, vietnamien et thaï
- L'interface en indonésien, vietnamien et thaï affiche ses traductions ; avant, elle apparaissait en anglais.

## v1.14.168 (2026-12-07)

### L'export Unity réutilise ce que les fichiers source exportent déjà
- L'export d'une animation vers Unity n'empaquette plus une seconde copie des images que les fichiers .chickxel source exportent déjà : un atlas de calques PNG sans moteur sert aussi (passé à Unity sur place, en gardant le guid donné par Unity), ainsi que le PNG simple d'un document d'un calque et d'un skin.
- Déplacer un pivot dans l'animation ne crée plus de copie : l'objet garde le sprite source et son SpriteRenderer est placé sur un enfant Sprite décalé de la différence.
- S'il manque quelque chose, une fenêtre montre ce qui sera fait pour chaque fichier source (réexporter, passer à Unity, ajouter calques et skins, ou créer seulement s'il n'y a rien d'utilisable) et quels objets iraient dans l'atlas propre à l'animation, avec Exporter vers les sources mis en avant.

### Noms de fichiers coréens sous macOS
- Les fichiers que Chickxel enregistre et exporte sous macOS ont maintenant des noms coréens composés : Unity et les autres outils n'affichent plus les lettres séparées.
- Réenregistrer un ancien fichier corrige aussi son nom et son .meta.

### Noms d'animation et lignes d'export
- Une nouvelle animation prend le nom du document source au lieu de « Calque 1 », dans la fenêtre d'enregistrement comme pour les noms d'export ; les lignes d'export qui gardaient le nom par défaut suivent le nom du fichier à l'enregistrement.
- Les nouvelles lignes des listes d'export de Dessin et d'Animation commencent avec « générer aussi à l'enregistrement » activé.

## v1.14.167 (2026-12-07)

### L'export Unity utilise les sprites des fichiers source
- L'export d'une animation vers Unity n'empaquette plus sa propre copie des images : le prefab et les clips pointent vers les sprites de calques exportés par les fichiers .chickxel source. S'ils manquent ou ne sont pas à jour, l'app demande s'il faut ajouter un export Unity aux fichiers source (tous les skins inclus, avec des Sprite Libraries quand il y a des skins) et l'y enregistre. Les images introuvables vont toujours dans l'atlas propre à l'animation.

### Exports d'animation fluides
- Les exports GIF, APNG, PNG, MP4 et vers un nouvel onglet dessinent entre les clés comme la lecture Lissage de la scène (environ 50 images par seconde). Désactivez Dessiner entre les clés pour obtenir une image par frame de la scène. La fenêtre d'export propose désormais les réglages d'image (échelle, bords lissés, dessiner entre les clés), et son aperçu est lu de la même façon.

### Zoom et déplacement dans les aperçus
- Faites défiler la molette sur l'aperçu de dessin ou l'aperçu d'animation pour zoomer autour de la souris, et faites glisser avec n'importe quel bouton de la souris pour déplacer la vue. Le bouton de zoom affiche alors Manuel ; choisir Ajusté ou un multiple recentre la vue. Un clic sans glisser ouvre toujours la grande fenêtre (gauche) ou le menu (droit).

### Aperçu d'animation toujours en lecture
- Un panneau Aperçu au-dessus de l'inspecteur dans l'onglet Animation est toujours en lecture, indépendamment de la barre de lecture : il dessine comme la scène (mêmes pixels, effets et réglage Lissage) et a les mêmes boutons que l'aperçu de dessin : lecture/pause avec réglages de boucle, FPS, zoom et fond. Choisissez l'animation affichée ; la molette zoome et le glisser déplace la vue (le bouton de zoom affiche Manuel, et choisir Ajusté ou un multiple recentre). Avec Arrière-plan de référence activé, l'aperçu affiche cette image au même endroit que sur la scène, entourée de la couleur de fond choisie. Repliez-le, ou affichez-le à côté de la scène avec le bouton de partage à droite de la barre d'onglets de fichiers (ou dans sa barre de titre), ce qui partage la scène en deux.

## v1.14.166 (2026-12-06)

### Les miniatures de la liste de fichiers suivent les modifications tout de suite
- La liste de fichiers affiche l'image actuelle du document ouvert peu après chaque modification, y compris celles que l'IA fait via MCP, et pas seulement au changement d'onglet.
- Un fichier modifié sur le disque ne garde plus son ancienne miniature jusqu'au redémarrage de l'app.

### Plus de formes 3D : prismes, pyramides à n côtés, solides de Platon, capsules, tuyaux et arrondi
- Les formes 3D de Pixel to 3D ajoutent Prisme, Solide de Platon, Capsule et Tuyau. Les prismes et les pyramides prennent de 3 à 12 côtés (triangulaire, pentagonal, hexagonal, etc.).
- Solide de Platon crée un tétraèdre, un octaèdre, un dodécaèdre ou un icosaèdre qui remplit la boîte de la forme.
- Arrondi arrondit toutes les arêtes d'une boîte ou les arêtes latérales d'un prisme ; un prisme à 4 côtés tourné vers l'avant devient un rectangle arrondi.
- Tuyau est un cylindre creux dont l'épaisseur de paroi se règle avec Tube.

### Chat IA avec clés d'API, Ollama, OpenRouter, Grok et DeepSeek (bêta)
- Claude, Codex et Gemini peuvent aussi fonctionner avec une clé d'API au lieu d'une connexion : collez la clé dans l'écran de connexion ; elle est stockée uniquement sur cet ordinateur et transmise à la CLI.
- De nouvelles IA dans la liste du chat parlent directement à leurs API sans CLI : OpenRouter, Grok (xAI) et DeepSeek avec une clé d'API, et Ollama avec des modèles qui tournent sur cet ordinateur.
- Elles utilisent les mêmes outils d'édition que les autres IA ; les modèles qui gèrent mal les outils risquent de ne pas aller loin. DeepSeek ne peut pas voir les images.
- Les clés enregistrées peuvent être supprimées dans État de l'IA et dans les Préférences.
- Quand on lui demande de créer ou d'organiser des fichiers, l'IA (chat et connexions externes) vise désormais un seul projet Chickxel bien rangé : les séquences en images étiquetées, les variantes de même taille (tuiles, armes, monstres) en skins d'un même calque.

### L'IA peut animer : calques d'objet 3D et onglet Animation
- L'IA (chat et Connexion d'IA externe) peut faire tourner, déplacer et redimensionner les calques d'objet 3D image par image, remplir des rotations fluides entre deux clés, déplacer leur pivot et ajouter des fichiers de modèle 3D comme nouveaux calques 3D.
- L'IA peut travailler dans l'onglet Animation : ajouter des images, ouvrir des documents (les calques 3D deviennent des objets 3D) ou des objets de groupe vides, les modifier, poser et supprimer de nombreuses clés d'un coup avec lissage, changer les réglages de la scène, regarder des images rendues et faire du résultat un nouvel onglet.
- L'IA peut rassembler des fichiers d'image séparés dans un document comme skins d'un calque (une skin par fichier) : une image seule devient une frame, les feuilles de sprites sont découpées en frames (grille trouvée automatiquement, ou taille ou nombre de cellules donné), les fichiers animés gardent leurs frames. Le canevas s'agrandit et des frames sont ajoutées si besoin.
- Deux nouveaux groupes d'outils dans les réglages des outils de l'IA, calques d'objet 3D et onglet Animation, peuvent être désactivés comme les autres. Chaque modification de l'IA dans l'onglet Animation y constitue une étape d'annulation.

### Indonésien, vietnamien et thaï
- L'app peut maintenant s'afficher en indonésien, vietnamien et thaï ; elle a ainsi les mêmes 14 langues que le site web. Choisissez-en une dans Préférences > Général > Langue.
- Les effets créés par l'IA sont aussi traduits dans ces langues, et la liste des langues de l'effet affiche le portugais en `pt-BR`, le code utilisé par l'app, si bien qu'une traduction portugaise est marquée comme faite.

### Sélectionner, glisser et supprimer plusieurs objets d'animation
- Dans la liste Objets, Ctrl+clic ajoute ou retire un objet et Maj+clic sélectionne une plage ; glissez-les ou supprimez-les ensemble.
- Supprimer un parent supprime désormais aussi ses enfants au lieu de les remonter d'un niveau.
- Appuyer de nouveau sur une ligne juste après l'avoir sélectionnée lance un glisser au lieu de renommer ; double-cliquez et relâchez pour renommer.

### Plusieurs animations, comme marcher et attaquer, dans un seul fichier d'animation
- Choisissez et ajoutez des animations au début de la barre de lecture de l'onglet Animation, comme les clips d'animation de Unity. Les objets et la hiérarchie sont partagés ; seules les clés diffèrent d'une animation à l'autre.
- Son menu duplique, renomme, réordonne et supprime les animations et indique si chacune boucle dans les moteurs de jeu. Tout est enregistré dans un seul fichier `.chickxel-anim`.
- L'export Unity écrit un clip par animation comme états de l'Animator Controller ; l'export Godot met chacune dans l'AnimationPlayer. La première de la liste est jouée par défaut.
- Glisser un document ouvert sur la scène place maintenant son centre sous la souris, comme le glisser d'un fichier.

### Activer et désactiver les objets d'animation avec une case, avec des clés par image
- Chaque ligne de la liste Objets commence désormais par une case à cocher, comme activer ou désactiver un GameObject dans Unity. La décocher masque l'objet et ses enfants.
- Changer la case pose une clé sur l'image courante, si bien que les objets peuvent apparaître et disparaître pendant une animation. La timeline l'affiche comme une ligne Visible qui bascule exactement à ses clés.
- L'export Unity l'écrit comme une courbe de GameObject actif (m_IsActive) ; l'export Godot comme une piste visible.

### Export d'animation (GIF, APNG, PNG, MP4), regroupé dans la liste de fichiers, et publication dans la galerie
- Exporter… en bas de l'onglet Animation écrit chaque animation en GIF, APNG, PNG par image ou MP4 (ffmpeg requis). Les fichiers sont nommés `{nom du fichier}@{animation}` et sont placés par défaut à côté du fichier d'animation.
- Les fichiers `.chickxel-anim` apparaissent maintenant dans la liste de fichiers avec une miniature de la première image, avec les fichiers exportés regroupés en dessous. Un clic sur l'un d'eux l'ouvre dans l'onglet Animation (Fichier > Ouvrir fonctionne aussi).
- Publier dans la galerie pendant que l'onglet Animation est affiché rend l'animation sélectionnée et la publie en GIF ou PNG.

### Choisir les skins des objets d'animation
- Les calques avec skins affichent maintenant le nom de la skin actuelle à droite de leur ligne dans la liste Objets ; cliquez dessus pour passer à une autre skin.
- Toutes les skins arrivent avec la même taille et le même pivot, donc changer de skin garde l'objet en place, et elles sont enregistrées dans le fichier d'animation.

### Double-cliquer dans la liste de fichiers de l'onglet Animation ouvre le fichier dans Dessin
- Double-cliquer sur une image dans la liste de fichiers de l'onglet Animation passe maintenant à l'écran Dessin et l'ouvre. Pour l'ajouter comme objet, glissez-la sur la scène ou utilisez Ajouter une image.
- Les fichiers d'animation (.chickxel-anim) s'ouvrent toujours dans l'onglet Animation au double-clic.

### Replier le volet de fichiers de l'onglet Animation
- Le bouton dossier en haut de la barre d'outils de l'onglet Animation replie et déplie le volet Fichiers et Documents ouverts à gauche, comme le volet de fichiers de l'écran Dessin. Il reste replié la fois suivante.

### Copier, couper et coller des objets d'animation
- Dans la liste Objets, Ctrl+C, Ctrl+X et Ctrl+V copient et collent les objets sélectionnés avec leurs enfants (aussi dans le menu contextuel). Ils peuvent aussi être collés dans un autre fichier d'animation.
- Dupliquer (Ctrl+D) copie maintenant aussi les enfants et fonctionne sur plusieurs objets sélectionnés à la fois.
- Les images clés sélectionnées peuvent être copiées (Ctrl+C), coupées (Ctrl+X) et collées (Ctrl+V) à l'image actuelle, avec le même espacement, les mêmes valeurs et courbes ; les clés d'un seul objet se collent sur l'objet sélectionné. Aussi dans le menu contextuel des clés.

### Modifier dans Dessin pour les objets d'animation
- Faites un clic droit sur un objet et choisissez Modifier dans Dessin pour passer à l'écran Dessin, ouvrir le fichier ou le document ouvert d'où il vient et sélectionner le calque du même nom.
- Si sa source est introuvable, son image s'ouvre dans un nouvel onglet de document.

### La lecture d'images dans Animation commence à la première étiquette et reste après suppression des clés
- Un document étiqueté ajouté à l'onglet Animation ne joue d'abord que sa première étiquette. Sans étiquettes, il joue toutes les images comme avant.
- Supprimer toutes les clés de lecture dans le groupe Animation de l'inspecteur garde désormais ce qui était joué (étiquette, image, plage, boucle et vitesse), de même que supprimer les clés de position garde la position.

### Une seule fenêtre d'export pour les animations (Ctrl+E)
- Dans l'onglet Animation, Ctrl+E ou Exporter… en bas permet de choisir GIF, APNG, PNG par image, MP4, Unity ou Godot dans une seule fenêtre. Les boutons Unity et Godot séparés y ont été déplacés.

### Bouton Animations dans le volet d'import d'Animation
- Le volet d'import à gauche de l'onglet Animation a un nouveau bouton Animations qui n'affiche que les fichiers d'animation (.chickxel-anim). Double-cliquez sur l'un d'eux pour l'ouvrir.

### Les effets du parent ont le même rendu dans Animation que dans Dessin
- Un effet sur un calque parent réglé sur Combiné avec les enfants (un contour autour d'un personnage, par exemple) est réparti entre les parties lors de l'import dans Animation, comme si chaque partie avait été dessinée avec : un pixel modifié par l'effet va à la partie dessinée à cet endroit, et un nouveau pixel autour de l'image (contour, ombre) va à la partie la plus proche. Le personnage a le même aspect que dans Dessin, et faire tourner une partie emporte sa propre part du contour.
- Appliquer définitivement fonctionne maintenant aussi pour les effets Combiné avec les enfants. Les pixels modifiés sont répartis entre les calques enfants de la même façon (les parties s'agrandissent pour les contenir).
- L'opacité du calque arrive comme opacité de l'objet au lieu d'être intégrée à l'image, si bien qu'un parent estompe aussi ses enfants.

### Effets d'animation : traînée de coup
- Un nouveau bouton d'effets sous le bouton de fichiers dans la barre d'outils d'Animation ouvre la liste Effets d'animation dans la colonne de gauche, comme la liste d'effets de Dessin : seule, elle remplit la colonne ; avec les fichiers, ils se la partagent en haut et en bas. Chaque effet montre un aperçu animé, et il y a un champ de recherche. Glissez un effet sur la ligne d'un objet dans la timeline (il commence à cette image) ou sur un objet de la scène ; un double-clic l'ajoute à l'objet sélectionné.
- Traînée de coup dessine un croissant là où une arme est passée. Par défaut il est dessiné de façon lisse à la résolution de l'écran : un bord extérieur lumineux et un intérieur transparent qui s'estompent. Avec Peindre en pixels de l'image, le même rendu devient du pixel art sur la grille des pixels de l'image : la luminosité de chaque pixel devient l'un de trois tons (bord, clair, couleur de bande) et l'intérieur transparent garde trois niveaux d'opacité (35, 65, 100 %), sans pixels isolés. La couleur de bande peut être une couleur unie ou un dégradé, comme les couleurs d'effet de Dessin : un dégradé va de la tête de la traînée à la queue, ou, en couleur qui change dans le temps, change pendant que l'effet joue : le bord le plus récent est lumineux, les parties plus anciennes s'amincissent, sont tramées et s'effacent quelques images après la fin de l'effet. La pointe est le pixel le plus éloigné du pivot de l'objet, placez donc le pivot sur la poignée.
- L'IA peut gérer les animations de l'onglet Animation (créer, sélectionner, renommer, boucle, supprimer) et place un mouvement différent dans sa propre animation nommée au lieu d'ajouter des clés après l'animation actuelle.
- Fenêtre du chat IA : quand la fenêtre est étroite, les boutons Image, Joindre le canevas, Bloc d'esquisse et Fichier actuel seul rétrécissent (les icônes restent, les noms sont raccourcis ; le survol affiche le nom complet et la description), et Envoyer reste toujours entièrement visible.
- L'onglet Animation n'est plus marqué bêta ; ce sont désormais les Effets d'animation qui le sont.
- Les effets apparaissent comme des barres dans la timeline : glissez pour les déplacer, glissez les extrémités pour les allonger, clic droit ou Suppr pour les retirer. Les réglages de l'effet (images, couleurs, longueur de traînée, début de bande, tramage, devant) apparaissent en haut de l'inspecteur. Chaque animation garde ses propres effets, et ils sont dessinés dans les exports GIF, vidéo et image.

### Timeline d'animation : ligne Tout et marques de clés
- La ligne du haut de la timeline, Tout, rassemble les clés de tous les objets par image. Cliquez sur une clé de cette ligne pour sélectionner (et glisser) toutes les clés de cette image, ou sur le nom pour sélectionner toutes les clés.
- Les images qui ont au moins une clé reçoivent une petite marque sous les numéros d'image.

### Animation rouvre là où vous vous étiez arrêté
- Les fichiers d'animation s'ouvrent dans des onglets au-dessus de la scène, comme les documents dans Dessin. Nouveau et Ouvrir ajoutent un onglet, et chaque onglet garde son propre historique d'annulation, sa sélection et son image.
- Les fichiers d'animation ouverts dans l'onglet Animation se rouvrent au prochain démarrage de Chickxel, avec le même onglet choisi.
- Arrière-plan de référence et les boutons d'aimantation ont été déplacés dans la barre du haut, à côté du bouton IA (ils restent au-dessus de la scène quand Animation est dans sa propre fenêtre).
- Ouvrir un fichier d'animation récupère tout de suite les changements de ses documents liés (nouveaux effets, etc.), au lieu de seulement après un passage par Dessin.

### Les effets ajoutés à un calque avec enfants couvrent aussi les enfants
- Un effet ajouté à un calque qui a des enfants (un personnage, par exemple) s'applique désormais dès le départ à l'image combinée avec ses enfants, si bien qu'un contour sur le parent entoure tout le personnage.
- Les réglages de l'effet dans les Paramètres de l'outil ont maintenant Appliquer à (Ce calque seul · Combiné avec les enfants), pour changer sans ouvrir la fenêtre Effets.

### Les réglages de l'effet choisi dans la timeline apparaissent au-dessus des paramètres de l'outil
- Choisir un effet dans la timeline affiche maintenant ses réglages en haut du panneau Paramètres de l'outil, plus besoin de faire défiler vers le bas pour les trouver.

### Les objets d'animation restent liés au document d'où ils viennent
- Modifier l'image ou le pivot d'un calque dans Dessin se voit maintenant tout de suite sur les objets d'animation tirés de ce document (inutile de le glisser à nouveau). Un pivot déplacé laisse l'image à sa place.
- Modifier un pivot dans Animation modifie aussi le pivot de ce calque (un document qui n'est pas ouvert s'ouvre dans un onglet Dessin ; c'est à vous de l'enregistrer).

### L'export d'animation utilise une liste d'export, comme Dessin
- La fenêtre Exporter d'animation (Ctrl+E) ressemble maintenant à celle de Dessin : la liste d'export à gauche, le format, le nom, l'emplacement et les animations au milieu, et un aperçu en lecture à droite.
- La liste est enregistrée dans le fichier d'animation, et les lignes cochées sont reconstruites à chaque enregistrement (Ctrl+S).

### Détacher la timeline d'animation dans sa propre fenêtre
- Le bouton Détacher à l'extrémité droite de la barre de lecture d'Animation déplace la barre de lecture et la timeline dans leur propre fenêtre pour pouvoir les agrandir (la scène occupe tout le panneau central). Fermez la fenêtre pour les remettre en place.

### Aperçus des skins aussi dans l'onglet Animation
- La pastille de skin d'un objet d'animation ouvre maintenant le même menu que la pastille de skin de la timeline. Avec Afficher en aperçus activé, chaque skin est une carte illustrée à choisir (les deux partagent le réglage).

### Les boutons répondent au premier clic quand une liste déroulante est ouverte
- Avec une liste déroulante ou une liste de suggestions de nom ouverte, cliquer sur un autre bouton fermait la liste sans rien faire d'autre, il fallait donc cliquer une deuxième fois. Le clic ferme maintenant la liste et appuie sur le bouton.
- La même correction s'applique à la bulle de durées de l'onglet Animation, à la bulle d'image du chat IA et aux menus de tuile et d'auto-tuile du panneau de tilesets.

### Ajouter une image depuis le chat IA ou Pixelate passe à l'onglet Dessin
- Ajouter en nouveau calque dans le chat IA et Appliquer dans Pixelate passent maintenant à l'onglet Dessin quand un autre onglet est affiché, si bien que le mode de transformation de l'image ajoutée est tout de suite à l'écran.
- Quand rien n'est ouvert, l'image s'ouvre de la même façon comme nouveau document dans l'onglet Dessin.

### Noms d'étiquettes complets au survol dans la timeline
- Quand le nom d'une étiquette ne tient pas dans sa case sur la bande d'étiquettes de la timeline, le survol de l'étiquette affiche le nom entier dans une info-bulle.
- Les noms qui tiennent n'affichent pas d'info-bulle, et appuyer sur l'étiquette la masque jusqu'au prochain mouvement de la souris.

### La lecture boucle sur les images sélectionnées
- Avec deux en-têtes d'image ou plus sélectionnés dans la timeline (glisser, Maj+clic ou Ctrl+clic), la lecture ne boucle que sur ces images ; les images non contiguës sont jouées dans l'ordre.
- Une étiquette sélectionnée reste prioritaire, avec sa direction et son réglage de lecture unique. Sélectionner des cels ou des calques, ou une seule image, rejoue toutes les images.
- Changer la sélection pendant la lecture met la boucle à jour immédiatement.

### Réglages de lecture de l'aperçu : lire une fois, un nombre fixe, pause à la fin
- La flèche à côté du bouton de lecture de l'aperçu ouvre les réglages de lecture. Par défaut, la lecture boucle toujours indéfiniment.
- Lire une fois joue un passage depuis la première image à chaque appui puis s'arrête ; Nombre fixe joue ce nombre de passages.
- Pause (ms) sous Après la dernière image affiche la dernière image d'autant plus longtemps avant de revenir au début. Les réglages sont enregistrés avec l'app.

## v1.14.165 (2026-12-05)

### Les effets de script peuvent faire tourner et redimensionner les calques d'objet 3D
- Un effet de script peut déclarer `transform(t, ctx, s)` pour changer la rotation, l'échelle et la position d'un calque d'objet 3D à chaque image ; le modèle est redessiné dans cette pose avant les autres effets, donc un objet 3D qui tourne ou pulse n'a besoin d'aucune clé.
- Sur les autres calques, le même effet traite l'image comme une carte plate : l'échelle X/Y et la rotation sont appliquées autour du pivot (tourner autour de Y l'amincit et la retourne), la position et l'échelle Z sont ignorées.
- Un effet avec `transform` n'a pas besoin de `render` et reçoit toujours l'étiquette `3d` à la publication. Le guide des effets de l'IA et l'autocomplétion du code connaissent la nouvelle fonction.
- Les aperçus d'un effet avec `transform` (Effect Maker, boîte d'effets, paquets) font tourner un poussin 3D : le poussin d'aperçu sans son contour marron, arrondi et aussi profond que large, pour qu'on voie ses côtés quand il tourne.

### Poignées d'échelle en mode transformation
- La transformation de cellule et Transformer le calque entier affichent désormais les mêmes poignées que l'outil d'échelle de la scène d'animation au lieu du repère du centre de rotation : des carrés au bout de la barre X rouge et de la barre Y verte, et un carré blanc au milieu.
- Faites glisser le carré X ou Y pour ne redimensionner que cet axe (avec Maj, les deux), ou le carré du milieu pour un redimensionnement uniforme.
- Déplacez le centre de rotation en faisant glisser le carré du milieu avec Alt ; double-cliquez sur le carré du milieu pour le réinitialiser.

### Changer la taille du canevas d'un calque 3D garde la taille de l'objet
- Avec un calque d'objet 3D sélectionné, changer sa zone avec Taille du canevas (Ctrl+Alt+C) fonctionne désormais comme pour les autres calques.
- Agrandir ou réduire seulement la marge garde la taille en pixels et la position de l'objet ; étirer ou rétrécir aussi l'image agrandit ou réduit l'objet d'autant.
- Avant, agrandir la zone faisait grandir le modèle avec elle.

### Les effets de l'IA sont toujours traduits dans toutes les langues de l'app
- Quand l'IA crée ou modifie un effet, elle ajoute désormais toujours le nom, la description et les noms des réglages dans toutes les langues de l'app, pas seulement en anglais.
- Les effets, jeux de formes de stylo et dégradés intégrés, ainsi que les paquets officiels de la boutique en ligne, affichent désormais leurs noms, descriptions et noms de réglages dans toutes les langues de l'app.
- Quand l'IA écrit ou vérifie un effet, elle apprend quelles langues manquent encore, et la vérification échoue tant que toutes les langues de l'app ne sont pas remplies.

### Les effets de suivi de tracé fonctionnent sur les calques 3D et de parties
- Sur un calque de parties ou d'objet 3D, un effet qui lit un autre calque (comme suivre un tracé) voit et dessine désormais sur toute la toile comme sur un calque normal, au lieu de la seule zone du calque plus sa marge.

### L'inspecteur d'animation affiche des valeurs locales ou globales
- Les groupes Position, Rotation et Échelle et opacité de l'inspecteur d'animation ont chacun un bouton Local/Global en haut. Global affiche et modifie les valeurs dans l'espace de la scène, en incluant la position, la rotation, l'échelle et l'opacité du parent ; Local affiche les valeurs relatives au parent comme avant.
- Les clés stockent toujours des valeurs relatives au parent. Avec un parent tourné, modifier un axe global peut aussi changer les autres axes locaux.
- La case de valeur à ajouter et le bouton d'ajout à côté de chaque valeur de position et de rotation ont été supprimés.

### Les nouvelles animations démarrent sans perspective
- Une nouvelle scène d'animation démarre avec la Perspective de la caméra désactivée, donc Z ne fixe que l'ordre de dessin. Activez-la dans le groupe Scène.
- Les animations enregistrées gardent le réglage avec lequel elles ont été enregistrées.

### Boutons d'export vers Unity et Godot dans la barre du bas
- Vers Unity… et Vers Godot… se trouvent désormais à l'extrémité droite de la barre du bas de l'animation, au lieu d'un groupe à part dans l'inspecteur.
- Survolez l'un des boutons pour voir ce que comprend l'export.

### Rendre en image garde les pixels en 1:1
- Les nouvelles animations sont rendues à l'échelle 1, donc une image à l'échelle 1 sort à sa taille de pixel d'origine. L'échelle 4 était l'ancienne valeur par défaut.
- Les images non tournées tombent sur des pixels entiers au rendu, donc une image placée entre deux pixels n'est plus floue et n'agrandit plus le résultat d'un pixel.
- Lisser les bords est désormais désactivé pour les nouvelles animations, donc les images rendues gardent des pixels nets sans bords semi-transparents.

## v1.14.164 (2026-12-04)

### Les fenêtres de fichiers macOS suivent la langue de l'application
- Les fenêtres d'ouverture et d'enregistrement sur macOS (boutons, barre latérale) s'affichent désormais dans la langue choisie dans les Réglages au lieu de toujours apparaître en coréen.
- Changer la langue dans les Réglages change aussi ces fenêtres après le redémarrage de l'application. Les dates et nombres qu'elles contiennent suivent toujours la région du système.

### Les calques 3D tournent en 3D dans Animation
- Dans Animation, un objet issu d'un calque 3D fait tourner son modèle quand vous le pivotez sur X, Y ou Z, au lieu d'incliner une image plate. Sans rotation, il affiche l'image du document comme avant.
- Les animations enregistrées gardent le modèle, et les exports Unity et Godot figent le modèle qui tourne en une image par frame.
- Les lignes des calques 3D sont teintées de violet dans la timeline et dans la hiérarchie d'Animation, et l'icône de cube est violette.
- Rotation Y fait tourner le modèle sur place autour de l'axe vertical du monde : un modèle vu du dessus tourne comme sur un plateau au lieu de s'incliner. X tourne autour de l'axe horizontal de l'écran et Z dans le plan de l'écran.

### Les tutoriels 3D correspondent aux écrans actuels
- Les tutoriels « Convertir la 3D en pixel art » et « Créer de la 3D à partir de pixels » nomment le bouton de conversion exactement comme à l'écran (par exemple « Convertir en pixels 2D (bêta) »).
- Dans « Créer de la 3D à partir de pixels », l'étape « Réglages 3D détaillés… » explique désormais qu'elle envoie le modèle vers l'onglet Modèle 3D pour choisir l'angle, la lumière et les frames, et une nouvelle étape présente « 3D d'origine » et le mode de lumière.
- L'étape d'apparence du modèle 3D présente aussi le mode de lumière, le tramage, le décalage de teinte et l'éclaircissement des arêtes saillantes.

### Corrections de textes 3D
- Le bouton « Réglages 3D détaillés… » de Créer de la 3D à partir de pixels n'est plus coupé dans les traductions.
- L'astuce du décalage de teinte indique maintenant que les ombres tirent vers le violet, comme c'est réellement le cas.
- Tramage, Stable, Décalage de teinte, Éclaircir les arêtes saillantes, Retirer lignes d'une frame et la question de retour à l'effet intégré sont traduits dans toutes les langues.

### Corrections des calques 3D et de la 3D en animation
- Dans Animation, un objet 3D pivoté garde les effets de son calque pour cette frame. Avant, le faire tourner supprimait les effets.
- Dans les exports Unity et Godot, les enfants d'un objet 3D qui tourne tournent aussi avec lui dans le moteur.
- Copier des frames entières où une cellule 3D a été effacée puis les coller garde l'objet masqué à cet endroit, et reprend la position, la rotation et l'échelle de cette frame.
- La fusion de documents fait partager une seule lumière aux calques 3D en « Lumière partagée du document ».
- « Sans lumière » n'ajoute plus de reflet du ciel aux matériaux translucides brillants.

### Poignées d'objet 3D comme dans l'aperçu 3D et la scène d'animation
- Pivoter 3D utilise les mêmes poignées que l'aperçu du modèle 3D : les anneaux X et Y tournent avec le modèle ; faites glisser l'anneau Y latéralement, l'anneau X vers le haut ou le bas, l'anneau Z extérieur en cercle, ou hors des anneaux pour pivoter librement. Cliquez sur une extrémité d'axe en bas à gauche pour voir depuis ce côté, et faites glisser le soleil ou la barre Avant–Arrière pour déplacer la lumière du calque.
- Déplacer 3D affiche des flèches d'axe comme la scène d'animation : faites glisser la flèche X (rouge), Y (verte) ou Z (bleue) pour ne déplacer que sur cet axe, ou le carré central pour déplacer dans le plan de l'écran.
- Maintenir Maj en faisant glisser le carré central de Déplacer 3D, Pivot 3D ou de l'outil Déplacer du canevas garde le déplacement sur l'axe le plus proche du glisser.
- Les poignées deviennent jaunes sous le pointeur et gardent la même taille à tout niveau de zoom.

### Les pixels hors du canevas ont le même aspect pour tous les calques
- Avec une part ou un calque 3D sélectionné, les parties de chaque calque visible (enfants compris) qui dépassent du canevas s'affichent désormais selon le réglage d'affichage hors canevas, comme lorsqu'un calque normal ou un groupe est sélectionné. Avant, les autres calques étaient coupés au bord du canevas.
- Les propres pixels de la part sélectionnée hors du canevas suivent le même réglage au lieu de s'afficher à pleine intensité.

### Copier et effacer les frames d'un calque 3D
- Copier la frame d'un calque 3D et la coller dans une autre frame copie sa position, sa rotation et son échelle au lieu d'afficher une erreur. La coller dans un autre calque 3D la redessine avec le modèle de ce calque.
- Supprimer la cellule d'un calque 3D masque l'objet dans cette frame seulement. Faire tourner l'objet dans cette frame, ou y coller une cellule 3D, le réaffiche ; changer le modèle ou d'autres frames le laisse masqué.

### Les calques 3D restent en 3D après l'enregistrement automatique
- L'enregistrement automatique ne perd plus les modèles des calques 3D. Avant, rouvrir un fichier enregistré automatiquement affichait les calques 3D comme de simples calques de pixels et perdait la position, la rotation et l'échelle de chaque frame.

### Palette ouverte dans Pixel to 3D
- Pixel to 3D s'ouvre toujours avec la colonne de palette affichée, même si elle était repliée la dernière fois. La colonne de gauche se souvient toujours de son repli.

### Les outils changent immédiatement quand un calque 3D devient un calque de pixels
- Convertir un calque 3D en calque de pixels (ou l'annuler) fait désormais passer immédiatement la barre d'outils et les réglages d'outil aux outils de ce calque, au lieu de garder les réglages d'outil 3D jusqu'à ce que vous choisissiez un autre calque.

### Lumière partagée et mode sans lumière pour les calques 3D
- Le mode de lumière (Lumière de ce calque, Lumière partagée du document ou Sans lumière (couleurs d'origine)) se trouve dans les réglages de l'outil d'objet 3D, dans le groupe Éclairage de Modèle 3D et dans Pixel to 3D. Le mode choisi y est appliqué au calque quand vous l'ajoutez ou l'appliquez.
- Les calques sur la lumière partagée utilisent une seule direction et luminosité de lumière ; la modifier sur un calque les redessine tous en une seule étape d'annulation.
- Sans lumière dessine les couleurs d'origine des matériaux et textures sans ombrage, et les poignées de soleil de Pivoter 3D sont masquées.

### Choisir les frames modifiées par une édition 3D
- Les réglages de l'outil d'objet 3D commencent par Appliquer à : Cette image uniquement, Toutes les frames, De cette image à la fin ou Du début à cette image.
- Saisir un nombre de position, de rotation ou d'échelle place uniquement cette valeur dans ces frames ; Réinitialiser et De l'image précédente s'y appliquent aussi.
- Faire glisser avec les outils Déplacer 3D, Pivoter 3D et Mettre à l'échelle 3D ajoute la même quantité à chacune de ces frames, ce qui conserve le mouvement entre les frames.

### Aperçu de forme pour les formes de Pixel to 3D
- À côté de Direction dans les réglages de forme 3D, une petite image montre la forme choisie en biais avec une flèche jaune pour sa direction (en pointillés quand elle s'éloigne). Elle suit la forme, la direction, la taille du sommet et l'épaisseur du tube.

### Échelle par axe et pivot déplaçable pour les objets 3D
- Mettre à l'échelle 3D a des poignées X, Y et Z qui étirent le long des axes propres du modèle ; le carré central met toujours à l'échelle uniformément. Les réglages d'outil affichent Échelle X, Y et Z.
- Le nouvel outil Pivot 3D et les nombres Pivot X, Y, Z déplacent le point autour duquel l'objet tourne et change d'échelle ; l'objet reste où il est.
- Les lignes Position, Rotation, Échelle et Pivot tiennent désormais dans le panneau des réglages d'outil.

### Un seul jeu de poignées de transformation partout
- L'outil Déplacer sur le canevas affiche les mêmes flèches X et Y et le même carré central que Déplacer 3D et la scène d'animation ; faites glisser une flèche pour ne déplacer que sur cet axe, ou maintenez Maj pour rester sur l'axe le plus parcouru.
- La scène d'animation utilise aussi les mêmes poignées, et son outil Pivot a désormais des flèches d'axe.
- La rotation 3D fonctionne de la même façon dans l'aperçu 3D (Importer un modèle 3D, Pixel to 3D) et sur les calques 3D : mêmes anneaux X, Y, Z colorés, glisser hors des anneaux fait tourner comme un plateau, et Maj tourne par pas de 15°.
- Déplacer un objet 3D (vue orthographique) le décale désormais de pixels entiers, si bien que sa forme en pixels reste identique où que vous le placiez au lieu de changer avec les positions fractionnaires.
- Un objet 3D déplacé au-delà de son calque n'est plus coupé : le calque s'agrandit pour le contenir, et la partie hors du canevas s'affiche comme les images des autres calques hors du canevas.

### Langue d'interface et guide en turc
- Le turc est désormais fourni avec l'application. Choisissez Türkçe dans Préférences > Général > Langue d'affichage et redémarrez ; un ordinateur réglé en turc démarre en turc.
- Le guide intégré (F1) et le site web (pages d'accueil, de téléchargement et du guide) sont aussi en turc.

### Corrections de Pixel to 3D
- Les modèles de Pixel to 3D ont des arêtes et des coins carrés et nets, y compris avec des lignes droites : seules les vraies pentes et les formes rondes sont inclinées ou lissées, et les faces planes ne sont plus biseautées sur leurs bords.
- Les modèles de Pixel to 3D utilisent beaucoup moins de sommets : les zones planes d'une seule couleur deviennent une grande face (y compris dans les fichiers 3D enregistrés).
- Une ligne droite peu inclinée le long du bord d'une forme pleine ne laisse plus de petits trous dans la face voisine de la pente.
- La liste des faces affiche d'abord les six faces principales (Face avant, Arrière, Gauche, Droite, Dessus, Dessous) ; les calques masqués et les faces intérieures suivent en dessous.
- Les réglages de l'onglet Modèle 3D peuvent être annulés et rétablis (Ctrl+Z, Ctrl+Maj+Z ou Ctrl+Y, et Édition > Annuler quand l'onglet est affiché).
- Édition > Annuler et Rétablir n'agissent que sur l'onglet affiché : dans Pixel to 3D, Modèle 3D et Animation, ils annulent dans cet onglet, et jamais dans le dessin masqué.
- L'onglet Modèle 3D a les mêmes boutons que Pixel to 3D : Enregistrer en fichier 3D…, Ajouter comme calque 3D et Ajouter en pixels. Importer devient Convertir en pixels 2D (bêta).
- L'IA de l'Effect Maker traduit, quand elle le peut, le nom, la description et les noms des réglages d'un effet dans toutes les langues de l'application.
- Boutons renommés : Exporter en pixels devient Ajouter en pixels, Ajouter comme calque devient Ajouter comme calque 3D (aussi dans la fenêtre du modèle 3D), et Rendu en 3D devient Réglages 3D détaillés.
- Couleur seule a une flèche avec Peindre aussi : Cette face seulement, Faces voisines aussi (la peinture passe les arêtes), Face opposée aussi ou Toutes les faces passant ici.
- Nouvelle bascule 3D d'origine à côté d'Afficher la face : l'aperçu 3D montre la forme 3D lisse avant sa conversion en pixels.

## v1.14.163 (2026-12-04)

### Plus de façons de nettoyer la 3D en pixels
- Importer un modèle 3D propose de nouvelles options, toutes désactivées au départ : « Dither » et « Steady » à côté de Niveaux d'ombrage, « Hue shift », « Light convex edges » et « Drop one-frame lines ».
- Dither mélange les niveaux d'ombre voisins en damier 4×4 ; Hue shift pousse les ombres vers le violet et les zones éclairées vers le jaune, comme les rampes de couleurs du pixel art.
- Light convex edges éclaircit les arêtes tournées vers l'extérieur, comme les coins d'une boîte.
- Pour les animations, Steady empêche les limites d'ombre de scintiller d'une image à l'autre et Drop one-frame lines retire les lignes intérieures présentes sur une seule image.

### Clés d'animation pour les images avec leurs propres images
- Une image à plusieurs images a un groupe Animation dans l'inspecteur : choisissez ce qui joue à partir de l'image courante (toutes, une balise du document Chickxel, une image ou une plage), ce qui se passe à la fin (boucle, une fois, aller-retour) et la vitesse.
- Le modifier ajoute une clé d'animation orange à l'image courante ; l'animation repart de cette clé jusqu'à la suivante.
- En dépliant un objet dans la timeline, la ligne Animation montre des barres orange nommant ce qui joue ; les cases avec une clé d'animation sont orange sur la ligne de l'objet.
- L'export vers les moteurs de jeu et l'export d'images suivent ces clés.

### Calques d'objet 3D
- Nouveau calque d'objet 3D (menu Image/Calque ou Nouveau dans la timeline) : choisissez un fichier de modèle 3D dans la fenêtre du modèle 3D, ou cliquez sur Ajouter comme calque dans Pixel to 3D. Le modèle et ses fichiers annexes sont enregistrés dans le projet.
- En sélectionnant le calque, la barre d'outils passe à Déplacer 3D, Pivoter 3D et Mettre à l'échelle 3D. Faites glisser n'importe où sur le canevas pour ne changer que l'image courante ; les réglages d'outil affichent position, rotation et échelle en nombres.
- Chaque image garde sa propre transformation, sans interpolation entre elles, et le résultat est composé et exporté en pixels 2D dans l'ordre des calques.
- Clic droit sur le calque pour Rouvrir le modèle 3D (changer l'apparence, la taille ou le modèle redessine toutes les images) ou Convertir en calque de pixels pour peindre dessus.

### Pixel to 3D : les faces opposées gardent leur part
- Quand les deux faces opposées sont dessinées et que leurs parts découpent le bloc sans vide (moitié-moitié par défaut), modifier l'une ne change plus l'autre : un trou creusé par le haut reste quand on peint le dessous.
- La fenêtre de part reste ouverte quand on change le nombre, a un bouton de fermeture et se ferme en cliquant à nouveau sur la même étiquette.
- Pendant qu'elle est ouverte, l'aperçu 3D étiquette chaque côté avec son nom et son nombre de cases.

### Fenêtre des effets : aperçu pendant le glisser, Maj pour masquer
- Pendant que vous faites glisser une ligne d'effet, ou une case des onglets d'effets ou de préréglages, vers la liste, le canevas, l'aperçu avant/après et la bande d'images montrent déjà le résultat. Échap ou lâcher hors de la liste annule.
- Maintenez Maj en glissant pour déposer l'effet comme enfant de la ligne sous le pointeur : il se place juste après avec Masquer sur l'effet du dessus activé.

### Autres corrections et améliorations
- L'onglet Animation porte (bêta) tant qu'il est en test.

## v1.14.162 (2026-12-03)

### Huit nouvelles langues d'interface
- Le chinois simplifié, le chinois traditionnel, le japonais, l'espagnol, le portugais du Brésil, l'allemand, le français et le russe sont désormais fournis avec l'application. Choisissez-en une dans Préférences > Général > Langue d'affichage, puis redémarrez.
- Au premier lancement, Chickxel choisit la langue qui correspond à celle de votre ordinateur, y compris lorsqu'il s'agit d'une autre variante régionale de la même langue (par exemple, le portugais du Portugal ouvre l'application en portugais du Brésil).
- Ces langues restent modifiables cellule par cellule à l'aide d'un fichier CSV de traduction. Si le texte anglais d'une cellule change lors d'une mise à jour, cette cellule s'affiche en anglais jusqu'à ce qu'elle soit de nouveau traduite.

### Le guide dans ces huit mêmes langues
- Le guide du site web et le guide intégré à l'application (F1) sont traduits dans ces huit mêmes langues. L'application ouvre le guide dans la langue de votre interface, ou le guide en anglais s'il n'en existe pas dans cette langue.
- Les noms des menus et des boutons dans le guide correspondent aux libellés de l'application dans cette langue.

### Pixel to 3D : replier les panneaux latéraux, boîte Canevas dans sa propre fenêtre
- Deux boutons en haut de la barre d'outils de Pixel to 3D replient ou déplient le panneau de gauche et le panneau de palette, comme le bouton Fichiers de l'écran Dessin. L'application mémorise les panneaux que vous avez repliés.
- Le bouton à droite du titre de la boîte Canevas ouvre cette boîte dans sa propre petite fenêtre. Celle-ci reste toujours au-dessus de la fenêtre principale, se masque lorsque vous consultez un autre onglet, et la fermer remet la boîte à sa place.
