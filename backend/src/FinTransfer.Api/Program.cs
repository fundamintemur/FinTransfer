using FinTransfer.Api.Auth;
using FinTransfer.Api.Extensions;
using FinTransfer.Api.Filters;
using FinTransfer.Api.Middleware;
using FinTransfer.Api.Swagger;
using FinTransfer.Application;
using FinTransfer.Infrastructure;
using FinTransfer.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration["Jwt:SigningKey"]))
{
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Jwt:SigningKey"] = DevelopmentJwt.SigningKey,
    });
}

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddFinTransferSecurity(builder.Configuration, builder.Environment);
builder.Services.AddControllers(options => options.Filters.Add<ValidationActionFilter>());
builder.Services.Configure<ApiBehaviorOptions>(options => options.SuppressModelStateInvalidFilter = true);
builder.Services.AddExceptionHandler<UnexpectedExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddFinTransferSwagger();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "FinTransfer API");
        options.SwaggerEndpoint("/swagger/auth/swagger.json", "Auth");
        options.SwaggerEndpoint("/swagger/customers/swagger.json", "Customers");
        options.SwaggerEndpoint("/swagger/accounts/swagger.json", "Accounts");
        options.SwaggerEndpoint("/swagger/transactions/swagger.json", "Transactions");
        options.SwaggerEndpoint("/swagger/reports/swagger.json", "Reports");
        options.DocumentTitle = "FinTransfer API";
    });
}

if (app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    database.Database.Migrate();
    return;
}

app.Run();

public partial class Program;
