# Monitor de Temperaturas (MonitorTemp)

App para Windows que muestra junto al reloj la temperatura de cada componente, la red, la batería, lo que entrega el cargador y la batería de los dispositivos Bluetooth. Además protege el notebook cuando va en la mochila.

![Indicador](docs/img/indicador.png)

**[Manual de uso con imágenes](MANUAL.md)** · **[Comportamiento en cada situación](docs/06-comportamiento.md)** · **[Documentación técnica](docs/LEEME.md)**

## Por qué existe
- **El notebook despertaba solo dentro de la mochila.** Un mouse Bluetooth lo despertaba con la tapa cerrada y se calentaba sin ventilación. La app apaga el Bluetooth al cerrar la tapa. Si el PC despierta solo, suena una alarma o lo vuelve a suspender o hibernar. Si se calienta con la tapa cerrada, lo suspende.
- **El Administrador de tareas no muestra temperaturas.** Se quería verlas siempre, con colores según el peligro de cada componente y legibles en una pantalla antirreflejo.
- **Saber qué pasa con la energía:** cuánto entra o sale de la batería y cuánto entrega realmente un cargador (por ejemplo uno USB-C de otra marca).
- **Controlar los ventiladores del OMEN** sin OMEN Gaming Hub.

## Qué hace
| Función | Detalle |
|---|---|
| **Indicador junto al reloj** | Temperatura y consumo (CPU, GPU Intel y NVIDIA, cada SSD con su letra, RAM, OMEN); velocidad de descarga; % y W de la batería; entrada del cargador; batería de los dispositivos Bluetooth. Colores según el peligro. |
| **No estorba** | Ocupa un hueco libre de la barra o flota encima si no hay espacio. Los clics lo atraviesan (Ctrl para usarlo) y con el mouse encima se vuelve casi invisible. |
| **Protección con la tapa cerrada** | Apaga el Bluetooth. Si despierta solo: alarma, suspender o hibernar. Suspende por sobretemperatura. Nada de esto actúa con un monitor externo conectado. |
| **Alarma** | En los parlantes del PC aunque haya audio Bluetooth, al volumen elegido; después restaura el volumen anterior |
| **Ventiladores (HP)** | Automático, medio, alto, máximo y refuerzo automático por temperatura |
| **Energía** | Registro CSV cada 10 s y analizador del cargador USB-C / Power Delivery |
| **Bluetooth** | % de batería en tiempo real (incluye controles PlayStation) e historial |
| **Instalador** | Un solo `.exe`: instala o actualiza aunque la app esté abierta |

## Instalar
Descarga **`MonitorTemp-Setup.exe`** desde [Releases](https://github.com/noscriptph/MonitorTemp/releases/latest), ejecútalo y presiona **Instalar** o **Actualizar**. Requiere Windows 10/11 de 64 bits y permiso de administrador (se pide una vez). Detalles en el [manual](MANUAL.md#1-instalar-actualizar-y-desinstalar).

Desde el código: `COMPILAR.bat` genera `MonitorTemp-Setup.exe` en la carpeta del proyecto.

## Uso rápido
| Acción | Resultado |
|---|---|
| Ctrl + clic izquierdo en el indicador | Ventana con todos los sensores |
| Ctrl + clic derecho en el indicador | Menú (también con clic derecho en el ícono de la bandeja, flecha ^) |
| Ctrl + arrastrar | Mover el indicador |
| Ctrl + mouse encima | Leyenda de cada celda |

## Compilar
`COMPILAR.bat` compila el programa en `build\` y genera `MonitorTemp-Setup.exe`. Requiere el .NET SDK 8 (`winget install Microsoft.DotNet.SDK.8`). El programa usa .NET Framework 4.8, x64.

## Contenido del repositorio
| Ruta | Contenido |
|---|---|
| `src/` | Código fuente (C#) |
| `instalador/` | Código del instalador |
| `MANUAL.md` | Manual de uso con imágenes |
| `docs/` | Arquitectura, código, comportamiento, configuración, APIs internas del PC (BIOS HP, EC, sensores, Windows, Bluetooth, USB-C), tablas ACPI e historial |
| `icons/`, `herramientas/` | Ícono y el script que lo genera |
| `COMPILAR.bat`, `INSTALAR.bat`, `DESINSTALAR.bat` | Compilar; instalar y desinstalar con el `MonitorTemp-Setup.exe` compilado |

No se suben al repositorio el programa compilado (`build/`), el instalador (va en Releases) ni las capturas del analizador (`diagnostico/`, tienen datos del equipo): ver `.gitignore`.

## Créditos técnicos
- [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0): sensores.
- [PawnIO](https://pawnio.eu): driver de acceso al hardware.
- OmenMon y el driver `hp-wmi` de Linux: información de la interfaz WMI del BIOS HP.

## Licencia

Este proyecto se distribuye bajo la licencia MIT. Consulta [`LICENSE`](LICENSE).
