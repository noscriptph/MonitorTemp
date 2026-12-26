[← Índice de la documentación](../LEEME.md) · [Manual de uso](../../MANUAL.md)

# Historial de versiones

La más nueva primero. La leyenda vigente del indicador está en el README principal.

## Versión 1.13.4
- Se quitó la herramienta "Capturas para el manual"; ya cumplió su función: las imágenes quedaron en `docs/img`.

## Versión 1.13.3
- La imagen de la leyenda para el manual se dibuja con el mismo texto de la ayuda emergente (la ventana de ayuda de Windows no se podía capturar).
- La leyenda indica los atajos con Ctrl.

## Versión 1.13.2
- **Bluetooth:** la lista de dispositivos llega por un observador de Windows (`DeviceWatcher`). Aparecen apenas abre la app (antes ~30 s), y las conexiones y desconexiones se ven al instante.
- **Capturas para el manual sin fondo:** el indicador se guarda desde su propio dibujo con transparencia; los menús y la leyenda, cada ventana recortada sobre fondo transparente; las ventanas, sin el borde invisible.

## Versión 1.13.1
- **Herramientas > Capturas para el manual:** la app fotografía su indicador, la leyenda, cada menú, la ventana de sensores y el instalador, y guarda PNG en `docs\\img`. El número de serie y la etiqueta CT de la batería se ocultan.
- Corregido: error al cerrar (el temporizador del indicador seguía corriendo con la ventana ya cerrada).

## Versión 1.13
- **Alarma:**
  - suena en los **parlantes del PC** aunque haya audio Bluetooth conectado;
  - volumen configurable (25–100 %);
  - **restaura** el volumen y el silencio que había;
  - duración configurable.
- **Si despierta solo con la tapa cerrada:** se elige entre sonar alarma, volver a suspender, hibernar (estas dos sin sonido) o nada, y el tiempo de espera (5 s a 2 min). Reemplaza la opción anterior "volver a suspender a los 2 min".
- **Menú contextual angosto:** textos cortos, agrupados en Estado, Componentes que rotan, Ventiladores, Tapa cerrada, Alarma, Indicador y Herramientas. Las explicaciones pasan a la ayuda emergente de cada opción.

## Versión 1.12
- **Alarma corta** (~1,3 s, pitidos agudos) si el PC despierta solo con la tapa cerrada y sin monitor externo. Revisa a los 4 s, para no sonar cuando el usuario abre la tapa. Suena con el volumen de Windows. Menú Protección: activar o desactivar, y **Probar alarma**.

## Versión 1.11.2
- La batería (del notebook y de los dispositivos Bluetooth) se pone **roja al llegar a 20 %**; naranja de 21 a 29 %.

## Versión 1.11.1
- Los dispositivos Bluetooth aparecen apenas abre la app. Antes tardaba ~30 s: ahora primero se publica la conexión y el % de Windows, y después las lecturas lentas, cada una con un tiempo máximo.
- **Batería de controles PlayStation (DualSense, DualSense Edge, DualShock 4):** Windows no la conoce; se lee del reporte HID del control con HidSharp.
- En la 3.ª fila van primero los dispositivos que informan batería.

## Versión 1.11
- **3.ª fila con los dispositivos Bluetooth conectados:** nombre y % de batería, de a dos; si hay más, se turnan. Aparece cuando el indicador flota sobre la barra o fue movido, porque dentro de la barra no hay alto para 3 filas. Si el nombre no cabe, se recorta con "…".
- **Lectura de Bluetooth nueva (`BtDevices.cs`), cada 30 s:**
  - conexión por WinRT;
  - % guardado por Windows con SetupAPI, más rápido que WMI;
  - lectura GATT en tiempo real para BLE;
  - historial en `bluetooth_historial.csv`;
  - último valor recordado aunque el dispositivo se apague.
