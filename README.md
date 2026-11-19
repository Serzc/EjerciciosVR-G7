# EjerciciosVR-G7 — Apartamento virtual en realidad virtual

Experiencia de realidad virtual para **Meta Quest** desarrollada en **Unity 6000.5.10f1**. Permite recorrer un apartamento y usar sus funcionalidades principales: menú de ajustes, cambio de altura, modos de movimiento y visión, cambio de hora del día, interruptores de luces y puertas interactivas.

Proyecto 01 — Avance 03, Grupo 07.

| Dato | Valor |
|---|---|
| Versión de Unity | `6000.5.10f1` |
| Escena principal | `Assets/Scenes/SampleScene.unity` |
| Plataforma de ejecución | Android / Meta Quest (OpenXR) |
| Nombre del producto | `EjerciciosVRG7` |
| ID de aplicación Android | `com.Grupo6.EjerciciosVRG6` (heredado de la plantilla) |
| Versión del build | `1.0` |
| Arquitectura / backend | ARM64 / IL2CPP |
| SDK mínimo y objetivo | Android API 34 |

## Integrantes

- David Chaves Mena
- Nicole T. Parra Valverde
- Sergio A. Zuñiga Castillo
- Jose Ignacio Madriz Ortiz

## Contenido de la entrega

### Archivos y carpetas de la raíz

| Archivo / carpeta | Qué es |
|---|---|
| `Assets/` | Proyecto de Unity: escenas, scripts, modelos, prefabs, materiales y audio. Es lo que se abre desde Unity Hub. |
| `Packages/manifest.json` | Dependencias del proyecto (XR Interaction Toolkit 3.5.1, OpenXR, Meta OpenXR, URP 17.5.0, XR Hands, Input System, etc.). |
| `ProjectSettings/` | Configuración de Unity: escenas del build, ajustes de jugador, gráficos, XR y Android. |
| `Informe final y resultados del plan de pruebas de usuario - Gr007.pdf` | Informe final de desarrollo y resultados de la prueba de usabilidad con cinco participantes. |
| `Evaluacion de usabilidad del apartamento en realidad virtual.csv` | Respuestas crudas del formulario de usabilidad que sirvieron de base para el informe. |
| `README-TEAM.md` | Guía interna de trabajo en equipo (ramas, Git LFS, SmartMerge, reglas de escenas). |
| `setup-git.sh` | Script de configuración inicial: activa Git LFS y registra Unity SmartMerge para este clon. |
| `.gitattributes` / `.gitignore` | Reglas de Git LFS (modelos, texturas, audio) y de archivos locales que no se versionan. |
| `.vsconfig` / `.vscode/` | Configuración de Visual Studio / VS Code para el equipo. No afecta la ejecución del proyecto. |
| `EjerciciosVR-G7.slnx` y `*.csproj` | Solución y proyectos generados por Unity/el IDE. Se regeneran solos y no son necesarios para abrir el proyecto. |
| `EjerciciosVR-G6.slnx` | Solución generada del proyecto anterior (G6) que quedó versionada. Tampoco es necesaria. |
| `mono_crash.mem.5060.1.blob` | Volcado de memoria de un cierre inesperado de Unity/Mono. No forma parte de la experiencia y no se necesita para ejecutar; se puede eliminar. |
| `Library/`, `Logs/`, `UserSettings/` | Carpetas locales generadas por Unity. No se distribuyen: `Library/` se reconstruye en el primer import. |

### Carpetas dentro de `Assets/`

