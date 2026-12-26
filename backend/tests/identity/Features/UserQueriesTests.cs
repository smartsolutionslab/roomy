using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Application.Queries;
using SmartSolutionsLab.Roomy.Identity.Application.Queries.Handlers;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Features;

public sealed class UserQueriesTests
{
    private static readonly Error notFound = Error.NotFound("user.not_found", "absent");

    private readonly IUserRepository users = Substitute.For<IUserRepository>();

    [Fact]
    public async Task Listing_users_returns_the_page_asked_for()
    {
        var request = PageRequest.From("cursor-2", limit: 1);
        var page = new Page<User>([RegisteredUser()], "cursor-3");
        users.GetPageAsync(request, Arg.Any<CancellationToken>()).Returns(page);

        var result = await new ListUsersHandler(users).HandleAsync(new ListUsers(request), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(page);
    }

    [Fact]
    public async Task Getting_a_user_returns_the_user_with_that_identifier()
    {
        var user = RegisteredUser();
        users.GetByIdentifierAsync(user.Identifier, Arg.Any<CancellationToken>()).Returns(Result.Success(user));

        var result = await new GetUserHandler(users).HandleAsync(new GetUser(user.Identifier), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(user);
    }

    [Fact]
    public async Task Getting_an_unknown_user_is_not_found()
    {
        var identifier = UserIdentifier.New();
        users.GetByIdentifierAsync(identifier, Arg.Any<CancellationToken>()).Returns(Result.Failure<User>(notFound));

        var result = await new GetUserHandler(users).HandleAsync(new GetUser(identifier), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(notFound);
    }

    [Fact]
    public async Task Getting_the_current_account_returns_the_user_linked_to_the_subject()
    {
        var user = RegisteredUser();
        var subject = user.KeycloakSubjectIdentifier;
        users.GetByKeycloakSubjectAsync(subject, Arg.Any<CancellationToken>()).Returns(Result.Success(user));

        var result = await new GetCurrentAccountHandler(users).HandleAsync(new GetCurrentAccount(subject), TestContext.Current.CancellationToken);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(user);
    }

    [Fact]
    public async Task Getting_the_current_account_of_an_unlinked_subject_is_not_found()
    {
        var subject = KeycloakSubjectIdentifier.New();
        users.GetByKeycloakSubjectAsync(subject, Arg.Any<CancellationToken>()).Returns(Result.Failure<User>(notFound));

        var result = await new GetCurrentAccountHandler(users).HandleAsync(new GetCurrentAccount(subject), TestContext.Current.CancellationToken);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(notFound);
    }

    private static User RegisteredUser() =>
        User.Register(
            Email.From("ada@example.com"),
            DisplayName.From("Ada Lovelace"),
            Role.Employee,
            KeycloakSubjectIdentifier.New());
}
