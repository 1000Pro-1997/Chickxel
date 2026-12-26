# Cambios

Esta es una traducción de CHANGELOG.md (original en inglés) con los mismos encabezados de versión.

## v1.14.175-beta.1 (2026-12-26)

### VFX (beta)
- Crea efectos de partículas en el editor y previsualízalos en tiempo real.
- Añade VFX a las animaciones y expórtalos a Unity o Godot como fotogramas de píxeles o partículas del motor.

### Errores conocidos
- Puede producirse un error al exportar VFX.

## v1.14.174 (2026-12-24)

### Los efectos pesados ya no congelan la app
- Añadir un efecto lento (como un efecto de script) o cambiar sus valores ya no deja la app sin responder; la miniatura de la lista de archivos de un documento sin guardar se crea en un hilo de trabajo.
- Mientras se calcula un fotograma, su parte de la barra de efectos en la línea de tiempo se oscurece y se va llenando desde la izquierda según avanza.
- La capa de guardado y exportación tiene un botón **Cancelar** (o Esc). Al cancelar un guardado, el archivo anterior queda como estaba y el documento sigue marcado como modificado.
- Al guardar se reutiliza como miniatura el primer fotograma que el editor ya calculó, así los efectos pesados no se calculan una segunda vez.
- Un efecto de script pesado pero que termina (como Líneas en remolino en un lienzo grande y lleno) ya no se detiene a medias por ejecutar demasiadas instrucciones: los cálculos del lienzo, el guardado y la exportación, que muestran el progreso y se pueden cancelar, permiten 10 veces más instrucciones.

### Ajustes de rendimiento: memoria, cálculo en paralelo y caché en disco
- Preferencias tiene una nueva pestaña **Rendimiento**. Ninguna opción cambia las imágenes resultantes.
- **Reutilizar arrays grandes y liberar la memoria sin usar**: los efectos de script reutilizan sus arrays de números grandes en vez de crear otros en cada fotograma, y tras 2 segundos sin calcular la app devuelve al sistema la memoria que no usa.
- **Cálculo en paralelo** define cuántos fotogramas y miniaturas se calculan a la vez. Automático ahora también mira la memoria (una tarea por cada 2 GB), así los equipos con poca memoria calculan menos a la vez en lugar de quedarse sin ella.
- **Caché en disco** guarda en la carpeta temporal los fotogramas que ya no caben en el presupuesto de memoria y los vuelve a leer en vez de recalcularlos. Tiene un tamaño máximo y un botón para vaciarla, y se borra al cerrar la app.

### Otras correcciones y mejoras
- En instalaciones de Windows de la época de Gpixel, el navegador preguntaba si abrir "Gpixel" para los enlaces de Chickxel; ahora dice Chickxel.

## v1.14.173 (2026-12-24)

### Motores de pincel, acumulación, modos de fusión y curvas de entrada
- Los pinceles tienen un **Motor**: Sello, Cerdas (pelos que se secan), Cinta (una plumilla plana continua), Boceto (líneas extra a puntos cercanos) y Partículas (chispas que saltan y caen).
- **Acumulación** oscurece las zonas superpuestas según el flujo, y **Aerógrafo** sigue rociando aunque no muevas el lápiz. Cada pincel puede usar un modo de fusión (Multiplicar, Trama, Superponer, Sumar, Oscurecer, Aclarar, Detrás, Color) y **Mezcla de pintura** arrastra el color de debajo.
- Las texturas se pueden escalar, girar e invertir (líneas giradas = sombreado de trazos) o salir de una imagen. Un pincel puede estampar varias formas en orden o al azar, y el **Pincel doble** pinta solo donde se superpone un segundo sello, o lo recorta.
- Los **Vínculos de entrada** unen presión, velocidad, distancia, desvanecimiento, dirección del trazo, azar, inclinación o giro del lápiz con tamaño, opacidad, flujo, ángulo, redondez, dispersión, tono, saturación, brillo o color secundario mediante una curva. Haz clic en la curva pequeña para editarla en grande.
- Los paquetes de pinceles que usan estos ajustes necesitan la app 1.14.173 o posterior.

### IA de pinceles y pinceles predeterminados como recibidos del sitio web
- Taller › **Pinceles** tiene un panel de **IA**: describe un pincel y la IA ajusta sus valores y los refina mirando trazos de muestra.
- Los siete pinceles predeterminados ahora son pinceles oficiales recibidos (icono de globo), como los del sitio web, y pueden actualizarse. Los predeterminados sin cambios de versiones anteriores se sustituyen por ellos; **Restaurar pinceles predeterminados** en el gestor de recursos devuelve los eliminados.
- 21 pinceles oficiales nuevos en el sitio web usan los motores nuevos: cerdas secas, cinta de tinta, lápiz de boceto, chispas, aguada, hojas que caen, prado, sombreado de trazos, trama de cómic y más.

