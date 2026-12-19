var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
var app = builder.Build();

app.UseExceptionHandler();
app.MapHealthChecks("/health");
app.MapGet("/api/v1", () => new { name = "Interest Rate Hedging Analytics", version = "v1" });

app.Run();

public partial class Program;
