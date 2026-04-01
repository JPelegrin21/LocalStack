using Amazon.DynamoDBv2;
using Amazon.S3;
using Amazon.SQS;
using LocalStack.src.Api;
using LocalStack.src.Infrastructure;
using LocalStack.src.Services.S3;
using LocalStack.src.Services.SQS;
using LocalStack.src.Services.SQS.TestQueues;
using Microsoft.OpenApi;
using Prometheus;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
     //Silencia logs de Microsoft y System que son muy verbosos
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.Seq("http://localhost:5341")
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

var s3Config = new AmazonS3Config
{
    ServiceURL = builder.Configuration["AWS:ServiceURL"],
    ForcePathStyle = true
};

var sqsConfig = new AmazonSQSConfig
{
    ServiceURL = builder.Configuration["AWS:ServiceURL"]
};


builder.Services.AddSingleton<IAmazonDynamoDB>(_ =>
    new AmazonDynamoDBClient(
        builder.Configuration["AWS:AccessKey"],
        builder.Configuration["AWS:SecretKey"],
        new AmazonDynamoDBConfig
        {
            ServiceURL = builder.Configuration["AWS:ServiceURL"]
        }
    ));

builder.Services.AddSingleton<IAmazonS3>(_ =>
{
    var config = new AmazonS3Config
    {
        ServiceURL = builder.Configuration["AWS:ServiceURL"],
        ForcePathStyle = true  // Obligatorio para LocalStack -> 
    };

    return new AmazonS3Client(
        builder.Configuration["AWS:AccessKey"],
        builder.Configuration["AWS:SecretKey"],
        s3Config
    );
});

builder.Services.AddSingleton<IAmazonSQS>(_ =>
    new AmazonSQSClient(
        builder.Configuration["AWS:AccessKey"],
        builder.Configuration["AWS:SecretKey"],
        sqsConfig
    ));

builder.Services.AddOpenApi(options =>
{
    // Equivalente aproximado a CustomSchemaIds
    options.CreateSchemaReferenceId = ctx =>
        ctx.Type.FullName!.Replace("+", ".");

    // Transformador de documento para título, seguridad JWT, etc.
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Info = new OpenApiInfo
        {
            Title = "LocalStack API | v1",
            Version = "v1"
        };

        return Task.CompletedTask;
    });
});

builder.Services.AddScoped<ListFiles>();
builder.Services.AddScoped<UploadFile>();
builder.Services.AddScoped<DownloadFile>();
builder.Services.AddScoped<DeleteFile>();

builder.Services.AddScoped<SendMessage>();
builder.Services.AddScoped<ReceiveMessages>();
builder.Services.AddScoped<DeleteMessage>();
builder.Services.AddScoped<PreviewResize>();


builder.Services.AddHostedService<LocalStackHealthCheck>();

builder.Services.AddHostedService<ProcessImageWorker>();
builder.Services.AddSingleton<CatClassifier>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "API v1");
    });
}

app.UseHttpsRedirection();

/*
 Request entra
  - UseRouting        - analiza la URL y determina qué endpoint corresponde
  - UseHttpMetrics    - intercepta la request YA con el endpoint identificado
                        (si va antes, no sabe a qué endpoint pertenece la métrica)
  - MapEndpoints      - ejecuta el endpoint
  - MapMetrics        - registra el endpoint /metrics (solo registro, no middleware)
 */
app.UseRouting();
app.UseHttpMetrics();
app.MapEndpoints();
app.MapMetrics();

app.Run();