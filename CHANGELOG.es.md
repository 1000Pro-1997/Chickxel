# Cambios

Esta es una traducción de CHANGELOG.md (original en inglés) con los mismos encabezados de versión.

## v1.14.182 (2027-01-02)

### Atajos de tamaño del lienzo y transformación a la vista en el lienzo
- Mientras cambias el tamaño del lienzo o transformas, abajo a la izquierda del lienzo se ven indicaciones: arrastrar un tirador también estira el dibujo, y arrastrarlo con el botón derecho solo cambia el tamaño.
- Con píxeles seleccionados, en el mismo lugar se ven los atajos para cambiar el tamaño y girar: Ctrl+T para la selección y Alt+Shift+C para la selección en todos los frames. Los atajos que hayas cambiado aparecen tal como los definiste.

### Más formas de abrir el tamaño del lienzo
- Hay botones nuevos, **Tamaño del lienzo** y **Transformar toda la capa**, al final de la barra de herramientas izquierda. Solo aparecen cuando la ventana es lo bastante alta.
- También puedes elegir **Tamaño del lienzo…** en el menú del clic derecho de la vista previa y de las pestañas de documento.

### La herramienta Región ahora se llama Hitbox
- La herramienta, la ventana y los menús se llaman ahora **Hitbox** o **Hitboxes**. El uso, tus atajos y los archivos guardados no cambian.
- La guía de uso también emplea el nombre nuevo e incluye una imagen de un frame de ataque.

## v1.14.181 (2027-01-02)

### Poner huesos y animar pidiéndoselo a la IA
- Pide en el chat de IA, por ejemplo, «Pon huesos a este personaje y haz animaciones de caminar y correr», y la IA pone huesos en un dibujo de perfil y crea animaciones de reposo, caminar y correr en un documento nuevo. El dibujo original no cambia.
- Antes de crear la animación, la IA puede ver los huesos y los fotogramas como imágenes y corregir partes mal separadas y articulaciones desplazadas.
- Esta función aún se está puliendo, así que su nombre lleva ahora la etiqueta beta: **Editar > Poner huesos y animar (beta)…**

## v1.14.180 (2027-01-02)

### Pon huesos a un solo dibujo de perfil y anímalo para caminar y correr
- **Editar > Poner huesos y animar…** encuentra el cuerpo, la cola, los brazos, las piernas y los huesos en un dibujo de perfil y crea el movimiento que elijas (En reposo, Caminar o Correr) como un documento nuevo. Con **Crear las tres** activado, crea las tres en un documento con las etiquetas `idle`, `walk` y `run`, listas para probar en la Prueba de movimiento.
- Distingue por sí solo entre cuatro patas y dos y hacia dónde mira el personaje, y copia la pierna cercana, más oscura, cuando la lejana no está dibujada. Arrastra articulaciones o pinta partes para corregir el resultado.
- Mueve los píxeles originales sin crear colores nuevos, y los pies apoyados no resbalan. Los resultados de la revisión muestran deslizamientos, pies en el aire y cortes, y a qué velocidad mover el personaje en un juego (px por segundo).

