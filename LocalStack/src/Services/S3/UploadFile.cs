using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SQS;
using Amazon.SQS.Model;
using System.Text.Json;

namespace LocalStack.src.Services.S3
{
    /*
    1. POST /s3/upload
        → Sube imagen a S3 en /pending/imagen.jpg
        → Encola { "fileName": "imagen.jpg" } en SQS
        → Devuelve 200 al usuario

    2. Worker detecta el mensaje en SQS
        → Descarga imagen de S3 /pending/imagen.jpg

    3. Valida que sea una imagen real
        → Si no es imagen → mueve a /rejected y guarda en DynamoDB
        → Si es imagen → continúa

    4. Clasifica con el modelo ONNX
        → Si NO es gato → mueve a /rejected y guarda en DynamoDB
        → Si ES gato → continúa

    5. Guarda metadatos en DynamoDB
        {
            Id, FileName, Status: "processed",
            Label: "tabby cat", Confidence: 0.97,
            Width, Height, FileSize, UploadedAt
        }

    6. Mueve imagen a S3 /processed/imagen.jpg

    7. Elimina mensaje de SQS
     */

    public class UploadFile(IAmazonS3 s3Client, IAmazonSQS sqsClient, IConfiguration configuration, ILogger<UploadFile> logger)
    {
        public async Task<IResult> Handle(IFormFile file, string? expectedETag)
        {
            if (file is null || file.Length == 0)
                return Results.BadRequest("No se ha enviado ningún archivo.");
            try
            {
                // 1. Si se pasa un ETag, verificamos que el archivo no cambió
                if (expectedETag is not "" or null )
                {
                    var metadata = await s3Client.GetObjectMetadataAsync(new GetObjectMetadataRequest
                    {
                        BucketName = configuration["AWS:BucketName"]!,
                        Key = file.FileName
                    });

                    if (metadata.ETag != expectedETag)
                        return Results.Conflict("El archivo fue modificado por otro proceso.");
                }

                // 2. Subir imagen a /pending en S3
                await s3Client.PutObjectAsync(new PutObjectRequest
                {
                    BucketName = configuration["AWS:BucketName"]!,
                    Key = $"pending/{file.FileName}",
                    InputStream = file.OpenReadStream(),
                    ContentType = file.ContentType
                });

                // 3. Encolar mensaje en SQS para que el worker lo procese
                var payload = JsonSerializer.Serialize(new { fileName = file.FileName });
                await sqsClient.SendMessageAsync(new SendMessageRequest
                {
                    QueueUrl = configuration["AWS:QueueUrl"]!,
                    MessageBody = payload
                });

                return Results.Ok(new
                {
                    message = "Archivo subido y encolado para procesamiento.",
                    fileName = file.FileName
                });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "❌ Error al subir el archivo '{FileName}'", file.FileName);
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}