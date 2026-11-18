# Controles con texto nativo de Unity

Recurso de imagen: `Assets/Resources/ControlsGuide.png`, sin textos externos.
Generado con la herramienta integrada de imágenes. Fondo RGBA transparente.
Las etiquetas se construyen en `ControlsHint.cs` con la fuente LiberationSans SDF y el sprite Round Radius 10 del prefab Affordance Callout del simulador. Cada acción tiene un recuadro negro al 75% de opacidad, con esquinas redondeadas y márgenes de 14 unidades. Vista y Clic: ayuda comparten recuadro. Se conserva la fuente regular, sin letras de botones duplicadas.
Textos activos: Movimiento; Menú; Vista; Clic: ayuda; Saltar; Interactuar.
La fuente SVG anterior corresponde al diseño blanco y no debe regenerar este recurso.

## Prompt del recurso de imagen

Precise object removal. From this transparent VR controller diagram, REMOVE ALL EXTERNAL TEXT LABELS and their dark/grey/colored halos entirely, replacing those pixels with full transparency. Delete Movimiento, Joystick izquierdo, Menú, standalone callout Y, Vista, Joystick derecho, Clic: ayuda, Saltar, standalone callout A, Interactuar, Botones laterales. Leave those areas EMPTY and TRANSPARENT: labels will be drawn by the game engine. Keep BOTH holographic cyan Quest controllers, all connector lines, all little amber target dots, and the X Y A B lettering physically on the controller faceplates. Do not reposition, enlarge or change the controllers or connector endpoints. Maintain the same 1672x941 landscape composition and generous existing margins. No new text of any kind. Preserve actual RGBA transparency, including between the controllers and throughout all outer empty space. No black rectangle or white background. Clean crisp cyan contours; remove excess fuzzy cyan halo noise if possible without altering shapes.
