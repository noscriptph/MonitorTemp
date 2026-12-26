using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MonitorTemp
{
    // Configuración simple clave=valor en %APPDATA%\MonitorTemp\config.ini
    public class Config
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonitorTemp");
        static readonly string FilePath = Path.Combine(Dir, "config.ini");

        public int CycleSeconds = 3;             // cada cuántos segundos cambia el componente mostrado
        public string FanMode = "auto";          // auto | max | alto | medio
        public bool AutoBoost = true;            // ventilador al máximo si se pasa de BoostOn
        public int BoostOn = 90, BoostOff = 78;  // °C (con histéresis)

        public bool BtOffOnLidClose = true;      // apagar Bluetooth al cerrar la tapa (se reactiva al abrir/despertar)
        public bool OverTempSleep = true;        // tapa cerrada + temperatura alta -> suspender
        public int OverTempLimit = 85;           // °C sostenidos
        public int OverTempSeconds = 20;
        public bool Hibernate = false;           // hibernar en vez de suspender
        public bool BlockBtWake = false;         // impedir que el Bluetooth despierte el PC (powercfg)
        public string BtWakeDisabled = "";       // dispositivos a los que se les quitó el permiso (separados por |)
        public string Hidden = "";
        public bool ShowWidget = true;           // indicador ancho sobre la barra de tareas
        public bool WidgetTemp = true, WidgetNet = true, WidgetPower = true;
        public bool NetMbps = false;
        public int WidgetSize = 2;
        public bool BoardInRotation = false;
        public int WidgetOpacity = 100;          // % de opacidad del indicador (40–100)
        public bool WidgetClickThrough = true;
        public int WidgetHoverOpacity = 10;      // % visible con el mouse encima del indicador flotante, sin Ctrl (0 = sin cambio)
        public bool WidgetBtRow = true;          // 3.ª fila con la batería de los dispositivos Bluetooth (cuando flota)   // los clics pasan a las ventanas de abajo (Ctrl para usar el indicador)
        public int WidgetPosRight = -1;          // posición elegida arrastrando: distancia al borde derecho de la pantalla (-1 = automática)
        public int WidgetPosBottom = -1;         // ... y al borde inferior
        public string LidWakeAction = "alarma";  // si despierta solo con la tapa cerrada: alarma / suspender / hibernar / nada
        public int LidWakeDelay = 10;            // segundos de espera antes de actuar (mínimo 4)
        public int AlarmVolume = 100;            // % de volumen de la alarma (se restaura el anterior al terminar)
        public bool AlarmInternal = true;        // sonar en los parlantes del PC, no en audio Bluetooth
        public int AlarmRepeats = 2;             // grupos de pitidos (cada uno ~0,7 s)
        public bool PowerLog = true;             // registro de energía en CSV cada 10 s (%APPDATA%\MonitorTemp\energia)
        public double RestW = 12;                // consumo "resto" (pantalla, chipset, RAM...) aprendido sin cargador
        public bool RestLearned = false;     // zonas ACPI de la placa en la rotación del indicador               // 1 pequeño, 2 mediano, 3 grande             // red en Mbps (como los planes de internet) o MB/s (como las descargas)               // etiquetas que no se muestran en la rotación (separadas por ,)

        public static Config Load()
        {
            var c = new Config();
            try
            {
                if (!File.Exists(FilePath)) return c;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    int i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                foreach (var f in typeof(Config).GetFields())
                {
                    if (f.IsStatic || !d.TryGetValue(f.Name, out var v)) continue;
                    if (f.FieldType == typeof(int) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) f.SetValue(c, n);
                    else if (f.FieldType == typeof(bool) && bool.TryParse(v, out var b)) f.SetValue(c, b);
                    else if (f.FieldType == typeof(double) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var dv)) f.SetValue(c, dv);
                    else if (f.FieldType == typeof(string)) f.SetValue(c, v);
                }
            }
            catch { }
            return c;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = new List<string>();
                foreach (var f in typeof(Config).GetFields())
                    if (!f.IsStatic) lines.Add(f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
                File.WriteAllLines(FilePath, lines);
            }
            catch { }
        }
    }

    public static class Log
    {
        static readonly object l = new object();
        public static void Write(string msg)
        {
            try
            {
                lock (l)
                {
                    Directory.CreateDirectory(Config.Dir);
                    string p = Path.Combine(Config.Dir, "registro.log");
                    var fi = new FileInfo(p);
                    if (fi.Exists && fi.Length > 512 * 1024) File.Delete(p);
                    File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + msg + Environment.NewLine);
                }
            }
            catch { }
        }
    }
}
