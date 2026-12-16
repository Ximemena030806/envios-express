using System.Text.RegularExpressions;

namespace NexusFlow.Core;

public enum Urgencia { Estandar, Express }
public enum EstadoEnvio { EnAlmacen, EnTransito, Entregado }

public sealed record Cliente(string Nombre);
public sealed record Pedido(string CodigoPostal, int Origen, int Destino, Urgencia Urgencia);
public sealed record DatosEnvio(string Guia, Cliente Cliente, Pedido Pedido, decimal Peso);
public sealed record Envio(DatosEnvio Datos, long Turno, EstadoEnvio Estado = EstadoEnvio.EnAlmacen, string? Unidad = null)
{
    public string Guia => Datos.Guia;
}
public sealed record Vehiculo(string Id, string Nombre, decimal Capacidad);
public sealed record CargaVehicular(Vehiculo Vehiculo, decimal Carga, int Nodo = 0, IReadOnlyList<int>? Camino = null, int Paso = 0)
{
    public bool Disponible => Camino is null && Carga == 0;
    public int? SiguienteParada { get; init; }
    public int? UltimaEntrega { get; init; }
}
/// <summary>Posición actual y avance dentro del itinerario. Paso evita ambigüedad cuando el regreso repite nodos.</summary>
public sealed record PosicionUnidad(int Nodo, int[]? Camino = null, int Paso = 0);
public sealed record MovimientoUnidad(string Unidad, PosicionUnidad Antes, PosicionUnidad Despues);
public sealed record LoteEnvios(Envio[] Antes, Envio[] Despues);
public sealed record Cambio(string Accion, Envio? Antes, Envio? Despues, MovimientoUnidad? Movimiento = null, LoteEnvios? Lote = null)
{
    public string Guia => (Despues ?? Antes ?? Lote?.Despues.FirstOrDefault() ?? Lote?.Antes.FirstOrDefault())?.Guia
        ?? Movimiento?.Unidad ?? "Lote";
}
public sealed record Evento(DateTimeOffset Hora, string Accion, string Guia, string Estado);
public sealed record Instantanea(long SiguienteTurno, Envio[] Envios, Cambio[] PendientesDeDeshacer, Evento[] Bitacora,
    PosicionUnidad[]? Posiciones = null);

public interface IAlmacenEstado
{
    Instantanea? Leer();
    void Guardar(Instantanea estado);
}

public sealed class ArchivoAlmacen(string ruta) : IAlmacenEstado
{
    private readonly ArchivoJson<Instantanea> archivo = new(ruta, "El archivo del almacén está vacío.");
    public Instantanea? Leer() => archivo.Leer();
    public void Guardar(Instantanea estado) => archivo.Guardar(estado);
}

/// <summary>Coordina los índices, la flota y la pila. Los cambios representan imágenes anterior y posterior.</summary>
public sealed partial class Almacen
{
    private sealed class Entrada(Envio envio)
    {
        public Envio Envio { get; } = envio;
        public Monticulo<Envio>.Referencia? EnCola { get; set; }
    }

    private static readonly Vehiculo[] Flota =
    [
        new("VH-01", "Moto de reparto", 35), new("VH-02", "Van urbana", 120),
        new("VH-03", "Furgón mediano", 280), new("VH-04", "Camión ligero", 550),
        new("VH-05", "Camión de carga", 900), new("VH-06", "Tráiler logístico", 1_500)
    ];

    // Una unidad queda asignada desde el inicio a cada zona de la red de demostración.
    // La central conserva una segunda unidad porque concentra mayor demanda.
    private static readonly int[] BasesIniciales = [0, 0, 1, 2, 3, 4];

    private readonly TablaHash<Entrada> catalogo = new();
    private readonly Monticulo<Envio> cola = new(CompararTurno);
    private readonly Pila<Cambio> deshacer = new();
    private readonly ArregloDinamico<Evento> bitacora = new();
    private readonly decimal[] cargas = new decimal[Flota.Length];
    private readonly PosicionUnidad[] posiciones;
    private readonly IAlmacenEstado? archivo;
    private readonly Func<int> contarNodos;
    private readonly bool distribuirFlotaPorZona;
    private long siguienteTurno = 1;

