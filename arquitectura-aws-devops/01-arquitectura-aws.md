# 1. Arquitectura AWS: solución propuesta

> Una sola arquitectura: **contenedores en ECS Fargate + mensajería SQS/SNS con patrón Outbox**.
> La justificación frente a las alternativas está en el [ADR-001](02-ADR-001-computo-y-desacoplamiento.md).

![Diagrama de arquitectura AWS](diagrama-arquitectura.png)

Fuente editable: [`diagrama-arquitectura.mmd`](diagrama-arquitectura.mmd) (Mermaid, se ve en GitHub y Azure DevOps).
Para regenerar la imagen: `npx @mermaid-js/mermaid-cli -i diagrama-arquitectura.mmd -o diagrama-arquitectura.png`.

## Flujo síncrono: registro de la venta (objetivo p95 < 500 ms)

| Paso | Qué ocurre | Por qué cumple el tiempo |
|---|---|---|
| 1 | Operador o e-commerce llama `https://logistica.com/api/envios` (Route 53 → CloudFront + WAF). | TLS termina en el borde más cercano; WAF filtra antes de tocar la VPC. |
| 2 | CloudFront enruta `/api/*` al **ALB interno** (CloudFront VPC Origin, sin IP pública) → tarea ECS de la API. | Sin cold starts: siempre hay ≥ 2 tareas calientes. |
| 3 | La API valida, liquida en el dominio y en **una sola transacción** en RDS: toma el consecutivo, inserta la venta e inserta un registro en la tabla **Outbox** (`VentaRegistrada`). | 3 sentencias cortas vía RDS Proxy (pool de conexiones ya abierto): ~15–40 ms. |
| 4 | Responde `201` con el **N.º de remesa**. | No espera PDF, DIAN ni notificación: todo eso es asíncrono. |

**Dimensionamiento del pico:** 5.000 envíos/min ≈ **83 req/s**. Una tarea de 1 vCPU / 2 GB con .NET 10 atiende con holgura
~150 req/s de esta carga; se fija **mínimo 2 tareas (2 AZ) y máximo 12**, con *target tracking* sobre CPU al 50 % y
`ALBRequestCountPerTarget`. En temporadas conocidas (Black Friday, quincenas) se programa *scheduled scaling* para
precalentar a 6 tareas una hora antes del pico.

**Consecutivo sin cuello de botella:** el `UPDATE … OUTPUT` sobre una fila con bloqueo dura ~2–5 ms; a 83 tx/s la
fila está ocupada < 40 % del tiempo. Si un día la carga se multiplica, la salida es un `SEQUENCE` de SQL Server
(acepta huecos) o la reserva de bloques de números por tarea. Está documentado como riesgo en el ADR.

## Flujo asíncrono: documentos, DIAN y notificación (cero pérdida)

| Paso | Componente | Garantía |
|---|---|---|
| 5–6 | **Outbox Relay** (ECS) lee los eventos pendientes y los publica en **SNS `venta-registrada`**. Los marca como publicados solo tras el ACK de SNS. | Si la API muere después del commit, el evento ya está en la BD: **no se pierde ninguna remesa**. |
| 7 | **Worker Documentos** consume `SQS documentos`, genera PDF de remesa y prefactura y los guarda en **S3 con Object Lock** (WORM, modo *compliance*). | Idempotente: la llave S3 es `remesas/{numero}/guia.pdf`; reprocesar sobrescribe una nueva versión, no duplica. |
| 8–10 | **Worker DIAN** consume `SQS facturacion-dian`, transmite la factura (salida por NAT), recibe el CUFE y genera el PDF final. | *Exponential backoff + jitter* (Polly) y **circuit breaker**: si DIAN cae, el mensaje vuelve a la cola con `ChangeMessageVisibility` creciente (30 s → 15 min). Tras 8 intentos pasa a la **DLQ**. |
| 11–12 | **Worker Notificaciones** consume `SQS notificaciones` y envía email (SES) y SMS (SNS) con una **URL prefirmada** de 7 días hacia la factura. | Solo se notifica cuando la factura está validada, como pide el caso. |
| — | **DynamoDB** registra `remesa#etapa` con escritura condicional y TTL. | SQS estándar entrega *al menos una vez*: la tabla evita doble transmisión a la DIAN. |

