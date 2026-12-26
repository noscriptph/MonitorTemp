# Monitor de Temperaturas (HP OMEN 15)

**Manual de uso con imágenes: [MANUAL.md](MANUAL.md)** · Documentación técnica: [docs/LEEME.md](docs/LEEME.md)


Ícono en la bandeja de Windows (junto al reloj) que muestra **la temperatura y el componente** al mismo tiempo, rotando entre todos los que tengan sensor:
CPU, GPUi (integrada, si expone sensor), GPUd (dedicada NVIDIA), SSD1, SSD2..., RAM (si tiene sensor), OMEN (sensor del BIOS HP) y zonas ACPI.
El color del ícono indica el nivel: verde < 60 °C, amarillo < 75 °C, naranjo < 85 °C, rojo >= 85 °C.

- **Clic izquierdo:** ventana con todos los sensores y RPM.
- **Clic derecho:** menú con temperaturas (marcar o desmarcar cuáles rotan en el ícono), ventiladores, protección e inicio con Windows.

## Indicador en la barra de tareas

### Leyenda del indicador
```
CPU            [ 62° ] [ 35W ]       ← fila 1: cambia cada 3 s
[↓12MB/s] [🔋78%] [🔋+21W] [⚡~70W]   ← fila 2: siempre igual
```
| Símbolo | Significado |
|---|---|
| `62°` | temperatura en °C. El color depende del peligro para ese tipo de componente. |
| `≈62°` | temperatura aproximada (GPU Intel: es la del chip del CPU, porque no tiene sensor propio) |
| `35W` | consumo del componente |
| ícono torta + `85%` | **uso**: espacio usado del SSD o memoria usada de la RAM |
| ícono ventilador + `3200` | **rpm** del ventilador (fila OMEN) |
| `↓12MB/s` / `↓850KB/s` | velocidad de descarga en **bytes** por segundo |
| `↓98Mbps` / `↓850Kbps` | velocidad de descarga en **bits** por segundo (opción del menú) |
| batería + `78%` | carga de la batería |
| batería + `+21W` / `-38W` | energía que **entra** a la batería / que **sale** de ella (sin cargador = consumo total) |
| rayo + `~55W` | entrada **estimada** desde el cargador = consumo del PC + lo que entra a la batería. El consumo "resto" (pantalla, chipset, RAM…) se aprende midiendo sin cargador. Naranjo si el BIOS dice que el cargador es insuficiente. `—` = sin cargador. |
| `—` | dato no disponible (nunca se muestra un 0 falso) |

**Al pasar el mouse** sobre el indicador aparece esta explicación con los valores actuales.

### Cómo se usa el indicador
- **Los clics pasan a la ventana de abajo:** el indicador nunca impide hacer clic en lo que está detrás.
- **Ctrl + clic izquierdo:** ventana de sensores. **Ctrl + clic derecho:** menú. **Ctrl + arrastrar:** moverlo. **Ctrl + mouse encima:** leyenda.
- **Sin Ctrl:** el menú se abre desde el ícono de MonitorTemp entre los íconos ocultos de la bandeja (^).
- **Ubicación:** queda en un hueco libre de la barra; si no hay espacio, flota justo encima de ella.
- **Transparencia:** Indicador > Transparencia.
- **Mouse encima del indicador flotante (sin Ctrl):** queda casi invisible (10 % visible), para leer lo que hay debajo.
- **3.ª fila (cuando flota):** dispositivos Bluetooth conectados, con nombre y % de batería.

### Menú (clic derecho en el ícono de la bandeja, o Ctrl + clic derecho en el indicador)
Estado · Componentes que rotan · Ventiladores · Tapa cerrada · Alarma · Indicador · Ver sensores · Herramientas · Iniciar con Windows · Salir. Cada opción explica qué hace al dejar el mouse encima.

### Si el PC despierta solo con la tapa cerrada
Se elige qué hacer en **Tapa cerrada > Si despierta solo**: sonar alarma, volver a suspender, hibernar (estas dos sin sonido) o nada, y cuánto esperar antes. La alarma suena en los parlantes del PC, no en audio Bluetooth, al volumen elegido en **Alarma > Volumen**, y después deja el volumen como estaba.

### Colores según el peligro de cada componente
| Componente | Amarillo | Naranjo | Rojo |
|---|---|---|---|
| CPU / GPU integrada (Intel HX, máx. 100 °C) | 70 °C | 85 °C | 95 °C |
| GPU dedicada (RTX laptop, máx. ~87 °C) | 70 °C | 80 °C | 87 °C |
| SSD NVMe (se frena sobre ~70 °C) | 50 °C | 60 °C | 70 °C |
| RAM / placa / ACPI / OMEN | 60 °C | 70 °C | 80 °C |

### Casos cubiertos
- **PC sin batería:** no se reserva espacio para las celdas de batería.
- **Barra de tareas con ocultación automática:** el indicador se oculta junto con la barra.
- **Barra vertical:** una columna, también con íconos.
- **Pantalla completa:** el indicador se oculta. Los paneles de Windows (Inicio, íconos ocultos, búsqueda) no cuentan como pantalla completa.
- **Valores inválidos de Windows al enchufar o desenchufar:** se descartan y se usa el BIOS.
- **Ancho fijo:** se calcula con los textos más largos posibles, nunca con un valor puntual.
- **Sensores congelados** (RAM/placa sin cambio en 10 min): se marcan "(fijo)" y salen de la rotación.
- **Equipos que no son HP:** lo propio de HP se desactiva solo.

