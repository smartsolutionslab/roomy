using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.Messaging;
using SmartSolutionsLab.Roomy.Attendance.Infrastructure.ReadModels.Employees;
using SmartSolutionsLab.Roomy.Contracts.Organization;

namespace SmartSolutionsLab.Roomy.Attendance.IntegrationTests;

public sealed class EmployeeDirectoryTests(PostgresEventStoreFixture fixture) : IClassFixture<PostgresEventStoreFixture>
{
    private static readonly DateTimeOffset occurredAt = new(2026, 6, 9, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task An_employee_hired_event_links_the_user_to_the_employee()
    {
        var employeeId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        await ConsumeAsync(Hired(employeeId, userId));

        await using var query = fixture.CreateDbContext();
        var resolved = await new EmployeeDirectory(query).FindByUserAsync(UserIdentifier.From(userId), TestContext.Current.CancellationToken);

        resolved.IsSuccess.ShouldBeTrue();
        resolved.Value.Value.ShouldBe(employeeId);
    }

    [Fact]
    public async Task An_unknown_user_is_not_found()
    {
        await using var query = fixture.CreateDbContext();

        var resolved = await new EmployeeDirectory(query).FindByUserAsync(UserIdentifier.New(), TestContext.Current.CancellationToken);

        resolved.IsFailure.ShouldBeTrue();
        resolved.Error.Code.ShouldBe("unknown_employee");
    }

    [Fact]
    public async Task A_repeated_employee_hired_is_idempotent()
    {
        var employeeId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        await ConsumeAsync(Hired(employeeId, userId));
        await ConsumeAsync(Hired(employeeId, userId));

        await using var query = fixture.CreateDbContext();
        var resolved = await new EmployeeDirectory(query).FindByUserAsync(UserIdentifier.From(userId), TestContext.Current.CancellationToken);

        resolved.Value.Value.ShouldBe(employeeId);
    }

    [Fact]
    public async Task An_employee_hired_event_persists_the_display_name()
    {
        var employeeId = Guid.CreateVersion7();
        await ConsumeAsync(Hired(employeeId, Guid.CreateVersion7()));

        await using var query = fixture.CreateDbContext();
        var stored = await query.Employees.SingleAsync(employee => employee.EmployeeId == employeeId, TestContext.Current.CancellationToken);

        stored.DisplayName.ShouldBe("Ada Lovelace");
    }

    [Fact]
    public async Task Hiring_again_with_a_corrected_name_changes_the_display_name()
    {
        var employeeId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();

        await ConsumeAsync(Hired(employeeId, userId, "Ada King", 0));
        await ConsumeAsync(Hired(employeeId, userId, "Ada Lovelace", 1));

        (await StoredAsync(employeeId)).DisplayName.ShouldBe("Ada Lovelace");
    }

    [Fact]
    public async Task The_corrected_name_stays_when_the_first_hire_arrives_last()
    {
        var employeeId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();

        await ConsumeAsync(Hired(employeeId, userId, "Ada Lovelace", 1));
        await ConsumeAsync(Hired(employeeId, userId, "Ada King", 0));

        var stored = await StoredAsync(employeeId);
        stored.DisplayName.ShouldBe("Ada Lovelace");
        stored.NameVersion.ShouldBe(1);
    }

    [Fact]
    public async Task The_first_hire_processed_at_the_same_moment_as_the_second_fails_and_loses_on_retry()
    {
        var employeeId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        await ConsumeAsync(Hired(employeeId, userId, "Ada King", 0));
        await using var overtaken = fixture.CreateDbContext();
        await overtaken.Employees.SingleAsync(employee => employee.EmployeeId == employeeId, TestContext.Current.CancellationToken);
        await ConsumeAsync(Hired(employeeId, userId, "Ada Lovelace", 2));

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            new EmployeeHiredConsumer(overtaken).Handle(Hired(employeeId, userId, "Ada Byron", 1), TestContext.Current.CancellationToken));
        await ConsumeAsync(Hired(employeeId, userId, "Ada Byron", 1));

        (await StoredAsync(employeeId)).DisplayName.ShouldBe("Ada Lovelace");
    }

    [Fact]
    public async Task A_message_from_before_the_version_counts_as_the_first_hire()
    {
        var employeeId = Guid.CreateVersion7();
        var message = JsonSerializer.SerializeToNode(Hired(employeeId, Guid.CreateVersion7()), JsonSerializerOptions.Web)!.AsObject();
        message.Remove("nameVersion").ShouldBeTrue();

        await ConsumeAsync(message.Deserialize<EmployeeHired>(JsonSerializerOptions.Web).ShouldNotBeNull());

        var stored = await StoredAsync(employeeId);
        stored.DisplayName.ShouldBe("Ada Lovelace");
        stored.NameVersion.ShouldBe(0);
    }

    private static EmployeeHired Hired(Guid employeeId, Guid userId, string displayName = "Ada Lovelace", int nameVersion = 0) =>
        new(
            employeeId,
            userId,
            "ada@example.com",
            displayName,
            nameVersion,
            HiredRole.Employee,
            "transient-pw",
            occurredAt);

    private async Task<Employee> StoredAsync(Guid employeeId)
    {
        await using var query = fixture.CreateDbContext();
        return await query.Employees.SingleAsync(employee => employee.EmployeeId == employeeId, TestContext.Current.CancellationToken);
    }

    private async Task ConsumeAsync(EmployeeHired message)
    {
        await using var context = fixture.CreateDbContext();
        await new EmployeeHiredConsumer(context).Handle(message, TestContext.Current.CancellationToken);
    }
}
