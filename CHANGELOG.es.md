# Cambios

Esta es una traducción de CHANGELOG.md (original en inglés) con los mismos encabezados de versión.

## v1.14.165 (2026-12-05)

### Los efectos de script pueden girar y escalar capas de objeto 3D
- Un efecto de script puede declarar `transform(t, ctx, s)` para cambiar la rotación, la escala y la posición de una capa de objeto 3D en cada fotograma; el modelo se vuelve a dibujar con esa pose antes que los demás efectos, así que un objeto 3D que gira o late no necesita claves.
- En otras capas el mismo efecto trata la imagen como una tarjeta plana: la escala X/Y y la rotación se aplican alrededor del pivote (al girar en Y se estrecha y se refleja), y la posición y la escala Z se ignoran.
- Un efecto con `transform` no necesita `render` y siempre recibe la etiqueta `3d` al publicarse. La guía de efectos de la IA y el autocompletado de código conocen la nueva función.
- Las vistas previas de un efecto con `transform` (Creador de efectos, caja de efectos, paquetes) giran un pollito 3D: el pollito de la vista previa sin su contorno marrón, redondeado y tan profundo como ancho, para que se vean sus lados al girar.

### Asas de escala en el modo de transformación
- La transformación de celda y Transformar capa completa muestran ahora las mismas asas que la herramienta de escala del escenario de animación en lugar del marcador del centro de rotación: cuadrados en los extremos de la barra X roja y la barra Y verde, y un cuadrado blanco en el centro.
- Arrastra el cuadrado X o Y para escalar solo ese eje (con Shift, ambos), o el cuadrado central para escalar de forma uniforme.
- Mueve el centro de rotación arrastrando el cuadrado central con Alt; haz doble clic en el cuadrado central para restablecerlo.

### Cambiar el tamaño del canvas de una capa 3D conserva el tamaño del objeto
- Con una capa de objeto 3D seleccionada, cambiar su recuadro con Tamaño del canvas (Ctrl+Alt+C) funciona ahora como en las demás capas.
- Ampliar o reducir solo el margen conserva el tamaño en píxeles y la posición del objeto; estirar o encoger también la imagen agranda o achica el objeto en la misma medida.
- Antes, al agrandar el recuadro el modelo crecía con él.

### Los efectos de la IA siempre llegan en todos los idiomas de la app
- Cuando la IA crea o edita un efecto, ahora siempre añade el nombre, la descripción y los nombres de los ajustes en todos los idiomas de la app, no solo en inglés.
- Los efectos, conjuntos de pinceles de forma y degradados integrados, y los paquetes oficiales de la tienda en línea, muestran ahora sus nombres, descripciones y nombres de ajustes en todos los idiomas de la app.
- Cuando la IA escribe o comprueba un efecto, se le indica qué idiomas faltan, y la comprobación falla hasta que estén todos los idiomas de la app.

### Los efectos de seguir trayectoria funcionan en capas 3D y de partes
- En una capa de partes o de objeto 3D, un efecto que lee otra capa (como seguir una trayectoria) ahora ve y dibuja sobre todo el lienzo como en una capa normal, en lugar de solo el recuadro de la capa más su margen.

### El inspector de animación muestra valores locales o globales
- Los grupos Posición, Rotación y Escala y opacidad del inspector de animación tienen arriba un botón Local/Global. Global muestra y edita los valores en el espacio de la escena, incluidas la posición, la rotación, la escala y la opacidad del padre; Local muestra los valores relativos al padre como antes.
- Las claves siguen guardando valores relativos al padre. Con un padre girado, editar un eje global puede cambiar también los otros ejes locales.
- Se quitaron la casilla de cantidad a sumar y el botón de sumar junto a cada valor de posición y rotación.

### Las animaciones nuevas empiezan sin perspectiva
- Una escena de animación nueva empieza con la Perspectiva de la cámara desactivada, así que Z solo fija el orden de dibujo. Actívala en el grupo Escena.
- Las animaciones guardadas conservan el ajuste con el que se guardaron.

