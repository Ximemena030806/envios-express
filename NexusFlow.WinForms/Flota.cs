using NexusFlow.Core;
using System.Text.Json;

namespace NexusFlow.WinForms;

internal sealed partial class VentanaPrincipal
{
    private readonly DataGridView flota = Vista.Tabla(("Unidad", 72), ("Vehículo", 105), ("Última ubicación", 145),
        ("Estado", 92), ("Próxima parada", 125), ("Carga", 93));
    private readonly DataGridView disponibilidad = Vista.Tabla(("Ubicación", 145), ("Disponibles", 105));
    private readonly DataGridView transito = Vista.Tabla(("Guía", 94), ("Destino", 148), ("Peso", 71));
    private readonly Label resumenFlota = Vista.Etiqueta("", 10, true, Vista.Secundario);
    private readonly ProgressBar progresoRuta = new() { Dock = DockStyle.Fill, Style = ProgressBarStyle.Continuous, Minimum = 0, Maximum = 100 };
    private readonly Label etiquetaProgreso = Vista.Etiqueta("Selecciona una unidad para ver el avance.", 9, false, Vista.Secundario);
    private MapaRed mapaFlota = null!;
    private Button confirmarLlegada = null!;
    private Button reasignarUnidad = null!;
    private Button marcarEntrega = null!;
    private bool refrescandoFlota;
    private CargaVehicular? UnidadFlota => flota.CurrentRow?.Tag as CargaVehicular;

