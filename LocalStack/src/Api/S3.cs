using LocalStack.src.Services.S3;
using Microsoft.AspNetCore.Mvc;

namespace LocalStack.src.Api
{
    public class S3 : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder builder)
        {
            var group = builder.MapGroup("/S3Raw").WithTags("Pages");

            group.MapGet("/list", async (ListFiles useCase) =>
                await useCase.Handle());

            group.MapGet("/download/{fileName}/{eTag}", async (string fileName, string eTag, DownloadFile useCase) =>
                await useCase.Handle(fileName, eTag));

            group.MapPost("/upload", async (
                [FromForm]IFormFile file,
                [FromForm]string? expectedETag,
                UploadFile useCase) =>
                await useCase.Handle(file, expectedETag))
                .WithName("UploadFile")
                .WithSummary("Sube un archivo a S3")
                .WithDescription("Sube un archivo al bucket S3 configurado en LocalStack.")
                .DisableAntiforgery();

            group.MapDelete("/{fileName}", async (string fileName, DeleteFile useCase) =>
                await useCase.Handle(fileName));
        }
    }
}
