using System.Runtime.CompilerServices;
using System.Text.Json;

namespace SmartSolutionsLab.Roomy.Web.Http;

public static class RequestField
{
    public static TValue Parse<TRaw, TValue>(
        TRaw raw,
        Func<TRaw, TValue> parse,
        [CallerArgumentExpression(nameof(raw))] string expression = "")
    {
        try
        {
            return parse(raw);
        }
        catch (ArgumentException refusal)
        {
            throw new InvalidFieldException(JsonNameOf(expression), refusal);
        }
    }

    private static string JsonNameOf(string expression) =>
        JsonNamingPolicy.CamelCase.ConvertName(expression[(expression.LastIndexOf('.') + 1)..]);
}
