[← Inicio (README)](../README.md) · [Manual de uso](../MANUAL.md)

# Documentación de MonitorTemp

Índice de toda la documentación del proyecto. Cada documento explica una parte: qué es, cómo funciona y en qué archivo del código está.

## Para empezar
| Documento | Contenido |
|---|---|
| [01-arquitectura.md](01-arquitectura.md) | Cómo está armado el programa: hilos, temporizadores, flujo de datos, de dónde sale cada número del indicador |
| [02-codigo-fuente.md](02-codigo-fuente.md) | Cada archivo de `src/`, archivo por archivo: clases, métodos y qué hace cada uno |
| [03-compilar-e-instalar.md](03-compilar-e-instalar.md) | Cómo compilar (en Windows o Linux), qué hace el instalador y qué deja en el sistema |
| [04-configuracion-y-archivos.md](04-configuracion-y-archivos.md) | Todas las opciones de `config.ini`, el registro de eventos y cada archivo o clave que el programa toca en Windows |
| [06-comportamiento.md](06-comportamiento.md) | **Por qué existe la app y qué hace en cada situación**: tapa, suspensión, Bluetooth, despertar solo, sobretemperatura, alarma, ventiladores, indicador, batería e instalación |
| [05-diagnostico-usbc.md](05-diagnostico-usbc.md) | El analizador de carga USB-C: qué captura, cómo leer cada archivo de `diagnostico\` |

## APIs internas del PC (`apis/`)
Cómo el programa habla con el hardware y con Windows. Son interfaces que en su mayoría **no están documentadas por el fabricante**.

| Documento | Interfaz |
|---|---|
| [apis/hp-bios-wmi.md](apis/hp-bios-wmi.md) | **BIOS HP por WMI** (`hpqBIntM`): ventiladores, sensor OMEN, cargador, batería. Lista completa de comandos que acepta el firmware de este equipo. |
| [apis/ec-embedded-controller.md](apis/ec-embedded-controller.md) | **EC (controlador embebido)** de la placa 8EDD: mapa de registros, cómo leerlo, qué significa cada campo |
| [apis/sensores-librehardwaremonitor.md](apis/sensores-librehardwaremonitor.md) | **Sensores** de CPU, GPU, SSD y RAM: LibreHardwareMonitorLib + driver PawnIO |
| [apis/bluetooth-bateria.md](apis/bluetooth-bateria.md) | **Batería de dispositivos Bluetooth**: de dónde la saca Windows, lectura en tiempo real (GATT) y casos sin dato |
| [apis/windows-apis.md](apis/windows-apis.md) | **APIs de Windows**: WMI, Win32 (user32/gdi32), avisos de tapa y suspensión, Bluetooth (WinRT), powercfg, registro, tareas programadas |
| [apis/usb-c-power-delivery.md](apis/usb-c-power-delivery.md) | **Investigación USB-C / Power Delivery**: qué se puede saber del cargador y qué no |

## Firmware (`acpi/`)
| Carpeta | Contenido |
|---|---|
| [acpi/LEEME.md](acpi/LEEME.md) | Qué son las tablas ACPI y cómo se obtuvieron |
| `acpi/tablas-decompiladas/` | DSDT y SSDT completas de este notebook, decompiladas a texto (`.dsl`) |
| `acpi/extractos/` | Solo los trozos que usa MonitorTemp (despachador WMI, batería, cargador, EC, USB-C) |

## Historial (`historial/`)
| Documento | Contenido |
|---|---|
| [historial/versiones.md](historial/versiones.md) | Cambios de cada versión, de la 1.0 a la actual |
| [historial/problemas-resueltos.md](historial/problemas-resueltos.md) | Cada falla encontrada, su causa y cómo se corrigió. Sirve para no repetir errores. |

## Equipo de referencia
HP HyperX OMEN 15 serie 15-ga0xxx (placa **8EDD**, BIOS Insyde), Intel Core i7-14650HX, GPU NVIDIA RTX (laptop), 16 GB RAM, Windows 11.

- **Batería:** 4 celdas, 70 Wh (15,4 V, 4550 mAh), química LION. HP no ofrece otra capacidad para este modelo: todas las configuraciones usan la de 70 Wh.
- **Cargador original:** 280 W, conector redondo.
- **USB-C:** 10 Gbps, Power Delivery 3.1, DisplayPort 1.4.
El programa funciona en otros PC: lo que es propio de HP se desactiva solo si el BIOS HP no responde.