### Menús contextuales en las listas del Taller
- Las listas de pinceles, formas de pincel, sets de pluma de formas y degradados del Taller, y la lista de sets junto al lienzo al editar un set, tienen menú contextual.
- Usar en la herramienta, renombrar, duplicar, exportar, publicar, copiar a tus recursos, **Actualizar a la última versión** para recursos del sitio web, mostrar en el gestor de recursos y eliminar.
- Cambiar de degradado, forma de pincel o set en el Taller ya no pide guardar cambios que no hiciste.

## v1.14.172 (2026-12-22)

### Taller: pinceles, sets de pluma de formas y degradados
- La pestaña **Creador IA** ahora es **Taller**, con las páginas **Efectos**, **Formas de pincel**, **Pinceles**, **Pluma de formas** y **Degradados**.
- **Pinceles**: elige y edita un pincel y pruébalo en una zona de prueba (cuentan presión y velocidad). También puedes renombrar, exportar y publicar; los cambios se guardan al momento.
- **Pluma de formas**: crea un set desde el lienzo, una selección, una celda o PNG, reordena o borra formas, mira la vista previa del trazo y úsalo en la herramienta o publícalo.
- **Degradados**: edita paradas de color y opacidad, interpolación, espacio de color y tramado viendo una franja y muestras de píxeles; luego guarda, úsalo en la herramienta Degradado o publícalo.
- Al guardar por primera vez algo nuevo, el botón de publicar de esa página brilla una vez para sugerirlo. La herramienta Pincel tiene **Crear pincel…** y la fila de forma personalizada **Crear forma de pincel…**, que abren el Taller.

### Otras correcciones y mejoras
- Si el sistema no puede abrir el diálogo de archivos, ahora se explica el motivo en lugar de no pasar nada (en Linux, con un aviso sobre el portal de escritorio).

## v1.14.171 (2026-12-22)

### Se puede desactivar afinar inicio y final
- El grupo Dinámica de la herramienta Pincel tiene la casilla **Afinar inicio y final**. Desactivada, el grosor solo sigue la presión y la velocidad, así que al levantar apretando fuerte el final queda grueso.
- Al activarla de nuevo vuelven las últimas longitudes de afinado.

### Los recursos recibidos no se pueden exportar sin cambios
- Los efectos, degradados, sets de sellos y pinceles recibidos del sitio web o de un archivo de paquete no se pueden exportar si no los cambiaste, ni tampoco las copias solo renombradas. Una vez cambiados, puedes exportarlos como tuyos.
- Al exportar varios, se omiten los recibidos sin cambios y se indica cuántos.

### El chat de IA busca y usa efectos y pinceles del sitio web
- Con **Buscar recursos en el sitio web** activado (herramientas disponibles de la configuración de dibujo con IA, activado por defecto), la IA busca un efecto o pincel del sitio que encaje con lo que pediste y muestra una tarjeta sobre el campo de texto: vista previa, por qué encaja, **Descargar** / **No, gracias** y **Ver en el sitio web**.
- Si lo descargas, la IA dibuja con él (añade el efecto o pinta trazos con el pincel). Estas descargas también cuentan como descargas y vistas del recurso.
- Al terminar aparece la tarjeta **¿Te gustó el recurso?**; **Me gusta** le da me gusta en el sitio (requiere iniciar sesión).
- La IA ahora también puede pintar con tus pinceles (el mismo motor que la herramienta Pincel).

### Formas, bandas, bloques y degradados sucios en la herramienta Degradado
- La herramienta Degradado tiene grupos nuevos: **Forma** (lineal, reflejado, radial, diamante, cuadrado, ángulo; repetir, repetir en espejo, invertir colores), **Bandas y bloques** (pasos de color nítidos; un color por bloque cuadrado), **Sucio** (fuerza, tamaño de mancha, estilo grano/nube/rayado, semilla con botón de nuevo patrón) y **Dónde pintar**.
- **Dónde pintar** permite pintar solo dentro del rectángulo arrastrado, conservar las zonas transparentes (pintar solo sobre el dibujo y mantener su opacidad) y mezclar sobre el dibujo en vez de reemplazarlo.
- **Quitar todos los efectos** vuelve a un degradado lineal simple.

