using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;

namespace SmartSolutionsLab.Roomy.TestSupport;

public sealed class CapturingOutbox(bool saveChanges) : IIntegrationEventOutbox
{
    public List<IIntegrationEvent> Published { get; } = [];

    public Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
    {
        Published.AddRange(integrationEvents);
        return saveChanges ? context.SaveChangesAsync(cancellationToken) : Task.CompletedTask;
    }
}
