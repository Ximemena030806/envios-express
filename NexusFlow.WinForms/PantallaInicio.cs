namespace NexusFlow.WinForms;

/// <summary>Puerta de entrada visual. No modifica datos ni operaciones del sistema.</summary>
internal sealed class PantallaInicio : Form
{
    private readonly Form principal;

    public PantallaInicio(Form principal)
    {
        this.principal = principal;
        Text = "Envíos Express";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.Sizable;
        ControlBox = true;
        MaximizeBox = true;
        MinimizeBox = true;
        ClientSize = new Size(960, 600);
        MinimumSize = new Size(700, 460);
        BackColor = Vista.Fondo;
        ForeColor = Vista.Tinta;
        Font = Vista.Fuente(10);

        var marco = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(34) };
        marco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        marco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        Controls.Add(marco);

        // Alturas holgadas para que las fuentes escaladas por DPI no se recorten.
        var texto = Vista.Columna((SizeType.Percent, 100), (SizeType.Absolute, 66), (SizeType.Absolute, 38), (SizeType.Absolute, 48), (SizeType.Absolute, 58));
        var espacio = new Panel { Dock = DockStyle.Fill };
        var iniciar = Vista.Boton("INICIAR OPERACIÓN", AbrirPrincipal, true);
        iniciar.AutoSize = false;
        iniciar.Width = 210;
        iniciar.Dock = DockStyle.Left;
        var titulo = Vista.Etiqueta("ENVÍOS EXPRESS", 28, true, Vista.Verde);
        titulo.TextAlign = ContentAlignment.MiddleLeft;
        var bajada = Vista.Etiqueta("Centro de operaciones logísticas", 12, false, Vista.Tinta);
        bajada.TextAlign = ContentAlignment.TopLeft;
        var nota = Vista.Etiqueta("Controla pedidos, rutas, red y flota desde una sola consola.", 10, false, Vista.Secundario);
        nota.TextAlign = ContentAlignment.TopLeft;
        texto.Controls.Add(espacio, 0, 0);
        texto.Controls.Add(titulo, 0, 1);
        texto.Controls.Add(bajada, 0, 2);
        texto.Controls.Add(nota, 0, 3);
        texto.Controls.Add(iniciar, 0, 4);

        var emblema = new Panel { Dock = DockStyle.Fill, BackColor = Vista.Superficie, Padding = new Padding(28), Margin = new Padding(24, 0, 0, 0) };
        var marca = Vista.Columna((SizeType.Percent, 100), (SizeType.Absolute, 40), (SizeType.Absolute, 30));
        var monograma = new LogoExpress { Dock = DockStyle.Fill };
        var linea = Vista.Etiqueta("RUTA · PAQUETE · ENTREGA", 10, true, Vista.CafeClaro);
        var estado = Vista.Etiqueta("SISTEMA LISTO", 9, true, Vista.Verde);
        marca.Controls.Add(monograma, 0, 0);
        marca.Controls.Add(linea, 0, 1);
        marca.Controls.Add(estado, 0, 2);
        emblema.Controls.Add(marca);

        marco.Controls.Add(texto, 0, 0);
        marco.Controls.Add(emblema, 1, 0);
        AcceptButton = iniciar;
        principal.FormClosed += (_, _) => Close();
    }

    private void AbrirPrincipal()
    {
        Hide();
        principal.Show();
    }
}
