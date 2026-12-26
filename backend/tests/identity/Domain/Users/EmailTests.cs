using Shouldly;
using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Identity.Tests.Domain.Users;

public sealed class EmailTests
{
    [Theory]
    [MemberData(nameof(EmailSamples.Valid), MemberType = typeof(EmailSamples))]
    public void From_normalizes_every_valid_sample(string candidate, string normalized)
    {
        Email.From(candidate).Value.ShouldBe(normalized);
    }

    [Theory]
    [MemberData(nameof(EmailSamples.Invalid), MemberType = typeof(EmailSamples))]
    public void From_rejects_every_invalid_sample(string candidate)
    {
        Should.Throw<ArgumentException>(() => Email.From(candidate));
    }

    [Fact]
    public void TryParse_returns_the_normalized_email_for_a_valid_address()
    {
        Email.TryParse("  Ada@Example.com ").ShouldBe(Email.From("ada@example.com"));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public void TryParse_returns_null_for_invalid_input(string candidate)
    {
        Email.TryParse(candidate).ShouldBeNull();
    }

    [Fact]
    public void Equality_is_by_normalized_value()
    {
        Email.From("Ada@Example.com").ShouldBe(Email.From("ada@example.com"));
    }
}
