using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;

namespace SmartSolutionsLab.Roomy.Infrastructure.Messaging.Tests;

public sealed class DisabledMessagingTests
{
    private readonly IServiceProvider services = new ServiceCollection().AddDisabledMessaging().BuildServiceProvider();

    [Fact]
    public async Task Publishing_fails_and_names_the_setting()
    {
        var publisher = services.GetRequiredService<IIntegrationEventPublisher>();

        var thrown = await Should.ThrowAsync<InvalidOperationException>(
            () => publisher.PublishAsync(new TestIntegrationEvent(Guid.CreateVersion7()), TestContext.Current.CancellationToken));

        thrown.Message.ShouldContain("Messaging:Enabled");
    }

    [Fact]
    public async Task Saving_with_events_fails_and_names_the_setting()
    {
        var outbox = services.GetRequiredService<IIntegrationEventOutbox>();
        await using var context = new DbContext(new DbContextOptions<DbContext>());

        var thrown = await Should.ThrowAsync<InvalidOperationException>(
            () => outbox.SaveAndPublishAsync(context, [], TestContext.Current.CancellationToken));

        thrown.Message.ShouldContain("Messaging:Enabled");
    }
}
