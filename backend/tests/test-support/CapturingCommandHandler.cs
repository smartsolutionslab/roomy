using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.TestSupport;

public sealed class CapturingCommandHandler<TCommand> : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public TCommand? Command { get; private set; }

    public Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        Command = command;
        return Task.FromResult(Result.Success());
    }
}