| Ruta | Contenido |
|---|---|
| `Assets/Scenes/` | Escenas del proyecto (ver tabla siguiente). |
| `Assets/Scripts/` | Scripts de la experiencia (menús, locomoción, altura, iluminación, puertas, audio, etc.). |
| `Assets/Editor/` | Herramientas de editor (menús `Tools > …`), ajustes automáticos de importación y las imágenes fuente de la guía de controles. |
| `Assets/Models/PlanosFinal/` | Modelo arquitectónico del apartamento entregado por el equipo de Interpretación de Planos: FBX, archivo Blender, materiales y texturas. |
| `Assets/Models/Prototipo/` | Modelo OBJ del prototipo inicial. |
| `Assets/GeneratedDoors/` | Piezas de puerta (marco y hoja) separadas automáticamente por `DoorSetup` para poder abrirlas y cerrarlas. |
| `Assets/Prefabs/` | `Teleport Pin.prefab` (destino de Blink) y `RoomLighting/` (prefab del interruptor de luz). |
| `Assets/Resources/` | Recursos cargados en tiempo de ejecución: `ControlsGuide.png`, `ControlsHint.png`, `ControlsHintLabel.prefab` y `Audio/` (ambiente, pasos y puertas). |
| `Assets/Environment/` | Cielos HDR y plantas de Poly Haven (CC0). |
| `Assets/Materials/` | Material del cielo (`skybox.mat`) usado en la escena. |
| `Assets/Music/` | `knack.mp3`, pista de audio usada en la escena para los sonidos de interacción/menú. |
| `Assets/BOXOPHOBIC/` | Shader gratuito *Skybox Cubemap Extended* y utilidades del mismo paquete. |
| `Assets/Furniture Mega Pack/` | Muebles del paquete gratuito *Furniture Mega Pack Free* de la Asset Store. |
| `Assets/Cardboard Box (Rigged)/` y `Assets/Dice_6/` | Recursos de ejemplo de la plantilla VR usados como objetos interactivos de la escena principal. |
| `Assets/VRTemplateAssets/`, `Assets/Samples/`, `Assets/XRI/`, `Assets/XR/`, `Assets/Settings/`, `Assets/TextMesh Pro/` | Recursos, muestras y configuración de la plantilla VR de Unity y del XR Interaction Toolkit. |
| `Assets/Teleport Pair.prefab` | Prefab con dos pads enlazados para el script `TeleporterPad`, incluido en la escena principal. |

### Escenas

| Escena | Uso |
|---|---|
| `Assets/Scenes/SampleScene.unity` | **Escena principal y única incluida en el build.** Contiene el apartamento, el XR Origin, los menús, las puertas, las luces, los Teleport Pins y el simulador de XR (desactivado por defecto). |
| `Assets/Scenes/PlanosEscena.unity` | Escena de trabajo del modelo arquitectónico y su iluminación. Está desactivada en la lista de escenas del build. |
| `Assets/Scenes/BasicScene.unity` | Escena mínima de la plantilla VR con una cuadrícula. No se usa en el build. |

### Scripts principales (`Assets/Scripts/`)

| Script | Función |
|---|---|
| `SettingsMenu.cs` | Menú de ajustes anclado a la mano izquierda. Se abre con **Y**; incluye altura, locomoción, visión y hora del día. |
| `HandMenuSpawner.cs` | Menú de objetos anclado a la mano izquierda. Se abre con **X** e instancia prefabs frente al jugador. |
| `LocomotionModeController.cs` | Alterna **Smooth Walk / Blink** y **Panning / Snapping**. El Blink usa el joystick izquierdo y los Teleport Pins del piso. |
| `PlayerHeightController.cs` | Ajusta la altura del jugador (60–195 cm) escalando el XR Origin. |
| `DayNightController.cs` | Cambia entre día, mediodía y noche con un fundido y presets de sol, luna, ambiente, niebla y cielo. |
| `RoomLightSwitch.cs` | Interruptor interactivo que enciende y apaga la luz de una habitación. |
| `DoorInteraction.cs` | Abre y cierra la hoja de la puerta al seleccionarla. |
| `GameAudio.cs` | Audio ambiental según la hora, pasos y sonidos de puertas. |
| `ControlsHint.cs` | Muestra la guía de controles al iniciar; se oculta sola y vuelve con clic del joystick derecho o **H**. |
| `ScreenFader.cs` | Fundido a negro usado por el Blink y por el cambio de hora. |
| `TeleporterPad.cs` | Pad que teletransporta al jugador u objetos a otro pad enlazado (ejemplo). |
| `BoxAreaEnterDetection.cs` | Reproduce un sonido cuando un objeto con cierta etiqueta entra en un área (ejemplo). |

### Herramientas de editor (`Assets/Editor/`)

