[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# APIs de Windows que usa MonitorTemp

## WMI (System.Management)
| Espacio / clase | Datos | Archivo |
|---|---|---|
| `root\wmi` `hpqBIntM`, `hpqBDataIn` | BIOS HP | `HpBios.cs` |
| `root\wmi` `BatteryStatus` | `Charging`, `Discharging`, `ChargeRate`, `DischargeRate` (mW), `PowerOnline` | `SysInfo.cs` |
| `root\wmi` `MSAcpi_ThermalZoneTemperature` | zonas térmicas ACPI (décimas de Kelvin) | `Sensors.cs` |
| `root\wmi` `WmiMonitorConnectionParams` | `Active`, `VideoOutputTechnology` → ¿hay monitor externo? | `PowerTools.cs` |
| `root\Microsoft\Windows\Storage` `MSFT_Partition` | `DiskNumber`, `DriveLetter` | `Sensors.cs` |
| `root\cimv2` `Win32_PnPEntity` | dispositivos Bluetooth (`PNPDeviceID LIKE 'BTH%'`), USB-C/UCSI | `SysInfo.cs`, `DiagCharger.cs` |
| `Win32_PnPEntity.GetDeviceProperties` | propiedad `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`: % de batería del dispositivo Bluetooth | `SysInfo.cs` |

### Valores inválidos de `BatteryStatus`
Al enchufar o desenchufar, `ChargeRate`/`DischargeRate` pueden traer `0x80000000` o `0xFFFFFFFF`, que significan "desconocido". `Battery.SafeMw()` descarta todo lo que esté fuera de 0–300 W, y `TrayApp.FixBattery()` usa en su lugar el voltaje × corriente del BIOS.

### Tecnologías de video internas (`VideoOutputTechnology`)
`0x80000000` (INTERNAL), 6 (LVDS), 11 (DisplayPort integrado / eDP), 13 (UDI integrado). Cualquier otro valor activo cuenta como monitor externo.

## Win32 (P/Invoke)
### user32.dll
| Función | Uso |
|---|---|
| `FindWindow("Shell_TrayWnd")`, `FindWindowEx(…, "TrayNotifyWnd")` | encontrar la barra de tareas y la bandeja para ubicar el indicador |
| `GetWindowRect` | posición y tamaño de la barra, de la bandeja y de la ventana activa |
| `SetWindowPos(HWND_TOPMOST)` | mantener el indicador encima de la barra (cada 1 s) |
| `UpdateLayeredWindow` | dibujar el indicador con transparencia por píxel (ARGB premultiplicado) |
| `GetDC` / `ReleaseDC` | contexto de pantalla para `UpdateLayeredWindow` |
| `GetForegroundWindow`, `GetClassName`, `GetWindowThreadProcessId` | detectar pantalla completa e ignorar los paneles del shell |
| `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` / `UnhookWinEvent` | enterarse al instante cuando cambia la ventana activa |
| `SetForegroundWindow` | obligatorio antes de mostrar un menú desde una ventana sin foco; sin esto, el menú no se cierra al hacer clic afuera |
| `RegisterPowerSettingNotification(GUID_LIDSWITCH_STATE_CHANGE)` | aviso de tapa abierta/cerrada |
| `DestroyIcon` | liberar los íconos generados para la bandeja |

| `GetWindowLong` / `SetWindowLong(GWL_EXSTYLE, WS_EX_TRANSPARENT)` | activar o desactivar el paso de clics a través del indicador |
| `GetAsyncKeyState(VK_CONTROL)` | saber si Ctrl está presionado, para volver interactivo el indicador |

### gdi32.dll
`CreateCompatibleDC`, `SelectObject`, `DeleteObject`, `DeleteDC`: preparan el bitmap para `UpdateLayeredWindow`.

### Estilos de la ventana del indicador
`WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST`: transparente, no aparece en Alt+Tab, no roba el foco y queda encima.

## UI Automation (`TaskbarLayout.cs`)
La barra de tareas de Windows 11 está hecha en XAML: sus botones no son ventanas y `FindWindow` no los ve. Se leen con **UI Automation** (`System.Windows.Automation`, la misma API de los lectores de pantalla):
```csharp
AutomationElement.FromHandle(FindWindow("Shell_TrayWnd", null))
    .FindAll(TreeScope.Descendants, Button | ListItem | MenuItem)  →  BoundingRectangle de cada uno
```
- **Cuándo se lee:** en segundo plano, cada 3 s, y 0,4 s después de que una ventana aparece o desaparece (`SetWinEventHook` con `EVENT_OBJECT_DESTROY`, `SHOW` y `HIDE`).
- **Qué se hace con eso:** se unen los rectángulos ocupados y se elige el hueco libre más cercano a la bandeja donde cabe el indicador.
- **Costo:** el indicador solo se redibuja si cambió la disposición.
- **Si falla:** el indicador queda en la posición de siempre.

## Audio de la alarma (`AlarmAudio.cs`)
- **Core Audio** (`IMMDeviceEnumerator`, `IMMDevice`, `IPropertyStore`): lista las salidas activas. Un **parlante interno** se reconoce porque su `PKEY_Device_ContainerId` es el del propio PC (`{00000000-0000-0000-FFFF-FFFFFFFFFFFF}`) y su `PKEY_Device_EnumeratorName` no empieza con `BTH`. Se prefiere `PKEY_AudioEndpoint_FormFactor` = 1 (parlantes).
- **`IAudioEndpointVolume`**: guarda `GetMasterVolumeLevelScalar` y `GetMute`, pone el volumen de la alarma sin silencio y al final restaura los dos valores.
- **waveOut** (`winmm.dll`): `waveOutMessage(DRV_QUERYFUNCTIONINSTANCEID)` da el id de salida de cada dispositivo waveOut. Así se reproduce en el parlante interno aunque la salida predeterminada sea Bluetooth.

## Avisos de energía (`PowerWindow` en `TrayApp.cs`)
Ventana invisible (`NativeWindow`) que recibe `WM_POWERBROADCAST` (0x0218):
| `wParam` | Valor | Evento |
|---|---|---|
| `PBT_APMSUSPEND` | 4 | entrando en suspensión → `Suspending` |
| `PBT_APMRESUMESUSPEND` | 7 | reanudó por el usuario → `Resumed` |
| `PBT_APMRESUMEAUTOMATIC` | 0x12 | reanudó (cualquier causa) → `Resumed` |
| `PBT_POWERSETTINGCHANGE` | 0x8013 | `POWERBROADCAST_SETTING`; si es `GUID_LIDSWITCH_STATE_CHANGE` = `BA3E0F4D-B817-4094-A2D1-D56379E6A0F3`, el dato 0 = cerrada y 1 = abierta → `LidChanged` |

La primera notificación de la tapa llega al registrarse e informa el estado actual; `OnLid` la usa solo para saber el estado, sin actuar.

Además se usa `Microsoft.Win32.SystemEvents.PowerModeChanged` (`StatusChange`) para saber cuándo se conecta o desconecta el cargador.

## Bluetooth: WinRT `Windows.Devices.Radios`
```csharp
await Radio.RequestAccessAsync();
var bt = (await Radio.GetRadiosAsync()).Where(r => r.Kind == RadioKind.Bluetooth);
await radio.SetStateAsync(RadioState.Off);   // o On
```
Es lo mismo que el botón Bluetooth del centro de actividades. Desde .NET Framework se accede con el paquete `Microsoft.Windows.SDK.Contracts`.

## Despertar el PC: `powercfg`
| Comando | Uso |
|---|---|
| `powercfg /devicequery wake_armed` | dispositivos que pueden despertar el PC |
| `powercfg /devicedisablewake "<nombre>"` | quitar el permiso (solo a los que tienen "Bluetooth" en el nombre) |
| `powercfg /deviceenablewake "<nombre>"` | devolverlo |

Los nombres modificados se guardan en `config.ini` (`BtWakeDisabled`) para poder revertirlos.

## Suspender / hibernar
`System.Windows.Forms.Application.SetSuspendState(PowerState.Suspend|Hibernate, force: false, disableWakeEvent: false)`.

## Red: `System.Net.NetworkInformation`
`NetworkInterface.GetAllNetworkInterfaces()` → `GetIPStatistics().BytesReceived/BytesSent`. Son contadores acumulados; la velocidad es la diferencia entre dos lecturas dividida por el tiempo.

## Estado de energía: `SystemInformation.PowerStatus`
`PowerLineStatus` (cargador enchufado), `BatteryLifePercent`, `BatteryChargeStatus` (`NoSystemBattery` = PC sin batería).

## Registro de Windows
| Clave | Uso |
|---|---|
| `HKCU\Control Panel\NotifyIconSettings\<id>` → `ExecutablePath`, `IsPromoted` (DWORD 1) | Windows 11 guarda aquí qué íconos de la bandeja están siempre visibles; el programa marca el suyo |
| `HKLM\HARDWARE\ACPI\DSDT\…`, `…\SSDT\…`, `FACP`, `RSDT` | Windows guarda copias de las tablas ACPI; el analizador las exporta |

## Tareas programadas: `schtasks.exe` / `ScheduledTasks` (PowerShell)
- **Instalador:** `Register-ScheduledTask` con disparador `AtLogOn` y `RunLevel Highest`. Así inicia con Windows como administrador sin preguntar UAC.
- **Programa:** `schtasks /Query /TN MonitorTemp /XML` para saber si está activa; `schtasks /Change /TN MonitorTemp /ENABLE|/DISABLE` desde la opción "Iniciar con Windows".
- **Acceso directo:** `schtasks /run /tn MonitorTemp`.

## Manifiesto (`app.manifest`)
- `requestedExecutionLevel level="requireAdministrator"`: PawnIO, SMART y el BIOS HP lo necesitan.
- `dpiAwareness PerMonitorV2`: el indicador se ve nítido con cualquier escala de pantalla.
