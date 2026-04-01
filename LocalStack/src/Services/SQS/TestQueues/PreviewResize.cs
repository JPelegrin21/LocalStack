using Amazon.S3;
using Amazon.S3.Model;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace LocalStack.src.Services.SQS.TestQueues
{
    public class PreviewResize(IAmazonS3 s3Client, IConfiguration configuration)
    {
        public async Task<IResult> Handle(string fileName)
        {
            try
            {
                var bucketName = configuration["AWS:BucketName"]!;
                var decodedFileName = Uri.UnescapeDataString(fileName);

                // Descargar imagen de S3
                var s3Response = await s3Client.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = bucketName,
                    Key = decodedFileName
                });

                // Aplicar el mismo resize que usa el modelo
                using var image = await Image.LoadAsync<Rgb24>(s3Response.ResponseStream);
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Size = new Size(224, 224),
                    Mode = ResizeMode.Pad,
                    PadColor = Color.Black
                }));

                // Devolver la imagen resultante
                var outputStream = new MemoryStream();
                await image.SaveAsJpegAsync(outputStream);
                outputStream.Position = 0;

                return Results.File(outputStream, "image/jpeg", "preview.jpg");
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}
