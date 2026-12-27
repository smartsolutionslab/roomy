namespace SmartSolutionsLab.Roomy.Web.Http;

public sealed class InvalidFieldException(string field, ArgumentException refusal)
    : ArgumentException(refusal.Message, refusal)
{
    public string Field { get; } = field;
}
