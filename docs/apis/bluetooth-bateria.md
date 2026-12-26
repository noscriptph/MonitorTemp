[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# API interna: batería de dispositivos Bluetooth

## De dónde saca Windows el % de batería
| Tipo de dispositivo | Cómo llega el dato a Windows | Dónde lo deja Windows |
|---|---|---|
| Audífonos y parlantes (BT clásico, perfil manos libres HFP) | el dispositivo lo envía con los comandos HFP `AT+IPHONEACCEV` (Apple) o `+BIEV` (HFP 1.7) | propiedad del dispositivo `DEVPKEY_Bluetooth_Battery` |
| Mouse, teclados y controles BLE (Bluetooth Low Energy) | Windows lee el **servicio GATT de batería** (UUID 0x180F, característica 0x2A19) y recibe sus avisos | la misma propiedad |
| Controles PlayStation (DualSense, DualShock 4) | dentro de su reporte HID de entrada; MonitorTemp lo lee con HidSharp | no llega a Windows: lo lee MonitorTemp directo |
| Dispositivos con protocolo propio (algunos Logitech, Razer) | por software del fabricante (HID++ u otros) | Windows **no** lo ve; solo la app del fabricante |

**`DEVPKEY_Bluetooth_Battery` = `{104EA319-6EE2-4701-BD47-8DDBF425BBE5}`, pid 2.** Es un byte de 0 a 100 y es lo mismo que muestra Configuración > Bluetooth y dispositivos. Windows la actualiza solo mientras el dispositivo está conectado. Al desconectarse queda el último valor, o la propiedad desaparece, según el driver.

## Cómo lo lee MonitorTemp (`src/BtDevices.cs`, cada 30 s, en segundo plano)
1. **Dispositivos emparejados y si están conectados:** WinRT `DeviceInformation.CreateWatcher` (observador; con `FindAllAsync` la lista tardaba ~30 s en este equipo) sobre los *puntos de asociación* (AEP) Bluetooth clásico (`{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}`) y BLE (`{bb7bb05e-5972-42b5-94fc-76eaa7084d49}`), filtrando por `System.Devices.Aep.IsPaired = True`. De cada uno se leen `System.Devices.Aep.IsConnected` y `System.Devices.Aep.ContainerId`.
2. **% guardado por Windows:** SetupAPI (`SetupDiGetClassDevs` + `SetupDiGetDevicePropertyW`) sobre los nodos `BTHENUM`, `BTHLE`, `BTHLEDEVICE` y `BTHHFENUM`. Se lee `DEVPKEY_Bluetooth_Battery` y el `ContainerId` (`{8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C}` 2), que une el nodo con su AEP. Es más rápido que WMI: no lanza consultas `Win32_PnPEntity`.
3. **Lectura en tiempo real (solo BLE conectados sin dato de Windows):** `BluetoothLEDevice.FromIdAsync` → `GetGattServicesForUuidAsync(Battery)` → `BatteryLevel.ReadValueAsync(Uncached)`.
4. **Controles PlayStation:** HidSharp abre el control (VID 054C) en modo compartido. Por Bluetooth pide una vez el reporte de función 0x05, para que el control mande el reporte completo (lo mismo que hacen Steam y DS4Windows), y lee la batería:
   - **DualSense:** reporte 0x31, byte 54. Nibble bajo = nivel 0–10; nibble alto = 0 descarga, 1 carga, 2 lleno.
   - **DualShock 4:** reporte 0x11, byte 32.
5. **Historial:** cada cambio de % o de conexión se agrega a `%APPDATA%\MonitorTemp\bluetooth_historial.csv` (`fecha_hora;dispositivo;conectado;bateria_pct;fuente`). El último valor de cada dispositivo se guarda en `bluetooth_ultimo.txt`, para mostrarlo aunque esté apagado.

## Casos límite y lo que está bloqueado
| Caso | Resultado |
|---|---|
| Dispositivo con protocolo propio del fabricante | **sin dato** (`—`). Windows no recibe el %; no hay API pública para leerlo. |
| Audífonos solo con perfil de música (A2DP, sin HFP) | **sin dato**: el % viaja por HFP |
| Mouse/teclado BLE que Windows ya maneja como HID | el servicio HID (0x1812) está **bloqueado** para las apps por Windows, pero el de batería (0x180F) normalmente se puede leer |
| Dispositivo apagado o fuera de alcance | aparece "Desconectado · último valor" en la ventana de sensores. En la 3.ª fila solo salen los conectados. |
| Mismo equipo emparejado como clásico y BLE (ej. audífonos) | se une por `ContainerId` y se muestra una sola vez |
| La lectura GATT tarda o falla | máximo 4 s; se ignora y se usa el último valor |
| Parlante sin informe de batería (ej. RCA) | se muestra con `—` y va al final de la fila |
| % del DualSense | el control informa en pasos de 10 %; se muestra el punto medio del paso (ej. 65 %) |