    private Control PrepararFlota()
    {
        flota.AccessibleName = "Ubicación de los vehículos";
        disponibilidad.AccessibleName = "Vehículos disponibles por ubicación";
        transito.AccessibleName = "Paquetes a bordo de la unidad seleccionada";
        flota.DefaultCellStyle.Font = Vista.Fuente(8);
        transito.DefaultCellStyle.Font = Vista.Fuente(8);
        mapaFlota = new MapaRed(red) { AccessibleName = "Mapa de avance del vehículo", ModoCompacto = true };

        confirmarLlegada = Vista.Boton("Confirmar llegada", ConfirmarLlegada, true);
        reasignarUnidad = Vista.Boton("Reasignar ubicación", ReasignarUnidad);
        marcarEntrega = Vista.Boton("Marcar entrega", Entregar);
        var exportarViaje = Vista.Boton("Exportar entregas JSON", ExportarEntregas);
        var acciones = Vista.Barra();
        acciones.Controls.AddRange([confirmarLlegada, reasignarUnidad, marcarEntrega, exportarViaje]);

        var layout = Vista.Columna((SizeType.Absolute, 37), (SizeType.Absolute, 26), (SizeType.Absolute, 149), (SizeType.Absolute, 44), (SizeType.Percent, 100));
        layout.Controls.Add(resumenFlota, 0, 0);
        var avance = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        avance.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
        avance.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        avance.Controls.Add(etiquetaProgreso, 0, 0);
        avance.Controls.Add(progresoRuta, 1, 0);
        layout.Controls.Add(avance, 0, 1);
        layout.Controls.Add(flota, 0, 2);
        layout.Controls.Add(acciones, 0, 3);
        var tablas = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0) };
        tablas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        tablas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        tablas.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        var porUbicacion = Vista.Columna((SizeType.Absolute, 34), (SizeType.Percent, 100));
        porUbicacion.Margin = new Padding(0, 0, 12, 0);
        porUbicacion.Controls.Add(Vista.Etiqueta("Disponibilidad por ubicación", 10, true), 0, 0);
        porUbicacion.Controls.Add(disponibilidad, 0, 1);
        tablas.Controls.Add(porUbicacion, 0, 0);
        var carga = Vista.Columna((SizeType.Absolute, 34), (SizeType.Percent, 100));
        carga.Controls.Add(Vista.Etiqueta("Paquetes a bordo", 10, true), 0, 0);
        carga.Controls.Add(transito, 0, 1);
        tablas.Controls.Add(carga, 1, 0);
        var mapa = Vista.Columna((SizeType.Absolute, 34), (SizeType.Percent, 100));
        mapa.Margin = new Padding(12, 0, 0, 0);
        mapa.Controls.Add(Vista.Etiqueta("Mapa de avance", 10, true), 0, 0);
        mapa.Controls.Add(mapaFlota, 0, 1);
        tablas.Controls.Add(mapa, 2, 0);
        layout.Controls.Add(tablas, 0, 4);

        flota.CurrentCellChanged += (_, _) => { if (!refrescandoFlota) RefrescarUnidadFlota(); };
        transito.CurrentCellChanged += (_, _) => ActualizarEntrega();
        return Vista.Tarjeta(layout);
    }

    private void RefrescarFlota()
    {
        string? id = UnidadFlota?.Vehiculo.Id;
        var unidades = almacen.Vehiculos.ToArray();
        refrescandoFlota = true;
        try
        {
            flota.Rows.Clear();
            foreach (var vehiculo in unidades)
            {
                string estado = vehiculo.Disponible ? "Disponible" : vehiculo.Camino is null ? "En tránsito" : "En viaje";
                Vista.Agregar(flota, vehiculo, vehiculo.Vehiculo.Id, vehiculo.Vehiculo.Nombre, NombreNodo(vehiculo.Nodo), estado,
                    vehiculo.SiguienteParada is { } parada ? NombreNodo(parada) : "—",
                    $"{vehiculo.Carga:0.##} / {vehiculo.Vehiculo.Capacidad:0.##} kg");
            }
            if (id is not null) SeleccionarUnidadFlota(id);
        }
        finally { refrescandoFlota = false; }

        var conteo = unidades.Where(v => v.Disponible).ToLookup(v => v.Nodo);
        disponibilidad.Rows.Clear();
        for (int i = 0; i < red.Nodos.Count; i++)
            Vista.Agregar(disponibilidad, i, NombreNodo(i), conteo[i].Count());
        RefrescarUnidadFlota();
    }

    private void SeleccionarUnidadFlota(string id)
    {
        foreach (DataGridViewRow fila in flota.Rows)
        {
            if (((CargaVehicular)fila.Tag!).Vehiculo.Id != id) continue;
            flota.CurrentCell = fila.Cells[0];
            return;
        }
    }

    private void RefrescarUnidadFlota()
    {
        var vehiculo = UnidadFlota;
        reasignarUnidad.Enabled = vehiculo?.Disponible == true;
        transito.Rows.Clear();
        bool entregasEnParada = false;
        if (vehiculo is not null)
        {
            var carga = almacen.Envios.Where(e => e.Estado == EstadoEnvio.EnTransito && e.Unidad == vehiculo.Vehiculo.Id)
                .OrderBy(e => e.Datos.Pedido.Destino != vehiculo.Nodo).ThenBy(e => e.Turno);
            foreach (var envio in carga)
            {
                Vista.Agregar(transito, envio, envio.Guia, NombreNodo(envio.Datos.Pedido.Destino), PesoTexto(envio));
                entregasEnParada |= envio.Datos.Pedido.Destino == vehiculo.Nodo;
            }
        }
        int porcentaje = vehiculo?.Camino is { Count: > 1 } camino
            ? (int)Math.Round(100d * vehiculo.Paso / (camino.Count - 1)) : vehiculo?.Disponible == true ? 100 : 0;
        progresoRuta.Value = Math.Clamp(porcentaje, 0, 100);
        etiquetaProgreso.Text = vehiculo?.Camino is { Count: > 1 }
            ? $"Avance visual de ruta: {porcentaje}% · parada {vehiculo.Paso + 1} de {vehiculo.Camino.Count - 1}"
            : vehiculo is null ? "Selecciona una unidad para ver el avance." : "Unidad disponible en central.";
        mapaFlota.UnidadNodo = vehiculo?.Nodo;
        mapaFlota.UnidadEtiqueta = vehiculo?.Vehiculo.Id;
        mapaFlota.Camino = vehiculo?.Camino?.ToArray() ?? [];
        mapaFlota.Invalidate();
        confirmarLlegada.Enabled = vehiculo?.SiguienteParada.HasValue == true && !entregasEnParada;
        resumenFlota.Text = vehiculo?.SiguienteParada is { } siguiente
            ? vehiculo.UltimaEntrega is { } ultima
                ? $"{vehiculo.Vehiculo.Id} · Próxima parada {NombreNodo(siguiente)} · Última entrega {NombreNodo(ultima)}"
                : $"{vehiculo.Vehiculo.Id} · Próxima parada {NombreNodo(siguiente)} · Regreso a la central"
            : "Las ubicaciones se actualizan al confirmar una llegada o reasignar una unidad.";
        if (vehiculo?.Camino is not null && entregasEnParada)
            resumenFlota.Text = $"{vehiculo.Vehiculo.Id} · Registra las entregas en {NombreNodo(vehiculo.Nodo)}.";
        ActualizarEntrega();
    }

    private void ActualizarEntrega()
    {
        var vehiculo = UnidadFlota;
        marcarEntrega.Enabled = vehiculo is not null && transito.CurrentRow?.Tag is Envio envio
            && (vehiculo.Camino is null || envio.Datos.Pedido.Destino == vehiculo.Nodo);
    }

    private void ConfirmarLlegada() => Ejecutar(() =>
    {
        if (UnidadFlota is not { } vehiculo) return;
        int nodo = almacen.ConfirmarLlegada(vehiculo.Vehiculo.Id);
        RefrescarOperaciones();
        Estado($"{vehiculo.Vehiculo.Id} llegó a {NombreNodo(nodo)}.");
    });

    private void Entregar() => Ejecutar(() =>
    {
        var envio = Seleccion(transito);
        almacen.Entregar(envio.Guia);
        RefrescarOperaciones();
        Estado($"Guía {envio.Guia} entregada en {NombreNodo(envio.Datos.Pedido.Destino)}.");
    });

    private void ReasignarUnidad()
    {
        if (UnidadFlota is not { Disponible: true } vehiculo) return;
        string id = vehiculo.Vehiculo.Id;
        var destino = Vista.Selector(red.Nodos.Select(n => n.Nombre), 270, "Nueva ubicación");
        destino.SelectedIndex = vehiculo.Nodo;
        if (!MostrarEditorRed($"Reasignar {id}", "Guardar ubicación", () => almacen.ReasignarUnidad(id, destino.SelectedIndex),
            ("Ubicación", destino))) return;
        RefrescarOperaciones();
        Estado($"Se actualizó la ubicación de {id}.");
    }

    private void ExportarEntregas() => Ejecutar(() =>
    {
        using var dialogo = new SaveFileDialog { Filter = "Archivo JSON|*.json", FileName = "entregas-envios-express.json", Title = "Exportar reporte de entregas" };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        var datos = almacen.Envios.Where(e => e.Estado == EstadoEnvio.Entregado).OrderBy(e => e.Guia).Select(e => new
        {
            e.Guia, Cliente = e.Datos.Cliente.Nombre, Destino = NombreNodo(e.Datos.Pedido.Destino), e.Datos.Peso,
            Urgencia = UrgenciaTexto(e)
        }).ToArray();
        File.WriteAllText(dialogo.FileName, JsonSerializer.Serialize(new { Generado = DateTimeOffset.Now, Entregas = datos }, new JsonSerializerOptions { WriteIndented = true }));
        Estado($"Reporte JSON exportado: {datos.Length} entrega(s).");
    });
}
