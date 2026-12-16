using System.Drawing.Drawing2D;
using NexusFlow.Core;

namespace NexusFlow.WinForms;

internal sealed class MapaRed : Control
{
    private readonly RedLogistica red;
    public int[] Camino { get; set; } = [];
    public int? VerticeSeleccionado { get; set; }
    public int? UnidadNodo { get; set; }
    public string? UnidadEtiqueta { get; set; }
    /// <summary>Vista compacta para Flota: usa las coordenadas de la red y nodos pequeños.</summary>
    public bool ModoCompacto { get; set; }
    public event Action<int>? VerticePulsado;
    private int? nodoArrastrado;

    public MapaRed(RedLogistica red)
    {
        this.red = red;
        Dock = DockStyle.Fill;
        BackColor = Color.White;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AccessibleName = "Mapa de la red con ruta resaltada";
    }

    private PointF Posicion(int indice)
    {
        // El mapa siempre respeta las coordenadas del vértice: mover un nodo cambia el grafo visible.
        var nodo = red.Nodos[indice];
        float margen = ModoCompacto ? 36 : 72;
        return new PointF(margen + nodo.X * Math.Max(1, Width - margen * 2),
            margen + nodo.Y * Math.Max(1, Height - margen * 2));
    }

    private int? NodoEn(Point ubicacion)
    {
        int? cercano = null;
        float limite = 26 * 26;
        for (int id = 0; id < red.Nodos.Count; id++)
        {
            var punto = Posicion(id);
            float dx = punto.X - ubicacion.X;
            float dy = punto.Y - ubicacion.Y;
            float distancia = dx * dx + dy * dy;
            if (distancia >= limite) continue;
            cercano = id;
            limite = distancia;
        }
        return cercano;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        nodoArrastrado = NodoEn(e.Location);
        if (nodoArrastrado.HasValue) { Cursor = Cursors.SizeAll; Capture = true; }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (nodoArrastrado is not { } id || e.Button != MouseButtons.Left) return;
        float margen = ModoCompacto ? 36 : 72;
        float x = Math.Clamp((e.X - margen) / Math.Max(1, Width - margen * 2), 0, 1);
        float y = Math.Clamp((e.Y - margen) / Math.Max(1, Height - margen * 2), 0, 1);
        red.MoverNodo(id, x, y);
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left) return;
        if (nodoArrastrado is { } id) VerticePulsado?.Invoke(id);
        nodoArrastrado = null;
        Capture = false;
        Cursor = Cursors.Default;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 100 || Height < 100) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var puntos = Enumerable.Range(0, red.Nodos.Count).Select(Posicion).ToArray();
        var placasPeso = new ArregloDinamico<RectangleF>();
        bool EnCamino(int a, int b)
        {
            for (int i = 1; i < Camino.Length; i++)
                if ((Camino[i - 1] == a && Camino[i] == b) || (Camino[i - 1] == b && Camino[i] == a)) return true;
            return false;
        }
        using var normal = new Pen(ColorTranslator.FromHtml("#7D8790"), 2);
        using var cerrado = new Pen(Vista.Advertencia, 2) { DashStyle = DashStyle.Dash };
        using var bordeSeleccionado = new Pen(Color.Crimson, 3);
        using var bordeNodo = new Pen(ColorTranslator.FromHtml("#48545F"), 1.7f);
        float radioNodo = ModoCompacto ? 14 : 22;
        using var numero = Vista.Fuente(ModoCompacto ? 8 : 11, FontStyle.Bold);
        using var etiqueta = Vista.Fuente(ModoCompacto ? 7.5f : 9);
        using var distancia = Vista.Fuente(ModoCompacto ? 7.5f : 9, FontStyle.Bold);
        using var textoNumero = new SolidBrush(Color.White);
        using var texto = new SolidBrush(ColorTranslator.FromHtml("#26323E"));
        using var textoDistancia = new SolidBrush(ColorTranslator.FromHtml("#4B5967"));
        using var centrado = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        foreach (var tramo in red.Tramos)
        {
            var a = puntos[tramo.A];
            var b = puntos[tramo.B];
            bool resaltado = EnCamino(tramo.A, tramo.B);
            Pen estilo = normal;
            if (resaltado) estilo = bordeSeleccionado;
            else if (!tramo.Activo) estilo = cerrado;
            else if (red.TieneExtremoAislado(tramo)) estilo = cerrado;
            // La línea llega al borde de cada vértice, no a su centro: se reconoce cada conexión.
            var inicio = Borde(a, b, radioNodo + 2);
            var fin = Borde(b, a, radioNodo + 2);
            g.DrawLine(estilo, inicio, fin);
        }
        for (int i = 0; i < red.Tramos.Count; i++)
        {
            var tramo = red.Tramos[i];
            var a = puntos[tramo.A];
            var b = puntos[tramo.B];
            var centro = MejorPosicionPeso(a, b, puntos, radioNodo, placasPeso, ModoCompacto);
            placasPeso.Agregar(DibujarPlaca(g, $"{tramo.Km} km", distancia, textoDistancia, centro, ModoCompacto ? 44 : 56, 19, centrado));
        }
        for (int i = 0; i < puntos.Length; i++)
        {
            var punto = puntos[i];
            var nodo = red.Nodos[i];
            using var colorNodo = new SolidBrush(ColorNodo(nodo));
            g.FillEllipse(colorNodo, punto.X - radioNodo, punto.Y - radioNodo, radioNodo * 2, radioNodo * 2);
            g.DrawEllipse(i == VerticeSeleccionado ? bordeSeleccionado : bordeNodo, punto.X - radioNodo, punto.Y - radioNodo, radioNodo * 2, radioNodo * 2);
            g.DrawString(i.ToString(), numero, textoNumero,
                new RectangleF(punto.X - radioNodo, punto.Y - radioNodo, radioNodo * 2, radioNodo * 2), centrado);
        }
        if (!ModoCompacto && VerticeSeleccionado is { } nodoSeleccionado && (uint)nodoSeleccionado < (uint)puntos.Length)
            DibujarTarjetaNodo(g, nodoSeleccionado, puntos[nodoSeleccionado], red.Nodos[nodoSeleccionado], radioNodo, etiqueta, texto, centrado);
        if (UnidadNodo is { } unidad && (uint)unidad < (uint)puntos.Length)
        {
            var punto = puntos[unidad];
            using var marcador = new Pen(ColorTranslator.FromHtml("#C2416B"), 4);
            float radioMarca = ModoCompacto ? 20 : 29;
            g.DrawEllipse(marcador, punto.X - radioMarca, punto.Y - radioMarca, radioMarca * 2, radioMarca * 2);
            DibujarPlaca(g, UnidadEtiqueta ?? "Vehículo", etiqueta, texto,
                new PointF(punto.X, Math.Max(18, punto.Y - 39)), 78, 20, centrado);
        }
    }

    private static PointF Borde(PointF desde, PointF hacia, float separacion)
    {
        float dx = hacia.X - desde.X, dy = hacia.Y - desde.Y;
        float longitud = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        return new PointF(desde.X + dx / longitud * separacion, desde.Y + dy / longitud * separacion);
    }

    private static PointF MejorPosicionPeso(PointF a, PointF b, PointF[] nodos, float radioNodo,
        ArregloDinamico<RectangleF> usadas, bool compacto)
    {
        float medioX = (a.X + b.X) / 2, medioY = (a.Y + b.Y) / 2;
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float longitud = MathF.Max(1, MathF.Sqrt(dx * dx + dy * dy));
        float nx = -dy / longitud, ny = dx / longitud;
        float salto = compacto ? 8 : 11;
        var candidatas = new[]
        {
            new PointF(medioX, medioY - salto), new PointF(medioX + nx * salto, medioY + ny * salto),
            new PointF(medioX - nx * salto, medioY - ny * salto), new PointF(medioX, medioY + salto * 2)
        };
        PointF mejor = candidatas[0];
        float mejorPuntaje = float.NegativeInfinity;
        foreach (var candidata in candidatas)
        {
            float puntaje = 0;
            foreach (var nodo in nodos)
            {
                float x = candidata.X - nodo.X, y = candidata.Y - nodo.Y;
                puntaje += MathF.Sqrt(x * x + y * y) - radioNodo;
            }
            var placa = new RectangleF(candidata.X - 28, candidata.Y - 10, 56, 20);
            foreach (var usada in usadas)
                if (placa.IntersectsWith(usada)) puntaje -= 10_000;
            if (puntaje > mejorPuntaje) { mejorPuntaje = puntaje; mejor = candidata; }
        }
        return mejor;
    }

    private static void DibujarLeyenda(Graphics g, Brush texto)
    {
        using var fuente = Vista.Fuente(9);
        var items = new[]
        {
            ("Almacén central", ColorTranslator.FromHtml("#4D91C7")),
            ("Centro de acopio", ColorTranslator.FromHtml("#F5A000")),
            ("Domicilio", ColorTranslator.FromHtml("#2F9D65"))
        };
        for (int i = 0; i < items.Length; i++)
        {
            float y = 10 + i * 22;
            using var relleno = new SolidBrush(items[i].Item2);
            g.FillEllipse(relleno, 10, y, 14, 14);
            g.DrawString(items[i].Item1, fuente, texto, 30, y - 1);
        }
        g.DrawString("Línea = tramo · etiqueta = peso (km)", fuente, texto, 10, 78);
    }

    private static RectangleF DibujarPlaca(Graphics g, string valor, Font fuente, Brush texto, PointF centro, float ancho, float alto, StringFormat formato)
    {
        var area = new RectangleF(centro.X - ancho / 2, centro.Y - alto / 2, ancho, alto);
        using var fondo = new SolidBrush(Color.FromArgb(236, Color.White));
        g.FillRectangle(fondo, area);
        g.DrawString(valor, fuente, texto, area, formato);
        return area;
    }

    private void DibujarTarjetaNodo(Graphics g, int id, PointF punto, NodoLogistico nodo, float radioNodo, Font fuente,
        Brush texto, StringFormat centrado)
    {
        string titulo = $"#{id} · {nodo.Nombre}";
        SizeF medida = g.MeasureString(titulo, fuente);
        float ancho = Math.Clamp(medida.Width + 24, 150, 260);
        const float alto = 40;
        float vectorX = punto.X - Width / 2f, vectorY = punto.Y - Height / 2f;
        float magnitud = MathF.Sqrt(vectorX * vectorX + vectorY * vectorY);
        if (magnitud < 8) { vectorX = 0; vectorY = 1; magnitud = 1; }
        float separacion = radioNodo + alto / 2 + 14;
        var centro = new PointF(
            Math.Clamp(punto.X + vectorX / magnitud * separacion, ancho / 2 + 2, Width - ancho / 2 - 2),
            Math.Clamp(punto.Y + vectorY / magnitud * separacion, alto / 2 + 2, Height - alto / 2 - 2));
        var area = new RectangleF(centro.X - ancho / 2, centro.Y - alto / 2, ancho, alto);
        using var fondo = new SolidBrush(Color.FromArgb(246, Color.White));
        using var borde = new Pen(ColorTranslator.FromHtml("#6D4C9B"), 1.4f);
        g.FillRectangle(fondo, area);
        g.DrawRectangle(borde, area.X, area.Y, area.Width, area.Height);
        g.DrawString(titulo, fuente, texto, new RectangleF(area.X + 3, area.Y + 3, area.Width - 6, 17), centrado);
        using var secundaria = Vista.Fuente(8);
        g.DrawString(nodo.Tipo, secundaria, texto, new RectangleF(area.X + 3, area.Y + 20, area.Width - 6, 16), centrado);
    }

    private static Color ColorNodo(NodoLogistico nodo) => nodo.Tipo switch
    {
        "Almacén" => ColorTranslator.FromHtml("#4D91C7"),
        "Acopio" => ColorTranslator.FromHtml("#F5A000"),
        _ => ColorTranslator.FromHtml("#2F9D65")
    };

}
