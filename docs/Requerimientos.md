# Requerimientos del sistema

## Responsable

Xochi: gestión de datos, despacho y aseguramiento de calidad.

## Requerimientos funcionales

### RF-01. Registro de envíos

El sistema debe permitir registrar un envío con guía automática, cliente, código postal, peso, origen, destino y urgencia.

### RF-02. Catálogo de pedidos

El sistema debe permitir consultar, editar, eliminar, filtrar y ordenar los envíos registrados.

### RF-03. Búsqueda de guía

El sistema debe permitir buscar un paquete escribiendo únicamente el número de guía.

### RF-04. Importación masiva

El sistema debe permitir importar paquetes desde JSON, separar registros válidos y rechazados, y mostrar el motivo de cada rechazo.

### RF-05. Despacho priorizado

El sistema debe priorizar envíos Express y conservar el orden de llegada entre paquetes de igual urgencia.

### RF-06. Control de flota

El sistema debe mostrar vehículos disponibles por zona, su carga, ubicación, próxima parada y estado.

### RF-07. Rutas

El sistema debe calcular la ruta de menor distancia entre dos nodos mediante Dijkstra.

### RF-08. Red logística

El sistema debe permitir agregar nodos, conectar nodos, editar tramos, cerrar calles, reabrir calles y aislar ubicaciones.

### RF-09. Entregas

El sistema debe permitir iniciar viajes, confirmar llegadas, entregar paquetes de paso y regresar vehículos a su zona de salida.

### RF-10. Rendimiento

El sistema debe comparar QuickSort, MergeSort, hash y búsqueda secuencial con datos de 10,000, 50,000 y 100,000 registros.

## Requerimientos no funcionales

### RNF-01. Rendimiento

La búsqueda de una guía debe usar tabla hash con costo esperado O(1).

### RNF-02. Integridad

El sistema no debe permitir guías duplicadas, pesos inválidos, rutas inexistentes ni vehículos sobrecargados.

### RNF-03. Usabilidad

La interfaz debe mostrar mensajes claros cuando una operación no sea válida.

### RNF-04. Modularidad

La lógica de negocio debe estar separada de la interfaz gráfica.

### RNF-05. Reproducibilidad

El banco de rendimiento debe usar semilla fija y exportar evidencia de sus resultados.

### RNF-06. Mantenibilidad

El código debe organizarse en proyectos Core, WinForms y Pruebas.
