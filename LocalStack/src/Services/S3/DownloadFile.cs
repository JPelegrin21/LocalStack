using Amazon.S3;
using Amazon.S3.Model;

namespace LocalStack.src.Services.S3
{
    public class DownloadFile(IAmazonS3 s3Client, IConfiguration configuration)
    {
        public async Task<IResult> Handle(string fileName, string? etagCliente)
        {

            try
            {
                var metadata = await s3Client.GetObjectMetadataAsync(new GetObjectMetadataRequest
                {
                    BucketName = configuration["AWS:BucketName"]!,
                    Key = fileName
                });

                // Si el cliente ya tiene la versión más reciente, no descargamos
                if (etagCliente is not null && metadata.ETag == etagCliente)
                    return Results.StatusCode(304); // Not Modified

                var response = await s3Client.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = configuration["AWS:BucketName"]!,
                    Key = fileName
                });

                return Results.File(response.ResponseStream, "application/octet-stream", fileName);
            }
            catch (NoSuchKeyException)
            {
                return Results.NotFound();
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}