### Botones de exportación a Unity y Godot en la barra inferior
- A Unity… y A Godot… están ahora en el extremo derecho de la barra inferior de animación, en lugar de en su propio grupo del inspector.
- Pasa el ratón sobre cualquiera de los dos botones para ver qué incluye la exportación.

### Renderizar a imagen mantiene los píxeles 1:1
- Las animaciones nuevas se renderizan a escala 1, así que una imagen a escala 1 sale con su tamaño de píxel original. La escala 4 era el valor predeterminado anterior.
- Las imágenes no giradas caen en píxeles enteros al renderizar, así que una imagen colocada entre píxeles ya no se difumina ni agranda el resultado en un píxel.
- Suavizar bordes está ahora desactivado en las animaciones nuevas, así que las imágenes renderizadas conservan píxeles nítidos sin bordes semitransparentes.

## v1.14.164 (2026-12-04)

### Las ventanas de archivos de macOS siguen el idioma de la aplicación
- Las ventanas de abrir y guardar en macOS (botones, barra lateral) ahora aparecen en el idioma elegido en Ajustes en lugar de siempre en coreano.
- Al cambiar el idioma en Ajustes, estas ventanas también cambian tras reiniciar la aplicación. Las fechas y los números dentro de ellas siguen la región del sistema.

### Las capas 3D giran en 3D en Animación
- En Animación, un objeto traído de una capa 3D gira su modelo al rotarlo en X, Y o Z, en lugar de inclinar una imagen plana. Con rotación cero muestra la imagen del documento como antes.
- Las animaciones guardadas conservan el modelo, y las exportaciones a Unity y Godot convierten el modelo girado en una imagen por fotograma.
- Las filas de capas 3D se tiñen de morado en la línea de tiempo y en la jerarquía de Animación, y el icono del cubo es morado.
- La rotación Y gira el modelo en su sitio alrededor del eje vertical del mundo, así que un modelo visto desde arriba gira como un tocadiscos en lugar de inclinarse. X gira alrededor del eje horizontal de la pantalla y Z dentro de la pantalla.

### Los tutoriales 3D coinciden con las pantallas actuales
- Los tutoriales «Convertir 3D en pixel art» y «Crear 3D a partir de píxeles» nombran el botón de conversión exactamente como aparece en pantalla (por ejemplo, «Convertir a píxeles 2D (beta)»).
- En «Crear 3D a partir de píxeles», el paso «Ajustes 3D detallados…» ahora explica que envía el modelo a la pestaña Modelo 3D para elegir el ángulo, la luz y los fotogramas, y un paso nuevo muestra «3D original» y el modo de luz.
- El paso del aspecto del modelo 3D también presenta el modo de luz, Tramado, Desplazar tono y Aclarar bordes convexos.

### Correcciones de textos 3D
- El botón «Ajustes 3D detallados…» de Crear 3D a partir de píxeles ya no se corta en las traducciones.
- El consejo de Desplazar tono ahora dice que las sombras se desplazan hacia el morado, como realmente ocurre.
- Tramado, Estable, Desplazar tono, Aclarar bordes convexos, Quitar líneas de un frame y la pregunta de revertir un efecto integrado están traducidos a todos los idiomas.

### Correcciones de capas 3D y 3D en animación
- En Animación, un objeto 3D girado conserva los efectos de su capa en ese fotograma. Antes, al girarlo se perdían los efectos.
- En las exportaciones a Unity y Godot, los hijos de un objeto 3D que gira también giran con él en el motor.
- Copiar fotogramas completos en los que se borró una celda 3D y pegarlos mantiene el objeto oculto ahí, y trae la posición, la rotación y la escala de ese fotograma.
- Al combinar documentos, las capas 3D con «Luz compartida del documento» comparten una sola luz.
- «Sin luz» ya no añade reflejos del cielo a los materiales brillantes translúcidos.

