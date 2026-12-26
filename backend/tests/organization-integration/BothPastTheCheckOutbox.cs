using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;

namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

internal sealed class BothPastTheCheckOutbox : IIntegrationEventOutbox
{
    private readonly TaskCompletionSource bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int arrived;

    public async Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref arrived) == 2) bothArrived.SetResult();
        await bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }
}
