/* Escenario de sustentación: modificar reglas en caliente SIN recompilar.
   Ejecute, luego cotice/registre de nuevo en el frontend: el cálculo cambia de inmediato.
   Reinicie la API: el seeding NO restaura los valores (solo inserta lo que falta). */
USE LogisticaDb;
UPDATE dbo.ParametrosNegocio    SET Valor = 50000 WHERE Codigo = 'TARIFA_BASE';
UPDATE dbo.RangosValorDeclarado SET Porcentaje = 2.0 WHERE Codigo = 'RVD-01';
UPDATE dbo.ParametrosNegocio    SET Valor = 16    WHERE Codigo = 'PORCENTAJE_IVA';
SELECT * FROM dbo.ParametrosNegocio; SELECT * FROM dbo.RangosValorDeclarado;

/* Para volver a los valores de la prueba:
UPDATE dbo.ParametrosNegocio    SET Valor = 45000 WHERE Codigo = 'TARIFA_BASE';
UPDATE dbo.RangosValorDeclarado SET Porcentaje = 1.0 WHERE Codigo = 'RVD-01';
UPDATE dbo.ParametrosNegocio    SET Valor = 19    WHERE Codigo = 'PORCENTAJE_IVA';
*/
