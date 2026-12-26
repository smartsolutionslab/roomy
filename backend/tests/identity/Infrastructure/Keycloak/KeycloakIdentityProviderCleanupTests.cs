using System.Net;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

public sealed class KeycloakIdentityProviderCleanupTests
{
    private readonly KeycloakSubjectIdentifier subject = KeycloakSubjectIdentifier.New();
    private readonly ILogger<KeycloakIdentityProvider> logger = Substitute.For<ILogger<KeycloakIdentityProvider>>();

    [Fact]
    public async Task A_rejected_cleanup_is_logged_with_subject_and_status_and_keeps_the_original_error()
    {
        var keycloak = new FailedRoleAssignmentHandler(
            subject,
            () => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("ada@example.com") });

        var result = await ProvisionAsync(keycloak);

        result.Error.Code.ShouldBe("provider_error");
        result.Error.Message.ShouldContain("503");
        keycloak.DeletedPaths.ShouldHaveSingleItem().ShouldEndWith($"/users/{subject.Value}");
        var warning = LoggedWarnings().ShouldHaveSingleItem();
        warning.ShouldContain(subject.Value.ToString());
        warning.ShouldContain("403");
        ShouldNotDiscloseTheAccount(warning);
    }

    [Fact]
    public async Task A_cleanup_that_ends_in_an_exception_is_logged_with_the_subject_and_rethrown()
    {
        var keycloak = new FailedRoleAssignmentHandler(subject, () => throw new HttpRequestException("connection refused"));

        await Should.ThrowAsync<HttpRequestException>(() => ProvisionAsync(keycloak));

        var warning = LoggedWarnings().ShouldHaveSingleItem();
        warning.ShouldContain(subject.Value.ToString());
        ShouldNotDiscloseTheAccount(warning);
    }

    [Fact]
    public async Task A_successful_cleanup_is_not_logged()
    {
        var keycloak = new FailedRoleAssignmentHandler(subject, () => new HttpResponseMessage(HttpStatusCode.NoContent));

        var result = await ProvisionAsync(keycloak);

        result.Error.Code.ShouldBe("provider_error");
        keycloak.DeletedPaths.ShouldHaveSingleItem();
        LoggedWarnings().ShouldBeEmpty();
    }

    private async Task<Result<KeycloakSubjectIdentifier>> ProvisionAsync(FailedRoleAssignmentHandler keycloak)
    {
        using var httpClient = new HttpClient(keycloak) { BaseAddress = new Uri("https://keycloak.localhost/") };
        using var tokens = new KeycloakAdminTokenCache(TimeProvider.System);
        var options = new KeycloakAdminOptions { Realm = "roomy", AdminUsername = "admin", AdminPassword = "admin-secret" };

        return await new KeycloakIdentityProvider(httpClient, options, tokens, TimeProvider.System, logger).ProvisionUserAsync(
            UserIdentifier.New(),
            Email.From("ada@example.com"),
            DisplayName.From("Ada Lovelace"),
            "correct horse",
            Role.Employee,
            TestContext.Current.CancellationToken);
    }

    private string[] LoggedWarnings() =>
    [
        .. logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments())
            .Where(arguments => arguments[0] is LogLevel.Warning)
            .Select(arguments => $"{arguments[2]} {arguments[3]}"),
    ];

    private static void ShouldNotDiscloseTheAccount(string warning)
    {
        warning.ShouldNotContain("ada@example.com");
        warning.ShouldNotContain("Ada Lovelace");
        warning.ShouldNotContain("correct horse");
        warning.ShouldNotContain("admin-secret");
        warning.ShouldNotContain("admin-token");
    }
}
