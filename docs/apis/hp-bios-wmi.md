[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# API interna: BIOS HP por WMI

Es la interfaz que usan OMEN Gaming Hub y HP Command Center para hablar con el firmware. **HP no la documenta.** Lo que sigue sale de tres fuentes:
- el proyecto OmenMon (GPL-3; solo se usó la información, no su código);
- el parche `hp-wmi` del kernel Linux para OMEN con firmware Insyde;
- la decompilación de la SSDT `SSD8` de este equipo (`docs/acpi/extractos/wmi-despachador-WMID.dsl`).

## Camino completo
```
MonitorTemp (C#, System.Management)
   │  ManagementObject.InvokeMethod("hpqBIOSInt128", InData)
   ▼
WMI  root\wmi  →  clase hpqBIntM  (instancia ACPI\PNP0C14\0_0 o similar)
   ▼
Driver Microsoft "Windows Management Instrumentation" para ACPI (wmiacpi.sys)
   ▼
ACPI  \_SB.WMID.WMAA(Arg0, Arg1, Arg2)   ← dispositivo PNP0C14 definido en SSD8
   ▼
WHCM(Arg1 = tamaño de salida, Arg2 = buffer de entrada)
   ├─ Command 1          → RDCF(CommandType)   lecturas
   ├─ Command 2          → WRCF(CommandType)   escrituras
   ├─ Command 0x20008    → GMCF(CommandType)   comandos "gaming" OMEN
   ├─ Command 0x20009    → LDCF(CommandType)
   └─ Command 0x2000B    → TC00 / TC01
   ▼
Variables del firmware / región EC (H2RM, EWRM) / EC por SMI
```

## Clases WMI
| Clase | Rol |
|---|---|
| `hpqBIntM` | objeto con los métodos `hpqBIOSInt0`, `hpqBIOSInt4`, `hpqBIOSInt128`, `hpqBIOSInt1024`, `hpqBIOSInt4096`. El número es el tamaño de la respuesta en bytes. |
| `hpqBDataIn` | parámetro de entrada |
| `hpqBDataOut*` | salida: `rwReturnCode` (0 = OK) y `Data` (bytes) |

**Importante:** el nombre de la instancia cambia entre equipos. Hay que buscarla con `SELECT * FROM hpqBIntM`; una ruta fija falló en este notebook (ver historial).

### Campos de `hpqBDataIn`
| Campo | Tipo | Valor |
|---|---|---|
| `Sign` | byte[4] | `53 45 43 55` = "SECU". El firmware verifica `0x55434553`; si no coincide, rechaza. |
| `Command` | uint32 | 1 (leer), 2 (escribir), 0x20008 (OMEN), … |
| `CommandType` | uint32 | número de función dentro del comando |
| `Size` | uint32 | largo de `hpqBData` (máx. 0x2000) |
| `hpqBData` | byte[] | datos de entrada |

### Códigos de retorno (`rwReturnCode`)
0 = OK. Otros valores = no soportado o parámetro inválido; el firmware devuelve, por ejemplo, 3 o 4 para funciones inexistentes o tamaños incorrectos. `HpBios.Send` devuelve -1 si la llamada WMI misma falla.

## Comandos que usa MonitorTemp
| Command / Type | Función ACPI | Entrada | Salida | Uso en el código |
|---|---|---|---|---|
| 0x20008 / 0x10 | `GC10` | 4 B en cero | cantidad de ventiladores | prueba de disponibilidad en `HpBios()` |
| 0x20008 / 0x23 | `GC23` | `01 00 00 00` | byte 0 = °C | `Temperature()` → sensor OMEN |
| 0x20008 / 0x26 | `GC26` | 4 B | bit 0 = modo máximo activo | `MaxFan()` |
| 0x20008 / 0x27 | `GC27` | `01`/`00` | — | `SetMaxFan()` |
| 0x20008 / 0x2D | `GC2D` | 4 B | byte 0 = CPU, byte 1 = GPU, en **cientos de rpm** | `FanLevels()` |
| 0x20008 / 0x2E | `GC2E` | `[cpu, gpu, 0, 0]` | — | `SetFanLevel()`: el BIOS lo mantiene ~2 min y hay que reenviarlo cada 10 s |
| 0x20008 / 0x28 | `GC28` | 4 B | 128 B de datos de diseño del sistema | `SystemRaw()` (solo diagnóstico) |
| 1 / 0x07 | `GBTI` | 1 B (n.º de batería) | 128 B, ver abajo | `BatteryRaw()`, `BatteryDetails()` |
| 1 / 0x0F | `GSAS` | 4 B | `[GADS, 0xAE, 0, ADPW]` | `AdapterInfo()` |

### GSAS: cargador (Smart Adapter Status)
```
Method (GSAS) → Buffer { GADS, 0xAE, 0x00, ADPW }
  GADS = \_SB.PC00.LPCB.GADS   (EWRM 0xFD400CFC)
  ADPW = \_SB.PC00.LPCB.ADPW   (EWRM 0xFD400CFF)
```
| GADS | Significado |
|---|---|
| 0 | no informado |
| 1 | cargador con potencia suficiente |
| 2 | potencia insuficiente (cargador de baja potencia) |
| 3 | sin cargador (batería) |
| 4 | el cargador no funciona |
| 5 | visto en este equipo con el cargador USB-C (no documentado) |

`ADPW` = potencia del adaptador en W. En otra parte del firmware se compara `ADPW >= 0x38` (56 W) para decidir si alcanza.

### GBTI: batería
128 bytes, little-endian. Formato confirmado con la batería de este equipo:
| Offset | Tipo | Campo | Ejemplo real |
|---|---|---|---|
| 0x00 | u16 | capacidad de diseño (mAh) | 4550 |
| 0x02 | u16 | capacidad completa actual (mAh) | 4444 |
| 0x04 | u16 | capacidad restante (mAh) | |
| 0x06 | u8 | error máximo del medidor (%) | |
| 0x08 | u16 | ciclos | 5 |
| 0x0A | u8 | temperatura (°C) | |
| 0x0C | u16 | voltaje (mV) | 15 766 |
| 0x0E | s16 | corriente (mA): + carga, − descarga | 1361 |
| 0x10 | u16 | voltaje de diseño (mV) | 15 400 |
| 0x12 | u16 | estado (palabra SBS) | |
| 0x14–0x1A | u16 × 4 | voltaje de cada celda (mV) | 3942 / 3938 / 3944 / 3937 |
| 0x1C | char[16] | número de serie | "05613 12/04/2025" |
| 0x2C | char[18] | fabricante / código | "333-1D-4B-A" |
| 0x3E | char[16] | etiqueta CT | "6TYUC0DWYLS4BX" |
| 0x4F | char[7] | chip medidor | "HH04070" |
| 0x56 | char[4] | química | "LION" |
| 0x5C | u16 | fecha SBS: `día + mes<<5 + (año−1980)<<9` | 04-12-2025 |

Potencia de la batería = mV × mA / 10⁶ W. Así se corrigen los valores inválidos que a veces entrega Windows.

## Todas las funciones que acepta este firmware
Sacadas de `RDCF`, `WRCF` y `GMCF` en SSD8. Los nombres son los del firmware HP; la descripción es la conocida por OmenMon y hp-wmi, o "?" si no se conoce. **Escribir funciones desconocidas puede cambiar configuraciones del BIOS: no usar sin investigar.**

### Command 1 (lectura) / Command 2 (escritura)
| Type | Lectura | Escritura | Descripción (solo GBTI y GSAS están verificadas; el resto se deduce del nombre) |
|---|---|---|---|
| 0x07 | `GBTI` | | datos de batería |
| 0x08 | `GBBH` | | ? (batería) |
| 0x09 | `GKHS` | `SHKS` | estado de teclas rápidas |
| 0x0A | `GKHF` | `SHKF` | función de teclas rápidas |
| 0x0C | `GKLB` | | iluminación del teclado |
| 0x0D | `GFRT` | | ? |
| 0x0F | `GSAS` | | estado del adaptador (cargador) |
| 0x10 | `GWSD` | `SWSD` | estado de dispositivos inalámbricos |
| 0x1D | `GDLC` | `SDLC` | ? |
| 0x1E | `GBUS` | `SBUS` | ? |
| 0x28 | `GTDC` | `STDC` | ? |
| 0x29 | `GFCC` | `SFCC` | ? |
| 0x2A | `GPES` | `SPES` | ? |
| 0x2B | `GBCC` | `SBCC` | control de carga de la batería |
| 0x2C | `GTCS` | `STCS` | ? |
| 0x34 | | `SBKT` | ? |
| 0x35 | `GJVS` | `SJVS` | ? |
| 0x36 | `GPST` | `SPST` | ? |
| 0x37 | `GBCT` | `SBCT` | ? (batería) |
| 0x38 | `GBST` | `SBST` | ? (batería) |
| 0x3E | `GPPS` | `SPPS` | ? |
| 0x3F | | `SPMB` | ? |
| 0x44 | `GBMF` | | ? (batería) |
| 0x4B | `GBCI` | | ? (batería) |
| 0x4C | `GTPS` | `STPS` | ? |
| 0x4D | `GPCS` | | ? |
| 0x52 | `GGPM` | `SGPM` | ? |
| 0x53 | `GEEP` | `SEEP` | ? |
| 0x56 | `GABO` | | ? |
| 0x58 | `GICS` | `SICS` | ? |
| 0x5C | `GDHD` | `SDHD` | ? |

### Command 0x20008 (OMEN, `GMCF`)
Hay funciones `GC01` a `GC37`. Las verificadas en este equipo (las usa MonitorTemp):
| Type | Descripción |
|---|---|
| 0x10 | cantidad de ventiladores |
| 0x23 | temperatura (sensor OMEN) |
| 0x26 / 0x27 | leer / activar el modo ventilador máximo |
| 0x28 | datos de diseño del sistema |
| 0x2D | leer niveles de ventilador |
| 0x2E | fijar niveles de ventilador |

OmenMon documenta varias más (perfil de rendimiento, tabla de ventiladores, iluminación del teclado), pero **no se probaron aquí**. Antes de usarlas, revisar su cuerpo en la SSDT.

El cuerpo de cada función está en `docs/acpi/tablas-decompiladas/SSD8.dsl` (buscar `Method (GC23`, por ejemplo).

## Probar a mano (PowerShell como administrador)
```powershell
$m = Get-CimInstance -Namespace root\wmi -ClassName hpqBIntM | Select-Object -First 1
$in = New-CimInstance -ClassName hpqBDataIn -Namespace root\wmi -ClientOnly -Property @{
  Sign=[byte[]](0x53,0x45,0x43,0x55); Command=[uint32]1; CommandType=[uint32]0x0F; Size=[uint32]4; hpqBData=[byte[]](0,0,0,0) }
$r = Invoke-CimMethod -InputObject $m -MethodName hpqBIOSInt4 -Arguments @{ InData = $in }
$r.OutData.rwReturnCode; $r.OutData.Data   # GADS, 0xAE, 0, ADPW
```
