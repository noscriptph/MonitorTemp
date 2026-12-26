[← Índice de la documentación](LEEME.md) · [Manual de uso](../MANUAL.md)

# Arquitectura de MonitorTemp

## Vista general
```
                    ┌──────────────────────── Windows ────────────────────────┐
                    │                                                          │
  Hardware          │  Drivers / firmware            MonitorTemp.exe           │
  ────────          │  ──────────────────            ───────────────           │
  CPU (MSR) ────────┼─► PawnIO (driver) ───┐                                   │
  GPU NVIDIA ───────┼─► NVAPI ─────────────┼─► LibreHardwareMonitorLib ─► Sensors.cs ─┐
  SSD (SMART) ──────┼─► DiskInfoToolkit ───┤                                    │     │
  RAM (SPD) ────────┼─► RAMSPDToolkit ─────┘                                    │     │
  BIOS HP / EC ─────┼─► ACPI WMI (\_SB.WMID) ─► root\wmi hpqBIntM ─► HpBios.cs ─┼─────┤
  Batería ──────────┼─► ACPI _BST ─► root\wmi BatteryStatus ─────► SysInfo.cs ─┼─────┤
  Red ──────────────┼─► NetworkInterface (.NET) ─────────────────► SysInfo.cs ─┼─────┤
  Bluetooth ────────┼─► WinRT Radio / PnP DEVPKEY ─────────────► PowerTools.cs ┼─────┤
  Tapa / suspensión ┼─► WM_POWERBROADCAST ───────────────────────► PowerWindow ─┼─────┤
                    │                                                          │     ▼
                    │                                          TrayApp.cs (estado y lógica)
                    │                                                │
                    │                         ┌──────────────────────┼─────────────────┐
                    │                         ▼                      ▼                 ▼
                    │                 TaskbarWidget.cs        Menú contextual    FormSensores
                    │                 (indicador en la barra) (clic derecho)     (clic izquierdo)
                    └──────────────────────────────────────────────────────────┘
```

## Proceso e hilos
| Hilo | Qué hace | Frecuencia | Dónde |
|---|---|---|---|
| **UI** (principal, STA) | Dibuja el indicador, el menú y las ventanas. Nunca lee hardware. | `uiTimer` cada **1 s** | `TrayApp.UiTick()` |
| **Trabajo** (ThreadPool) | Lee sensores, batería, BIOS. Decide ventiladores y protección. | `workTimer` cada **2 s** | `TrayApp.Work()` |
| **Eventos de energía** | Recibe tapa abierta/cerrada, suspensión y reanudación | al ocurrir | `PowerWindow.WndProc` |
| **Cambio de cargador** | Al enchufar o desenchufar, vuelve a leer batería y cargador al instante | al ocurrir | `SystemEvents.PowerModeChanged` |

Los dos hilos comparten los campos de `TrayApp` (`readings`, `bat`, `adapter`…). `Work()` usa `Monitor.TryEnter(sync)`: si una lectura se demora más de 2 s, la siguiente se salta en vez de acumularse.

Solo corre una copia del programa: `Program.cs` crea el mutex `Global\MonitorTempOmen`; si ya existe, sale.

## Calendario de lecturas (`Work()`, un ciclo = 2 s)
| Dato | Cada | Por qué |
|---|---|---|
| CPU, GPU (temperatura, W, % de uso) | 2 s | cambian rápido |
| SSD, RAM, placa, zonas ACPI | 10 s (1 de cada 5 ciclos) | cambian lento; leer SMART o SPD cuesta |
| Batería (Windows `BatteryStatus`) | 4 s | |
| Cargador (BIOS `GSAS`), ventiladores (BIOS 0x2D), voltaje × corriente de la batería (BIOS `GBTI`) | 10 s | cada llamada WMI al BIOS tarda unos ms |
| Datos completos de la batería (BIOS `GBTI` decodificado) | 30 s | |
| Batería de dispositivos Bluetooth | 5 min | consulta PnP pesada |
| Velocidad de red | 1 s (en `UiTick`) | es solo una resta de contadores |

