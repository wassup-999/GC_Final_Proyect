# Modelos Medievales (Toon + Outline)

Modelos 3D procedurales de aldea medieval pensados para el shader **Shader Graphs/Toon**
y su contorno **Shader Graphs/SG_Toon_Outline** ya existentes en el proyecto.

Todo lo generado vive dentro de esta carpeta; no se modifica ningún asset previo.

## Menús

`GC > Village > Medieval`

1. **Generar Modelos (Toon + Outline)** — crea/actualiza mallas, materiales y prefabs.
2. **Montar Escena de Ejemplo** — crea `Assets/Scenes/Medieval_Village.unity`.
3. **Aplicar Toon + Outline a la Selección** — añade el contorno a objetos seleccionados
   (útil para prefabs externos que ya tengan material Toon).
4. **Añadir Colliders a los Prefabs** — genera los colliders de todos los prefabs de
   `Prefabs/` según su tipo (ver tabla).
5. **Aplicar Colliders a Objetos Sueltos de la Escena** — repara copias de modelos que
   no están vinculadas al prefab (por ejemplo, árboles copiados y escalados).

> Los menús 1 y 2 vuelven a generar los assets de esta carpeta. No tocan nada fuera de
> `Assets/Village/Models/Medieval/` (salvo la escena de ejemplo y el build settings).

## Estructura

```
Assets/Village/Models/Medieval/
├─ Meshes/      mallas (una por pieza, cacheadas por tamaño)
├─ Materials/   M_Medieval_Outline, M_Medieval_Window, M_Medieval_StainedGlass, hojas…
├─ Prefabs/     todos los modelos listos para arrastrar a la escena
└─ README.md
```

## Prefabs incluidos

| Modelo | Prefabs |
|---|---|
| Casas medievales | `House_Medieval_Timber`, `_Stone`, `_Ochre`, `_Long`, `_Rose` |
| Villas / casonas | `Villa_Medieval`, `Villa_Medieval_Ochre` |
| Iglesia | `Church_Medieval` (nave, ábside, torre-campanario, rosetón, contrafuertes) |
| Pozo | `Well_Medieval` |
| Lago | `Lake_Medieval` (orilla de arena, rocas, juncos, embarcadero) |
| Puente | `Bridge_Wooden_Medieval` |
| Caminos | `Path_Straight_Dirt`, `Path_Straight_Cobble`, `Path_Straight_Long`, `Path_Curve_Dirt`, `Path_Curve_Cobble`, `Path_Cross`, `Path_Plaza`, `Path_End` |

## Cómo funciona el contorno

El shader `SG_Toon_Outline` multiplica la **posición en espacio de objeto** por
`_Outline_Size`, así que no sirve como grosor en metros: con 1.06 el borde depende del
tamaño de cada objeto (grueso en los grandes, invisible en los pequeños).

Por eso el builder genera, para cada pieza, una **malla de contorno** (inverted hull):
los vértices se desplazan a lo largo de su normal media un ancho constante
(`OutlineWidth = 0.1 m`). Esa malla se asigna a un hijo `<Pieza>_Outline` con el material
`M_Medieval_Outline.mat`, cuyo `_Outline_Size` queda en **1** (sin escalar) y usa
`Render Face = Back`.

Ventajas:

- Grosor uniforme en todas las piezas, sin importar su tamaño.
- No depende de la escala del prefab (el contorno escala con el objeto).
- El material base sigue siendo el Toon del proyecto, con una sola submesh.

Si quieres un contorno más fino/grueso, cambia `OutlineWidth` en
`Assets/Village/Editor/MedievalModelsBuilder.cs` y vuelve a ejecutar el menú 1.

## Escena de ejemplo

`Assets/Scenes/Medieval_Village.unity` contiene:

- Terreno, sol direccional, cámara y niebla.
- Río, lago, puente de madera.
- Plaza empedrada con pozo, calles de tierra y senderos.
- 12 casas, 2 villas y la iglesia.
- Árboles procedurales.

La escena ya está añadida a **Build Settings**.

## Colliders

Los prefabs ya traen colliders listos para el controlador FPS:

| Modelo | Collider |
|---|---|
| `House_Medieval_*`, `Villa_*` | 1 `BoxCollider` por volumen del edificio |
| `Church_Medieval` | 1 `BoxCollider` por nave, ábside y torre |
| `Bridge_Wooden_Medieval`, `Fence`, `Well_Medieval` | 1 `BoxCollider` por pieza |
| `Path_*` (caminos, plaza, cruce) | `MeshCollider` exacto sobre la malla |
| `Tree` | `CapsuleCollider` ajustado al tronco |
| `Bush` | `SphereCollider` |
| `Field`, `Lake_Medieval`, `Flowers*` | sin collider (decorativos / pisables) |

Los contornos `<Pieza>_Outline` se ignoran al calcular los colliders.

Reglas:

