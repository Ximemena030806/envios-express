namespace NexusFlow.Core;

public sealed partial class Almacen
{
    public IEnumerable<Envio> PaquetesParaViaje(int origen, IReadOnlyList<int>? camino = null)
    {
        var destinos = camino?.Skip(1).ToHashSet();
        return Envios.Where(envio => envio.Estado == EstadoEnvio.EnAlmacen
            && envio.Datos.Pedido.Origen == origen
            && (destinos is null || destinos.Contains(envio.Datos.Pedido.Destino)));
    }

    public ResultadoRuta IniciarViaje(string unidad, RedLogistica red, int origen, int destino, IEnumerable<string> guias)
    {
        int i = IndiceUnidad(unidad);
        if (posiciones[i].Camino is not null || cargas[i] != 0 || posiciones[i].Nodo != origen)
            throw new InvalidOperationException("Selecciona una unidad disponible en el punto de partida.");
        if (origen == destino) throw new ArgumentException("Selecciona un destino final distinto al punto de partida.");
        var ruta = red.Dijkstra(origen, destino, capturarTraza: false);
        if (!ruta.Distancia.HasValue) throw new InvalidOperationException("La ruta seleccionada no está disponible.");

        var elegibles = PaquetesParaViaje(origen, ruta.Camino).ToDictionary(envio => envio.Guia);
        var seleccion = guias.Select(NormalizarGuia).Distinct().ToArray();
        // Si no se seleccionaron guías, se carga automáticamente todo lo que queda de paso,
        // respetando prioridad y capacidad de la unidad.
        if (seleccion.Length == 0)
        {
            decimal libre = Flota[i].Capacidad;
            seleccion = elegibles.Values.OrderBy(envio => envio, Comparer<Envio>.Create(CompararTurno)).Where(envio =>
            {
                if (envio.Datos.Peso > libre) return false;
                libre -= envio.Datos.Peso;
                return true;
            }).Select(envio => envio.Guia).ToArray();
        }
        if (seleccion.Length == 0) throw new InvalidOperationException("No hay paquetes de paso que quepan en este vehículo.");
        var antes = seleccion.Select(guia => elegibles.TryGetValue(guia, out var envio)
            ? envio : throw new InvalidOperationException($"La guía {guia} ya no está disponible para esta ruta.")).ToArray();
        if (antes.Sum(envio => envio.Datos.Peso) > Flota[i].Capacidad)
            throw new InvalidOperationException("La carga seleccionada supera la capacidad de la unidad.");
        var destinos = antes.Select(envio => envio.Datos.Pedido.Destino).ToHashSet();
        int ultima = Array.FindLastIndex(ruta.Camino, destinos.Contains);
        if (ultima < ruta.Camino.Length - 1)
        {
            var caminoReal = ruta.Camino[..(ultima + 1)];
            ruta = ruta with { Camino = caminoReal, Distancia = red.MedirCamino(caminoReal) };
        }

        // Después de la última entrega, la unidad siempre regresa a la central de salida.
        var regreso = red.Dijkstra(ruta.Camino[^1], origen, capturarTraza: false);
        if (!regreso.Distancia.HasValue) throw new InvalidOperationException("No existe una ruta de regreso a la central.");
        var circuito = ruta.Camino.Concat(regreso.Camino.Skip(1)).ToArray();
        ruta = ruta with { Camino = circuito, Distancia = ruta.Distancia + regreso.Distancia };
        var despues = antes.Select(envio => envio with { Estado = EstadoEnvio.EnTransito, Unidad = unidad }).ToArray();
        var movimiento = new MovimientoUnidad(unidad, posiciones[i], new PosicionUnidad(origen, circuito, 0));
        Confirmar(new Cambio("Salida de viaje", null, null, movimiento, new LoteEnvios(antes, despues)));
        return ruta;
    }

