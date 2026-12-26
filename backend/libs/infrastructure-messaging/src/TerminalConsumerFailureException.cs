namespace SmartSolutionsLab.Roomy.Infrastructure.Messaging;

public sealed class TerminalConsumerFailureException(string message) : Exception(message);
