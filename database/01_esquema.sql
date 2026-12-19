/* =====================================================================
   Esquema de referencia (equivalente al modelo EF Core).
   La API lo crea automáticamente al arrancar (EnsureCreated / Migrate) y
   luego ejecuta el Data Seeding idempotente. Este script sirve para DBAs
   o para crear la BD manualmente.
   ===================================================================== */
IF DB_ID('LogisticaDb') IS NULL CREATE DATABASE LogisticaDb;
GO
USE LogisticaDb;
GO
IF OBJECT_ID('dbo.ParametrosNegocio') IS NULL
CREATE TABLE dbo.ParametrosNegocio (
    Codigo       NVARCHAR(50)   NOT NULL PRIMARY KEY,
    Valor        DECIMAL(18,4)  NOT NULL,
    Descripcion  NVARCHAR(200)  NOT NULL
);
IF OBJECT_ID('dbo.RangosValorDeclarado') IS NULL
CREATE TABLE dbo.RangosValorDeclarado (
    Codigo       NVARCHAR(20)   NOT NULL PRIMARY KEY,
    Desde        DECIMAL(18,2)  NOT NULL,   -- exclusivo
    Hasta        DECIMAL(18,2)  NOT NULL,   -- inclusivo
    Porcentaje   DECIMAL(9,4)   NOT NULL,   -- en puntos: 1.5 = 1,5 %
    Descripcion  NVARCHAR(200)  NOT NULL
);
IF OBJECT_ID('dbo.Ciudades') IS NULL
CREATE TABLE dbo.Ciudades (
    Codigo       NCHAR(5)       NOT NULL PRIMARY KEY,  -- código DANE
    Nombre       NVARCHAR(80)   NOT NULL,
    Departamento NVARCHAR(80)   NOT NULL
);
IF OBJECT_ID('dbo.Usuarios') IS NULL
CREATE TABLE dbo.Usuarios (
    Id             UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    NombreUsuario  NVARCHAR(50)     NOT NULL UNIQUE,
    NombreCompleto NVARCHAR(150)    NOT NULL,
    Rol            NVARCHAR(30)     NOT NULL,
    HashContrasena NVARCHAR(300)    NOT NULL,   -- PBKDF2-SHA512, nunca texto plano
    Activo         BIT              NOT NULL
);
IF OBJECT_ID('dbo.Consecutivos') IS NULL
CREATE TABLE dbo.Consecutivos (
    Codigo NVARCHAR(30) NOT NULL PRIMARY KEY,
    Valor  BIGINT       NOT NULL
);
IF OBJECT_ID('dbo.Envios') IS NULL
CREATE TABLE dbo.Envios (
    Id                          UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    NumeroRemesa                BIGINT           NOT NULL UNIQUE,
    RemitenteTipoDocumento      NVARCHAR(5)   NOT NULL, RemitenteNumeroDocumento    NVARCHAR(20)  NOT NULL,
    RemitentePrimerNombre       NVARCHAR(50)  NOT NULL, RemitenteSegundoNombre      NVARCHAR(50)  NULL,
    RemitentePrimerApellido     NVARCHAR(50)  NOT NULL, RemitenteSegundoApellido    NVARCHAR(50)  NULL,
    RemitenteCodigoCiudad       NCHAR(5)      NOT NULL, RemitenteCiudad             NVARCHAR(80)  NOT NULL,
    RemitenteDireccion          NVARCHAR(120) NOT NULL, RemitenteTelefono           NVARCHAR(10)  NOT NULL,
    DestinatarioTipoDocumento   NVARCHAR(5)   NOT NULL, DestinatarioNumeroDocumento NVARCHAR(20)  NOT NULL,
    DestinatarioPrimerNombre    NVARCHAR(50)  NOT NULL, DestinatarioSegundoNombre   NVARCHAR(50)  NULL,
    DestinatarioPrimerApellido  NVARCHAR(50)  NOT NULL, DestinatarioSegundoApellido NVARCHAR(50)  NULL,
    DestinatarioCodigoCiudad    NCHAR(5)      NOT NULL, DestinatarioCiudad          NVARCHAR(80)  NOT NULL,
    DestinatarioDireccion       NVARCHAR(120) NOT NULL, DestinatarioTelefono        NVARCHAR(10)  NOT NULL,
    PesoKg DECIMAL(10,3) NOT NULL, LargoM DECIMAL(10,3) NOT NULL, AnchoM DECIMAL(10,3) NOT NULL, AltoM DECIMAL(10,3) NOT NULL,
    ValorDeclarado DECIMAL(18,2) NOT NULL,
    VolumenM3 DECIMAL(18,6) NOT NULL, KgAdicionales DECIMAL(10,3) NOT NULL,
    ValorBruto DECIMAL(18,2) NOT NULL, PorcentajeValorDeclarado DECIMAL(9,4) NOT NULL,
    CargoValorDeclarado DECIMAL(18,2) NOT NULL, Subtotal DECIMAL(18,2) NOT NULL,
    PorcentajeIva DECIMAL(9,4) NOT NULL, Iva DECIMAL(18,2) NOT NULL, Total DECIMAL(18,2) NOT NULL,
    FechaRegistro DATETIMEOFFSET NOT NULL, UsuarioRegistro NVARCHAR(50) NOT NULL,
    -- Fotografía de la numeración DIAN usada (va impresa en la factura)
    FacturaPrefijo NVARCHAR(4) NOT NULL, FacturaNumero BIGINT NOT NULL, FacturaResolucion NVARCHAR(30) NOT NULL,
    FacturaRangoDesde BIGINT NOT NULL, FacturaRangoHasta BIGINT NOT NULL,
    FacturaVigenciaDesde DATE NOT NULL, FacturaVigenciaHasta DATE NOT NULL,
    FacturaContingencia BIT NOT NULL, FacturaEstado NVARCHAR(20) NOT NULL,
    CONSTRAINT UQ_Envios_Factura UNIQUE (FacturaPrefijo, FacturaNumero)
);
IF OBJECT_ID('dbo.ResolucionesFacturacion') IS NULL
CREATE TABLE dbo.ResolucionesFacturacion (
    Id                INT IDENTITY(1,1) PRIMARY KEY,
    NumeroResolucion  NVARCHAR(30)  NOT NULL UNIQUE,
    Prefijo           NVARCHAR(4)   NOT NULL,
    RangoDesde        BIGINT        NOT NULL,
    RangoHasta        BIGINT        NOT NULL,
    UltimoNumeroUsado BIGINT        NOT NULL,      -- inicia en RangoDesde - 1
    VigenciaDesde     DATE          NOT NULL,
    VigenciaHasta     DATE          NOT NULL,
    Activa            BIT           NOT NULL,      -- se activa / desactiva sin desplegar
    EsContingencia    BIT           NOT NULL,      -- entra cuando la principal se agota, vence o desactiva
    Descripcion       NVARCHAR(200) NULL,
    CONSTRAINT CK_Resolucion_Rango CHECK (RangoDesde > 0 AND RangoHasta >= RangoDesde),
    CONSTRAINT CK_Resolucion_Consecutivo CHECK (UltimoNumeroUsado >= RangoDesde - 1 AND UltimoNumeroUsado <= RangoHasta)
);
GO
