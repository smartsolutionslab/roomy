using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence;
using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Infrastructure.Persistence;

public sealed class IdentityModelConventionTests
{
    private static readonly Guid identifier = Guid.CreateVersion7();

    public static TheoryData<string, object, object, string> ValueObjectProperties => new()
    {
        { nameof(User.Identifier), UserIdentifier.From(identifier), identifier, "uuid" },
        { nameof(User.KeycloakSubjectIdentifier), KeycloakSubjectIdentifier.From(identifier), identifier, "uuid" },
        { nameof(User.Email), Email.From("ada@example.com"), "ada@example.com", "text" },
        { nameof(User.DisplayName), DisplayName.From("Ada"), "Ada", "text" },
        { nameof(User.Role), Role.From(true), true, "boolean" },
    };

    private static IdentityDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>().UseNpgsql("Host=localhost").Options);

    [Theory]
    [MemberData(nameof(ValueObjectProperties))]
    public void A_value_object_is_stored_as_its_primitive(string propertyName, object valueObject, object primitive, string columnType)
    {
        using var context = CreateContext();

        var property = context.Model.FindEntityType(typeof(User))!.FindProperty(propertyName)!;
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
