using System.Text.Json;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SQS;
using Amazon.SQS.Model;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using SixLabors.ImageSharp;
using Prometheus;


namespace LocalStack.src.Services.SQS
{

    public class ProcessImageWorker(
        IServiceScopeFactory scopeFactory,
        CatClassifier catClassifier,
        ILogger<ProcessImageWorker> logger) : BackgroundService
    {
        private static readonly Counter ImagesAccepted = Prometheus.Metrics
       .CreateCounter("cats_images_accepted_total", "Imágenes aceptadas como gatos");

        private static readonly Counter ImagesRejected = Prometheus.Metrics
            .CreateCounter("cats_images_rejected_total", "Imágenes rechazadas");

        private static readonly Histogram ProcessingTime = Prometheus.Metrics
            .CreateHistogram("cats_image_processing_seconds", "Tiempo de procesamiento por imagen");

        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            logger.LogInformation("🚀 ProcessImageWorker arrancado.");

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopeFactory.CreateScope();
                    var sqsClient = scope.ServiceProvider.GetRequiredService<IAmazonSQS>();
                    var s3Client = scope.ServiceProvider.GetRequiredService<IAmazonS3>();
                    var dynamoClient = scope.ServiceProvider.GetRequiredService<IAmazonDynamoDB>();
                    var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();

                    var queueUrl = config["AWS:QueueUrl"]!;
                    var bucketName = config["AWS:BucketName"]!;
                    var tableName = config["AWS:DynamoDBTableName"]!;

                    var response = await sqsClient.ReceiveMessageAsync(new ReceiveMessageRequest
                    {
                        QueueUrl = queueUrl,
                        MaxNumberOfMessages = 5,
                        WaitTimeSeconds = 10
                    }, ct);

                    foreach (var message in response.Messages ?? [])
                    {
                        using (ProcessingTime.NewTimer())
                        {
                            await ProcessMessageAsync(message, s3Client, sqsClient, dynamoClient, bucketName, queueUrl, tableName, ct);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "❌ Error en el worker, reintentando en 10s...");
                    await Task.Delay(10000, ct);
                }
            }

