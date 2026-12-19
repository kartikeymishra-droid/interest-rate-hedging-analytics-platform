using Hedging.Application;
using Hedging.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
var databaseConnection = builder.Configuration.GetConnectionString("Database");
if (string.IsNullOrWhiteSpace(databaseConnection))
    throw new InvalidOperationException("Set ConnectionStrings__Database before starting the API.");
var redisConnection = builder.Configuration.GetConnectionString("Redis");
if (string.IsNullOrWhiteSpace(redisConnection))
    throw new InvalidOperationException("Set ConnectionStrings__Redis before starting the API.");
builder.Services.AddHedgingInfrastructure(databaseConnection, redisConnection);
var app = builder.Build();

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Database:InitializeOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await SeedData.InitializeAsync(scope.ServiceProvider.GetRequiredService<HedgingDbContext>(),
        scope.ServiceProvider.GetRequiredService<IMarketDataProvider>());
}

app.UseExceptionHandler();
app.MapHealthChecks("/health");
app.MapGet("/api/v1", () => new { name = "Interest Rate Hedging Analytics", version = "v1" });

app.Run();

public partial class Program;
