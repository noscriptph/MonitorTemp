[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# Problemas encontrados y cómo se resolvieron

Cada problema tiene su síntoma, la causa y la solución. Antes de cambiar algo, conviene revisar esta lista para no repetir un error.

## Compilación
| Síntoma | Causa | Solución |
|---|---|---|
| `UseWindowsForms` no disponible al compilar en Linux | el SDK de Linux no trae WinForms | referencias explícitas a `System.Windows.Forms`, `System.Drawing` y `System.Management` con los reference assemblies de .NET 4.8 |
| `LibreHardwareMonitorLib.dll` no aparecía en `build` | la librería trae sus DLL solo en `runtimes/win-x64` | `<RuntimeIdentifier>win-x64</RuntimeIdentifier>` |

## Sensores
| Síntoma | Causa | Solución |
|---|---|---|
| Los SSD salían como "SSD1" y "SSD2", sin letra | la propiedad con las particiones de DiskInfoToolkit **no es pública**, y la consulta WMI `ASSOCIATORS OF` devolvía "No encontrado" | reflexión con `BindingFlags.NonPublic`, más el respaldo `MSFT_Partition` (número de disco → letra) |
| La RAM mostraba siempre la misma temperatura alta | DDR5 publica sus **umbrales** (Limit, Critical…) como sensores de temperatura | filtro `IsThreshold()` |
| GPU Intel sin temperatura | está dentro del chip del CPU y no tiene sensor propio | se muestra `≈` la temperatura del paquete del CPU, más su uso % y W |
| "Placa 1, Placa 2" sin explicación | son zonas térmicas ACPI genéricas | se nombran "Placa (TZ00)" y salen de la rotación por defecto |
| Sensor de RAM o placa congelado | algunos sensores dejan de actualizarse | si no cambia en 10 min, se marca "(fijo)" y sale de la rotación |

## BIOS HP
| Síntoma | Causa | Solución |
|---|---|---|
| "BIOS HP no disponible: No encontrado": sin ventiladores, sin sensor OMEN, sin cargador ni diagnóstico | se usaba una ruta fija de la instancia WMI (`hpqBIntM.InstanceName='ACPI\PNP0C14\0_0'`) que en este equipo es otra | buscar la instancia con `SELECT * FROM hpqBIntM` y registrar cada paso en el log |
| El ventilador forzado volvía a automático solo | el BIOS suelta el nivel forzado a los ~2 min | reenviar el nivel cada 10 s |

## Batería y cargador
| Síntoma | Causa | Solución |
|---|---|---|
| La celda de carga mostró 6 o más dígitos y agrandó el indicador | al enchufar o desenchufar, Windows entrega `0x80000000`/`0xFFFFFFFF` ("desconocido") en `ChargeRate` | descartar valores fuera de 0–300 W (`SafeMw`), usar mV × mA del BIOS y limitar el texto a 3 dígitos (`W0`) |
| Valores viejos de carga después de desenchufar | la lectura llegaba antes del cambio de estado | `PowerModeChanged` relee al instante y se descarta el valor anterior del BIOS |
| "+21 W" confundía | era la energía que **entra a la batería**, no lo que entrega el cargador | celdas separadas: 🔋 batería y ⚡ entrada estimada |
| No se podía saber el protocolo del cargador USB-C | Windows no expone Power Delivery a las apps (ver `apis/usb-c-power-delivery.md`) | se usan `GSAS` (GADS/ADPW) y los bits PD del EC |
| La entrada estimada del cargador daba menos que lo que entraba a la batería (ej. 13 W con +20 W a la batería) | la estimación tenía tope en `ADPW`, y con el cargador USB-C el BIOS informa 13, que no son watts reales | quitar el tope: entrada = consumo del PC + carga de la batería, con el consumo "resto" aprendido sin cargador |
| La lectura del EC tardaba ~9 min | `Thread.Sleep(1)` duerme ~15 ms en Windows; con 3 esperas × 256 registros se acumulaba | *spin-wait* con un máximo de 20 ms por espera |

## Indicador en la barra de tareas
| Síntoma | Causa | Solución |
|---|---|---|
| Los recuadros eran "extremadamente grandes" (uno por dato) | diseño inicial con tres pastillas separadas | un solo bloque compacto de 2 filas |
| El recuadro se agrandaba y achicaba | el ancho dependía del texto actual | ancho calculado **solo** con plantillas de los textos más largos posibles |
| Seguía apareciendo el ícono de la versión 1 en la bandeja | el ícono de bandeja seguía visible junto al indicador | el ícono se oculta mientras el indicador está activo |
| El indicador desaparecía al abrir los íconos ocultos o el menú Inicio | esos paneles se detectaban como "pantalla completa" | se excluyen los procesos del shell (explorer, ShellExperienceHost, StartMenuExperienceHost, SearchHost, …) y se usa un hook de ventana activa |
| El menú contextual no se cerraba al hacer clic afuera | un menú abierto desde una ventana sin foco no recibe ese aviso | `SetForegroundWindow(menu.Handle)` antes de mostrarlo |
| El indicador tapaba los botones de las ventanas abiertas (quedaban detrás) | se ubicaba siempre pegado a la bandeja; con muchas ventanas abiertas, los botones llegan hasta ahí | `TaskbarLayout`: lee la posición de cada botón con UI Automation y busca un hueco libre |
| Con la barra llena (botones con nombre), el indicador seguía tapando "Este equipo" | no quedaba ningún hueco donde cupiera | si no cabe, flota encima de la barra. Además los clics pasan a través del indicador (Ctrl para usarlo). |
| Al actualizar con la app abierta, fallaba la copia del .exe | el archivo estaba en uso | `MonitorTemp-Setup.exe` cierra la app en orden y, si un archivo sigue en uso, lo renombra y pone el nuevo |
| La batería Bluetooth tardaba hasta 5 min en aparecer y la consulta era pesada | WMI `Win32_PnPEntity.GetDeviceProperties` cada 5 min | SetupAPI directo cada 30 s, más lectura GATT y conexión por WinRT |
| Barra de tareas a un costado | el diseño solo era horizontal | `RenderVertical` (una columna) |
| "↓850K" no decía si eran bits o bytes | unidad abreviada | `KB/s`/`MB/s` (bytes) o `Kbps`/`Mbps` (bits), y leyenda al pasar el mouse |
| "3.2k" en la fila OMEN no decía la unidad | | ícono de ventilador + rpm completas |

## Instalación
| Síntoma | Causa | Solución |
|---|---|---|
| La temperatura del CPU no aparecía | faltaba el driver; WinRing0 está bloqueado por Defender | el instalador instala PawnIO con winget |
| Pedía permiso UAC en cada inicio | el programa necesita administrador | tarea programada con `RunLevel Highest`; el acceso directo usa `schtasks /run` |
