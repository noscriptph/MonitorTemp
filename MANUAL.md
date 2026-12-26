# Manual de uso — Monitor de Temperaturas (MonitorTemp)

Muestra junto al reloj de Windows la temperatura de cada componente, la velocidad de la red, la batería (cuánto entra o sale), lo que entrega el cargador y la batería de los dispositivos Bluetooth. Además protege el notebook cuando va en la mochila.

![Indicador](docs/img/indicador.png)

**Por qué existe:** el notebook despertaba solo dentro de la mochila (un mouse Bluetooth lo despertaba con la tapa cerrada) y se calentaba sin que nadie lo notara. Además, el Administrador de tareas no muestra temperaturas. Esta app resuelve las dos cosas y muestra qué pasa con la energía. Todos los casos en que actúa sola están en [docs/06-comportamiento.md](docs/06-comportamiento.md).

**Contenido**
1. [Instalar, actualizar y desinstalar](#1-instalar-actualizar-y-desinstalar)
2. [El indicador](#2-el-indicador)
3. [Cómo se usa el indicador](#3-cómo-se-usa-el-indicador-mouse-y-teclado)
4. [El menú](#4-el-menú)
5. [Ventana de sensores](#5-ventana-de-sensores)
6. [Protección con la tapa cerrada (mochila)](#6-protección-con-la-tapa-cerrada-mochila)
7. [Alarma](#7-alarma)
8. [Ventiladores](#8-ventiladores)
9. [Registros e historial](#9-registros-e-historial)
10. [Comandos](#10-comandos)
11. [Preguntas frecuentes y problemas](#11-preguntas-frecuentes-y-problemas)

---

## 1. Instalar, actualizar y desinstalar

### Requisitos
- Windows 10 u 11 de 64 bits. .NET Framework 4.8 ya viene con Windows.
- Permiso de administrador: los sensores y el BIOS lo necesitan. Se pide una sola vez, al instalar.
- El driver **PawnIO**, que lee la temperatura del CPU. El instalador lo agrega solo si falta.
- Lo propio de HP (ventiladores, sensor OMEN, datos del cargador y de la batería) funciona en notebooks HP/OMEN. En otros equipos esas opciones no aparecen, y el resto funciona igual.

### Instalar o actualizar
Descarga **`MonitorTemp-Setup.exe`** desde la página **Releases** del repositorio (o compílalo con `COMPILAR.bat`) y ejecútalo. Muestra la versión instalada y la nueva, y ofrece **Instalar**, **Actualizar** o **Reinstalar**.

![Instalador](docs/img/instalador.png)

El instalador hace todo solo:
1. **Si la app está abierta, la cierra en orden** (vuelve a encender el Bluetooth y devuelve los ventiladores al BIOS). Si no responde en 6 s, la cierra a la fuerza.
2. Copia el programa a `C:\Program Files\MonitorTemp`, aunque haya archivos en uso.
3. Instala PawnIO, si falta.
4. Configura el inicio con Windows: una tarea programada que abre la app como administrador sin preguntar. Si habías desactivado "Iniciar con Windows", lo respeta.
5. Crea el acceso directo **Monitor de Temperaturas** en el menú Inicio y registra la app en **Configuración > Aplicaciones**.
6. Vuelve a abrir la app.

Tu configuración no se toca (`%APPDATA%\MonitorTemp`).

### Desinstalar
**Configuración > Aplicaciones > Monitor de Temperaturas > Desinstalar**, o `DESINSTALAR.bat`.
- **Se mantienen** la configuración, los registros y el historial de Bluetooth.
- **Se mantiene** el driver PawnIO, porque lo pueden usar otros programas. Si quieres quitarlo, se hace desde Configuración > Aplicaciones.

---

## 2. El indicador

![Indicador](docs/img/indicador.png)

| Fila | Contenido |
|---|---|
| **1** (rota) | Componente que toca mostrar, **temperatura** y una tercera celda: W de consumo (CPU/GPU), % de espacio usado (SSD), % de memoria usada (RAM) o rpm (ventiladores OMEN). Cambia de componente cada pocos segundos. |
| **2** (fija) | **↓ velocidad de descarga**, **% de batería**, **W que entran (+) o salen (−) de la batería**, y **⚡ entrada estimada desde el cargador**. |
| **3** (cuando flota) | **Dispositivos Bluetooth conectados**, con nombre y % de batería, de a dos. Si hay más, se turnan. |

### Leyenda
Mantén **Ctrl** con el mouse sobre el indicador y aparece una explicación de cada celda con su valor actual.

![Leyenda](docs/img/leyenda.png)

### Unidades
| Se ve | Significa |
|---|---|
| `62°` | grados Celsius. `≈62°` = aproximada: la GPU Intel no tiene sensor propio y se muestra la del CPU. |
| `35W` | watts que consume ese componente |
| `↓12MB/s` / `↓850KB/s` | descarga en **bytes** por segundo, como la muestran las descargas |
| `↓98Mbps` / `↓850Kbps` | descarga en **bits** por segundo, como se mide el plan de internet (se cambia en el menú) |
| batería `78%` | carga del notebook |
| batería `+21W` / `−34W` | W que **entran** a la batería (cargando) o **salen** de ella (consumo del PC sin cargador). Lo mide el chip de la batería. |
| rayo `~55W` | **entrada estimada del cargador** = consumo del PC + carga de la batería |
| ventilador `3200` | rpm |
| torta `85%` | % de uso (espacio del SSD o memoria RAM) |
| `—` | no hay dato (ej. sin cargador, o un dispositivo que no informa batería) |

### Colores
| Componente | Amarillo | Naranjo | Rojo |
|---|---|---|---|
| CPU / GPU integrada | 70 °C | 85 °C | 95 °C |
| GPU dedicada | 70 °C | 80 °C | 87 °C |
| SSD | 50 °C | 60 °C | 70 °C |
| RAM / placa / OMEN | 60 °C | 70 °C | 80 °C |
| Batería (notebook y Bluetooth) | — | 21–29 % | 20 % o menos |

La celda del rayo se pinta naranja si el BIOS informa que el cargador es insuficiente.

### Dónde aparece
- **En un espacio libre de la barra de tareas**, a la izquierda de la bandeja. Nunca tapa los botones de las ventanas abiertas.
- **Si la barra está llena, flota justo encima de ella**, sobre la bandeja. Al flotar se agrega la 3.ª fila (Bluetooth).
- **Con la barra a un costado**, se dibuja en una columna.
- **Se oculta** con juegos o videos a pantalla completa, y cuando la barra está en ocultación automática.

---

## 3. Cómo se usa el indicador (mouse y teclado)

Los **clics atraviesan el indicador**: llegan a la ventana o al botón que está debajo, así nunca estorba. Para usarlo, mantén **Ctrl**:

| Acción | Resultado |
|---|---|
| **Ctrl + clic izquierdo** | abre la ventana de sensores |
| **Ctrl + clic derecho** | abre el menú |
| **Ctrl + arrastrar** | mueve el indicador; la posición queda guardada |
| **Ctrl + mouse encima** | muestra la leyenda |
| **Mouse encima sin Ctrl** (flotando) | se vuelve casi invisible (10 % visible), para leer lo que hay debajo |

Sin Ctrl, el menú también se abre desde el **ícono de MonitorTemp entre los íconos ocultos de la bandeja** (flecha **^** junto al reloj): clic derecho para el menú y clic izquierdo para los sensores.

---

## 4. El menú

![Menú principal](docs/img/menu.png)

Cada opción explica qué hace al dejar el mouse encima.

| Opción | Qué contiene |
|---|---|
| **Estado** | Todos los valores actuales: temperaturas, batería, cargador, dispositivos Bluetooth y red |
| **Componentes que rotan** | Qué componentes se turnan en la fila 1, y cada cuántos segundos |
| **Ventiladores** | Automático / Medio / Alto / Máximo y refuerzo automático por temperatura (solo HP) |
| **Tapa cerrada** | Protección para la mochila (ver sección 6) |
| **Alarma** | Volumen, duración, salida de audio y prueba (ver sección 7) |
| **Indicador** | Tamaño, transparencia, qué filas mostrar, red en bits o bytes, clics que atraviesan, posición |
| **Ver sensores...** | Ventana con todos los datos |
| **Herramientas** | Analizador USB-C y registros |
| **Iniciar con Windows** | Activa o desactiva el inicio automático |
| **Salir** | Cierra la app (deja el Bluetooth y los ventiladores como estaban) |

### Estado
![Menú Estado](docs/img/menu-estado.png)

### Componentes que rotan
![Menú Componentes que rotan](docs/img/menu-componentes-que-rotan.png)

### Ventiladores
![Menú Ventiladores](docs/img/menu-ventiladores.png)

### Tapa cerrada
![Menú Tapa cerrada](docs/img/menu-tapa-cerrada.png)

### Alarma
![Menú Alarma](docs/img/menu-alarma.png)

### Indicador
![Menú Indicador](docs/img/menu-indicador.png)

| Opción | Valores |
|---|---|
| Mostrar indicador | si se apaga, queda solo el ícono de bandeja con la temperatura |
| Tamaño | Pequeño / Mediano / Grande |
| Transparencia | Opaco, 85, 70, 55 o 40 % visible |
| Con el mouse encima | 10, 25 o 50 % visible, o sin cambio (solo cuando flota) |
| Temperatura y W · Red · Batería · Fila Bluetooth | qué partes mostrar |
| Red en bits (Mbps) | Mbps/Kbps en vez de MB/s / KB/s |
| Clics atraviesan | desmarcado: el indicador recibe los clics sin Ctrl |
| Posición automática | deshace la posición elegida arrastrando |

### Herramientas
![Menú Herramientas](docs/img/menu-herramientas.png)

| Opción | Qué hace |
|---|---|
| Analizador USB-C... | Lee el cargador, la batería, el controlador embebido (EC) y las tablas del firmware, y guarda una captura. Muestra una barra de progreso y después los resultados. |
| Registro de eventos | Abre `registro.log` (tapa, suspensión, Bluetooth, alarmas, errores) |
| Registro de energía | Activa o desactiva el CSV de energía cada 10 s |
| Carpeta de registros | Abre `%APPDATA%\MonitorTemp` |

---

## 5. Ventana de sensores

Se abre con **Ctrl + clic izquierdo** en el indicador, clic izquierdo en el ícono de bandeja, o **Ver sensores...** en el menú. Se actualiza cada 2 s.

![Ventana de sensores](docs/img/sensores.png)

| Grupo | Contenido |
|---|---|
| **Temperaturas / Consumo / Uso** | Cada sensor de CPU, GPU, SSD (con su letra de unidad), RAM y placa |
| **Ventiladores** | rpm de CPU y GPU (HP) |
| **Batería** | % de carga, W que entran o salen, voltaje y corriente, capacidad de diseño y actual, salud, ciclos, voltaje de cada celda, fabricante y fecha |
| **Cargador** | conectado sí/no, tipo según el BIOS y entrada estimada |
| **Energía (registro)** | promedio y máximo de la última hora con y sin cargador; avisa si el cargador no alcanzó |
| **Red** | descarga y subida |
| **Bluetooth** | cada dispositivo emparejado: conectado o no, % de batería, de dónde salió el dato y hace cuánto |

---

## 6. Protección con la tapa cerrada (mochila)

Menú **Tapa cerrada**:

![Si despierta solo](docs/img/menu-tapa-cerrada-si-despierta-solo.png)

| Opción | Qué hace |
|---|---|
| **Apagar Bluetooth** | Al cerrar la tapa o suspender, apaga el Bluetooth (así un mouse no despierta el PC). Al abrir la tapa lo vuelve a encender, solo si lo apagó la app. |
| **Suspender sobre X °C** | Con la tapa cerrada y sin monitor externo, si el CPU, la GPU o el SSD superan el límite durante 20 s, apaga el Bluetooth y suspende. |
| **Límite de temperatura** | 70 a 90 °C |
| **Hibernar en vez de suspender** | Para la suspensión por temperatura. Hibernar apaga del todo. |
| **Si despierta solo** | Qué hacer si el PC despierta con la tapa cerrada: **sonar alarma**, **volver a suspender**, **hibernar** (estas dos sin sonido) o **no hacer nada**. |
| **Esperar antes** | 5 s a 2 min desde que despierta. Si abres la tapa en ese tiempo, no se hace nada. |
| **Bluetooth no despierta el PC** | Quita a mouse y teclados Bluetooth el permiso de despertar el PC. Se revierte al desmarcar. |

Con un **monitor externo conectado** (tapa cerrada a propósito) no se suspende ni suena nada.

---

## 7. Alarma

Menú **Alarma**:

![Volumen de la alarma](docs/img/menu-alarma-volumen.png)

| Opción | Valores |
|---|---|
| **Volumen** | 25, 50, 75 o 100 %. Durante la alarma, la salida sube a ese volumen y se quita el silencio; al terminar, **vuelve exactamente a como estaba**. |
| **Duración** | Corta (~0,7 s), Media (~1,4 s) o Larga (~2,8 s) |
| **Solo parlantes del PC** | Suena en los parlantes del notebook aunque haya audífonos o parlantes Bluetooth conectados. Desmarcado: usa la salida predeterminada. |
| **Probar** | Hace sonar la alarma con la configuración actual |

---

## 8. Ventiladores
Solo en notebooks HP/OMEN.

| Modo | Qué hace |
|---|---|
| **Automático** | El BIOS decide (normal) |
| **Medio / Alto** | Fuerza ~4000 / ~5000 rpm. La app lo reenvía cada 10 s, porque el BIOS lo suelta a los ~2 min. |
| **Máximo** | Ventiladores al máximo |
| **Refuerzo a X °C** | En cualquier modo, pasa a máximo al llegar a esa temperatura y vuelve bajo X − 12 °C |

---

## 9. Registros e historial
Todo queda en `%APPDATA%\MonitorTemp` (menú **Herramientas > Carpeta de registros**):

| Archivo | Contenido |
|---|---|
| `config.ini` | Todas las opciones (ver [docs/04-configuracion-y-archivos.md](docs/04-configuracion-y-archivos.md)) |
| `registro.log` | Eventos: inicio, tapa, suspensión, Bluetooth, alarmas, errores |
| `energia\energia_AAAA-MM-DD.csv` | Cada 10 s: batería (V, A, W), consumo de CPU y GPU, consumo del PC, entrada del cargador y temperaturas. Abre directo en Excel. |
| `bluetooth_historial.csv` | Cada cambio de batería o conexión de los dispositivos Bluetooth |
| `bluetooth_ultimo.txt` | Último % conocido de cada dispositivo |

---

## 10. Comandos

### Instalador
| Comando | Qué hace |
|---|---|
| `MonitorTemp-Setup.exe` | Instalar o actualizar (con ventana) |
| `MonitorTemp-Setup.exe /silent` | Instalar o actualizar sin preguntas. Los errores quedan en `%TEMP%\MonitorTemp-Setup.log`. |
| `MonitorTemp-Setup.exe /uninstall` | Desinstalar |
| `MonitorTemp-Setup.exe /uninstall /silent` | Desinstalar sin preguntas |

### Abrir, cerrar y arranque
| Comando | Qué hace |
|---|---|
| `schtasks /run /tn MonitorTemp` | Abrir la app (como administrador, sin preguntar) |
| `schtasks /end /tn MonitorTemp` | Cerrarla |
| `schtasks /change /tn MonitorTemp /disable` | No iniciar con Windows (igual que desmarcar "Iniciar con Windows") |
| `schtasks /change /tn MonitorTemp /enable` | Volver a iniciar con Windows |

### Compilar (desarrollo)
Requiere el .NET SDK 8 o superior: `winget install Microsoft.DotNet.SDK.8`.
| Comando | Qué hace |
|---|---|
| `COMPILAR.bat` | Compila el programa en `build\` y genera `MonitorTemp-Setup.exe` |
| `dotnet publish src\MonitorTemp.csproj -c Release -o build` | Solo el programa |

### Subir a GitHub
El `.gitignore` deja fuera el programa compilado, el instalador y las capturas del analizador.
```
git init
git add .
git commit -m "MonitorTemp 1.13.4"
gh repo create MonitorTemp --private --source . --push
gh release create v1.13.4 MonitorTemp-Setup.exe --title "MonitorTemp 1.13.4" --notes "Ver docs/historial/versiones.md"
```
El último comando publica el instalador en **Releases**, que es desde donde se descarga.

Para las siguientes versiones:
```
git add .
git commit -m "descripción"
git push
gh release create vX.Y.Z MonitorTemp-Setup.exe --title "MonitorTemp X.Y.Z" --notes "cambios"
```

---

## 11. Preguntas frecuentes y problemas

**No veo la temperatura del CPU.** Falta el driver PawnIO. El menú **Estado** lo avisa. Vuelve a ejecutar el instalador o instala PawnIO con `winget install namazso.PawnIO`.

**El indicador no aparece.**
- Revisa que **Indicador > Mostrar indicador** esté marcado.
- Con un juego o video a pantalla completa, o con la barra en ocultación automática, el indicador se oculta a propósito.
- Si moviste el indicador fuera de la pantalla, usa **Indicador > Posición automática**.

**No puedo hacer clic en el indicador.** Es a propósito: los clics lo atraviesan. Mantén **Ctrl**, o desmarca **Indicador > Clics atraviesan**.

**Un dispositivo Bluetooth aparece con `—`.** No informa su batería a Windows. Es el caso de parlantes sin ese dato, audífonos solo de música y algunos mouse que solo informan a la app de su fabricante. Los controles de PlayStation sí se leen.

**La entrada del cargador (⚡) es una estimación.** Windows solo mide la batería, no lo que pasa por el cable. La app suma el consumo de CPU y GPU, el del resto del equipo (lo aprende cuando estás sin cargador) y lo que entra a la batería. Después de unos minutos sin cargador el cálculo queda más preciso.

**¿Por qué un cargador USB-C carga más lento?** El notebook lo detecta como "Power Delivery de baja potencia" y limita la carga. Se ve en **Herramientas > Analizador USB-C**. Detalle técnico en [docs/apis/usb-c-power-delivery.md](docs/apis/usb-c-power-delivery.md).

**La alarma no se oye.** Prueba con **Alarma > Probar**. El registro de eventos anota en qué salida sonó y a qué volumen. Si el notebook no tiene parlantes internos activos, desmarca **Solo parlantes del PC**.

---

Documentación técnica (arquitectura, código y APIs internas del PC): [docs/LEEME.md](docs/LEEME.md).
