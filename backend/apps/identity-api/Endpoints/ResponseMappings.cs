using SmartSolutionsLab.Roomy.Identity.Domain.Users;
using SmartSolutionsLab.Roomy.Infrastructure.Authentication;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
namespace SmartSolutionsLab.Roomy.Identity.Api.Endpoints;

internal static class ResponseMappings
{
    extension(User user)
    {
        public Response.Account ToAccount() =>
            new(user.Identifier.Value, user.Email.Value, user.DisplayName.Value, user.Role());
    }

    extension(User user)
    {
        public Response.AdminUser ToAdminUser() =>
            new(
                user.Identifier.Value,
                user.Email.Value,
                user.DisplayName.Value,
                user.Role(),
                user.Status.ToText());
    }

    extension(Page<User> page)
    {
        public Response.Page.AdminUser ToResponse() =>
            new(page.Items.Select(user => user.ToAdminUser()).ToList(), page.NextCursor);
    }

    extension(UserStatus status)
    {
        private string ToText() => status switch
        {
            UserStatus.Active => "active",
            _ => throw new InvalidOperationException($"The account status '{status}' has no public name."),
        };
    }

    extension(User user)
    {
        private string Role() =>
            user.IsAdministrator ? RoomyRoles.Administrator : RoomyRoles.Employee;
    }
}
