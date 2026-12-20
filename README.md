# Logística API: .NET 10 · Arquitectura hexagonal · JWT · SQL Server

[![CI](https://github.com/danni621/logistica-back-lt/actions/workflows/ci.yml/badge.svg)](https://github.com/danni621/logistica-back-lt/actions/workflows/ci.yml) ![.NET 10](https://img.shields.io/badge/.NET-10-512BD4) ![SQL Server](https://img.shields.io/badge/SQL%20Server-2022-CC2927) ![Arquitectura](https://img.shields.io/badge/arquitectura-hexagonal-0b7285)

API REST de **admisión, liquidación, facturación y consulta de envíos** (prueba técnica de Líder Técnico Full Stack).

> 🖥️ Frontend Angular 22: **https://github.com/danni621/logistica-front-lt**

| Carpeta | Contenido |
|---|---|
| [`src/`](src) | `Logistica.Domain` · `Logistica.Application` · `Logistica.Infrastructure` · `Logistica.Api` |
| [`tests/`](tests) | Pruebas xUnit de dominio y casos de uso |
| [`database/`](database) | Esquema SQL de referencia y scripts para las demos de la sustentación |
| [`docs/despliegue-aws.md`](docs/despliegue-aws.md) | Guía de despliegue en AWS: ECS Express Mode (Fargate + ALB) y RDS SQL Server |
| [`arquitectura-aws-devops/`](arquitectura-aws-devops) | **Anexo 2:** diagrama AWS, ADR y hoja de ruta SDLC en Azure DevOps |

---

## 1. Credenciales del usuario de prueba (Data Seeding)

| Usuario | Contraseña | Rol | Puede |
|---|---|---|---|
| `coordinador` | `Logistica2026*` | Coordinador | Todo: registrar envíos, consultar remesas y **ver el reporte de ventas** |
| `operador` | `Logistica2026*` | Operador | Registrar envíos y consultar remesas. El reporte devuelve **403** (demuestra la autorización por rol) |

Las contraseñas se guardan con **PBKDF2-HMAC-SHA512** (210.000 iteraciones y sal aleatoria), nunca en texto plano.


## 2. Requisitos

- .NET SDK **10.0**
- Docker (para SQL Server), o un SQL Server 2019+ propio

## 3. Ejecución

### 3.1 Base de datos

```bash
docker compose up -d sqlserver        # SQL Server 2022 en localhost:1433 (sa / Logistica_Db_2026!)
```

**No hay que ejecutar scripts.** Al arrancar, la API crea el esquema (`EnsureCreated`, o `Migrate` si existen
migraciones) y luego ejecuta el **seeding idempotente**: parámetros de negocio, rangos de valor declarado, las 32
capitales de Colombia, los usuarios de prueba y el consecutivo de remesas. El esquema equivalente para un DBA está en
[`database/01_esquema.sql`](database/01_esquema.sql).

> **Migraciones EF Core (opcional):** el repositorio incluye el manifiesto de `dotnet-ef`. Para pasar de `EnsureCreated` a migraciones:
> ```bash
> dotnet tool restore
> dotnet ef migrations add Inicial -p src/Logistica.Infrastructure -s src/Logistica.Api
> ```
> Desde ese momento la API aplica `MigrateAsync()` automáticamente (lo detecta al arrancar). Hágalo sobre una BD nueva.

### 3.2 Backend

```bash
dotnet run --project src/Logistica.Api --launch-profile http
```

- Swagger UI: **http://localhost:5080/swagger**. Ejecute `POST /api/auth/login`, copie el `token`, pulse **Authorize** y péguelo.
- Peticiones listas para VS Code / Rider / Visual Studio: [`Logistica.Api.http`](src/Logistica.Api/Logistica.Api.http).
- La llave JWT de desarrollo está en `appsettings.Development.json`. En otros ambientes se inyecta con `Jwt__Clave` (user-secrets, variable de entorno o Secrets Manager). Si falta, la API no arranca.

Alternativa todo-en-Docker: `docker compose up -d --build` (BD + API en http://localhost:5080).

### 3.3 Pruebas unitarias

```bash
dotnet test
```

## 4. Escenario de sustentación: cambiar reglas sin recompilar

1. Con la API en ejecución, ejecute [`database/02_demo_cambio_parametros.sql`](database/02_demo_cambio_parametros.sql) (o edite cualquier fila de `ParametrosNegocio` / `RangosValorDeclarado`).
2. En el [frontend](https://github.com/danni621/logistica-front-lt), recargue la pantalla de registro: el pre-cálculo usa los valores nuevos. Al registrar, el backend también liquida con ellos.
3. Reinicie la API: el seeding **no** restaura los valores por defecto (solo inserta las claves que no existen).

Funciona porque los parámetros se leen de la BD en cada petición (`AsNoTracking`, sin caché) y el endpoint
`/api/configuracion/tarifas` responde con `Cache-Control: no-store`. Las ventas ya registradas conservan la
liquidación con la que se facturaron (se guarda como fotografía).

## 5. Verificación contra la especificación

| Escenario | Resultado esperado | Dónde se prueba |
|---|---|---|
| Ej. 1: 4 kg, 0.4×0.3×0.2, $80.000 | Total **$54.085,50** | `LiquidadorEnvioTests` (y `liquidacion.spec.ts` en el frontend) |
| Ej. 2: 8 kg, 0.5×0.5×0.4, $600.000 | Total **$62.207,25** | ídem |
| Ej. 3: 15 kg, 1×1×1, $1.200.000 | Total **$80.444,00** | ídem |
| Valor declarado ≥ $1.500.001 | **422** `VALOR_DECLARADO_EXCEDIDO` | pruebas + `Logistica.Api.http` |
| Volumen ≥ 1.21 m³ (1.5×1.0×0.9 = 1.35) | **422** `VOLUMEN_EXCEDIDO` | pruebas + `Logistica.Api.http` |
| Sin JWT o con token expirado | **401** ProblemDetails (`NO_AUTENTICADO` / `TOKEN_EXPIRADO`) | Swagger / `.http` / frontend redirige al login |
| Primera venta / siguientes | Remesa **1000001**, 1000002…; factura **FELE1**, FELE2… | `RegistrarEnvioTests` |
| Resolución principal agotada | La siguiente factura sale con la contingencia (**FECO1**) | `ResolucionFacturacionTests` + script 03 |

## 6. Valor agregado desde la operación real de mensajería

Además de lo que pide el enunciado, la solución incorpora dos realidades de la facturación en una transportadora:

1. **Numeración DIAN parametrizable con contingencia.** La factura no usa un número inventado: toma el siguiente
   número de la resolución DIAN activa (tabla `ResolucionesFacturacion`: prefijo, rango, vigencia, activa y contingencia).
   - Cuando la principal se agota, vence o se desactiva, entra la de contingencia **sin desplegar**.
   - La remesa y la factura se numeran en **la misma transacción**, y un índice único impide duplicar una factura.
   - El reporte del coordinador muestra el consumo de cada resolución y alerta al 90 % o cuando se factura en contingencia.
   - Si no hay ninguna resolución disponible, la venta se bloquea con `422 SIN_RESOLUCION_VIGENTE`.
   - Demo: [`database/03_demo_contingencia_dian.sql`](database/03_demo_contingencia_dian.sql) (FELE5000 → FECO1).
2. **Reproceso automático de facturas** (Anexo 2): la factura nace en `PendienteDian`. Los errores transitorios se
   reintentan solos y la consola de reproceso queda solo para los rechazos de negocio.

## 7. Decisiones de arquitectura

### Backend: hexagonal (puertos y adaptadores)

```
Logistica.Api ──────────────► Logistica.Application ──► Logistica.Domain
 (adaptador de entrada REST)     (casos de uso + puertos)    (reglas puras, sin dependencias)
        │                               ▲
        └──► Logistica.Infrastructure ──┘  (adaptadores de salida: EF Core, PBKDF2, JWT)
```

- **El dominio no referencia nada:** ni EF Core ni ASP.NET ni paquetes NuGet. `LiquidadorEnvio` es una función pura que recibe `ParametrosTarifa`, y los objetos de valor (`DocumentoIdentidad`, `NombrePersona`, `Dimensiones`, `Tercero`) protegen sus invariantes.
- **Puertos explícitos:** de entrada (`IRegistrarEnvio`, `ICotizarEnvio`, `IReporteVentas`…), que consumen los controladores, y de salida (`IRepositorioEnvios`, `IRepositorioParametros`, `IHasherContrasena`, `IGeneradorToken`…), que implementa Infraestructura.
- **Modelos de persistencia separados** (`EnvioRegistro`, etc.) y un mapeo en el repositorio: el dominio no tiene setters públicos ni constructores vacíos para el ORM, y cambiar EF Core por Dapper afecta solo a Infraestructura.
- **Cero confianza en el cliente:** el backend revalida todo el contrato (acumulando los errores por campo → 400) y recalcula la liquidación en el dominio. El pre-cálculo del frontend es solo informativo.
- **Consecutivo sin huecos ni duplicados:** `UPDATE … WITH (ROWLOCK, UPDLOCK) OUTPUT inserted.Valor` en la **misma transacción** que el `INSERT` de la venta, envuelto en la *execution strategy* de reintentos de EF. Se eligió frente a un `SEQUENCE` porque un `SEQUENCE` deja huecos ante un rollback.
- **Errores:** `IExceptionHandler` traduce las excepciones semánticas del dominio a **ProblemDetails (RFC 7807)**: `DatoInvalido` → 400 (con `errors` por campo), credenciales → 401, rol → 403, no encontrado → 404, regla de negocio → 422 e inesperado → 500 sin filtrar detalles internos. Los 401/403 del middleware JWT y los 404/405 de ruta también salen como ProblemDetails, con `traceId` y `codigo`.
- **Seguridad:** JWT HS256 con `iss`, `aud`, `exp`, `nbf`, `jti`, `sub`, `unique_name`, `name` y `role`; `ClockSkew` de 30 s; *fallback policy* que exige autenticación (seguro por defecto); política `Reportes` por rol; *rate limiting* de 10 intentos/min por IP en el login; y el mismo mensaje para usuario inexistente o contraseña errada.
- **DI por capa** (`AddAplicacion`, `AddInfraestructura`) con ciclos de vida justificados: el `LiquidadorEnvio` y los adaptadores sin estado son *Singleton*; el `DbContext`, los repositorios y los casos de uso son *Scoped*.
- **Regla de peso:** "cada kg adicional" se interpreta con **techo** (5,3 kg → 1 kg adicional), práctica habitual en tarifas de mensajería. Es la única interpretación tomada fuera del texto y está cubierta por pruebas.

## 8. Pendientes conocidos y siguientes pasos

- Pruebas de integración de la API con `WebApplicationFactory` y SQL Server en contenedor (Testcontainers).
- Migración inicial de EF Core versionada en el repositorio (ver 3.1).
- Tarifa por trayecto (origen → destino) con *fallback* a la tarifa general, sin cambiar el dominio (ver Anexo 2).
- Patrón Outbox y procesamiento asíncrono de PDF / DIAN / notificaciones descritos en el [Anexo 2](arquitectura-aws-devops/README.md).
