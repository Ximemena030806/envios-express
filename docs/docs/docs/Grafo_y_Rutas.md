# Grafo ponderado y rutas óptimas

## Responsable

Ximena: modelado de red logística, rutas y algoritmo de Dijkstra.

## Grafo logístico

La red de Envíos Express se representa mediante un grafo ponderado no dirigido.

- Un nodo representa una central, acopio o domicilio.
- Una arista representa una calle o tramo.
- El peso de una arista representa kilómetros.

El grafo no usa una lista de listas. Los nodos se guardan en un `ArregloDinamico` propio y cada nodo mantiene una cadena enlazada de aristas.

Cada arista contiene:

- Nodo destino.
- Identificador del tramo.
- Referencia a la siguiente arista.

## Algoritmo de Dijkstra

Dijkstra calcula el camino con menor distancia total.

1. El nodo de origen inicia con distancia 0.
2. Los demás nodos inician con distancia infinita.
3. Un montículo selecciona el nodo con menor costo provisional.
4. Se revisan sus calles transitables.
5. Si pasar por una calle mejora el costo de un vecino, se actualizan distancia y predecesor.
6. Al llegar al destino, el camino se reconstruye usando los predecesores.

La ruta elegida no es la que tiene menos nodos, sino la que suma menos kilómetros.

## Calles y aislamiento

Cerrar calle desactiva una sola arista. La calle conserva su peso y sus nodos, pero Dijkstra la ignora.

Aislar vértice desactiva temporalmente todas las calles conectadas a un nodo. El nodo continúa existiendo, pero no se puede entrar ni salir de él.

Reabrir calle o quitar aislamiento permite que las conexiones vuelvan a utilizarse.

## Visualización

El mapa muestra:

- Nodos de la red.
- Pesos de calles en kilómetros.
- Ruta calculada en color verde.
- Calles cerradas con línea punteada.
- Nodo seleccionado con su nombre, tipo y conexiones.

Los nodos se pueden arrastrar con el mouse. Esto solo cambia su posición visual y no modifica rutas, pesos, paquetes ni conexiones.