- **Con el mouse encima del indicador flotante (sin Ctrl)** queda casi invisible (10 % visible, configurable), para leer lo que hay debajo.
- **Instalador nuevo `MonitorTemp-Setup.exe`** (un solo archivo):
  - instala, actualiza, reinstala o desinstala;
  - cierra la app en orden aunque esté abierta (evento `Global\MonitorTempSalir`) y reemplaza archivos en uso;
  - mantiene la configuración y el estado de "Iniciar con Windows";
  - registra el programa en Configuración > Aplicaciones.

## Versión 1.10
- **Si no hay espacio en la barra, el indicador flota justo encima**, alineado sobre la bandeja, y nunca tapa los botones de las ventanas.
- **Los clics pasan a las ventanas de abajo.** Para usar el indicador, mantén **Ctrl**: Ctrl + arrastrar lo mueve, Ctrl + clic derecho abre el menú, Ctrl + clic izquierdo abre los sensores y Ctrl + mouse encima muestra la leyenda.
- **Posición elegida arrastrando:** se guarda, y "Volver a la posición automática" la deshace.
- **Transparencia configurable:** 100, 85, 70, 55 o 40 %.
- **Ícono en la bandeja siempre presente:** con el indicador activo queda entre los íconos ocultos (^). Desde ahí se abre el menú sin usar Ctrl.

## Versión 1.9.2
- **El indicador ya no tapa los botones de las ventanas abiertas.** Lee con UI Automation dónde están los botones de la barra de tareas (Inicio, búsqueda, widgets, aplicaciones). Si al lado de la bandeja no hay espacio, se mueve al hueco libre más cercano donde quepa. Se reubica solo al abrir o cerrar ventanas.

## Versión 1.9.1
- **Fuente de la batería:** el W de carga y descarga (celda 🔋 del indicador, ventana de sensores, entrada del cargador y registro) ahora sale del **BIOS HP** (mV × mA medidos en la batería, valor neto). Windows (`BatteryStatus`) solo se usa en equipos sin BIOS HP. El registro sigue guardando el valor de Windows en su propia columna, para comparar.

## Versión 1.9
- **Registro de energía** (`%APPDATA%\MonitorTemp\energia\energia_AAAA-MM-DD.csv`, cada 10 s). Columnas: cargador, % batería, V, A y W de la batería (BIOS y Windows), W de CPU y GPU, consumo "resto", consumo del PC, entrada del cargador, temperaturas de CPU, GPU y batería, y GADS/ADPW. Usa `;` y coma decimal, así abre directo en Excel en español.
- **Corrección de la entrada estimada del cargador:** se calculaba con un tope en `ADPW`. Con el Xiaomi el BIOS informa ADPW = 13, así que la estimación quedaba en 13 W aunque entraran 20 W solo a la batería. Ahora: entrada = consumo del PC + carga de la batería, sin tope.
- El consumo "resto" ya no es fijo (12 W): se aprende midiendo sin cargador.
- La ventana de sensores tiene un grupo nuevo, **Energía (registro)**: promedio y máximo de la última hora con y sin cargador, y aviso si el cargador no alcanzó.
- Menú: activar o desactivar el registro, y abrir su carpeta.

## Versión 1.8
- La red siempre muestra su unidad: `↓12MB/s` (bytes) o `↓98Mbps` (bits).
- Íconos en las celdas: batería, rayo (entrada), ventilador (rpm), torta (% de uso).
- `—` cuando no hay dato, en vez de un 0 falso.
- Leyenda al pasar el mouse sobre el indicador.
- PC sin batería, barra con ocultación automática y barra vertical con íconos.
- Documentación completa en `docs/`.

## Versión 1.7.3
- **Red con unidad explícita:** en bytes/s `↓850KB` y `↓12MB`; en bits/s (opción del menú) `↓850Kbps` y `↓98Mbps`.

## Versión 1.7.2
- **Valores inválidos de Windows:** al enchufar o desenchufar, la "velocidad de carga" de Windows a veces entrega un número gigante que significa "desconocido". Ahora se descarta todo lo que esté fuera de 0–300 W y se usa el voltaje × corriente medido por el BIOS. Ningún valor de W pasa de 3 dígitos.
- **Ancho del indicador:** se calcula solo con los textos más largos permitidos, nunca con un valor puntual, así que una lectura rara ya no puede agrandarlo.

