using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace NexusFlow.Core;

/// <summary>Resumen de siete repeticiones de una medición reproducible.</summary>
public sealed record Medicion(
    string Modulo, string Algoritmo, int Registros, string Unidad,
    int OperacionesPorMuestra, double CpuMedianaMs, double CpuMinMs, double CpuMaxMs,
    double RealMedianaMs, double Comparaciones, double Modelo,
    double[] CpuMuestrasMs, double[] RealMuestrasMs);

public static class BancoPruebas
{
    public const int Semilla = 43127;
    public const int Muestras = 7;
    private const int Consultas = 160;
    private readonly record struct PaquetePrueba(int PesoGramos, int CP, bool Express, int Turno);
    private readonly record struct Tiempo(double Cpu, double Real);
    private sealed record MetodoOrdenamiento(string Nombre, Comparison<PaquetePrueba> Comparar,
        Action<PaquetePrueba[], Comparison<PaquetePrueba>> Ordenar);

    private static readonly Comparison<PaquetePrueba> PorPeso = (a, b) =>
    {
        int resultado = a.PesoGramos.CompareTo(b.PesoGramos);
        return resultado != 0 ? resultado : a.Turno.CompareTo(b.Turno);
    };
    private static readonly Comparison<PaquetePrueba> PorCodigoPostal = (a, b) =>
    {
        int resultado = a.CP.CompareTo(b.CP);
        return resultado != 0 ? resultado : a.Turno.CompareTo(b.Turno);
    };
    private static readonly Comparison<PaquetePrueba> PorUrgencia = (a, b) =>
    {
        int resultado = b.Express.CompareTo(a.Express);
        return resultado != 0 ? resultado : a.Turno.CompareTo(b.Turno);
    };
    private static readonly MetodoOrdenamiento[] Ordenamientos =
    [
        new("QuickSort · Peso", PorPeso, Ordenacion.QuickSort),
        new("QuickSort · Código postal", PorCodigoPostal, Ordenacion.QuickSort),
        new("QuickSort · Urgencia", PorUrgencia, Ordenacion.QuickSort),
        new("MergeSort · Peso", PorPeso, Ordenacion.MergeSort),
        new("MergeSort · Código postal", PorCodigoPostal, Ordenacion.MergeSort),
        new("MergeSort · Urgencia", PorUrgencia, Ordenacion.MergeSort)
    ];

    public static Medicion[] Ejecutar(IProgress<string>? progreso = null, CancellationToken cancelacion = default)
    {
        using var proceso = Process.GetCurrentProcess();
        var resultados = new ArregloDinamico<Medicion>();
        _ = MedirTamano(1_000, 2, 1, proceso, cancelacion); // calentamiento fuera de la evidencia
        foreach (int n in new[] { 10_000, 50_000, 100_000 })
        {
            cancelacion.ThrowIfCancellationRequested();
            progreso?.Report($"Midiendo {n:N0} registros: 8 métodos × {Muestras} repeticiones…");
            int lotes = Math.Clamp(360_000 / n, 6, 32);
            resultados.AgregarRango(MedirTamano(n, lotes, Muestras, proceso, cancelacion));
        }
        return resultados.AArreglo();
    }

