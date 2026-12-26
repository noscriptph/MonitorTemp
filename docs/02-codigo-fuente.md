# Código fuente (`src/`)

Lenguaje C#, .NET Framework 4.8, WinForms, x64. Unas 2500 líneas en 9 archivos.

| Archivo | Líneas | Responsabilidad |
|---|---|---|
| `Program.cs` | 23 | Punto de entrada. Una sola instancia. |
| `TrayApp.cs` | 940 | Cerebro del programa: estado, temporizadores, lógica, menú, ventana de sensores |
| `TaskbarWidget.cs` | 400 | Indicador dibujado sobre la barra de tareas |
| `TaskbarLayout.cs` | 120 | Detecta qué partes de la barra están ocupadas (botones) y elige un hueco libre para el indicador |
| `Sensors.cs` | 330 | Lectura de temperaturas, W y % de uso (LibreHardwareMonitor + BIOS + ACPI) |
| `HpBios.cs` | 150 | Comandos al BIOS HP por WMI |
| `SysInfo.cs` | 155 | Batería (Windows), velocidad de red, batería de dispositivos Bluetooth |
| `PowerTools.cs` | 120 | Bluetooth on/off, permisos de despertar, monitor externo, suspender |
| `DiagCharger.cs` | 250 | Analizador USB-C: captura del BIOS, EC, UCSI y tablas ACPI |
| `AlarmAudio.cs` | 230 | Alarma en los parlantes del PC: elige la salida interna, fija el volumen y lo restaura (Core Audio + waveOut) |
| `Capturas.cs` | 140 | Capturas para el manual: fotografía el indicador, los menús, la ventana de sensores y el instalador |
| `BtDevices.cs` | 230 | Dispositivos Bluetooth: conexión (WinRT), % de batería (SetupAPI y GATT), historial |
| `PowerLog.cs` | 130 | Registro de energía en CSV, aprendizaje del consumo "resto" y resumen de la última hora |
| `Config.cs` | 95 | Configuración (`config.ini`) y registro de eventos (`registro.log`) |
| `MonitorTemp.csproj` | | Proyecto: versión, paquetes NuGet, referencias |
| `app.manifest` | | Pide administrador y declara DPI *PerMonitorV2* |

---

## Program.cs
- `Main()`: crea el mutex `Global\MonitorTempOmen`. Si otro proceso ya lo tiene, sale sin hacer nada. Registra en el log los errores no controlados y arranca `TrayApp`.

## TrayApp.cs
### `class TrayApp : ApplicationContext`
**Campos de estado:** `readings` (últimas lecturas), `bat` (batería), `adapter`/`adapterW` (cargador según el BIOS), `fanLv` (niveles de ventilador), `batDetails`, `btBat`, `lidOpen`, `btTurnedOffByUs`, `boosting`, `lastChange` (para detectar sensores congelados).

| Método | Qué hace |
|---|---|
| `TrayApp()` | Crea `HpBios`, `Sensors`, el ícono de bandeja, el indicador, `PowerWindow`, los temporizadores (trabajo 2 s, UI 1 s) y se suscribe a `PowerModeChanged` |
| `Work()` | Hilo de fondo: lee todo según el calendario (ver arquitectura) y llama a `FanLogic` y `Protection` |
| `Hottest()` / `DiskHot()` | Temperatura más alta de CPU/GPU/OMEN / algún SSD ≥ 75 °C |
| `FanLogic()` | Modo de ventilador y refuerzo automático con histéresis |
| `Protection()` | Suspender con la tapa cerrada si hay sobretemperatura; volver a suspender si despertó con la tapa cerrada |
| `BtOff()` / `BtRestore()` | Apagar el Bluetooth recordando que fue el programa / volver a encenderlo solo en ese caso |
| `OnLid()` / `OnSuspend()` / `OnResume()` | Reacción a la tapa, la suspensión y la reanudación |
| `UiTick()` | Cada 1 s: actualiza la red, elige el componente que toca mostrar y arma las filas del indicador |
| `BuildLines()` | Arma las 2 filas de celdas (`Seg`) con texto, color, barra e ícono |
| `BuildTemplates()` | Arma las mismas filas con los textos más largos posibles; definen el ancho fijo |
| `HoverLegend()` | Texto de la ayuda que aparece al pasar el mouse |
| `FixBattery()` | Corrige la batería de Windows: si el valor es inválido usa el del BIOS; descarta valores viejos tras enchufar o desenchufar |
| `InputEstimate()` | Entrada estimada desde el cargador (batería + CPU + GPU + 12 W, tope = ADPW) |
| `W0()` | Formatea W con tope de 3 dígitos (máx. 999) |
| `CreateWidget()` / `DestroyWidget()` | Crea o quita el indicador; el ícono de bandeja se muestra solo si el indicador está apagado |
| `ShowMenuAtCursor()` | Abre el menú desde el indicador. Llama a `SetForegroundWindow` para que se cierre al hacer clic afuera. |
| `BuildMenu()` / `AddRadio()` | Construye el menú contextual completo |
| `SetIcon()` / `SetTip()` | Ícono cuadrado de bandeja con la temperatura dibujada, y su texto emergente |
| `ShowSensors()` | Abre `FormSensores` |
| `ChargerDiagnostic()` | Abre `FormAnalizador` |
| `PromoteTrayIcon()` | Marca el ícono como "siempre visible" en el registro de Windows 11 |
| `Quit()` | Quita el modo máximo de ventilador si lo puso el programa, vuelve a encender el Bluetooth si lo apagó y cierra |

