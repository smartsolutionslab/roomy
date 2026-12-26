using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Shouldly;
using SmartSolutionsLab.Roomy.Application.Contracts.Integration;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Contracts.Organization;
using SmartSolutionsLab.Roomy.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Organization.Api;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Results;
using SmartSolutionsLab.Roomy.TestSupport;
using Request = SmartSolutionsLab.Roomy.Organization.Api.Endpoints.Request;
using Response = SmartSolutionsLab.Roomy.Organization.Api.Endpoints.Response;
namespace SmartSolutionsLab.Roomy.Organization.IntegrationTests;

public sealed class OfficeEndpointsTests : IClassFixture<PostgresDatabaseFixture>, IDisposable
{
    private readonly WebApplicationFactory<OrganizationApiHost> app;

    public OfficeEndpointsTests(PostgresDatabaseFixture fixture)
    {
        SeedCompany(fixture);

        app = new WebApplicationFactory<OrganizationApiHost>().WithWebHostBuilder(webHost =>
        {
            webHost.UseSetting("ConnectionStrings:organization", fixture.ConnectionString);
            webHost.UseSetting("ConnectionStrings:rabbitmq", "amqp://guest:guest@localhost:5672");
            webHost.UseSetting("Keycloak:BaseAddress", "http://keycloak.localhost");
            webHost.UseSetting("Keycloak:Realm", "roomy");
            webHost.UseSetting("Company:Name", "Roomy Test Company");
            webHost.UseSetting("DefaultAdmin:Email", "default-admin@roomy.test");
            webHost.UseSetting("DefaultAdmin:DisplayName", "Default Admin");
            webHost.UseSetting("DefaultAdmin:InitialPassword", "default-admin-password");

            webHost.ConfigureTestServices(services =>
            {
                services.RemoveAll<IHostedService>();
                services.RemoveAll<IIntegrationEventOutbox>();
                services.AddScoped<IIntegrationEventOutbox, SavingOnlyOutbox>();
                services.AddAuthentication(TestAuthHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
            });
        });
    }

    private static void SeedCompany(PostgresDatabaseFixture fixture)
    {
        using var context = fixture.CreateContext();
        if (context.Set<Company>().Any()) return;

        context.Add(Company.Create(CompanyName.From("Roomy Test Company")));
        context.SaveChanges();
    }

    private sealed class SavingOnlyOutbox : IIntegrationEventOutbox
    {
        public Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
            => context.SaveChangesAsync(cancellationToken);
    }

    private HttpClient ClientWithRoles(params string[] roles) => ClientWithRoles(app, roles);

    private static HttpClient ClientWithRoles(WebApplicationFactory<OrganizationApiHost> host, params string[] roles)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubjectHeader, Guid.NewGuid().ToString());
        if (roles.Length > 0)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));
        }

        return client;
    }

    private static Request.CreateOffice OfficeNamed(string name) => new(name, "Berlin");

    [Fact]
    public async Task An_administrator_creates_an_office()
    {
        var response = await ClientWithRoles("employee", "administrator")
            .PostAsJsonAsync("/offices", OfficeNamed($"HQ-{Guid.NewGuid():N}"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var office = await response.Content.ReadFromJsonAsync<Response.Office>(TestContext.Current.CancellationToken);
        office.ShouldNotBeNull();
        office.Capacity.ShouldBe(0);
        office.Rooms.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_employee_cannot_create_an_office()
    {
        var response = await ClientWithRoles("employee")
            .PostAsJsonAsync("/offices", OfficeNamed("Forbidden"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_unauthenticated_request_is_rejected()
    {
        var response = await app.CreateClient()
            .PostAsJsonAsync("/offices", OfficeNamed("NoSession"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_blank_name_is_rejected()
    {
        var response = await ClientWithRoles("administrator")
            .PostAsJsonAsync("/offices", new Request.CreateOffice("   ", "Berlin"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_duplicate_office_name_is_rejected()
    {
        var name = $"Duplicate-{Guid.NewGuid():N}";
        var administrator = ClientWithRoles("administrator");

        (await administrator.PostAsJsonAsync("/offices", OfficeNamed(name), TestContext.Current.CancellationToken))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var second = await administrator
            .PostAsJsonAsync("/offices", OfficeNamed(name), TestContext.Current.CancellationToken);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var body = await second.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        body.ShouldNotBeNull().Code.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Created_offices_are_listed_and_fetchable_by_id()
    {
        var administrator = ClientWithRoles("administrator");
        var created = await administrator.PostAsJsonAsync("/offices", OfficeNamed($"Listed-{Guid.NewGuid():N}"), TestContext.Current.CancellationToken);
        var office = await created.Content.ReadFromJsonAsync<Response.Office>(TestContext.Current.CancellationToken);
        office.ShouldNotBeNull();

        var byId = await administrator.GetAsync($"/offices/{office.Id}", TestContext.Current.CancellationToken);
        byId.StatusCode.ShouldBe(HttpStatusCode.OK);

        var all = await administrator.GetFromJsonAsync<Response.Office[]>("/offices", TestContext.Current.CancellationToken);
        all.ShouldNotBeNull();
        all.ShouldContain(entry => entry.Id == office.Id);
    }

    private async Task<Response.Office> CreateOfficeAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/offices", OfficeNamed(name), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var office = await response.Content.ReadFromJsonAsync<Response.Office>(TestContext.Current.CancellationToken);
        office.ShouldNotBeNull();
        return office;
    }

    [Fact]
    public async Task An_administrator_adds_a_room_and_the_office_capacity_reflects_it()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"WithRooms-{Guid.NewGuid():N}");

        var response = await administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 8), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var room = await response.Content.ReadFromJsonAsync<Response.Room>(TestContext.Current.CancellationToken);
        room.ShouldNotBeNull();
        room.Capacity.ShouldBe(8);

        var reloaded = await administrator.GetFromJsonAsync<Response.Office>($"/offices/{office.Id}", TestContext.Current.CancellationToken);
        reloaded.ShouldNotBeNull();
        reloaded.Capacity.ShouldBe(8);
        reloaded.Rooms.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_room_capacity_below_one_is_rejected()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"BadCapacity-{Guid.NewGuid():N}");

        var response = await administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 0), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_duplicate_room_name_is_rejected()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"DupRoom-{Guid.NewGuid():N}");
        await administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 8), TestContext.Current.CancellationToken);

        var response = await administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 4), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_room_that_is_gone_when_it_is_read_back_is_not_found_with_an_error_body()
    {
        var office = await CreateOfficeAsync(ClientWithRoles("administrator"), $"RoomGone-{Guid.NewGuid():N}");
        using var roomGone = app.WithWebHostBuilder(webHost => webHost.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICommandHandler<AddRoomToOffice, RoomIdentifier>>();
            services.AddSingleton<ICommandHandler<AddRoomToOffice, RoomIdentifier>, RoomGoneAfterAddingHandler>();
        }));

        var response = await ClientWithRoles(roomGone, "administrator")
            .PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 8), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var error = await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        error.ShouldNotBeNull().Code.ShouldBe("office.room_not_found");
        error.Message.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task An_employee_cannot_add_a_room()
    {
        var office = await CreateOfficeAsync(ClientWithRoles("administrator"), $"RoomAuthz-{Guid.NewGuid():N}");

        var response = await ClientWithRoles("employee").PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 8), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task An_administrator_renames_an_office()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"Rename-{Guid.NewGuid():N}");
        var newName = $"Renamed-{Guid.NewGuid():N}";

        var response = await administrator.PatchAsJsonAsync($"/offices/{office.Id}/name", new Request.RenameOffice(newName), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<Response.Office>(TestContext.Current.CancellationToken);
        updated.ShouldNotBeNull();
        updated.Name.ShouldBe(newName);
    }

    [Fact]
    public async Task Renaming_an_office_to_an_existing_name_is_rejected()
    {
        var administrator = ClientWithRoles("administrator");
        var taken = await CreateOfficeAsync(administrator, $"Taken-{Guid.NewGuid():N}");
        var other = await CreateOfficeAsync(administrator, $"Other-{Guid.NewGuid():N}");

        var response = await administrator.PatchAsJsonAsync($"/offices/{other.Id}/name", new Request.RenameOffice(taken.Name), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task An_administrator_changes_an_office_location()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"Relocate-{Guid.NewGuid():N}");

        var response = await administrator.PatchAsJsonAsync($"/offices/{office.Id}/location", new Request.RelocateOffice("Munich"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<Response.Office>(TestContext.Current.CancellationToken);
        updated.ShouldNotBeNull();
        updated.Location.ShouldBe("Munich");
    }

    [Fact]
    public async Task An_administrator_renames_a_room()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"RenameRoom-{Guid.NewGuid():N}");
        var added = await administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 8), TestContext.Current.CancellationToken);
        var room = await added.Content.ReadFromJsonAsync<Response.Room>(TestContext.Current.CancellationToken);
        room.ShouldNotBeNull();

        var response = await administrator.PatchAsJsonAsync($"/offices/{office.Id}/rooms/{room.Id}/name", new Request.RenameRoom("Polaris"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<Response.Office>(TestContext.Current.CancellationToken);
        updated.ShouldNotBeNull();
        updated.Rooms.ShouldContain(entry => entry.Name == "Polaris");
    }

    [Fact]
    public async Task Renaming_an_unknown_room_is_not_found()
    {
        var administrator = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(administrator, $"NoRoom-{Guid.NewGuid():N}");

        var response = await administrator.PatchAsJsonAsync($"/offices/{office.Id}/rooms/{Guid.NewGuid()}/name", new Request.RenameRoom("Polaris"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var body = await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        body.ShouldNotBeNull().Code.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Renaming_an_office_that_is_renamed_meanwhile_is_rejected_as_a_conflict()
    {
        var office = await CreateOfficeAsync(ClientWithRoles("administrator"), $"Contested-{Guid.NewGuid():N}");
        using var contested = AppWithOutbox<OfficeRenamedMeanwhileOutbox>();

        var response = await ClientWithRoles(contested, "administrator").PatchAsJsonAsync($"/offices/{office.Id}/name", new Request.RenameOffice($"Late-{Guid.NewGuid():N}"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var body = await response.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken);
        body.ShouldNotBeNull().Code.ShouldBe("concurrent_change");
    }

    [Fact]
    public async Task Of_two_simultaneous_offices_with_the_same_name_the_second_is_rejected_as_taken()
    {
        var name = $"Simultaneous-{Guid.NewGuid():N}";
        using var simultaneous = AppWithOutbox<BothPastTheNameCheckOutbox>();
        var administrator = ClientWithRoles(simultaneous, "administrator");

        var responses = await Task.WhenAll(
            administrator.PostAsJsonAsync("/offices", OfficeNamed(name), TestContext.Current.CancellationToken),
            administrator.PostAsJsonAsync("/offices", OfficeNamed(name), TestContext.Current.CancellationToken));

        await OneShouldSucceedAndTheOtherBeRejectedAsync(
            responses, HttpStatusCode.Created, new ErrorDto("office.name_taken", $"An office named '{name}' already exists."));
        (await ListOfficesAsync(administrator)).Count(office => office.Name == name).ShouldBe(1);
    }

    [Fact]
    public async Task Of_two_simultaneous_office_renames_to_the_same_name_the_second_is_rejected_as_taken()
    {
        var name = $"Simultaneous-{Guid.NewGuid():N}";
        var first = await CreateOfficeAsync(ClientWithRoles("administrator"), $"First-{Guid.NewGuid():N}");
        var second = await CreateOfficeAsync(ClientWithRoles("administrator"), $"Second-{Guid.NewGuid():N}");
        using var simultaneous = AppWithOutbox<BothPastTheNameCheckOutbox>();
        var administrator = ClientWithRoles(simultaneous, "administrator");

        var responses = await Task.WhenAll(
            administrator.PatchAsJsonAsync($"/offices/{first.Id}/name", new Request.RenameOffice(name), TestContext.Current.CancellationToken),
            administrator.PatchAsJsonAsync($"/offices/{second.Id}/name", new Request.RenameOffice(name), TestContext.Current.CancellationToken));

        await OneShouldSucceedAndTheOtherBeRejectedAsync(
            responses, HttpStatusCode.OK, new ErrorDto("office.name_taken", $"An office named '{name}' already exists."));
        (await ListOfficesAsync(administrator)).Count(office => office.Name == name).ShouldBe(1);
    }

    [Fact]
    public async Task Of_two_simultaneous_rooms_with_the_same_name_the_second_is_rejected_as_taken()
    {
        var office = await CreateOfficeAsync(ClientWithRoles("administrator"), $"Rooms-{Guid.NewGuid():N}");
        using var simultaneous = AppWithOutbox<BothPastTheNameCheckOutbox>();
        var administrator = ClientWithRoles(simultaneous, "administrator");

        var responses = await Task.WhenAll(
            administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 8), TestContext.Current.CancellationToken),
            administrator.PostAsJsonAsync($"/offices/{office.Id}/rooms", new Request.AddRoom("Aurora", 4), TestContext.Current.CancellationToken));

        await OneShouldSucceedAndTheOtherBeRejectedAsync(
            responses, HttpStatusCode.Created, new ErrorDto("office.room_name_taken", "A room named 'Aurora' already exists in this office."));
        (await RoomNamesAsync(administrator, office.Id)).ShouldBe(["Aurora"]);
    }

    [Fact]
    public async Task Of_two_simultaneous_room_renames_to_the_same_name_the_second_is_rejected_as_taken()
    {
        var setup = ClientWithRoles("administrator");
        var office = await CreateOfficeAsync(setup, $"Rooms-{Guid.NewGuid():N}");
        var aurora = await AddRoomAsync(setup, office.Id, "Aurora");
        var borealis = await AddRoomAsync(setup, office.Id, "Borealis");
        using var simultaneous = AppWithOutbox<BothPastTheNameCheckOutbox>();
        var administrator = ClientWithRoles(simultaneous, "administrator");

        var responses = await Task.WhenAll(
            administrator.PatchAsJsonAsync($"/offices/{office.Id}/rooms/{aurora.Id}/name", new Request.RenameRoom("Polaris"), TestContext.Current.CancellationToken),
            administrator.PatchAsJsonAsync($"/offices/{office.Id}/rooms/{borealis.Id}/name", new Request.RenameRoom("Polaris"), TestContext.Current.CancellationToken));

        await OneShouldSucceedAndTheOtherBeRejectedAsync(
            responses, HttpStatusCode.OK, new ErrorDto("office.room_name_taken", "A room named 'Polaris' already exists in this office."));
        (await RoomNamesAsync(administrator, office.Id)).Count(roomName => roomName == "Polaris").ShouldBe(1);
    }

    [Fact]
    public async Task A_violation_of_another_unique_constraint_is_not_reported_as_a_taken_name()
    {
        using var contested = AppWithOutbox<OfficeIdentifierUsedMeanwhileOutbox>();

        var response = await ClientWithRoles(contested, "administrator")
            .PostAsJsonAsync("/offices", OfficeNamed($"Unique-{Guid.NewGuid():N}"), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
    }

    public void Dispose() => app.Dispose();

    private static async Task OneShouldSucceedAndTheOtherBeRejectedAsync(HttpResponseMessage[] responses, HttpStatusCode success, ErrorDto error)
    {
        responses.Select(response => response.StatusCode).ShouldBe([success, HttpStatusCode.Conflict], ignoreOrder: true);
        var rejected = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        (await rejected.Content.ReadFromJsonAsync<ErrorDto>(TestContext.Current.CancellationToken)).ShouldBe(error);
    }

    private static async Task<IReadOnlyList<Response.Office>> ListOfficesAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<IReadOnlyList<Response.Office>>("/offices", TestContext.Current.CancellationToken)).ShouldNotBeNull();

    private static async Task<IEnumerable<string>> RoomNamesAsync(HttpClient client, Guid officeId) =>
        (await client.GetFromJsonAsync<Response.Office>($"/offices/{officeId}", TestContext.Current.CancellationToken))
            .ShouldNotBeNull().Rooms.Select(room => room.Name);

    private static async Task<Response.Room> AddRoomAsync(HttpClient client, Guid officeId, string name)
    {
        var response = await client.PostAsJsonAsync($"/offices/{officeId}/rooms", new Request.AddRoom(name, 8), TestContext.Current.CancellationToken);
        return (await response.Content.ReadFromJsonAsync<Response.Room>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    private WebApplicationFactory<OrganizationApiHost> AppWithOutbox<TOutbox>()
        where TOutbox : class, IIntegrationEventOutbox =>
        app.WithWebHostBuilder(webHost => webHost.ConfigureTestServices(services =>
        {
            services.RemoveAll<IIntegrationEventOutbox>();
            services.AddSingleton<IIntegrationEventOutbox, TOutbox>();
        }));

    private sealed class OfficeRenamedMeanwhileOutbox : IIntegrationEventOutbox
    {
        public async Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
        {
            var office = integrationEvents.OfType<OfficeRenamed>().Single();
            await context.Database.ExecuteSqlAsync(
                $"UPDATE offices SET name = {office.OfficeId.ToString()}, name_version = name_version + 1 WHERE identifier = {office.OfficeId}",
                cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed class RoomGoneAfterAddingHandler : ICommandHandler<AddRoomToOffice, RoomIdentifier>
    {
        public Task<Result<RoomIdentifier>> HandleAsync(AddRoomToOffice command, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(RoomIdentifier.New()));
    }

    private sealed class BothPastTheNameCheckOutbox : IIntegrationEventOutbox
    {
        private readonly TaskCompletionSource bothArrived = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int arrived;

        public async Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref arrived) == 2) bothArrived.SetResult();
            await bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed class OfficeIdentifierUsedMeanwhileOutbox : IIntegrationEventOutbox
    {
        public async Task SaveAndPublishAsync(DbContext context, IReadOnlyCollection<IIntegrationEvent> integrationEvents, CancellationToken cancellationToken)
        {
            var office = integrationEvents.OfType<OfficeOpened>().Single();
            await context.Database.ExecuteSqlAsync(
                $"INSERT INTO offices (identifier, company_identifier, name, name_version, location) VALUES ({office.OfficeId}, {office.CompanyId}, {office.OfficeId.ToString()}, 0, 'Berlin')",
                cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private sealed record ErrorDto(string Code, string Message);
}
