using NexusFlow.Core;
using System.Text.Json;

namespace NexusFlow.WinForms;

internal sealed partial class VentanaPrincipal : Form
{
    private readonly Almacen almacen;
    private readonly RedLogistica red;
    private readonly Panel area = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };
    private readonly Label titulo = Vista.Etiqueta("", 23, true);
    private readonly Label bajada = Vista.Etiqueta("", 10, false, Vista.Secundario);
    private readonly Label aviso = Vista.Etiqueta("Listo", 9, false, Vista.Secundario);
    private readonly ArregloDinamico<(Button Boton, Control Pagina, string Titulo, string Bajada)> secciones = new();

    private readonly Label[] indicadores = [
        Vista.Etiqueta("", 23, true), Vista.Etiqueta("", 23, true), Vista.Etiqueta("", 23, true), Vista.Etiqueta("", 23, true)
    ];
    private readonly DataGridView muestra = Vista.Tabla(("Guía", 76), ("Cliente", 134), ("Urgencia", 75), ("Peso", 64), ("Estado", 89));
    private readonly Label prioridadResumen = Vista.Etiqueta("", 17, true);
    private readonly Label detalleResumen = Vista.Etiqueta("", 10, false, Vista.Secundario);

    private readonly DataGridView catalogo = Vista.Tabla(("Guía", 78), ("Cliente", 140), ("CP", 60), ("Peso", 66), ("Urgencia", 80), ("Destino", 107), ("Estado", 90));
    private readonly TextBox guiaConsulta = Vista.Campo("Guía para búsqueda exacta", 165);
    private readonly TextBox clienteConsulta = Vista.Campo("Cliente", 130);
    private readonly ComboBox estadoConsulta = Vista.Selector(["Todos los estados", "En almacén", "En tránsito", "Entregado"], 130, "Estado del envío");
    private ComboBox destinoConsulta = null!;
    private readonly ComboBox ordenar = Vista.Selector(["Orden de ingreso", "Peso ascendente", "Código postal", "Urgencia"], 156, "Orden del catálogo");
    private readonly Label trazaHash = Vista.Etiqueta("", 9, false, Vista.Secundario);
    private readonly Label colisionHash = Vista.Etiqueta("", 9, false, Vista.Secundario);

    private readonly DataGridView bitacora = Vista.Tabla(("Fecha y hora", 122), ("Operación", 138), ("Guía o unidad", 105), ("Estado resultante", 109));
    private readonly Label cima = Vista.Etiqueta("", 11, true);
    private Button? botonDeshacer;
    private int indiceFlota;

    public VentanaPrincipal(Almacen almacen, RedLogistica red)
    {
        this.almacen = almacen;
        this.red = red;
        Text = "Envíos Express";
        Font = Vista.Fuente(10);
        BackColor = Vista.Fondo;
        ForeColor = Vista.Tinta;
        ClientSize = new Size(1360, 820);
        MinimumSize = new Size(1060, 680);
        FormBorderStyle = FormBorderStyle.Sizable;
        ControlBox = true;
        MaximizeBox = true;
        MinimizeBox = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        PrepararVentana();
        RefrescarOperaciones();
        Mostrar(0);
    }

    private void PrepararVentana()
    {
        var marco = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        marco.RowStyles.Add(new RowStyle(SizeType.Absolute, 108));
        marco.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(marco);

        var barra = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Vista.CafeOscuro, ColumnCount = 2, RowCount = 1, Padding = new Padding(24, 12, 20, 12) };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 248));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var marca = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0) };
        var icono = new LogoExpress { Size = new Size(52, 52), BackColor = Vista.CafeOscuro, Margin = new Padding(0, 10, 9, 0) };
        var nombre = Vista.Etiqueta("ENVÍOS\nEXPRESS", 12, true, Color.White);
        nombre.Size = new Size(150, 62);
        nombre.TextAlign = ContentAlignment.MiddleLeft;
        marca.Controls.AddRange([icono, nombre]);
        var menu = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, AutoScroll = true, Margin = new Padding(0), Padding = new Padding(0, 10, 0, 0) };
        barra.Controls.Add(marca, 0, 0);
        barra.Controls.Add(menu, 1, 0);
        marco.Controls.Add(barra, 0, 0);

        var cuerpo = Vista.Columna((SizeType.Absolute, Math.Max(54, titulo.Font.Height + 14)),
            (SizeType.Absolute, 40), (SizeType.Percent, 100), (SizeType.Absolute, 28));
        cuerpo.Padding = new Padding(22, 16, 22, 8);
        cuerpo.Controls.Add(titulo, 0, 0);
        cuerpo.Controls.Add(bajada, 0, 1);
        cuerpo.Controls.Add(area, 0, 2);
        titulo.TextAlign = ContentAlignment.MiddleLeft;
        bajada.TextAlign = ContentAlignment.MiddleLeft;

        var pie = Vista.Etiqueta("Envíos Express", 8, false, Vista.Secundario);
        pie.TextAlign = ContentAlignment.MiddleRight;
        cuerpo.Controls.Add(pie, 0, 3);
        aviso.TextChanged += (_, _) => pie.Text = aviso.Text;
        marco.Controls.Add(cuerpo, 0, 1);

        AgregarSeccion(menu, "Inicio", "Resumen", "Vista rápida de los pedidos y la próxima salida.", PrepararResumen());
        AgregarSeccion(menu, "Pedidos", "Pedidos", "Registra, busca o modifica un pedido.", PrepararCatalogo());
        AgregarSeccion(menu, "Despacho", "Despacho", "Elige una unidad y prepara su recorrido.", PrepararDespacho());
        AgregarSeccion(menu, "Rutas", "Rutas", "Consulta el camino entre dos puntos.", PrepararRutas());
        AgregarSeccion(menu, "Red", "Red", "Edita los puntos y las conexiones.", PrepararConexiones());
        indiceFlota = secciones.Count;
        AgregarSeccion(menu, "Flota", "Flota", "Consulta las unidades y confirma las entregas.", PrepararFlota());
        AgregarSeccion(menu, "Pruebas", "Rendimiento", "Compara el tiempo de los algoritmos.", PrepararRendimiento());
        AgregarSeccion(menu, "Historial", "Historial", "Consulta o deshaz el último cambio.", PrepararBitacora());
    }

    private void AgregarSeccion(FlowLayoutPanel menu, string nombre, string encabezado, string descripcion, Control pagina)
    {
        int indice = secciones.Count;
        var boton = new Button
        {
            Text = nombre, Width = 102, Height = 38, BackColor = Vista.CafeOscuro, ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleCenter, Padding = new Padding(4, 0, 4, 0), FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 6, 0), Font = Vista.Fuente(8.5f, FontStyle.Bold), Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        boton.FlatAppearance.BorderSize = 0;
        boton.FlatAppearance.MouseOverBackColor = ColorTranslator.FromHtml("#56336F");
        boton.Click += (_, _) => Mostrar(indice);
        menu.Controls.Add(boton);
        pagina.Dock = DockStyle.Fill;
        pagina.Visible = false;
        area.Controls.Add(pagina);
        secciones.Agregar((boton, pagina, encabezado, descripcion));
    }

    private void Mostrar(int indice)
    {
        area.SuspendLayout();
        for (int i = 0; i < secciones.Count; i++)
        {
            var seccion = secciones[i];
            bool seleccionada = i == indice;
            seccion.Pagina.Visible = seleccionada;
            seccion.Boton.Enabled = true;
            seccion.Boton.BackColor = seleccionada ? Vista.Verde : Vista.CafeOscuro;
            seccion.Boton.ForeColor = Color.White;
        }
        var actual = secciones[indice];
        actual.Pagina.BringToFront();
        titulo.Text = actual.Titulo;
        bajada.Text = actual.Bajada;
        area.ResumeLayout();
    }

    private Control PrepararResumen()
    {
        var layout = Vista.Columna((SizeType.Absolute, 78), (SizeType.Absolute, 42), (SizeType.Percent, 100));
        var estadoContenido = Vista.Columna((SizeType.Absolute, 26), (SizeType.Percent, 100));
        estadoContenido.Controls.Add(Vista.Etiqueta("PULSO DE OPERACIÓN", 9, true, Vista.Secundario), 0, 0);
        var kpis = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
        var nombres = new[] { "Guías registradas", "En almacén", "En tránsito", "Entregadas" };
        for (int i = 0; i < nombres.Length; i++)
        {
            kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            var interior = Vista.Columna((SizeType.Absolute, 19), (SizeType.Percent, 100));
            interior.Controls.Add(Vista.Etiqueta(nombres[i], 10, true, Vista.Secundario), 0, 0);
            interior.Controls.Add(indicadores[i], 0, 1);
            kpis.Controls.Add(interior, i, 0);
        }
        estadoContenido.Controls.Add(kpis, 0, 1);
        var estado = Vista.Tarjeta(estadoContenido, 16);
        var acciones = Vista.Barra();
        var ir = Vista.Boton("Abrir despacho", () => Mostrar(2), true);
        var nuevo = Vista.Boton("Registrar envío", () => EditarEnvio(null));
        acciones.Controls.AddRange([ir, nuevo]);
        var pedidosContenido = Vista.Columna((SizeType.Absolute, 28), (SizeType.Percent, 100));
        pedidosContenido.Controls.Add(Vista.Etiqueta("ACTIVIDAD RECIENTE", 9, true, Vista.Secundario), 0, 0);
        pedidosContenido.Controls.Add(muestra, 0, 1);
        var pedidos = Vista.Tarjeta(pedidosContenido, 16);
        layout.Controls.Add(estado, 0, 0);
        layout.Controls.Add(acciones, 0, 1);
        layout.Controls.Add(pedidos, 0, 2);
        muestra.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) AbrirRuta((Envio)muestra.Rows[e.RowIndex].Tag!); };
        return layout;
    }

    private Control PrepararCatalogo()
    {
        var layout = Vista.Columna((SizeType.Absolute, 41), (SizeType.Absolute, 43), (SizeType.Percent, 100),
            (SizeType.Absolute, 23), (SizeType.Absolute, 21));
        var acciones = Vista.Barra();
        acciones.Controls.AddRange([
            Vista.Boton("Nuevo envío", () => EditarEnvio(null), true),
            Vista.Boton("Editar", () => Ejecutar(() => EditarEnvio(Seleccion(catalogo)))),
            Vista.Boton("Eliminar", Eliminar),
            Vista.Boton("Ver ruta", () => Ejecutar(() => AbrirRuta(Seleccion(catalogo)))),
            Vista.Boton("Importar paquetes JSON", ImportarPaquetesJson)
        ]);
        guiaConsulta.PlaceholderText = "Número de guía. Ej. 300001";
        guiaConsulta.MaxLength = 24;
        guiaConsulta.CharacterCasing = CharacterCasing.Upper;
        clienteConsulta.PlaceholderText = "Cliente";
        destinoConsulta = Vista.Selector(["Todos los destinos", .. red.Nodos.Select(n => n.Nombre)], 155, "Destino del envío");
        guiaConsulta.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            BuscarGuia();
            e.SuppressKeyPress = true;
        };
        var filtros = Vista.Barra();
        var etiqueta = Vista.Texto("Orden", 9, true, Vista.Secundario);
        etiqueta.Margin = new Padding(12, 11, 7, 0);
        filtros.Controls.AddRange([guiaConsulta, Vista.Boton("Buscar guía", BuscarGuia), Vista.Boton("Ver todas", RestablecerConsulta), clienteConsulta, estadoConsulta, destinoConsulta, etiqueta, ordenar]);
        ordenar.SelectedIndexChanged += (_, _) => RefrescarCatalogo();
        clienteConsulta.TextChanged += (_, _) => RefrescarCatalogo();
        estadoConsulta.SelectedIndexChanged += (_, _) => RefrescarCatalogo();
        destinoConsulta.SelectedIndexChanged += (_, _) => RefrescarCatalogo();
        layout.Controls.Add(acciones, 0, 0);
        layout.Controls.Add(filtros, 0, 1);
        layout.Controls.Add(catalogo, 0, 2);
        layout.Controls.Add(trazaHash, 0, 3);
        layout.Controls.Add(colisionHash, 0, 4);
        return Vista.Tarjeta(layout);
    }

    private Control PrepararBitacora()
    {
        var layout = Vista.Columna((SizeType.Absolute, 43), (SizeType.Absolute, 34), (SizeType.Percent, 100));
        var acciones = Vista.Barra();
        botonDeshacer = Vista.Boton("Deshacer último cambio", Deshacer, true);
        acciones.Controls.Add(botonDeshacer);
        layout.Controls.Add(acciones, 0, 0);
        layout.Controls.Add(cima, 0, 1);
        layout.Controls.Add(bitacora, 0, 2);
        return Vista.Tarjeta(layout);
    }

    private void RefrescarOperaciones()
    {
        var envios = almacen.Envios.ToArray();
        Ordenacion.QuickSort(envios, (a, b) => b.Turno.CompareTo(a.Turno));
        indicadores[0].Text = envios.Length.ToString("N0");
        indicadores[1].Text = almacen.Pendientes.ToString("N0");
        indicadores[2].Text = envios.Count(e => e.Estado == EstadoEnvio.EnTransito).ToString("N0");
        indicadores[3].Text = envios.Count(e => e.Estado == EstadoEnvio.Entregado).ToString("N0");
        var siguiente = almacen.Proximo;
        prioridadResumen.Text = siguiente?.Guia ?? "Cola vacía";
        detalleResumen.Text = siguiente is null ? "Registra un envío para comenzar."
            : $"{UrgenciaTexto(siguiente)} · {PesoTexto(siguiente)}\nDestino {NombreNodo(siguiente.Datos.Pedido.Destino)}";
        muestra.Rows.Clear();
        foreach (var envio in envios.Take(12))
            Vista.Agregar(muestra, envio, envio.Guia, envio.Datos.Cliente.Nombre, UrgenciaTexto(envio), PesoTexto(envio), Almacen.NombreEstado(envio.Estado));

        RefrescarDespacho();
        RefrescarFlota();
        bitacora.Rows.Clear();
        foreach (var e in almacen.Eventos)
            Vista.Agregar(bitacora, e, e.Hora.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss"), e.Accion, e.Guia, e.Estado);
        cima.Text = almacen.UltimaAccion is { } accion ? $"Último cambio reversible · {accion}" : "La pila de reversión está vacía.";
        if (botonDeshacer is not null) botonDeshacer.Enabled = almacen.UltimaAccion is not null;
        RefrescarCatalogo();
    }

    private void RefrescarCatalogo()
    {
        string? seleccionada = (catalogo.CurrentRow?.Tag as Envio)?.Guia;
        var datos = almacen.Envios.ToArray();
        string cliente = clienteConsulta.Text.Trim();
        if (cliente.Length > 0) datos = datos.Where(e => e.Datos.Cliente.Nombre.Contains(cliente, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (estadoConsulta.SelectedIndex > 0) datos = datos.Where(e => (int)e.Estado == estadoConsulta.SelectedIndex - 1).ToArray();
        if (destinoConsulta.SelectedIndex > 0) datos = datos.Where(e => e.Datos.Pedido.Destino == destinoConsulta.SelectedIndex - 1).ToArray();
        var comparador = ordenar.SelectedIndex == 0
            ? new Comparison<Envio>((a, b) => a.Turno.CompareTo(b.Turno))
            : Ordenacion.Comparador((CriterioOrden)(ordenar.SelectedIndex - 1));
        Ordenacion.QuickSort(datos, comparador);
        catalogo.Rows.Clear();
        foreach (var envio in datos)
            Vista.Agregar(catalogo, envio, envio.Guia, envio.Datos.Cliente.Nombre, envio.Datos.Pedido.CodigoPostal,
                PesoTexto(envio), UrgenciaTexto(envio), NombreNodo(envio.Datos.Pedido.Destino), Almacen.NombreEstado(envio.Estado));
        if (seleccionada is not null) SeleccionarGuia(seleccionada);
        trazaHash.Text = $"{almacen.Count:N0} guías · {almacen.CapacidadIndice:N0} cubetas · carga {almacen.FactorCarga:P1}";
        colisionHash.Text = "Busca una guía para examinar su cubeta y las claves comparadas.";
    }

    private void BuscarGuia() => Ejecutar(() =>
    {
        if (string.IsNullOrWhiteSpace(guiaConsulta.Text)) throw new ArgumentException("Escribe el número de guía para buscar.");
        string guia = NormalizarBusquedaGuia(guiaConsulta.Text);
        var traza = almacen.Trazar(guia);
        string claves = traza.Visitadas.Length == 0 ? "cubeta vacía" : string.Join(" → ", traza.Visitadas);
        trazaHash.Text = $"FNV-1a {traza.Hash} · cubeta {traza.Cubeta} de {almacen.CapacidadIndice} · {traza.Visitadas.Length} comparación(es)";
        colisionHash.Text = $"{(traza.Encontrada ? "Encontrada" : "Sin coincidencia")} · {claves}";
        if (traza.Encontrada) SeleccionarGuia(guia);
        else catalogo.ClearSelection();
        Estado(traza.Encontrada ? $"Guía {guia} localizada." : $"La guía {guia} no existe.");
    });

    private static string NormalizarBusquedaGuia(string texto)
    {
        string valor = texto.Trim();
        if (!valor.All(char.IsDigit)) return Almacen.NormalizarGuia(valor);
        if (!long.TryParse(valor, out long numero) || numero < 1)
            throw new ArgumentException("Escribe un número de guía válido.");
        return $"EX-{numero:D6}";
    }

    private void SeleccionarGuia(string guia)
    {
        foreach (DataGridViewRow fila in catalogo.Rows)
        {
            if (fila.Tag is not Envio envio || envio.Guia != guia) continue;
            catalogo.ClearSelection();
            catalogo.CurrentCell = fila.Cells[0];
            fila.Selected = true;
            catalogo.FirstDisplayedScrollingRowIndex = fila.Index;
            break;
        }
    }

    private void RestablecerConsulta()
    {
        guiaConsulta.Clear();
        clienteConsulta.Clear();
        estadoConsulta.SelectedIndex = 0;
        destinoConsulta.SelectedIndex = 0;
        RefrescarCatalogo();
    }
    private static Envio Seleccion(DataGridView tabla) => tabla.SelectedRows.Count > 0 && tabla.SelectedRows[0].Tag is Envio envio
        ? envio : throw new InvalidOperationException("Selecciona un envío en la tabla.");

    private void EditarEnvio(Envio? envio)
    {
        if (envio is { Estado: not EstadoEnvio.EnAlmacen })
            throw new InvalidOperationException("Solo se editan envíos en almacén.");
        using var dialogo = new EditorEnvio(red, envio, almacen.GenerarGuia, datos =>
        {
            if (envio is null)
            {
                if (almacen.ExistePedidoSimilar(datos) && MessageBox.Show(this,
                    "Ya existe un pedido en almacén para este cliente, código postal y destino. ¿Deseas registrarlo de todos modos?",
                    "Posible pedido duplicado", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                almacen.Registrar(datos);
            }
            else almacen.Editar(envio.Guia, datos);
        });
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        RefrescarOperaciones();
        Estado(envio is null ? "Envío registrado." : $"Guía {envio.Guia} actualizada.");
    }

    private void Eliminar() => Ejecutar(() =>
    {
        var envio = Seleccion(catalogo);
        if (envio.Estado != EstadoEnvio.EnAlmacen) throw new InvalidOperationException("Solo se eliminan envíos en almacén.");
        if (MessageBox.Show(this, $"¿Dar de baja la guía {envio.Guia}? Puedes recuperarla desde Bitácora.",
            "Baja de envío", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        almacen.Eliminar(envio.Guia);
        RefrescarOperaciones();
        Estado($"Guía {envio.Guia} retirada del catálogo y de la cola.");
    });

    private sealed record PaqueteJson(string Guia, string Cliente, string CodigoPostal, int Destino, decimal Peso, string Urgencia);
    private sealed record ErrorImportacion(int Fila, string Guia, string Motivo);

    private void ImportarPaquetesJson() => Ejecutar(() =>
    {
        using var dialogo = new OpenFileDialog
        {
            Filter = "Archivo JSON|*.json",
            Title = "Importar paquetes desde JSON",
            Multiselect = false
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;

        JsonDocument documento;
        try
        {
            string texto = File.ReadAllText(dialogo.FileName);
            documento = JsonDocument.Parse(texto);
            if (documento.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("El JSON debe iniciar con una lista de paquetes entre [ y ].");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El JSON debe ser una lista de paquetes con guía, cliente, códigoPostal, destino, peso y urgencia.", ex);
        }

        using (documento)
        {
            var opciones = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var validos = new ArregloDinamico<DatosEnvio>();
            var errores = new ArregloDinamico<ErrorImportacion>();
            var guias = new TablaHash<byte>();
            int fila = 0;

            foreach (var elemento in documento.RootElement.EnumerateArray())
            {
                fila++;
                string guia = "(sin guía)";
                try
                {
                    if (elemento.ValueKind != JsonValueKind.Object)
                        throw new ArgumentException("Cada elemento debe ser un objeto de paquete.");
                    var paquete = JsonSerializer.Deserialize<PaqueteJson>(elemento.GetRawText(), opciones)
                        ?? throw new ArgumentException("El paquete está vacío.");
                    guia = string.IsNullOrWhiteSpace(paquete.Guia) ? "(sin guía)" : paquete.Guia.Trim().ToUpperInvariant();
                    if (string.IsNullOrWhiteSpace(paquete.Guia) || string.IsNullOrWhiteSpace(paquete.Cliente) ||
                        string.IsNullOrWhiteSpace(paquete.CodigoPostal) || string.IsNullOrWhiteSpace(paquete.Urgencia))
                        throw new ArgumentException("Falta guía, cliente, códigoPostal o urgencia.");
                    if (!Enum.TryParse<Urgencia>(paquete.Urgencia, ignoreCase: true, out var urgencia))
                        throw new ArgumentException("Urgencia debe ser «Estandar» o «Express».");

                    var datos = almacen.ValidarParaImportacion(new DatosEnvio(paquete.Guia, new Cliente(paquete.Cliente),
                        new Pedido(paquete.CodigoPostal, 0, paquete.Destino, urgencia), paquete.Peso));
                    if (!guias.Agregar(datos.Guia, 0)) throw new ArgumentException("La guía está repetida dentro del JSON.");
                    validos.Agregar(datos);
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException or JsonException)
                {
                    errores.Agregar(new ErrorImportacion(fila, guia, error.Message));
                }
            }

            if (!ConfirmarFiltroImportacion(validos.Count, errores)) return;
            if (validos.Count == 0) { Estado("No se importó ningún paquete: revisa los errores del filtro.", true); return; }

            int importados = almacen.ImportarEnvios(validos);
            RefrescarOperaciones();
            Estado($"{importados:N0} paquetes importados; filtro rechazó {errores.Count:N0} registro(s).");
        }
    });

    private bool ConfirmarFiltroImportacion(int validos, ArregloDinamico<ErrorImportacion> errores)
    {
        using var ventana = new Form
        {
            Text = "Filtro de importación JSON", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(760, 420), MinimumSize = new Size(650, 350), Padding = new Padding(18),
            BackColor = Vista.Superficie, ForeColor = Vista.Tinta, Font = Vista.Fuente(10)
        };
        var layout = Vista.Columna((SizeType.Absolute, 35), (SizeType.Percent, 100), (SizeType.Absolute, 42));
        ventana.Controls.Add(layout);
        layout.Controls.Add(Vista.Etiqueta($"Válidos: {validos:N0}   ·   Rechazados: {errores.Count:N0}", 12, true), 0, 0);
        var tabla = Vista.Tabla(("Fila", 52), ("Guía", 115), ("Motivo del rechazo", 480));
        foreach (var error in errores) Vista.Agregar(tabla, error, error.Fila, error.Guia, error.Motivo);
        layout.Controls.Add(tabla, 0, 1);
        var acciones = Vista.Barra();
        var importar = Vista.Boton($"Importar {validos:N0} válidos", () => ventana.DialogResult = DialogResult.OK, true);
        importar.Enabled = validos > 0;
        acciones.Controls.AddRange([importar, Vista.Boton("Cancelar", () => ventana.DialogResult = DialogResult.Cancel)]);
        layout.Controls.Add(acciones, 0, 2);
        return ventana.ShowDialog(this) == DialogResult.OK;
    }

    private void Deshacer() => Ejecutar(() =>
    {
        string? accion = almacen.UltimaAccion;
        if (!almacen.Deshacer()) { Estado("La pila de reversión está vacía."); return; }
        RefrescarOperaciones();
        Estado($"Cambio revertido · {accion}");
    });

    private string NombreNodo(int id) => red.Nodos[id].Nombre;
    private static string UrgenciaTexto(Envio envio) => envio.Datos.Pedido.Urgencia == Urgencia.Express ? "Express" : "Estándar";
    private static string PesoTexto(Envio envio) => $"{envio.Datos.Peso:0.##} kg";

    private void Ejecutar(Action accion)
    {
        try { accion(); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Estado(error.Message, true);
            MessageBox.Show(this, error.Message, "Envíos Express", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Estado(string mensaje, bool error = false)
    {
        aviso.Text = mensaje;
        aviso.ForeColor = error ? Vista.Advertencia : Vista.Secundario;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.N: EditarEnvio(null); return true;
            case Keys.Control | Keys.F: Mostrar(1); guiaConsulta.Focus(); return true;
            case Keys.Control | Keys.Z: Deshacer(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
