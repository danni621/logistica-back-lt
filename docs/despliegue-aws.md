# Despliegue en AWS: API + SQL Server (paso a paso)

Arquitectura del demo, una versión reducida del [Anexo 2](../arquitectura-aws-devops/README.md):

```
Navegador / Swagger ──HTTPS──► ALB (creado por ECS Express Mode) ──► ECS Fargate · API .NET 10 ──1433──► RDS SQL Server Express
                                                                     imagen: ghcr.io/danni621/logistica-back-lt
```

> **Región:** usa **us-east-1 (N. Virginia)** en todos los pasos (selector arriba a la derecha de la consola).
> **Costo estimado del demo encendido 24/7:** aproximadamente USD 50–60/mes (ALB + Fargate + RDS + IP pública). Se descuenta
> de los créditos de la cuenta nueva. Al final de la guía está cómo apagarlo.

---

## Paso 0. Seguridad y control de costos (antes de crear nada)

1. **MFA en el usuario raíz:** menú de tu cuenta (arriba a la derecha) → *Security credentials* → *Assign MFA device*.
2. **Alerta de presupuesto:** *Billing and Cost Management* → *Budgets* → *Create budget* → plantilla **Monthly cost budget** → monto **USD 20** → tu correo → *Create*.
3. No crees *access keys* para el usuario raíz. Esta guía no las necesita.

## Paso 1. Hacer pública la imagen Docker

La CI del repo publica la imagen en GitHub Container Registry. AWS necesita poder descargarla:

1. GitHub → tu perfil → **Packages** → `logistica-back-lt`.
2. **Package settings** → *Danger Zone* → **Change visibility** → **Public**.
3. URI de la imagen: `ghcr.io/danni621/logistica-back-lt:latest`.

## Paso 2. Base de datos: RDS for SQL Server

Consola → **RDS** → **Create database**:

| Campo | Valor |
|---|---|
| Creation method | **Standard create** |
| Engine | **Microsoft SQL Server** |
| Edition | **SQL Server Express Edition** |
| Templates | **Free tier** |
| DB instance identifier | `logistica-db` |
| Master username | `logistica_admin` |
| Credentials management | **Self managed**: escribe una contraseña fuerte y **guárdala** (no la compartas por chat) |
| Instance class | **db.t3.micro** |
| Storage | 20 GiB, gp3, *autoscaling* desactivado |
| Compute resource | *Don't connect to an EC2 compute resource* |
| VPC | **Default VPC** |
| Public access | **No** |
| VPC security group | **Create new** → nombre `logistica-db-sg` |
| Monitoring / Performance Insights | Desactivados (ahorran costo) |
| Backup retention | 1 día |

**Create database** y espera a que el estado sea **Available** (unos 15 min).
Luego abre la base → pestaña *Connectivity & security* → copia el **Endpoint**
(parecido a `logistica-db.xxxxxxxx.us-east-1.rds.amazonaws.com`).

> No hace falta crear la base `LogisticaDb` ni ejecutar scripts: la API crea el esquema y carga los datos de prueba al arrancar.

## Paso 3. Genera la llave JWT (en tu computador)

Una cadena aleatoria de 64 caracteres o más. Guárdala; no la pegues en el chat.

- **PowerShell:** `[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))`
- **Git Bash / Linux / macOS:** `openssl rand -base64 48`

## Paso 4. API: ECS Express Mode

Consola → **Amazon ECS** → menú izquierdo **Express mode** → *Create*:

1. **Image URI:** `ghcr.io/danni621/logistica-back-lt:latest`
2. **Task execution role** e **Infrastructure role:** usa la opción de la consola para **crear los roles** (si los creas en otra pestaña, vuelve y pulsa *refresh*).
3. **Service name:** `logistica-api`
4. Abre **Additional configurations**:
   - **Container port:** `8080`
   - **Health check path:** `/health`
   - **CPU / Memory:** 0.5 vCPU / 1 GB
   - **Auto scaling:** mínimo 1 y máximo 2 tareas
   - **Environment variables:**

     | Clave | Valor |
     |---|---|
     | `ASPNETCORE_ENVIRONMENT` | `Production` |
     | `ConnectionStrings__Logistica` | `Server=ENDPOINT_RDS,1433;Database=LogisticaDb;User Id=logistica_admin;Password=TU_PASSWORD;TrustServerCertificate=True;Encrypt=True` |
     | `Jwt__Clave` | la llave del paso 3 |
     | `Swagger__Habilitado` | `true` |
     | `Cors__OrigenesPermitidos__0` | `https://danni621.github.io` |

5. **Create** y espera a que el despliegue termine (pestaña *Resources*). Copia la **Application URL**.

> Si aparece *"Unable to assume the service linked role"*, espera unos segundos y vuelve a pulsar *Create* (es normal en el primer uso).
> Si tu cuenta está en el **Free plan** y la consola bloquea algún recurso, cambia a *Paid plan*: los créditos se conservan.

## Paso 5. Permite que la API llegue a la base de datos

Las primeras tareas fallarán al conectar a SQL Server hasta que hagas esto (ECS las reinicia solas):

1. ECS → servicio `logistica-api` → pestaña **Networking** / *Resources* → anota el **Security group** de las tareas (`sg-...`).
2. **EC2** → *Security Groups* → `logistica-db-sg` → **Edit inbound rules** → *Add rule*:
   - Type: **MSSQL** (puerto 1433)
   - Source: **el security group de las tareas** (el `sg-...` del punto anterior), nunca `0.0.0.0/0`
3. **Save rules**. En 1–2 minutos la siguiente tarea arranca, crea el esquema y ejecuta el seeding.

## Paso 6. Verifica

| Prueba | Resultado esperado |
|---|---|
| `https://APPLICATION_URL/health` | `Healthy` |
| `https://APPLICATION_URL/swagger` | Swagger UI |
| `POST /api/auth/login` con `coordinador` / `Logistica2026*` | `200` con token |
| `GET /api/reportes/ventas` sin token | `401` ProblemDetails |
| Registrar el ejemplo 2 desde Swagger | Remesa `1000001`, factura `FELE1`, total `62207.25` |

Los logs del contenedor están en ECS → servicio → **Logs** (CloudWatch).

## Paso 7. Conectar el frontend publicado

Envía la *Application URL* y el frontend se publica apuntando a la API real (la configuración `aws` usa esa URL).

## Apagar para no consumir créditos

- **Pausar la API:** ECS → servicio → *Update* → tareas mínimas y deseadas en **0**. El ALB sigue cobrando por hora.
- **Pausar la base:** RDS → `logistica-db` → *Actions* → **Stop temporarily**. AWS la vuelve a encender sola a los 7 días.
- **Eliminar todo tras la entrevista:** borra el servicio Express (elimina el ALB y los recursos que creó) y la instancia RDS (sin snapshot final si no la necesitas).

---

**Decisiones del demo frente al diseño de producción (Anexo 2):**

| Demo | Producción (Anexo 2) | Por qué la diferencia |
|---|---|---|
| Secretos en variables de entorno de la tarea | AWS Secrets Manager inyectado en ECS | Simplicidad del demo; en producción las variables nunca llevan secretos en claro |
| RDS Single-AZ `db.t3.micro` Express | Multi-AZ + RDS Proxy | Costo del demo |
| Imagen en ghcr.io (pública) | Amazon ECR privado con escaneo | Sin credenciales de AWS en GitHub para el demo; en producción, OIDC → ECR |
| 1–2 tareas Fargate | Mínimo 2 (2 AZ), máximo 12 | Carga del demo |
