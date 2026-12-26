[← Índice de la documentación](LEEME.md) · [Manual de uso](../MANUAL.md)

# Configuración y archivos

## `%APPDATA%\MonitorTemp\config.ini`
Formato `clave=valor`. Se escribe solo al cambiar algo en el menú. Si se borra, vuelven los valores por defecto. Se puede editar a mano con el programa cerrado.

| Clave | Por defecto | Qué controla | En el menú |
|---|---|---|---|
| `CycleSeconds` | 3 | segundos entre cada componente que rota en el indicador | Cambiar cada… |
| `FanMode` | `auto` | `auto` (BIOS), `medio` (~4000 rpm), `alto` (~5000 rpm), `max` | Ventiladores |
| `AutoBoost` | true | ventilador al máximo al pasar `BoostOn` | Ventiladores |
| `BoostOn` / `BoostOff` | 90 / 78 | °C para activar y desactivar el refuerzo (histéresis) | Ventiladores |
| `BtOffOnLidClose` | true | apagar el Bluetooth al cerrar la tapa o suspender | Protección |
| `OverTempSleep` | true | suspender si hay sobretemperatura con la tapa cerrada | Protección |
| `OverTempLimit` | 85 | °C límite | Protección |
| `OverTempSeconds` | 20 | segundos sostenidos sobre el límite | |
| `Hibernate` | false | hibernar en vez de suspender | Protección |
| `BlockBtWake` | false | quitar a los dispositivos Bluetooth el permiso de despertar el PC | Protección |
| `BtWakeDisabled` | | dispositivos a los que se les quitó el permiso (separados por `\|`), para poder devolverlo | interno |
| `Hidden` | | componentes que no rotan en el indicador (separados por `,`) | marcas del menú |
| `ShowWidget` | true | mostrar el indicador sobre la barra de tareas | Indicador |
| `WidgetTemp` / `WidgetNet` / `WidgetPower` | true | qué filas o celdas mostrar | Indicador |
| `NetMbps` | false | red en bits/s (`Kbps`/`Mbps`) en vez de bytes/s (`KB/s`/`MB/s`) | Indicador |
| `WidgetSize` | 2 | 1 pequeño, 2 mediano, 3 grande | Indicador > Tamaño |
| `BoardInRotation` | false | incluir las zonas ACPI de la placa en la rotación | |
| `WidgetOpacity` | 100 | % de opacidad del indicador (40–100) | Indicador > Transparencia |
| `WidgetClickThrough` | true | los clics pasan a lo que está debajo; Ctrl para usar el indicador | Indicador |
| `WidgetPosRight` / `WidgetPosBottom` | -1 | posición elegida arrastrando, medida desde la esquina inferior derecha de la pantalla principal (-1 = automática) | Ctrl + arrastrar / Volver a la posición automática |
| `WidgetHoverOpacity` | 10 | % visible con el mouse encima del indicador flotante, sin Ctrl (0 = sin cambio) | Indicador > Con el mouse encima |
| `WidgetBtRow` | true | 3.ª fila con la batería de los dispositivos Bluetooth (cuando flota) | Indicador |
| `LidWakeAction` | alarma | si despierta solo con la tapa cerrada (sin monitor externo): `alarma`, `suspender`, `hibernar` o `nada`. Al suspender o hibernar no suena. | Tapa cerrada > Si despierta solo |
| `LidWakeDelay` | 10 | segundos de espera antes de actuar (mínimo 4). Si se abre la tapa antes, no se hace nada. | Tapa cerrada > Si despierta solo > Esperar antes |
| `AlarmVolume` | 100 | % de volumen de la alarma; después se restaura el volumen y el silencio anteriores | Alarma > Volumen |
| `AlarmInternal` | true | sonar en los parlantes del PC aunque haya audio Bluetooth conectado | Alarma |
| `AlarmRepeats` | 2 | grupos de pitidos (1 = ~0,7 s) | Alarma > Duración |
| `PowerLog` | true | registro de energía en CSV cada 10 s | Registro de energía |
| `RestW` | 12 | consumo "resto" en W (pantalla, chipset, RAM, SSD, Wi-Fi). Se aprende solo al usar sin cargador. | interno |
| `RestLearned` | false | si `RestW` ya fue medido | interno |