## Versión 1.7.1
- **Tercera celda de la fila 1 según el componente:** SSD → % de espacio usado · RAM → % de memoria usada · OMEN → velocidad del ventilador (k rpm) · CPU y GPU → W.
- **RAM:** antes mostraba el *límite* de temperatura del módulo. Ahora se descartan los umbrales (Limit, Critical, Warning, High, Low) y se muestra la temperatura actual.
- **GPU Intel:** muestra **≈ la temperatura del chip del CPU**, donde está integrada, porque no tiene sensor propio. Va marcada con "≈".
- **Cambios de estado:** al enchufar o desenchufar el cargador se vuelven a leer la batería y el cargador al instante, y se descartan los valores viejos. El ancho del indicador solo crece, así que nunca salta por un cambio de estado.

## Versión 1.7
**Ventana de sensores ordenada por grupos** (clic izquierdo en el indicador):
- **Temperaturas:** CPU, GPU, OMEN, SSD, RAM y placa.
- **Consumo (W):** CPU por partes, GPU.
- **Uso (%):** CPU, GPU, RAM, espacio en disco.
- **Ventiladores:** rpm de CPU y GPU según el BIOS HP, y el modo activo.
- **Batería** (datos completos del BIOS HP, método `GBTI`):
  - capacidad de diseño y actual, en mAh y Wh, con salud y desgaste
  - carga restante y ciclos
  - voltaje × corriente
  - voltaje de diseño y temperatura
  - **voltaje de cada celda**, con la diferencia entre ellas
  - error del medidor y palabra de estado
  - número de serie, fabricante, etiqueta CT, chip medidor, química y fecha de fabricación
- **Cargador:** si está conectado, tipo y estado, potencia del adaptador y entrada estimada.
- **Red:** descarga y subida.
- **Bluetooth:** batería de cada dispositivo.
- **Estado de sensores:** a qué hora cambió por última vez la RAM y la placa.

