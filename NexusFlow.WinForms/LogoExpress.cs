using System.Drawing.Drawing2D;

namespace NexusFlow.WinForms;

/// <summary>Logo propio: paquete en movimiento sobre una ruta con flecha.</summary>
internal sealed class LogoExpress : Control
{
    public LogoExpress()
    {
        Size = new Size(58, 58);
        MinimumSize = new Size(38, 38);
        // WinForms no admite transparencia real en controles personalizados.
        BackColor = Vista.Superficie;
        DoubleBuffered = true;
        AccessibleName = "Logo de Envíos Express";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float escala = Math.Min(Width, Height) / 58f;
        e.Graphics.ScaleTransform(escala, escala);
        using var ruta = new Pen(ColorTranslator.FromHtml("#8B5FBF"), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        e.Graphics.DrawArc(ruta, 6, 27, 36, 20, 185, 150);
        using var flecha = new SolidBrush(ColorTranslator.FromHtml("#C2416B"));
        e.Graphics.FillPolygon(flecha, [new PointF(42, 42), new PointF(52, 43), new PointF(46, 51)]);

        var caja = new RectangleF(16, 10, 26, 25);
        using var cuerpo = new SolidBrush(ColorTranslator.FromHtml("#7C4DAB"));
        using var tapa = new SolidBrush(ColorTranslator.FromHtml("#A47BD1"));
        using var cinta = new SolidBrush(ColorTranslator.FromHtml("#F4B860"));
        e.Graphics.FillRectangle(cuerpo, caja);
        e.Graphics.FillPolygon(tapa, [new PointF(16, 10), new PointF(29, 4), new PointF(42, 10), new PointF(29, 16)]);
        e.Graphics.FillRectangle(cinta, 27, 10, 4, 25);
        using var borde = new Pen(Color.White, 1.5f);
        e.Graphics.DrawRectangle(borde, caja.X, caja.Y, caja.Width, caja.Height);
    }
}
