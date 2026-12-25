using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Organization.Domain.Offices;

public sealed class Room : IEntity
{
    private Room(RoomIdentifier identifier, RoomName name, Capacity capacity)
    {
        Identifier = identifier;
        Name = name;
        Capacity = capacity;
    }

    public RoomIdentifier Identifier { get; }
    public RoomName Name { get; private set; }
    public NameVersion NameVersion { get; private set; } = NameVersion.Initial;
    public Capacity Capacity { get; }

    internal static Room Create(RoomName name, Capacity capacity) =>
        new(RoomIdentifier.New(), name, capacity);

    internal void Rename(RoomName name)
    {
        Name = name;
        NameVersion = NameVersion.Next();
    }
}
