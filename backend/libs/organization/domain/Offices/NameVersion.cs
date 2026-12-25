using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Offices;

public readonly record struct NameVersion : IValueObject
{
    public static readonly NameVersion Initial = From(0);

    public int Value { get; private init; }

    public static NameVersion From(int value) =>
        TryParse(value) ?? throw new ArgumentException("NameVersion must not be negative.", nameof(value));

    public static NameVersion? TryParse(int value)
    {
        if (value < 0) return null;
        return new() { Value = value };
    }

    public NameVersion Next() => From(Value + 1);

    public override string ToString() => Value.ToString();
}