    public int ConfirmarLlegada(string unidad)
    {
        int i = IndiceUnidad(unidad);
        var posicion = posiciones[i];
        if (posicion.Camino is not { } camino) throw new InvalidOperationException("La unidad no tiene un viaje activo.");
        int indice = posicion.Paso;
        if (indice < 0 || indice >= camino.Length || camino[indice] != posicion.Nodo || indice + 1 >= camino.Length)
            throw new InvalidOperationException("El itinerario de la unidad es inválido o ya terminó.");
        int llegada = camino[indice + 1];
        var antes = Envios.Where(e => e.Unidad == unidad && e.Estado == EstadoEnvio.EnTransito && e.Datos.Pedido.Destino == llegada).ToArray();
        var despues = antes.Select(e => e with { Estado = EstadoEnvio.Entregado }).ToArray();
        var siguiente = indice + 1 == camino.Length - 1 ? new PosicionUnidad(llegada) : posicion with { Nodo = llegada, Paso = indice + 1 };
        var movimiento = new MovimientoUnidad(unidad, posicion, siguiente);
        Confirmar(new Cambio(antes.Length > 0 ? "Llegada y entregas automáticas" : "Llegada a parada", null, null, movimiento,
            antes.Length > 0 ? new LoteEnvios(antes, despues) : null));
        return llegada;
    }

    private int[] ParadasPendientes(int i)
    {
        var posicion = posiciones[i];
        if (posicion.Camino is not { } camino || cargas[i] == 0) return [];

        string unidad = Flota[i].Id;
        var destinos = Envios
            .Where(envio => envio.Unidad == unidad && envio.Estado == EstadoEnvio.EnTransito)
            .Select(envio => envio.Datos.Pedido.Destino)
            .ToHashSet();
        return camino.Skip(posicion.Paso).Where(destinos.Contains).ToArray();
    }

    public void ReasignarUnidad(string unidad, int nodo)
    {
        if ((uint)nodo >= (uint)contarNodos()) throw new ArgumentOutOfRangeException(nameof(nodo));
        int i = IndiceUnidad(unidad);
        var posicion = posiciones[i];
        if (posicion.Camino is not null || cargas[i] != 0)
            throw new InvalidOperationException("Solo puedes reubicar una unidad disponible.");
        if (posicion.Nodo == nodo) return;
        var movimiento = new MovimientoUnidad(unidad, posicion, new PosicionUnidad(nodo));
        Confirmar(new Cambio("Reubicación de unidad", null, null, movimiento));
    }

    private void CargarPosiciones(PosicionUnidad[]? guardadas)
    {
        if (guardadas is null)
        {
            // Los archivos anteriores carecen de ubicaciones. Para la carga anterior se conoce el origen de su primera guía.
            for (int i = 0; i < Flota.Length; i++)
            {
                string unidad = Flota[i].Id;
                var anterior = Envios.Where(e => e.Unidad == unidad && e.Estado == EstadoEnvio.EnTransito).MinBy(e => e.Turno);
                if (anterior is not null) posiciones[i] = new PosicionUnidad(anterior.Datos.Pedido.Origen);
            }
            return;
        }

        int cantidad = Math.Min(guardadas.Length, Flota.Length);
        for (int i = 0; i < cantidad; i++)
        {
            var posicion = guardadas[i];
            if (posicion is null || (uint)posicion.Nodo >= (uint)contarNodos())
                throw new InvalidDataException("El archivo incluye una ubicación de vehículo inválida.");
            if (posicion.Camino is { } camino)
            {
                int parada = posicion.Paso;
                // Un viaje de regreso puede recorrer nodos usados durante la ida.
                if (camino.Length < 2 || parada < 0 || parada >= camino.Length || camino[parada] != posicion.Nodo ||
                    camino.Any(n => (uint)n >= (uint)contarNodos()))
                    throw new InvalidDataException("El archivo incluye un itinerario de vehículo inválido.");
                string unidad = Flota[i].Id;
                if (Envios.Any(e => e.Unidad == unidad && e.Estado == EstadoEnvio.EnTransito &&
                    (e.Datos.Pedido.Origen != camino[0] || Array.IndexOf(camino, e.Datos.Pedido.Destino) < parada)))
                    throw new InvalidDataException("El archivo incluye paquetes fuera del recorrido de su unidad.");
            }
            posiciones[i] = posicion;
        }
        var predeterminadas = distribuirFlotaPorZona
            ? CrearPosicionesIniciales(contarNodos())
            : Flota.Select(_ => new PosicionUnidad(0)).ToArray();
        for (int i = cantidad; i < Flota.Length; i++) posiciones[i] = predeterminadas[i];
    }
}
