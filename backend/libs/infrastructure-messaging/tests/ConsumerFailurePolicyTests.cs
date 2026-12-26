using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Wolverine;
using Wolverine.Tracking;

namespace SmartSolutionsLab.Roomy.Infrastructure.Messaging.Tests;

public sealed class ConsumerFailurePolicyTests
{
    [Fact]
    public async Task A_terminal_failure_goes_to_the_error_queue_after_one_attempt()
    {
        var attempts = new Attempts();
        using var host = await StartHostAsync(attempts);

        var session = await ConsumeAsync(host, new FailingMessage(IsTerminal: true));

        session.MovedToErrorQueue.SingleMessage<FailingMessage>();
        attempts.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Any_other_failure_is_retried()
    {
        var attempts = new Attempts();
        using var host = await StartHostAsync(attempts);

        var session = await ConsumeAsync(host, new FailingMessage(IsTerminal: false));

        session.MovedToErrorQueue.MessagesOf<FailingMessage>().ShouldBeEmpty();
        attempts.Count.ShouldBe(2);
    }

    private static Task<ITrackedSession> ConsumeAsync(IHost host, FailingMessage message) =>
        host.TrackActivity(TimeSpan.FromSeconds(30))
            .DoNotAssertOnExceptionsDetected()
            .ExecuteAndWaitAsync(context => context.PublishAsync(message));

    private static async Task<IHost> StartHostAsync(Attempts attempts) =>
        await Host.CreateDefaultBuilder()
            .UseWolverine(wolverine =>
            {
                wolverine.Discovery.DisableConventionalDiscovery().IncludeType<FailingMessageConsumer>();
                wolverine.Services.AddSingleton(attempts);
                wolverine.AddConsumerFailurePolicy();
            })
            .StartAsync();
}

public sealed record FailingMessage(bool IsTerminal);

public sealed class Attempts
{
    private int count;

    public int Count => count;

    public int Next() => Interlocked.Increment(ref count);
}

public sealed class FailingMessageConsumer(Attempts attempts)
{
    public void Handle(FailingMessage message)
    {
        var attempt = attempts.Next();
        if (message.IsTerminal) throw new TerminalConsumerFailureException("No retry can fix this.");
        if (attempt == 1) throw new InvalidOperationException("The next attempt succeeds.");
    }
}