- Los colliders se generan con el menú **4**. Es idempotente: borra los colliders
  existentes de cada prefab y los vuelve a crear.
- Si al montar la escena se copian modelos sin vínculo al prefab, usa el menú **5**
  para dotarlos de collider. Es el caso de varios árboles de `Medieval_Village`.
- `Tree` y `Bush` calculan la cápsula/esfera en espacio local de la raíz, así que
  funcionan también con instancias escaladas.
- Los edificios usan una caja aproximada (no se puede entrar en ellos) para evitar
  cientos de colliders por casa; el puente sí usa una caja por tablón para poder
  caminar por el arco.

## Viento en los árboles (Toon + viento)

`Assets/Graphic Proyect/Shader Graphs/SG_Toon_WindTree.shadergraph` es una copia
del Shader Graph `Toon` (misma iluminación por bandas, rim y ambiente) con un
desplazamiento de vértices para simular el viento.

- La copa se mueve; el tronco permanece quieto.
- El viento combina dos ondas lentas, una ráfaga y un `flutter` de alta frecuencia.
- El desfase depende de la posición en el mundo, así que cada árbol se mueve
  de forma distinta.

Propiedades del material:

| Propiedad | Función |
|---|---|
| `_WindStrength` | Amplitud del balanceo |
| `_WindSpeed` | Velocidad del viento |
| `_WindDirection` | Dirección en grados (0 = +X) |
| `_WindScale` | Escala espacial de la turbulencia |
| `_WindTurbulence` | Cantidad de vibración de las hojas |

Materiales creados en `Materials/`:

- `M_Medieval_LeavesGreen_Wind`
- `M_Medieval_LeavesLight_Wind`
- `M_Medieval_LeavesPine_Wind`
- `M_Medieval_LeavesAutumn_Wind`

Se asignan a las copas de `Tree`, `Tree 1` y `Tree_Variant`. Los valores
por defecto son fuerza 0.30, velocidad 1.0, dirección 35° y turbulencia 0.30.

Para cambiar el comportamiento global, edita el nodo **WindDisplace** del grafo;
para un árbol concreto, ajusta las propiedades del material.

## Sombras proyectadas (estilo toon)

Los Shader Graphs `Toon` y `SG_Toon_WindTree` muestrean el shadow map de la luz
principal dentro de la función `ToonLighting`, así que los objetos proyectan su
silueta sobre el suelo, las casas y el resto de la aldea.

Cómo funciona:

- El nodo **Position (World Space)** entra en la función como `PositionWS`.
- `ToonLighting` llama a `GetMainLight(TransformWorldToShadowCoord(PositionWS))`
  y usa `shadowAttenuation`.
- La atenuación se convierte en un escalón duro (`step`) con el umbral
  `_ShadowThreshold`, para que el borde de la sombra quede limpio y no difuminado.
- En sombra desaparece la luz directa y el ambiente se multiplica por
  `ShadowTint`. Se conserva algo de ambiente para que la zona no quede negra.

Propiedades nuevas:

| Propiedad | Valor por defecto | Función |
|---|---|---|
| `_ShadowThreshold` | 0.5 | Punto de corte de la sombra (0 = todo sombreado, 1 = casi nada) |
| `_ShadowTint` | (0.55, 0.63, 0.85) | Tinte de la zona en sombra |

Requisitos importantes:

- En **Graph Settings** del target, la opción **Keep Lighting Variants** debe
  estar activada. Sin ella el shader no compila las variantes
  `_MAIN_LIGHT_SHADOWS*` y el objeto no recibe sombras aunque el grafo las pida.
- La luz direccional debe proyectar sombras y los `MeshRenderer` deben tener
  *Cast Shadows* activado (ya viene así en los prefabs).
- La distancia de sombras del URP Asset es 50 m; más allá los objetos dejan de
  proyectar sombra.

Notas:

- `SG_Flat_Toon` ya tenía lógica de sombras en su grafo, pero le faltaba
  *Keep Lighting Variants*; se activó para que funcione.
- `SG_Toon_Water`, `SG_ToonNightGlow` y los grafos de contorno no reciben sombras.
- Los contornos `<Pieza>_Outline` también proyectan sombra. Si se ve una silueta
  demasiado gruesa, desactiva *Cast Shadows* en esos renderers.

## Luces nocturnas de las ventanas (Bloom)

De noche las ventanas no solo cambian de color: emiten un resplandor cálido que
se derrama sobre el marco y la pared.

- `Assets/Settings/VillageNightBloom.asset`: perfil de Volume con **Bloom**
  (threshold 1.0, intensity 3.2, scatter 0.72, tinte cálido).
- `Assets/Settings/VillagePostFX.asset`: perfil con **Tonemapping Neutral**,
  siempre activo para que el HDR no recorte a blanco.
