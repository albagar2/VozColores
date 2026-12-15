# VozColores · Reconocimiento de voz en .NET MAUI

Ejercicio 1 de la píldora *Interfaz Natural de Usuario* (Desarrollo de Interfaces · UD2).

## Qué hace la app

El usuario pulsa **🎤 Escuchar** y dice un color («rojo», «pon el azul», «quiero verde»...).
La app pasa la voz a texto, busca un color dentro de la frase y **cambia el color del recuadro**.
Después responde por texto y, si el interruptor está activado, **hablando** (TextToSpeech).

Comandos: rojo, verde, azul, amarillo, naranja, morado, lila, rosa, negro, blanco, gris, marrón,
celeste, turquesa, además de **«aleatorio»** (color al azar) y **«reiniciar»** (vuelve al gris).

| Captura en móvil real |
|---|
|<img width="1080" height="2460" alt="1000214651" src="https://github.com/user-attachments/assets/21f4f408-0817-479e-84a8-26b4ee2f5a43" />

  |

> Haced la captura en vuestro móvil y guardadla como `docs/captura.jpg`.

## API elegida y por qué

| API | Para qué | Por qué |
|---|---|---|
| `SpeechToText` (**CommunityToolkit.Maui 16.0.0**) | Micrófono → texto | Funciona en Android, iOS, Mac y Windows con el mismo código, no necesita cuenta ni API key y reconoce en el propio móvil. |
| `TextToSpeech` (MAUI Essentials) | La app contesta hablando | Ya viene con MAUI, no hay que instalar nada. |
| Azure AI Speech | *Descartada* | Necesita cuenta de Azure, clave y conexión. Para comandos cortos no hace falta. |

> La versión 17 del Toolkit ya pide .NET 11, por eso usamos la **16.0.0** (la última para .NET 10).
> Esa versión necesita `Microsoft.Maui.Controls` 10.0.90 o superior, por eso está fijada en el `.csproj`.

**El Toolkit se registra en `MauiProgram.cs`** con `.UseMauiCommunityToolkit()`.

### ¿Resultado parcial o final?

`SpeechToText` tiene dos eventos:

- `RecognitionResultUpdated` → **parcial**. Llega muchas veces mientras hablas, con texto que todavía puede cambiar.
  Lo usamos **solo para mostrar en directo** lo que se está oyendo.
- `RecognitionResultCompleted` → **final**. Llega una vez al acabar la frase.
  **Aquí ejecutamos el comando**, porque si lo hiciéramos con los parciales el color podría cambiar varias veces
  (por ejemplo «rojo... no, azul»).

### Normalización

Antes de comparar, el texto pasa por `Normalizar()`: se pone en minúsculas, se quitan las tildes
(`Normalize(FormD)` + quitar los `NonSpacingMark`) y los signos de puntuación.
Así «¡Marrón!», «marron» y «MARRÓN» son el mismo comando. Si en la frase hay varios colores, gana el **último**.

## Permisos y dónde se declaran

| Plataforma | Archivo | Permiso |
|---|---|---|
| Android | `Platforms/Android/AndroidManifest.xml` | `RECORD_AUDIO` (micrófono) y `<queries>` con `android.speech.RecognitionService` y `TTS_SERVICE` (en Android 11+ hace falta para encontrar el servicio de voz). |
| iOS | `Platforms/iOS/Info.plist` | `NSMicrophoneUsageDescription` y `NSSpeechRecognitionUsageDescription` |
| Mac Catalyst | `Platforms/MacCatalyst/Info.plist` | Los mismos que iOS |

En tiempo de ejecución se piden con `speechToText.RequestPermissions()`, que pide micrófono y reconocimiento de voz a la vez.
Si el usuario los deniega se muestra un aviso con `DisplayAlertAsync`.

## Elementos XAML y su función (`MainPage.xaml`)

| Elemento | `x:Name` | Función |
|---|---|---|
| `ScrollView` + `VerticalStackLayout` | — | Contenedor con scroll; coloca todo en columna. |
| `Border` | `RecuadroColor` | El recuadro que cambia de color. |
| `Label` (dentro del Border) | `LblNombreColor` | Nombre del color actual. |
| `Button` | `BtnEscuchar` | Empieza / para de escuchar. Su texto cambia a «⏹ Parar». |
| `Label` | `LblEstado` | Estado del micrófono: parado, escuchando, silencio. |
| `Label` | `LblParcial` | Texto reconocido en directo (resultado parcial). |
| `Label` | `LblRespuesta` | Respuesta de la app al comando. |
| `Switch` | `SwHablar` | Activa o desactiva que la app conteste hablando. |
| `Label` | `LblComandos` | Lista de comandos que se pueden decir. |

## Variables y objetos del code-behind (`MainPage.xaml.cs`)

| Miembro | Tipo | Para qué sirve |
|---|---|---|
| `speechToText` | `ISpeechToText` | Servicio del Toolkit (`SpeechToText.Default`) que convierte voz en texto. |
| `idioma` | `CultureInfo` | Idioma del reconocimiento (`es-ES`). |
| `comandos` | `Dictionary<string, (string, Color)>` | Palabra normalizada → nombre y color. Para añadir un color basta con añadir una línea. |
| `escuchando` | `bool` | Indica si el micrófono está activo, para saber si el botón empieza o para. |
| `ProcesarComando()` | método | Compara el texto con los comandos y cambia la UI. |
| `CambiarColor()` | método | Pinta el recuadro y elige texto blanco o negro según la luminosidad. |
| `Responder()` | método | Muestra la respuesta y la dice con `TextToSpeech` en español. |
| `Normalizar()` | método | Minúsculas, sin tildes y sin signos. |

## Eventos y sus manejadores

| Evento | Manejador | Qué hace |
|---|---|---|
| `Button.Clicked` | `OnEscucharClicked` | Pide permisos y llama a `StartListenAsync` (o `StopListenAsync` si ya escuchaba). |
| `ISpeechToText.RecognitionResultUpdated` | `OnResultadoParcial` | Muestra el texto parcial en `LblParcial`. |
| `ISpeechToText.RecognitionResultCompleted` | `OnResultadoFinal` | Con el texto final llama a `ProcesarComando`. |
| `ISpeechToText.StateChanged` | `OnEstadoCambiado` | Actualiza `LblEstado` y el texto del botón. |
| `ContentPage.OnAppearing` | (override) | Se suscribe a los eventos del reconocedor. |
| `ContentPage.OnDisappearing` | (override) | Se desuscribe y para el micrófono si estaba escuchando. |

Los eventos del reconocedor pueden llegar **desde otro hilo**, por eso todo lo que toca la interfaz
va dentro de `MainThread.BeginInvokeOnMainThread(...)`.

`StartListenAsync` usa `AutoStopSilenceTimeout = 2 s`: tras 2 segundos de silencio deja de escuchar sola
y lanza el resultado final.

## Cómo ejecutarla

1. Móvil Android con **depuración USB** activada (el emulador no tiene micrófono real).
2. Abrir `VozColores.csproj` en Visual Studio 2026, elegir el móvil y pulsar ▶.
3. O por consola: `dotnet build -t:Run -f net10.0-android`

> ⚠️ **La ruta del proyecto no puede tener tildes ni «ñ»** (por ejemplo `C:\Users\Rubén\...`).
> La herramienta `aapt2` de Android falla con el error `APT2265`. Usad una carpeta como `C:\DAM\VozColores`.