## De dónde sale cada número del indicador
```
CPU            [ 62° ] [ 35W ]                ← fila 1 (rota cada CycleSeconds)
[↓12MB/s] [🔋78%] [🔋+21W] [⚡~70W]            ← fila 2 (fija)
```
| Celda | Fuente | Cálculo |
|---|---|---|
| Nombre | `Reading.Name` | orden fijo: CPU → GPU Intel → GPU NVIDIA → OMEN → SSD por letra → RAM → placa |
| Temperatura | LHM (`SensorType.Temperature`), BIOS 0x23 (OMEN) | GPU Intel no tiene sensor: se muestra `≈` la del paquete del CPU |
| 3.ª celda fila 1 | CPU/GPU → W (LHM `SensorType.Power`); SSD → `Used Space`; RAM → `Memory` %; OMEN → rpm (BIOS 0x2D × 100) | `—` si no hay dato |
| `↓12MB/s` | `NetworkInterface.GetIPStatistics().BytesReceived` | diferencia por segundo, sumando los adaptadores activos y sin contar los virtuales (Hyper-V, WSL, Docker, VPN). Bytes: 1 KB = 1024 B. Bits: 1 Kbps = 1000 bit/s. |
| `🔋78%` | `SystemInformation.PowerStatus.BatteryLifePercent` | |
| `🔋+21W` | **BIOS HP** `GBTI`: voltaje (0x0C) × corriente con signo (0x0E), medidos en la batería; es el valor neto (+ entra / − sale) | solo sin BIOS HP se usa Windows `BatteryStatus.ChargeRate/DischargeRate`, descartando valores fuera de 0–300 W |
| `⚡~55W` | estimación | **entrada = consumo del PC + potencia de la batería** (BIOS mV × mA, + entra / − sale). Consumo del PC con cargador = W CPU + W GPU + "resto". El "resto" se aprende midiendo sin cargador, cuando el consumo total es lo que sale de la batería. No se limita con ADPW (ver historial). Naranja si `GADS` = 2. |

## Lógica de control
### Ventiladores (`FanLogic`)
1. `Hottest` = la temperatura más alta entre CPU, GPU y OMEN.
2. Si `AutoBoost` está activo y `Hottest ≥ BoostOn` → modo `max` hasta bajar a `BoostOff` (histéresis).
3. El modo `max` usa el comando 0x27 y se reenvía cada 30 s. Los modos `alto`/`medio` usan el 0x2E (nivel 50/40) y se reenvían cada 10 s, porque el BIOS suelta el nivel a los ~2 min.
4. `auto` no envía nada: el BIOS retoma solo.

### Protección con la tapa cerrada (`Protection`)
Solo actúa si la tapa está cerrada (`lidOpen == false`) y **no** hay monitor externo.
- Si `Hottest ≥ OverTempLimit` (o un SSD ≥ 75 °C) durante `OverTempSeconds` → apaga el Bluetooth y suspende (o hiberna).
- Si el PC despertó solo con la tapa cerrada → a los `LidWakeDelay` s (mínimo 4) hace la acción elegida (`LidWakeAction`): alarma, suspender o hibernar (sin sonido), o nada.

- **Alarma** (`Alarm` en `PowerTools.cs` + `AlarmAudio.cs`): suena en los parlantes del PC (no en audio Bluetooth) al volumen elegido, y después restaura el volumen y el silencio que había.

### Bluetooth
- Al cerrar la tapa o al entrar en suspensión: `BtOff()`. Solo lo apaga si estaba encendido y anota `btTurnedOffByUs`.
- Al abrir la tapa, o al reanudar con la tapa abierta (3 s después): `BtRestore()`. Solo lo vuelve a encender si lo apagó el programa, para no encender un Bluetooth que el usuario dejó apagado.

## Dibujo del indicador
- La ventana es *layered* (`UpdateLayeredWindow` con alfa por píxel), `TOPMOST`, `TOOLWINDOW` y `NOACTIVATE`: flota sobre la barra de tareas sin robar el foco.
- Se ubica a la izquierda de la bandeja (`TrayNotifyWnd`). Si ahí taparía botones de ventanas abiertas, se mueve al hueco libre más cercano (`TaskbarLayout`, por UI Automation). Cada 1 s se reafirma como topmost, porque la barra de Windows 11 la taparía.
- **Ancho fijo:** se calcula solo con las *plantillas*, que son los textos más largos posibles de cada celda (`BuildTemplates`). Ningún valor real cambia el tamaño.
- **Se redibuja solo si cambió algo** (firma de texto y colores), así no gasta CPU.
- **Si no cabe** en ningún hueco de la barra, flota justo encima de ella, sobre la bandeja. Si el usuario lo arrastró (Ctrl + arrastrar), se queda donde lo dejó.
- **Clics transparentes** (`WS_EX_TRANSPARENT`): los clics pasan a la ventana de abajo. Cada 120 ms se revisa si Ctrl está presionado con el mouse encima, y en ese caso el indicador se vuelve interactivo.
- **Opacidad** global con `UpdateLayeredWindow` (`SourceConstantAlpha`).
- **Se oculta** si hay una app en pantalla completa (sin contar los paneles del propio Windows) o si la barra de tareas está oculta.
- Si la barra está a un costado, se dibuja en una columna (`RenderVertical`).
