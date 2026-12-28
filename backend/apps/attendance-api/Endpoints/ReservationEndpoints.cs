using System.Security.Claims;
using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Attendance.Application.Commands;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.Attendance.Application.Queries;
using SmartSolutionsLab.Roomy.Attendance.Domain.AttendanceDays;
using SmartSolutionsLab.Roomy.SharedKernel.Pagination;
using SmartSolutionsLab.Roomy.SharedKernel.Results;
using SmartSolutionsLab.Roomy.SharedKernel.Search;
using SmartSolutionsLab.Roomy.Web.Http;
namespace SmartSolutionsLab.Roomy.Attendance.Api.Endpoints;

public static class ReservationEndpoints
{
    public static IEndpointRouteBuilder MapReservationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/reservations", ReserveAsync)
            .RequireAuthorization()
            .WithName("Reserve")
            .WithRequestExample(Examples.Reserve)
            .Produces<Response.Reservation>(StatusCodes.Status201Created)
            .WithResponseExample(StatusCodes.Status201Created, Examples.Reservation)
            .ProducesError(StatusCodes.Status403Forbidden, AttendanceDayErrors.NotAuthorizedToReserve())
            .ProducesError(StatusCodes.Status404NotFound)
            .ProducesError(
                StatusCodes.Status409Conflict, AttendanceDayErrors.RoomFull(), AttendanceDayErrors.AlreadyReservedToday())
            .ProducesError(StatusCodes.Status422UnprocessableEntity, AttendanceDayErrors.NotBookable());
        endpoints.MapDelete("/reservations/{reservationId:guid}", CancelAsync)
            .RequireAuthorization()
            .WithName("CancelReservation")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesError(StatusCodes.Status403Forbidden, AttendanceDayErrors.NotAuthorizedToCancel())
            .ProducesError(StatusCodes.Status404NotFound, AttendanceDayErrors.ReservationNotFound())
            .ProducesError(StatusCodes.Status422UnprocessableEntity, AttendanceDayErrors.PastImmutable());
        endpoints.MapGet("/reservations", ViewAsync)
            .RequireAuthorization()
            .WithName("ViewDayReservations")
            .Produces<IEnumerable<Response.Reservation>>();
        endpoints.MapGet("/reservations/mine", ViewMineAsync)
            .RequireAuthorization()
            .WithName("ViewMyReservations")
            .Produces<Response.Page.MyReservation>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.MyReservations)
            .ProducesError(StatusCodes.Status400BadRequest);
        endpoints.MapGet("/reservations/employees", ViewEmployeesAsync)
            .RequireAdministrator()
            .WithName("ViewEmployees")
            .Produces<Response.Page.Employee>()
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status403Forbidden);
        endpoints.MapGet("/reservations/by-employee/{employeeId:guid}", ViewForEmployeeAsync)
            .RequireAdministrator()
            .WithName("ViewReservationsForEmployee")
            .Produces<Response.Page.MyReservation>()
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status403Forbidden);
        return endpoints;
    }

    private static async Task<IResult> ViewAsync(
        DateOnly date,
        AttendanceApiOptions options,
        IQueryHandler<ViewDayReservations, IReadOnlyList<ReservationView>> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new ViewDayReservations(
            CompanyIdentifier.From(options.CompanyId),
            BookingDate.From(date));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(reservations => reservations.Select(reservation => reservation.ToResponse()));
    }

    private static async Task<IResult> ViewMineAsync(
        string? cursor,
        int? limit,
        ClaimsPrincipal principal,
        IEmployeeDirectory employees,
        IQueryHandler<ViewMyReservations, Page<MyReservationView>> queryHandler,
        CancellationToken cancellationToken)
    {
        var actor = await CurrentActorAsync(principal, employees, cancellationToken);
        if (actor.IsFailure) return actor.Error.ToHttpResult();

        var query = new ViewMyReservations(actor.Value, PageRequest.From(cursor, limit));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(page => page.ToResponse(), ErrorResults.ToBadRequest);
    }

    private static async Task<IResult> ViewEmployeesAsync(
        string? q,
        string? cursor,
        int? limit,
        IQueryHandler<ViewEmployees, Page<EmployeeView>> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new ViewEmployees(
            new EmployeeFilter(
                SearchTerm.From(q),
                PageRequest.From(cursor, limit)));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(employees => employees.ToResponse(), ErrorResults.ToBadRequest);
    }

    private static async Task<IResult> ViewForEmployeeAsync(
        Guid employeeId,
        string? cursor,
        int? limit,
        IQueryHandler<ViewMyReservations, Page<MyReservationView>> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new ViewMyReservations(
            EmployeeIdentifier.From(employeeId),
            PageRequest.From(cursor, limit));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(page => page.ToResponse(), ErrorResults.ToBadRequest);
    }

    private static async Task<IResult> ReserveAsync(
        Request.Reserve request,
        ClaimsPrincipal principal,
        AttendanceApiOptions options,
        IEmployeeDirectory employees,
        ICommandHandler<ReservePlace, ReservedPlace> commandHandler,
        CancellationToken cancellationToken)
    {
        var actor = await CurrentActorAsync(principal, employees, cancellationToken);
        if (actor.IsFailure) return actor.Error.ToHttpResult();

        var employee = request.OnBehalfOf is { } onBehalfOf
            ? EmployeeIdentifier.From(onBehalfOf)
            : actor.Value;

        var command = new ReservePlace(
            CompanyIdentifier.From(options.CompanyId),
            employee,
            actor.Value,
            RoomIdentifier.From(request.RoomId),
            BookingDate.From(request.Date),
            principal.IsAdministrator());
        var result = await commandHandler.HandleAsync(command, cancellationToken);

        return result.ToCreated(
            reserved => $"/reservations/{reserved.Reservation.Value}",
            reserved => request.ToResponse(reserved, employee));
    }

    private static async Task<IResult> CancelAsync(
        Guid reservationId,
        DateOnly date,
        ClaimsPrincipal principal,
        AttendanceApiOptions options,
        IEmployeeDirectory employees,
        ICommandHandler<CancelReservation> commandHandler,
        CancellationToken cancellationToken)
    {
        var actor = await CurrentActorAsync(principal, employees, cancellationToken);
        if (actor.IsFailure) return actor.Error.ToHttpResult();

        var command = new CancelReservation(
            CompanyIdentifier.From(options.CompanyId),
            ReservationIdentifier.From(reservationId),
            BookingDate.From(date),
            actor.Value,
            ActorIsAdmin: principal.IsAdministrator());
        var result = await commandHandler.HandleAsync(command, cancellationToken);

        return result.ToNoContent();
    }

    private static async Task<Result<EmployeeIdentifier>> CurrentActorAsync(
        ClaimsPrincipal principal,
        IEmployeeDirectory employees,
        CancellationToken cancellationToken)
    {
        var userId = principal.UserId();
        if (userId.IsFailure) return userId.Error;

        return await employees.FindByUserAsync(UserIdentifier.From(userId.Value), cancellationToken);
    }
}
