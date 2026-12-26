[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# API interna: EC (controlador embebido)

## Qué es
El **EC** (*Embedded Controller*) es un microcontrolador aparte, en la placa madre. Funciona aunque Windows esté apagado y maneja el teclado, los ventiladores, la carga de la batería, el cargador, la tapa y los LED. El BIOS y Windows se comunican con él por el estándar ACPI.

En este equipo el EC se declara en la DSDT como `\_SB.PC00.LPCB.ITEC` (`PNP0C09`); ver `docs/acpi/extractos/ec-dispositivo-PNP0C09.dsl`.

## Cómo se lee (protocolo ACPI EC)
| Puerto | Nombre | Uso |
|---|---|---|
| 0x66 | comando / estado | escribir comando; leer estado (bit 1 = IBF, entrada llena; bit 0 = OBF, salida lista) |
| 0x62 | datos | dirección o dato |

Lectura de un registro (`DiagCharger.ReadByte`):
1. Esperar IBF = 0.
2. Escribir `0x80` (READ_EC) en 0x66.
3. Esperar IBF = 0.
4. Escribir la dirección en 0x62.
5. Esperar OBF = 1.
6. Leer el dato en 0x62.

Detalles de la implementación:
- **Acceso a puertos:** Windows no deja que una app lea puertos de E/S. Se hace con el driver **PawnIO** (`LibreHardwareMonitor.PawnIo.LpcAcpiEc`).
- **Candado:** antes de leer se toma el mutex `Global\Access_EC`, el mismo que usan LibreHardwareMonitor, HWiNFO, OmenMon y FanControl, para no mezclar una lectura con la de otro programa.
- **Solo lectura:** MonitorTemp **nunca escribe** en el EC. Escribir valores equivocados puede apagar ventiladores o dañar la carga de la batería.
- **Lento en este equipo:** la lectura falló en 35 de 256 registros y tomó ~9 min antes de la optimización, porque Windows usa el EC todo el tiempo. Por eso solo se lee en el analizador y no en vivo.

Cada espera dura 20 ms como máximo, con *spin-wait* en vez de `Sleep(1)`, que en Windows duerme unos 15 ms.

---

# Mapa del EC – HP HyperX OMEN 15 (placa 8EDD, BIOS Insyde)

Obtenido el 15-12-2026 decompilando la DSDT y las SSDT del propio equipo (iasl) desde `diagnostico/2026-12-15_004246_usbc`.

## Cómo se llega a los datos
- **EC por puertos 0x62/0x66** (256 bytes): es la misma disposición que la región `H2RM` (memoria `0xFD400600`).
  Se comprobó con `BTY0` en 0xD1 = "LION" y `BDV0` en 0x93 = 15 400 mV. En este equipo la lectura por puertos es lenta y a veces falla, porque el EC está ocupado con Windows.
- **BIOS HP por WMI** (`root\\wmi` → `hpqBIntM.hpqBIOSInt*`, firma "SECU"): el despachador `\_SB.WMID` atiende los comandos:
  - **Cmd 1 (lectura), tipo 0x0F → `GSAS`** devuelve 4 bytes: `[GADS, 0xAE, 0, ADPW]`.
    - `GADS`: estado del adaptador. 1 = OK, 2 = insuficiente, 3 = batería, 4 = falla y **5 = visto con cargador USB-C**.
    - `ADPW`: potencia del adaptador en W (byte en `EWRM` 0xFD400CFF). El firmware compara `ADPW >= 0x38` (56 W).
  - Cmd 1, tipo 0x07 → `GBTI`: datos crudos de la batería (0x0C mV, 0x0E mA con signo).
- **UCSI (USB-C):** dispositivo `\_SB.UBTC` (USBC000), buzón en memoria `0xFD400BA0` (`UCCI`, `UMGI`, `UMGO`), evento EC `_Q96`. Lo usa el driver de Windows; desde una app no hay acceso documentado.

## Campos útiles de la región H2RM / EC (offset en hex)
```
                PHID,   8, 
                Offset (0x0D), 
                TPID,   2, 
                TPI2,   2, 
                Offset (0x0E), 
                Offset (0x0F), 
                ISHM,   8, 
                BDN0,   56, 
                Offset (0x18), 
                BME0,   8, 
                Offset (0x1C), 
                DAY0,   8, 
                HUR0,   8, 
                MIN0,   8, 
                SEC0,   8, 
                BMN0,   128, 
                BCT0,   128, 
                Offset (0x4A), 
                MFAN,   8, 
                KBLV,   8, 
                Offset (0x55), 
                    ,   1, 
                    ,   1, 
                FLST,   1, 
                    ,   1, 
                WINL,   1, 
                    ,   1, 
                    ,   1, 
                Offset (0x56), 
                Offset (0x57), 
                PECF,   1, 
                PLED,   1, 
                    ,   3, 
                ABEE,   1, 
                    ,   1, 
                VGAR,   1, 
                Offset (0x59), 
                    ,   1, 
                OGHP,   1, 
                    ,   1, 
                    ,   1, 
                DBST,   1, 
                Offset (0x5A), 
                    ,   2, 
                FNAT,   1, 
                Offset (0x5B), 
                Offset (0x5C), 
                GFCS,   16, 
                Offset (0x70), 
                FACS,   16, 
                RTE0,   16, 
                ATE0,   16, 
                ATF0,   16, 
                Offset (0x7B), 
                FCPT,   8, 
                Offset (0x7D), 
                KBLT,   8, 
                FANR,   16, 
                FANS,   8, 
                    ,   4, 
                SLPT,   4, 
                    ,   2, 
                ACPI,   1, 
                ME4G,   1, 
                GPUM,   1, 
                Offset (0x83), 
                LSTE,   1, 
                LWKE,   1, 
                    ,   1, 
                TPLC,   1, 
                FANE,   1, 
                Offset (0x84), 
                RPWR,   1, 
                ADID,   3, 
                BTAP,   2, 
                Offset (0x85), 
                Offset (0x86), 
                BSEL,   4, 
                Offset (0x87), 
                BDC0,   16, 
                TAC1,   8, 
                TAC2,   8, 
                BFC0,   16, 
                BFC1,   8, 
                PROH,   8, 
                Offset (0x92), 
                Offset (0x93), 
                BDV0,   16, 
                GTA1,   8, 
                GTA2,   8, 
                BST0,   8, 
                PDAD,   1, 
                PDAN,   1, 
                PDAH,   1, 
                PDAL,   1, 
                Offset (0x99), 
                BST1,   8, 
                Offset (0x9B), 
                BPR0,   16, 
                BPR1,   16, 
                BRC0,   16, 
                BTPH,   8, 
                BTPL,   8, 
                BCC0,   16, 
                BCC1,   16, 
                CV01,   16, 
                CV02,   16, 
                CV03,   16, 
                CV04,   16, 
                Offset (0xB7), 
                HPBA,   16, 
                HPBB,   16, 
                STS0,   8, 
                STS1,   8, 
                BMD0,   16, 
                BMD1,   16, 
                BPV0,   16, 
                BPV1,   16, 
                BSN0,   16, 
                Offset (0xC8), 
                RTMP,   8, 
                BCV0,   16, 
                BCV1,   16, 
                CRG0,   16, 
                CRG1,   16, 
                BTY0,   32, 
                BTY1,   32, 
                PSRB,   1, 
                AMPC,   1, 
                    ,   3, 
                DPOO,   1, 
                Offset (0xDA), 
                IRTP,   8, 
                DTMP,   8, 
                LTMP,   8, 
                VTMP,   8, 
                VLTP,   8, 
                Offset (0xE0), 
                BORD,   8, 
                Offset (0xE2), 
                TJXX,   8, 
                PCHT,   8, 
                KBRT,   1, 
                KBR7,   7, 
                Offset (0xEC), 
                CBT0,   16, 
                Offset (0xF0), 
                MBVR,   8, 
                FAON,   1, 
                RTCW,   1, 
                AKEY,   1, 
                Offset (0xF4), 
                SFNO,   8, 
                FFAL,   1, 
                    ,   1, 
                HOTF,   1, 
                FNLK,   1, 
                Offset (0xF6), 
                    ,   1, 
                ACEL,   1, 
                    ,   1, 
                MTST,   1, 
                    ,   2, 
                SHTS,   1, 
                Offset (0xF7), 
                KBSL,   8, 
                KBAM,   8, 
                BDNC,   1, 
                    ,   4, 
                BLKS,   1, 
                Offset (0xFA), 
                Offset (0xFB), 
                Offset (0xFC)
```

## Región EWRM (0xFD400C00)
```
        Scope (\_SB.PC00.LPCB)
        {
            OperationRegion (EWRM, SystemMemory, 0xFD400C00, 0x0100)
            Field (EWRM, AnyAcc, NoLock, Preserve)
            {
                EWCQ,   32, 
                EWCT,   8, 
                Offset (0x08), 
                LDLE,   8, 
                Offset (0x0E), 
                EWDS,   8, 
                EWDQ,   8, 
                EWDG,   1024, 
                Offset (0xBB), 
                KBBN,   8, 
                Offset (0xF0), 
                UPTP,   8, 
                LWTP,   8, 
                UPT2,   8, 
                LWT2,   8, 
                ECOE,   1, 
                Offset (0xF5), 
                ECPW,   8, 
                Offset (0xFC), 
                GADS,   8, 
                ADDW,   8, 
                ADRW,   8, 
                ADPW,   8
            }
        }
```

## Método GSAS (SSDT SSD8)
```
            Method (GSAS, 0, NotSerialized)
            {
                Local0 = Package (0x03)
                    {
                        Zero, 
                        0x04, 
                        Buffer (0x04){}
                    }
                DerefOf (Local0 [0x02]) [Zero] = \_SB.PC00.LPCB.GADS /* External reference */
                DerefOf (Local0 [0x02]) [One] = 0xAE
                DerefOf (Local0 [0x02]) [0x02] = Zero
                DerefOf (Local0 [0x02]) [0x03] = \_SB.PC00.LPCB.ADPW /* External reference */
                Return (Local0)
            }

```

## Lectura de la captura USB-C (15-12-2026 00:42)
- Windows: cargando a 20,7 W, 46 %. BIOS: batería 15 766 mV × 1 361 mA = 21,5 W.
- GADS = 5. EC 0x84 = 0x93: RPWR=1, ADID=1. EC 0x98 = 0x09: **PDAD=1, PDAL=1**, probablemente "adaptador PD detectado" y "PD de baja potencia".
- Pendiente: hacer una captura con el cargador original y otra sin cargador para confirmar GADS, ADID y los bits PD*.
