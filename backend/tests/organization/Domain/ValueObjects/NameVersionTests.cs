using Shouldly;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;

namespace SmartSolutionsLab.Roomy.Organization.Tests.Domain.ValueObjects;

public sealed class NameVersionTests
{
    [Fact]
    public void Starts_at_zero()
    {
        NameVersion.Initial.Value.ShouldBe(0);
    }

    [Fact]
    public void Next_is_one_higher()
    {
        NameVersion.From(3).Next().ShouldBe(NameVersion.From(4));
    }

    [Fact]
    public void From_rejects_a_negative_value()
    {
        Should.Throw<ArgumentException>(() => NameVersion.From(-1));
    }

    [Fact]
    public void TryParse_returns_null_for_a_negative_value()
    {
        NameVersion.TryParse(-1).ShouldBeNull();
    }
}
