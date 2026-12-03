# Changes

Ceci est une traduction de CHANGELOG.md (original en anglais) avec les mêmes titres de version.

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