    public Almacen(int cantidadNodos, IAlmacenEstado? archivo = null, bool incluirDemo = false, bool distribuirFlotaPorZona = false)
        : this(() => cantidadNodos, archivo, incluirDemo, distribuirFlotaPorZona) { }

    public Almacen(RedLogistica red, IAlmacenEstado? archivo = null, bool incluirDemo = false, bool distribuirFlotaPorZona = false)
        : this(() => red.Nodos.Count, archivo, incluirDemo, distribuirFlotaPorZona) { }

    private Almacen(Func<int> contarNodos, IAlmacenEstado? archivo, bool incluirDemo, bool distribuirFlotaPorZona)
    {
        if (contarNodos() <= 0) throw new ArgumentOutOfRangeException("cantidadNodos");
        this.contarNodos = contarNodos;
        this.archivo = archivo;
        this.distribuirFlotaPorZona = distribuirFlotaPorZona;
        posiciones = distribuirFlotaPorZona ? CrearPosicionesIniciales(contarNodos()) : Flota.Select(_ => new PosicionUnidad(0)).ToArray();
        var estado = archivo?.Leer();
        if (estado is not null) Cargar(estado);
        else if (incluirDemo) CargarDemo();
    }

    private static PosicionUnidad[] CrearPosicionesIniciales(int cantidadNodos)
    {
        var resultado = new PosicionUnidad[Flota.Length];
        // La distribución por zonas corresponde a la red demostrativa de cinco nodos.
        // En redes más pequeñas no se inventan zonas: todas las unidades parten del nodo 0.
        if (cantidadNodos <= BasesIniciales.Max())
        {
            for (int i = 0; i < resultado.Length; i++) resultado[i] = new PosicionUnidad(0);
            return resultado;
        }
        for (int i = 0; i < resultado.Length; i++)
        {
            int baseAsignada = i < BasesIniciales.Length ? BasesIniciales[i] : 0;
            resultado[i] = new PosicionUnidad(baseAsignada);
        }
        return resultado;
    }

    public int Pendientes => cola.Count;
    public int Count => catalogo.Count;
    public int CapacidadIndice => catalogo.Capacidad;
    public double FactorCarga => catalogo.Carga;
    public string? UltimaAccion => deshacer.IntentarVer(out var cambio) ? $"{cambio.Accion} · {cambio.Guia}" : null;
    public Envio? Proximo => cola.IntentarVer(out var envio) ? envio : null;
    public IEnumerable<Envio> Envios => catalogo.Valores().Select(entrada => entrada.Envio);
    public IEnumerable<Evento> Eventos => bitacora.AArreglo().Reverse();

    /// <summary>Propone una guía consecutiva disponible; la interfaz la muestra al registrar un envío.</summary>
    public string GenerarGuia()
    {
        for (long numero = Math.Max(1, siguienteTurno); ; numero++)
        {
            string candidata = $"EX-{numero:D6}";
            if (!catalogo.Buscar(candidata, out _)) return candidata;
        }
    }

    /// <summary>Detecta un posible registro repetido sin impedir envíos legítimos del mismo cliente.</summary>
    public bool ExistePedidoSimilar(DatosEnvio datos) => Envios.Any(envio =>
        envio.Estado == EstadoEnvio.EnAlmacen &&
        string.Equals(envio.Datos.Cliente.Nombre.Trim(), datos.Cliente.Nombre.Trim(), StringComparison.OrdinalIgnoreCase) &&
        envio.Datos.Pedido.Destino == datos.Pedido.Destino &&
        string.Equals(envio.Datos.Pedido.CodigoPostal.Trim(), datos.Pedido.CodigoPostal.Trim(), StringComparison.Ordinal));
    public IEnumerable<CargaVehicular> Vehiculos => Flota.Select((vehiculo, i) =>
    {
        var posicion = posiciones[i];
        var paradas = ParadasPendientes(i);
        int? siguiente = null;
        if (posicion.Camino is { } recorrido)
        {
            int indice = posicion.Paso;
            if (indice >= 0 && indice + 1 < recorrido.Length) siguiente = recorrido[indice + 1];
        }
        return new CargaVehicular(vehiculo, cargas[i], posicion.Nodo,
            posicion.Camino is { } camino ? Array.AsReadOnly(camino) : null, posicion.Paso)
        {
            SiguienteParada = siguiente,
            UltimaEntrega = paradas.Length > 0 ? paradas[^1] : null
        };
    });

