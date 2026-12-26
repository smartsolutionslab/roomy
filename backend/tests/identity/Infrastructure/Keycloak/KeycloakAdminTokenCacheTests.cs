using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Keycloak;

public sealed class KeycloakAdminTokenCacheTests
{
    private readonly KeycloakAdminToken rejected = ValidToken("rejected");
    private readonly KeycloakAdminToken renewed = ValidToken("renewed");

    [Fact]
    public async Task A_late_rejection_of_an_old_token_keeps_the_newer_one()
    {
        using var cache = new KeycloakAdminTokenCache(TimeProvider.System);
        await GetAsync(cache, rejected);
        cache.Discard(rejected);
        await GetAsync(cache, renewed);

        cache.Discard(rejected);

        (await GetAsync(cache, ValidToken("unwanted"))).Value.ShouldBeSameAs(renewed);
    }

    [Fact]
    public async Task A_failed_request_is_not_cached()
    {
        using var cache = new KeycloakAdminTokenCache(TimeProvider.System);
        await GetAsync(cache, new Error("provider_error", "unavailable"));

        (await GetAsync(cache, renewed)).Value.ShouldBeSameAs(renewed);
    }

    private static Task<Result<KeycloakAdminToken>> GetAsync(KeycloakAdminTokenCache cache, Result<KeycloakAdminToken> answer) =>
        cache.GetAsync(_ => Task.FromResult(answer), TestContext.Current.CancellationToken);

    private static KeycloakAdminToken ValidToken(string value) => new(value, TimeProvider.System.GetUtcNow().AddHours(1));
}
