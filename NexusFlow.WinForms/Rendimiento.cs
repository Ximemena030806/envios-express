using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;
using System.Text.Json;
using NexusFlow.Core;

namespace NexusFlow.WinForms;

internal sealed partial class VentanaPrincipal
{
    private readonly Label estadoBanco = Vista.Etiqueta("Siete muestras por tamaño · 8 métodos · semilla fija 43127 · valores normalizados por operación", 9, false, Vista.Secundario);
    private readonly ComboBox moduloBanco = Vista.Selector(["Ordenamiento", "Búsqueda"], 139, "Familia de algoritmos");
    private readonly ComboBox criterioBanco = Vista.Selector(["Todos los criterios", "Peso", "Código postal", "Urgencia"], 156, "Criterio de ordenamiento");
    private readonly ComboBox metricaBanco = Vista.Selector(["Tiempo de CPU", "Comparaciones"], 151, "Métrica de la gráfica");
    private readonly DataGridView mediciones = Vista.Tabla(("Algoritmo", 93), ("Registros", 79), ("Unidad", 72),
        ("CPU mediana (ms)", 113), ("CPU mín.–máx. (ms)", 147), ("Real (ms)", 89), ("Comparaciones", 112));
    private readonly GraficaBanco graficaBanco = new();
    private Button iniciarBanco = null!;
    private Button cancelarBanco = null!;
    private Button exportarBanco = null!;
    private Button exportarBancoJson = null!;
    private Button exportarEvidencia = null!;
    private CancellationTokenSource? cancelacionBanco;
    private Medicion[] resultados = [];

    private Control PrepararRendimiento()
    {
        var layout = Vista.Columna((SizeType.Absolute, 44), (SizeType.Absolute, 25), (SizeType.Percent, 54),
            (SizeType.Absolute, 28), (SizeType.Percent, 46));
        var acciones = Vista.Barra();
        iniciarBanco = Vista.BotonBase("Ejecutar banco", async (_, _) => await EjecutarBanco(), true);
        cancelarBanco = Vista.Boton("Cancelar", () => cancelacionBanco?.Cancel());
        exportarBanco = Vista.Boton("Exportar CSV", ExportarBanco);
        exportarBancoJson = Vista.Boton("Exportar JSON", ExportarBancoJson);
        exportarEvidencia = Vista.Boton("Exportar evidencia", ExportarEvidencia);
        cancelarBanco.Enabled = false;
        exportarBanco.Enabled = false;
        exportarBancoJson.Enabled = false;
        exportarEvidencia.Enabled = false;
        acciones.Controls.AddRange([iniciarBanco, cancelarBanco, exportarBanco, exportarBancoJson, exportarEvidencia, moduloBanco, criterioBanco, metricaBanco]);
        moduloBanco.SelectedIndexChanged += (_, _) => RefrescarBanco();
        criterioBanco.SelectedIndexChanged += (_, _) => RefrescarBanco();
        metricaBanco.SelectedIndexChanged += (_, _) => RefrescarBanco();
        layout.Controls.Add(acciones, 0, 0);
        layout.Controls.Add(estadoBanco, 0, 1);
        layout.Controls.Add(graficaBanco, 0, 2);
        layout.Controls.Add(Vista.Etiqueta("Resultados por tamaño", 11, true), 0, 3);
        layout.Controls.Add(mediciones, 0, 4);
        return Vista.Tarjeta(layout);
    }

