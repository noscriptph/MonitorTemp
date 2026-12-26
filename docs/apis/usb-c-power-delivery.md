[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# Investigación: USB-C y Power Delivery en Windows

## Pregunta
¿Puede un programa saber qué protocolo de carga usa el cargador USB-C (Power Delivery, PPS, Quick Charge…), qué versión, qué voltaje y corriente negoció y cuántos W ofrece?

## Respuesta corta
**No del todo.** Windows no entrega a las aplicaciones los mensajes de Power Delivery.
- **Lo que sí se puede saber en este OMEN:** que hay un adaptador PD, si es de baja potencia y cuántos W reporta el firmware (bits del EC + `GSAS`).
- **Lo que no:** la versión de PD (2.0/3.0/3.1), la lista de voltajes que ofrece el cargador (PDO), el contrato elegido (ej. 20 V × 3,25 A), PPS ni Quick Charge.

## El puerto USB-C de este notebook
Según HP, el HyperX OMEN 15 tiene **1 USB-C de 10 Gbps con USB Power Delivery 3.1, DisplayPort 1.4 y HP Sleep and Charge**. El cargador original es de **280 W** por conector redondo, y la batería es de 70 Wh (4 celdas).

## Por qué
```
Cargador ──CC (cable)──► Chip controlador PD de la placa ──► EC ──► UCSI (ACPI \_SB.UBTC, buzón 0xFD400BA0)
                                                                         │
                                                                         ▼
                                                     UcmUcsiCx.sys + UcmUcsiAcpiClient.sys (driver de Windows)
                                                                         │
                                                       (sin API pública hacia aplicaciones)
```
1. **La negociación PD la hace un chip** en la placa (controlador PD o el propio EC), no Windows.
2. Windows se entera por **UCSI** (*USB Type-C Connector System Software Interface*). UCSI sí tiene comandos para pedir los PDO (`GET_PDOS`) y el estado del conector (`GET_CONNECTOR_STATUS`), pero **el driver de Windows (`UcmUcsiCx`) los ocupa en exclusiva** y no ofrece una API para leerlos desde una app.
3. Las APIs públicas (`Windows.Devices.Usb`, `Win32_Battery`, `BatteryStatus`, `GetSystemPowerStatus`) solo dicen "enchufado" y la tasa de carga de la batería.
4. En Linux sí existe `/sys/class/typec/port0-partner/…` y `/sys/class/usb_power_delivery/`, porque el kernel publica lo que lee de UCSI. Windows no tiene un equivalente.
5. **Quick Charge (QC) no funciona en USB-C hacia un notebook:** QC usa las líneas D+/D− del USB y es un protocolo de teléfonos. Un notebook con USB-C carga por Power Delivery (o 5 V básico); nunca negocia QC.

## Lo que sí obtiene MonitorTemp
| Dato | Fuente | Valor con el cargador Xiaomi |
|---|---|---|
| Tipo y estado del adaptador | BIOS `GSAS` → `GADS` | **5** (no documentado; visto con USB-C) |
| Código `ADPW` | BIOS `GSAS` byte 3 | **13** con el Xiaomi. No pueden ser watts reales, porque entraban 20 W a la batería: no se usa como potencia. |
| Adaptador PD detectado | EC 0x98 bit 0 `PDAD` | **1** |
| PD de baja potencia | EC 0x98 bit 3 `PDAL` | **1**: el equipo lo considera insuficiente para uso pesado |
| Lo que entra a la batería | `BatteryStatus` / BIOS `GBTI` | +21,5 W |

**Por qué "baja potencia":** este OMEN fue diseñado para su cargador original de 280 W por conector redondo. Por USB-C, PD estándar entrega como máximo **100 W** (20 V × 5 A, y solo con cable de 5 A con chip *e-marker*) o **60 W** con un cable común de 3 A. Con eso el firmware limita la carga y el rendimiento, y marca `PDAL`.

## El cargador del usuario: Xiaomi MDY-19-ER
Según la ficha oficial de Xiaomi (mi.com):
- Es el "Xiaomi 100W Charging Combo (**Type-A**)": tiene **un puerto USB-A**, no USB-C, y viene con un cable USB-A → USB-C.
- Declara compatibilidad **QC, PD y PPS**.
- Salidas declaradas: 5 V 3 A (15 W), 9 V 3 A (27 W), 11 V 6,1 A (67 W), 21 V 4,75 A / 20 V 5 A (100 W).

Qué significa para el notebook:
- Los 100 W corresponden al **protocolo propio de Xiaomi (HyperCharge)**, que se activa con teléfonos Xiaomi.
- **PD estándar necesita la línea CC del cable USB-C**, y un puerto USB-A no la tiene. Un cable A → C, salvo implementaciones propietarias, solo presenta "USB por defecto" al notebook.
- Aun así, la captura mostró `PDAD = 1` y +21,5 W entrando a la batería, más que los 15 W de 5 V 3 A. Esto indica que el cargador y el notebook negociaron algo por encima de 5 V básico, aunque el notebook lo clasifica como **PD de baja potencia** (`PDAL = 1`).
- **Pendiente:** confirmar con el usuario qué puerto y qué cable usa (A → C original de Xiaomi o C → C).

## Cómo conocer el protocolo exacto
Solo con hardware externo: un **medidor USB-C con decodificador PD** entre el cargador y el notebook (por ejemplo FNIRSI FNB48/FNB58, ChargerLAB POWER-Z KM003C). Muestra la versión de PD, los PDO, el contrato negociado y si hay PPS o QC.

## Fuentes consultadas
- Especificación UCSI 2.0 (Intel) y documentación de Microsoft sobre UCM/UcmUcsiCx.
- Kernel Linux: `drivers/usb/typec/ucsi`, `drivers/platform/x86/hp/hp-wmi.c`.
- DSDT/SSDT de este equipo (`docs/acpi/`): `\_SB.UBTC` (USBC000), `_Q96`, campos `PDAD/PDAN/PDAH/PDAL`, `GADS/ADPW`.
- Página oficial de HP del HyperX OMEN 15 (puertos): https://www.hp.com/us-en/gaming-pc/laptops/2026-omen-15-intel.html
- Ficha oficial del Xiaomi 100W Charging Combo (Type-A), MDY-19-ER: https://www.mi.com/global/product/xiaomi-100w-charging-combo-type-a/specs/
