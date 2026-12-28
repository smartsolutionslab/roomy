using Aspire.Hosting.Dotnet;
using Scalar.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var postgresUser = builder.AddParameter("postgres-username", "postgres", publishValueAsDefault: true);
var postgresPassword = builder.AddParameter(
    "postgres-password", GeneratedSecret(), secret: true, persist: true);

var postgres = builder.AddPostgres("postgres", userName: postgresUser, password: postgresPassword)
    .WithDataVolume("roomy-postgres-data")
    .WithContainerName("roomy-postgres")
    .WithLifetime(ContainerLifetime.Persistent);

var identityDatabase = postgres.AddDatabase("identity");

var organizationDatabase = postgres.AddDatabase("organization");

var attendanceDatabase = postgres.AddDatabase("attendance");

var rabbitUser = builder.AddParameter("rabbitmq-username", "guest", publishValueAsDefault: true);
var rabbitPassword = builder.AddParameter(
    "rabbitmq-password", GeneratedSecret(), secret: true, persist: true);

var rabbitmq = builder.AddRabbitMQ("rabbitmq", userName: rabbitUser, password: rabbitPassword)
    .WithDataVolume("roomy-rabbitmq-data")
    .WithContainerName("roomy-rabbitmq")
    .WithManagementPlugin()
    .WithLifetime(ContainerLifetime.Persistent);

var keycloakUser = builder.AddParameter("keycloak-username", "admin", publishValueAsDefault: true);
var keycloakPassword = builder.AddParameter(
    "keycloak-password", GeneratedSecret(), secret: true, persist: true);

// The next three have fixed development values in appsettings.Development.json, so a local start needs no setup.
// Override them with `Parameters:<name>` (user secrets, environment variable or command line).

// Shared password for the seeded demo accounts (DefaultAdmin + seeded employees), fixed so local sign-in is
// predictable.
var demoPassword = builder.AddParameter("demo-password", secret: true);

// Shared AES-GCM key for encrypting the initial employee credential on the bus (ADR-0063): organization
// encrypts before publishing and identity decrypts at the Keycloak call with the SAME key, so no plaintext
// credential reaches the outbox, broker, or inbox.
var credentialEncryptionKey = builder.AddParameter("credential-encryption-key", secret: true);

// The gateway signs in to Keycloak with this secret, and the realm import gives it to the client. Keycloak imports a
// realm only once, so a changed value needs a new Keycloak volume or the same change in Keycloak.
var bffClientSecret = builder.AddParameter("bff-client-secret", secret: true);

// The identifier of the one company, shared by organization, attendance and the dev seeder.
const string SeedCompanyId = "0199a0b0-0000-7000-8000-000000000001";

var keycloak = builder.AddKeycloak("keycloak", adminUsername: keycloakUser, adminPassword: keycloakPassword)
    .WithDataVolume("roomy-keycloak-data")
    .WithContainerName("roomy-keycloak")
    .WithRealmImport("../gateway/keycloak")
    .WithEnvironment("ROOMY_BFF_CLIENT_SECRET", bffClientSecret)
    .WithLifetime(ContainerLifetime.Persistent);

builder.AddExecutable(
        "web",
        OperatingSystem.IsWindows() ? "pnpm.cmd" : "pnpm",
        "../../..",
        "nx", "serve", "web", "--port", "4200", "--host", "127.0.0.1")
    .WithHttpEndpoint(port: 4200, targetPort: 4200, isProxied: false)
    .WithExplicitStart();

var dbMigrator = builder.AddDotnetProject("db-migrator", "../db-migrator/Roomy.DbMigrator.csproj")
    .WithReference(identityDatabase).WaitFor(identityDatabase)
    .WithReference(organizationDatabase).WaitFor(organizationDatabase)
    .WithReference(attendanceDatabase).WaitFor(attendanceDatabase);