### Otras clases del archivo
| Clase | Qué hace |
|---|---|
| `Properties` | Ícono de la app (recurso incrustado) |
| `StartupTask` | Activa o desactiva la tarea programada "MonitorTemp" (`schtasks /Change /ENABLE|/DISABLE`) |
| `PowerWindow : NativeWindow` | Ventana invisible que recibe `WM_POWERBROADCAST`: eventos `LidChanged`, `Suspending`, `Resumed` |
| `FormSensores : Form` | Ventana con todos los sensores en un `ListView` agrupado (Temperaturas, Consumo, Uso, Ventiladores, Batería, Cargador, Red, Bluetooth, Estado) |

## TaskbarWidget.cs
### `class Seg` (una celda)
`Text`, `Fore` (color del texto), `Back` (color de fondo), `Right` (alinear a la derecha), `Bar` (0–1, barra de capacidad), `BarColor`, `Span` (columnas que ocupa) e `Icon`: `'B'` batería, `'P'` rayo, `'F'` ventilador, `'U'` uso (torta).

### `class TaskbarWidget : Form`
| Método | Qué hace |
|---|---|
| `SetTemplates()` | Recibe las plantillas y descarta los anchos calculados, que se recalculan desde ellas |
| `SetLines()` | Recibe las celdas actuales y redibuja |
| `KeepOnTaskbar()` | Busca `Shell_TrayWnd`/`TrayNotifyWnd`, se ubica a la izquierda de la bandeja y se reafirma topmost |
| `Render()` | Dibuja la grilla horizontal (2 filas) en un bitmap ARGB y lo aplica |
| `RenderVertical()` | Versión de una columna para la barra lateral |
| `DrawIcon()` | Dibuja a mano los íconos (no depende de fuentes con emoji) |
| `Apply()` | `UpdateLayeredWindow`: muestra el bitmap con transparencia por píxel |
| `TaskbarHidden()` | Detecta la barra con ocultación automática |
| Detección de pantalla completa | `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` y comparación del rectángulo de la ventana con el monitor. Ignora los procesos del shell (`ShellProcs`). |
| `OnMouseUp()` | Clic izquierdo → sensores; clic derecho → menú |
| `OnMouseMove()` | Muestra la leyenda (`HoverText`) sobre el indicador |
| `Scale` | Tamaño 1/2/3 (pequeño, mediano, grande) |

## Sensors.cs
### `enum Kind`
`Cpu, GpuI, GpuD, Ssd, Ram, Omen, Board`: define el orden y los umbrales de color.

### `class Reading` (una lectura)
`Key` (id estable para ocultar o mostrar), `Short`, `Name`, `Detail`, `Kind`, `Value` (°C, `NaN` si no hay), `Power` (W), `Load` (%), `Approx` (temperatura aproximada), `Extra` (líneas para el menú) y `Severity` (0–3 según `Kind`; ver la tabla de colores en el README).

### `class Sensors`
| Miembro | Qué hace |
|---|---|
| `Sensors(bios)` | Abre `LibreHardwareMonitor.Hardware.Computer` con CPU, GPU, discos, placa y memoria activados |
| `IsThreshold()` | Descarta sensores que son umbrales y no temperaturas actuales (Limit, Critical, Warning, High, Low…) |
| `Temps()` / `Powers()` | Recorren el hardware y sus subcomponentes, con filtro de rangos válidos |
| `RefreshLetters()` | Asocia cada disco físico con sus letras: primero por reflexión sobre `StorageDevice` de DiskInfoToolkit, y si no, por WMI `MSFT_Partition` |
| `Read()` | Actualiza el hardware (los lentos cada 5 ciclos) y arma la lista ordenada de `Reading` y las filas de la ventana de sensores |
| `Rows` | Filas `[grupo, componente, sensor, valor]` para `FormSensores` |
| `CpuWatts` / `GpuWatts` | Para la estimación de entrada del cargador |
| `CpuDriverOk` | `false` si el CPU no entrega temperaturas (falta PawnIO) |

