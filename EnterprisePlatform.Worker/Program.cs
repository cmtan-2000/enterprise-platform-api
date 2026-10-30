using MassTransit;
using EnterprisePlatform.Worker.Consumers;
using EnterprisePlatform.Infrastructure;
using EnterprisePlatform.Infrastructure.Persistence;

var builder = Host.CreateApplicationBuilder(args);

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

// builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddMassTransit(x =>
{
    x.AddEntityFrameworkOutbox<AppDbContext>(o =>
    {
        o.UsePostgres();
    });

    x.AddConsumer<CustomerCreatedConsumer>();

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

        cfg.UseMessageRetry(r =>
            {
                r.Interval(
                    retryCount: 3,
                    interval: TimeSpan.FromSeconds(2));
            });

        cfg.ReceiveEndpoint("customer-created-queue", e =>
        {
            e.ConcurrentMessageLimit = 1;

            e.UseEntityFrameworkOutbox<AppDbContext>(context);

            e.ConfigureConsumer<CustomerCreatedConsumer>(context);
        });
    });
});

var host = builder.Build();

await host.RunAsync();
