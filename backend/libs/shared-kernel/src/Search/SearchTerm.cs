namespace SmartSolutionsLab.Roomy.SharedKernel.Search;

public sealed record SearchTerm : IValueObject
{
    public const int MaxLength = 100;

    public static SearchTerm None { get; } = new(string.Empty);

    private SearchTerm(string value) => Value = value;

    public string Value { get; }

    public bool IsEmpty => Value.Length == 0;

    public static SearchTerm From(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        if (trimmed.Length == 0) return None;

        if (trimmed.Length > MaxLength) throw new ArgumentOutOfRangeException(nameof(value), $"The search term must be at most {MaxLength} characters.");

        // PostgreSQL text cannot hold a NUL character: the query would fail with a 500.
        if (trimmed.Contains('\0')) throw new ArgumentException("The search term must not contain a NUL character.", nameof(value));

        return new SearchTerm(trimmed);
    }

    public override string ToString() => Value;
}
