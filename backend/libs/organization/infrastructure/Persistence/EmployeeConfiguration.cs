using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartSolutionsLab.Roomy.Organization.Domain.Companies;
using SmartSolutionsLab.Roomy.Organization.Domain.Employees;

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public const string TableName = "Employees";
    public const string UserIndexName = "UX_Employees_UserIdentifier";
    public const string EmailIndexName = "UX_Employees_Email";

    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable(TableName);

        builder.HasKey(employee => employee.Identifier);

        builder.Property(employee => employee.CompanyIdentifier).IsRequired();

        builder.Property(employee => employee.UserIdentifier).IsRequired();

        builder.Property(employee => employee.Name).IsRequired();

        builder.Property(employee => employee.NameVersion)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(employee => employee.Email).IsRequired();

        builder.Property(employee => employee.Role)
            .HasConversion<string>()
            .IsRequired();

        builder.Property(employee => employee.State)
            .HasConversion<string>()
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(employee => employee.FailureReason)
            .HasConversion<string>();

        builder.HasIndex(employee => employee.UserIdentifier)
            .IsUnique()
            .HasDatabaseName(UserIndexName);

        builder.HasIndex(employee => employee.Email)
            .IsUnique()
            .HasDatabaseName(EmailIndexName);
    }
}
