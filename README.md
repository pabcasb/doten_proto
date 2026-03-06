# PrototypeLauncher (Avalonia + .NET 8)

Launcher de prototipos desktop multiplataforma (macOS, Linux, Windows).

## Prototipos actuales

- `QR Generator`
- `TodoList`
- `Speech To Text (Azure AI Speech)`
- `Visor 3D (OBJ/glTF)`

## Requisitos

- .NET SDK 8+
- Microfono disponible para Speech To Text
- Cuenta de Azure con recurso Speech
- GPU/driver con soporte OpenGL para Visor 3D

## Configuracion Azure Speech

Variables de entorno requeridas (no se hardcodean claves):

```bash
export AZURE_SPEECH_KEY="xxxxx"
export AZURE_SPEECH_REGION="westeurope"
```

## Ejecutar en macOS

```bash
dotnet restore
dotnet run --project QrGeneratorWpf/QrGeneratorWpf.csproj
```

## Speech To Text: funcionalidades

- Grabacion manual: `Start Recording` / `Stop Recording`
- Modo tiempo real: `Start Real-Time Mode` / `Stop Real-Time`
- Idiomas soportados: `es-ES`, `de-DE`, `en-US`
- Auto detect language para esos 3 idiomas
- Opciones avanzadas:
  - Profanity filter
  - Auto punctuation
  - Show timestamps
  - Silence timeout (auto stop de segmento por silencio)
- Historial de sesiones (ultimas 20)
- Acciones: copiar, limpiar, exportar a `.txt`

## Persistencia local

- TodoList: `~/Library/Application Support/dotnetQR/QrGeneratorWpf/todos.json`
- Speech To Text: `~/Library/Application Support/PrototypeLauncher/SpeechToText/speech_sessions.json`

## Visor 3D (OBJ): uso rapido

- Abrir prototipo `Visor 3D (OBJ/glTF)` desde el launcher
- Pulsar `Cargar OBJ...` para importar `.obj`, `.gltf` o `.glb` (`.mtl` opcional para OBJ)
- Seleccionar objetos con click en viewport
- Editar transformaciones en panel lateral y pulsar `Aplicar transformación`
- Camara: RMB orbitar, MMB/Shift+LMB pan, rueda zoom

## Dependencias principales

- `Avalonia`
- `QRCoder`
- `Microsoft.CognitiveServices.Speech`
- `Silk.NET.OpenGL`

## Limitaciones conocidas

- La transcripcion parcial en streaming puede cambiar antes de confirmarse como resultado final.
- El timeout de silencio depende del comportamiento del servicio y del entorno de audio; no es un cronometro local exacto.
- En modo manual se usa reconocimiento continuo y se consolida al detener; si no hay resultado final se intenta `RecognizeOnceAsync` como fallback.
