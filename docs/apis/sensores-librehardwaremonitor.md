[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# API interna: sensores (LibreHardwareMonitorLib + PawnIO)

## Por qué el Administrador de tareas no muestra temperaturas
Windows no tiene una API general de temperaturas. Cada componente las expone a su manera, y los programas como HWiNFO, LibreHardwareMonitor o FanControl las leen directo del hardware. MonitorTemp hace lo mismo con la librería **LibreHardwareMonitorLib 0.9.6** (MPL-2.0).

## Fuente de cada componente
| Componente | Cómo se lee | Requiere |
|---|---|---|
| **CPU** (temperatura por núcleo, paquete, W) | registros **MSR** del procesador: `IA32_THERM_STATUS`, `IA32_PACKAGE_THERM_STATUS`, `MSR_PKG_ENERGY_STATUS` (RAPL) | driver **PawnIO** (administrador) |
| **GPU Intel integrada** | uso % por los contadores del motor gráfico; W por RAPL (`CPU Graphics`) | — |
| **GPU NVIDIA** | **NVAPI** (`nvapi64.dll` del driver NVIDIA): temperatura, W y uso | driver NVIDIA |
| **SSD NVMe / SATA** | **SMART** por `IOCTL_STORAGE_QUERY_PROPERTY` / NVMe health log, mediante DiskInfoToolkit | administrador |
| **RAM** | sensor térmico del módulo DDR5 (SPD hub), por SMBus, mediante RAMSPDToolkit | PawnIO |
| **Uso de RAM** | `GlobalMemoryStatusEx` (sensor "Generic Memory" → "Memory") | — |
| **Placa / ACPI** | WMI `root\wmi MSAcpi_ThermalZoneTemperature` (décimas de K → °C) | — |
| **OMEN** | BIOS HP, comando 0x23 (ver [hp-bios-wmi.md](hp-bios-wmi.md)) | equipo HP |

### PawnIO
Es el reemplazo moderno de **WinRing0**, que Windows Defender bloquea por una vulnerabilidad conocida. Es un driver firmado que solo ejecuta módulos pequeños y verificados (leer MSR, acceder al EC, SMBus). Lo instala `instalar.ps1` con `winget install namazso.PawnIO`.

Si falta PawnIO, el CPU no entrega temperaturas: `Sensors.CpuDriverOk = false` y el menú lo avisa.

## Cómo se usa la librería
```csharp
var pc = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsStorageEnabled = true,
                        IsMotherboardEnabled = true, IsMemoryEnabled = true };
pc.Open();
foreach (var h in pc.Hardware) {
    h.Update();                                  // lee el hardware
    foreach (var s in h.Sensors) { s.SensorType; s.Name; s.Value; }
    foreach (var sub in h.SubHardware) { ... }   // chips de la placa, etc.
}
```
Desactivados porque no se usan y gastan recursos: `Controller`, `Network`, `Battery` y `Psu`.

## Reglas que aplica `Sensors.cs`
| Regla | Por qué |
|---|---|
| Solo temperaturas entre 0 y 130 °C, y W entre 0 y 1000 | descarta lecturas basura |
| `IsThreshold()` descarta los nombres con Limit, Critical, Warning, Threshold, Resolution, " High", " Low" | la RAM DDR5 publica sus **umbrales** como sensores; antes se mostraba el límite en vez de la temperatura |
| CPU: se usa `Package` (si no, `Tctl` o `Max`) | es la temperatura que gobierna el *throttling* |
| GPU Intel sin sensor: valor = paquete del CPU, `Approx = true` (se muestra `≈`) | la GPU está dentro del mismo chip |
| Discos, RAM y placa se actualizan 1 de cada 5 ciclos (~10 s) | SMART y SMBus son lentos y cambian poco |
| SSD: `Load` = sensor "Used Space" | % de espacio usado |
| Sensor sin cambio en 10 min (RAM, placa) → "(fijo)" y sale de la rotación | detecta sensores congelados |

## Letras de unidad de cada SSD
LibreHardwareMonitor nombra los discos por modelo. Para mostrar "SSD C:" se cruzan dos fuentes:
1. **Reflexión** sobre el objeto interno de DiskInfoToolkit: `StorageDevice.Storage.Partitions[].DriveLetter` y `DriveNumber`. Son propiedades *no públicas*, por eso se usa `BindingFlags.NonPublic`.
2. **Respaldo:** WMI `root\Microsoft\Windows\Storage` → `SELECT DiskNumber, DriveLetter FROM MSFT_Partition`.

## Ventiladores
LibreHardwareMonitor **no** ve los ventiladores de este OMEN, porque los maneja el EC por el BIOS. Las rpm vienen del BIOS HP (comando 0x2D × 100).
