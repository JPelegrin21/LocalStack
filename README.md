# LocalStack – Pipeline de clasificación de imágenes sobre AWS emulado

API en **.NET 10** que monta un flujo asíncrono completo sobre servicios de AWS (**S3, SQS y DynamoDB**) emulados en local con [LocalStack](https://www.localstack.cloud/), e incluye un clasificador de imágenes con **YOLOv8 (ONNX)** que solo acepta fotos de gatos. Todo es reproducible en local con Docker y sin coste de AWS.

## Cómo funciona

```
POST /S3Raw/upload
   │  sube la imagen a S3 (pending/) y encola un mensaje en SQS
   ▼
ProcessImageWorker (BackgroundService)
   │  lee la cola, descarga la imagen y valida que sea una imagen real
   ▼
CatClassifier (YOLOv8n ONNX, umbral 0.5)
   ├─ no es gato  → S3 rejected/  + metadatos en DynamoDB
   └─ es gato     → S3 processed/ + metadatos en DynamoDB (etiqueta, confianza, tamaño…)
   ▼
borra el mensaje de SQS
```

## Endpoints

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/S3Raw/list` | Lista los objetos del bucket |
| GET | `/S3Raw/download/{fileName}/{eTag}` | Descarga un archivo; devuelve **304** si el ETag del cliente ya es el actual |
| POST | `/S3Raw/upload` | Sube un archivo y lo encola para procesar |
| DELETE | `/S3Raw/{fileName}` | Borra un archivo |
| POST | `/sqs/send` | Envía un mensaje manual a la cola (pruebas) |
| GET | `/sqs/receive` | Lee mensajes pendientes sin borrarlos (pruebas) |

La documentación OpenAPI se genera automáticamente. Los endpoints se registran por reflexión a partir de la interfaz `IEndpoint`.

## Observabilidad y resiliencia

- **Serilog** con salida a consola y a **Seq** (`http://localhost:5341`).
- **Prometheus**: métricas propias (`cats_images_accepted_total`, `cats_images_rejected_total`, histograma `cats_image_processing_seconds`) expuestas en `/metrics`; configuración de scraping en `prometheus.yml`.
- **Health check de arranque**: antes de servir peticiones comprueba S3, SQS y DynamoDB con reintentos.

## Ejecutar

```bash
# 1. Levantar LocalStack y crear bucket, cola y tabla
docker compose up -d

# 2. Arrancar la API
dotnet run --project LocalStack
```

Las credenciales de AWS que usa el proyecto son las de prueba de LocalStack (`test` / `test`); no se conecta a ninguna cuenta real.

## Stack

.NET 10 · ASP.NET Core Minimal APIs · AWS SDK (S3, SQS, DynamoDB) · LocalStack · ONNX Runtime + YOLOv8n · ImageSharp · Serilog + Seq · Prometheus · Docker