### Formas de pincel personalizadas
- El grupo Pincel del Lápiz (también usado por el lápiz degradado, sobreexponer/subexponer, tramado, pincel de reemplazar color y contornos de formas; no por el Borrador) y el grupo Punta de la herramienta Pincel tienen una cuarta forma, **Personalizado**: elige una forma de imagen debajo y el pincel estampa esa forma al tamaño del pincel. **Usar transparencia** decide si las partes semitransparentes pintan más claro o por completo.
- **Crear forma** convierte la selección, la celda actual o un archivo PNG en tu propia forma (hasta 64 px por lado); publícala desde **Gestionar formas…** (Gestor de recursos › Pinceles) como cualquier recurso.
- El sitio web tiene una nueva pestaña de formas de pincel con 12 formas oficiales. Un pincel que usa una forma personalizada la lleva consigo al compartirse.
- Vienen 12 formas predeterminadas: estrella, corazón, hoja, mata de hierba, salpicadura, nube suave, destello, cerdas, grano de tiza, anillo, gota de lluvia y copo de nieve. La vista previa muestra la forma junto a trazos continuos horizontal, ondulado y vertical hechos con ella.

### Creador IA: formas de pincel
- La pestaña **Creador de efectos** ahora es **Creador IA**, con las páginas **Efectos** y **Formas de pincel**.
- En **Formas de pincel**, dibuja una forma píxel a píxel (botón izquierdo pinta, derecho borra, Opacidad para píxeles semitransparentes, hasta 64 px por lado). Empieza desde la celda del dibujo abierto o elige una forma recibida o guardada para editarla.
- Pide al panel de IA algo como «una hoja de arce pequeña» y la IA dibuja la forma y la ajusta mirando un trazo de muestra. Deshacer recupera la forma anterior.
- **Guardar** la añade a la lista de formas personalizadas del Lápiz y el Pincel; **Usar en el Lápiz** la aplica al momento y **Publicar…** la sube al sitio web.

## v1.14.170 (2026-12-22)

### Herramienta Pincel con pinceles personalizados
- La nueva herramienta **Pincel** (en el hueco del Lápiz) pinta con pinceles que configuras: forma de la punta, tamaño, espaciado y textura (puntos de aerosol aleatorios o un patrón Bayer fijo), opacidad y borde suave.
- Los pinceles pueden afinarse al inicio y al final del trazo, cambiar tamaño y opacidad con la presión del lápiz y tamaño con la velocidad, y variar posición, tamaño, tono, saturación y brillo. El color puede ser el principal, el secundario, uno de los dos al azar o cambiar a lo largo del trazo.
- Incluye seis pinceles iniciales. **Gestionar pinceles…** abre el nuevo filtro Pinceles del Gestor de recursos, donde creas, duplicas, renombras, importas y exportas pinceles (`.chickxel-brush`) y los compartes con **Publicar en línea**.
- La tienda de recursos del sitio web tiene una pestaña Pinceles con 26 pinceles oficiales (los seis iniciales más rotulador fino, marcador, tiza, carboncillo, aerógrafo, tramados, pinceles de dispersión y más), cada uno con vista previa del trazo y una breve descripción.

