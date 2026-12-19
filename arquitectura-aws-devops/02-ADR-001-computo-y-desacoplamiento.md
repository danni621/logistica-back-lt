# ADR-001: Cómputo en ECS Fargate y desacoplamiento con SQS + Outbox

| Campo | Valor |
|---|---|
| **Estado** | Aceptado |
| **Fecha** | 2026-12-18 |
| **Decisores** | Líder técnico, arquitectura, infraestructura |
| **Contexto relacionado** | Prueba principal (.NET 10 hexagonal + Angular 22 + JWT + SQL Server) |

## Contexto

La plataforma pasa de 50 a **5.000 envíos/min** en picos y debe entregar la remesa en **< 500 ms**. Por cada venta hay
tres procesos pesados: PDF, transmisión a una **DIAN lenta (3–10 s) e inestable** y notificación. Además exige **cero
pérdida**. El equipo son 4 desarrolladores (.NET y Angular) sin un equipo dedicado de plataforma.

## Decisión

1. **Cómputo:** API y 4 procesos de fondo (Relay, Documentos, DIAN, Notificaciones) como servicios **ECS Fargate**, con la misma imagen base .NET 10 y el mismo pipeline.
2. **Desacoplamiento:** **patrón Transactional Outbox** en la BD + **SNS** (fan-out) + **SQS estándar** por etapa, cada una con **DLQ**. Idempotencia en DynamoDB.
3. **Datos:** **RDS for SQL Server Multi-AZ + RDS Proxy** (se conserva el motor de la prueba principal); PDFs en **S3 con Object Lock**.
4. **Borde:** **CloudFront + WAF**, S3 privado (OAC) para Angular y ALB interno como *VPC origin* para la API.

## Alternativas evaluadas

| Criterio | **ECS Fargate (elegida)** | AWS Lambda (.NET 10) | Amazon EKS + KEDA |
|---|---|---|---|
| **Costo** | Pago por vCPU/GB-hora. Base 24/7 baja (2 tareas) y workers en Spot. Esperar a la DIAN no cuesta CPU extra. | Barato en valle, pero **cobra cada segundo esperando a la DIAN**: 83/s × 10 s ≈ 830 ejecuciones simultáneas facturadas todo el pico. | Control plane (~USD 73/mes por clúster) + nodos + personal especializado. |
| **Escalabilidad** | Target tracking + backlog SQS. Escala en ~1–2 min (se mitiga con *scheduled scaling* antes de picos conocidos). | La más elástica (segundos). Límite de concurrencia por cuenta compartido con otras cargas. | Excelente (KEDA por SQS), pero escalar nodos agrega latencia. |
| **Complejidad operativa** | **Baja:** sin servidores ni clúster que parchar. Despliegue blue/green con CodeDeploy. | Baja en infraestructura, alta en diseño: cold starts .NET (Native AOT limita EF Core) y tormenta de conexiones a SQL Server. | **Alta:** upgrades del clúster, addons, RBAC, ingress, observabilidad propia. Desproporcionado para 4 devs. |
| **Riesgos** | Escalado menos instantáneo que Lambda (mitigado con un mínimo caliente y precalentamiento). | Conexiones a BD agotadas en ráfagas, cold starts que rompen los 500 ms, timeout de 15 min. | *Skills gap* del equipo y mayor superficie de fallo. |
| **Encaje con la prueba principal** | La API hexagonal corre **sin cambios** (Kestrel en contenedor). | Exige adaptar el host (Lambda ASP.NET Core) y reconsiderar EF Core. | Sin cambios de código, pero con mucha infraestructura nueva. |

**Otras decisiones puntuales:**

- **SQS estándar vs. FIFO:** FIFO limita el throughput sin *high-throughput mode* y el orden global no aporta: cada remesa es independiente. Se usa estándar y la idempotencia resuelve los duplicados.
- **SQS en cadena vs. Step Functions Standard:** Step Functions daría visibilidad del flujo, pero con ~6 transiciones por venta a 5.000/min el costo por transición se dispara. La cadena SQS + DLQ es más barata y la traza la da X-Ray. *Step Functions Express* queda como opción si el flujo crece en ramas.
- **Outbox vs. publicar directo a SNS desde la API:** publicar después del commit abre una ventana donde la venta existe pero su evento se pierde (si la tarea muere). El Outbox lo cierra con la misma transacción ACID y se puede defender en la sustentación.
- **SQL Server vs. Aurora PostgreSQL:** Aurora sería ~30–40 % más barato (sin licencia) y escala lecturas mejor, pero obliga a migrar el motor de la prueba principal. Se deja como evolución (EF Core facilita el cambio de proveedor).
- **JWT propio vs. Cognito:** se mantiene el emisor JWT de la API (prueba principal), con la llave en Secrets Manager. Cognito se adopta cuando haya usuarios externos o federación (SSO corporativo).

## Consecuencias

**Positivas:** la latencia síncrona queda aislada de la DIAN; ninguna venta se pierde aunque caiga la DIAN, un worker o la API;
hay un solo paradigma de cómputo y un solo pipeline para el equipo; y los costos de valle son bajos (Spot + scheduled scaling).

**Negativas o riesgos aceptados:**

| Riesgo | Mitigación |
|---|---|
| Fila del consecutivo como punto de contención | Medida en pruebas de carga (k6). Plan B: `SEQUENCE` o reserva de bloques. |
| Consistencia eventual (el PDF y la factura llegan segundos después) | La UI muestra el estado del documento: "Factura en validación DIAN". |
| Duplicados por entrega *al menos una vez* | Escritura condicional en DynamoDB por `remesa#etapa` antes de cada efecto externo. |
| DIAN caída por horas | Circuit breaker + DLQ con retención de 14 días + redrive. Alarma por antigüedad del mensaje. |
| Resolución DIAN agotada en pleno pico | Contingencia automática + alerta al 90 % de consumo (implementado en la prueba principal). |
| Reproceso manual de facturas no escala | Reintento automático de errores transitorios; la consola queda solo para rechazos de negocio. |
| Costo fijo de NAT Gateway | VPC Endpoints para todo el tráfico AWS; el NAT solo lleva el tráfico a la DIAN. |
