using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;

public sealed class KeycloakAdminTokenCache(TimeProvider timeProvider) : IDisposable
{
    private static readonly TimeSpan expirySkew = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim renewal = new(initialCount: 1, maxCount: 1);
    private KeycloakAdminToken? current;

    public async Task<Result<KeycloakAdminToken>> GetAsync(
        Func<CancellationToken, Task<Result<KeycloakAdminToken>>> requestToken,
        CancellationToken cancellationToken)
    {
        if (UsableToken() is { } cached) return cached;

        await renewal.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (UsableToken() is { } renewedMeanwhile) return renewedMeanwhile;

            var requested = await requestToken(cancellationToken).ConfigureAwait(false);
            if (requested.IsSuccess) Volatile.Write(ref current, requested.Value);

            return requested;
        }
        finally
        {
            renewal.Release();
        }
    }

    // Only the rejected token is dropped: a parallel request may already have replaced it with a valid one.
    public void Discard(KeycloakAdminToken rejected) => Interlocked.CompareExchange(ref current, null, rejected);

    public void Dispose() => renewal.Dispose();

    private KeycloakAdminToken? UsableToken()
    {
        var token = Volatile.Read(ref current);
        return token is not null && timeProvider.GetUtcNow() < token.ExpiresAt - expirySkew ? token : null;
    }
}