### Los tiradores de objetos 3D funcionan como en la vista previa 3D y el escenario de animación
- Rotar 3D usa los mismos tiradores que la vista previa del modelo 3D: los anillos X e Y giran con el modelo; arrastra el anillo Y hacia los lados, el anillo X hacia arriba o abajo, el anillo Z exterior en círculo, o fuera de los anillos para rotar libremente. Haz clic en el extremo de un eje abajo a la izquierda para ver desde ese lado, y arrastra el sol o la barra Frente–Trasera para mover la luz de la capa.
- Mover 3D muestra flechas de eje como el escenario de animación: arrastra la flecha X (roja), Y (verde) o Z (azul) para moverte solo en ese eje, o el cuadrado central para moverte en el plano de la pantalla.
- Mantener Mayús al arrastrar el cuadrado central de Mover 3D, Pivote 3D o la herramienta Mover del lienzo mantiene el movimiento en el eje más cercano al arrastre.
- Los tiradores se vuelven amarillos bajo el puntero y mantienen el mismo tamaño con cualquier zoom.

### Los píxeles fuera del lienzo se ven igual en todas las capas
- Con una parte o una capa 3D seleccionada, las partes de todas las capas visibles (incluidos los hijos) que quedan fuera del lienzo ahora se muestran según el ajuste Dibujo fuera del canvas, igual que al seleccionar una capa o un grupo normal. Antes, las demás capas se cortaban en el borde del lienzo.
- Los píxeles propios de la parte seleccionada fuera del lienzo siguen el mismo ajuste en lugar de mostrarse con intensidad completa.

### Copiar y vaciar fotogramas de capas 3D
- Copiar el fotograma de una capa 3D y pegarlo en otro fotograma copia su posición, rotación y escala en lugar de mostrar un error. Al pegarlo en otra capa 3D se redibuja con el modelo de esa capa.
- Eliminar la celda de una capa 3D oculta el objeto solo en ese fotograma. Girar el objeto en ese fotograma, o pegar ahí una celda 3D, lo vuelve a mostrar; cambiar el modelo u otros fotogramas lo mantiene oculto.

### Las capas 3D siguen siendo 3D tras el guardado automático
- El guardado automático ya no pierde los modelos de las capas 3D. Antes, al reabrir un archivo guardado automáticamente las capas 3D aparecían como capas de píxeles normales y se perdían la posición, la rotación y la escala de cada fotograma.

### Paleta abierta en Pixel to 3D
- Pixel to 3D siempre se abre con la columna de la paleta visible, aunque se hubiera plegado la última vez. La columna izquierda sigue recordando si estaba plegada.

### Las herramientas cambian al instante cuando una capa 3D pasa a ser de píxeles
- Convertir una capa 3D en capa de píxeles (o deshacerlo) ahora cambia de inmediato la barra de herramientas y los ajustes de herramienta a los de esa capa, en lugar de mantener los ajustes de herramienta 3D hasta elegir otra capa.

### Luz compartida y modo sin luz para capas 3D
- El Modo de luz (Luz de esta capa, Luz compartida del documento o Sin luz (colores originales)) está en los ajustes de la herramienta de objeto 3D, en el grupo Iluminación de Modelo 3D y en Pixel to 3D. El modo que elijas ahí pasa a la capa al añadirla o aplicarla.
- Las capas con luz compartida usan una sola dirección y brillo de la luz; cambiarla en una capa las redibuja todas en un solo paso de deshacer.
- Sin luz dibuja los colores originales del material y la textura sin sombreado, y los tiradores del sol de Rotar 3D se ocultan.

### Elige qué fotogramas cambia una edición 3D
- Los ajustes de la herramienta de objeto 3D empiezan con Aplicar a: Solo este fotograma, Todos los frames, De este fotograma al final o Del inicio a este fotograma.
- Escribir un número de posición, rotación o escala pone solo ese valor en esos fotogramas; Restablecer y Del fotograma anterior también se aplican a ellos.
- Arrastrar con las herramientas Mover 3D, Rotar 3D y Escalar 3D suma la misma cantidad a cada uno de esos fotogramas, así que se conserva el movimiento entre fotogramas.

### Vista previa de la forma en Pixel to 3D
- Junto a Dirección en los ajustes de forma 3D, una pequeña imagen muestra la forma elegida en ángulo con una flecha amarilla para su dirección (discontinua cuando apunta hacia atrás). Sigue la forma, la dirección, el tamaño superior y el grosor del tubo.