**DLQ y reproceso:** cada cola tiene su DLQ (retención 14 días). Una alarma de CloudWatch con `ApproximateNumberOfMessagesVisible > 0`
sobre cualquier DLQ avisa al equipo de guardia. El reproceso usa el *DLQ redrive* nativo de SQS una vez se corrige la causa.

**Concurrencia frente a la DIAN:** a 83 facturas/s y hasta 10 s por petición hay ~830 llamadas en vuelo. Con `HttpClient`
asíncrono, cada tarea Fargate sostiene ~100 llamadas concurrentes esperando sin gastar CPU: **8–10 tareas** bastan. El
escalado se hace por *backlog por tarea* (`ApproximateNumberOfMessagesVisible / tareas en ejecución`). Esa misma
espera en Lambda se cobraría por cada segundo ocioso (ver ADR).

## Ciclo de vida de la factura: reproceso automático, no manual

Una práctica común en el sector es que, cuando falla la transmisión, un operador cambia el estado de la factura desde
una consola para volver a impulsarla. Eso funciona con 50 envíos/min, pero a 5.000/min una caída de la DIAN de una
hora deja **300.000 facturas** esperando intervención humana. El diseño separa los errores según quién debe resolverlos:

```mermaid
stateDiagram-v2
    [*] --> PendienteDian: venta registrada (N.º DIAN asignado en la transacción)
    PendienteDian --> Transmitiendo: Worker DIAN toma el mensaje
    Transmitiendo --> Aceptada: CUFE recibido
    Transmitiendo --> ErrorTransitorio: timeout, 5xx, 429, circuit breaker abierto
    ErrorTransitorio --> Transmitiendo: reintento AUTOMÁTICO (backoff 30 s → 15 min)
    ErrorTransitorio --> EnRevision: agotó 8 intentos (DLQ)
    Transmitiendo --> Rechazada: rechazo de negocio (datos o NIT inválidos)
    Rechazada --> EnRevision: requiere corrección humana
    EnRevision --> PendienteDian: reimpulso desde la consola (redrive auditado)
    Aceptada --> [*]
```

| Tipo de error | Ejemplo | Quién lo resuelve | Cómo |
|---|---|---|---|
| **Transitorio** | Timeout, HTTP 5xx o 429, DIAN caída | **El sistema** | Reintento con backoff exponencial + jitter y circuit breaker. Ningún humano interviene. |
| **Persistente** | 8 intentos fallidos (la caída dura horas) | El sistema primero; luego soporte | El mensaje queda en la DLQ (14 días). Al volver la DIAN, **redrive masivo** con un clic. |
| **De negocio** | Rechazo por datos del adquiriente | **Operación** | La consola de reproceso muestra solo estos casos. Se corrige y se reimpulsa con usuario y motivo auditados. |

Así la consola deja de ser el mecanismo normal de recuperación y queda para los casos que de verdad necesitan criterio humano.

**Numeración DIAN y contingencia (implementado en la prueba principal):** el número de factura se toma de la resolución
DIAN parametrizada en BD (activable y desactivable). Cuando la principal se agota, vence o se desactiva, entra la
resolución de **contingencia**, y el tablero del coordinador alerta al 90 % de consumo. Como el número se asigna en la
misma transacción que la remesa, la venta nunca se detiene por la DIAN: la factura queda numerada en `PendienteDian` y
se transmite cuando el proveedor responde.

## Seguridad y red

