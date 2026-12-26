[← Índice de la documentación](LEEME.md) · [Manual de uso](../MANUAL.md)

# Compilar e instalar

## Requisitos para compilar
- **.NET SDK 8 o superior.** En Windows: `winget install Microsoft.DotNet.SDK.8`.
- No hace falta Visual Studio. El proyecto apunta a .NET Framework 4.8 usando los *reference assemblies* de NuGet (`Microsoft.NETFramework.ReferenceAssemblies`), así que compila incluso en Linux.

## Compilar
En Windows, doble clic en `COMPILAR.bat`. Compila el programa en `build\`, lo empaqueta en `instalador\payload.zip` y compila `MonitorTemp-Setup.exe` en la raíz del repositorio.
En Linux (como se hizo durante el desarrollo):
```
dotnet publish src/MonitorTemp.csproj -c Release -o build
rm -f build/*.pdb; rm -rf src/bin src/obj
```

### Detalles del proyecto (`src/MonitorTemp.csproj`)
| Ajuste | Valor | Por qué |
|---|---|---|
| `TargetFramework` | `net48` | viene con Windows 10/11; no hay que instalar nada |
| `PlatformTarget` / `RuntimeIdentifier` | `x64` / `win-x64` | LibreHardwareMonitorLib trae sus DLL en `runtimes/win-x64/lib/net472`; sin el RID no se copian a `build` |
| `ApplicationManifest` | `app.manifest` | `requireAdministrator` (los sensores y el BIOS lo necesitan) y DPI *PerMonitorV2* (texto nítido en pantallas con escala) |
| `ApplicationIcon` | `../icons/app.ico` | termómetro |
| Referencias explícitas | `System.Windows.Forms`, `System.Drawing`, `System.Management`, `UIAutomationClient`, `UIAutomationTypes`, `WindowsBase` | el SDK en Linux no tiene `UseWindowsForms` |
| `Version` | 1.13.0 (también en `instalador/Instalador.csproj`) | se muestra al instalar |

### Paquetes NuGet
| Paquete | Versión | Licencia | Uso |
|---|---|---|---|
| `LibreHardwareMonitorLib` | 0.9.6 | MPL-2.0 | sensores de CPU, GPU, discos, RAM y placa. Trae `DiskInfoToolkit`, `RAMSPDToolkit-NDD`, `HidSharp` y `BlackSharp.Core`. |
| `Microsoft.Windows.SDK.Contracts` | 10.0.26100.9457 | MIT | API WinRT `Windows.Devices.Radios` (Bluetooth) desde .NET Framework |
| `Microsoft.NETFramework.ReferenceAssemblies` | 1.0.3 | MIT | solo para compilar |

## Instalar o actualizar
Doble clic en **`MonitorTemp-Setup.exe`** (o `INSTALAR.bat`), o con **Windows + R**:
```
"D:\PROYECTOS\repositorios\MonitorTemp\MonitorTemp-Setup.exe"
```
El instalador muestra la versión instalada y la nueva, y ofrece **Instalar**, **Actualizar** o **Reinstalar**. Al presionar el botón:
1. **Cierra la app si está abierta.** Primero le pide que se cierre en orden (evento `Global\MonitorTempSalir`: restaura Bluetooth y ventiladores). Si no responde en 6 s, la termina.
2. **Copia el programa** a `C:\Program Files\MonitorTemp`. Si un archivo sigue en uso, lo renombra a `*.old-N` y pone el nuevo; los `.old` se borran en la próxima instalación.
3. **Instala PawnIO** con winget, si falta.
4. **Crea o actualiza la tarea programada** "MonitorTemp": al iniciar sesión, como administrador sin UAC. Si "Iniciar con Windows" estaba desactivado, lo deja desactivado.
5. **Crea el acceso directo** "Monitor de Temperaturas" en el menú Inicio, para todos los usuarios.
6. **Registra el programa** en Configuración > Aplicaciones, con desinstalador.
7. **Vuelve a abrir la app.**

La configuración (`%APPDATA%\MonitorTemp`) no se toca.

Sin ventana: `MonitorTemp-Setup.exe /silent`. Los errores quedan en `%TEMP%\MonitorTemp-Setup.log`.

`instalar.ps1` queda como alternativa en PowerShell.

## Desinstalar
Desde Configuración > Aplicaciones > Monitor de Temperaturas, con `DESINSTALAR.bat`, o con `MonitorTemp-Setup.exe /uninstall`.
- Quita la tarea, el acceso directo, el registro y `C:\Program Files\MonitorTemp`.
- **Se mantienen** `%APPDATA%\MonitorTemp` (configuración, registros e historial de Bluetooth) y el driver PawnIO.

## Estructura del repositorio
```
MonitorTemp\
├─ README.md              resumen y leyenda del indicador
├─ MonitorTemp-Setup.exe instalador (lo genera COMPILAR.bat; se publica en Releases, no en el repositorio)
├─ INSTALAR.bat / instalar.ps1 (alternativo)
├─ instalador\            código del instalador
├─ DESINSTALAR.bat / desinstalar.ps1
├─ COMPILAR.bat
├─ MonitorTemp.sln        para abrir en Visual Studio / VS Code
├─ src\                   código fuente (ver docs\02-codigo-fuente.md)
├─ build\                 programa compilado (lo genera COMPILAR.bat; no se sube a GitHub)
├─ icons\app.ico
├─ herramientas\generar_icono.py   genera el ícono (Python + Pillow)
├─ docs\                  esta documentación
└─ diagnostico\           capturas del analizador USB-C (datos del equipo; no se suben)
```
