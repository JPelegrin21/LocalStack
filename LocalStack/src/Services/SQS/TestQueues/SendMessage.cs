using Amazon.SQS;
using Amazon.SQS.Model;

namespace LocalStack.src.Services.SQS.TestQueues
{
    public class SendMessage(IAmazonSQS sqsClient, IConfiguration configuration)
    {
        public record Request(string Body, Dictionary<string, string>? Attributes = null);

        public async Task<IResult> Handle(Request request)
        {
            try
            {
                var response = await sqsClient.SendMessageAsync(new SendMessageRequest
                {
                    QueueUrl = configuration["AWS:QueueUrl"]!,
                    MessageBody = request.Body,
                    MessageAttributes = request.Attributes?.ToDictionary(
                        kvp => kvp.Key,
                        kvp => new MessageAttributeValue
                        {
                            DataType = "String",
                            StringValue = kvp.Value
                        })
                });

                return Results.Ok(new
                {
                    messageId = response.MessageId,
                    body = request.Body
                });
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}
