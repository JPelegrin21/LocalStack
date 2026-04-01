using Amazon.S3;
using Amazon.S3.Model;

namespace LocalStack.src.Services.S3
{
    public class ListFiles(IAmazonS3 s3Client, IConfiguration configuration)
    {
        public async Task<IResult> Handle()
        {
            try
            {
                var response = await s3Client.ListObjectsV2Async(new ListObjectsV2Request
                {
                    BucketName = configuration["AWS:BucketName"]!
                });

                if (response.S3Objects is null)
                    return Results.NoContent();

                var files = response.S3Objects.Select(x => new
                {
                    x.Key,
                    x.ETag,
                    x.Size,
                    x.LastModified
                });

                return Results.Ok(files);
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." },statusCode: 503);
            }

        }
    }
}
