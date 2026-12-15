using System.Globalization;
using System.Text;
using CommunityToolkit.Maui.Media;

namespace VozColores;

public partial class MainPage : ContentPage
{
    // Servicio de reconocimiento de voz del Community Toolkit (micrófono -> texto)
    private readonly ISpeechToText speechToText = SpeechToText.Default;

    // Idioma en el que vamos a reconocer la voz
    private readonly CultureInfo idioma = new("es-ES");

    // Comandos de voz: palabra normalizada (sin tildes, en minúsculas) -> (nombre para mostrar, color)
    private readonly Dictionary<string, (string Nombre, Color Color)> comandos = new()
    {
        ["rojo"]     = ("Rojo", Colors.Red),
        ["verde"]    = ("Verde", Colors.Green),
        ["azul"]     = ("Azul", Colors.Blue),
        ["amarillo"] = ("Amarillo", Colors.Yellow),
        ["naranja"]  = ("Naranja", Colors.Orange),
        ["morado"]   = ("Morado", Colors.Purple),
        ["lila"]     = ("Lila", Colors.Violet),
        ["rosa"]     = ("Rosa", Colors.HotPink),
        ["negro"]    = ("Negro", Colors.Black),
        ["blanco"]   = ("Blanco", Colors.White),
        ["gris"]     = ("Gris", Colors.Gray),
        ["marron"]   = ("Marrón", Colors.SaddleBrown),
        ["celeste"]  = ("Celeste", Colors.SkyBlue),
        ["turquesa"] = ("Turquesa", Colors.Turquoise),
        
        // Las claves van en minúsculas porque Normalizar() pasa lo que dices a minúsculas.
        // En español el reconocedor suele escribir "cian", así que aceptamos las dos formas.
    };

    // Colores sin repetir (cian aparece con dos claves) para la lista y el aleatorio
    private IEnumerable<(string Nombre, Color Color)> ColoresDistintos =>
        comandos.Values.DistinctBy(c => c.Nombre);

    // true mientras el micrófono está escuchando
    private bool escuchando;

    public MainPage()
    {
        InitializeComponent();

        // Mostramos la lista de colores que se pueden decir
        LblComandos.Text = string.Join(", ", ColoresDistintos.Select(c => c.Nombre))
                           + "\nY también: «aleatorio» o «reiniciar».";
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        // Nos suscribimos a los eventos del reconocedor
        speechToText.RecognitionResultUpdated += OnResultadoParcial;
        speechToText.RecognitionResultCompleted += OnResultadoFinal;
        speechToText.StateChanged += OnEstadoCambiado;
    }

    protected override async void OnDisappearing()
    {
        base.OnDisappearing();
        // Al salir de la página nos desuscribimos y paramos el micrófono
        speechToText.RecognitionResultUpdated -= OnResultadoParcial;
        speechToText.RecognitionResultCompleted -= OnResultadoFinal;
        speechToText.StateChanged -= OnEstadoCambiado;

        if (escuchando)
            await speechToText.StopListenAsync(CancellationToken.None);
    }

    // Botón: empieza a escuchar o, si ya está escuchando, para
    private async void OnEscucharClicked(object? sender, EventArgs e)
    {
        if (escuchando)
        {
            await speechToText.StopListenAsync(CancellationToken.None);
            return;
        }

        // 1. Pedimos permiso de micrófono y de reconocimiento de voz
        bool concedido = await speechToText.RequestPermissions(CancellationToken.None);
        if (!concedido)
        {
            await DisplayAlertAsync("Permiso denegado",
                "Necesito acceso al micrófono para reconocer tu voz.", "OK");
            return;
        }

        LblParcial.Text = "...";
        LblRespuesta.Text = "Te escucho...";

        // 2. Empezamos a escuchar
        try
        {
            await speechToText.StartListenAsync(new SpeechToTextOptions
            {
                Culture = idioma,
                ShouldReportPartialResults = true,              // para ver el texto mientras hablas
                AutoStopSilenceTimeout = TimeSpan.FromSeconds(2) // para solo tras 2 s de silencio
            }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LblRespuesta.Text = $"No se pudo iniciar el reconocimiento: {ex.Message}";
        }
    }

    // Evento de resultado PARCIAL: llega muchas veces mientras el usuario habla.
    // Solo lo usamos para mostrar el texto en directo, no para ejecutar comandos.
    private void OnResultadoParcial(object? sender, SpeechToTextRecognitionResultUpdatedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() => LblParcial.Text = e.RecognitionResult);
    }

