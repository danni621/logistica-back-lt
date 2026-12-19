/* Escenario de sustentación: agotamiento de la resolución DIAN principal y entrada de la contingencia.
   Ejecute por pasos y registre una venta desde el frontend después de cada uno. */
USE LogisticaDb;

-- Estado actual
SELECT NumeroResolucion, Prefijo, RangoDesde, RangoHasta, UltimoNumeroUsado,
       RangoHasta - UltimoNumeroUsado AS Disponibles, Activa, EsContingencia
FROM dbo.ResolucionesFacturacion;

-- PASO 1: dejar UN número disponible en la principal.
--   Venta siguiente → FELE5000 (el reporte muestra la alerta de consumo ≥ 90 %).
UPDATE dbo.ResolucionesFacturacion SET UltimoNumeroUsado = RangoHasta - 1 WHERE Prefijo = 'FELE';

-- PASO 2: registre otra venta → FECO1 (contingencia). La factura lo indica y la API registra una advertencia.

-- PASO 3 (opcional): desactivar la contingencia también → la venta se bloquea con 422 SIN_RESOLUCION_VIGENTE.
-- UPDATE dbo.ResolucionesFacturacion SET Activa = 0 WHERE Prefijo = 'FECO';

-- PASO 4: cargar una NUEVA resolución principal (lo que haría contabilidad al recibir la autorización DIAN):
-- INSERT dbo.ResolucionesFacturacion (NumeroResolucion, Prefijo, RangoDesde, RangoHasta, UltimoNumeroUsado,
--        VigenciaDesde, VigenciaHasta, Activa, EsContingencia, Descripcion)
-- VALUES ('18764000009999', 'FELE', 5001, 50000, 5000, '2026-12-01', '2028-11-30', 1, 0, 'Nueva resolución principal');

/* Volver al estado inicial:
UPDATE dbo.ResolucionesFacturacion SET Activa = 1;
*/