- **VPC en 3 AZ** con tres capas de subred: públicas (solo NAT Gateway), privadas de aplicación (ECS, ALB interno) y privadas de datos (RDS, RDS Proxy). Ningún cómputo tiene IP pública.
- **Security Groups encadenados:** CloudFront (prefix list administrada) → ALB:443 → tareas API:8080 → RDS Proxy:1433 → RDS. Los workers no aceptan tráfico entrante.
- **Protección perimetral:** AWS WAF en CloudFront con reglas administradas (OWASP Core, SQLi, Known Bad Inputs, IP reputation), *rate limit* por IP en `/api/auth/login` y *geo-match* para Colombia, más los socios e-commerce en lista blanca. Shield Standard incluido.
- **Cifrado en tránsito:** TLS 1.2+ en CloudFront y ALB (ACM), `Encrypt=True` hacia SQL Server, HTTPS a la DIAN.
- **Cifrado en reposo:** RDS, S3 (SSE-KMS), SQS, SNS, DynamoDB y CloudWatch Logs con **CMK de KMS** por dominio de datos, con rotación anual.
- **Secretos:** Secrets Manager guarda la cadena de conexión (rotación automática de la credencial de RDS), la llave de firma JWT y las credenciales y el certificado de la DIAN. ECS los inyecta como variables al arrancar la tarea; nunca quedan en la imagen ni en el repositorio.
- **Mínimo privilegio (IAM):** un *task role* por servicio. Ejemplo: el Worker DIAN solo puede `sqs:ReceiveMessage/DeleteMessage` en su cola, `sqs:SendMessage` en notificaciones, `s3:PutObject` en `remesas/*/factura*.pdf`, `dynamodb:PutItem` condicional y `secretsmanager:GetSecretValue` del secreto DIAN.
- **Custodia auditable:** S3 Object Lock (retención de 5 años), versionado, *Block Public Access* y CloudTrail *data events* sobre el bucket.
- **VPC Endpoints** (S3 gateway; SQS, SNS, ECR, Logs y Secrets Manager de tipo interface): el tráfico a servicios AWS no pasa por el NAT. Es más seguro y más barato.

## Observabilidad y costos

- **Trazabilidad end-to-end:** el N.º de remesa es el **ID de correlación**. Se agrega como *annotation* de X-Ray (con ADOT/OpenTelemetry en .NET), como atributo de cada mensaje SNS/SQS y como campo de cada log JSON estructurado. Una consulta en **CloudWatch Logs Insights** (`filter numeroRemesa = 1000123`) reconstruye el recorrido API → PDF → DIAN → notificación.
- **Métricas y alarmas:** p95 de latencia del ALB > 400 ms, 5xx > 1 %, profundidad de la DLQ > 0, `ApproximateAgeOfOldestMessage` de la cola DIAN > 15 min, estado del circuit breaker de la DIAN y conexiones de RDS Proxy. Las alarmas llegan por SNS → correo / Teams del equipo de guardia.
- **Optimización en horario valle:**
  - *Scheduled scaling* nocturno (23:00–05:00): API mínimo 2 tareas, workers mínimo 0–1.
  - Workers en **Fargate Spot**: su trabajo es reintentable vía SQS y la interrupción no pierde mensajes. Ahorra hasta ~70 %.
  - **Compute Savings Plans** sobre el consumo base de la API; **instancias reservadas** para RDS.
  - S3 *lifecycle*: los PDFs pasan a *Glacier Instant Retrieval* tras 90 días y a *Deep Archive* tras 1 año, sin perder Object Lock.
  - Retención de logs: 30 días en caliente y exportación a S3 para auditoría.
- **Evolución prevista, tarifa por trayecto:** en operación real las tarifas se cotizan por trayecto (origen → destino) desde BD. El puerto `IRepositorioParametros` ya recibe la consulta en un solo punto; agregar una tabla `TarifasTrayecto` con *fallback* a la tarifa general no toca el dominio. Para trayectos de alto volumen, la consulta podría cachearse en ElastiCache con invalidación por evento al editar la tarifa.
- **Fuera de alcance a propósito:** ElastiCache (los parámetros tarifarios deben reflejarse al instante y su lectura es trivial para RDS) y EKS (ver ADR).
