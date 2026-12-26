using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Domain.Employees;

public sealed class EmployeeValueObjectTests
{
    [Fact]
    public void EmployeeIdentifier_round_trips_through_guid()
    {
        var id = EmployeeIdentifier.New();
        ((EmployeeIdentifier)id.Value).ShouldBe(id);
    }

    [Fact]
    public void Identifiers_reject_empty()
    {
        Should.Throw<ArgumentException>(() => EmployeeIdentifier.From(Guid.Empty));
        Should.Throw<ArgumentException>(() => UserIdentifier.From(Guid.Empty));
    }

    [Fact]
    public void EmployeeName_trims_and_keeps_the_value()
    {
        EmployeeName.From("  Ada Lovelace  ").Value.ShouldBe("Ada Lovelace");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmployeeName_rejects_blank(string value)
    {
        Should.Throw<ArgumentException>(() => EmployeeName.From(value));
    }

    [Fact]
    public void EncryptedCredential_rejects_blank()
    {
        Should.Throw<ArgumentException>(() => EncryptedCredential.From("   "));
    }

    [Fact]
    public void EncryptedCredential_never_reveals_its_value_as_text()
    {
        EncryptedCredential.From("ciphertext").ToString().ShouldNotContain("ciphertext");
    }

    [Theory]
    [MemberData(nameof(EmailSamples.Valid), MemberType = typeof(EmailSamples))]
    public void WorkEmail_normalizes_every_valid_sample(string value, string normalized)
    {
        WorkEmail.From(value).Value.ShouldBe(normalized);
    }

    [Theory]
    [MemberData(nameof(EmailSamples.Invalid), MemberType = typeof(EmailSamples))]
    public void WorkEmail_rejects_every_invalid_sample(string value)
    {
        Should.Throw<ArgumentException>(() => WorkEmail.From(value));
    }

    [Fact]
    public void WorkEmail_equality_is_by_value()
    {
        WorkEmail.From("ada@example.com").ShouldBe(WorkEmail.From("ADA@example.com"));
    }
}
