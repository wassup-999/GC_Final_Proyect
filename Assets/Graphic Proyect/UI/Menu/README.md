# Menú y pausa (UI Toolkit)

Sistema de menú principal y pausa del proyecto, construido con **UI Toolkit**
(UXML + USS) y estilo cartoon.

## Escenas

| Escena | Build Settings | Contenido |
| --- | --- | --- |
| `Assets/Scenes/Menu.unity` | índice 0 | Panorama 360º de la aldea + menú principal |
| `Assets/Scenes/Medieval_Village.unity` | incluida | Juego FPS + menú de pausa |

## Flujo

1. **Comenzar el paseo**: fundido a negro y carga de `Medieval_Village`.
2. **Opciones**: resolución de pantalla (selector `◀ 1920 x 1080 ▶`) y
   sensibilidad del ratón.
3. **Salir del juego**: `Application.Quit()` (en el editor detiene el Play Mode).
4. **ESC en partida**: pausa el juego (`Time.timeScale = 0`), libera el cursor y
   muestra el panel de pausa.
5. **Pausa → Opciones**: mismos ajustes que el menú principal. Con ESC se vuelve
   al panel de pausa.
6. **Pausa → Continuar**: reanuda y bloquea el cursor.
7. **Pausa → Menú principal**: vuelve a `Menu`.
8. **Escape con las opciones abiertas**: vuelve al panel de pausa; otro ESC
   reanuda la partida.

Los ajustes se guardan en `PlayerPrefs`:

- `gc.fps.mouseSensitivity`
- `gc.video.width`
- `gc.video.height`

## Estructura

```
Assets/Village/UI/Menu/
  VillageMenu.uxml      Menú principal
  PauseMenu.uxml        Pausa en partida
  VillageMenu.uss       Estilos cartoon compartidos
  UnityDefaultRuntimeTheme.tss
  VillageMenuPanelSettings.asset
  VillagePanorama.cubemap       Panorama 360º de la aldea
  VillagePanorama_Skybox.mat    Material Skybox/Cubemap
```

Scripts (en `Assets/Graphic Proyect/Scripts/UI/`):

- `VillageMenuController.cs`
- `PauseMenuController.cs`
- `MenuOptions.cs`
- `MenuCameraPan.cs`
- `GameSettings.cs`

## Regenerar los assets

Menús del editor:

1. `GC > Village > UI > 1. Crear Panorama y Escena de Menú`
   - Captura un cubemap 512 desde el centro de la aldea.
   - Crea el material de skybox, el `PanelSettings` y la escena `Menu`.
   - Añade `Menu` como escena 0 en Build Settings.
2. `GC > Village > UI > 2. Añadir Menú de Pausa a la Escena de Juego`
   - Añade `Pause UI` (UIDocument + `PauseMenuController`) a `Medieval_Village`.

> El panorama se captura desde `(0, 5.5, -16)` mirando al centro del pueblo.
> Para otro encuadre, cambia esa posición en `VillageMenuBuilder.cs` y ejecuta
> de nuevo el paso 1.

## Notas

- La cámara del menú lleva `UniversalAdditionalCameraData` (URP) y un
  `MenuCameraPan` que gira lentamente sobre el panorama.
- El `PanelSettings` usa escala con resolución de referencia 1920×1080 y no
  limpia el color, para que el panorama se vea detrás de la UI.
- La resolución se elige con un selector propio (`resolution-prev`,
  `resolution-value`, `resolution-next`) en lugar de `DropdownField`: el texto
  de `DropdownField` no se dibuja en tiempo de ejecución en Unity 6.3.
- Con el juego pausado, `PauseMenuController` sigue actualizándose porque usa
  `Update` y `Time.unscaledDeltaTime`; la UI Toolkit no depende de `timeScale`.
- El fundido del menú usa `Time.unscaledDeltaTime`, así que funciona aunque el
  juego esté pausado.
