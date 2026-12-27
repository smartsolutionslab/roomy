using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Infrastructure.Persistence;

public sealed class OrganizationModelConventionTests
{
    private static readonly Guid identifier = Guid.CreateVersion7();

    public static TheoryData<Type, string, object, object, string> ValueObjectProperties => new()
    {
        { typeof(Company), nameof(Company.Identifier), CompanyIdentifier.From(identifier), identifier, "uuid" },
        { typeof(Company), nameof(Company.Name), CompanyName.From("Roomy"), "Roomy", "text" },
        { typeof(Office), nameof(Office.CompanyIdentifier), CompanyIdentifier.From(identifier), identifier, "uuid" },
        { typeof(Office), nameof(Office.NameVersion), NameVersion.From(3), 3, "integer" },
        { typeof(Office), nameof(Office.Location), Location.From("Berlin"), "Berlin", "text" },
        { typeof(Room), nameof(Room.Identifier), RoomIdentifier.From(identifier), identifier, "uuid" },
        { typeof(Room), nameof(Room.Capacity), Capacity.From(4), 4, "integer" },
        { typeof(Employee), nameof(Employee.NameVersion), NameVersion.From(3), 3, "integer" },
        { typeof(Employee), nameof(Employee.Email), WorkEmail.From("ada@example.com"), "ada@example.com", "text" },
    };

    private static OrganizationDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<OrganizationDbContext>().UseNpgsql("Host=localhost").Options);

    [Theory]
    [MemberData(nameof(ValueObjectProperties))]
    public void A_value_object_is_stored_as_its_primitive(Type entity, string propertyName, object valueObject, object primitive, string columnType)
    {
        using var context = CreateContext();

        var property = context.Model.FindEntityType(entity)!.FindProperty(propertyName)!;
        var converter = property.GetTypeMapping().Converter.ShouldNotBeNull();

        converter.ConvertToProvider(valueObject).ShouldBe(primitive);
        converter.ConvertFromProvider(primitive).ShouldBe(valueObject);
        property.GetColumnType().ShouldBe(columnType);
    }

    [Fact]
    public void No_identifier_key_is_generated_by_the_store()
    {
        using var context = CreateContext();

        var keys = context.Model.GetEntityTypes().SelectMany(entity => entity.FindPrimaryKey()!.Properties).ToArray();

        keys.ShouldNotBeEmpty();
        keys.ShouldAllBe(key => key.ValueGenerated == ValueGenerated.Never);
    }

    [Fact]
    public void Domain_events_are_not_mapped()
    {
        using var context = CreateContext();

        var aggregates = context.Model.GetEntityTypes().Where(entity => entity.ClrType.IsAssignableTo(typeof(Aggregate))).ToArray();

        aggregates.ShouldNotBeEmpty();
        aggregates.ShouldAllBe(aggregate => aggregate.FindMember(nameof(Aggregate.DomainEvents)) == null);
    }

    [Fact]
    public void The_model_matches_the_migrations()
    {
        using var context = CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }
}