| Herramienta | Función |
|---|---|
| `DoorSetup.cs` | `Tools > Puertas`: separa marco y hoja del modelo y prepara las puertas de la escena. |
| `PlanosInteriorLook.cs` | `Tools > Planos`: crea el look interior cálido (post-procesado y luces). |
| `PlanosTextureImportFixer.cs` | Aplica ajustes de importación correctos a las texturas de ambientCG del modelo. |
| `EnvironmentSetup.cs` | `Tools > Entorno`: prepara los cielos HDR y las plantas de Poly Haven. |
| `RoomLightPrefabFactory.cs` | `Tools > Apartment`: genera el prefab del interruptor de luz. |
| `FurnitureAudit.cs` / `FurnitureFix.cs` | `Tools > Muebles`: miden y corrigen escalas y colliders de los muebles de la escena. |
| `ControlsGuide-*` | Imágenes y fuentes (PNG, SVG, HTML) de la guía de controles que se muestra en el visor. |

## Requisitos

- **Unity Hub** con la versión exacta **Unity 6000.5.10f1**.
- Módulos **Android Build Support** con *OpenJDK*, *Android SDK & NDK Tools* (para compilar el APK).
- **Git** y **Git LFS** (los modelos, texturas y audios están en LFS).
- Un visor **Meta Quest** con modo desarrollador para instalar el APK.
- Opcional: **Android platform-tools** (`adb`) o **Meta Quest Developer Hub (MQDH)**.

## Abrir y ejecutar el proyecto

1. Clona el repositorio e instala Git LFS antes de abrir Unity (también puedes clonar por HTTPS con `https://github.com/Serzc/EjerciciosVR-G7.git`):

   ```bash
   git clone git@github.com:Serzc/EjerciciosVR-G7.git
   cd EjerciciosVR-G7
   git lfs install
   git lfs pull
   ./setup-git.sh
   ```

   `setup-git.sh` solo hace falta una vez por clon; configura LFS y Unity SmartMerge.

2. En **Unity Hub**, agrega la carpeta del proyecto y ábrela con **Unity 6000.5.10f1**. No uses otra versión: puede reserializar los assets y generar cambios falsos.

3. Espera el primer import. Unity reconstruye `Library/` automáticamente; puede tardar varios minutos.

4. Abre `Assets/Scenes/SampleScene.unity` y presiona **Play**.

### Probar en el editor sin visor

La escena incluye un **XR Interaction Simulator** desactivado. Actívalo en la jerarquía antes de entrar en Play y usa sus controles en pantalla/teclado para simular los mandos y la cabeza.

Atajos de teclado útiles en el editor:

- **M**: abrir/cerrar el menú de ajustes.
- **X**: abrir/cerrar el menú de objetos.
- **H**: mostrar/ocultar la guía de controles.

### Probar en el visor

- **Opción recomendada:** compila e instala el APK (ver secciones siguientes).
- **Con Quest Link (Windows):** conecta el visor, activa el runtime de OpenXR de Meta Quest Link y entra en Play con el visor conectado.

## Compilar el APK

1. Instala el módulo **Android Build Support** desde Unity Hub si aún no está.
2. Abre **File > Build Profiles** (o **File > Build Settings**) y selecciona **Android**.
3. Verifica que:
   - `Assets/Scenes/SampleScene.unity` sea la única escena habilitada.
   - Arquitectura: **ARM64**.
   - Backend de scripting: **IL2CPP**.
   - SDK mínimo y objetivo: **Android 34**.
4. Presiona **Build** y guarda el APK (por defecto se llamará `EjerciciosVRG7.apk`), o **Build And Run** con el visor conectado para instalarlo directamente.

## Instalar el APK en el Meta Quest

> El repositorio **no incluye el APK compilado**. Descárgalo del enlace de entrega/Releases del proyecto o compílalo con los pasos anteriores.

1. **Activa el modo desarrollador** en el visor desde la app **Meta Horizon**: *Menú > Dispositivos > tu visor > Modo desarrollador*.
2. Conecta el visor por USB-C con un cable de datos y acepta el aviso **«Permitir depuración USB»** dentro del visor.
3. Instala el APK con una de estas opciones:

   **Meta Quest Developer Hub (MQDH):**

   - Abre MQDH y conecta el visor.
   - En **Device Manager**, usa **Install APK** y selecciona el archivo.

   **ADB (platform-tools):**

   ```bash
   adb devices
   adb install -r "EjerciciosVRG7.apk"
   ```

   Si `adb devices` no muestra el visor, revisa el cable, vuelve a aceptar el aviso de depuración y ejecuta `adb kill-server` antes de reintentar.

