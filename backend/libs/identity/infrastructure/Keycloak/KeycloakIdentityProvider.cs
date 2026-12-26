using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using SmartSolutionsLab.Roomy.Identity.Application.Ports;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Infrastructure.Authentication;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Keycloak;

public sealed class KeycloakIdentityProvider(
    HttpClient httpClient,
    KeycloakAdminOptions options,
    KeycloakAdminTokenCache adminTokens,
    TimeProvider timeProvider,
    ILogger<KeycloakIdentityProvider> logger) : IIdentityProviderPort
{
    public async Task<Result<KeycloakSubjectIdentifier>> ProvisionUserAsync(
        UserIdentifier userIdentifier,
        Email email,
        DisplayName displayName,
        string initialPassword,
        Role role,
        CancellationToken cancellationToken)
    {
        var creation = await CreateUserAsync(userIdentifier, email, displayName, initialPassword, cancellationToken).ConfigureAwait(false);
        if (creation.IsFailure) return creation.Error;

        var subject = creation.Value;
        string[] roleNames = role.IsAdministrator
            ? [RoomyRoles.Employee, RoomyRoles.Administrator]
            : [RoomyRoles.Employee];

        Result assignment;
        try
        {
            assignment = await AssignRealmRolesAsync(subject, roleNames, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            await TryRemovePartialUserAsync(subject).ConfigureAwait(false);
            throw;
        }

        if (assignment.IsFailure)
        {
            await RemovePartialUserAsync(subject).ConfigureAwait(false);
            return assignment.Error;
        }

        return subject;
    }

    public Task<Result> AssignAdministratorRoleAsync(KeycloakSubjectIdentifier subject, CancellationToken cancellationToken) =>
        AssignRealmRolesAsync(subject, [RoomyRoles.Administrator], cancellationToken);

    private async Task<Result<KeycloakSubjectIdentifier>> CreateUserAsync(
        UserIdentifier userIdentifier,
        Email email,
        DisplayName displayName,
        string initialPassword,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            // The token's roomy_user_id claim is mapped from this attribute so the API resolves the caller
            // by the Roomy UserIdentifier. Keycloak mints its own sub and ignores a forced id on create,
            // so the identifier has to travel as an attribute (ADR-0058).
            ["attributes"] = new JsonObject { ["roomy_user_id"] = new JsonArray(userIdentifier.Value.ToString()) },
            ["username"] = email.Value,
            ["email"] = email.Value,
            ["firstName"] = displayName.Value,
            ["enabled"] = true,
            ["emailVerified"] = true,
            ["credentials"] = new JsonArray(
                new JsonObject
                {
                    ["type"] = "password",
                    ["value"] = initialPassword,
                    ["temporary"] = false,
                }),
        };

        var sending = await SendAsAdminAsync(HttpMethod.Post, "users", body, cancellationToken).ConfigureAwait(false);
        if (sending.IsFailure) return sending.Error;

        using var response = sending.Value;

        if (response.StatusCode == HttpStatusCode.Created)
        {
            if (SubjectFrom(response.Headers.Location) is { } subject) return subject;

            logger.LogWarning(
                "Keycloak created an account for user {UserIdentifier} but did not say which one, so it cannot be removed and may be left without its roles.",
                userIdentifier.Value);
            return new Error(IdentityProviderErrorCodes.ProviderError, "The identity provider did not identify the new account.");
        }

        if (response.StatusCode == HttpStatusCode.Conflict) return Error.Conflict(IdentityProviderErrorCodes.EmailTaken, "An account already exists for this email.");
        if (response.StatusCode == HttpStatusCode.BadRequest) return Error.Validation(IdentityProviderErrorCodes.PasswordRejected, "The initial password does not satisfy the policy.");

        return ProviderError(response);
    }

    private static KeycloakSubjectIdentifier? SubjectFrom(Uri? location) =>
        Guid.TryParse(location?.OriginalString.TrimEnd('/').Split('/')[^1], out var identifier)
            ? KeycloakSubjectIdentifier.TryParse(identifier)
            : null;

    private async Task<Result> AssignRealmRolesAsync(KeycloakSubjectIdentifier subject, string[] roleNames, CancellationToken cancellationToken)
    {
        var representations = new JsonArray();
        foreach (var roleName in roleNames)
        {
            var representation = await FetchRealmRoleAsync(roleName, cancellationToken).ConfigureAwait(false);
            if (representation.IsFailure) return representation.Error;

            representations.Add(representation.Value);
        }

        var sending = await SendAsAdminAsync(HttpMethod.Post, $"users/{subject.Value}/role-mappings/realm", representations, cancellationToken).ConfigureAwait(false);
        if (sending.IsFailure) return sending.Error;

        using var response = sending.Value;
        return response.IsSuccessStatusCode ? Result.Success() : ProviderError(response);
    }

    private async Task<Result<JsonNode>> FetchRealmRoleAsync(string roleName, CancellationToken cancellationToken)
    {
        var sending = await SendAsAdminAsync(HttpMethod.Get, $"roles/{roleName}", content: null, cancellationToken).ConfigureAwait(false);
        if (sending.IsFailure) return sending.Error;

        using var response = sending.Value;
        if (!response.IsSuccessStatusCode) return ProviderError(response);

        var reading = await ReadAsync<RealmRoleAnswer>(response, cancellationToken).ConfigureAwait(false);
        if (reading.IsFailure) return reading.Error;

        var role = reading.Value;
        if (role.Identifier is null || role.Name is null) return UnexpectedAnswer();

        return new JsonObject { ["id"] = role.Identifier, ["name"] = role.Name };
    }

    private async Task TryRemovePartialUserAsync(KeycloakSubjectIdentifier subject)
    {
        try
        {
            await RemovePartialUserAsync(subject).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Already logged. The exception that made the removal necessary must reach the caller instead.
        }
    }

    private async Task RemovePartialUserAsync(KeycloakSubjectIdentifier subject)
    {
        try
        {
            // Not the caller's token: a cancelled provisioning would otherwise always leave the account behind.
            var sending = await SendAsAdminAsync(HttpMethod.Delete, $"users/{subject.Value}", content: null, CancellationToken.None).ConfigureAwait(false);
            if (sending.IsFailure)
            {
                logger.LogWarning(
                    "Keycloak account {SubjectId} was left without its roles: {Reason}",
                    subject.Value,
                    sending.Error.Message);
                return;
            }

            using var response = sending.Value;
            if (response.IsSuccessStatusCode) return;

            logger.LogWarning(
                "Keycloak account {SubjectId} was left without its roles: removing it was answered with status {StatusCode}.",
                subject.Value,
                (int)response.StatusCode);
        }
        catch (Exception)
        {
            logger.LogWarning(
                "Keycloak account {SubjectId} may be left without its roles: the request to remove it got no answer.",
                subject.Value);
            throw;
        }
    }

    private async Task<Result<HttpResponseMessage>> SendAsAdminAsync(HttpMethod method, string realmPath, JsonNode? content, CancellationToken cancellationToken)
    {
        var token = await adminTokens.GetAsync(RequestAdminTokenAsync, cancellationToken).ConfigureAwait(false);
        if (token.IsFailure) return token.Error;

        var response = await SendAsync(method, realmPath, content, token.Value, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.Unauthorized) return response;

        response.Dispose();
        adminTokens.Discard(token.Value);

        var freshToken = await adminTokens.GetAsync(RequestAdminTokenAsync, cancellationToken).ConfigureAwait(false);
        if (freshToken.IsFailure) return freshToken.Error;

        return await SendAsync(method, realmPath, content, freshToken.Value, cancellationToken).ConfigureAwait(false);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string realmPath,
        JsonNode? content,
        KeycloakAdminToken token,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"admin/realms/{options.Realm}/{realmPath}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Value);

        if (content is not null)
        {
            request.Content = new StringContent(content.ToJsonString(), Encoding.UTF8, "application/json");
        }

        return await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<KeycloakAdminToken>> RequestAdminTokenAsync(CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"realms/{options.AdminRealm}/protocol/openid-connect/token")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = options.AdminClientId,
                ["username"] = options.AdminUsername,
                ["password"] = options.AdminPassword,
            }),
        };

        var requestedAt = timeProvider.GetUtcNow();
        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return ProviderError(response);

        var reading = await ReadAsync<AdminTokenAnswer>(response, cancellationToken).ConfigureAwait(false);
        if (reading.IsFailure) return reading.Error;

        var answer = reading.Value;
        if (string.IsNullOrEmpty(answer.AccessToken)) return UnexpectedAnswer();

        return new KeycloakAdminToken(answer.AccessToken, requestedAt.AddSeconds(answer.ExpiresInSeconds));
    }

    private static async Task<Result<TAnswer>> ReadAsync<TAnswer>(HttpResponseMessage response, CancellationToken cancellationToken)
        where TAnswer : class
    {
        try
        {
            var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            var answer = await JsonSerializer.DeserializeAsync<TAnswer>(body, cancellationToken: cancellationToken).ConfigureAwait(false);
            return answer is null ? UnexpectedAnswer() : answer;
        }
        catch (JsonException)
        {
            return UnexpectedAnswer();
        }
    }

    private static Error UnexpectedAnswer() =>
        new(IdentityProviderErrorCodes.ProviderError, "The identity provider returned an unexpected answer.");

    private static Error ProviderError(HttpResponseMessage response) =>
        new(IdentityProviderErrorCodes.ProviderError, $"The identity provider returned status {(int)response.StatusCode}.");
}
