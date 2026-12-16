using System.Drawing.Drawing2D;

namespace NexusFlow.WinForms;

internal static class Vista
{
    // Apariencia WinForms clara: lavanda suave, controles definidos y contraste legible.
    public static readonly Color Fondo = ColorTranslator.FromHtml("#F3EFFA");
    public static readonly Color Superficie = ColorTranslator.FromHtml("#FFFFFF");
    public static readonly Color Tinta = ColorTranslator.FromHtml("#332B45");
    public static readonly Color Secundario = ColorTranslator.FromHtml("#766B89");
    public static readonly Color Borde = ColorTranslator.FromHtml("#D9D0E8");
    public static readonly Color CafeOscuro = ColorTranslator.FromHtml("#5A3F7A");
    public static readonly Color CafeHover = ColorTranslator.FromHtml("#EEE7F7");
    public static readonly Color CafeClaro = ColorTranslator.FromHtml("#F7F2FC");
    public static readonly Color Cafe = ColorTranslator.FromHtml("#8B5FBF");
    public static readonly Color CafeLinea = ColorTranslator.FromHtml("#C7B0E3");
    public static readonly Color Verde = ColorTranslator.FromHtml("#7C4DAB");
    public static readonly Color VerdeOscuro = ColorTranslator.FromHtml("#63378F");
    public static readonly Color VerdeClaro = ColorTranslator.FromHtml("#E7D9F6");
    public static readonly Color Advertencia = ColorTranslator.FromHtml("#C2416B");

    public static Font Fuente(float tamano, FontStyle estilo = FontStyle.Regular) => new("Segoe UI", tamano, estilo);

    public static Label Texto(string valor, float tamano = 10, bool negrita = false, Color? color = null) => new()
    {
        Text = valor, Font = Fuente(tamano, negrita ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = color ?? Tinta, AutoSize = true, Margin = new Padding(0), TextAlign = ContentAlignment.MiddleCenter
    };

    public static Label Etiqueta(string texto, float tamano = 10, bool negrita = false, Color? color = null)
    {
        var etiqueta = Texto(texto, tamano, negrita, color);
        etiqueta.AutoSize = false;
        etiqueta.Dock = DockStyle.Fill;
        etiqueta.TextAlign = ContentAlignment.MiddleCenter;
        etiqueta.AutoEllipsis = false;
        etiqueta.UseCompatibleTextRendering = true;
        return etiqueta;
    }

    public static Button Boton(string texto, Action accion, bool principal = false) =>
        BotonBase(texto, (_, _) => accion(), principal);

    public static Button BotonBase(string texto, EventHandler accion, bool principal = false)
    {
        var boton = new Button
        {
            Text = texto, AutoSize = false, Width = Math.Max(112, texto.Length * 9 + 30), Height = 38,
            Padding = new Padding(10, 0, 10, 0), MinimumSize = new Size(112, 38), Margin = new Padding(0, 3, 8, 3),
            BackColor = principal ? Verde : CafeHover, ForeColor = principal ? Color.White : Tinta,
            Font = Fuente(9, FontStyle.Bold), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false, AutoEllipsis = false,
            TextAlign = ContentAlignment.MiddleCenter
        };
        if (principal)
        {
            boton.FlatAppearance.BorderColor = VerdeOscuro;
            boton.FlatAppearance.MouseOverBackColor = VerdeOscuro;
        }
        else
        {
            boton.FlatAppearance.BorderColor = Borde;
            boton.FlatAppearance.BorderSize = 1;
            boton.FlatAppearance.MouseOverBackColor = VerdeClaro;
        }
        boton.Click += accion;
        return boton;
    }

    public static TableLayoutPanel Columna(params (SizeType Tipo, float Alto)[] filas)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = filas.Length, Margin = new Padding(0)
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var fila in filas) panel.RowStyles.Add(new RowStyle(fila.Tipo, fila.Alto));
        return panel;
    }

    public static FlowLayoutPanel Barra() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight,
        WrapContents = false, Margin = new Padding(0), AutoScroll = false
    };

    public static Panel Tarjeta(Control interior, int relleno = 14) => new()
    {
        Dock = DockStyle.Fill, BackColor = Superficie, BorderStyle = BorderStyle.None,
        Padding = new Padding(relleno), Margin = new Padding(0),
        Controls = { interior }
    };

    public static DataGridView Tabla(params (string Titulo, float Peso)[] columnas)
    {
        var tabla = new DataGridView
        {
            Dock = DockStyle.Fill, BackgroundColor = Superficie, BorderStyle = BorderStyle.None,
            GridColor = Borde, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, RowHeadersVisible = false,
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
            ReadOnly = true, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowTemplate = { Height = 36 },
            ColumnHeadersHeight = 38, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false, Margin = new Padding(0),
            ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = CafeOscuro, ForeColor = Color.White, SelectionBackColor = CafeOscuro, SelectionForeColor = Color.White,
                Font = Fuente(9, FontStyle.Bold), Padding = new Padding(6, 0, 4, 0), Alignment = DataGridViewContentAlignment.MiddleCenter
            },
            DefaultCellStyle = new DataGridViewCellStyle
            {
                Font = Fuente(9), ForeColor = Tinta, BackColor = Superficie, SelectionBackColor = ColorTranslator.FromHtml("#E7D9F6"), SelectionForeColor = Tinta,
                Padding = new Padding(6, 0, 4, 0), Alignment = DataGridViewContentAlignment.MiddleCenter
            }
        };
        foreach (var (titulo, peso) in columnas)
            tabla.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = titulo, FillWeight = peso, MinimumWidth = 42, SortMode = DataGridViewColumnSortMode.NotSortable
            });
        tabla.CellFormatting += (_, e) =>
        {
            if (e.Value is string texto && e.CellStyle is { } estilo)
            {
                if (texto == "Express") estilo.ForeColor = Advertencia;
                if (texto is "Entregado" or "En tránsito" or "Abierto") estilo.ForeColor = Verde;
                if (texto is "Cerrado" or "Aislamiento" or "Aislado") estilo.ForeColor = Advertencia;
            }
        };
        return tabla;
    }

    public static ComboBox Selector(IEnumerable<string> opciones, int ancho, string nombre)
    {
        var combo = new ComboBox
        {
            Width = ancho, DropDownStyle = ComboBoxStyle.DropDownList, Font = Fuente(10), AccessibleName = nombre,
            Margin = new Padding(0, 7, 10, 4), DropDownWidth = ancho + 30,
            BackColor = CafeHover, ForeColor = Tinta, FlatStyle = FlatStyle.Flat
        };
        combo.Items.AddRange(opciones.Cast<object>().ToArray());
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static TextBox Campo(string nombre, int ancho)
    {
        return new TextBox
        {
            AccessibleName = nombre, Width = ancho, Font = Fuente(11), Margin = new Padding(0, 7, 8, 4),
            BackColor = CafeHover, ForeColor = Tinta, BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center
        };
    }

    public static void Agregar(DataGridView tabla, object? referencia, params object?[] celdas)
    {
        int fila = tabla.Rows.Add(celdas);
        tabla.Rows[fila].Tag = referencia;
    }

    public static GraphicsPath Redondeado(RectangleF r, float radio)
    {
        var forma = new GraphicsPath();
        float d = radio * 2;
        forma.AddArc(r.Left, r.Top, d, d, 180, 90);
        forma.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        forma.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        forma.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        forma.CloseFigure();
        return forma;
    }
}
