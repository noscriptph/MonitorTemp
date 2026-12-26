[← Índice de la documentación](LEEME.md) · [Manual de uso](../MANUAL.md)

# Analizador de carga USB-C / Power Delivery

Se abre en el menú, con **Analizador de carga USB-C / Power Delivery…**. Muestra una barra de progreso mientras lee y al final una tabla con los resultados. Además guarda una captura completa en:
- `D:\PROYECTOS\repositorios\MonitorTemp\diagnostico\AAAA-MM-DD_HHMMSS_<etiqueta>\` en este notebook;
- `%APPDATA%\MonitorTemp\diagnostico\…` en otros PC.

La **etiqueta** se elige sola según lo que detecta: `bateria` (sin cargador), `usbc` (GADS = 5 o adaptador PD en el EC) u `original`.

## Pasos de la lectura
| % | Paso | Fuente |
|---|---|---|
| 5 | Estado de Windows y de la batería | `SystemInformation.PowerStatus`, WMI `BatteryStatus` |
| 12 | Tipo y potencia del cargador | BIOS HP `GSAS` (Cmd 1, tipo 0x0F) |
| | Voltaje × corriente de la batería | BIOS HP `GBTI` (Cmd 1, tipo 0x07) |
| 22 | Controlador USB-C | WMI `Win32_PnPEntity` (UCSI, `ACPI\USBC000`, Type-C, Billboard) |
| 35–85 | Los 256 registros del EC | puertos 0x62/0x66 con PawnIO, candado `Global\Access_EC` |
| 88 | Tablas ACPI | `HKLM\HARDWARE\ACPI` |

## Archivos de cada captura
| Archivo | Contenido | Cómo leerlo |
|---|---|---|
| `resumen.txt` | todo lo anterior en texto, con los campos ya decodificados | abrir con el Bloc de notas |
| `bios_bateria_7.txt` | 128 bytes de `GBTI` en hexadecimal | formato en [apis/hp-bios-wmi.md](apis/hp-bios-wmi.md#gbti-batería) |
| `bios_sistema_28.txt` | 128 bytes del comando 0x28 (datos de diseño del sistema) | crudo, de referencia |
| `ec.bin` | los 256 bytes del EC (binario) | editor hexadecimal, o para comparar capturas |
| `ec.txt` | los mismos 256 bytes en tabla 16 × 16 | fila = decena hex, columna = unidad. Ej.: fila `90`, columna `8` = registro 0x98 |
| `DSDT_*.aml`, `SSD*_*.aml` | tablas ACPI binarias | decompilar con `iasl -d archivo.aml` (ya están decompiladas en `docs/acpi/`) |

## Campos que se interpretan
| Campo | Dónde | Significado |
|---|---|---|
| `GADS` | BIOS `GSAS` byte 0 | 1 = cargador OK · 2 = insuficiente · 3 = en batería · 4 = falla · **5 = visto con cargador USB-C** |
| `ADPW` | BIOS `GSAS` byte 3 | potencia máxima del adaptador en W |
| `RPWR` | EC 0x84 bit 0 | alimentación externa presente |
| `ADID` | EC 0x84 bits 1–3 | identificador del tipo de adaptador |
| `PDAD` | EC 0x98 bit 0 | adaptador Power Delivery detectado |
| `PDAN` | EC 0x98 bit 1 | PD no válido |
| `PDAH` | EC 0x98 bit 2 | PD de alta potencia |
| `PDAL` | EC 0x98 bit 3 | PD de baja potencia |
| `IRTP`, `DTMP`, `LTMP` | EC 0xDA–0xDC | temperaturas internas del EC |
| `PCHT` | EC 0xE3 | temperatura del chipset (PCH) |

## Capturas existentes
Están en la carpeta `diagnostico\` del equipo. No se suben a GitHub, porque tienen números de serie y tablas del firmware de este notebook.

| Carpeta | Cargador | Resultado |
|---|---|---|
| `2026-12-15_004246_usbc` | USB-C | GADS = 5, batería +21,5 W (15 766 mV × 1 361 mA), 46 %, RPWR = 1, ADID = 1, PDAD = 1, PDAL = 1. UCSI presente. **Completa.** |
| `2026-12-15_005129_usbc` | USB-C | parcial (el EC estaba ocupado) |

## Pendiente
Para confirmar el significado de `GADS`, `ADID` y los bits `PD*`, faltan dos capturas más:
1. con el **cargador original** HP (conector redondo);
2. **sin cargador**.

Al comparar los `ec.txt` de las tres capturas, los registros que cambian son los que guardan el tipo de cargador.
