# Visor 3D (OBJ/glTF)

Prototipo 3D ligero para abrir modelos OBJ, navegar escena y editar transformaciones basicas.

## Funciones MVP

- Carga de `.obj` (y `.mtl` si existe junto al OBJ)
- Carga de `.gltf` y `.glb`
- Multiples objetos por archivo
- Seleccion por click (ray casting contra AABB)
- Transformacion por panel (posicion, rotacion, escala)
- Modos Select/Move/Rotate/Scale (base para gizmo MVP2)
- Camara orbital con pan, zoom y focus al seleccionado
- Grid y ejes en viewport

## Atajos

- `LMB`: seleccionar objeto
- `RMB + drag`: orbitar camara
- `MMB + drag` o `Shift + LMB + drag`: pan camara
- `Wheel`: zoom

## Notas tecnicas

- Rendering OpenGL con `OpenGlControlBase` + `Silk.NET.OpenGL` para compatibilidad desktop multiplataforma.
- Picking implementado con ray casting de CPU sobre bounds transformados.
- Gizmo de arrastre por ejes queda preparado para MVP2; MVP1 se apoya en panel numerico.
