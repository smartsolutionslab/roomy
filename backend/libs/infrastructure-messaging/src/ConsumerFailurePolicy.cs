using Wolverine;
using Wolverine.ErrorHandling;

namespace SmartSolutionsLab.Roomy.Infrastructure.Messaging;

public static class ConsumerFailurePolicy
{
    public static void AddConsumerFailurePolicy(this WolverineOptions wolverine)
    {
        // The first matching rule wins, so this one has to come before the general rule.
        wolverine.OnException<TerminalConsumerFailureException>().MoveToErrorQueue();

        // Retry a failing consumer with a widening cooldown before dead-lettering, so a transient
        // downstream outage — e.g. a credential provider still warming up when a saga step runs at
        // startup — is ridden out rather than silently lost (ADR-0073).
        wolverine.OnException<Exception>()
            .RetryWithCooldown(
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(5),
                TimeSpan.FromSeconds(15),
                TimeSpan.FromSeconds(30),
                TimeSpan.FromSeconds(60));
    }
}
