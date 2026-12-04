# Changes

Ceci est une traduction de CHANGELOG.md (original en anglais) avec les mêmes titres de version.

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
