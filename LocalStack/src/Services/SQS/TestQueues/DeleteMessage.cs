using Amazon.SQS;
using Amazon.SQS.Model;

namespace LocalStack.src.Services.SQS.TestQueues
{
    public class DeleteMessage(IAmazonSQS sqsClient, IConfiguration configuration)
    {
        public record Request(string ReceiptHandle);

        public async Task<IResult> Handle(Request request)
        {
            try
            {
                await sqsClient.DeleteMessageAsync(new DeleteMessageRequest
                {
                    QueueUrl = configuration["AWS:QueueUrl"]!,
                    ReceiptHandle = request.ReceiptHandle
                });

                return Results.Ok(new { message = "Mensaje eliminado correctamente." });
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}