## HpBios.cs
Ver [apis/hp-bios-wmi.md](apis/hp-bios-wmi.md).
| Método | Comando | Devuelve |
|---|---|---|
| `HpBios()` | busca la instancia `hpqBIntM` y prueba 0x10 | `Available` |
| `Send(cmd, type, data, outSize, out outData)` | genérico | código de retorno (0 = OK) |
| `Temperature()` | 0x20008 / 0x23 | °C del sensor OMEN |
| `FanLevels()` | 0x20008 / 0x2D | `[cpu, gpu]` en cientos de rpm |
| `MaxFan()` / `SetMaxFan()` | 0x26 / 0x27 | modo máximo |
| `SetFanLevel(cpu, gpu)` | 0x2E | fuerza nivel (~2 min) |
| `AdapterInfo(out watts)` | 1 / 0x0F (`GSAS`) | estado `GADS` y watts `ADPW` |
| `AdapterText()` | | texto del estado |
| `BatteryRaw()` / `BatteryDetails()` | 1 / 0x07 (`GBTI`) | 128 bytes / lista decodificada |
| `SystemRaw()` | 0x20008 / 0x28 | 128 bytes de diseño del sistema (diagnóstico) |

## SysInfo.cs
| Clase | Qué hace |
|---|---|
| `BatteryInfo` | `Percent`, `OnAc`, `HasBattery`, `Charging`, `Discharging`, `ChargeW`, `DischargeW`, `Invalid` |
| `Battery.Read()` | `SystemInformation.PowerStatus` + WMI `BatteryStatus`. `SafeMw` descarta valores fuera de 0–300 W. |
| `NetSpeed` | `Update()` suma los bytes de los adaptadores reales; `Short()` (indicador) y `Fmt()` (menú) formatean con la unidad explícita |
| `BtBattery.Read()` | % de batería de cada dispositivo Bluetooth (`DEVPKEY` {104EA319…} 2) |

## PowerTools.cs
| Clase | Qué hace |
|---|---|
| `Bluetooth` | `IsOn()`, `Set(on)` con WinRT `Windows.Devices.Radios.Radio` |
| `Wake` | `DisableBtWake()` / `Restore()` con `powercfg /devicequery wake_armed`, `/devicedisablewake` y `/deviceenablewake` |
| `Displays.ExternalActive()` | WMI `WmiMonitorConnectionParams`: ¿hay algún monitor externo activo? |
| `Sleep.Now(hibernate)` | `Application.SetSuspendState`. Si la suspensión falla, intenta hibernar. |

## DiagCharger.cs
Ver [05-diagnostico-usbc.md](05-diagnostico-usbc.md).
| Miembro | Qué hace |
|---|---|
| `Folder` | `diagnostico\` del repositorio si existe; si no, `%APPDATA%\MonitorTemp\diagnostico` |
| `ReadEc()` / `ReadByte()` / `Wait()` | Lectura de los 256 registros del EC por los puertos 0x62/0x66 (protocolo ACPI EC, comando 0x80) con PawnIO y el candado `Global\Access_EC` |
| `DumpAcpiTables()` | Copia las tablas ACPI desde `HKLM\HARDWARE\ACPI` a archivos `.aml` |
| `Capture()` | Hace todo y devuelve `Result` (carpeta, resumen y filas `[dato, valor, explicación]`) |
| `FormAnalizador` | Ventana con barra de progreso y luego la tabla de resultados |

## Config.cs
- `Config`: cada campo público es una opción. `Load()`/`Save()` las leen y escriben por reflexión, así que agregar una opción es agregar un campo. Ver [04-configuracion-y-archivos.md](04-configuracion-y-archivos.md).
- `Log.Write()`: agrega una línea con fecha a `registro.log`; el archivo se reinicia al pasar de 512 KB.

## Instalador (`instalador/`)
| Archivo | Qué hace |
|---|---|
| `Setup.cs` | Instalador y actualizador de un solo .exe. Trae dentro `payload.zip` (el contenido de `build\`). Detecta la versión instalada; cierra la app en orden (evento `Global\MonitorTempSalir`) o a la fuerza si no responde en 6 s; reemplaza archivos en uso renombrándolos a `*.old-N`; instala PawnIO si falta; crea la tarea programada (respeta si "Iniciar con Windows" estaba desactivado), el acceso directo y la entrada en Aplicaciones; vuelve a abrir la app. Admite `/silent` y `/uninstall`. |
| `Instalador.csproj` | Proyecto `MonitorTemp-Setup.exe` (net48, pide administrador) |
| `app.manifest` | Administrador y DPI |
