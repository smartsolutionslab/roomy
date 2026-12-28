namespace SmartSolutionsLab.Roomy.Identity.Api.Endpoints;

internal static class Examples
{
    public static readonly Guid UnknownUser = new("0199a0b0-0000-7000-8000-000000000599");

    public static readonly Response.Account Account =
        new(new Guid("0199a0b0-0000-7000-8000-000000000501"), "ada.lovelace@example.com", "Ada Lovelace", "employee");

    public static readonly Response.AdminUser AdminUser =
        new(Account.UserId, Account.Email, Account.DisplayName, Account.Role, "active");
}