            logger.LogInformation("🛑 ProcessImageWorker detenido.");
        }

        private async Task ProcessMessageAsync(
            Message message,
            IAmazonS3 s3Client,
            IAmazonSQS sqsClient,
            IAmazonDynamoDB dynamoClient,
            string bucketName,
            string queueUrl,
            string tableName,
            CancellationToken ct)
        {
            try
            {
                logger.LogInformation("📨 Procesando mensaje: {MessageId}", message.MessageId);

                // 1. Parsear mensaje
                var payload = JsonSerializer.Deserialize<Dictionary<string, string>>(message.Body);
                if (payload is null || !payload.TryGetValue("fileName", out var fileName))
                {
                    logger.LogWarning("⚠️ Mensaje sin fileName, descartando: {MessageId}", message.MessageId);
                    await DeleteMessageAsync(sqsClient, queueUrl, message.ReceiptHandle, ct);
                    return;
                }

                // 2. Descargar imagen de S3 desde /pending
                var pendingKey = $"pending/{fileName}";
                logger.LogInformation("🔍 Buscando key: '{PendingKey}' en bucket: '{BucketName}'", pendingKey, bucketName);
                var s3Response = await s3Client.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = bucketName,
                    Key = pendingKey
                }, ct);

                // 3. Leer stream en memoria para reutilizarlo
                using var memoryStream = new MemoryStream();
                await s3Response.ResponseStream.CopyToAsync(memoryStream, ct);

                // 4. Validar que sea una imagen real
                memoryStream.Position = 0;
                if (!IsValidImage(memoryStream))
                {
                    logger.LogWarning("⚠️ El archivo '{FileName}' no es una imagen válida.", fileName);
                    await MoveFileAsync(s3Client, bucketName, pendingKey, $"rejected/{fileName}", ct);
                    await SaveMetadataAsync(dynamoClient, tableName, fileName, "rejected", "No es una imagen válida", 0, 0, s3Response.ContentLength);
                    await DeleteMessageAsync(sqsClient, queueUrl, message.ReceiptHandle, ct);
                    return;
                }

                // 5. Obtener dimensiones antes de clasificar
                memoryStream.Position = 0;
                using var imageInfo = await Image.LoadAsync(memoryStream, ct);
                var width = imageInfo.Width;
                var height = imageInfo.Height;

                // 6. Clasificar con modelos ONNX
                memoryStream.Position = 0;
                var result = await catClassifier.ClassifyAsync(memoryStream);

                if (!result.IsCat)
                {
                    logger.LogWarning("🚫 '{FileName}' rechazada: {Label} ({Confidence:P2})", fileName, result.Label, result.Confidence);
                    await MoveFileAsync(s3Client, bucketName, pendingKey, $"rejected/{fileName}", ct);
                    await SaveMetadataAsync(dynamoClient, tableName, fileName, "rejected", result.Label, width, height, s3Response.ContentLength);
                    await DeleteMessageAsync(sqsClient, queueUrl, message.ReceiptHandle, ct);
                    ImagesRejected.Inc();
                    return;
                }

                logger.LogInformation("✅ '{FileName}' es un gato ({Confidence:P2})", fileName, result.Confidence);
                await MoveFileAsync(s3Client, bucketName, pendingKey, $"processed/{fileName}", ct);
                await SaveMetadataAsync(dynamoClient, tableName, fileName, "processed", result.Label, width, height, s3Response.ContentLength);
                await DeleteMessageAsync(sqsClient, queueUrl, message.ReceiptHandle, ct);
                ImagesAccepted.Inc();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error procesando mensaje {MessageId}", message.MessageId);
            }
        }

        private static bool IsValidImage(Stream stream)
        {
            try
            {
                var imageInfo = SixLabors.ImageSharp.Image.Identify(stream);
                return imageInfo is not null;
            }
            catch
            {
                return false;
            }
        }

        private static async Task MoveFileAsync(
            IAmazonS3 s3Client,
            string bucketName,
            string sourceKey,
            string destinationKey,
            CancellationToken ct)
        {
            // Copiar a destino
            await s3Client.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = bucketName,
                SourceKey = sourceKey,
                DestinationBucket = bucketName,
                DestinationKey = destinationKey
            }, ct);

            // Eliminar origen
            await s3Client.DeleteObjectAsync(new DeleteObjectRequest
            {
                BucketName = bucketName,
                Key = sourceKey
            }, ct);
        }

        private static async Task SaveMetadataAsync(
            IAmazonDynamoDB dynamoClient,
            string tableName,
            string fileName,
            string status,
            string label,
            int width,
            int height,
            long fileSize)
        {
            await dynamoClient.PutItemAsync(new PutItemRequest
            {
                TableName = tableName,
                Item = new Dictionary<string, AttributeValue>
                {
                    ["Id"] = new AttributeValue { S = Guid.NewGuid().ToString() },
                    ["FileName"] = new AttributeValue { S = fileName },
                    ["Status"] = new AttributeValue { S = status },
                    ["Label"] = new AttributeValue { S = label },
                    ["Width"] = new AttributeValue { N = width.ToString() },
                    ["Height"] = new AttributeValue { N = height.ToString() },
                    ["FileSize"] = new AttributeValue { N = fileSize.ToString() },
                    ["UploadedAt"] = new AttributeValue { S = DateTime.UtcNow.ToString("o") }
                }
            });
        }

        private async Task DeleteMessageAsync(
            IAmazonSQS sqsClient,
            string queueUrl,
            string receiptHandle,
            CancellationToken ct)
        {
            try
            {
                await sqsClient.DeleteMessageAsync(new DeleteMessageRequest
                {
                    QueueUrl = queueUrl,
                    ReceiptHandle = receiptHandle
                }, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error eliminando mensaje de la cola.");
            }
        }
    }
}
