using EnterprisePlatform.Api.Configurations;
using Microsoft.OpenApi;
using EnterprisePlatform.Api.Exceptions;
using EnterprisePlatform.Infrastructure;
using EnterprisePlatform.Application;
using OpenTelemetry.Trace;
using OpenTelemetry.Resources;
using Npgsql;
using OpenTelemetry.Metrics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using MassTransit;
using EnterprisePlatform.Infrastructure.Persistence;
using EnterprisePlatform.Contracts.Customers;
using EnterprisePlatform.Application.Abstractions.Persistence;

var builder = WebApplication.CreateBuilder(args);
var otlpEndpoint = builder.Configuration["OpenTelemetry:OtlpEndpoint"] ?? "http://localhost:4317";

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Enterprise Platform API",
        Version = "v1",
        Description = "Enterprise-grade ASP.NET Core backend"
    });
});

builder.Services
    .AddOptions<ApplicationSettings>()
    .Bind(builder.Configuration.GetSection("Application"))
    .ValidateOnStart();

builder.Services.AddHealthChecks();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource =>
        resource.AddService("EnterprisePlatform.Api"))
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddNpgsql()
            .AddSource("EnterprisePlatform.Application")
            .AddOtlpExporter(options =>
            {
                options.Endpoint = new Uri(otlpEndpoint);
                options.Protocol = OpenTelemetry.Exporter.OtlpExportProtocol.Grpc;
            });
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            .AddRuntimeInstrumentation()
            .AddPrometheusExporter();
    });

builder.Services.AddMemoryCache();  //  IMemoryCache
builder.Services.AddStackExchangeRedisCache(options =>      //  Redis + IDistributedCache
{
    options.Configuration =
        builder.Configuration.GetConnectionString("Redis")
        ?? "localhost:6379";

    options.InstanceName = "EnterprisePlatform:";
});
builder.Services.AddHybridCache();  //  HybridCache
var secretKey = builder.Configuration["Jwt:SecretKey"];
builder.Services
    .AddAuthentication(
        JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = builder.Configuration[
                    "Jwt:Issuer"],

                ValidAudience = builder.Configuration[
                    "Jwt:Audience"],

                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(secretKey!))
            };
    });

builder.Services.AddAuthorization();
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200", "http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("ETag");

    });
});

// var rabbitMqHost =
//     builder.Configuration["RabbitMq:Host"] ?? "localhost";

// var rabbitMqVirtualHost =
//     builder.Configuration["RabbitMq:VirtualHost"] ?? "/";

// var rabbitMqUsername =
//     builder.Configuration["RabbitMq:Username"]
//     ?? throw new InvalidOperationException(
//         "RabbitMq:Username is not configured.");

// var rabbitMqPassword =
//     builder.Configuration["RabbitMq:Password"]
//     ?? throw new InvalidOperationException(
//         "RabbitMq:Password is not configured.");

// // Register MassTransit
// builder.Services.AddMassTransit(x =>
// {
//     // Configure the EF Core Transactional Outbox
//     x.AddEntityFrameworkOutbox<AppDbContext>(o =>
//     {
//         o.UsePostgres();
//         o.UseBusOutbox();
//     });

//     //  Configure RabbitMQ transport
//     x.UsingRabbitMq((context, cfg) =>
//     {
//         cfg.Host(
//             rabbitMqHost,
//             rabbitMqVirtualHost,
//             h =>
//             {
//                 h.Username(rabbitMqUsername);
//                 h.Password(rabbitMqPassword);
//             });
//     });
// });

if (!builder.Environment.IsEnvironment("Testing"))
{
    var rabbitMqHost =
        builder.Configuration["RabbitMq:Host"] ?? "localhost";

    var rabbitMqVirtualHost =
        builder.Configuration["RabbitMq:VirtualHost"] ?? "/";

    var rabbitMqUsername =
        builder.Configuration["RabbitMq:Username"]
        ?? throw new InvalidOperationException(
            "RabbitMq:Username is not configured.");

    var rabbitMqPassword =
        builder.Configuration["RabbitMq:Password"]
        ?? throw new InvalidOperationException(
            "RabbitMq:Password is not configured.");

    builder.Services.AddMassTransit(x =>
    {
        x.AddEntityFrameworkOutbox<AppDbContext>(o =>
        {
            o.UsePostgres();
            o.UseBusOutbox();
        });

        x.UsingRabbitMq((context, cfg) =>
        {
            cfg.Host(
                rabbitMqHost,
                rabbitMqVirtualHost,
                h =>
                {
                    h.Username(rabbitMqUsername);
                    h.Password(rabbitMqPassword);
                });
        });
    });
}

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Enterprise Platform API v1");
        options.RoutePrefix = "swagger";
    });
}

// app.UseHttpsRedirection();
app.UseExceptionHandler();
app.UseRouting();

app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapPrometheusScrapingEndpoint();

app.MapControllers();
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
if (app.Environment.IsEnvironment("Testing"))
{
    app.MapGet("/__test/authenticated", (HttpContext context) =>
    {
        return Results.Ok(new
        {
            UserId = context.User.FindFirst(
                System.Security.Claims.ClaimTypes.NameIdentifier)?.Value,
            Role = context.User.FindFirst(
                System.Security.Claims.ClaimTypes.Role)?.Value
        });
    })
    .RequireAuthorization();

    app.MapGet("/__test/admin", () =>
    {
        return Results.Ok(new
        {
            Message = "Admin access granted"
        });
    })
    .RequireAuthorization(policy =>
        policy.RequireRole("Admin"));
}

app.MapPost("/dev/test-duplicate-event",
    async (
        IPublishEndpoint publishEndpoint,
        IUnitOfWork unitOfWork) =>
{
    var messageId = Guid.NewGuid();
    var customerId = Guid.NewGuid();

    var message = new CustomerCreated(
        customerId,
        "Test",
        "Customer",
        "duplicate-test@example.com");

    // First publish
    await publishEndpoint.Publish(
        message,
        context => context.MessageId = messageId);

    // Second publish - same MessageId
    await publishEndpoint.Publish(
        message,
        context => context.MessageId = messageId);

    // Important: Persist Bus Outbox messages
    await unitOfWork.SaveChangesAsync(
        CancellationToken.None);

    return Results.Ok(new
    {
        MessageId = messageId,
        CustomerId = customerId,
        PublishedCount = 2
    });
});
app.Run();
public partial class Program { }