## Versión 1.6.4
- **Analizador de carga USB-C / Power Delivery** (clic derecho): abre una ventana con una barra de progreso que muestra cada paso (BIOS, batería, UCSI, los 256 registros del EC, tablas ACPI). Al terminar presenta una tabla con el tipo y estado del cargador, la potencia del adaptador, los indicadores PD del EC, el ID del adaptador, el voltaje × corriente de la batería y lo que entra a la batería. La etiqueta de la captura (original, USB-C o batería) se detecta sola. La captura completa queda en `diagnostico\`.

## Versión 1.6.3
La fila 2 del indicador ahora tiene 4 celdas:

| Celda | Qué es |
|---|---|
| `↓12M` | descarga de red (formato corto) |
| `46%` | carga de la batería |
| 🔋 `+21W` / `-38W` | **energía que entra (+) o sale (−) de la batería**, medida por el chip de la batería. Sin cargador, el valor negativo es el consumo total del equipo. |
| ⚡ `~70W` | **entrada estimada desde el cargador**: carga de la batería + CPU + GPU + ~12 W del resto (pantalla, chipset, RAM, SSD, Wi-Fi), con tope en la potencia del adaptador. Lleva "~" porque Windows no mide la entrada real. |

En la fila 1, el nombre del componente ocupa dos columnas. Así, la temperatura queda sobre la batería y los W del componente sobre la entrada.

## Versión 1.6.2
- **Potencia del cargador:** se lee `ADPW` (watts del adaptador) con el método `GSAS` del firmware (Cmd 1, tipo 0x0F, byte 3). El código de estado 5 corresponde al cargador USB-C. Se muestra en el menú, en la ventana de sensores y en el indicador cuando está conectado sin cargar. El mapa completo del EC está en `docs/apis/ec-embedded-controller.md`.
- La lectura del EC del diagnóstico ahora es rápida: espera activa de máx. 20 ms por paso, en vez de pausas de 15 ms.

## Versión 1.6.1
- **Corrección:** la conexión con el BIOS HP buscaba un nombre de instancia fijo que en este equipo no existe. Por eso no funcionaban los ventiladores, el sensor OMEN, el estado del cargador ni el diagnóstico. Ahora busca la instancia real y registra cada paso.
- **Letras de disco:** ahora se leen con `MSFT_Partition`, que da el número de disco y la letra directo.

## Versión 1.6
- **Cargador:** se muestra el estado que informa el BIOS HP (comando 0x0F, documentado por OmenMon y por el parche hp-wmi para OMEN con firmware Insyde): suficiente, **insuficiente** (en el indicador aparece `AC!` en naranjo), en batería o falla. También el voltaje × corriente real de la batería medido por el BIOS (comando 7).
- **Contrato USB-C PD:** Windows no lo expone a los programas. El EC del OMEN sí lo guarda, pero HP no documenta en qué registro. El menú **"Diagnóstico del cargador"** guarda en `diagnostico\` una captura con las tablas ACPI (DSDT), los 256 registros del EC (solo lectura, vía PawnIO, con el candado `Global\Access_EC`) y los datos del BIOS. Al comparar capturas con el cargador original, con uno USB-C y sin cargador, aparecen los registros del contrato PD, y después se muestran en vivo.
- **Menú:** ahora se cierra al hacer clic afuera.
- **RAM y placa:** si el sensor no cambia en 10 min, se marca "(fijo)" y sale de la rotación.
- **Barra de tareas vertical** (a la izquierda o derecha): el indicador se dibuja en una sola columna, sobre la bandeja.
- **Otros PC:** lo propio de HP solo se activa si el BIOS HP responde. Sin batería, se muestra solo la red. En otros PC el diagnóstico se guarda en `%APPDATA%\MonitorTemp\diagnostico`.

**Colores según el peligro de cada tipo de componente** (verde, amarillo, naranjo, rojo):

| Componente | Amarillo | Naranjo | Rojo |
|---|---|---|---|
| CPU / GPU integrada (Intel HX, máx. 100 °C) | 70 °C | 85 °C | 95 °C |
| GPU dedicada (RTX laptop, máx. ~87 °C) | 70 °C | 80 °C | 87 °C |
| SSD NVMe (se frena sobre ~70 °C) | 50 °C | 60 °C | 70 °C |
| RAM / placa / ACPI / OMEN | 60 °C | 70 °C | 80 °C |

**Nombres de los sensores:**
- **SSD C:, SSD D:**: cada disco con sus letras de Windows. Se toman de las particiones que informa la librería de discos (DiskInfoToolkit). Si no las trae, se buscan por el número de disco físico en WMI.
- **Ancho fijo (v1.4):** el recuadro se calcula con el texto más largo posible, así no cambia de tamaño. Mientras el indicador está activo, el ícono cuadrado de la bandeja se oculta.
- **Placa (TZ00), Placa (TZ01)… (ACPI):** zonas térmicas genéricas que el BIOS de la placa informa a Windows, de la zona del chasis o del chipset. Son poco precisas, por eso no entran en la rotación del indicador. Se pueden activar marcándolas en el menú.
- **Orden (v1.3):** CPU → GPU Intel → GPU NVIDIA → OMEN → SSD por letra → RAM → placa, en el indicador, el menú y la ventana de sensores.
- **OMEN:** sensor del BIOS HP, que es el que mueve los ventiladores.
- **Cargador:** Windows no informa cuántos watts entrega el cargador. Se muestra un mínimo estimado: carga de la batería + CPU + GPU, sin contar pantalla, disco ni el resto.

## Versiones 1.0 a 1.5
- 1.0: ícono de bandeja con temperatura y componente rotando; ventiladores; protección con la tapa cerrada.
- 1.1–1.2: indicador ancho sobre la barra de tareas, colores por peligro, red, batería, letras de los SSD.
- 1.3: orden fijo de componentes; GPU Intel.
- 1.4: ancho fijo; se oculta el ícono de la versión 1.
- 1.5: tabla fija de 2 filas × 3 columnas con barras de capacidad.
