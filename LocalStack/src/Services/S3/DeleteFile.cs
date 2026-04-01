using Amazon.S3;
using Amazon.S3.Model;
using System.Net;

namespace LocalStack.src.Services.S3
{
    public class DeleteFile(IAmazonS3 s3Client, IConfiguration configuration)
    {
        public async Task<IResult> Handle(string fileName)
        {
            try
            {
                var bucketName = configuration["AWS:BucketName"]!;
                var decodedFileName = Uri.UnescapeDataString(fileName); //.Replace("%2F", "/"

                try
                {
                    var content = await s3Client.GetObjectMetadataAsync(bucketName, decodedFileName);
                    var x = content;
                }
                catch (AmazonS3Exception)
                {
                    return Results.NotFound(new { detail = $"Archivo '{decodedFileName}' no encontrado." });
                }

                var response = await s3Client.DeleteObjectAsync(new DeleteObjectRequest
                {
                    BucketName = bucketName,
                    Key = decodedFileName
                });

                if (response.HttpStatusCode != HttpStatusCode.NoContent)
                    return Results.Json(new { detail = "El archivo no se ha podido eliminar." }, statusCode: 500);

                return Results.Ok(new { message = $"Archivo '{decodedFileName}' eliminado correctamente." });
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}