    private async Task EjecutarBanco()
    {
        if (cancelacionBanco is not null) return;
        using var cancelacion = new CancellationTokenSource();
        cancelacionBanco = cancelacion;
        iniciarBanco.Enabled = false;
        cancelarBanco.Enabled = true;
        estadoBanco.Text = "Preparando datos y calentando los algoritmos…";
        var progreso = new Progress<string>(texto => { if (!IsDisposed) estadoBanco.Text = texto; });
        try
        {
            var tabla = await Task.Run(() => BancoPruebas.Ejecutar(progreso, cancelacion.Token), cancelacion.Token);
            if (IsDisposed) return;
            resultados = tabla;
            exportarBanco.Enabled = true;
            exportarBancoJson.Enabled = true;
            exportarEvidencia.Enabled = true;
            estadoBanco.Text = "Banco completado · 168 mediciones · CPU del proceso · mediana y rango de siete muestras";
            RefrescarBanco();
            Estado("Banco de rendimiento completado.");
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed) estadoBanco.Text = "Medición cancelada.";
        }
        catch (InvalidOperationException error)
        {
            if (!IsDisposed) Estado(error.Message, true);
        }
        finally
        {
            cancelacionBanco = null;
            if (!IsDisposed)
            {
                iniciarBanco.Enabled = true;
                cancelarBanco.Enabled = false;
            }
        }
    }

    private void RefrescarBanco()
    {
        string modulo = moduloBanco.SelectedIndex == 0 ? "Ordenamiento" : "Búsqueda";
        var filas = resultados.Where(x => x.Modulo == modulo).ToArray();
        criterioBanco.Enabled = modulo == "Ordenamiento";
        if (modulo == "Ordenamiento" && criterioBanco.SelectedIndex > 0)
        {
            string criterio = criterioBanco.SelectedItem!.ToString()!;
            filas = filas.Where(x => x.Algoritmo.EndsWith(criterio, StringComparison.Ordinal)).ToArray();
        }
        mediciones.Rows.Clear();
        foreach (var fila in filas)
            Vista.Agregar(mediciones, fila, fila.Algoritmo, fila.Registros.ToString("N0"), fila.Unidad,
                Tiempo(fila.CpuMedianaMs), $"{Tiempo(fila.CpuMinMs)} – {Tiempo(fila.CpuMaxMs)}", Tiempo(fila.RealMedianaMs),
                fila.Comparaciones.ToString(fila.Unidad == "lote" ? "N0" : "N2"));
        graficaBanco.Actualizar(filas, metricaBanco.SelectedIndex == 0, moduloBanco.SelectedIndex == 1);
    }

    private static string Tiempo(double milisegundos) => milisegundos.ToString(milisegundos < .1 ? "0.000000" : "0.000");

    private void ExportarBanco() => Ejecutar(() =>
    {
        using var dialogo = new SaveFileDialog
        {
            Filter = "Archivo CSV|*.csv", FileName = "envios-express-metricas.csv", AddExtension = true
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        File.WriteAllText(dialogo.FileName, BancoPruebas.ComoCsv(resultados), Encoding.UTF8);
        Estado($"Resultados guardados en {Path.GetFileName(dialogo.FileName)}.");
    });

    private void ExportarBancoJson() => Ejecutar(() =>
    {
        using var dialogo = new SaveFileDialog
        {
            Filter = "Archivo JSON|*.json", FileName = "envios-express-metricas.json", AddExtension = true
        };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        var opciones = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(dialogo.FileName, JsonSerializer.Serialize(resultados, opciones), Encoding.UTF8);
        Estado($"Resultados JSON guardados en {Path.GetFileName(dialogo.FileName)}.");
    });

    private void ExportarEvidencia() => Ejecutar(() =>
    {
        using var dialogo = new FolderBrowserDialog { Description = "Selecciona la carpeta para la evidencia de rendimiento" };
        if (dialogo.ShowDialog(this) != DialogResult.OK) return;
        string carpeta = Path.Combine(dialogo.SelectedPath, "EvidenciaRendimiento-EnviosExpress");
        Directory.CreateDirectory(carpeta);
        File.WriteAllText(Path.Combine(carpeta, "resumen.csv"), BancoPruebas.ComoCsv(resultados), Encoding.UTF8);
        File.WriteAllText(Path.Combine(carpeta, "mediciones.csv"), BancoPruebas.ComoCsvDetallado(resultados), Encoding.UTF8);
        File.WriteAllText(Path.Combine(carpeta, "entorno.txt"), BancoPruebas.DescribirEntorno(), Encoding.UTF8);
        Estado("Evidencia guardada: resumen.csv, mediciones.csv y entorno.txt.");
    });

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        cancelacionBanco?.Cancel();
        base.OnFormClosing(e);
    }
}

internal sealed class GraficaBanco : Control
{
    private Medicion[] filas = [];
    private bool cpu;
    private bool busqueda;
    private static readonly Color[] Colores =
    [
        ColorTranslator.FromHtml("#2563EB"), ColorTranslator.FromHtml("#F97316"),
        ColorTranslator.FromHtml("#8B5CF6"), ColorTranslator.FromHtml("#14B8A6"),
        ColorTranslator.FromHtml("#E11D48"), ColorTranslator.FromHtml("#0F766E"),
        ColorTranslator.FromHtml("#A16207"), ColorTranslator.FromHtml("#4F46E5")
    ];

    public GraficaBanco()
    {
        Dock = DockStyle.Fill;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Vista.Fondo;
        AccessibleName = "Gráfica comparativa del banco de rendimiento";
    }