## Documentación
Todo lo técnico está en [`docs/`](docs/LEEME.md):
- arquitectura y código archivo por archivo;
- las APIs internas del PC: BIOS HP por WMI, mapa del EC, sensores, APIs de Windows, investigación USB-C;
- tablas ACPI decompiladas;
- historial de versiones y problemas resueltos.

## Cómo obtiene las temperaturas
Igual que LibreHardwareMonitor, FanControl o HWiNFO, y no como el Administrador de tareas:
- **CPU:** lee los registros MSR del procesador. Necesita el driver **PawnIO**, que reemplazó al antiguo WinRing0 que Windows Defender bloquea. El instalador lo agrega con winget (`namazso.PawnIO`).
- **GPU NVIDIA:** NVAPI. **Discos NVMe/SATA:** SMART. Se usa la librería **LibreHardwareMonitorLib 0.9.6** (MPL-2.0).
- **Sensor OMEN:** BIOS de HP por WMI (`root\wmi`, `hpqBIntM`), la misma interfaz que usa OMEN Gaming Hub. Los comandos están documentados por el proyecto OmenMon.

## Ventiladores (BIOS HP)
- Automático (BIOS), Forzar medio (~4000 rpm), Forzar alto (~5000 rpm), Máximo.
- **Refuerzo automático:** pone el ventilador al máximo al llegar a 90 °C (se puede elegir 80, 85, 90 o 95) y vuelve al modo elegido unos 12 °C más abajo.
- El nivel forzado se reenvía cada 10 s, porque el BIOS lo suelta a los ~2 min. Al volver a "Automático", el BIOS retoma el control en ese tiempo.
- Si OMEN Gaming Hub también está controlando los ventiladores, pueden pisarse entre ellos.

## Protección (tapa cerrada / mochila)
- **Apagar Bluetooth al cerrar la tapa o al suspender.** Se vuelve a encender solo al abrir la tapa o al reanudar con la tapa abierta. Así un mouse Bluetooth no despierta el PC en la mochila.
- **Con la tapa cerrada, suspender si supera el límite** (85 °C por defecto, sostenido 20 s; los discos a 75 °C). Antes apaga el Bluetooth. No actúa si hay un monitor externo conectado.
- **Si el PC despierta con la tapa cerrada** y sin monitor externo, vuelve a suspender a los 2 minutos.
- **Hibernar en vez de suspender** (opcional, lo más seguro en la mochila). Si la suspensión falla, intenta hibernar.
- **Impedir que el Bluetooth despierte el PC:** usa `powercfg /devicedisablewake` en los dispositivos Bluetooth. Se revierte al desmarcarlo.
- Registro de eventos: `%APPDATA%\MonitorTemp\registro.log`.

## Instalar, actualizar, desinstalar
Ejecuta **`MonitorTemp-Setup.exe`** (o `INSTALAR.bat`). Muestra la versión instalada y la nueva, y con un botón instala o actualiza:
1. Cierra la app si está abierta (en orden: restaura Bluetooth y ventiladores).
2. Copia el programa a `C:\Program Files\MonitorTemp`, aunque haya archivos en uso.
3. Instala PawnIO, si falta.
4. Crea la tarea programada "MonitorTemp", que inicia con Windows como administrador y sin preguntar. Respeta si estaba desactivada.
5. Agrega el acceso directo en el menú Inicio y el programa en Configuración > Aplicaciones.
6. Vuelve a abrir la app.

La configuración no se toca. Para desinstalar: Configuración > Aplicaciones, o `DESINSTALAR.bat`.

## Compilar
`COMPILAR.bat`: compila el programa en `build\` y el instalador `MonitorTemp-Setup.exe` (.NET Framework 4.8, x64; requiere .NET SDK 8).


## Contenido del repositorio
- `src/`: código fuente completo (C#) y proyecto `MonitorTemp.csproj`. `MonitorTemp.sln` sirve para abrirlo en Visual Studio o VS Code.
- `build/`: programa ya compilado, listo para instalar.
- `icons/`: íconos. `herramientas/` tiene el script en Python que los genera.
- `MonitorTemp-Setup.exe`: instalador y actualizador de un solo archivo. Si la app está abierta, la cierra, la actualiza y la vuelve a abrir.
- `INSTALAR.bat` / `DESINSTALAR.bat`: abren `MonitorTemp-Setup.exe`. `instalar.ps1` / `desinstalar.ps1`: alternativa en PowerShell.
- `instalador/`: código del instalador.
- `docs/`: documentación técnica completa (empieza en `docs/LEEME.md`).
- `diagnostico/`: capturas del analizador USB-C.
- `COMPILAR.bat`: vuelve a compilar desde el código (necesita el .NET SDK 8 o superior: `winget install Microsoft.DotNet.SDK.8`).
