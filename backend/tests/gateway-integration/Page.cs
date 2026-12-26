using System.Net;
using System.Text.RegularExpressions;

namespace SmartSolutionsLab.Roomy.Gateway.IntegrationTests;

public sealed partial record Page(
    Uri Address, HttpStatusCode Status, Uri? RedirectsTo, IReadOnlyList<string> SetCookies, string Headers, string Body)
{
    public Uri FormAction => new(Address, WebUtility.HtmlDecode(FormActionPattern().Match(Body).Groups["action"].Value));

    public Dictionary<string, string> HiddenFields =>
        HiddenInputPattern().Matches(Body)
            .Select(input => input.Value)
            .Where(input => ValuePattern().IsMatch(input))
            .ToDictionary(
                input => NamePattern().Match(input).Groups["name"].Value,
                input => WebUtility.HtmlDecode(ValuePattern().Match(input).Groups["value"].Value));

    [GeneratedRegex("""<form\b[^>]*\baction="(?<action>[^"]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex FormActionPattern();

    [GeneratedRegex("""<input\b[^>]*\btype="hidden"[^>]*>""", RegexOptions.IgnoreCase)]
    private static partial Regex HiddenInputPattern();

    [GeneratedRegex("""\bname="(?<name>[^"]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex NamePattern();

    [GeneratedRegex("""\bvalue="(?<value>[^"]*)""", RegexOptions.IgnoreCase)]
    private static partial Regex ValuePattern();
}