    private static Medicion[] MedirTamano(int n, int lotes, int muestras, Process proceso, CancellationToken token)
    {
        var random = new Random(Semilla + n);
        var paquetes = new PaquetePrueba[n];
        var guias = new string[n];
        var indice = new TablaHash<int>();
        for (int i = 0; i < n; i++)
        {
            paquetes[i] = new PaquetePrueba(random.Next(500, 25_000), random.Next(100_000), random.Next(2) == 1, i);
            guias[i] = $"EX-{i:D6}";
            indice.Agregar(guias[i], i);
        }

        // 75 % de consultas existentes y 25 % ausentes, igual para hash y secuencial.
        var consultas = new string[Consultas];
        for (int i = 0; i < consultas.Length; i++)
            consultas[i] = i % 4 == 0 ? $"EX-X{i:D6}" : guias[random.Next(n)];
        Mezclar(consultas, random);
        long comparacionesLineales = 0, comparacionesHash = 0;
        foreach (string consulta in consultas)
        {
            int posicion = BuscarSecuencial(guias, consulta);
            comparacionesLineales += posicion < 0 ? guias.Length : posicion + 1;
            var traza = indice.Trazar(consulta);
            if (traza.Encontrada != (posicion >= 0)) throw new InvalidOperationException("Búsquedas inconsistentes.");
            comparacionesHash += traza.Visitadas.Length;
        }

        int repeticionesHash = n < 10_000 ? 128 : 16_384;
        int repeticionesLineales = n < 10_000 ? 2 : Math.Clamp(160_000 / n, 2, 16);
        var tiemposOrden = new Tiempo[Ordenamientos.Length][];
        for (int i = 0; i < tiemposOrden.Length; i++) tiemposOrden[i] = new Tiempo[muestras];
        var hash = new Tiempo[muestras];
        var secuencial = new Tiempo[muestras];

        for (int muestra = 0; muestra < muestras; muestra++)
        {
            token.ThrowIfCancellationRequested();
            // Alternar orden disminuye sesgo por calentamiento de CPU/JIT.
            for (int paso = 0; paso < Ordenamientos.Length; paso++)
            {
                int metodo = muestra % 2 == 0 ? paso : Ordenamientos.Length - 1 - paso;
                tiemposOrden[metodo][muestra] = MedirOrden(paquetes, lotes, Ordenamientos[metodo], proceso, token);
            }
            if (muestra % 2 == 0)
            {
                hash[muestra] = MedirBusqueda(consultas, repeticionesHash, q => indice.Buscar(q, out _), proceso, token);
                secuencial[muestra] = MedirBusqueda(consultas, repeticionesLineales, q => BuscarSecuencial(guias, q) >= 0, proceso, token);
            }
            else
            {
                secuencial[muestra] = MedirBusqueda(consultas, repeticionesLineales, q => BuscarSecuencial(guias, q) >= 0, proceso, token);
                hash[muestra] = MedirBusqueda(consultas, repeticionesHash, q => indice.Buscar(q, out _), proceso, token);
            }
        }

        var resultados = new ArregloDinamico<Medicion>();
        double modeloOrden = n * Math.Log2(n);
        for (int i = 0; i < Ordenamientos.Length; i++)
            resultados.Agregar(Resumir("Ordenamiento", Ordenamientos[i].Nombre, n, "lote", lotes, tiemposOrden[i], Contar(paquetes, Ordenamientos[i]), modeloOrden));
        resultados.Agregar(Resumir("Búsqueda", "Hash", n, "consulta", Consultas * repeticionesHash, hash, (double)comparacionesHash / Consultas, 1));
        resultados.Agregar(Resumir("Búsqueda", "Secuencial", n, "consulta", Consultas * repeticionesLineales, secuencial, (double)comparacionesLineales / Consultas, n));
        return resultados.AArreglo();
    }

