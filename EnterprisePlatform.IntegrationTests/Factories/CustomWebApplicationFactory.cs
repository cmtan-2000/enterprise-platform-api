
using EnterprisePlatform.Application.Abstractions.Caching;
using EnterprisePlatform.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using StackExchange.Redis;
using Microsoft.Extensions.Logging;
using EnterprisePlatform.IntegrationTests.Fakes;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.Infrastructure.Persistence.Interceptors;

namespace EnterprisePlatform.IntegrationTests.Factories;

public sealed class CustomWebApplicationFactory
    : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public CustomWebApplicationFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.UseSetting(
            "Jwt:Issuer",
            "EnterprisePlatform.Test");

        builder.UseSetting(
            "Jwt:Audience",
            "EnterprisePlatform.Test.Client");

        builder.UseSetting(
            "Jwt:SecretKey",
            "IntegrationTestSecretKeyMustBeAtLeast32Characters!");

        builder.UseSetting(
            "Jwt:AccessTokenExpirationMinutes",
            "15");

        builder.UseSetting(
            "Jwt:RefreshTokenExpirationDays",
            "7");

        builder.ConfigureAppConfiguration((context, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _connectionString,
                    ["Jwt:Issuer"] = "EnterprisePlatform.Test",
                    ["Jwt:Audience"] = "EnterprisePlatform.Test.Client",
                    ["Jwt:SecretKey"] =
                        "IntegrationTestSecretKeyMustBeAtLeast32Characters!",
                    ["Jwt:AccessTokenExpirationMinutes"] = "15",
                    ["Jwt:RefreshTokenExpirationDays"] = "7"
                });
        });

        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddConsole();
            logging.SetMinimumLevel(LogLevel.Trace);
        });

        builder.ConfigureTestServices(services =>
        {
            // Remove production database registrations.
            services.RemoveAll<AppDbContext>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IApplicationDbContext>();
            services.RemoveAll<IUnitOfWork>();

            services.AddDbContext<AppDbContext>((serviceProvider, options) =>
            {
                options.UseNpgsql(_connectionString);

                options.AddInterceptors(
                    serviceProvider.GetRequiredService<ConcurrencyInterceptor>());
            });

            services.AddScoped<IApplicationDbContext>(
                provider => provider.GetRequiredService<AppDbContext>());

            services.AddScoped<IUnitOfWork>(
                provider => provider.GetRequiredService<AppDbContext>());

            // Prevent Redis connection.
            services.RemoveAll<IConnectionMultiplexer>();
            services.RemoveAll<ICacheInvalidationPublisher>();

            services.AddSingleton<
                ICacheInvalidationPublisher,
                NoOpCacheInvalidationPublisher>();

            var descriptor = services
                .FirstOrDefault(x =>
                    x.ServiceType == typeof(DbContextOptions<AppDbContext>));

            // Do not start Redis Subscriber or RabbitMQ hosted services.
            services.RemoveAll<IHostedService>();

            services.AddMassTransit(x =>
            {
                x.UsingInMemory((context, cfg) =>
                {
                    cfg.ConfigureEndpoints(context);
                });
            });
        });
    }
}
