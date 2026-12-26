using Microsoft.EntityFrameworkCore;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;

namespace SmartSolutionsLab.Roomy.Infrastructure.Messaging;

public sealed class DisabledMessaging : IIntegrationEventPublisher, IIntegrationEventOutbox
{
    public Task PublishAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken) =>
        Task.FromException(MessagingIsDisabled());

    public Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken) =>
        Task.FromException(MessagingIsDisabled());

    private static InvalidOperationException MessagingIsDisabled() =>
        new("Messaging is disabled ('Messaging:Enabled' is false), so nothing can be published or saved together with its events.");
}
