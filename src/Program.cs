using System;
using System.Threading;
using System.Windows.Forms;

namespace MonitorTemp
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            using (var mutex = new Mutex(true, @"Global\MonitorTempOmen", out bool nuevo))
            {
                if (!nuevo) return; // ya está corriendo
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Log.Write("Error UI: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Write("Error: " + e.ExceptionObject);
                Application.Run(new TrayApp());
            }
        }
    }
}
