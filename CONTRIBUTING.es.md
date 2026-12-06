# Contribuir a Chickxel

[English](CONTRIBUTING.md) · [한국어](CONTRIBUTING.ko.md) · [日本語](CONTRIBUTING.ja.md) · [简体中文](CONTRIBUTING.zh-Hans.md) · [繁體中文](CONTRIBUTING.zh-Hant.md) · [Español](CONTRIBUTING.es.md) · [Português (Brasil)](CONTRIBUTING.pt-BR.md) · [Deutsch](CONTRIBUTING.de.md) · [Français](CONTRIBUTING.fr.md) · [Русский](CONTRIBUTING.ru.md) · [Türkçe](CONTRIBUTING.tr.md) · [Bahasa Indonesia](CONTRIBUTING.id.md) · [Tiếng Việt](CONTRIBUTING.vi.md) · [ไทย](CONTRIBUTING.th.md)

Este documento es una traducción de CONTRIBUTING.md (original en inglés).

Aceptamos correcciones de errores, traducciones, correcciones de documentación y nuevas funciones mediante pull requests.

## Antes de empezar

| Lo que tienes | Dónde enviarlo |
|---|---|
| Un error, una molestia o una idea | [Discord](https://discord.gg/Avw7aUVxqr) o [Issues](https://github.com/1000Pro-1997/Chickxel/issues) (indica la versión de **Ayuda > Acerca de Chickxel…** y tu sistema operativo) |
| Un cambio pequeño: errata, traducción, corrección clara de un error | Directamente un pull request |
| Una nueva función o un cambio en la interfaz | Primero un issue o un mensaje en Discord, para acordar el enfoque antes de invertir tiempo |
| Un recurso (efecto, paleta, pincel, etc.) | No es un pull request: súbelo desde la app con **Publicar en línea** |

## Cómo se gestiona un pull request

1. Haz un fork del repositorio, crea una rama y abre un pull request contra `main`.
2. La CI compila la app y ejecuta las pruebas en Windows, macOS y Linux. Para quien contribuye por primera vez, la CI empieza cuando el mantenedor aprueba la ejecución.
3. El mantenedor revisa cada cambio. Solo el mantenedor puede fusionar, y puede pedirte cambios antes.
4. Los pull requests se fusionan con squash merge en un solo commit.
5. El mantenedor escribe el registro de cambios y las notas de versión. No edites los archivos `CHANGELOG*.md`.

## Compilar y probar

- Necesitas el SDK de .NET 10.
- Antes de enviar, ambos comandos deben pasar:

  ```
  dotnet build Chickxel.sln
  dotnet test Chickxel.sln
  ```

- El sitio web se genera desde `docs/i18n/`. Si cambias un archivo allí, ejecuta `python tools/build-docs.py` y confirma también los archivos generados. No edites a mano el HTML generado en `docs/`; la CI falla si no coincide con el origen.
- Más sobre la estructura del proyecto: [DEVELOPMENT.md](DEVELOPMENT.md) (en coreano).

## Reglas para los cambios

- **Nada de emojis ni caracteres de símbolo como iconos.** Botones, menús, pestañas y listas usan iconos vectoriales. Añade un icono de línea de 24×24 (estilo Lucide) a `src/Chickxel.App/VectorIcons.cs` y muéstralo con `Ui.Icon`, `Ui.IconButton` o `MenuItem.Icon`. Un nuevo icono de Lucide también se anota en `THIRD-PARTY-NOTICES.md`.
- **Tampoco emojis en documentos ni en mensajes de commit.**
- **Agrupa los ajustes en cuadros de grupo.** Cuando una ventana o panel muestra varios ajustes, pon los relacionados en `Ui.Group(título, contenido)` en lugar de una sola columna larga.
- **La entrada de ancho × alto usa `SizeField`** (`src/Chickxel.App/SizeField.cs`), no dos cuadros numéricos separados.
- **Enter no confirma una ventana nueva.** En diálogos y ventanas de ajustes, las acciones solo ocurren al pulsar un botón, y Esc cancela.
- **Nada de texto de interfaz escrito en el código.** Pon el texto nuevo en `src/Chickxel.App/Localization/UiStrings.resx` (coreano) y `UiStrings.en.resx` (inglés). Los demás idiomas son opcionales; una traducción vacía se muestra en inglés.
- **Rutas multiplataforma.** Construye las rutas con `Path.Combine` y no añadas nombres de archivo que solo difieran en mayúsculas y minúsculas.
- **No cambies los finales de línea** a mano; `.gitattributes` se encarga.
- **Contenido de la guía de uso** (`docs/i18n/guide*`, `src/Chickxel.App/Assets/Help/`): no lo reescribas en tu pull request. Describe en el pull request lo que debería decir la guía y el mantenedor la actualizará. Las correcciones de traducción sí se aceptan.

El conjunto completo de reglas, escrito para personas y agentes de IA, está en [AGENTS.md](AGENTS.md) (en coreano).

## Traducciones

- El texto de la app para idiomas distintos del coreano y el inglés está en `src/Chickxel.App/Localization/Languages/<código>.csv`. Cada fila es `clave, traducción, original en inglés`. Cambia solo la columna de traducción.
- Conserva los marcadores como `{0}` y `{name}`; puedes mover `{0}` y `{1}` según el orden de las palabras. Las pruebas comprueban que cada traducción conserve los mismos marcadores.
- El texto del sitio web y de la guía está en `docs/i18n/**/*.csv`, con una columna por idioma. Ejecuta `python tools/build-docs.py` después de cambiarlo.
- ¿Quieres añadir un idioma nuevo? Pregunta antes en un issue o en Discord.

## Licencia

Chickxel tiene el código disponible, pero no es de código abierto. Consulta [LICENSE](LICENSE).

Al enviar un pull request, un parche o una traducción, aceptas la sección 5 de la licencia: confirmas que tienes derecho a aportarlo y concedes al titular de los derechos de autor una licencia perpetua, mundial, no exclusiva, libre de regalías e irrevocable para usarlo, modificarlo, distribuirlo, sublicenciarlo y volver a licenciarlo como parte de Chickxel o de otro modo. Los recursos subidos con **Publicar en línea** no están incluidos; cada paquete de recursos conserva su propia licencia.

Si esta traducción difiere del original en inglés, prevalece el original en inglés.
