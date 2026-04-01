namespace LocalStack.src.Infrastructure
{
    using Amazon.S3;
    using Amazon.SQS;
    using Amazon.DynamoDBv2;

    public class LocalStackHealthCheck(
        IAmazonS3 s3Client,
        IAmazonSQS sqsClient,
        IAmazonDynamoDB dynamoClient,
        ILogger<LocalStackHealthCheck> logger) : IHostedService
    {
        public async Task StartAsync(CancellationToken ct)
        {
            logger.LogInformation("🔍 Verificando conexión con LocalStack...");

            var maxRetries = 5;
            var delay = 3000;

            for (int i = 1; i <= maxRetries; i++)
            {
                try
                {
                    // Verifica S3
                    await s3Client.ListBucketsAsync(ct);

                    // Verifica SQS
                    await sqsClient.ListQueuesAsync("", ct);

                    // Verifica DynamoDB
                    await dynamoClient.ListTablesAsync(ct);

                    logger.LogInformation("✅ LocalStack disponible, arrancando API.");
                    return;
                }
                catch (Exception ex)
                {
                    logger.LogWarning("⚠️ Intento {Intento}/{MaxRetries} fallido: {Error}", i, maxRetries, ex.Message);

                    if (i == maxRetries)
                    {
                        logger.LogCritical("❌ LocalStack no disponible tras {MaxRetries} intentos. Apagando la API.", maxRetries);
                        throw new Exception("LocalStack no está disponible. Arranca Docker Compose antes de iniciar la API.");
                    }

                    await Task.Delay(delay, ct);
                }
            }
        }

        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
