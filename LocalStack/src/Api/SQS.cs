using LocalStack.src.Services.SQS.TestQueues;

namespace LocalStack.src.Api
{
    public class SQS : IEndpoint
    {


        public void MapEndpoint(IEndpointRouteBuilder builder)
        {
            var group = builder.MapGroup("/sqs").WithTags("SQS");

            group.MapPost("/send", async (SendMessage useCase, SendMessage.Request req) =>
                await useCase.Handle(req))
                .WithName("SendMessage")
                .WithSummary("Envía un mensaje a la cola SQS")
                .WithDescription("Útil para pruebas. En el flujo normal UploadFile encola automáticamente.");

            group.MapGet("/receive", async (ReceiveMessages useCase, int maxMessages = 5) =>
                await useCase.Handle(maxMessages))
                .WithName("ReceiveMessages")
                .WithSummary("Recibe mensajes de la cola SQS")
                .WithDescription("Devuelve los mensajes pendientes sin eliminarlos. Incluye el ReceiptHandle para borrarlos manualmente.");

            //group.MapDelete("/delete", async (DeleteMessage useCase, DeleteMessage.Request req) =>
            //    await useCase.Handle(req))
            //    .WithName("DeleteMessage")
            //    .WithSummary("Elimina un mensaje de la cola SQS")
            //    .WithDescription("Requiere el ReceiptHandle obtenido del endpoint /receive.");

            group.MapGet("/preview-resize", async (string fileName, PreviewResize useCase) =>
                await useCase.Handle(fileName))
                .WithName("PreviewResize")
                .WithSummary("Devuelve la imagen tal como la ve el modelo");
        }
    }
}