- En la escena: objetos `Night Bloom Volume` y `Post FX Volume` (globales).
- `NightBloomVolume.cs` anima el peso del Bloom con `DayNightCycle.NightFactor`:
  0 de día (el sol no florece) y 1 de noche.
- `Main Camera` tiene *Post Processing* activado y el URP Asset usa
  *Color Grading: HDR*.
- `NightGlowController` multiplica `_Glow_Intensity` por la constante `HdrBoost`
  (2.5) para que las ventanas superen el umbral del Bloom y emitan de verdad en HDR.

Ajustes:

| Qué | Dónde |
|---|---|
| Fuerza del resplandor | `VillageNightBloom.asset` → Bloom Intensity / Scatter |
| Umbral del resplandor | Bloom Threshold (por encima del brillo diurno) |
| Brillo HDR de la ventana | constante `HdrBoost` en `NightGlowController.cs` |

Notas:

- El Bloom vive en un Volume aparte para poder apagarlo de día sin tocar el
  tonemapping.
- No hay luces falsas en el suelo: la única iluminación artificial nocturna son
  el brillo de las ventanas y las farolas existentes.
- `Menu.unity` no tiene estos volúmenes; si se quiere el mismo aspecto en el
  menú hay que añadirlos allí.

## Efectos ambientales (VFX Graph, paquete 1)

Tres efectos de ambiente hechos con **Visual Effect Graph 17.3** (no Shuriken),
integrados en `Medieval_Village` bajo el objeto raíz `VFX Aldea`:

| Grupo | Efecto | Emisores | Partículas vivas aprox. |
|---|---|---|---|
| `Humo` | Humo de chimenea | 12 (uno por `ChimneyCap`) | ~150 por emisor |
| `Hojas` | Hojas verdes cayendo | 12 (copas cercanas, radio 45 m) | ~40 por emisor |
| `Luciernagas` | Luciérnagas en zonas abiertas | 5 zonas | ~50 por zona |

Assets:

```
Assets/Village/VFX/
├─ VFX_ChimneySmoke.vfx
├─ VFX_FallingLeaves.vfx
├─ VFX_Fireflies.vfx
└─ Textures/
   ├─ T_VFX_Smoke.png     (gaussiana suave, alfa)
   ├─ T_VFX_Leaf.png      (hoja toon, alfa)
   └─ T_VFX_Firefly.png   (punto de luz con halo, alfa)
```

### Cómo está montado

- El humo se coloca en `ChimneyCap + 0.18 m` para que salga de la boca de la
  chimenea. Usa blend **Alpha**, textura suave, tamaño creciente y viento leve.
  Las partículas se solapan lo suficiente para leerse como una columna continua
  y no como bolas sueltas.
- Las hojas se emiten en la parte alta de las copas de los 12 árboles más
  cercanos a la plaza (radio 45 m) y caen pegadas al árbol, con un radio de
  emisión de 2,6 m. Usan mezcla **Alpha** y un verde de hoja (del verde claro
  al verde oscuro) tomado de `M_Medieval_LeavesGreen` / `M_Medieval_LeavesLight`,
  para que se lean como hojas del propio árbol. La malla es un quad con la
  textura de hoja (con nervios).
- Las luciérnagas viven en 5 zonas despejadas (plaza, lago, iglesia y campo),
  con blend **Additive** y `sortingPriority` alto para que se dibujen por encima
  de las ventanas. Su parpadeo viene de una curva de alfa en el gradiente.
- `VillageVfxController` (en `VFX Aldea`) enciende y apaga el grupo
  `Luciernagas` según `DayNightCycle.NightFactor >= 0.18`. En el editor el grupo
  se guarda apagado para que la escena se vea limpia; el humo y las hojas están
  siempre activos.
- Todos los materiales son **unlit**: no reciben luz ni sombras, así que el
  efecto se ve igual de día y de noche y no altera el look toon.

### Ajustes rápidos

| Qué | Dónde |
|---|---|
| Densidad / tamaño del humo | `VFX_ChimneySmoke.vfx` → Spawn Rate, Lifetime, Size |
| Cantidad y color de hojas | `VFX_FallingLeaves.vfx` → Rate, Color, Size |
| Brillo y tamaño de luciérnagas | `VFX_Fireflies.vfx` → Color, Size, Rate |
| Umbral de aparición | `nightThreshold` en `VillageVfxController` |
| Zonas de luciérnagas | hijos de `VFX Aldea/Luciernagas` |

Notas:

- El grafo usa las unidades internas del template; los tamaños se ajustaron de
  forma empírica hasta que el humo y las hojas se leyeron a escala de la aldea.
  Si se duplica un emisor, hay que revisar el tamaño en la vista de escena.
- No hay partículas con colisión ni volumétricas reales: son quads con alfa,
  pensados para el estilo cartoon y para no meter coste de GPU innecesario.
- Las luciérnagas son LDR (el gradiente de Unity limita los canales a 1), pero
  el blend aditivo las hace destacar sobre el fondo nocturno.