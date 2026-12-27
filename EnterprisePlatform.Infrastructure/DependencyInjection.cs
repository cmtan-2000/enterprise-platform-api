using EnterprisePlatform.Application.Abstractions.ExternalServices;
using EnterprisePlatform.Application.Abstractions.Pagination;
using EnterprisePlatform.Application.Abstractions.Persistence;
using EnterprisePlatform.Infrastructure.ExternalServices;
using EnterprisePlatform.Infrastructure.Pagination;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.Infrastructure.Persistence.Interceptors;
using EnterprisePlatform.Infrastructure.Persistence.Queries;
using EnterprisePlatform.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using Npgsql;
using Polly;
using Microsoft.Extensions.Http.Resilience;
using StackExchange.Redis;
using EnterprisePlatform.Application.Abstractions.Caching;
using EnterprisePlatform.Infrastructure.Caching;
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using EnterprisePlatform.Application.Abstractions.Products;
using EnterprisePlatform.Infrastructure.Products;

namespace EnterprisePlatform.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddPersistence(configuration);


        var redisConnectionString =
            configuration.GetConnectionString("Redis")
            ?? "localhost:6379";

        services.Configure<JwtSettings>(
            configuration.GetSection(JwtSettings.SectionName)
        );
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IProductService, ProductService>();

        services.AddSingleton<IConnectionMultiplexer>(_ =>
            ConnectionMultiplexer.Connect(redisConnectionString));

        services.AddSingleton<ICacheInvalidationPublisher, RedisCacheInvalidationPublisher>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddHostedService<RedisCacheInvalidationSubscriber>();

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IIdempotencyRepository, IdempotencyRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICustomerQueries, CustomerQueries>();

        services.AddScoped<IExternalApiClient, FakeExternalApiClient>();
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddHttpClient<ICustomerApiClient, CustomerApiClient>(
            client =>
            {
                client.BaseAddress =
                    new Uri(configuration["ExternalApis:CustomerApi"]!);

                client.Timeout = TimeSpan.FromSeconds(5);
            }).AddResilienceHandler("CustomerApiRetry", builder =>
            {
                builder.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    Delay = TimeSpan.FromMilliseconds(200),
                    UseJitter = true
                });

                builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                {
                    FailureRatio = 0.5,
                    MinimumThroughput = 5,
                    SamplingDuration = TimeSpan.FromSeconds(10),
                    BreakDuration = TimeSpan.FromSeconds(10)
                });
            });

        services.AddSingleton<ICursorSerializer, CursorSerializer>();

        return services;
    }

    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Database connection string is not configured.");

        services.AddScoped<ConcurrencyInterceptor>();

        services.AddDbContext<AppDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(connectionString);

            options.AddInterceptors(
                serviceProvider.GetRequiredService<ConcurrencyInterceptor>());

            if (configuration.GetValue<bool>(
                "Database:EnableDetailedLogging"))
            {
                options.EnableDetailedErrors();
                options.EnableSensitiveDataLogging();
                options.LogTo(Console.WriteLine, LogLevel.Information);
            }
        });

        services.AddScoped<IApplicationDbContext>(
            provider => provider.GetRequiredService<AppDbContext>());

        services.AddScoped<IUnitOfWork>(
            provider => provider.GetRequiredService<AppDbContext>());

        return services;
    }
}