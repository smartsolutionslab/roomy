using Xunit;

namespace SmartSolutionsLab.Roomy.TestSupport;

public static class EmailSamples
{
    public static TheoryData<string, string> Valid { get; } = new()
    {
        { "ada@example.com", "ada@example.com" },
        { "  Ada.Lovelace@Example.COM ", "ada.lovelace@example.com" },
        { "\tada@example.com\r\n", "ada@example.com" },
        { "ada+office@example.com", "ada+office@example.com" },
        { ".ada.@example.com", ".ada.@example.com" },
        { "a@b.c", "a@b.c" },
        { "ada@mail.example.co.uk", "ada@mail.example.co.uk" },
        { "ada@-example-.com", "ada@-example-.com" },
        { "jürgen@müller.example", "jürgen@müller.example" },
        { "JÜRGEN@MÜLLER.EXAMPLE", "jürgen@müller.example" },
    };

    public static TheoryData<string> Invalid { get; } =
    [
        "",
        "   ",
        "not-an-email",
        "example.com",
        "@",
        "@example.com",
        "ada@",
        "ada@example",
        "ada@@example.com",
        "ada@home@example.com",
        "ada@.",
        "ada@.example.com",
        "ada@example.com.",
        "ada@.example",
        "ada@example..com",
        "ada lovelace@example.com",
        "ada @example.com",
        "ada@ example.com",
        "ada@example .com",
        "ada@example.com bob",
        "ada@example.com\nbob",
        "ada\tlovelace@example.com",
        "ada\u00A0lovelace@example.com",
        "ada\u0085lovelace@example.com",
        "ada\u2028lovelace@example.com",
        "ada\u3000lovelace@example.com",
    ];
}