![Trazos con los seis pinceles iniciales](https://1000pro-1997.github.io/Chickxel/assets/changelog/brushes.gif)

### Estabilizador, Relleno con lazo y Difuminar
- El **Estabilizador** (0–10) suaviza los trazos del Lápiz, el Pincel, el Borrador y otras herramientas de arrastre; la línea te alcanza al detenerte y termina donde sueltas.
- **Relleno con lazo** (en el hueco de Relleno) rellena el interior de la forma que arrastras.
- **Difuminar** (en el hueco de Aclarar/oscurecer) funciona como en Photoshop: recoge el color y lo arrastra; llega más lejos con más intensidad y tamaño, y la presión del lápiz baja la intensidad. **Empujar píxeles** mueve píxeles sin crear colores nuevos, como licuar.

![Difuminando sobre cuatro franjas de color](https://1000pro-1997.github.io/Chickxel/assets/changelog/smudge.gif)

![Relleno con lazo con los botones izquierdo y derecho](https://1000pro-1997.github.io/Chickxel/assets/changelog/lasso-fill.gif)

## v1.14.169 (2026-12-19)

### Puntos de forma y manejadores en el gráfico de animación
- En la vista de gráfico, entre las claves aparecen pequeños círculos huecos (puntos de forma) sobre la curva. Arrástralos para dar forma a ese tramo; con Shift se mueven solo en una dirección.
- Haz clic en una clave o un punto de forma para ver sus manejadores y arrastra un extremo para cambiar la pendiente y la longitud, como en el editor de curvas de Unity o en Blender. Shift mantiene la longitud y Alt mueve solo ese lado.
- Los manejadores pueden ser libres, alineados, simétricos o (en puntos de forma) automáticos. El submenú **Manejadores** de la clave también los suaviza, aplana o endereza.
- Haz clic derecho en la curva para **Añadir punto de forma aquí** y en un punto de forma para eliminarlo o restablecer el tramo. La exportación a Unity conserva la forma y la de Godot la convierte en una clave por fotograma.

### Más formas de curva y desplazamiento de la línea de tiempo
- Las formas del menú de la clave pasaron al submenú **Curva**, con seis nuevas: entrada, salida y entrada-salida cúbicas, retroceso y rebase, inicio elástico e inicio con rebote.
- La rueda sobre las claves ahora desplaza en horizontal; Shift+rueda desplaza en vertical, Ctrl (Cmd)+rueda amplía los fotogramas y Alt+rueda amplía los valores del gráfico.
- Arrastrar con el botón central mueve la línea de tiempo.

### No se suben imágenes vacías
- **Subir a la galería** se detiene con un aviso si una imagen está vacía (todos los píxeles transparentes o de un solo color, en todos los fotogramas de un GIF), para no publicar por error un lienzo nuevo sin tocar.
- **Publicar en línea** muestra un error si la vista previa de la lista está vacía. Una vista previa animada pasa si algún fotograma muestra algo.

### Textos en indonesio, vietnamita y tailandés
- Las pantallas en indonesio, vietnamita y tailandés muestran sus traducciones; antes aparecían en inglés.

## v1.14.168 (2026-12-07)

### La exportación a Unity reutiliza lo que ya exportan los archivos de origen
- Al exportar una animación a Unity ya no se empaqueta otra copia de las imágenes que los archivos .chickxel de origen ya exportan: también se usa un atlas de capas PNG sin motor (pasado a Unity en su sitio, conservando el guid que le dio Unity) y el PNG simple de un documento con una capa y una skin.
- Mover un pivote en la animación ya no crea una copia: el objeto sigue usando el sprite de origen y su SpriteRenderer va en un hijo Sprite desplazado según la diferencia.
- Si falta algo, una ventana muestra qué se hará con cada archivo de origen (exportar de nuevo, pasar a Unity, añadir capas y skins, o crear solo si no hay nada que usar) y qué objetos irían al atlas propio de la animación, con Exportar a los orígenes resaltado.

### Nombres de archivo coreanos en macOS
- Los archivos que Chickxel guarda y exporta en macOS usan nombres coreanos compuestos, así que Unity y otras herramientas ya no muestran las letras separadas.
- Volver a guardar un archivo antiguo también corrige su nombre y su .meta.

### Nombres de animación y filas de exportación
- Una animación nueva toma el nombre del documento de origen en lugar de "Capa 1", tanto en la ventana de guardar como en los nombres de exportación; las filas que conservaban el nombre predeterminado siguen al nombre del archivo al guardar.
- Las filas nuevas de las listas de exportación de Dibujo y Animación empiezan con "generar también al guardar" activado.

## v1.14.167 (2026-12-07)

### La exportación a Unity usa los sprites de los archivos de origen
- Al exportar una animación a Unity ya no se empaqueta una copia propia de las imágenes: el prefab y los clips apuntan a los sprites de capa que exportan los archivos .chickxel de origen. Si faltan o están desactualizados, pregunta si quieres añadir una exportación a Unity a los archivos de origen (con todas las skins y Sprite Libraries cuando hay skins) y la guarda allí. Las imágenes que no se encuentran siguen yendo al atlas propio de la animación.

### Exportaciones de animación fluidas
- Las exportaciones a GIF, APNG, PNG, MP4 y a una pestaña nueva dibujan entre claves como la reproducción Suave del escenario (unos 50 fotogramas por segundo). Desactiva Dibujar entre claves para obtener una imagen por fotograma de la escena. La ventana de exportación ahora tiene los ajustes de imagen (escala, bordes suaves, dibujar entre claves) y su vista previa se reproduce igual.

### Zoom y desplazamiento en las vistas previas
- Desplaza la rueda sobre la vista previa de dibujo o de animación para hacer zoom alrededor del ratón, y arrastra con cualquier botón del ratón para desplazar. El botón de zoom muestra entonces Manual; elegir Ajustar o un múltiplo vuelve a centrar. Un clic sin arrastrar sigue abriendo la ventana grande (izquierdo) o el menú (derecho).

### Vista previa de animación que siempre se reproduce
- Un panel Vista previa encima del inspector en la pestaña Animación se reproduce siempre, aparte de la barra de reproducción: dibuja como el escenario (mismos píxeles, efectos y ajuste Suave) y tiene los mismos botones que la vista previa de dibujo: reproducir/pausa con ajustes de bucle, FPS, zoom y fondo. Elige qué animación muestra; desplaza la rueda para hacer zoom y arrastra para desplazar (el botón de zoom muestra Manual, y elegir Ajustar o un múltiplo vuelve a centrar). Con Fondo de referencia activado, la vista previa muestra esa imagen en el mismo lugar que en el escenario, rodeada del color de fondo elegido. Puedes plegarlo o mostrarlo junto al escenario con el botón de división del extremo derecho de la barra de pestañas de archivos (o en su barra de título), dividiendo el escenario por la mitad.

## v1.14.166 (2026-12-06)

### Las miniaturas de la lista de archivos siguen las ediciones al momento
- La lista de archivos muestra la imagen actual del documento abierto poco después de cada edición, incluidas las que hace la IA mediante MCP, no solo al cambiar de pestaña.
- Un archivo cambiado en el disco ya no conserva su miniatura antigua hasta reiniciar la app.

### Más formas 3D: prismas, pirámides de n lados, sólidos platónicos, cápsulas, tuberías y redondeo
- Las formas 3D de Pixel a 3D añaden Prisma, Sólido platónico, Cápsula y Tubería. Los prismas y las pirámides admiten de 3 a 12 lados (triangular, pentagonal, hexagonal, etc.).
- Sólido platónico crea un tetraedro, octaedro, dodecaedro o icosaedro que llena la caja de la forma.
- Redondeo redondea todas las aristas de una caja o las aristas laterales de un prisma; un prisma de 4 lados mirando al frente se convierte en un rectángulo redondeado.
- Tubería es un cilindro hueco cuyo grosor de pared se ajusta con Tubo.

### Chat de IA con claves de API, Ollama, OpenRouter, Grok y DeepSeek (beta)
- Claude, Codex y Gemini también pueden funcionar con una clave de API en lugar de iniciar sesión: pega la clave en la pantalla de inicio de sesión; se guarda solo en este equipo y se pasa a la CLI.
- Nuevas IA en la lista del chat hablan directamente con sus API sin CLI: OpenRouter, Grok (xAI) y DeepSeek con una clave de API, y Ollama con modelos que se ejecutan en este equipo.
- Usan las mismas herramientas del editor que las demás IA; los modelos que manejan mal las herramientas pueden no llegar lejos. DeepSeek no puede ver imágenes.
- Las claves guardadas se pueden quitar en Estado de IA y en Preferencias.
- Cuando se le pide crear u organizar archivos, la IA (chat y conexiones externas) ahora busca un único proyecto de Chickxel ordenado: secuencias como fotogramas con etiquetas y variantes del mismo tamaño (tiles, armas, monstruos) como skins de una capa.

### La IA puede animar: capas de objeto 3D y la pestaña Animación
- La IA (chat y Conexión de IA externa) puede girar, mover y escalar capas de objeto 3D por fotograma, rellenar giros suaves entre dos claves, mover su pivote y añadir archivos de modelo 3D como nuevas capas 3D.
- La IA puede trabajar en la pestaña Animación: añadir imágenes, abrir documentos (las capas 3D se convierten en objetos 3D) u objetos de grupo vacíos, cambiarlos, poner y borrar muchas claves a la vez con suavizado, cambiar los ajustes de la escena, ver fotogramas renderizados y convertir el resultado en una pestaña nueva.
- La IA puede reunir archivos de imagen separados en un documento como skins de una capa (una skin por archivo): las imágenes sueltas se vuelven un fotograma, las hojas de sprites se cortan en fotogramas (cuadrícula detectada automáticamente, o un tamaño o número de celdas dado) y los archivos animados conservan sus fotogramas. El canvas crece y se añaden fotogramas según haga falta.
- Dos grupos de herramientas nuevos en los ajustes de herramientas de la IA, capas de objeto 3D y pestaña Animación, se pueden desactivar como los demás. Cada cambio de la IA en la pestaña Animación es un paso de deshacer allí.

### Indonesio, vietnamita y tailandés
- La app ya se puede mostrar en indonesio, vietnamita y tailandés, así que tiene los mismos 14 idiomas que el sitio web. Elige uno en Preferencias > General > Idioma.
- Los efectos creados por la IA también se traducen a estos idiomas, y la lista de idiomas del efecto muestra el portugués como `pt-BR`, el código que usa la app, de modo que una traducción al portugués se marca como hecha.

### Seleccionar, arrastrar y borrar varios objetos de animación
- En la lista Objetos, Ctrl+clic añade o quita un objeto y Mayús+clic selecciona un rango; arrástralos o bórralos juntos.
- Borrar un padre ahora borra también sus hijos en lugar de subirlos un nivel.
- Pulsar una fila otra vez justo después de seleccionarla inicia un arrastre en lugar de renombrar; haz doble clic y suelta para renombrar.

### Varias animaciones, como caminar y atacar, en un archivo de animación
- Elige y añade animaciones al inicio de la barra de reproducción de la pestaña Animación, como los clips de animación de Unity. Los objetos y la jerarquía se comparten; solo las claves cambian por animación.
- Su menú duplica, renombra, reordena y borra animaciones y define si cada una se repite en los motores de juego. Todo se guarda en un archivo `.chickxel-anim`.
- La exportación a Unity escribe un clip por animación como estados del Animator Controller; la exportación a Godot pone cada una en el AnimationPlayer. La primera de la lista se reproduce por defecto.
- Arrastrar un documento abierto al escenario ahora pone su centro bajo el ratón, igual que al arrastrar un archivo.

### Activar y desactivar objetos de animación con una casilla, con claves por fotograma
- Cada fila de la lista Objetos empieza ahora con una casilla, como activar o desactivar un GameObject en Unity. Desmarcarla oculta el objeto y sus hijos.
- Cambiar la casilla pone una clave en el fotograma actual, así que los objetos pueden aparecer y desaparecer durante una animación. La línea de tiempo lo muestra como una fila Visible que cambia exactamente en sus claves.
- La exportación a Unity la escribe como una curva de GameObject activo (m_IsActive); la exportación a Godot, como una pista visible.

### Exportación de animaciones (GIF, APNG, PNG, MP4), agrupadas en la lista de archivos, y subida a la galería
- Exportar… en la parte inferior de la pestaña Animación escribe cada animación como GIF, APNG, PNG por fotograma o MP4 (requiere ffmpeg). Los archivos se llaman `{nombre de archivo}@{animación}` y van junto al archivo de animación por defecto.
- Los archivos `.chickxel-anim` ahora aparecen en la lista de archivos con una miniatura del primer fotograma, con los archivos exportados agrupados debajo. Al hacer clic en uno se abre en la pestaña Animación (Archivo > Abrir también funciona).
- Subir a la galería con la pestaña Animación visible renderiza la animación seleccionada y la sube como GIF o PNG.

### Elegir skins para los objetos de animación
- Las capas con skins muestran ahora el nombre de la skin actual a la derecha de su fila en la lista Objetos; haz clic para cambiar a otra skin.
- Todas las skins llegan con el mismo tamaño y pivote, así que al cambiar el objeto no se mueve, y se guardan en el archivo de animación.

### Doble clic en la lista de archivos de la pestaña Animación abre el archivo en Dibujar
- Hacer doble clic en una imagen de la lista de archivos de la pestaña Animación ahora cambia a la pantalla Dibujar y la abre. Para añadirla como objeto, arrástrala al escenario o usa Añadir imagen.
- Los archivos de animación (.chickxel-anim) siguen abriéndose en la pestaña Animación con doble clic.

### Plegar el panel de archivos de la pestaña Animación
- El botón de carpeta en la parte superior de la barra de herramientas de la pestaña Animación pliega y despliega el panel Archivos y Documentos abiertos de la izquierda, como el panel de archivos de la pantalla Dibujar. La próxima vez sigue plegado.

### Copiar, cortar y pegar objetos de animación
- En la lista Objetos, Ctrl+C, Ctrl+X y Ctrl+V copian y pegan los objetos seleccionados junto con sus hijos (también en el menú contextual). También se pueden pegar en otro archivo de animación.
- Duplicar (Ctrl+D) ahora copia también los hijos y funciona con varios objetos seleccionados a la vez.
- Los fotogramas clave seleccionados se pueden copiar (Ctrl+C), cortar (Ctrl+X) y pegar (Ctrl+V) en el fotograma actual, con la misma separación, valores y curvas; las claves de un solo objeto se pegan en el objeto seleccionado. También en el menú contextual de las claves.

### Editar en Dibujar para objetos de animación
- Haz clic derecho en un objeto y elige Editar en Dibujar para cambiar a la pantalla Dibujar, abrir el archivo o documento abierto del que vino y seleccionar la capa con el mismo nombre.
- Si no se encuentra su origen, su imagen se abre como una nueva pestaña de documento.

### La reproducción de imágenes en Animación empieza por la primera etiqueta y se mantiene al borrar claves
- Un documento con etiquetas añadido a la pestaña Animación ahora reproduce al principio solo su primera etiqueta. Sin etiquetas reproduce todos los fotogramas como antes.
- Borrar todas las claves de reproducción en el grupo Animación del inspector ahora conserva lo que se estaba reproduciendo (etiqueta, fotograma, rango, bucle y velocidad), igual que borrar las claves de posición conserva la posición.

### Una sola ventana de exportación para animaciones (Ctrl+E)
- En la pestaña Animación, Ctrl+E o Exportar… en la parte inferior elige GIF, APNG, PNG por fotograma, MP4, Unity o Godot en una sola ventana. Los botones separados de Unity y Godot se han movido a ella.

### Botón Animaciones en el panel de importación de Animación
- El panel de importación a la izquierda de la pestaña Animación tiene un nuevo botón Animaciones que muestra solo los archivos de animación (.chickxel-anim). Haz doble clic en uno para abrirlo.

### Los efectos del padre se ven igual en Animación que en Dibujar
- Un efecto en una capa padre con Combinado con hijas (un contorno alrededor de un personaje, por ejemplo) se reparte entre las partes al llevarlo a Animación, como si cada parte se hubiera dibujado con él: un píxel que el efecto cambió va a la parte dibujada allí, y un píxel nuevo alrededor de la imagen (contorno, sombra) va a la parte más cercana. El personaje se ve igual que en Dibujar, y al girar una parte se lleva consigo su propia porción del contorno.
- Aplicar permanentemente ahora funciona también con efectos Combinado con hijas. Los píxeles cambiados se reparten entre las capas hijas de la misma forma (las partes crecen para caber).
- La opacidad de la capa llega como opacidad del objeto en lugar de quedar integrada en la imagen, así que un padre también desvanece a sus hijos.

### Efectos de animación: estela de corte
- Un nuevo botón de efectos bajo el botón de archivos en la barra de herramientas de Animación abre la lista Efectos de animación en la columna izquierda, como la lista de efectos de Dibujar: solo llena la columna, y junto con los archivos la dividen arriba y abajo. Cada efecto muestra una vista previa en movimiento y hay un cuadro de búsqueda. Arrastra un efecto a la fila de un objeto en la línea de tiempo (empieza en ese fotograma) o a un objeto del escenario; con doble clic se añade al objeto seleccionado.
- Estela de corte dibuja una media luna por donde pasó un arma. Por defecto se dibuja suave a resolución de pantalla: un borde exterior brillante y un interior translúcido que se desvanecen. Con Pintar en píxeles de la imagen el mismo aspecto se convierte en pixel art sobre la cuadrícula de píxeles de la imagen: el brillo de cada píxel pasa a ser uno de tres tonos (borde, luz, color de la banda) y el interior translúcido conserva tres niveles de opacidad (35, 65, 100%), sin píxeles sueltos. El color de la banda puede ser un color sólido o un degradado, como los colores de efecto de Dibujar: un degradado va de la cabeza de la estela a la cola o, como un color que cambia con el tiempo, cambia mientras el efecto se reproduce: el borde más nuevo es brillante, las partes más viejas se adelgazan, reciben tramado y se desvanecen unos fotogramas después de que acabe el efecto. Toma como punta el píxel más alejado del pivote del objeto, así que pon el pivote en la empuñadura.
- La IA puede gestionar las animaciones de la pestaña Animación (crear, seleccionar, renombrar, bucle, borrar) y pone un movimiento distinto en su propia animación con nombre en lugar de añadir claves tras la actual.
- Ventana de chat de IA: cuando la ventana es estrecha, los botones Imagen, Adjuntar canvas, Bloc de bocetos y Solo archivo actual se encogen (los iconos se quedan, los nombres se acortan; al pasar el ratón se ven el nombre completo y la descripción), y Enviar siempre se ve entero.
- La pestaña Animación ya no está marcada como beta; ahora lo están los Efectos de animación.
- Los efectos aparecen como barras en la línea de tiempo: arrastra para moverlos, arrastra los extremos para alargarlos, clic derecho o Supr para quitarlos. Los ajustes del efecto (fotogramas, colores, longitud de la estela, inicio de la banda, tramado, delante) aparecen en la parte superior del inspector. Cada animación guarda sus propios efectos, y se dibujan en las exportaciones de GIF, vídeo e imagen.

### Línea de tiempo de animación: fila Todo y marcas de clave
- La fila superior de la línea de tiempo, Todo, reúne las claves de todos los objetos por fotograma. Haz clic en una clave allí para seleccionar (y arrastrar) todas las claves de ese fotograma, o en el nombre para seleccionar todas las claves.
- Los fotogramas que tienen alguna clave llevan una pequeña marca bajo los números de fotograma.

### Animación se reabre donde lo dejaste
- Los archivos de animación se abren en pestañas sobre el escenario, como los documentos en Dibujar. Nuevo y Abrir añaden una pestaña, y cada pestaña guarda su propio deshacer, selección y fotograma.
- Los archivos de animación que estaban abiertos en la pestaña Animación se vuelven a abrir la próxima vez que inicies Chickxel, con la misma pestaña elegida.
- Fondo de referencia y los botones de ajuste se movieron a la barra superior, junto al botón de IA (se quedan sobre el escenario cuando Animación está en su propia ventana).
- Abrir un archivo de animación trae enseguida los cambios de sus documentos vinculados (efectos nuevos, etc.), en lugar de solo después de pasar por Dibujar.

### Los efectos añadidos a una capa con hijas cubren también a las hijas
- Un efecto añadido a una capa que tiene hijas (un personaje, por ejemplo) ahora se aplica desde el principio a la imagen combinada con sus hijas, así que un contorno en el padre rodea a todo el personaje.
- Los ajustes del efecto en Ajustes de herramienta tienen ahora Aplicar a (Solo esta capa · Combinado con hijas), así que puedes cambiarlo sin abrir la ventana Efectos.

### Los ajustes del efecto elegido en la línea de tiempo aparecen sobre los ajustes de herramienta
- Elegir un efecto en la línea de tiempo ahora muestra sus ajustes en la parte superior del panel Ajustes de herramienta, así que no hace falta desplazarse hacia abajo para encontrarlos.

### Los objetos de animación siguen vinculados al documento del que vinieron
- Cambiar la imagen o el pivote de una capa en Dibujar ahora se ve al momento en los objetos de animación tomados de ese documento (no hace falta volver a arrastrarlo). Un pivote movido deja la imagen donde está.
- Cambiar un pivote en Animación cambia también el pivote de esa capa (un documento que no está abierto se abre en una pestaña de Dibujar; lo guardas tú).

### La exportación de animaciones usa una lista de exportación, como Dibujar
- La ventana Exportar de animación (Ctrl+E) ahora se parece a la de Dibujar: la lista de exportación a la izquierda, formato, nombre, ubicación y animaciones en el centro, y una vista previa en reproducción a la derecha.
- La lista se guarda en el archivo de animación, y las filas con la casilla marcada se regeneran cada vez que guardas (Ctrl+S).

### Sacar la línea de tiempo de animación a su propia ventana
- El botón Desacoplar en el extremo derecho de la barra de reproducción de Animación mueve la barra de reproducción y la línea de tiempo a su propia ventana para que puedas agrandarlas (el escenario ocupa todo el panel central). Cierra la ventana para devolverlas.

### Vistas previas de skins también en la pestaña Animación
- La etiqueta de skin de un objeto de animación abre ahora el mismo menú que la etiqueta de skin de la línea de tiempo. Con Mostrar como vistas previas activado, cada skin es una tarjeta con imagen para elegir (ambas comparten el ajuste).

### Los botones responden al primer clic con una lista desplegable abierta
- Con una lista desplegable o una lista de sugerencias de nombre abierta, hacer clic en otro botón cerraba la lista pero no hacía nada más, así que hacía falta un segundo clic. Ahora el clic cierra la lista y pulsa el botón.
- La misma corrección se aplica al globo de tiempos de la pestaña Animación, al globo de imagen del chat de IA y a los menús de tile y autotile del panel de tilesets.

### Añadir una imagen desde el chat de IA o Pixelate cambia a la pestaña Dibujar
- Añadir como capa nueva en el chat de IA y Aplicar en Pixelate ahora cambian a la pestaña Dibujar cuando se muestra otra pestaña, así que el modo de transformación de la imagen añadida está en pantalla al momento.
- Si no hay nada abierto, la imagen se abre igual como un documento nuevo en la pestaña Dibujar.

### Nombres completos de etiquetas al pasar el ratón en la línea de tiempo
- Cuando el nombre de una etiqueta no cabe en su caja en la franja de etiquetas de la línea de tiempo, al pasar el ratón por la etiqueta se ve el nombre completo en un tooltip.
- Los nombres que caben no muestran tooltip, y al pulsar la etiqueta se oculta hasta que el ratón se vuelva a mover.

### La reproducción repite los fotogramas seleccionados
- Con dos o más cabeceras de fotograma seleccionadas en la línea de tiempo (arrastrar, Mayús+clic o Ctrl+clic), la reproducción repite solo esos fotogramas; los que no están seguidos se reproducen en orden.
- Una etiqueta seleccionada sigue teniendo prioridad, con su dirección y su ajuste de reproducir una vez. Seleccionar cels o capas, o un solo fotograma, vuelve a reproducir todos los fotogramas.
- Cambiar la selección durante la reproducción actualiza el bucle al momento.

### Ajustes de reproducción de la vista previa: reproducir una vez, un número fijo, pausa al final
- La flecha junto al botón de reproducir de la vista previa abre los ajustes de reproducción. Por defecto sigue repitiéndose sin fin.
- Reproducir una vez reproduce una pasada desde el primer fotograma en cada pulsación y se detiene; Número fijo reproduce esa cantidad de pasadas.
- Pausa (ms) en Tras el último fotograma muestra el último fotograma ese tiempo más antes de volver al principio. Los ajustes se guardan con la app.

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
