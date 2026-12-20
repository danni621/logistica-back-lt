# Anexo 2: Arquitectura AWS y gestión del SDLC en Azure DevOps

| # | Entregable | Archivo |
|---|---|---|
| 1 | Diagrama de arquitectura AWS (una sola solución: VPC, flujo síncrono < 500 ms y flujo asíncrono PDF → DIAN → notificación) | [01-arquitectura-aws.md](01-arquitectura-aws.md) · [PNG](diagrama-arquitectura.png) · [fuente Draw.io](diagrama-arquitectura.drawio) |
| 2 | Justificación técnica (ADR): ECS Fargate frente a Lambda o EKS, y SQS + Outbox | [PDF](02-ADR-001-computo-y-desacoplamiento.pdf) · [Word](02-ADR-001-computo-y-desacoplamiento.docx) (1 página) |
| 3 | Hoja de ruta de liberación DEV → QA → PROD (tabla de la sección 4) | [PDF](03-hoja-ruta-sdlc-azure-devops.pdf) · [Word](03-hoja-ruta-sdlc-azure-devops.docx) · [pipeline de ejemplo](azure-pipelines.ejemplo.yml) |

**Resumen de la decisión:** CloudFront + WAF delante de S3 (Angular) y de un ALB interno → API .NET 10 en ECS Fargate →
RDS SQL Server Multi-AZ vía RDS Proxy. La venta y su evento se guardan en la misma transacción (Outbox). Un relay
publica en SNS y colas SQS con DLQ desacoplan la generación de PDFs (S3 Object Lock), la transmisión a la DIAN
(backoff + circuit breaker) y la notificación (SES/SMS). El N.º de remesa es el ID de correlación en X-Ray y CloudWatch.
