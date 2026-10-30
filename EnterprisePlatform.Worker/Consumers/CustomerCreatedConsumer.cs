using MassTransit;
using EnterprisePlatform.Contracts.Customers;
using EnterprisePlatform.Domain.Entities;
using EnterprisePlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterprisePlatform.Worker.Consumers;

public sealed class CustomerCreatedConsumer : IConsumer<CustomerCreated>
{
    private readonly ILogger<CustomerCreatedConsumer> _logger;
    private readonly AppDbContext _dbContext;
    public CustomerCreatedConsumer(
        ILogger<CustomerCreatedConsumer> logger, AppDbContext dbContext)
    {
        _logger = logger;
        _dbContext = dbContext;
    }

    public async Task Consume(ConsumeContext<CustomerCreated> context)
    {
        _logger.LogWarning(
            ">>> CONSUMER ENTERED <<< MessageId: {MessageId}",
            context.MessageId);

        var message = context.Message;

        _logger.LogInformation(
            "CustomerCreated received. MessageId: {MessageId}, " +
            "CustomerId: {CustomerId}, Email: {Email}",
            context.MessageId,
            message.CustomerId,
            message.Email);

        // 1. Check whether notification already exists
        var alreadyExists = await _dbContext.CustomerWelcomeNotifications
            .AnyAsync(
                x => x.CustomerId == message.CustomerId,
                context.CancellationToken);

        if (alreadyExists)
        {
            _logger.LogInformation(
                "Welcome notification already exists. Skipping. CustomerId: {CustomerId}",
                message.CustomerId);

            return;
        }

        // 2. Create notification
        var notification = new CustomerWelcomeNotification(
            message.CustomerId,
            message.Email);

        await _dbContext.CustomerWelcomeNotifications.AddAsync(
            notification,
            context.CancellationToken);

        // 3. Save to database
        await _dbContext.SaveChangesAsync(context.CancellationToken);


        _logger.LogInformation(
            "CustomerCreated processed successfully. CustomerId: {CustomerId}",
            message.CustomerId);
    }
}