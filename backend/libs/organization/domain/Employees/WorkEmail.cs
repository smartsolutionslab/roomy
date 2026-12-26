using System.Text.RegularExpressions;
using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Employees;

public sealed partial record WorkEmail : IValueObject
{
    public string Value { get; }

    private WorkEmail(string value) => Value = value;

    public static WorkEmail From(string value) =>
        TryParse(value) ?? throw new ArgumentException("WorkEmail must be a valid email address.", nameof(value));

    public static WorkEmail? TryParse(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        var normalized = value.Trim().ToLowerInvariant();
        if (!EmailPattern().IsMatch(normalized)) return null;

        return new WorkEmail(normalized);
    }

    public override string ToString() => Value;

    // Identity must accept every address accepted here, so its Email uses the same pattern (EmailSamples pins this).
    [GeneratedRegex(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$")]
    private static partial Regex EmailPattern();
}