## `%APPDATA%\MonitorTemp\registro.log`
Una línea por evento, con fecha. Se reinicia al pasar de 512 KB. Se abre desde el menú (**Ver registro**). Qué queda anotado:
- el inicio, con el estado del BIOS HP (instancia encontrada y código de la prueba 0x10)
- la tapa abierta o cerrada, la suspensión y la reanudación
- cada vez que se apaga o enciende el Bluetooth
- el refuerzo de ventilador ON/OFF, con la temperatura
- las suspensiones por temperatura
- los errores

## `%APPDATA%\MonitorTemp\energia\energia_AAAA-MM-DD.csv`
Un archivo por día, con una fila cada 10 s. Separador `;` y coma decimal (Excel en español).
| Columna | Significado |
|---|---|
| `cargador` | 1 = enchufado |
| `bat_V`, `bat_A`, `bat_W_bios` | batería según el BIOS HP: W positivo = entra, negativo = sale |
| `bat_W_windows` | lo mismo según Windows (vacío si el valor era inválido) |
| `cpu_W`, `gpu_W` | consumo medido de CPU (paquete, incluye la GPU Intel) y GPU NVIDIA |
| `resto_W` | consumo del resto del equipo, aprendido sin cargador |
| `consumo_pc_W` | sin cargador: **medido** (lo que sale de la batería). Con cargador: CPU + GPU + resto (**estimado**). |
| `entrada_cargador_W` | consumo_pc_W + bat_W_bios |
| `GADS`, `ADPW` | lo que informa el BIOS sobre el cargador |
| `consumo_medido` | `medido` o `estimado` |

## `%APPDATA%\MonitorTemp\bluetooth_historial.csv` y `bluetooth_ultimo.txt`
- **`bluetooth_historial.csv`:** una fila cada vez que un dispositivo cambia de % o se conecta o desconecta: `fecha_hora;dispositivo;conectado;bateria_pct;fuente`.
- **`bluetooth_ultimo.txt`:** último % conocido de cada dispositivo, para mostrarlo aunque esté apagado.

## Lo que el programa toca en Windows
| Lugar | Qué | Quién lo crea | Cómo se revierte |
|---|---|---|---|
| `C:\Program Files\MonitorTemp\` | programa | instalador | desinstalador |
| Tarea programada `MonitorTemp` | inicio con Windows como administrador | instalador; el menú la activa o desactiva | desinstalador |
| Menú Inicio `Monitor de Temperaturas.lnk` | acceso directo | instalador | desinstalador |
| Servicio y driver `PawnIO` | acceso a MSR, EC y puertos para leer sensores | instalador (winget) | Configuración > Aplicaciones |
| `HKCU\Control Panel\NotifyIconSettings\<id>\IsPromoted` | 1 = ícono siempre visible (sin indicador); 0 = entre los íconos ocultos (con indicador) | programa, al iniciar | Configuración > Barra de tareas |
| Permisos de despertar (`powercfg /devicedisablewake`) | solo con `BlockBtWake` | programa | se devuelven al desmarcar la opción |
| Estado de la radio Bluetooth | se apaga y enciende | programa | se restaura al abrir la tapa o al salir |
| Ventiladores (BIOS) | modo forzado | programa | "Automático"; el BIOS retoma solo en ~2 min |
| `D:\PROYECTOS\repositorios\MonitorTemp\diagnostico\` | capturas del analizador (en otros PC: `%APPDATA%\MonitorTemp\diagnostico`) | menú, solo a pedido | borrar la carpeta |

## Objetos con nombre del sistema
| Nombre | Tipo | Uso |
|---|---|---|
| `Global\MonitorTempOmen` | mutex | una sola instancia del programa |
| `Global\MonitorTempSalir` | evento | el instalador lo activa para que la app se cierre en orden antes de actualizar |
| `Global\MonitorTempSetup` | mutex | una sola copia del instalador |
| `Global\Access_EC` | mutex | candado compartido con LibreHardwareMonitor, HWiNFO, OmenMon y FanControl para no leer el EC al mismo tiempo |
