using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices.Events;
using SmartSolutionsLab.Roomy.SharedKernel;
using SmartSolutionsLab.Roomy.SharedKernel.Results;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Offices;

public sealed class Office : Aggregate
{
    private readonly List<Room> rooms = [];

    private Office(
        OfficeIdentifier identifier,
        CompanyIdentifier companyIdentifier,
        OfficeName name,
        Location location)
    {
        Identifier = identifier;
        CompanyIdentifier = companyIdentifier;
        Name = name;
        Location = location;
    }

    public OfficeIdentifier Identifier { get; }
    public CompanyIdentifier CompanyIdentifier { get; }
    public OfficeName Name { get; private set; }
    public NameVersion NameVersion { get; private set; } = NameVersion.Initial;
    public Location Location { get; private set; }
    public IReadOnlyList<Room> Rooms => rooms;
    public int Capacity => rooms.Sum(room => room.Capacity.Value);

    public static Office Create(CompanyIdentifier companyIdentifier, OfficeName name, Location location)
    {
        var office = new Office(OfficeIdentifier.New(), companyIdentifier, name, location);
        office.RaiseDomainEvent(new OfficeOpened(office.Identifier, companyIdentifier, name, location));
        return office;
    }

    public void Rename(OfficeName name)
    {
        if (name == Name) return;

        Name = name;
        NameVersion = NameVersion.Next();
        RaiseDomainEvent(new OfficeRenamed(Identifier, CompanyIdentifier, name, NameVersion));
    }

    public void RelocateTo(Location location)
    {
        if (location == Location) return;

        Location = location;
    }

    public Result<Room> AddRoom(RoomName name, Capacity capacity)
    {
        if (rooms.Any(room => room.Name == name))
        {
            return OfficeErrors.RoomNameTaken(name);
        }

        var room = Room.Create(name, capacity);
        rooms.Add(room);
        RaiseDomainEvent(new RoomAdded(room.Identifier, Identifier, CompanyIdentifier, name, capacity));
        return room;
    }

    public Result RenameRoom(RoomIdentifier roomIdentifier, RoomName name)
    {
        var room = rooms.SingleOrDefault(candidate => candidate.Identifier == roomIdentifier);
        if (room is null) return Error.NotFound("office.room_not_found", $"No room with identifier '{roomIdentifier}' exists in this office.");

        if (name == room.Name) return Result.Success();

        if (IsRoomNameTakenByAnother(roomIdentifier, name))
        {
            return OfficeErrors.RoomNameTaken(name);
        }

        room.Rename(name);
        RaiseDomainEvent(new RoomRenamed(room.Identifier, Identifier, CompanyIdentifier, name, room.Capacity, room.NameVersion));
        return Result.Success();
    }

    private bool IsRoomNameTakenByAnother(RoomIdentifier roomIdentifier, RoomName name) =>
        rooms.Any(candidate => candidate.Identifier != roomIdentifier && candidate.Name == name);
}
