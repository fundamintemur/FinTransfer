using FinTransfer.Api.Middleware;
using FinTransfer.Api.Swagger;
using FinTransfer.Application;
using FinTransfer.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddControllers();
builder.Services.AddExceptionHandler<UnexpectedExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddFinTransferSwagger();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "FinTransfer API");
        options.DocumentTitle = "FinTransfer API";
    });
}

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();

public partial class Program;
