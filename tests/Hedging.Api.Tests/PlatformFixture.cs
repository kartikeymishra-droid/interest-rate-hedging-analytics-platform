using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace Hedging.Api.Tests;

[CollectionDefinition("Platform integration")]
public sealed class PlatformCollection : ICollectionFixture<PlatformFixture>;

public sealed class PlatformFixture : IAsyncLifetime
{
    public MsSqlContainer Sql { get; } = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "aA1!").Build();
    public RedisContainer Redis { get; } = new RedisBuilder("redis:7-alpine").Build();
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(Sql.StartAsync(), Redis.StartAsync());
        Factory = new TestHost(Sql.GetConnectionString(), Redis.GetConnectionString());
        Client = Factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        if (Factory is not null) await Factory.DisposeAsync();
        await Redis.DisposeAsync();
        await Sql.DisposeAsync();
    }

    private sealed class TestHost(string sql, string redis) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Database"] = sql,
                ["ConnectionStrings:Redis"] = redis,
                ["Logging:LogLevel:Default"] = "Warning"
            }));
        }
    }
}
