# Cambios

Esta es una traducción de CHANGELOG.md (original en inglés) con los mismos encabezados de versión.

## v1.14.163 (2026-12-04)

### Más formas de pulir el 3D a píxeles
- Importar modelo 3D tiene nuevas opciones, todas desactivadas al principio: «Dither» y «Steady» junto a Niveles de sombreado, «Hue shift», «Light convex edges» y «Drop one-frame lines».
- Dither mezcla niveles de sombra vecinos en un damero 4×4; Hue shift lleva las sombras hacia el morado y las zonas iluminadas hacia el amarillo, como las rampas de color del pixel art.
- Light convex edges aclara los bordes que salen hacia fuera, como las esquinas de una caja.
- En animaciones, Steady evita que los bordes de sombra parpadeen entre fotogramas y Drop one-frame lines quita las líneas interiores que aparecen en un solo fotograma.

### Claves de animación para imágenes con sus propios fotogramas
- Una imagen con varios fotogramas tiene un grupo Animación en el inspector: elige qué se reproduce desde el fotograma actual (todos, una etiqueta del documento de Chickxel, un fotograma o un rango), qué pasa al final (bucle, una vez, ida y vuelta) y la velocidad.
- Al cambiarlo se añade una clave de animación naranja en el fotograma actual; la animación empieza de nuevo en esa clave y dura hasta la siguiente.
- Al desplegar un objeto en la línea de tiempo, la fila Animación muestra barras naranjas con lo que se reproduce; las celdas con clave de animación se ven naranjas en la fila del objeto.
- La exportación a motores de juego y la exportación de imágenes siguen estas claves.

### Capas de objeto 3D
- Nueva capa de objeto 3D (menú Fotograma/Capa o Nuevo en la línea de tiempo): elige un archivo de modelo 3D en la ventana del modelo 3D o pulsa Añadir como capa en Pixel to 3D. El modelo y sus archivos auxiliares se guardan dentro del proyecto.
- Al seleccionar la capa, la barra de herramientas cambia a Mover 3D, Rotar 3D y Escalar 3D. Arrastra en cualquier parte del lienzo para cambiar solo el fotograma actual; los ajustes de herramienta muestran posición, rotación y escala como números.
- Cada fotograma guarda su propia transformación, sin rellenar los intermedios, y el resultado se compone y exporta como píxeles 2D en el orden de las capas.
- Haz clic derecho en la capa para Volver a abrir el modelo 3D (cambiar el aspecto, el tamaño o el modelo redibuja todos los fotogramas) o Convertir en capa de píxeles para pintar en ella.

### Pixel to 3D: las caras opuestas conservan su parte
- Cuando ambas caras opuestas están dibujadas y sus partes dividen el bloque sin hueco (mitad y mitad por defecto), editar una ya no cambia la otra, así que un agujero excavado desde arriba se mantiene al pintar la de abajo.
- La ventana de la parte sigue abierta al cambiar el número, tiene botón de cerrar y se cierra al volver a pulsar la misma etiqueta.
- Mientras está abierta, la vista previa 3D rotula cada lado con su nombre y número de celdas.

### Ventana de efectos: vista previa al arrastrar, Mayús para recortar
- Mientras arrastras una fila de efecto, o un cuadro de las pestañas de efectos o preajustes, a la lista, el lienzo, la vista antes/después y la tira de fotogramas ya muestran el resultado. Esc o soltar fuera de la lista lo cancela.
- Mantén Mayús al arrastrar para soltar el efecto como hijo de la fila bajo el puntero: queda justo después con Recortar al efecto superior activado.

### Otras correcciones y mejoras
- La pestaña Animación lleva (beta) mientras se sigue probando.

## v1.14.162 (2026-12-03)

### Ocho idiomas más para la interfaz
- La aplicación ahora incluye chino simplificado, chino tradicional, japonés, español, portugués de Brasil, alemán, francés y ruso. Elija uno en Preferencias > General > Idioma de la interfaz y reinicie la aplicación.
- La primera vez que se abre, Chickxel elige el idioma que coincide con el de su computadora, incluso si se trata de otra región del mismo idioma (por ejemplo, si su computadora está en portugués de Portugal, la aplicación se abre en portugués de Brasil).
- Estos idiomas aún se pueden editar celda por celda con un CSV de traducción. Si el texto en inglés de una celda cambia con una actualización, esa celda se muestra en inglés hasta que se vuelva a traducir.

### La guía en los mismos ocho idiomas
- La guía del sitio web y la guía integrada en la aplicación (F1) están traducidas a los mismos ocho idiomas. La aplicación abre la guía en el idioma de su interfaz o, si no está disponible en ese idioma, la abre en inglés.
- Los nombres de los menús y botones que aparecen en la guía coinciden con las etiquetas de la aplicación en ese idioma.

### Pixel a 3D: plegar paneles laterales, cuadro Canvas en su propia ventana
- Dos botones en la parte superior de la barra de herramientas de Pixel a 3D contraen o expanden el panel izquierdo y el panel de la paleta, como el botón Archivos en la pantalla Dibujar. La aplicación recuerda cuáles plegaste.
- El botón a la derecha del título del cuadro Canvas abre ese cuadro en su propia ventana pequeña. Siempre permanece por encima de la ventana principal, se oculta mientras miras otra pestaña y, al cerrarla, el cuadro vuelve a su lugar.
