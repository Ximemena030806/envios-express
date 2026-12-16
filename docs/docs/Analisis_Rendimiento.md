# Análisis del banco de rendimiento

## Responsable

Ximena: ruteo, análisis de algoritmos y rendimiento.

## Objetivo

El banco de rendimiento compara el comportamiento práctico de los algoritmos implementados en Envíos Express. No se basa solo en teoría: genera datos reproducibles, mide CPU, tiempo real y comparaciones.

## Tamaños de prueba

Las pruebas se realizan con:

- 10,000 paquetes.
- 50,000 paquetes.
- 100,000 paquetes.

La semilla fija es `43127`, por lo que los datos de prueba pueden reproducirse.

## Métodos evaluados

### Ordenamiento

- QuickSort por peso.
- QuickSort por código postal.
- QuickSort por urgencia.
- MergeSort por peso.
- MergeSort por código postal.
- MergeSort por urgencia.

### Búsqueda

- Tabla hash por guía.
- Búsqueda secuencial por guía.

## Metodología

Cada combinación se ejecuta siete veces.

3 tamaños × 8 métodos × 7 repeticiones = 168 mediciones.

Antes de medir se realiza calentamiento. Los arreglos se preparan antes del cronómetro y se valida que cada ordenamiento termine correctamente.

Las búsquedas usan 160 consultas mezcladas:

- 75 % de guías existentes.
- 25 % de guías inexistentes.

## Métricas

Se registran:

- Tiempo de CPU.
- Tiempo real.
- Mediana.
- Mínimo y máximo.
- Comparaciones.
- Modelo teórico.

Las líneas punteadas de la gráfica representan modelos teóricos:

- n log₂ n para ordenamientos.
- n para búsqueda secuencial.
- 1 para búsqueda hash esperada.

## Evidencia generada

El programa puede exportar:

- resumen.csv: mediana, mínimo y máximo.
- mediciones.csv: cada repetición individual.
- entorno.txt: semilla, tamaños, sistema y metodología.