    private static int BuscarSecuencial(string[] guias, string consulta)
    {
        for (int i = 0; i < guias.Length; i++)
            if (string.Equals(guias[i], consulta, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static void Mezclar(string[] datos, Random random)
    {
        for (int i = datos.Length - 1; i > 0; i--)
        {
            int otro = random.Next(i + 1);
            (datos[i], datos[otro]) = (datos[otro], datos[i]);
        }
    }

    private static Tiempo MedirOrden(PaquetePrueba[] original, int lotes, MetodoOrdenamiento metodo, Process proceso, CancellationToken token)
    {
        var copias = new PaquetePrueba[lotes][];
        for (int i = 0; i < copias.Length; i++) copias[i] = (PaquetePrueba[])original.Clone();
        var tiempo = Cronometrar(proceso, lotes, () =>
        {
            foreach (var copia in copias)
            {
                token.ThrowIfCancellationRequested();
                metodo.Ordenar(copia, metodo.Comparar);
            }
        });
        foreach (var copia in copias)
            for (int i = 1; i < copia.Length; i++)
                if (metodo.Comparar(copia[i - 1], copia[i]) > 0) throw new InvalidOperationException($"Lote fuera de orden: {metodo.Nombre}.");
        return tiempo;
    }

    private static Tiempo MedirBusqueda(string[] consultas, int repeticiones, Func<string, bool> buscar, Process proceso, CancellationToken token)
    {
        int aciertos = 0;
        var tiempo = Cronometrar(proceso, consultas.Length * repeticiones, () =>
        {
            for (int i = 0; i < repeticiones; i++)
            {
                token.ThrowIfCancellationRequested();
                foreach (string consulta in consultas) if (buscar(consulta)) aciertos++;
            }
        });
        if (aciertos != consultas.Length * 3 / 4 * repeticiones) throw new InvalidOperationException("Conteo de aciertos incorrecto.");
        return tiempo;
    }

    private static Tiempo Cronometrar(Process proceso, int operaciones, Action ejecutar)
    {
        TimeSpan inicioCpu = proceso.TotalProcessorTime;
        long inicioReal = Stopwatch.GetTimestamp();
        ejecutar();
        TimeSpan real = Stopwatch.GetElapsedTime(inicioReal);
        TimeSpan cpu = proceso.TotalProcessorTime - inicioCpu;
        return new Tiempo(cpu.TotalMilliseconds / operaciones, real.TotalMilliseconds / operaciones);
    }

    private static long Contar(PaquetePrueba[] original, MetodoOrdenamiento metodo)
    {
        long comparaciones = 0;
        metodo.Ordenar((PaquetePrueba[])original.Clone(), (a, b) => { comparaciones++; return metodo.Comparar(a, b); });
        return comparaciones;
    }

    private static Medicion Resumir(string modulo, string algoritmo, int n, string unidad, int operaciones, Tiempo[] tiempos, double comparaciones, double modelo)
    {
        var cpu = tiempos.Select(t => t.Cpu).Order().ToArray();
        var real = tiempos.Select(t => t.Real).Order().ToArray();
        return new Medicion(modulo, algoritmo, n, unidad, operaciones, cpu[cpu.Length / 2], cpu[0], cpu[^1], real[real.Length / 2], comparaciones, modelo,
            tiempos.Select(t => t.Cpu).ToArray(), tiempos.Select(t => t.Real).ToArray());
    }

    public static string ComoCsv(IEnumerable<Medicion> filas)
    {
        var lineas = filas.Select(x => FormattableString.Invariant($"{x.Modulo},{x.Algoritmo},{x.Registros},{x.Unidad},{Muestras},{x.OperacionesPorMuestra},{x.CpuMedianaMs:F9},{x.CpuMinMs:F9},{x.CpuMaxMs:F9},{x.RealMedianaMs:F9},{x.Comparaciones:F4},{x.Modelo:F4}"));
        return "modulo,algoritmo,n,unidad,muestras,operaciones_por_muestra,cpu_mediana_ms,cpu_min_ms,cpu_max_ms,real_mediana_ms,comparaciones_por_unidad,modelo_asintotico\n" + string.Join("\n", lineas) + "\n";
    }

    public static string ComoCsvDetallado(IEnumerable<Medicion> filas)
    {
        var lineas = new ArregloDinamico<string>();
        foreach (var fila in filas)
            for (int i = 0; i < fila.CpuMuestrasMs.Length; i++)
                lineas.Agregar(FormattableString.Invariant($"{fila.Modulo},{fila.Algoritmo},{fila.Registros},{fila.Unidad},{i + 1},{fila.OperacionesPorMuestra},{fila.CpuMuestrasMs[i]:F9},{fila.RealMuestrasMs[i]:F9}"));
        return "modulo,algoritmo,n,unidad,repeticion,operaciones,cpu_ms_por_unidad,real_ms_por_unidad\n" + string.Join("\n", lineas) + "\n";
    }

    public static string DescribirEntorno() => string.Join(Environment.NewLine,
    [
        DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture), RuntimeInformation.OSDescription, RuntimeInformation.FrameworkDescription,
        $"Semilla fija: {Semilla}.", "Tamaños: 10,000; 50,000; 100,000.",
        $"Métodos: 6 ordenamientos y 2 búsquedas. Repeticiones por método/tamaño: {Muestras}.",
        $"Consultas: {Consultas}; 75 % existentes y 25 % ausentes. CPU y tiempo real normalizados por operación."
    ]) + Environment.NewLine;
}