    [GeneratedRegex("^[A-Z0-9-]{3,24}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoGuia();
    [GeneratedRegex("^[0-9]{5}$", RegexOptions.CultureInvariant)]
    private static partial Regex FormatoCodigoPostal();

    public static string NormalizarGuia(string guia) => guia.Trim().ToUpperInvariant();
    public Envio? Buscar(string guia) => catalogo.Buscar(NormalizarGuia(guia), out var entrada) ? entrada.Envio : null;
    public (uint Hash, int Cubeta, string[] Visitadas, bool Encontrada) Trazar(string guia) =>
        catalogo.Trazar(NormalizarGuia(guia));

    /// <summary>Solo bloquea una eliminación si un viaje activo atraviesa el vértice.</summary>
    public void ValidarEliminacionNodo(int id)
    {
        if (posiciones.Any(p => p.Nodo == id || p.Camino?.Contains(id) == true))
            throw new InvalidOperationException("No se puede eliminar este nodo porque forma parte del recorrido de una unidad activa.");
    }

    /// <summary>Reasigna pedidos del vértice retirado y ajusta los índices posteriores.</summary>
    public void ReindexarNodosTrasEliminar(int id, int reemplazo)
    {
        int Mapear(int nodo) => nodo == id ? reemplazo : nodo > id ? nodo - 1 : nodo;
        var anteriores = Envios.ToArray();
        var posteriores = anteriores.Select(envio => envio with
        {
            Datos = envio.Datos with { Pedido = envio.Datos.Pedido with
            {
                Origen = Mapear(envio.Datos.Pedido.Origen),
                Destino = Mapear(envio.Datos.Pedido.Destino)
            }}
        }).ToArray();
        for (int i = 0; i < posiciones.Length; i++)
        {
            var posicion = posiciones[i];
            int[]? camino = posicion.Camino?.Select(Mapear).ToArray();
            posiciones[i] = posicion with { Nodo = Mapear(posicion.Nodo), Camino = camino };
        }
        foreach (var envio in anteriores) Aplicar(envio, null);
        foreach (var envio in posteriores) Aplicar(null, envio);
        deshacer.Vaciar();
        bitacora.Agregar(new Evento(DateTimeOffset.Now, "Red: nodo eliminado", "RED", "Pedidos reubicados y nodos renumerados"));
        try { Guardar(); }
        catch
        {
            bitacora.QuitarEn(bitacora.Count - 1);
            foreach (var envio in posteriores) Aplicar(envio, null);
            foreach (var envio in anteriores) Aplicar(null, envio);
            throw;
        }
    }

    public void Registrar(DatosEnvio datos)
    {
        datos = Validar(datos);
        if (catalogo.Buscar(datos.Guia, out _)) throw new InvalidOperationException("La guía ya está registrada.");
        long turno = siguienteTurno;
        siguienteTurno = checked(turno + 1);
        try { Confirmar(new Cambio("Registro", null, new Envio(datos, turno))); }
        catch { siguienteTurno = turno; throw; }
    }

    /// <summary>Valida un registro de importación sin modificar el almacén.</summary>
    public DatosEnvio ValidarParaImportacion(DatosEnvio datos)
    {
        datos = Validar(datos);
        if (catalogo.Buscar(datos.Guia, out _))
            throw new InvalidOperationException($"La guía {datos.Guia} ya está registrada en el programa.");
        return datos;
    }

    /// <summary>Incorpora un archivo de envíos validado como una sola operación reversible.</summary>
    public int ImportarEnvios(IEnumerable<DatosEnvio> loteEntrada)
    {
        ArgumentNullException.ThrowIfNull(loteEntrada);
        var datosLote = loteEntrada.Select(Validar).ToArray();
        if (datosLote.Length == 0) throw new ArgumentException("El archivo no contiene paquetes.", nameof(loteEntrada));

        var guias = new TablaHash<byte>();
        foreach (var datos in datosLote)
        {
            if (!guias.Agregar(datos.Guia, 0)) throw new InvalidOperationException($"La guía {datos.Guia} está repetida dentro del archivo.");
            if (catalogo.Buscar(datos.Guia, out _)) throw new InvalidOperationException($"La guía {datos.Guia} ya está registrada.");
        }

        long turnoInicial = siguienteTurno;
        try
        {
            var envios = datosLote.Select(datos => new Envio(datos, siguienteTurno++)).ToArray();
            Confirmar(new Cambio($"Importación de {envios.Length:N0} envíos", null, null, Lote: new LoteEnvios([], envios)));
            return envios.Length;
        }
        catch
        {
            siguienteTurno = turnoInicial;
            throw;
        }
    }

    public void Editar(string guia, DatosEnvio datos)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnAlmacen);
        datos = Validar(datos with { Guia = anterior.Guia });
        if (datos != anterior.Datos) Confirmar(new Cambio("Edición", anterior, anterior with { Datos = datos }));
    }

