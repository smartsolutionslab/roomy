using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
namespace SmartSolutionsLab.Roomy.Organization.Api.Endpoints;

internal static class ResponseMappings
{
    extension(Office office)
    {
        public Response.Office ToResponse() =>
            new(
                office.Identifier.Value,
                office.Name.Value,
                office.Location.Value,
                office.Capacity,
                office.Rooms.Select(room => room.ToResponse()).ToList());
    }

    extension(Room room)
    {
        public Response.Room ToResponse() =>
            new(room.Identifier.Value, room.Name.Value, room.Capacity);
    }

    extension(HiredEmployee hired)
    {
        public Response.HiredEmployee ToResponse() =>
            new(hired.Employee.Value, hired.User.Value, ProvisioningState.Provisioning.ToString());
    }

    extension(EmployeeListItem employee)
    {
        public Response.Employee ToResponse() =>
            new(employee.Employee.Value, employee.Name.Value);
    }

    extension(Page<EmployeeListItem> page)
    {
        public Response.Page.Employee ToResponse() =>
            new(page.Items.Select(employee => employee.ToResponse()).ToList(), page.NextCursor);
    }
}
