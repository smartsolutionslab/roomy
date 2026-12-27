using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using SmartSolutionsLab.Roomy.Infrastructure.Authentication;
using SmartSolutionsLab.Roomy.SharedKernel.Guards;

namespace SmartSolutionsLab.Roomy.Gateway.Authentication;

public static class BffAuthenticationExtensions
{
    public const string CookieScheme = "RoomyBff";
    public const string OidcScheme = OpenIdConnectDefaults.AuthenticationScheme;

    public static IServiceCollection AddBffAuthentication(this IServiceCollection services)
    {
        Ensure.That((IServiceCollection?)services).IsNotNull();

        services.AddOptions<KeycloakOidcOptions>()
            .BindConfiguration(KeycloakOidcOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(configure =>
            {
                configure.DefaultScheme = CookieScheme;
                configure.DefaultChallengeScheme = CookieScheme;
            })
            .AddCookie(CookieScheme, ConfigureCookie)
            .AddOpenIdConnect(OidcScheme, ConfigureOpenIdConnect);

        services.AddOptions<OpenIdConnectOptions>(OidcScheme)
            .Configure<IOptions<KeycloakOidcOptions>>(ApplyKeycloakOptions);

        services.AddHttpClient(BffTokenRefresher.HttpClientName);

        services.AddMemoryCache();
        services.AddSingleton<ITicketStore, MemoryTicketStore>();
        services.AddOptions<CookieAuthenticationOptions>(CookieScheme)
            .Configure<ITicketStore>((options, ticketStore) => options.SessionStore = ticketStore);

        services.AddAuthorization();

        return services;
    }

    private static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = "__Host-roomy.bff";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.SlidingExpiration = true;

        options.Events.OnValidatePrincipal = BffTokenRefresher.ValidateOrRefreshAsync;

        options.Events.OnRedirectToLogin = context => ReplyWithStatus(context, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => ReplyWithStatus(context, StatusCodes.Status403Forbidden);
    }

    private static void ConfigureOpenIdConnect(OpenIdConnectOptions options)
    {
        options.SignInScheme = CookieScheme;

        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;

        options.SaveTokens = true;
        options.GetClaimsFromUserInfoEndpoint = true;
        options.MapInboundClaims = false;

        options.Scope.Clear();
        options.Scope.Add(OpenIdConnectScope.OpenIdProfile);
        options.Scope.Add("email");

        options.TokenValidationParameters.NameClaimType = JwtRegisteredClaimNames.PreferredUsername;
        options.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;

        options.Events.OnTokenValidated = context =>
        {
            KeycloakRealmRoles.AddRoleClaims(context.Principal);
            return Task.CompletedTask;
        };

        // Without a gateway session there is no ID token. Keycloak then only accepts the return address together with the client.
        options.Events.OnRedirectToIdentityProviderForSignOut = context =>
        {
            context.ProtocolMessage.ClientId = context.Options.ClientId;
            return Task.CompletedTask;
        };
    }

    private static void ApplyKeycloakOptions(OpenIdConnectOptions options, IOptions<KeycloakOidcOptions> keycloakOptions)
    {
        var keycloak = keycloakOptions.Value;

        options.Authority = keycloak.RealmUrl;
        options.ClientId = keycloak.ClientId;
        options.ClientSecret = keycloak.ClientSecret;
        options.RequireHttpsMetadata = keycloak.RequireHttpsMetadata;
    }

    private static Task ReplyWithStatus(Microsoft.AspNetCore.Authentication.RedirectContext<CookieAuthenticationOptions> context, int statusCode)
    {
        context.Response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