4. Dentro del visor, abre **Library (Biblioteca) > Unknown Sources (Orígenes desconocidos)** y ejecuta **EjerciciosVRG7**.

El paquete instalado se identifica como `com.Grupo6.EjerciciosVRG6` y se muestra con el nombre **EjerciciosVRG7**. No requiere permisos especiales.

## Controles dentro de la experiencia

| Acción | Control |
|---|---|
| Caminar (Smooth Walk) | Joystick izquierdo. |
| Blink | Apuntar con la mano izquierda, empujar el joystick izquierdo hacia adelante y soltarlo para saltar al punto marcado. |
| Girar la vista | Joystick derecho (Panning continuo o Snapping por pasos, según el ajuste). |
| Mostrar/ocultar la guía de controles | Clic del joystick derecho (o **H** en el editor). |
| Abrir el menú de ajustes | Botón **Y** del mando izquierdo (o **M** en el editor). |
| Abrir el menú de objetos | Botón **X** del mando izquierdo (o **X** en el editor). |
| Seleccionar opciones de los menús | Puntero de la mano derecha y gatillo. |
| Abrir/cerrar puertas y accionar interruptores | Seleccionar con la mano o el rayo (gatillo/grip). |

El menú de ajustes permite cambiar la **altura** (60–195 cm), el modo de **locomoción** (Smooth Walk / Blink), el modo de **visión** (Snapping / Panning) y la **hora del día** (día / mediodía / noche).

## Resultados de usabilidad (resumen)

La prueba se realizó con **5 participantes**. El detalle completo está en el [informe final](<Informe final y resultados del plan de pruebas de usuario - Gr007.pdf>) y las respuestas crudas en el [CSV](<Evaluacion de usabilidad del apartamento en realidad virtual.csv>).

| Aspecto | Resultado |
|---|---|
| Puertas: facilidad y naturalidad | 5,0 / 5 |
| Cambio de hora del día | 5,0 / 5 |
| Smooth Walk | 4,8 / 5; preferido por 4 de 5 |
| Panning | Preferido por 4 de 5 |
| Realismo del apartamento | 4,6 / 5 |
| Comodidad general | 4,4 / 5 |
| Acceso inicial al menú | 4 de 5 necesitaron varios intentos |
| Colisiones cerca de obstáculos | 3 de 5 reportaron dificultades |
| Molestias durante la experiencia | 3 de 5 (2 mareos, 1 cansancio visual) |

## Assets externos y licencias

- **BOXOPHOBIC — Skybox Cubemap Extended:** recurso gratuito de la Unity Asset Store; consulta su ficha para los términos de uso.
- **Furniture Mega Pack Free:** recurso gratuito de la Unity Asset Store; consulta su ficha para los términos de uso.
- **Poly Haven (CC0):** dos cielos HDR y cuatro plantas en `Assets/Environment/`.
- **OpenGameArt (CC0):** efectos de ambiente, pasos y puertas; detalle en `Assets/Resources/Audio/CREDITS.txt`.
- **ambientCG:** texturas del modelo arquitectónico del apartamento.
- **Modelo arquitectónico:** proporcionado por el equipo de Interpretación de Planos; no proviene de una biblioteca externa.
- **Unity XR Interaction Toolkit, XR Hands y plantilla VR:** recursos oficiales de Unity bajo sus licencias correspondientes.

## Limitaciones conocidas

Según la prueba de usabilidad, quedan pendientes mejoras en:

- **Colisiones:** aún se puede atravesar paredes u obstáculos y caer fuera del apartamento.
- **Ajuste de altura:** puede afectar colliders y dimensiones aparentes de los objetos, y no siempre es perceptible.
- **Blink:** resultó menos fácil de usar que Smooth Walk.
- **Acceso al menú:** requiere varios intentos para descubrir cómo abrirlo.
- **Comodidad:** se reportaron mareos y cansancio visual en algunos participantes.

La priorización recomendada de estas mejoras está en la sección 6.1 del informe.
