[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# Tablas ACPI del HP OMEN 15 (placa 8EDD)

## Qué son
ACPI es el estándar con el que el firmware (BIOS/UEFI) describe el hardware a Windows. Las tablas contienen código **AML** que Windows ejecuta para manejar la batería, el cargador, la tapa, los ventiladores, el EC, USB-C y la interfaz WMI de HP.
- **DSDT:** la tabla principal (dispositivos, EC, regiones de memoria).
- **SSDT:** tablas adicionales. La `SSD8` contiene la interfaz WMI de HP (`\_SB.WMID`).

## Cómo se obtuvieron
1. El analizador USB-C de MonitorTemp copió las tablas desde `HKLM\HARDWARE\ACPI` a `diagnostico\2026-12-15_004246_usbc\*.aml`.
2. Se decompilaron con **iasl** (ACPICA): `iasl -d DSDT.aml`. El resultado son los archivos `.dsl` de texto.

Para volver a hacerlo en Windows, se puede usar `iasl` de https://www.intel.com/content/www/us/en/developer/topic-technology/open/acpica/download.html, o simplemente el analizador.

## `tablas-decompiladas/`
| Archivo | Tamaño | Contenido relevante |
|---|---|---|
| `DSDT.dsl` | 4,9 MB | EC `\_SB.PC00.LPCB.ITEC`, regiones `H2RM` (0xFD400600) y `EWRM` (0xFD400C00), USB-C `\_SB.UBTC`, consultas `_Qxx` del EC |
| `SSD8.dsl` | 290 KB | **WMI de HP**: `\_SB.WMID`, `WMAA`, `WHCM`, `RDCF`, `WRCF`, `GMCF`, `GBTI`, `GSAS`, `GC01`…`GC37` |
| `SSD2.dsl`, `SSD3.dsl`, `SSD4.dsl` | | estados de energía del CPU |
| `SSDB.dsl`, `SSDE.dsl` | | gráficos / PCIe |
| `SSDH.dsl`, `SSDT.dsl` | | otros |

Se abren con cualquier editor de texto (VS Code, Notepad++). Conviene buscar por el nombre del método, por ejemplo `Method (GSAS`.

## `extractos/`
Solo lo que usa MonitorTemp, para leerlo sin abrir los archivos grandes:
| Archivo | Qué es |
|---|---|
| `wmi-despachador-WMID.dsl` | `WMAA` → `WHCM` → `RDCF`/`WRCF`/`GMCF`: cómo el firmware recibe y reparte los comandos WMI |
| `bateria-GBTI.dsl` | arma los 128 bytes de datos de la batería |
| `cargador-GSAS.dsl` | estado y potencia del cargador |
| `ec-region-H2RM.dsl` | campos del EC (nombre, bits, posición) |
| `ec-region-EWRM.dsl` | campos `GADS`, `ADDW`, `ADRW`, `ADPW` |
| `ec-dispositivo-PNP0C09.dsl` | el dispositivo EC completo, con sus consultas `_Qxx` |
| `usbc-UCSI-UBTC.dsl` | controlador USB-C (UCSI) y su evento `_Q96` |

## Advertencia
Son las tablas **de este equipo y de esta versión de BIOS**. En otro modelo, o tras actualizar el BIOS, las direcciones y los campos pueden cambiar.