var identityApi = builder.AddDotnetProject("identity-api", "../identity-api/Roomy.Identity.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(identityDatabase).WaitForCompletion(dbMigrator)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithReference(keycloak).WaitFor(keycloak)
    .WithKeycloakConnection(keycloak)
    .WithEnvironment("Keycloak__AdminUsername", keycloakUser)
    .WithEnvironment("Keycloak__AdminPassword", keycloakPassword)
    .WithCredentialEncryption(credentialEncryptionKey);

// Wait for Keycloak so organization-api starts alongside identity-api (which also waits for it),
// not 30-60s earlier: the startup DefaultAdminSeeder must not publish EmployeeHired before identity
// has declared its queue binding, or the fanout exchange drops it and the admin never provisions (#189).
var organizationApi = builder.AddDotnetProject("organization-api", "../organization-api/Roomy.Organization.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(organizationDatabase).WaitForCompletion(dbMigrator)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithReference(keycloak).WaitFor(keycloak)
    .WithKeycloakConnection(keycloak)
    .WithEnvironment("Company__Id", SeedCompanyId)
    .WithEnvironment("Company__Name", "Roomy")
    .WithEnvironment("DefaultAdmin__Email", "admin@roomy.local")
    .WithEnvironment("DefaultAdmin__DisplayName", "Default Admin")
    .WithEnvironment("DefaultAdmin__InitialPassword", demoPassword)
    .WithCredentialEncryption(credentialEncryptionKey);

var attendanceApi = builder.AddDotnetProject("attendance-api", "../attendance-api/Roomy.Attendance.Api.csproj")
    .WithHttpEndpoint()
    .WithReference(attendanceDatabase).WaitForCompletion(dbMigrator)
    .WithReference(rabbitmq).WaitFor(rabbitmq)
    .WithReference(keycloak)
    .WithKeycloakConnection(keycloak)
    .WithEnvironment("Attendance__CompanyId", SeedCompanyId);

_ = builder.AddDotnetProject("dev-seeder", "../dev-seeder/Roomy.DevSeeder.csproj")
    .WithExplicitStart()
    .WithReference(identityDatabase)
    .WithReference(organizationDatabase)
    .WithReference(attendanceDatabase)
    .WithReference(keycloak).WaitFor(keycloak)
    .WaitForCompletion(dbMigrator)
    .WithKeycloakConnection(keycloak)
    .WithEnvironment("Keycloak__AdminUsername", keycloakUser)
    .WithEnvironment("Keycloak__AdminPassword", keycloakPassword)
    .WithEnvironment("Seed__CompanyId", SeedCompanyId)
    .WithEnvironment("Seed__EmployeePassword", demoPassword)
    .WithCredentialEncryption(credentialEncryptionKey);

// Keycloak accepts only this address as the return address of the sign-in, so the port is fixed.
const int ApiReferencePort = 7444;

_ = builder.AddScalarApiReference("scalar", ApiReferencePort)
    .WaitFor(keycloak)
    .WithApiReference(identityApi, SignInWithKeycloakAsync)
    .WithApiReference(organizationApi, SignInWithKeycloakAsync)
    .WithApiReference(attendanceApi, SignInWithKeycloakAsync);

foreach (var api in new[] { identityApi, organizationApi, attendanceApi })
{
    api.WithUrlForEndpoint("http", _ => new ResourceUrlAnnotation
    {
        Url = "/openapi/v1.json",
        DisplayText = "OpenAPI",
    });
}

var gateway = builder.AddDotnetProject(
        "gateway", "../gateway/Roomy.Gateway.csproj", options => options.LaunchProfileName = "https")
    .WithReference(keycloak)
    .WaitFor(keycloak)
    .WithEnvironment("Authentication__Keycloak__Authority", keycloak.GetEndpoint("http"))
    .WithEnvironment("Authentication__Keycloak__ClientSecret", bffClientSecret)
    .WithReference(identityApi)
    .WaitFor(identityApi)
    .WithReference(organizationApi)
    .WaitFor(organizationApi)
    .WithReference(attendanceApi)
    .WaitFor(attendanceApi)
    .WithExternalHttpEndpoints();

// The BFF login only completes over HTTPS (__Host- session cookie + SameSite=None form_post correlation
// cookie both require Secure), so the gateway redirects plain-http callers to its external HTTPS port.
// Behind the Aspire/DCP proxy Kestrel can't infer that port, so feed it in from the endpoint itself.
gateway.WithEnvironment("HttpsRedirection__HttpsPort", gateway.GetEndpoint("https").Property(EndpointProperty.Port));

builder.Build().Run();

// The browser opens the Keycloak sign-in at the address in the OpenAPI document. The token request goes through the
// proxy in the Scalar container, which cannot reach that localhost address, so it gets the one of the container network.
async Task SignInWithKeycloakAsync(ScalarOptions options, CancellationToken cancellationToken)
{
    var keycloakAddress = await keycloak.GetEndpoint("http", KnownNetworkIdentifiers.DefaultAspireContainerNetwork)
        .GetValueAsync(cancellationToken);

    options
        .AddAuthorizationCodeFlow("keycloak", flow => flow
            .WithClientId("roomy-scalar")
            .WithPkce(Pkce.Sha256)
            .WithRedirectUri($"http://localhost:{ApiReferencePort}/")
            .WithTokenUrl($"{keycloakAddress}/realms/{AppHostKeycloakExtensions.Realm}/protocol/openid-connect/token"))
        .AddPreferredSecuritySchemes("keycloak");
}

static GenerateParameterDefault GeneratedSecret() => new() { MinLength = 24, Special = false };

internal static class AppHostKeycloakExtensions
{
    public const string Realm = "roomy";

    public static IResourceBuilder<DotnetProjectResource> WithKeycloakConnection(
        this IResourceBuilder<DotnetProjectResource> builder,
        IResourceBuilder<KeycloakResource> keycloak) =>
        builder
            .WithEnvironment("Keycloak__BaseAddress", keycloak.GetEndpoint("http"))
            .WithEnvironment("Keycloak__Realm", Realm);

    public static IResourceBuilder<DotnetProjectResource> WithCredentialEncryption(
        this IResourceBuilder<DotnetProjectResource> builder,
        IResourceBuilder<ParameterResource> key) =>
        builder
            .WithEnvironment("CredentialEncryption__ActiveKeyId", "dev")
            .WithEnvironment("CredentialEncryption__Keys__dev", key);
}
