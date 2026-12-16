# Evidencia de Estructuras de Datos — Envíos Express

Este documento corresponde únicamente a los criterios de **Estructura de Datos** de la guía del proyecto integrador. Cada estructura es propia: no se usa `PriorityQueue`, `Stack`, `Dictionary` ni bibliotecas equivalentes para sustituir la implementación solicitada.

| Criterio de la rúbrica | Implementación | Uso visible en el programa |
|---|---|---|
| Cola de prioridad | `Monticulo<T>` es un montículo mínimo con arreglo redimensionable y referencias actualizables. | Los pedidos pendientes se ordenan por urgencia Express y, en empate, por turno FIFO. Se consulta en **Pedidos** y se usa al cargar automáticamente los paquetes de paso. |
| Pila | `Pila<T>` enlazada LIFO. | **Deshacer último cambio** revierte registros, ediciones, despachos y viajes. |
| Tabla hash | `TablaHash<T>` usa FNV-1a, encadenamiento separado y redimensionamiento. | La guía identifica un paquete en promedio en O(1). En **Pedidos**, “Buscar guía” muestra hash, cubeta y claves inspeccionadas. |
| Grafo ponderado | `RedLogistica` almacena una lista de adyacencia enlazada por vértice y tramos con kilómetros. | **Conexiones** visualiza el grafo; **Rutas** muestra cada paso de Dijkstra. Los vértices pueden moverse sin cambiar su identidad. |
| Dijkstra y reconstrucción | `RedLogistica.Dijkstra` usa `Monticulo<T>` con decrease-key y reconstruye el camino desde predecesores. | Se calcula la menor distancia entre centrales y puntos de entrega. Un viaje incorpora el regreso a la central. |
| QuickSort | `Ordenacion.QuickSort` aplica partición de tres vías, pivote mediana de tres y respaldo HeapSort. | El catálogo puede ordenarse por peso, código postal o urgencia. |
| Comparativa empírica | `BancoPruebas` mide QuickSort/MergeSort y Hash/búsqueda secuencial. | **Banco de pruebas** ejecuta 5 muestras con 10 000, 50 000 y 100 000 registros, grafica y exporta CSV o JSON. |

## Recorrido para la demostración

1. En **Pedidos**, registra algunos envíos y muestra que los Express pasan primero en la cola de prioridad.
2. Busca una guía: explica la función hash, la cubeta y el encadenamiento en caso de colisión.
3. Usa **Deshacer último cambio** para evidenciar la pila LIFO.
4. En **Conexiones**, enseña que la red es un grafo ponderado y mueve un nodo para diferenciar la posición gráfica de la estructura lógica.
5. En **Rutas**, selecciona origen y destino para ver la traza de Dijkstra y el camino mínimo.
6. En **Despacho**, deja la selección de paquetes vacía e inicia el viaje: la cola prioriza paquetes que caben y cuya entrega queda sobre el camino; al llegar a cada parada se entregan automáticamente y el vehículo vuelve a la central.
7. En **Banco de pruebas**, ejecuta y exporta los resultados. La gráfica permite comparar el comportamiento observado con O(n log n), O(1) promedio y O(n).

## Pruebas automatizadas

El proyecto `NexusFlow.Pruebas` contiene casos de montículo, pila, hash con colisiones y redimensionamiento, Dijkstra, QuickSort/MergeSort, prioridad, persistencia y viaje automático con regreso. Se ejecuta desde Visual Studio seleccionando el proyecto de pruebas o desde terminal con:

```powershell
dotnet run --project NexusFlow.Pruebas
```

Para generar únicamente la evidencia textual de hash y Dijkstra:

```powershell
dotnet run --project NexusFlow.Pruebas -- --trazas
```
