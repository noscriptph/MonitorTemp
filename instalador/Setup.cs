using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MonitorTempSetup
{
    // Instalador / actualizador de MonitorTemp en un solo .exe.
    //  - Trae el programa compilado dentro (recurso payload.zip).
    //  - Detecta la versión instalada y ofrece Instalar, Actualizar o Reinstalar.
    //  - Si el programa está abierto, le pide que se cierre en orden (evento Global\MonitorTempSalir, así restaura
    //    Bluetooth y ventiladores); si no responde en 6 s, lo termina.
    //  - Si un archivo sigue en uso, lo renombra (*.old) y copia el nuevo: Windows permite renombrar archivos abiertos.
    //    Los *.old se borran en la próxima instalación o inicio.
    //  - Mantiene la configuración (%APPDATA%\MonitorTemp) y el estado de "Iniciar con Windows".
    //  - Registra el programa en Configuración > Aplicaciones (con desinstalar).
    // Uso: MonitorTemp-Setup.exe            (ventana)
    //      MonitorTemp-Setup.exe /silent    (sin preguntas)
    //      MonitorTemp-Setup.exe /uninstall [/silent]
    static class Program
    {
        public const string AppName = "Monitor de Temperaturas";
        public const string TaskName = "MonitorTemp";
        public static readonly string Dest = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "MonitorTemp");
        public static string ExePath => Path.Combine(Dest, "MonitorTemp.exe");
        const string UninstKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\MonitorTemp";

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = args.Any(a => a.Equals("/silent", StringComparison.OrdinalIgnoreCase) || a.Equals("/s", StringComparison.OrdinalIgnoreCase));
            bool uninstall = args.Any(a => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase));
            // Una sola copia del instalador a la vez
            using (var m = new Mutex(true, @"Global\MonitorTempSetup", out bool first))
            {
                if (!first) { if (!silent) MessageBox.Show("El instalador ya está abierto.", AppName); return 2; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (silent)
                {
                    try { if (uninstall) Uninstall(s => { }); else Install(s => { }, (a, b) => { }); return 0; }
                    catch (Exception ex) { File.AppendAllText(Path.Combine(Path.GetTempPath(), "MonitorTemp-Setup.log"), DateTime.Now + " " + ex + Environment.NewLine); return 1; }
                }
                Application.Run(new SetupForm(uninstall));
                return 0;
            }
        }

        public static string NewVersion => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        public static string InstalledVersion
        {
            get
            {
                try
                {
                    if (!File.Exists(ExePath)) return null;
                    var v = FileVersionInfo.GetVersionInfo(ExePath);
                    return $"{v.FileMajorPart}.{v.FileMinorPart}.{v.FileBuildPart}";   // mismo formato que la versión nueva
                }
                catch { return null; }
            }
        }

        // ------------------------------------------------------------------ instalar / actualizar
        public static void Install(Action<string> log, Action<int, int> progress)
        {
            progress(0, 8);
            log("Cerrando Monitor de Temperaturas si está abierto...");
            StopApp(log);
            progress(1, 8);

            log("Copiando programa a " + Dest + " ...");
            Directory.CreateDirectory(Dest);
            CleanOld();
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                foreach (var e in zip.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;          // carpetas
                    string target = Path.Combine(Dest, e.FullName.Replace('/', '\\'));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    string tmp = target + ".new";
                    e.ExtractToFile(tmp, true);
                    ReplaceFile(tmp, target, log);
                }
            }
            // copia del instalador para poder desinstalar desde Configuración > Aplicaciones
            try
            {
                string me = Assembly.GetExecutingAssembly().Location;
                string copy = Path.Combine(Dest, "MonitorTemp-Setup.exe");
                if (!string.Equals(me, copy, StringComparison.OrdinalIgnoreCase))
                { File.Copy(me, copy + ".new", true); ReplaceFile(copy + ".new", copy, log); }
            }
            catch (Exception ex) { log("Aviso: no se copió el desinstalador (" + ex.Message + ")"); }
            progress(3, 8);

            log("Revisando driver PawnIO (temperatura del CPU)...");
            EnsurePawnIO(log);
            progress(5, 8);

            log("Configurando inicio con Windows (tarea programada, como administrador sin preguntar)...");
            bool wasDisabled = TaskDisabled();
            RegisterTask();
            if (wasDisabled) { Run("schtasks.exe", $"/Change /TN {TaskName} /DISABLE"); log("  \"Iniciar con Windows\" seguía desactivado: se mantiene así."); }
            progress(6, 8);

            log("Creando acceso directo en el menú Inicio y registro en Aplicaciones...");
            CreateShortcut();
            RegisterUninstall();
            progress(7, 8);

            log("Iniciando Monitor de Temperaturas...");
            Run("schtasks.exe", $"/Run /TN {TaskName}");
            progress(8, 8);
            log("Listo. Versión instalada: " + NewVersion);
        }

        // Pide cierre ordenado; si no responde, termina el proceso. Espera a que se liberen los archivos.
        static void StopApp(Action<string> log)
        {
            Run("schtasks.exe", $"/End /TN {TaskName}");
            var procs = Process.GetProcessesByName("MonitorTemp");
            if (procs.Length == 0) return;
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(@"Global\MonitorTempSalir")) ev.Set();
                log("  Se pidió al programa que se cierre (restaura Bluetooth y ventiladores)...");
            }
            catch { }   // versiones antiguas no tienen el evento
            var until = DateTime.Now.AddSeconds(6);
            foreach (var p in procs)
            {
                try
                {
                    int ms = Math.Max(0, (int)(until - DateTime.Now).TotalMilliseconds);
                    if (!p.WaitForExit(ms)) { p.Kill(); p.WaitForExit(5000); log("  El programa no respondió: se cerró a la fuerza."); }
                }
                catch { }
            }
            Thread.Sleep(500);
        }

        // Reemplaza un archivo. Si el destino está en uso, lo renombra (*.old-N) y pone el nuevo en su lugar.
        static void ReplaceFile(string src, string dst, Action<string> log)
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    if (File.Exists(dst)) File.Delete(dst);
                    File.Move(src, dst);
                    return;
                }
                catch (IOException) when (i < 9) { Thread.Sleep(300); }
                catch (UnauthorizedAccessException) when (i < 9) { Thread.Sleep(300); }
                catch
                {
                    // en uso: renombrar el viejo (permitido aunque esté abierto) y poner el nuevo
                    string old = dst + ".old-" + DateTime.Now.Ticks;
                    File.Move(dst, old);
                    File.Move(src, dst);
                    log("  " + Path.GetFileName(dst) + " estaba en uso: se reemplazó (el antiguo se borrará después).");
                    return;
                }
            }
        }

        static void CleanOld()
        {
            try
            {
                foreach (var f in Directory.GetFiles(Dest, "*.old-*", SearchOption.AllDirectories)) try { File.Delete(f); } catch { }
                foreach (var f in Directory.GetFiles(Dest, "*.new", SearchOption.AllDirectories)) try { File.Delete(f); } catch { }
            }
            catch { }
        }

        static void EnsurePawnIO(Action<string> log)
        {
            bool present = false;
            try { present = ServiceController.GetServices().Concat(ServiceController.GetDevices()).Any(s => s.ServiceName.Equals("PawnIO", StringComparison.OrdinalIgnoreCase)); } catch { }
            if (present) { log("  PawnIO ya está instalado."); return; }
            log("  Instalando PawnIO con winget (puede tardar un minuto)...");
            int code = Run("winget", "install --id namazso.PawnIO -e --silent --accept-package-agreements --accept-source-agreements", 300000);
            log(code == 0 ? "  PawnIO instalado." : "  No se pudo instalar PawnIO (código " + code + "). Sin él no se lee la temperatura del CPU: instálalo desde https://pawnio.eu");
        }

        static string CurrentUser()
        {
            // el usuario que inició sesión (dueño del escritorio), aunque el instalador corra elevado con otra cuenta
            try
            {
                var explorer = Process.GetProcessesByName("explorer").FirstOrDefault(p => p.SessionId == Process.GetCurrentProcess().SessionId);
                if (explorer != null)
                {
                    var q = new System.Management.ManagementObjectSearcher($"SELECT * FROM Win32_Process WHERE ProcessId={explorer.Id}");
                    foreach (System.Management.ManagementObject o in q.Get())
                    {
                        var outP = new object[2];
                        if (Convert.ToInt32(o.InvokeMethod("GetOwner", outP)) == 0 && outP[0] != null) return outP[1] + "\\" + outP[0];
                    }
                }
            }
            catch { }
            return Environment.UserDomainName + "\\" + Environment.UserName;
        }

        static bool TaskDisabled()
        {
            string xml = RunOut("schtasks.exe", $"/Query /TN {TaskName} /XML");
            int i = xml.IndexOf("<Settings>", StringComparison.Ordinal);
            return i > 0 && xml.IndexOf("<Enabled>false</Enabled>", i, StringComparison.Ordinal) > 0;
        }

        static void RegisterTask()
        {
            string user = System.Security.SecurityElement.Escape(CurrentUser());
            string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>Monitor de temperaturas en la barra de tareas</Description></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{user}</UserId></LogonTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>{user}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <StartWhenAvailable>true</StartWhenAvailable>
    <AllowHardTerminate>true</AllowHardTerminate>
    <Priority>7</Priority>
    <Enabled>true</Enabled>
  </Settings>
  <Actions Context=""Author""><Exec><Command>""{ExePath}""</Command></Exec></Actions>
</Task>";
            string f = Path.Combine(Path.GetTempPath(), "MonitorTemp-tarea.xml");
            File.WriteAllText(f, xml, Encoding.Unicode);
            int code = Run("schtasks.exe", $"/Create /TN {TaskName} /XML \"{f}\" /F");
            try { File.Delete(f); } catch { }
            if (code != 0) throw new Exception("No se pudo crear la tarea programada (código " + code + ").");
        }

        static string ShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), AppName + ".lnk");
        static string OldShortcutPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");

        static void CreateShortcut()
        {
            try { if (File.Exists(OldShortcutPath)) File.Delete(OldShortcutPath); } catch { }   // el de instalar.ps1 (por usuario)
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { ShortcutPath });
            var lt = lnk.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { Path.Combine(Environment.SystemDirectory, "schtasks.exe") });
            lt.InvokeMember("Arguments", BindingFlags.SetProperty, null, lnk, new object[] { "/run /tn " + TaskName });
            lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { ExePath + ",0" });
            lt.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, lnk, new object[] { 7 });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "Temperaturas, red y batería en la barra de tareas" });
            lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
        }

        static void RegisterUninstall()
        {
            using (var k = Registry.LocalMachine.CreateSubKey(UninstKey))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayVersion", NewVersion);
                k.SetValue("Publisher", "Victor Paillacar");
                k.SetValue("InstallLocation", Dest);
                k.SetValue("DisplayIcon", ExePath + ",0");
                k.SetValue("UninstallString", "\"" + Path.Combine(Dest, "MonitorTemp-Setup.exe") + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + Path.Combine(Dest, "MonitorTemp-Setup.exe") + "\" /uninstall /silent");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                long kb = 0; try { kb = new DirectoryInfo(Dest).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024; } catch { }
                k.SetValue("EstimatedSize", (int)kb, RegistryValueKind.DWord);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            }
        }

        // ------------------------------------------------------------------ desinstalar
        public static void Uninstall(Action<string> log)
        {
            log("Cerrando Monitor de Temperaturas...");
            StopApp(log);
            log("Quitando inicio con Windows, acceso directo y registro...");
            Run("schtasks.exe", $"/Delete /TN {TaskName} /F");
            try { File.Delete(ShortcutPath); } catch { }
            try { File.Delete(OldShortcutPath); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(UninstKey, false); } catch { }
            log("Borrando " + Dest + " ...");
            string me = Assembly.GetExecutingAssembly().Location;
            foreach (var f in Directory.Exists(Dest) ? Directory.GetFiles(Dest, "*", SearchOption.AllDirectories) : new string[0])
                if (!string.Equals(f, me, StringComparison.OrdinalIgnoreCase)) try { File.Delete(f); } catch { }
            // el instalador se está ejecutando desde ahí: se borra la carpeta 3 s después de cerrarse
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 4 >nul & rmdir /s /q \"{Dest}\"") { CreateNoWindow = true, UseShellExecute = false });
            log("Listo. Se mantienen la configuración y los registros en %APPDATA%\\MonitorTemp y el driver PawnIO (lo pueden usar otros programas).");
        }

        // ------------------------------------------------------------------ utilidades
        public static int Run(string file, string args, int timeoutMs = 60000)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }))
                {
                    p.StandardOutput.ReadToEndAsync(); p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return -2; }
                    return p.ExitCode;
                }
            }
            catch { return -1; }
        }

        static string RunOut(string file, string args)
        {
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.Unicode }))
                {
                    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(15000); return o ?? "";
                }
            }
            catch { return ""; }
        }
    }

    class SetupForm : Form
    {
        readonly Label info = new Label { AutoSize = false, Dock = DockStyle.Top, Padding = new Padding(12, 10, 12, 6), Font = new Font("Segoe UI", 10f) };
        readonly ProgressBar bar = new ProgressBar { Dock = DockStyle.Top, Height = 18, Maximum = 8 };
        readonly TextBox logBox = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f), BackColor = Color.White };
        readonly Button go = new Button { Width = 150, Height = 32, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        readonly Button close = new Button { Text = "Cerrar", Width = 100, Height = 32 };
        readonly bool uninstall;

        public SetupForm(bool uninstall)
        {
            this.uninstall = uninstall;
            Text = Program.AppName + (uninstall ? " - Desinstalar" : " - Instalador");
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            Size = new Size(640, 440); StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
            bottom.Controls.Add(close); bottom.Controls.Add(go);
            Controls.Add(logBox); Controls.Add(bar); Controls.Add(info); Controls.Add(bottom);
            info.Height = info.Font.Height * 4 + 20;   // 3–4 líneas de texto, con cualquier escala de pantalla
            close.Click += (s, e) => Close();

            string inst = Program.InstalledVersion, nv = Program.NewVersion;
            if (uninstall)
            {
                info.Text = "Se quitará Monitor de Temperaturas " + (inst ?? "") + ".\r\nLa configuración y los registros se mantienen.";
                go.Text = "Desinstalar";
            }
            else if (inst == null) { info.Text = $"Se instalará Monitor de Temperaturas {nv}.\r\nInicia con Windows y queda junto al reloj."; go.Text = "Instalar"; }
            else
            {
                int cmp = CompareVersions(nv, inst);
                info.Text = cmp > 0 ? $"Versión instalada: {inst}\r\nNueva versión: {nv}" :
                            cmp == 0 ? $"La versión {inst} ya está instalada. Puedes reinstalarla." :
                                       $"Hay una versión más nueva instalada ({inst}). Este instalador trae la {nv}.";
                go.Text = cmp > 0 ? "Actualizar" : cmp == 0 ? "Reinstalar" : "Instalar la " + nv;
                if (Process.GetProcessesByName("MonitorTemp").Length > 0) info.Text += "\r\nEl programa está abierto: se cerrará y se volverá a abrir solo.";
            }
            go.Click += async (s, e) =>
            {
                go.Enabled = close.Enabled = false;
                try
                {
                    await Task.Run(() =>
                    {
                        if (uninstall) Program.Uninstall(Log);
                        else Program.Install(Log, (a, b) => BeginInvoke(new Action(() => { bar.Maximum = b; bar.Value = Math.Min(a, b); })));
                    });
                    go.Text = "Hecho";
                }
                catch (Exception ex) { Log("ERROR: " + ex.Message); go.Enabled = true; }
                close.Enabled = true;
            };
        }

        void Log(string s) { try { BeginInvoke(new Action(() => logBox.AppendText(s + Environment.NewLine))); } catch { } }

        static int CompareVersions(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(a, out va) || !Version.TryParse((b ?? "").Split(' ')[0], out vb)) return 1;
            return new Version(va.Major, va.Minor, Math.Max(0, va.Build)).CompareTo(new Version(vb.Major, vb.Minor, Math.Max(0, vb.Build)));
        }
    }
}
