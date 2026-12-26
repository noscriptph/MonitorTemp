[← Índice de la documentación](LEEME.md) · [Manual de uso](../MANUAL.md)

# Comportamiento completo: qué hace la app en cada situación

Este documento reúne **todos los casos** en que MonitorTemp actúa solo, con las condiciones exactas. Las opciones se cambian en el menú; sus nombres en `config.ini` están en [04-configuracion-y-archivos.md](04-configuracion-y-archivos.md).

## Por qué existe la app
1. **El notebook despertaba solo dentro de la mochila.** Un mouse Bluetooth, al moverse, despertaba el PC con la tapa cerrada. En un espacio cerrado y sin ventilación, el equipo se calentaba sin que nadie lo notara. La app apaga el Bluetooth al cerrar la tapa y, si el PC despierta solo, suena una alarma o lo vuelve a suspender o hibernar. Si se calienta con la tapa cerrada, lo suspende.
2. **El Administrador de tareas no muestra temperaturas.** Se quería ver siempre, junto al reloj, la temperatura de cada componente (CPU, GPU integrada y dedicada, cada SSD con su letra, RAM), con colores según el peligro, y de un vistazo en una pantalla antirreflejo.
3. **Saber qué pasa con la energía:** cuánto entra o sale de la batería, cuánto entrega realmente el cargador (sobre todo con cargadores USB-C de otras marcas) y la batería de los dispositivos Bluetooth.
4. **Controlar los ventiladores del OMEN** sin depender de OMEN Gaming Hub.

## Tapa, suspensión y Bluetooth
| Situación | Condición | Qué hace |
|---|---|---|
| Se cierra la tapa | "Apagar Bluetooth" activo | Apaga el Bluetooth y anota que lo apagó la app |
| El PC entra en suspensión (cualquier motivo) | "Apagar Bluetooth" activo | Apaga el Bluetooth antes de suspender |
| Se abre la tapa | — | Vuelve a encender el Bluetooth **solo si lo apagó la app**. Si el usuario lo tenía apagado, lo deja apagado. Cancela cualquier acción pendiente por "despertó solo". |
| El PC reanuda con la tapa abierta | — | A los 3 s vuelve a encender el Bluetooth, si lo apagó la app |
| El PC reanuda con la tapa cerrada | — | Lo marca como "despertó solo" (ver la tabla siguiente) |
| Al salir de la app o al actualizarla | — | Vuelve a encender el Bluetooth si lo apagó la app y quita el modo ventilador máximo si lo puso la app |
| "Bluetooth no despierta el PC" activo | — | Quita a los dispositivos Bluetooth el permiso de despertar el PC (`powercfg /devicedisablewake`). Al desmarcar, se lo devuelve a los mismos. |

## Si el PC despierta solo con la tapa cerrada
Se evalúa cada 2 s, **una vez por cada despertar**.

| Condición | Resultado |
|---|---|
| La tapa sigue cerrada, **no** hay monitor externo y pasó el tiempo "Esperar antes" (5 s a 2 min; mínimo real 4 s) | Se hace la acción elegida |
| Se abre la tapa antes de que pase ese tiempo | **No se hace nada** (lo despertó el usuario) |
| Hay un monitor externo activo | **No se hace nada** (uso con tapa cerrada a propósito) |

| Acción elegida | Qué pasa | ¿Suena? |
|---|---|---|
| **Sonar alarma** (por defecto) | Alarma corta en los parlantes del PC | Sí |
| **Volver a suspender** | Apaga el Bluetooth y suspende. Si la suspensión falla, hiberna. | No |
| **Hibernar** | Apaga el Bluetooth e hiberna | No |
| **No hacer nada** | — | No |

Los 4 s mínimos existen porque, cuando el usuario despierta el PC abriendo la tapa, Windows avisa "tapa abierta" un poco después de avisar "reanudado".

## Sobretemperatura con la tapa cerrada
| Condición (todas) | Resultado |
|---|---|
| Tapa cerrada, sin monitor externo, opción "Suspender sobre X °C" activa | — |
| CPU, GPU u OMEN ≥ límite (85 °C por defecto) **o** algún SSD ≥ 75 °C | — |
| Durante 20 s seguidos | Apaga el Bluetooth y **suspende**, o **hiberna** si "Hibernar en vez de suspender" está activo. Si la suspensión falla, hiberna. |

Si la temperatura baja antes de los 20 s, el contador vuelve a cero.

## Alarma
| Aspecto | Comportamiento |
|---|---|
| Cuándo suena | Solo en el caso "despertó solo con la tapa cerrada" con la acción "Sonar alarma", o con **Alarma > Probar** |
| Sonido | Grupos de 3 pitidos agudos (2000/2600/2000 Hz). Corta = 1 grupo (~0,7 s), Media = 2 (~1,4 s), Larga = 4 (~2,8 s). |
| Dónde suena | Con "Solo parlantes del PC" (por defecto) busca en este orden: 1) parlante interno del PC; 2) cualquier salida interna; 3) cualquier salida que no sea Bluetooth; 4) la predeterminada. Así suena en el notebook aunque haya audífonos o parlantes Bluetooth conectados o como salida predeterminada. |
| Volumen | Sube la salida elegida al volumen de la alarma (25–100 %) y le quita el silencio |
| Después | **Restaura exactamente** el volumen y el silencio que tenía esa salida |
| Si ya está sonando | No se superpone una segunda alarma |
| Registro | `registro.log` anota en qué salida sonó y a qué volumen, o el error si no pudo |
| Si hay audífonos con cable | El parlante interno y el conector de audífonos suelen ser la misma salida en Windows: en ese caso suena en los audífonos |

