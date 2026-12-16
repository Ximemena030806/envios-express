# Pruebas y validaciones del sistema

## Responsable

Xochi: gestión de datos, despacho, validación y aseguramiento de calidad.

## Objetivo

Las pruebas verifican que las estructuras de datos y los módulos logísticos funcionen correctamente en casos normales, errores y casos límite.

## Pruebas realizadas

El proyecto incluye 34 pruebas automatizadas aprobadas.

## Estructuras validadas

### Tabla hash

Se verifica que:

- Una guía se pueda insertar y buscar.
- Una guía duplicada sea rechazada.
- Las colisiones se resuelvan mediante encadenamiento separado.
- La tabla crezca y reduzca su capacidad correctamente.
- Una búsqueda inexistente no genere errores.

### Montículo de prioridad

Se verifica que:

- Los paquetes Express tengan prioridad sobre Estándar.
- Los paquetes con la misma urgencia respeten FIFO.
- Se pueda actualizar o retirar una referencia.
- El montículo vacío responda sin fallar.

### Pila de deshacer

Se verifica que:

- El último cambio sea el primero en revertirse.
- Una pila vacía no provoque errores.
- Registro, edición, despacho, entrega y reubicación puedan revertirse cuando corresponda.

### Grafo y Dijkstra

Se verifica que:

- Dijkstra encuentre el camino de menor distancia.
- Una calle cerrada cambie la ruta.
- Un nodo aislado sea inalcanzable.
- Un nodo eliminado retire sus aristas y ajuste índices.
- Los pesos negativos sean rechazados.
- El origen igual al destino tenga distancia cero.

### Pedidos y viajes

Se verifica que:

- La guía automática no se repita.
- La importación de 1,000 paquetes funcione.
- La capacidad del vehículo no se exceda.
- Un viaje entregue paquetes en paradas intermedias.
- El vehículo regrese a su zona de salida.
- La información de viaje se pueda revertir cuando sea válida.

## Validaciones de entrada

El sistema rechaza:

- Guías duplicadas.
- Guías con formato inválido.
- Clientes con menos de dos caracteres.
- Códigos postales que no tengan cinco dígitos.
- Pesos menores o iguales a cero.
- Pesos mayores a la capacidad máxima.
- Origen y destino iguales.
- Nodos inexistentes.
- JSON con campos obligatorios faltantes.
- Urgencias inválidas.
- Paquetes repetidos dentro del mismo archivo JSON.

## Resultado

Las pruebas actuales terminaron con:

```text
Resultado: 34/34 aprobadas.
