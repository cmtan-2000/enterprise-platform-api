
using EnterprisePlatform.Application.Abstractions.Caching;

namespace EnterprisePlatform.IntegrationTests.Fakes;

public sealed class NoOpCacheInvalidationPublisher
    : ICacheInvalidationPublisher
{
    public Task PublishCustomerInvalidationAsync(
        Guid customerId,
        CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