    public void Actualizar(Medicion[] nuevas, bool mostrarCpu, bool esBusqueda)
    {
        filas = nuevas;
        cpu = mostrarCpu;
        busqueda = esBusqueda;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var texto = new SolidBrush(Vista.Secundario);
        using var letra = Vista.Fuente(8.5f);
        using var negrita = Vista.Fuente(9, FontStyle.Bold);
        if (filas.Length == 0 || Width < 300 || Height < 120)
        {
            const string mensaje = "Ejecuta el banco para ver la comparación.";
            SizeF medida = g.MeasureString(mensaje, negrita);
            g.DrawString(mensaje, negrita, texto, Math.Max(10, (Width - medida.Width) / 2), Math.Max(10, (Height - medida.Height) / 2));
            return;
        }

        var series = new ArregloDinamico<(string Leyenda, (int N, double Valor, double Min, double Max)[] Puntos)>();
        foreach (var grupo in filas.GroupBy(f => f.Algoritmo))
            series.Agregar((grupo.Key, grupo.Select(f => (f.Registros, cpu ? f.CpuMedianaMs : f.Comparaciones,
                cpu ? f.CpuMinMs : f.Comparaciones, cpu ? f.CpuMaxMs : f.Comparaciones)).ToArray()));
        if (!cpu)
        {
            var modelo = filas.DistinctBy(f => f.Registros).ToArray();
            series.Agregar((busqueda ? "Modelo n" : "Modelo n log₂ n", modelo.Select(f => (f.Registros, f.Modelo, f.Modelo, f.Modelo)).ToArray()));
            if (busqueda) series.Agregar(("Modelo 1", modelo.Select(f => (f.Registros, 1d, 1d, 1d)).ToArray()));
        }
        bool logaritmica = busqueda;
        double Transformar(double valor) => logaritmica ? Math.Log10(Math.Max(valor, cpu ? .0000001 : .1)) : valor;
        var puntos = series.SelectMany(s => s.Puntos).ToArray();
        double minimo = logaritmica ? Math.Floor(puntos.Min(p => Transformar(p.Min))) : 0;
        double maximo = logaritmica ? Math.Ceiling(puntos.Max(p => Transformar(p.Max))) : puntos.Max(p => p.Max) * 1.10;
        if (maximo <= minimo) maximo = minimo + 1;
        float x0 = 74, x1 = Width - 37;
        // La leyenda se reparte en renglones; así no se corta cuando se muestran los seis métodos.
        var posicionesLeyenda = new PointF[series.Count];
        float leyendaX = x0, leyendaY = 7;
        for (int i = 0; i < series.Count; i++)
        {
            float ancho = g.MeasureString(series[i].Leyenda, letra).Width + 27;
            if (leyendaX > x0 && leyendaX + ancho > x1)
            {
                leyendaX = x0;
                leyendaY += 17;
            }
            posicionesLeyenda[i] = new PointF(leyendaX, leyendaY);
            leyendaX += ancho;
        }
        float y0 = Math.Max(30, leyendaY + 22), y1 = Height - 27;
        if (y1 - y0 < 70) y0 = Math.Max(30, y1 - 70);
        float X(int n) => x0 + 12 + (x1 - x0 - 12) * (n - 10_000) / 90_000f;
        float Y(double v) => y1 - (float)((Transformar(v) - minimo) / (maximo - minimo)) * (y1 - y0);
        using var guia = new Pen(Vista.Borde, 1);
        for (int i = 0; i <= 3; i++)
        {
            double valor = minimo + (maximo - minimo) * i / 3;
            double unidad = logaritmica ? Math.Pow(10, valor) : valor;
            float y = y1 - (y1 - y0) * i / 3;
            g.DrawLine(guia, x0, y, x1, y);
            g.DrawString(unidad.ToString(cpu ? "0.######" : "#,##0.##", CultureInfo.CurrentCulture), letra, texto, 7, y - 7);
        }
        foreach (int n in new[] { 10_000, 50_000, 100_000 })
            g.DrawString(n.ToString("N0"), letra, texto, X(n) - 20, y1 + 6);

        string unidadTexto = cpu ? (busqueda ? "CPU (ms/consulta)" : "CPU (ms/lote)") : "Comparaciones";
        if (logaritmica) unidadTexto += " · escala log";
        g.DrawString(unidadTexto, negrita, texto, 7, 7);
        for (int i = 0; i < series.Count; i++)
        {
            using var color = new SolidBrush(Colores[i]);
            bool esModelo = series[i].Leyenda.StartsWith("Modelo", StringComparison.Ordinal);
            using var linea = new Pen(Colores[i], 2.2f)
            {
                DashStyle = esModelo ? DashStyle.Dash : DashStyle.Solid
            };
            using var rango = new Pen(Color.FromArgb(135, Colores[i]), 1);
            var serie = series[i];
            PointF leyenda = posicionesLeyenda[i];
            g.FillEllipse(color, leyenda.X, leyenda.Y + 4, 7, 7);
            g.DrawString(serie.Leyenda, letra, texto, leyenda.X + 10, leyenda.Y);
            var coordenadas = serie.Puntos.Select(p => new PointF(X(p.N), Y(p.Valor))).ToArray();
            if (coordenadas.Length > 1) g.DrawLines(linea, coordenadas);
            foreach (var p in serie.Puntos)
            {
                float x = X(p.N), y = Y(p.Valor);
                if (cpu && p.Max > p.Min)
                {
                    g.DrawLine(rango, x, Y(p.Min), x, Y(p.Max));
                    g.DrawLine(rango, x - 4, Y(p.Min), x + 4, Y(p.Min));
                    g.DrawLine(rango, x - 4, Y(p.Max), x + 4, Y(p.Max));
                }
                g.FillEllipse(color, x - 3, y - 3, 6, 6);
            }
        }
    }
}