### Escala por eje y pivote movible para objetos 3D
- Escalar 3D tiene tiradores X, Y y Z que estiran a lo largo de los ejes propios del modelo; el cuadrado central sigue escalando de forma uniforme. Los ajustes de herramienta muestran Escala X, Y y Z.
- La nueva herramienta Pivote 3D y los números Pivote X, Y, Z mueven el punto alrededor del cual el objeto gira y se escala; el objeto se queda donde está.
- Las filas Posición, Rotación, Escala y Pivote ahora caben en el panel de ajustes de herramienta.

### Un único conjunto de tiradores de transformación en todas partes
- La herramienta Mover del lienzo muestra las mismas flechas X e Y y el cuadrado central que Mover 3D y el escenario de animación; arrastra una flecha para moverte solo en ese eje, o mantén Mayús para quedarte en el eje en que más te moviste.
- El escenario de animación también usa los mismos tiradores, y su herramienta Pivote ahora tiene flechas de eje.
- La rotación 3D funciona igual en la vista previa 3D (Importar modelo 3D, Pixel to 3D) y en las capas 3D: los mismos anillos X, Y, Z de colores, arrastrar fuera de los anillos gira como un tocadiscos y Mayús gira en pasos de 15°.
- Mover un objeto 3D (vista ortográfica) ahora lo desplaza en píxeles enteros, así que su forma en píxeles es la misma dondequiera que lo coloques en lugar de cambiar con posiciones fraccionarias.
- Un objeto 3D movido más allá de su capa ya no se corta: la capa crece para contenerlo, y la parte fuera del lienzo se muestra como las imágenes de otras capas fuera del lienzo.

### Idioma de la interfaz y guía en turco
- La aplicación ahora incluye turco. Elige Türkçe en Preferencias > General > Idioma de la interfaz y reinicia; un equipo configurado en turco empieza en turco.
- La guía de la aplicación (F1) y el sitio web (páginas de inicio, descarga y guía) también están en turco.

### Corrección de Pixel to 3D
- Los modelos de Pixel to 3D tienen bordes y esquinas cuadrados y nítidos, también con líneas rectas: solo las pendientes reales y las formas redondas quedan en ángulo o suavizadas, y las caras planas ya no se biselan en sus bordes.
- Los modelos de Pixel to 3D usan muchos menos vértices: las zonas planas de un solo color se convierten en una gran cara (también en los archivos 3D guardados).
- Una línea recta poco inclinada a lo largo del borde de una forma rellena ya no deja pequeños agujeros en la cara junto a la pendiente.
- La lista de caras muestra primero las seis caras principales (Frente, Trasera, Izquierda, Derecha, Superior, Inferior); las capas ocultas y las caras interiores van debajo.
- Los ajustes de la pestaña Modelo 3D se pueden deshacer y rehacer (Ctrl+Z, Ctrl+Mayús+Z o Ctrl+Y, y Editar > Deshacer mientras se muestra la pestaña).
- Editar > Deshacer y Rehacer solo actúan en la pestaña que estás viendo: en Pixel to 3D, Modelo 3D y Animación deshacen en esa pestaña, y nunca en el dibujo oculto.
- La pestaña Modelo 3D tiene los mismos botones que Pixel to 3D: Guardar como archivo 3D…, Añadir como capa 3D y Añadir como píxeles. Importar ahora es Convertir a píxeles 2D (beta).
- La IA del Effect Maker ahora traduce el nombre, la descripción y los nombres de ajustes de un efecto a todos los idiomas de la aplicación cuando puede.
- Botones renombrados: Exportar como píxeles ahora es Añadir como píxeles, Añadir como capa ahora es Añadir como capa 3D (también en la ventana del modelo 3D), y Renderizar en 3D ahora es Ajustes 3D detallados.
- Solo color tiene ahora una flecha con Pintar también: Solo esta cara, También caras contiguas (la pintura rodea los bordes), También la cara opuesta o Todas las caras que pasan por aquí.
- Nuevo interruptor 3D original junto a Mostrar cara: la vista previa 3D muestra la forma 3D suave antes de convertirla en píxeles.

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
