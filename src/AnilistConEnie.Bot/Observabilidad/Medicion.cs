using System.Diagnostics;

namespace AnilistConEnie.Bot.Observabilidad;

// Medición en curso del comando/evento/tarea que se está ejecutando. La duración que se reporta como
// métrica es el tiempo de respuesta: el tramo de trabajo más largo entre esperas de interacción del
// usuario (botones, selects, modales). Ni las esperas ni la cantidad de páginas que se recorran lo inflan.
public sealed class Medicion
{
    private static readonly AsyncLocal<Medicion?> MedicionActual = new();

    private long _inicioTramo = Stopwatch.GetTimestamp();
    private TimeSpan _tramoMasLargo;

    private Medicion()
    {
    }

    public static Medicion? Actual => MedicionActual.Value;

    public string Resultado { get; set; } = Telemetria.ResultadoOk;

    public TimeSpan EsperaUsuario { get; private set; }

    public TimeSpan TiempoRespuesta => MasLargo(_tramoMasLargo, Stopwatch.GetElapsedTime(_inicioTramo));

    public static Medicion Iniciar() => MedicionActual.Value = new Medicion();

    public void RegistrarEspera(long inicio, long fin)
    {
        _tramoMasLargo = MasLargo(_tramoMasLargo, Stopwatch.GetElapsedTime(_inicioTramo, inicio));
        _inicioTramo = fin;
        EsperaUsuario += Stopwatch.GetElapsedTime(inicio, fin);
    }

    private static TimeSpan MasLargo(TimeSpan a, TimeSpan b) => a > b ? a : b;
}

public static class EsperaUsuarioExtensions
{
    public static async Task<T> EsperandoUsuario<T>(this Task<T> espera)
    {
        long inicio = Stopwatch.GetTimestamp();

        try
        {
            return await espera;
        }
        finally
        {
            Medicion.Actual?.RegistrarEspera(inicio, Stopwatch.GetTimestamp());
        }
    }
}
