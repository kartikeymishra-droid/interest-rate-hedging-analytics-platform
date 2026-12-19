using Hedging.Application;
using Hedging.Infrastructure;
using Hedging.Api;
using FluentValidation;
using FluentValidation.AspNetCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpLogging;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddHealthChecks();
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<CurveBuildValidator>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new() { Title = "Interest Rate Hedging Analytics", Version = "v1" }));
builder.Services.AddScoped<PortfolioAnalytics>();
builder.Services.AddHttpLogging(options => options.LoggingFields = HttpLoggingFields.RequestMethod
    | HttpLoggingFields.RequestPath | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration);
builder.Services.AddHedgingInfrastructure(builder.Configuration);
var app = builder.Build();
if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Database")))
    throw new InvalidOperationException("Set ConnectionStrings__Database before starting the API.");
if (string.IsNullOrWhiteSpace(app.Configuration.GetConnectionString("Redis")))
    throw new InvalidOperationException("Set ConnectionStrings__Redis before starting the API.");

if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Database:InitializeOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    await SeedData.InitializeAsync(scope.ServiceProvider.GetRequiredService<HedgingDbContext>(),
        scope.ServiceProvider.GetRequiredService<IMarketDataProvider>());
}

app.UseExceptionHandler();
app.UseHttpLogging();
app.UseSwagger();
app.UseSwaggerUI();
app.MapControllers();
app.MapHealthChecks("/health");
app.MapGet("/api/v1", () => new { name = "Interest Rate Hedging Analytics", version = "v1" });

app.Run();

public partial class Program;
