using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Offices;

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;

public sealed class OfficeConfiguration : IEntityTypeConfiguration<Office>
{
    public const string TableName = "Offices";
    public const string RoomsTableName = "Rooms";
    public const string OfficeNameIndexName = "UX_Offices_CompanyIdentifier_Name";
    public const string RoomNameIndexName = "UX_Rooms_OfficeIdentifier_Name";
    private const string RoomOwnerForeignKey = "OfficeIdentifier";

    public void Configure(EntityTypeBuilder<Office> builder)
    {
        builder.ToTable(TableName);

        builder.Ignore(office => office.Capacity);

        builder.HasKey(office => office.Identifier);

        builder.Property(office => office.CompanyIdentifier).IsRequired();

        builder.Property(office => office.Name).IsRequired();

        builder.Property(office => office.NameVersion)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(office => office.Location).IsRequired();

        builder.HasIndex(office => new { office.CompanyIdentifier, office.Name })
            .IsUnique()
            .HasDatabaseName(OfficeNameIndexName);

        builder.OwnsMany(office => office.Rooms, room =>
        {
            room.ToTable(RoomsTableName);
            room.WithOwner().HasForeignKey(RoomOwnerForeignKey);

            room.HasKey(entity => entity.Identifier);

            room.Property(entity => entity.Name).IsRequired();

            room.Property(entity => entity.NameVersion)
                .IsConcurrencyToken()
                .IsRequired();

            room.Property(entity => entity.Capacity).IsRequired();

            room.HasIndex(RoomOwnerForeignKey, nameof(Room.Name))
                .IsUnique()
                .HasDatabaseName(RoomNameIndexName);
        });

        builder.Navigation(office => office.Rooms).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
