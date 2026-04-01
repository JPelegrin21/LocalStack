using Amazon.SQS;
using Amazon.SQS.Model;

namespace LocalStack.src.Services.SQS.TestQueues
{
    public class ReceiveMessages(IAmazonSQS sqsClient, IConfiguration configuration)
    {
        public async Task<IResult> Handle(int maxMessages = 5)
        {
            try
            {
                var response = await sqsClient.ReceiveMessageAsync(new ReceiveMessageRequest
                {
                    QueueUrl = configuration["AWS:QueueUrl"]!,
                    MaxNumberOfMessages = maxMessages,
                    WaitTimeSeconds = 5,
                    MessageAttributeNames = ["All"]
                });

                var messages = response.Messages.Select(m => new
                {
                    m.MessageId,
                    m.ReceiptHandle,
                    m.Body,
                    Attributes = m.MessageAttributes.ToDictionary(
                        kvp => kvp.Key,
                        kvp => kvp.Value.StringValue)
                });

                return Results.Ok(messages);
            }
            catch
            {
                return Results.Json(new { detail = "El servicio no está disponible en este momento." }, statusCode: 503);
            }
        }
    }
}