    public void Eliminar(string guia)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnAlmacen);
        Confirmar(new Cambio("Baja", anterior, null));
    }

    public Envio Despachar(string unidad) =>
        Despachar(unidad, Proximo ?? throw new InvalidOperationException("La cola de despacho está vacía."));

    public Envio Despachar(string unidad, string guia) =>
        Despachar(unidad, ExigirEstado(guia, EstadoEnvio.EnAlmacen));

    private Envio Despachar(string unidad, Envio anterior)
    {
        int i = IndiceUnidad(unidad);
        if (posiciones[i].Camino is not null) throw new InvalidOperationException("La unidad ya tiene un viaje activo.");
        decimal libre = Flota[i].Capacidad - cargas[i];
        if (anterior.Datos.Peso > libre)
            throw new InvalidOperationException($"La guía {anterior.Guia} pesa {anterior.Datos.Peso:0.##} kg. La unidad tiene {libre:0.##} kg libres.");
        var enviado = anterior with { Estado = EstadoEnvio.EnTransito, Unidad = unidad };
        var movimiento = cargas[i] == 0 ? new MovimientoUnidad(unidad, posiciones[i], new PosicionUnidad(anterior.Datos.Pedido.Origen)) : null;
        Confirmar(new Cambio("Despacho", anterior, enviado, movimiento));
        return enviado;
    }

    public void Entregar(string guia)
    {
        Envio anterior = ExigirEstado(guia, EstadoEnvio.EnTransito);
        string unidad = anterior.Unidad!;
        int i = IndiceUnidad(unidad);
        var posicion = posiciones[i];
        int destino = anterior.Datos.Pedido.Destino;
        if (posicion.Camino is not null && posicion.Nodo != destino)
            throw new InvalidOperationException("Confirma la llegada al destino de esta guía antes de entregarla.");
        bool fin = cargas[i] == anterior.Datos.Peso;
        var movimiento = fin ? new MovimientoUnidad(unidad, posicion, new PosicionUnidad(destino)) : null;
        Confirmar(new Cambio("Entrega", anterior, anterior with { Estado = EstadoEnvio.Entregado }, movimiento));
    }

    public bool Deshacer()
    {
        if (!deshacer.IntentarVer(out var cambio)) return false;
        Aplicar(cambio, inverso: true);
        deshacer.IntentarDesapilar(out _);
        bitacora.Agregar(NuevoEvento(cambio, inverso: true));
        try { Guardar(); }
        catch
        {
            bitacora.QuitarEn(bitacora.Count - 1);
            deshacer.Apilar(cambio);
            Aplicar(cambio);
            throw;
        }
        return true;
    }

    public static int CompararTurno(Envio a, Envio b)
    {
        int urgencia = b.Datos.Pedido.Urgencia.CompareTo(a.Datos.Pedido.Urgencia);
        return urgencia != 0 ? urgencia : a.Turno.CompareTo(b.Turno);
    }

    private void Confirmar(Cambio cambio)
    {
        Aplicar(cambio);
        deshacer.Apilar(cambio);
        bitacora.Agregar(NuevoEvento(cambio));
        try { Guardar(); }
        catch
        {
            bitacora.QuitarEn(bitacora.Count - 1);
            deshacer.IntentarDesapilar(out _);
            Aplicar(cambio, inverso: true);
            throw;
        }
    }

    private void Aplicar(Cambio cambio, bool inverso = false)
    {
        Aplicar(inverso ? cambio.Despues : cambio.Antes, inverso ? cambio.Antes : cambio.Despues);
        if (cambio.Lote is { } lote)
        {
            var antes = inverso ? lote.Despues : lote.Antes;
            var despues = inverso ? lote.Antes : lote.Despues;
            for (int i = 0; i < Math.Max(antes.Length, despues.Length); i++)
                Aplicar(i < antes.Length ? antes[i] : null, i < despues.Length ? despues[i] : null);
        }
        if (cambio.Movimiento is { } movimiento)
        {
            int i = IndiceUnidad(movimiento.Unidad);
            var posicion = inverso ? movimiento.Antes : movimiento.Despues;
            // Conserva el recorrido aunque se haya entregado la última guía: la unidad debe regresar a la central.
            posiciones[i] = posicion;
        }
    }

    private void Aplicar(Envio? antes, Envio? despues)
    {
        if (antes is not null)
        {
            if (!catalogo.Buscar(antes.Guia, out var entrada))
                throw new InvalidDataException("La operación hace referencia a una guía ausente.");
            if (entrada.EnCola is { } referencia) cola.Quitar(referencia);
            if (antes.Estado == EstadoEnvio.EnTransito) cargas[IndiceUnidad(antes.Unidad!)] -= antes.Datos.Peso;
            catalogo.Quitar(antes.Guia);
        }
        if (despues is not null)
        {
            var entrada = new Entrada(despues);
            if (!catalogo.Agregar(despues.Guia, entrada)) throw new InvalidDataException("El almacén contiene guías duplicadas.");
            if (despues.Estado == EstadoEnvio.EnAlmacen) entrada.EnCola = cola.Agregar(despues);
            if (despues.Estado == EstadoEnvio.EnTransito) cargas[IndiceUnidad(despues.Unidad!)] += despues.Datos.Peso;
        }
    }

    private static Evento NuevoEvento(Cambio cambio, bool inverso = false)
    {
        string accion = inverso ? $"Deshacer {cambio.Accion.ToLowerInvariant()}" : cambio.Accion;
        var envio = inverso ? cambio.Antes : cambio.Despues;
        string estado = envio is not null ? NombreEstado(envio.Estado) : "Retirado";
        if (cambio.Lote is { } lote)
        {
            var loteActual = inverso ? lote.Antes : lote.Despues;
            estado = loteActual.Length == 0 ? "Sin envíos" : $"{loteActual.Length:N0} guías · {NombreEstado(loteActual[0].Estado)}";
        }
        else if (envio is null && cambio.Movimiento is { } movimiento)
        {
            var posicion = inverso ? movimiento.Antes : movimiento.Despues;
            estado = posicion.Camino is null ? "Disponible" : "En viaje";
        }
        return new Evento(DateTimeOffset.Now, accion, cambio.Guia, estado);
    }

    public static string NombreEstado(EstadoEnvio estado) => estado switch
    {
        EstadoEnvio.EnAlmacen => "En almacén",
        EstadoEnvio.EnTransito => "En tránsito",
        EstadoEnvio.Entregado => "Entregado",
        _ => throw new ArgumentOutOfRangeException(nameof(estado))
    };

    private Envio ExigirEstado(string guia, EstadoEnvio estado)
    {
        var envio = Buscar(guia) ?? throw new InvalidOperationException("La guía no existe.");
        if (envio.Estado != estado) throw new InvalidOperationException($"La guía debe estar en estado «{NombreEstado(estado)}».");
        return envio;
    }

    private DatosEnvio Validar(DatosEnvio datos)
    {
        string guia = NormalizarGuia(datos.Guia);
        string cliente = datos.Cliente.Nombre.Trim();
        string cp = datos.Pedido.CodigoPostal.Trim();
        if (!FormatoGuia().IsMatch(guia)) throw new ArgumentException("Escribe una guía de 3 a 24 letras, dígitos o guiones.");
        if (cliente.Length is < 2 or > 100) throw new ArgumentException("Escribe un nombre de cliente de 2 a 100 caracteres.");
        if (!FormatoCodigoPostal().IsMatch(cp)) throw new ArgumentException("El código postal debe tener cinco dígitos.");
        if (datos.Peso <= 0 || datos.Peso > Flota[^1].Capacidad)
            throw new ArgumentException($"El peso debe ser mayor que cero y de hasta {Flota[^1].Capacidad:0} kg.");
        int cantidadNodos = contarNodos();
        if (!Enum.IsDefined(datos.Pedido.Urgencia) || (uint)datos.Pedido.Origen >= (uint)cantidadNodos ||
            (uint)datos.Pedido.Destino >= (uint)cantidadNodos || datos.Pedido.Origen == datos.Pedido.Destino)
            throw new ArgumentException("Selecciona una urgencia y dos nodos distintos de la red.");
        return datos with { Guia = guia, Cliente = new Cliente(cliente), Pedido = datos.Pedido with { CodigoPostal = cp } };
    }

    private static int IndiceUnidad(string id)
    {
        for (int i = 0; i < Flota.Length; i++)
            if (Flota[i].Id == id) return i;
        throw new ArgumentException("Selecciona una unidad válida.", nameof(id));
    }

    private void Guardar()
    {
        if (archivo is null) return;
        archivo.Guardar(new Instantanea(siguienteTurno, Envios.ToArray(),
            deshacer.DesdeCima().Reverse().ToArray(), bitacora.AArreglo(), posiciones.ToArray()));
    }

    private void Cargar(Instantanea estado)
    {
        if (estado.Envios is null || estado.PendientesDeDeshacer is null || estado.Bitacora is null ||
            estado.SiguienteTurno <= 0) throw new InvalidDataException("El archivo del almacén está incompleto.");
        foreach (var envio in estado.Envios)
        {
            if (Validar(envio.Datos) != envio.Datos || !Enum.IsDefined(envio.Estado) ||
                envio.Turno <= 0 || envio.Turno >= estado.SiguienteTurno ||
                (envio.Estado == EstadoEnvio.EnAlmacen ? envio.Unidad is not null : envio.Unidad is null))
                throw new InvalidDataException("El archivo contiene un envío inválido.");
            Aplicar(null, envio);
        }
        for (int i = 0; i < Flota.Length; i++)
            if (cargas[i] > Flota[i].Capacidad) throw new InvalidDataException("El archivo excede la capacidad de una unidad.");
        CargarPosiciones(estado.Posiciones);
        foreach (var cambio in estado.PendientesDeDeshacer) deshacer.Apilar(cambio);
        bitacora.AgregarRango(estado.Bitacora);
        siguienteTurno = estado.SiguienteTurno;
    }

    // Datos de demostración independientes para la consola Envíos Express.
    private void CargarDemo()
    {
        const Urgencia E = Urgencia.Express, S = Urgencia.Estandar;
        foreach (var (guia, cliente, cp, peso, urgencia, origen, destino) in new (string, string, string, decimal, Urgencia, int, int)[]
        {
            ("NF-4101", "Estudio Mar", "44100", 22.5m, S, 0, 3),
            ("NF-4102", "Clínica Norte", "76000", 31, E, 0, 4),
            ("NF-4104", "Mercado Uno", "64000", 128, S, 0, 2),
            ("NF-4112", "Oficina Cero", "72000", 19, S, 0, 3),
            ("NF-4117", "Taller Central", "83200", 280, E, 0, 4),
            ("NF-4123", "Bodega Litoral", "97000", 42, E, 0, 2)
        })
        {
            var datos = Validar(new DatosEnvio(guia, new Cliente(cliente), new Pedido(cp, origen, destino, urgencia), peso));
            Aplicar(null, new Envio(datos, siguienteTurno++));
        }
        // Todas las unidades inician disponibles en la central para facilitar el despacho.
        Guardar();
    }
}
