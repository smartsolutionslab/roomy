using SmartSolutionsLab.Roomy.Application.Contracts.Messaging;
using SmartSolutionsLab.Roomy.Organization.Application.Commands;
using SmartSolutionsLab.Roomy.Organization.Application.Queries;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;
using SmartSolutionsLab.Roomy.Web.Http;
namespace SmartSolutionsLab.Roomy.Organization.Api.Endpoints;

public static class OfficeEndpoints
{
    public static IEndpointRouteBuilder MapOfficeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/offices", CreateOfficeAsync)
            .RequireAdministrator()
            .WithName("CreateOffice")
            .WithRequestExample(Examples.CreateOffice)
            .Produces<Response.Office>(StatusCodes.Status201Created)
            .WithResponseExample(StatusCodes.Status201Created, Examples.EmptyOffice)
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status409Conflict, OfficeErrors.NameTaken(OfficeName.From(Examples.OfficeName)));
        endpoints.MapGet("/offices", ListOfficesAsync)
            .RequireAuthorization()
            .WithName("ListOffices")
            .Produces<IEnumerable<Response.Office>>();
        endpoints.MapGet("/offices/{officeId:guid}", GetOfficeAsync)
            .RequireAuthorization()
            .WithName("GetOffice")
            .Produces<Response.Office>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.Office)
            .ProducesError(StatusCodes.Status404NotFound);
        endpoints.MapPatch("/offices/{officeId:guid}/name", RenameOfficeAsync)
            .RequireAdministrator()
            .WithName("RenameOffice")
            .WithRequestExample(Examples.RenameOffice)
            .Produces<Response.Office>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.Office)
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status404NotFound)
            .ProducesError(StatusCodes.Status409Conflict, OfficeErrors.NameTaken(OfficeName.From(Examples.OfficeName)));
        endpoints.MapPatch("/offices/{officeId:guid}/location", ChangeLocationAsync)
            .RequireAdministrator()
            .WithName("ChangeOfficeLocation")
            .WithRequestExample(Examples.RelocateOffice)
            .Produces<Response.Office>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.Office)
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status404NotFound)
            .ProducesError(StatusCodes.Status409Conflict);
        endpoints.MapPost("/offices/{officeId:guid}/rooms", AddRoomAsync)
            .RequireAdministrator()
            .WithName("AddRoom")
            .WithRequestExample(Examples.AddRoom)
            .Produces<Response.Room>(StatusCodes.Status201Created)
            .WithResponseExample(StatusCodes.Status201Created, Examples.Room)
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status404NotFound)
            .ProducesError(StatusCodes.Status409Conflict, OfficeErrors.RoomNameTaken(RoomName.From(Examples.RoomName)));
        endpoints.MapPatch("/offices/{officeId:guid}/rooms/{roomId:guid}/name", RenameRoomAsync)
            .RequireAdministrator()
            .WithName("RenameRoom")
            .WithRequestExample(Examples.RenameRoom)
            .Produces<Response.Office>()
            .WithResponseExample(StatusCodes.Status200OK, Examples.Office)
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status404NotFound)
            .ProducesError(StatusCodes.Status409Conflict, OfficeErrors.RoomNameTaken(RoomName.From(Examples.RoomName)));

        return endpoints;
    }

    private static async Task<IResult> CreateOfficeAsync(
        Request.CreateOffice request,
        ICommandHandler<CreateOffice, OfficeIdentifier> commandHandler,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
    {
        var command = new CreateOffice(
            OfficeName.From(request.Name),
            Location.From(request.Location));
        var result = await commandHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure) return result.Error.ToHttpResult();

        var created = await queryHandler.HandleAsync(new GetOffice(result.Value), cancellationToken);
        return created.ToCreated(office => $"/offices/{office.Identifier.Value}", office => office.ToResponse());
    }

    private static async Task<IResult> ListOfficesAsync(
        IQueryHandler<ListOffices, IReadOnlyList<Office>> queryHandler,
        CancellationToken cancellationToken)
    {
        var result = await queryHandler.HandleAsync(new ListOffices(), cancellationToken);

        return result.ToOk(offices => offices.Select(office => office.ToResponse()));
    }

    private static async Task<IResult> GetOfficeAsync(
        Guid officeId,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
    {
        var query = new GetOffice(OfficeIdentifier.From(officeId));
        var result = await queryHandler.HandleAsync(query, cancellationToken);

        return result.ToOk(office => office.ToResponse());
    }

    private static Task<IResult> RenameOfficeAsync(
        Guid officeId,
        Request.RenameOffice request,
        ICommandHandler<RenameOffice> commandHandler,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
    {
        var officeIdentifier = OfficeIdentifier.From(officeId);
        var command = new RenameOffice(
            officeIdentifier,
            OfficeName.From(request.Name));
        return HandleAndReturnOfficeAsync(officeIdentifier, command, commandHandler, queryHandler, cancellationToken);
    }

    private static Task<IResult> ChangeLocationAsync(
        Guid officeId,
        Request.RelocateOffice request,
        ICommandHandler<ChangeOfficeLocation> commandHandler,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
    {
        var officeIdentifier = OfficeIdentifier.From(officeId);
        var command = new ChangeOfficeLocation(
            officeIdentifier,
            Location.From(request.Location));
        return HandleAndReturnOfficeAsync(officeIdentifier, command, commandHandler, queryHandler, cancellationToken);
    }

    private static async Task<IResult> AddRoomAsync(
        Guid officeId,
        Request.AddRoom request,
        ICommandHandler<AddRoomToOffice, RoomIdentifier> commandHandler,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
    {
        var officeIdentifier = OfficeIdentifier.From(officeId);
        var command = new AddRoomToOffice(
            officeIdentifier,
            RoomName.From(request.Name),
            Capacity.From(request.Capacity));
        var result = await commandHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure) return result.Error.ToHttpResult();

        var office = await queryHandler.HandleAsync(new GetOffice(officeIdentifier), cancellationToken);
        if (office.IsFailure) return office.Error.ToHttpResult();

        var addedRoom = office.Value.Rooms.SingleOrDefault(room => room.Identifier == result.Value);

        return addedRoom is { } room
            ? Results.Created($"/offices/{officeId}/rooms/{room.Identifier.Value}", room.ToResponse())
            : OfficeErrors.RoomNotFound(result.Value).ToHttpResult();
    }

    private static Task<IResult> RenameRoomAsync(
        Guid officeId,
        Guid roomId,
        Request.RenameRoom request,
        ICommandHandler<RenameRoom> commandHandler,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
    {
        var officeIdentifier = OfficeIdentifier.From(officeId);
        var command = new RenameRoom(
            officeIdentifier,
            RoomIdentifier.From(roomId),
            RoomName.From(request.Name));
        return HandleAndReturnOfficeAsync(officeIdentifier, command, commandHandler, queryHandler, cancellationToken);
    }

    private static async Task<IResult> HandleAndReturnOfficeAsync<TCommand>(
        OfficeIdentifier officeIdentifier,
        TCommand command,
        ICommandHandler<TCommand> commandHandler,
        IQueryHandler<GetOffice, Office> queryHandler,
        CancellationToken cancellationToken)
        where TCommand : ICommand
    {
        var result = await commandHandler.HandleAsync(command, cancellationToken);
        if (result.IsFailure) return result.Error.ToHttpResult();

        var office = await queryHandler.HandleAsync(new GetOffice(officeIdentifier), cancellationToken);
        return office.ToOk(found => found.ToResponse());
    }
}
