using NexusFlow.Core;

namespace NexusFlow.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var instancia = new Mutex(true, @"Local\NexusFlow.Operacion.v1", out bool primera);
        if (!primera)
        {
            MessageBox.Show("Envíos Express ya está abierto.", "Envíos Express", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // Sesión temporal: los datos se mantienen solamente mientras la aplicación está abierta.
        // No se leen ni se escriben archivos locales al iniciar o cerrar el programa.
        var red = RedLogistica.CrearDemo();
        // La demostración reparte las unidades por zona desde el inicio.
        var almacen = new Almacen(red, distribuirFlotaPorZona: true);
        using var principal = new VentanaPrincipal(almacen, red);
        Application.Run(new PantallaInicio(principal));
    }
}
