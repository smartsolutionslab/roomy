using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.TestSupport;

public sealed class FailingCommandHandler<TCommand>(Error error) : ICommandHandler<TCommand>
    where TCommand : ICommand
{
    public Task<Result> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Failure(error));
}