![Caminar y correr hechos con un pollito de perfil](https://1000pro-1997.github.io/Chickxel/assets/changelog/sprite-rig.gif)

### Movimientos integrados y hojas por dirección al importar modelos 3D
- El botón **Movimientos** de la ventana de importación aplica movimientos integrados como caminar, correr y atacar a un modelo con esqueleto humanoide, aunque sus huesos tengan otros nombres. Sin modelo, empieza con el maniquí.
- **Direcciones** (1–16) renderiza el mismo movimiento desde varias direcciones con una etiqueta por dirección (`walk_down`, `walk_left` …), y la hoja se exporta con una fila por dirección. Nuevo preajuste **Hoja de caminata en 8 direcciones, 64 px**.
- **En el sitio** mantiene en su lugar los movimientos que avanzan, y **Número fijo de frames** reparte un ciclo en ese número de frames por igual, sin repetir el primero al final.

![Caminata en 8 direcciones del maniquí](https://1000pro-1997.github.io/Chickxel/assets/changelog/model-directions.gif)

### La guía explica las novedades y lista los efectos y pinceles oficiales de la tienda
- La guía (web y F1) ahora explica Poner huesos y animar, los movimientos 3D integrados y las hojas por dirección, y lista los efectos y pinceles oficiales de la tienda, con imágenes y animaciones nuevas.
- El texto de la guía muestra los mismos iconos que los botones de la app, con los mismos colores, para encontrar fácilmente los botones sin texto.

### Otras correcciones y mejoras
- Se pulieron los nombres de botones y menús en muchos idiomas.
- La cabecera del panel de IA en Taller, Modelo 3D y VFX ahora tiene dos filas, así que el título ya no se superpone con los selectores de IA y modelo.
- Los comentarios del código inicial de un script nuevo ahora están en el idioma de la interfaz.
- La ventana de estado de la IA ya no deja fuera de la vista sus filas inferiores con cuatro tarjetas de CLI; solo se desplaza la lista de tarjetas.
- El aviso de instalación de Antigravity ya no repite el posesivo delante de la cuenta («tu tu cuenta de Google» y similares en otros idiomas).

## v1.14.179 (2027-01-02)

### Google Antigravity en la lista de IA (beta)
- Elige **Antigravity (beta)** en la lista de IA para dibujar y editar con tu cuenta de Google (gratuita o con un plan como Google AI Pro o Ultra). No hace falta ninguna clave de API.
- Usa la CLI de Antigravity (`agy`) instalada en tu ordenador. Si aún no está, la ventana de chat te ayuda a instalarla e iniciar sesión.
- Elige el modelo (Gemini, Claude y otros que ofrezca tu cuenta) y el esfuerzo. El anillo de la parte superior muestra cuánto has usado del límite de tu plan.
- Solo puede usar las herramientas de Chickxel y, cuando se lo pides, la búsqueda web. No puede tocar tus archivos ni ejecutar comandos, y no se mezcla con tus propios ajustes ni tu historial de Antigravity.

### 20 efectos oficiales nuevos en la tienda
- La tienda en línea tiene 20 efectos de script oficiales nuevos: Estrellas de mareo, Zzz dormido, Emote emergente, Aura de curación, Chispa de impacto, Puf de humo, Polvo de aterrizaje, Líneas de velocidad, Burbuja escudo, Círculo mágico, Alma que sale, Letrero de neón, Ordenar píxeles, Desenfoque de movimiento, Paleta retro, Ciclo día-noche, Hormigas en marcha, Reloj de recarga, Enredadera creciente y Metido en el agua.
- Cada uno tiene sus propios ajustes (posición, tamaño, velocidad y colores que puedes convertir en degradados) y su nombre, descripción y ajustes en todos los idiomas de la app.
- También se instalan y funcionan en la versión anterior.

![Pollitos con efectos oficiales de la tienda](https://1000pro-1997.github.io/Chickxel/assets/changelog/store-effects.gif)

### Los efectos de script con tablas de números son más rápidos
- Los efectos de script que guardan números en literales de arreglo, como una tabla de colores al principio (`const PALETTE = [0x1d2b53, …]`) o `[x, y, -1]` dentro de `render`, ahora usan la ruta rápida en lugar del intérprete lento, con el mismo resultado.
- Efectos como Paleta retro, Emote emergente y Estrellas de mareo se dibujan de 30 a 300 veces más rápido.

## v1.14.178 (2027-01-01)

### Arrastra capas anidadas fuera de su grupo
- Al arrastrar una capa por debajo del final de su grupo, o por encima de él, sale del grupo; si sigues arrastrando, sale más niveles.
- Arrastrar a la izquierda sigue sacándola un nivel, y ahora continúa mientras el puntero esté fuera del bloque de cada padre.

![Arrastrar una capa fuera de su grupo](https://1000pro-1997.github.io/Chickxel/assets/changelog/layer-drag-out.gif)

### Botón **Editar imagen** bajo las capturas del chat de IA
- Las capturas del lienzo y las imágenes terminadas del chat de IA tienen ahora un botón **Editar imagen** junto a Insertar imagen.
- Abre la imagen para marcarla: dibuja o añade comentarios y pide a la IA que cambie esas partes (igual que al hacer clic en la imagen).

![Editar una imagen terminada en el chat de IA](https://1000pro-1997.github.io/Chickxel/assets/changelog/chat-edit-image.gif)

### Guía F1 en indonesio, vietnamita y tailandés, y guía actualizada
- La guía F1 y la guía del sitio web ya están también en indonesio, vietnamita y tailandés.
- Páginas nuevas y actualizadas: capítulo de VFX, regiones, modos de fusión y recorte, recuperación, archivos Aseprite y PSD, timelapse, color indexado, exportación por lotes, la terminal y la CLI, y los conjuntos de pinceles y plumas de forma.
- F1 en la herramienta de región y en el Administrador de recursos abre la página correcta.

### Los pinceles recibidos aparecen en la lista
- Los pinceles recibidos de la tienda ya no dejan vacía la lista de pinceles cuando terminan de cargarse después de abrir el panel.

## v1.14.177 (2026-12-30)

### Usa Chickxel desde la terminal con el comando `chickxel`
- Tras abrir Chickxel una vez, el comando `chickxel` funciona en terminales nuevas (PowerShell, cmd, terminales de macOS y Linux), también en la app descargada como ZIP.
- Escribir solo `chickxel` abre la pantalla de terminal: el pollito y el logotipo, comandos para empezar, enlaces al sitio web, Discord, GitHub y la tienda de recursos, y un cuadro de entrada abajo.
- `/export` y `/pixelate` piden el archivo y el formato paso a paso. `/help` muestra todos los comandos agrupados y `/help call` muestra el uso completo de un comando.
- El texto sigue el idioma elegido en Chickxel.

![La pantalla de inicio de Chickxel en una terminal](https://1000pro-1997.github.io/Chickxel/assets/changelog/terminal-home.png)

### Ver y editar proyectos y VFX sin la ventana
- `chickxel call <archivo> <herramienta>` ejecuta cualquiera de las 87 herramientas de edición del chat de IA y de MCP sin la ventana: dibujo y relleno, capas y fotogramas, efectos, mapas de tiles, preajustes y emisores de VFX. Los cambios se guardan.
- `chickxel batch` ejecuta varias herramientas en orden y guarda una sola vez; si una falla, no se guarda nada. `chickxel view` dibuja una imagen, los fotogramas o una vista previa de VFX en la terminal con bloques.
- Agentes de IA como Claude Code o Codex pueden ver el estado actual y editarlo sin abrir Chickxel. `chickxel tools` lista las herramientas y sus argumentos, y `--json` da los resultados en JSON.
- Los destinos son proyectos .chickxel, imágenes como PNG (se guardan al lado como .chickxel), archivos JSON de VFX y tus VFX (`vfx:<nombre>`, listados con `chickxel vfx-list`). `chickxel new` crea un proyecto vacío.

## v1.14.176 (2026-12-28)

### VFX: crea efectos de partículas para motores de juego
- La nueva página **VFX** de la pestaña Taller (justo después de Efectos) crea efectos de juego (explosiones, impactos, tajos, fuego, curaciones, auras, clima …) a partir de emisores, como los sistemas de partículas de Unity y Godot, y los reproduce en vivo mientras cambias los valores.
- Cada emisor tiene emisión (tasa, ráfagas, retardo), tiempo de vida, forma de aparición, dirección y velocidad, gravedad y otras fuerzas, arrastre, ruido, rotación, tamaño y color a lo largo de la vida, una imagen de partícula (formas integradas, la capa actual, los fotogramas del documento o un PNG, con animación de fotogramas), brillo aditivo, estelas y subemisores.
- **Exportar** escribe recursos nativos del motor: un prefab de Unity con un Particle System por emisor, una escena de Godot 4 con nodos GPUParticles2D o una hoja de sprites horneada. Al volver a exportar se conservan las referencias de los archivos.
- Vienen integrados 30 efectos predeterminados (explosión, chispas de impacto, fuego, curación, lluvia, nieve …) como VFX recibidos en la lista de VFX, en el panel de VFX de la pestaña Animación y en el Gestor de recursos. Al editar uno se guarda tu propia copia; **Restaurar VFX predeterminados** en el Gestor de recursos devuelve los eliminados. También hay un panel de IA que crea y ajusta efectos mirando la vista previa.
- Los VFX son recursos: aparecen en el Gestor de recursos y se pueden compartir como archivos o publicar en la tienda en línea.
- Abrir un VFX desde el Gestor de recursos o la pestaña Animación te lleva a esa página. Al desacoplar la pestaña Taller en su propia ventana, la página VFX va con ella, con su propio botón de IA.

![La página VFX de la pestaña Taller](https://1000pro-1997.github.io/Chickxel/assets/changelog/vfx-page.png)

### Estelas, efectos de movimiento e imágenes residuales
- Los nuevos emisores de **Cinta** dibujan el camino que recorre el efecto (tajos de espada, rastros de embestida); **Tasa por distancia** emite a medida que el efecto se mueve (polvo al correr, chispas de pisadas); la textura **Actor (imagen residual)** crea imágenes residuales del objeto al que está unido el efecto.
- La vista previa de VFX puede mover el efecto por un recorrido de tajo, embestida, círculo o caminata para mostrar estos efectos sin arrastrar; los VFX predeterminados Sword Trail, Dash Afterimage, Run Dust, Magic Trail y Footstep Sparks se abren con su recorrido.
- El personaje de la vista previa ahora es el pollito predeterminado de Chickxel Village: camina moviendo las patas y mira hacia donde avanza, y en un tajo sostiene un arma en la mano (espada corta, espada larga, katana, hacha, lanza o bastón mágico) con la estela en la punta de la hoja. Las imágenes residuales copian al pollito. Un control de velocidad (0.25–3×) hace más lentos o más rápidos la caminata, el tajo, la embestida y el círculo; ambos se guardan con el efecto.

### Pestaña Animación: añade VFX a los objetos
- El panel de efectos de la pestaña Animación muestra tus VFX: suelta uno sobre un objeto para añadirlo como un efecto que sigue al objeto (con punto de anclaje, rango de fotogramas y delante/detrás), o mantén Alt o suéltalo sobre una fila de la jerarquía para añadir un objeto VFX hijo con sus propias claves.
- El panel ahora solo muestra VFX; el efecto Estela de corte desaparece. Usa en su lugar el VFX Sword Trail (por defecto se ancla a la punta del arma). Las estelas de corte de los archivos de animación existentes se descartan al abrirlos.
- Los VFX de una animación se exportan con ella: se dibujan en GIF, APNG, PNG de fotogramas y MP4, y se envían a Unity y Godot como describen las dos secciones siguientes.

![Una animación de ataque con VFX reproduciéndose en la pestaña Animación](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx.gif)

### Unity: los VFX se ven en el juego exactamente igual que en Chickxel
- Exportar animación a Unity tiene un nuevo modo de VFX predeterminado, Runtime de Chickxel: la simulación de partículas propia de Chickxel se ejecuta dentro de Unity y dibuja los VFX a partir del movimiento real del objeto, así que un VFX se ve igual al moverse en Unity que al moverse en Chickxel. Los VFX de estela y de cinta siguen siendo estelas, con los mismos píxeles.
- Chickxel coloca el runtime (ChickxelVfxRuntime.dll y el script ChickxelVfx) una sola vez en el proyecto de Unity, en Assets/Chickxel/VfxRuntime, y escribe un archivo de efecto (.bytes) por VFX. En el prefab, cada VFX es un nodo ChickxelVfx bajo su objeto; los clips de animación lo inician y activan y desactivan la emisión.
- Como sigue el movimiento real, un VFX también reacciona cuando tu juego mueve, gira o escala el objeto, no solo durante el clip exportado.
- Los emisores de imagen residual también funcionan; leen el sprite del propietario, así que Chickxel activa Read/Write en el atlas que escribe.
- Fotogramas de píxeles y Partículas del motor siguen disponibles en la lista de VFX de la fila de exportación. Godot aún no tiene runtime y recibe fotogramas de píxeles.

![La misma animación en Unity con el Runtime de Chickxel](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity.gif)

![La misma animación en Unity mientras el código del juego mueve al personaje](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-unity-move.gif)

### Godot y Unity: VFX como fotogramas de píxeles y exportaciones más fieles a la pestaña Animación
- Los VFX pueden ir a Unity y Godot como fotogramas de píxeles: cada VFX se hornea exactamente como lo dibuja la pestaña Animación, un sprite por fotograma de la escena, así que las estelas de píxeles siguen pixeladas y efectos como los pinchos de hielo también se ven al recorrer la ventana Animation de Unity o el editor de Godot. Godot lo recibe por defecto; en Unity, elige "Fotogramas de píxeles" en el cuadro VFX de la ventana de exportación en lugar del Runtime de Chickxel predeterminado. "Partículas del motor" mantiene la exportación anterior como sistema de partículas (editable en el motor, pero se ve distinta).
- Los objetos acercados a la cámara (Posición Z) también se dibujan delante en Unity y Godot, como en la pestaña Animación, así que una espada y su estela ya no quedan ocultas detrás del cuerpo. En Godot el orden también sigue a Z cuando cambia durante una animación.
- Una etiqueta de imagen, una posición u otro valor que no cambia durante una animación pero es distinto en las demás ahora se conserva en esa animación, así que el motor ya no muestra el fotograma de espada de la primera animación ni un valor heredado de la animación anterior.
- Las estelas de cinta ya no dejan un punto redondo en la punta cuando el arma frena. En Godot además se afinan y se desvanecen con la edad como en Chickxel y ya no van un fotograma por detrás.
- Los tiempos de las claves de los clips de Unity se escriben con exactitud, así que al ir a un fotograma en la ventana Animation se ve el sprite de ese fotograma y no, a veces, el anterior.

![La misma animación en Godot 4 con VFX como fotogramas de píxeles](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-vfx-godot.gif)

### Mira los VFX tal como los muestra Unity o Godot
- Un nuevo selector Chickxel / Unity / Godot en la parte superior de la vista previa de VFX y de la pestaña Animación muestra los efectos tal como se ve el efecto exportado en ese motor. Las dos pestañas comparten el ajuste; las exportaciones y las hojas de sprites no cambian.
- Aspecto Unity: las estelas de cinta se afinan a lo largo de su longitud en vez de por edad, la fusión se hace en color lineal como en un proyecto URP (las partes translúcidas se ven más claras), las formas anchas apuntadas en una dirección se reparten como en el sistema de partículas exportado y la pestaña Animación mantiene el orden de dibujo del primer fotograma.
- Aspecto Godot: la emisión por distancia desaparece en las exportaciones de VFX (o se convierte en una tasa constante en las exportaciones de animación), las estelas de partículas sustituyen a la imagen de la partícula, y el arrastre y la velocidad hacia fuera actúan como en la escena exportada.
- Ambos aspectos de motor ocultan los emisores de imagen residual (los motores no tienen esa función) y muestran una ráfaga en el fotograma que le corresponde, incluido el tiempo 0. Las partículas siguen usando números aleatorios distintos en cada motor, así que solo coinciden el estilo, los tiempos y las formas.

### Vista previa fluida del motor en Exportar animación
- En las exportaciones a Unity y Godot, la vista previa de la ventana Exportar animación ahora se reproduce como lo hace el motor: los sprites se mueven, giran y escalan entre celdas de píxel a 50 fotogramas por segundo en vez de saltar un píxel entero cada vez.
- Las exportaciones a GIF, PNG y hoja de sprites siguen mostrando exactamente los fotogramas que se escriben en el archivo.

### La exportación de VFX también escribe la versión en píxeles y funciona al momento
- Exportar un VFX a Unity o Godot ahora también escribe por defecto la **versión en píxeles**: el efecto horneado en fotogramas de píxeles como la vista previa, en una hoja de sprites cortada con una animación y un objeto listo para colocar (un prefab de Unity con SpriteRenderer y Animator, o una escena AnimatedSprite2D de Godot). Sus archivos terminan en `_pixelart`.
- Desactívala con **Exportar también la versión en píxeles** en la ventana de exportación, donde también defines su velocidad de fotogramas. Los archivos de partículas se escriben como antes.
- En el primer uso la carpeta de exportación ya viene rellenada: Assets/VFX de tu proyecto de Unity más reciente, la carpeta vfx de tu proyecto de Godot más reciente o Documents/Chickxel/VFX. Si la carpeta no existe, ahora se muestra un aviso.
- Al cambiar el destino de exportación ya no se queda a veces la lista de archivos del destino anterior.

### Marcadores de evento y de sonido en la pestaña Animación
- La línea de tiempo tiene una fila de eventos en la parte superior. Haz doble clic en un hueco, usa el menú contextual o el botón de bandera de la barra de reproducción para añadir un marcador; arrastra los marcadores como las claves y selecciona varios para copiarlos, pegarlos o eliminarlos (se puede deshacer).
- El inspector define el nombre del marcador seleccionado, su valor (texto, entero o decimal), su tipo (evento o sonido) y su archivo de sonido (WAV, OGG o MP3).
- Durante la reproducción, los marcadores se iluminan cuando el cabezal pasa por ellos y los marcadores de sonido reproducen su sonido. El botón de altavoz de la barra de reproducción apaga el sonido (formatos que se pueden oír: WAV en Windows, WAV y MP3 en macOS, WAV y OGG en Linux).
- Al exportar a Unity se escriben los Animation Events del clip y un script receptor `{name}Events.cs` en el prefab (informa de cada nombre y valor mediante EventFired y onEvent, y reproduce los marcadores de sonido con un AudioSource). Los archivos de sonido se copian en la carpeta de exportación.
- Al exportar a Godot, el nodo raíz de la escena emite la señal `anim_event(event_name, value)` y los marcadores de sonido suenan mediante una pista de audio de un AudioStreamPlayer. Las exportaciones a GIF, APNG, PNG y MP4 no contienen marcadores ni sonido.

![Marcadores de evento y de sonido en la línea de tiempo de la pestaña Animación](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-events.png)

### Animación: vuelve a abrir animaciones de Unity y Godot
- **Abrir archivo de motor** en la pestaña Animación abre como animación nueva la animación de un prefab, clip o controller de Unity, o de una escena de Godot 4 (.tscn). También sirve hacer doble clic en el archivo en el explorador de archivos o soltarlo.
- Trae el árbol de objetos, las claves de posición, rotación, escala, activo y opacidad, los cambios de sprite y varias animaciones. La forma entre claves se convierte en la curva de suavizado equivalente, o en una curva ajustada a mano cuando no hay ninguna.
- Los Animation Events de los clips y las pistas de método y de audio de Godot llegan como marcadores de evento y de sonido. Los archivos exportados desde Chickxel recuperan los nombres, valores y archivos de sonido de sus marcadores; los eventos creados en el motor traen el nombre de su función y un argumento.
- Funciona con archivos exportados desde Chickxel y con prefabs y escenas 2D creados en el motor. Los archivos originales no se modifican; al guardar se crea un archivo de animación de Chickxel.
- Lo que no se puede trasladar, como partículas, skinning con huesos, tinte de sprite y valores de scripts, se omite y se indica una sola vez. Los VFX exportados como fotogramas de píxeles vuelven como un objeto normal que cambia de imagen.

### Animación: botón de grabar
- La barra de reproducción tiene un botón rojo **Grabar**, activado al abrir la pestaña. Mientras está activado, mover, girar o escalar un objeto en el escenario o en el inspector pone una clave en el fotograma actual, como antes.
- Desactívalo para preparar la pose inicial sin crear claves: los valores sin claves cambian su valor inicial, y los valores que ya tienen claves mueven toda su animación en la misma cantidad.

### Panel de importación de la pestaña Animación: pestaña Recientes y pestañas de icono
- Los botones sobre el panel de importación ahora son pestañas solo con icono: Archivos, Animaciones, Documentos abiertos y la nueva Recientes. Pasa el puntero por una pestaña para ver su nombre y qué hace.
- Recientes muestra las imágenes y documentos que añadiste en la pestaña Animación y los archivos de animación que abriste o guardaste allí, seguidos de los archivos abiertos hace poco en la pantalla Dibujar.
- En Recientes, haz doble clic en un archivo para abrirlo, o arrástralo al escenario o pulsa Añadir para añadirlo como objeto.

![La pestaña Recientes del panel de importación de la pestaña Animación](https://1000pro-1997.github.io/Chickxel/assets/changelog/anim-import-recent.png)

### Subidas a la galería desde la pestaña Animación: GIF fluido y el archivo de animación
- Subir a la galería desde la pestaña Animación ahora empieza con un GIF de todos los fotogramas, dibujado con suavidad entre claves a un máximo de 50 fotogramas por segundo. Las animaciones largas usan menos fotogramas por segundo para que todos quepan en el límite de fotogramas de la galería.
- **Compartir también el archivo de animación editable (.chickxel-anim)** sube el archivo de animación, con todas sus animaciones, en lugar de un archivo de dibujo. Se eliminan las rutas de carpetas de este equipo.
- La página de la imagen en chickxel.com ofrece la imagen (PNG/GIF) y el archivo de animación como descargas separadas. El archivo de animación tiene su propio icono y una nota que indica que se abre en la pestaña Animación de Chickxel.

### VFX en la tienda: vistas previas animadas y publicación con el botón de la tienda
- Publicar un VFX ahora crea una vista previa animada: el efecto se reproduce una vez (o un bucle), con el pollito de la vista previa cuando el efecto tiene un movimiento de vista previa o una imagen residual (como en la página VFX), encuadrado para que quepa el efecto entero. Los VFX integrados se actualizan a la versión 1.0.3 con estas vistas previas.
- En la pestaña Taller (incluida su página VFX), el botón de la tienda junto a tu cuenta publica aquello en lo que estás trabajando (el VFX, el efecto, la forma de pincel o el pincel), igual que el botón de publicar de esa pantalla. Su información emergente indica qué se va a subir.
- En las pestañas de herramientas sin nada que publicar (Pixel to 3D, Modelo 3D, Pixelate), y cuando el elemento actual no se puede publicar, el botón está desactivado.

### Abre archivos de Aseprite (.aseprite, .ase)
- Importación de Aseprite (.aseprite, .ase): abrir un documento de Aseprite desde Abrir, arrastrando y soltando o desde el explorador de archivos crea un documento nuevo que conserva capas y grupos, duraciones de fotograma, cels vinculados, etiquetas (nombre, rango, dirección, color), visibilidad, bloqueos, opacidad y cels que sobresalen del lienzo. El archivo original no se toca; al guardar se escribe un archivo .chickxel nuevo.
- Se conservan los 19 modos de fusión de capa, además del modo de fusión y la opacidad de los grupos.
- Los documentos indexados se abren como documentos indexados, con la paleta del documento igual a la paleta del archivo casilla por casilla. La paleta de un documento RGBA pasa a ser la paleta del documento (una lista de colores). Los documentos en escala de grises se convierten a RGBA y las capas de tilemap se aplanan a píxeles.
- Los slices se convierten en regiones (hitboxes): nombre, color, posición y tamaño por fotograma, centro 9-slice, pivote y datos de usuario. Al exportar JSON en formato Aseprite se escriben los mismos slices que en el original. También se conservan los datos de usuario de capas y etiquetas.
- Todo lo que no se pudo importar tal cual (z-index de cels, capas de referencia, píxeles semitransparentes en documentos indexados, datos de usuario unidos al documento o a los cels, etc.) se indica una sola vez justo después de abrir.
- Los archivos de Aseprite aparecen en el explorador de archivos con una miniatura del primer fotograma (modos de fusión incluidos), y Detalles muestra su tamaño y número de fotogramas. Al soltar uno sobre el lienzo se añade la imagen aplanada como capa.

![Un archivo de Aseprite abierto con sus capas y etiquetas](https://1000pro-1997.github.io/Chickxel/assets/changelog/aseprite-open.png)

### Abre documentos de Photoshop (PSD)
- Archivo > Abrir, soltar sobre la ventana y el explorador de archivos ahora abren archivos .psd y .psb como un documento nuevo que conserva las capas. Los grupos se convierten en capas con hijas, y los nombres de capa, la visibilidad, la opacidad y el dibujo fuera del lienzo llegan tal cual.
- Los modos de fusión (18, como Multiplicar, Trama y Superponer) se convierten en modos de fusión de capa, las máscaras de recorte en "Recortar a la capa inferior" y las máscaras de capa en capas de máscara justo encima de la capa que ocultan (incluidas las máscaras de grupo, la densidad de máscara y las máscaras desactivadas). Los modos de fusión que Chickxel no tiene se sustituyen por el más parecido y se indican las capas afectadas.
- Las capas de texto, de objeto inteligente y de relleno se importan como los píxeles guardados en el archivo, y las capas de ajuste se omiten. Lo que no se puede trasladar tal cual, como los estilos de capa y el calado de máscara, se indica una sola vez después de abrir.
- Los documentos RGB, en escala de grises, indexados y de mapa de bits se leen tal cual, los canales de 16 y 32 bits se reducen a 8 bits, y CMYK y Lab se convierten a colores parecidos sin perfil de color.
- Los documentos grandes muestran el progreso mientras se abren y se pueden cancelar. Un lado del lienzo puede medir hasta 16384 píxeles.
- El PSD original nunca se modifica. Al guardar se pregunta dónde poner el archivo .chickxel.
- El explorador de archivos muestra miniaturas de PSD, y al soltar un PSD sobre el lienzo se añade la imagen aplanada como capa.

![Un documento de Photoshop abierto con sus capas](https://1000pro-1997.github.io/Chickxel/assets/changelog/psd-open.png)

### Modos de fusión de capa, recorte y capas de máscara
- Modos de fusión de capa: Multiplicar, Trama, Superponer, Oscurecer, Aclarar, Sobreexponer color, Subexponer color, Luz fuerte, Luz suave, Diferencia, Exclusión, Añadir, Restar, Dividir, Tono, Saturación, Color y Luminosidad. Elige uno en la ventana "Fusión y opacidad…" (clic derecho en el nombre de una capa en la línea de tiempo) y el lienzo se actualiza mientras eliges. Una capa con hijas fusiona todo su subárbol de una vez.
- Recortar a la capa inferior: muestra una capa solo donde está dibujada la capa de justo debajo (clic derecho en el nombre de una capa, o Fotograma·Capa > Fusión, recorte y máscara). Las capas recortadas consecutivas comparten la misma base.
- Capas de máscara: "Añadir máscara" crea una capa de máscara encima de la capa seleccionada; borra para ocultar y dibuja para mostrar. Cualquier capa también se puede convertir en máscara con "Usar como capa de máscara", y la opacidad de la máscara es su intensidad.
- Las filas de capa muestran marcas de fusión, recorte y máscara y el nombre del modo de fusión.
- Las herramientas de IA pueden leer y cambiar el modo de fusión, el recorte y el papel de máscara de una capa (`get_document`, `set_layer`).
- La ventana "Opacidad…" de la capa ahora es "Fusión y opacidad…" y muestra los cambios en el lienzo mientras ajustas (Cancelar los revierte).
- Los documentos que usan modos de fusión, recorte o máscaras se guardan con una versión de archivo más nueva y no se abren en versiones anteriores de Chickxel (los documentos que no los usan no cambian).

![La ventana Fusión y opacidad con la lista de modos de fusión](https://1000pro-1997.github.io/Chickxel/assets/changelog/blend-modes.png)

### Modo de color indexado: edita un color de la paleta y el dibujo lo sigue
- Editar > Modo de color puede pasar un documento a color indexado. El dibujo se guarda solo con la paleta del documento (hasta 256 colores), y al dibujar con cualquier otro color se ajusta al color más cercano de la paleta.
- Haz doble clic en una casilla de la paleta del documento, en la parte superior del panel de color, para cambiar su color; todo lo dibujado con él cambia en todas las capas y fotogramas en un solo paso de deshacer. Arrastra las casillas para reordenarlas.
- Al convertir, elige la paleta entre los colores del propio dibujo, un número reducido de colores o una de tus paletas de la app, con tramado opcional.
- La paleta del documento se guarda en el archivo y se puede copiar a las paletas de la app y desde ellas.

![La paleta del documento de un documento de color indexado](https://1000pro-1997.github.io/Chickxel/assets/changelog/indexed-color.png)

### Limpieza de paleta
- Mira cuántos píxeles usan cada color y luego quita los colores sin usar, combina los colores parecidos u ordena por tono (Editar > Modo de color > Limpiar paleta…).

### Exportación de PNG indexado e importación de PNG con paleta
- Los documentos indexados exportan las hojas y los PNG de fotogramas como PNG indexado (con paleta) de 1, 2, 4 u 8 bits, con números de casilla que coinciden con la paleta del documento. Puedes desactivarlo en la ventana de exportación.
- La exportación a GIF usa la paleta del documento como paleta global.
- Abrir un PNG con paleta crea un documento indexado con esa paleta.

### Hitboxes y puntos de acción (regiones)
- Los documentos de dibujo ahora pueden contener regiones con nombre: cajas para usar como hitboxes y puntos para usar como puntos de acción, como la boca de un arma o la posición de una mano. Con la nueva herramienta Región, arrastra en una zona vacía del lienzo para crear una, arrástrala para moverla y arrastra una esquina para cambiar su tamaño (se ajusta a los píxeles; las regiones pueden quedar fuera del lienzo).
- La forma de una región se define por fotograma con claves. Una clave vale desde su fotograma hasta la clave siguiente, y "Ninguna desde este frame" permite que una hitbox exista solo en los fotogramas de ataque. Las regiones acompañan los cambios cuando añades, mueves o duplicas fotogramas, y cuando redimensionas, volteas o giras el lienzo.
- Fotograma·Capa > Regiones (hitboxes, puntos de acción)… abre una ventana para editar el nombre, el tipo, el color, los datos de usuario y las coordenadas, además de un centro 9-slice y un pivote opcionales. La línea de tiempo marca los fotogramas que tienen una clave de la región seleccionada. Ver > Mostrar regiones activa y desactiva la superposición.
- Las regiones, las etiquetas y las capas pueden llevar datos de usuario (texto libre para que lo lea el código de tu juego).
- Exportación: `meta.slices` y `data` de etiquetas y capas en el JSON en formato Aseprite, objetos BoxCollider2D de tipo trigger (los clips los mueven y los activan y desactivan por fotograma) y objetos de punto en los prefabs de Unity, y nodos Area2D, CollisionShape2D y Marker2D que siguen al fotograma mostrado en las escenas de Godot.

![Una hitbox y un punto de acción en el lienzo con la ventana Regiones](https://1000pro-1997.github.io/Chickxel/assets/changelog/regions.png)

### Exporta tilemaps a Tiled, Unity y Godot
- Archivo > Exportar tiene una nueva opción de motor, Tiled. Las capas de tilemap se escriben como un mapa JSON de Tiled (.tmj) con tilesets (.tsj + PNG de la hoja de tiles).
- Con Unity o Godot seleccionado puedes activar "Exportar también los tilemaps". Unity recibe los sprites de la hoja de tiles, recursos de tile y un prefab con un Grid y Tilemaps; Godot (4.3 o posterior) recibe un recurso TileSet y una escena con nodos TileMapLayer.
- Los volteos y la rotación, los tiles grandes, los tiles animados, las plantas libres, varios tilesets y las plantas ocultas o translúcidas se trasladan, así que el mapa se ve igual en el motor que en Chickxel.
- El margen entre tiles y la extrusión de bordes de la hoja de tiles evitan que se vean costuras entre tiles en el motor.
- "Exportar tileset…" en el gestor de tilesets exporta solo un tileset, sin mapa.
- Al exportar de nuevo se conservan los guid y las referencias de Unity.
- Las reglas de autotiles y las formas de colisión no se exportan (el mapa contiene los tiles resultantes).

![Opciones de exportación de tilemaps en la ventana Exportar](https://1000pro-1997.github.io/Chickxel/assets/changelog/tilemap-export.png)

### Exportación y conversión desde la línea de comandos
- Exporta sin abrir ninguna ventana, desde una terminal, un archivo por lotes o CI: `Chickxel export <file|folder>…`. Sin formato, genera la lista de exportación guardada en cada proyecto (el mismo resultado que exportar en la app, incluidos los archivos de tilemap de Tiled, Unity y Godot en las filas que tienen activada la exportación de tilemaps); con `--format` (sheet, png, jpg, tga, bmp, atlas, frames, gif, apng, json, unity, godot, godot-scene, mp4) escribe solo ese formato en la carpeta `--out`. Están disponibles `--scale`, `--tag`, `--frames`, `--recursive`, `--on-save`, `--dry-run`, `--quiet`, `--json` y `--log`, y también se aceptan documentos de animación (.chickxel-anim).
- `Chickxel pixelate <image|folder>… --preset <name|file>` convierte una carpeta de imágenes con un preajuste de Pixelate (PNG o .chickxel). `--list-presets` muestra los nombres y `--export-preset` escribe un preajuste en un archivo para usarlo en otro equipo. Los preajustes de optimización automática con límite de tiempo pueden dar resultados algo distintos en cada ejecución (`--list-presets` los marca); pon `"Seconds"` en 0 en el archivo del preajuste cuando necesites el mismo resultado siempre.
- Los códigos de salida son 0 (correcto), 1 (algo falló o se omitió) y 2 (uso incorrecto). Las filas cuya ubicación de exportación guardada apunta fuera de la carpeta del proyecto solo se escriben con `--allow-outside`. `Chickxel --help` explica cómo ejecutarlo desde cada shell.

### Exportar carpeta por lotes
- Archivo > Exportar carpeta por lotes…: busca los proyectos de una carpeta (y, si quieres, de sus subcarpetas) y genera de una vez sus listas de exportación guardadas. Cada archivo muestra cuántas filas de exportación tiene; elige los que quieras y ejecuta, con barra de progreso, cancelación, un resumen del resultado y una lista de fallos.

![La ventana Exportar carpeta por lotes](https://1000pro-1997.github.io/Chickxel/assets/changelog/batch-export.png)

### Timelapse del dibujo
- Graba tu proceso de dibujo y expórtalo como GIF, APNG o MP4 (**Archivo > Exportar timelapse…**). Mientras la grabación está activada, se guarda una captura del fotograma que se edita cada vez que el documento cambia, y las acciones deshechas quedan fuera del vídeo.
- En la ventana de exportación, define la duración total (segundos) o un tiempo por fotograma (ms), la escala, cuánto se mantiene el último fotograma y el fondo (transparente o un color), y comprueba el resultado en la vista previa. MP4 necesita ffmpeg.
- La grabación se guarda dentro del archivo de proyecto (.chickxel), hasta 4,000 capturas y 16 MB; a partir de ahí se reduce de forma uniforme. No se incluye en el archivo editable que se sube a la galería.
- La grabación está desactivada por defecto porque aumenta el tamaño de los archivos de proyecto. Actívala para un documento en la ventana de exportación (donde también puedes borrar su grabación) o para todos los documentos nuevos en **Preferencias > General > Timelapse**.

![La ventana Exportar timelapse](https://1000pro-1997.github.io/Chickxel/assets/changelog/timelapse.png)

### Los documentos nunca guardados se conservan como copias de recuperación
- Los documentos nuevos que aún no guardaste y las imágenes importadas que todavía no se guardaron como .chickxel ahora se guardan aparte en la carpeta de ajustes de la app cada vez que la edición se detiene. Si la app se cierra de forma inesperada (un fallo, un cierre forzado, un corte de luz), en el siguiente inicio se ofrece restaurar los documentos que estaban abiertos.
- Los documentos que cierras sin guardar también se conservan, 7 días por defecto. Restáuralos o elimínalos en Archivo > Ver copias de recuperación….
- Los documentos restaurados se abren como documentos nuevos nunca guardados, así que no se sobrescribe ningún archivo hasta que eliges dónde guardar.
- Desactívalo o cambia el periodo de conservación en Preferencias > General > Recuperación (activado por defecto).
- Cuando un error obliga a la app a cerrarse, los documentos modificados que guarda en ese momento ahora aparecen en la misma ventana en el siguiente inicio.

![La ventana de copias de recuperación](https://1000pro-1997.github.io/Chickxel/assets/changelog/recovery.png)

### Pluma de formas: elige varias formas y úsalas al azar o en orden
- Las casillas de formas empiezan con una casilla de mezcla para todas las formas, seleccionada por defecto. Haz clic en una forma para usar solo esa, o Ctrl+clic (⌘ en Mac) para elegir varias, aunque no estén juntas.
- **Orden** (Aleatorio o En orden) ahora solo decide cómo se elige el siguiente sello entre las formas elegidas. Es un único ajuste de la pluma de formas y también funciona con los sets recibidos; el antiguo orden "Seleccionada" desaparece.

### Chat de IA: una sola conversación para todas las IA y nuevo selector de modelo
- La IA y el modelo ahora se eligen en un solo selector: busca entre todos los modelos, elige una IA a la izquierda y su modelo a la derecha, y define el **Esfuerzo** de razonamiento (Claude y Codex) con el control deslizante de abajo.
- El botón del selector muestra la IA, el modelo y el esfuerzo (p. ej. "Claude Opus 4.8 Medio"), y un anillo a su lado se llena según cuánto contexto de la conversación se ha usado. Pasa el puntero por él para ver el número de tokens y tus límites de uso de 5 horas y semanal (Claude y Codex).
- Cambiar de IA en mitad del chat mantiene la misma conversación. La nueva IA recibe un resumen de lo que aún no ha visto, y al volver se reanuda la sesión propia de esa IA.
- Las IA en las que no has iniciado sesión muestran en el selector un botón **Iniciar sesión** (o Instalar / Conectar) en lugar de modelos.
- Los chats anteriores de todas las IA están en una sola lista que muestra qué IA y qué modelo respondieron por última vez. Los chats existentes se combinan automáticamente.
- Los paneles de IA de las pestañas de herramientas (Taller, Modelo 3D, VFX …) usan el mismo selector.
- Esos paneles de IA ahora empiezan abiertos. Si cierras uno, sigue cerrado la próxima vez que abras esa herramienta hasta que lo vuelvas a abrir.

![El selector de IA y modelo en el chat de IA](https://1000pro-1997.github.io/Chickxel/assets/changelog/ai-model-picker.png)

### La IA pone las variantes del mismo tipo en skins
- Cuando la IA crea un conjunto de cosas de un mismo tipo que comparten los mismos fotogramas, como cinco cultivos con cuatro etapas de crecimiento cada uno, dibuja las etapas una vez como fotogramas y pone cada variante en su propia skin, así que la línea de tiempo ya no crece con cada variante.
- Nueva petición de ejemplo en la ayuda del chat de IA: sprites de crecimiento de cinco cultivos, con las etapas como fotogramas y una skin por cultivo.

### El Gestor de recursos es una sola pantalla y las actualizaciones se buscan una vez al día
- Las pestañas Instalados, Tienda y Actualizaciones del Gestor de recursos se unen en una sola pantalla. Explora la tienda en el sitio web con Explorar la tienda en la barra de herramientas; Abrir en Chickxel en el sitio web abre una ventana solo con ese paquete, donde ves su vista previa y sus detalles y lo instalas. Tras instalarlo, el recurso queda seleccionado en el Gestor de recursos.
- Los recursos con una versión más nueva la muestran en su fila y tienen un botón de actualizar en los detalles. La barra sobre la lista los instala todos de una vez con Actualizar todo (con progreso y cancelación) y omite los recursos que cambiaste después de recibirlos.
- Activa Actualizar automáticamente (desactivado por defecto) para instalar las versiones nuevas de los recursos que no has cambiado tras la comprobación diaria; se te indica qué se actualizó.
- Las actualizaciones se buscan solas como máximo una vez al día (al iniciar, al abrir el Gestor de recursos, y en la pestaña Taller y el Creador de efectos). Pulsa Buscar actualizaciones para comprobarlo al momento. Si no hay nada nuevo, una comprobación solo necesita una petición.
- Los recursos instalados que están en la tienda en línea (recibidos, integrados o publicados por ti) tienen un botón **Ver en el sitio web** que abre su página en chickxel.com.

### Añadir un efecto solo a algunos fotogramas recalcula solo esos fotogramas
- Añadir, cambiar o quitar un efecto que cubre solo algunos fotogramas ahora recalcula únicamente los fotogramas cuyo resultado cambia, en el lienzo, en las miniaturas de la línea de tiempo y en la vista previa de la ventana de efectos. Los demás fotogramas conservan sus imágenes ya calculadas.
- Los efectos que dibujan otros fotogramas, como Estela, siguen recalculando todos los fotogramas cuando cambia un efecto que ellos ven. Cambiar solo la propia estela recalcula únicamente sus fotogramas.

### Pixelate: el botón Limpiar detiene una limpieza en curso
- Mientras se ejecuta una limpieza o una optimización, el botón verde Limpiar junto a la lista de preajustes se convierte en un botón rojo Detener; haz clic en él para detener la ejecución, incluidos los preajustes restantes.

### Otras correcciones y mejoras
- Chat de IA: al abrir el chat ya no se queda "Comprobando…" en el encabezado ni el botón "Nuevo chat" desactivado después de terminar la comprobación del inicio de sesión. El encabezado muestra la cuenta con la sesión iniciada y "Nuevo chat" abre la lista de chats anteriores.
- Abrir una imagen cuyo archivo .meta de Unity tiene un corchete sin cerrar ya no se queda colgado mientras la memoria no deja de crecer.
- Un GIF que declara un tamaño de fotograma imposible ahora se notifica como archivo dañado en lugar de provocar un error inesperado.

## v1.14.175 (2026-12-26)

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
