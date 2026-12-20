# ADR-001: ECS Fargate + SQS con Outbox para escalar la venta y desacoplar la facturación

**Estado:** Aceptado · **Fecha:** 2026-12-18

## Contexto
Picos de **5.000 envíos/min** (≈ 83 req/s) con respuesta **< 500 ms**. Además, por cada venta hay que generar un PDF,
transmitir a una **DIAN lenta (3–10 s) e inestable** y notificar, sin perder ninguna remesa. El equipo es de 4 desarrolladores
.NET y Angular, sin un equipo de plataforma.

## Decisión
- **Cómputo:** API y workers (Relay, Documentos, DIAN, Notificaciones) en **ECS Fargate**, con una sola imagen base .NET 10 y un solo pipeline.
- **Desacoplamiento:** **Outbox transaccional** en la misma transacción de la venta → **SNS** → **SQS estándar** por etapa, cada una con **DLQ**. Backoff exponencial con jitter y circuit breaker hacia la DIAN. Idempotencia en DynamoDB.
- **Datos:** **RDS SQL Server Multi-AZ + RDS Proxy** (se conserva el motor de la prueba principal). PDFs en **S3 con Object Lock**.
- **Borde:** **CloudFront + WAF**, con S3 privado (OAC) para Angular y un ALB interno como *VPC origin* para la API.

## Alternativas y trade-offs

| | **ECS Fargate (elegida)** | Lambda (.NET 10) | EKS + KEDA |
|---|---|---|---|
| **Costo** | Base baja (2 tareas) y workers en Spot. Esperar a la DIAN no consume CPU. | Cobra cada segundo de espera: ~830 ejecuciones simultáneas en el pico. | Control plane + nodos + personal especializado. |
| **Escalabilidad** | Target tracking + backlog SQS (~1–2 min); se precalienta con *scheduled scaling*. | La más elástica, pero comparte el límite de concurrencia de la cuenta. | Excelente, con más piezas que operar. |
| **Complejidad operativa** | Baja: sin clúster que parchar; blue/green con CodeDeploy. | Cold starts .NET y tormenta de conexiones a SQL Server. | Alta para 4 desarrolladores (upgrades, RBAC, ingress). |
| **Resiliencia** | Multi-AZ; SQS + DLQ absorben las caídas de la DIAN. | Igual con SQS, pero el timeout de 15 min y los reintentos pagados la penalizan. | Alta, a costa de más superficie de fallo. |

**Puntuales:** SQS **estándar** y no FIFO (cada remesa es independiente y la idempotencia cubre los duplicados). **Cadena SQS** y no
Step Functions Standard (el costo por transición a 5.000/min). **Outbox** y no publicar a SNS después del commit (cierra la
ventana en la que se perdería el evento).

## Consecuencias
- ✅ La latencia de la venta queda aislada de la DIAN. Ninguna remesa se pierde aunque caigan la DIAN, un worker o la API. Paradigma y pipeline únicos.
- ⚠️ **Consistencia eventual:** la factura validada llega segundos después; la UI muestra "Pendiente de validación DIAN".
- ⚠️ **Fila del consecutivo como punto de contención:** se mide con k6. El plan B es `SEQUENCE` o reserva de bloques de números.
- ⚠️ **Resolución DIAN agotada en pleno pico:** contingencia automática y alerta al 90 % de consumo (implementado en la prueba principal).
- ⚠️ **Reproceso manual de facturas:** no escala, así que los errores transitorios se reintentan solos y la consola queda solo para rechazos de negocio.
