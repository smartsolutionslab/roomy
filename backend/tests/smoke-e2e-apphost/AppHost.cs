using Aspire.Hosting.Dotnet;

// The whole of Roomy for the Playwright smoke test (frontend/apps/web-e2e), which starts and stops this program.
// Every resource log goes to standard output, so one file holds the evidence of a failed run.
var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions
{
    Args = args,
    DisableDashboard = true,
    EnableResourceLogging = true,
    DeveloperCertificateDefaultHttpsTerminationEnabled = false,
});

const string CompanyId = "0199a0b0-0000-7000-8000-000000000001";
const string DemoPassword = "Test1234!";
const string BffClientSecret = "smoke-test-only-bff-secret";

var postgres = builder.AddPostgres(
    "postgres",
    userName: builder.AddParameter("postgres-username", "postgres"),
    password: builder.AddParameter("postgres-password", "smoke-test-only-password"));

var identityDatabase = postgres.AddDatabase("identity");
var organizationDatabase = postgres.AddDatabase("organization");
var attendanceDatabase = postgres.AddDatabase("attendance");

var rabbitmq = builder.AddRabbitMQ(
    "rabbitmq",
    userName: builder.AddParameter("rabbitmq-username", "guest"),
    password: builder.AddParameter("rabbitmq-password", "smoke-test-only-password"));

var keycloakUser = builder.AddParameter("keycloak-username", "admin");
var keycloakPassword = builder.AddParameter("keycloak-password", "admin-test-only-password");
var keycloak = builder.AddKeycloak("keycloak", adminUsername: keycloakUser, adminPassword: keycloakPassword)
    .WithRealmImport("../../apps/gateway/keycloak")
    .WithEnvironment("ROOMY_BFF_CLIENT_SECRET", BffClientSecret);

var dbMigrator = builder.AddDotnetProject("db-migrator", "../../apps/db-migrator/Roomy.DbMigrator.csproj")
    .WithReference(identityDatabase).WaitFor(identityDatabase)
    .WithReference(organizationDatabase).WaitFor(organizationDatabase)
    .WithReference(attendanceDatabase).WaitFor(attendanceDatabase);

var devSeeder = builder.AddDotnetProject("dev-seeder", "../../apps/dev-seeder/Roomy.DevSeeder.csproj")
    .WithReference(identityDatabase)
    .WithReference(organizationDatabase)
    .WithReference(attendanceDatabase)
    .WaitForCompletion(dbMigrator)
    .WithKeycloak(keycloak)
    .WithKeycloakAdmin(keycloakUser, keycloakPassword)
    .WithEnvironment("Seed__CompanyId", CompanyId)
    .WithEnvironment("Seed__EmployeePassword", DemoPassword)
    .WithCredentialEncryption();

var identityApi = builder.AddDotnetProject("identity-api", "../../apps/identity-api/Roomy.Identity.Api.csproj")
    .WithReference(identityDatabase).WaitForCompletion(dbMigrator)
    .AsApi(rabbitmq)
    .WithKeycloak(keycloak)
    .WithKeycloakAdmin(keycloakUser, keycloakPassword)
    .WithCredentialEncryption();

// Organization creates a company of its own when it finds none, with an identifier that attendance does not know.
// Starting it after the seeder leaves the seeded company as the only one.
var organizationApi = builder.AddDotnetProject("organization-api", "../../apps/organization-api/Roomy.Organization.Api.csproj")
    .WithReference(organizationDatabase).WaitForCompletion(devSeeder)
    .AsApi(rabbitmq)
    .WithKeycloak(keycloak)
    .WithEnvironment("Company__Name", "Roomy")
    .WithEnvironment("DefaultAdmin__Email", "admin@roomy.local")
    .WithEnvironment("DefaultAdmin__DisplayName", "Default Admin")
    .WithEnvironment("DefaultAdmin__InitialPassword", DemoPassword)
    .WithCredentialEncryption();

var attendanceApi = builder.AddDotnetProject("attendance-api", "../../apps/attendance-api/Roomy.Attendance.Api.csproj")
    .WithReference(attendanceDatabase).WaitForCompletion(devSeeder)
    .AsApi(rabbitmq)
    .WithKeycloak(keycloak)
    .WithEnvironment("Attendance__CompanyId", CompanyId);

// The production build of the SPA, on the port to which the gateway's Development route sends every other request.
var web = builder.AddExecutable(
        "web", "pnpm", "../../..",
        "exec", "vite", "preview", "--outDir", "dist/apps/web/browser",
        "--host", "127.0.0.1", "--port", "4200", "--strictPort")
    .WithHttpEndpoint(port: 4200, targetPort: 4200, isProxied: false)
    .WithHttpHealthCheck("/");

// The https profile fixes the address https://localhost:7443, the only one the realm accepts for a sign-in.
// The gateway starts last, so an answer from it means that the stack is up.
_ = builder.AddDotnetProject(
        "gateway", "../../apps/gateway/Roomy.Gateway.csproj", options => options.LaunchProfileName = "https")
    .WithReference(keycloak).WaitFor(keycloak)
    .WithReference(identityApi).WaitFor(identityApi)
    .WithReference(organizationApi).WaitFor(organizationApi)
    .WithReference(attendanceApi).WaitFor(attendanceApi)
    .WaitFor(web)
    .WithEnvironment("Authentication__Keycloak__Authority", keycloak.GetEndpoint("http"))
    .WithEnvironment("Authentication__Keycloak__ClientSecret", BffClientSecret);

builder.Build().Run();

internal static class SmokeStackExtensions
{
    // Without a health check a project counts as healthy once its process runs. The web server of an API starts after
    // Wolverine has declared the queues and registered the consumers, so once /alive answers the service misses no event.
    public static IResourceBuilder<DotnetProjectResource> AsApi(
        this IResourceBuilder<DotnetProjectResource> builder,
        IResourceBuilder<RabbitMQServerResource> rabbitmq) =>
        builder
            .WithHttpEndpoint()
            .WithHttpHealthCheck("/alive")
            .WithReference(rabbitmq).WaitFor(rabbitmq)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development");

    public static IResourceBuilder<DotnetProjectResource> WithKeycloak(
        this IResourceBuilder<DotnetProjectResource> builder,
        IResourceBuilder<KeycloakResource> keycloak) =>
        builder
            .WithReference(keycloak).WaitFor(keycloak)
            .WithEnvironment("Keycloak__BaseAddress", keycloak.GetEndpoint("http"))
            .WithEnvironment("Keycloak__Realm", "roomy");

    public static IResourceBuilder<DotnetProjectResource> WithKeycloakAdmin(
        this IResourceBuilder<DotnetProjectResource> builder,
        IResourceBuilder<ParameterResource> username,
        IResourceBuilder<ParameterResource> password) =>
        builder
            .WithEnvironment("Keycloak__AdminUsername", username)
            .WithEnvironment("Keycloak__AdminPassword", password);

    // Organization encrypts the initial credential and identity decrypts it with the same key (ADR-0063).
    public static IResourceBuilder<DotnetProjectResource> WithCredentialEncryption(this IResourceBuilder<DotnetProjectResource> builder) =>
        builder
            .WithEnvironment("CredentialEncryption__ActiveKeyId", "test")
            .WithEnvironment("CredentialEncryption__Keys__test", "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=");
}
