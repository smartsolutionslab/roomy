namespace SmartSolutionsLab.Roomy.Attendance.Api.Endpoints.Request;

internal sealed record Reserve(
    Guid RoomId,
    DateOnly Date,
    Guid? OnBehalfOf = null);