## Ventiladores (HP/OMEN)
| Situación | Comportamiento |
|---|---|
| Modo Automático | La app no envía nada: decide el BIOS |
| Modo Medio / Alto | Envía el nivel cada 10 s (el BIOS lo suelta a los ~2 min si no se reenvía) |
| Modo Máximo | Activa el máximo y lo reafirma cada 30 s |
| Refuerzo automático activo | Si CPU, GPU u OMEN llega al umbral (90 °C por defecto), pasa a Máximo. Vuelve al modo elegido cuando baja 12 °C por debajo del umbral. Queda anotado en el registro. |
| Al salir o actualizar | Quita el Máximo si lo había puesto la app |
| Al reanudar | Vuelve a enviar el modo elegido |

## Indicador
| Situación | Comportamiento |
|---|---|
| Hay un hueco libre en la barra | Se ubica pegado a la bandeja, o en el hueco libre más cercano. Nunca tapa botones de ventanas. |
| La barra está llena | Flota justo encima de la barra, sobre la bandeja, y agrega la 3.ª fila (Bluetooth) |
| El usuario lo movió (Ctrl + arrastrar) | Queda donde lo dejó, siempre dentro de una pantalla, hasta "Posición automática" |
| Se abre o cierra una ventana | Vuelve a calcular la ubicación en menos de medio segundo |
| App a pantalla completa (juego, video) | Se oculta. Los paneles de Windows (Inicio, búsqueda, íconos ocultos) no cuentan. |
| Barra en ocultación automática | Se oculta junto con la barra |
| Barra a un costado | Se dibuja en una columna |
| Mouse encima, flotando, sin Ctrl | Queda casi invisible (10 % visible, configurable) para leer lo de abajo |
| Clics sobre el indicador | Pasan a la ventana de abajo, salvo con Ctrl presionado |
| Ancho | Fijo: se calcula con los textos más largos posibles y nunca cambia con los valores |
| Dato no disponible | Muestra `—`, nunca un 0 falso |
| Nombres largos (Bluetooth) | Se recortan con "…" y el % siempre queda visible |
| Más de 2 dispositivos Bluetooth | Se turnan de a 2; primero los que informan batería |
| PC sin batería | No reserva espacio para la batería |

## Batería y cargador
| Situación | Comportamiento |
|---|---|
| W de la batería | Del BIOS HP: voltaje × corriente medidos en la batería (valor neto: + entra, − sale). En otros equipos, de Windows. |
| Windows entrega valores inválidos al enchufar o desenchufar | Se descartan (fuera de 0–300 W) y se usa el BIOS |
| Se enchufa o desenchufa el cargador | Se vuelve a leer todo al instante, sin esperar el ciclo |
| Entrada del cargador | Consumo del PC + W neto de la batería. Sin cargador el consumo se **mide**; con cargador se **estima** (CPU + GPU + "resto" aprendido sin cargador). |
| El cargador no alcanza (la batería se descarga enchufada) | El W de la batería sale negativo, la entrada lo descuenta y la ventana de sensores lo avisa |
| Batería ≤ 20 % | Celda roja (21–29 %: naranja) |

## Bluetooth (dispositivos)
| Situación | Comportamiento |
|---|---|
| Dispositivo conectado o desconectado | Se ve al instante (observador de Windows) |
| % de batería | El que guarda Windows (igual que Configuración > Bluetooth). En BLE conectados sin dato, lectura directa del dispositivo; en controles PlayStation, lectura de su reporte HID. Se revisa cada 30 s. |
| Dispositivo sin informe de batería | `—` |
| Dispositivo apagado | En la ventana de sensores aparece "Desconectado · último valor", con hace cuánto |
| Historial | Cada cambio de % o de conexión queda en `bluetooth_historial.csv` |

## Sensores
| Situación | Comportamiento |
|---|---|
| Falta el driver PawnIO | El CPU no entrega temperatura; el menú Estado lo avisa |
| Sensor sin cambios en 10 min (RAM, placa) | Se marca "(fijo)" y sale de la rotación |
| La RAM publica sus umbrales como sensores | Se ignoran: solo se muestra la temperatura real |
| GPU Intel sin sensor | Muestra `≈` la temperatura del paquete del CPU |
| Equipo que no es HP | Las funciones HP (ventiladores, sensor OMEN, cargador, batería del BIOS) se desactivan solas |

## Instalación y actualización
| Situación | Comportamiento |
|---|---|
| Se actualiza con la app abierta | El instalador pide un cierre ordenado (restaura Bluetooth y ventiladores). Si no responde en 6 s, la termina. |
| Un archivo sigue en uso | Se renombra (`*.old-N`) y se pone el nuevo; los antiguos se borran en la próxima instalación |
| "Iniciar con Windows" estaba desactivado | Se mantiene desactivado |
| Configuración del usuario | No se toca |
| Al terminar | Vuelve a abrir la app |