    // Evento de resultado FINAL: llega una vez cuando termina la frase.
    // Aquí es donde comparamos el texto con los comandos.
    private void OnResultadoFinal(object? sender, SpeechToTextRecognitionResultCompletedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            var resultado = e.RecognitionResult;

            if (!resultado.IsSuccessful || string.IsNullOrWhiteSpace(resultado.Text))
            {
                LblRespuesta.Text = "No te he entendido. Inténtalo otra vez.";
                return;
            }

            LblParcial.Text = resultado.Text;
            await ProcesarComando(resultado.Text);
        });
    }

    // Cambia el texto del botón y del estado según lo que haga el micrófono
    private void OnEstadoCambiado(object? sender, SpeechToTextStateChangedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            escuchando = e.State != SpeechToTextState.Stopped;
            BtnEscuchar.Text = escuchando ? "⏹ Parar" : "🎤 Escuchar";
            LblEstado.Text = e.State switch
            {
                SpeechToTextState.Listening => "Estado: escuchando...",
                SpeechToTextState.Silence => "Estado: silencio...",
                _ => "Estado: parado"
            };
        });
    }

    // Compara el texto reconocido con nuestros comandos y cambia la UI
    private async Task ProcesarComando(string texto)
    {
        string normalizado = Normalizar(texto);
        string[] palabras = normalizado.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (palabras.Contains("reiniciar") || palabras.Contains("reinicia"))
        {
            CambiarColor("Sin color", Colors.LightGray);
            await Responder("Recuadro reiniciado");
            return;
        }

        if (palabras.Contains("aleatorio") || palabras.Contains("sorpresa"))
        {
            var lista = ColoresDistintos.ToList();
            var elegido = lista[Random.Shared.Next(lista.Count)];
            CambiarColor(elegido.Nombre, elegido.Color);
            await Responder($"Color aleatorio: {elegido.Nombre}");
            return;
        }

        // Si dice varios colores ("rojo no, azul") nos quedamos con el último
        string? clave = palabras.LastOrDefault(p => comandos.ContainsKey(p));
        if (clave is null)
        {
            await Responder($"«{texto}» no es un color que conozca");
            return;
        }

        var (nombre, color) = comandos[clave];
        CambiarColor(nombre, color);
        await Responder($"color cambiado a {nombre.ToLower()}");
    }

    private void CambiarColor(string nombre, Color color)
    {
        RecuadroColor.BackgroundColor = color;
        LblNombreColor.Text = nombre;
        // Texto blanco o negro según lo oscuro que sea el fondo para que se lea bien
        LblNombreColor.TextColor = color.GetLuminosity() < 0.5f ? Colors.White : Colors.Black;
    }

    // Da respuesta al usuario: por texto y, si el Switch está activado, hablando
    private async Task Responder(string mensaje)
    {
        LblRespuesta.Text = mensaje;

        if (SwHablar.IsToggled)
        {
            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var espanol = locales.FirstOrDefault(l => l.Language.StartsWith("es"));
            await TextToSpeech.Default.SpeakAsync(mensaje, new SpeechOptions { Locale = espanol });
        }
    }

    // Pasa a minúsculas, quita tildes y signos de puntuación: "¡Azúl!" -> "azul"
    private static string Normalizar(string texto)
    {
        string descompuesto = texto.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (char c in descompuesto)
        {
            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria == UnicodeCategory.NonSpacingMark)
                continue;                       // quita la tilde
            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
