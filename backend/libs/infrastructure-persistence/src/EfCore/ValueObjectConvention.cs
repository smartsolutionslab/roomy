using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SmartSolutionsLab.Roomy.SharedKernel;

namespace SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;

public static class ValueObjectConvention
{
    internal const string ValueProperty = "Value";
    internal const string FactoryMethod = "From";

    private static readonly Type[] supportedPrimitives = [typeof(Guid), typeof(string), typeof(int)];

    public static void Apply(ModelBuilder modelBuilder)
    {
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            var valueObject = property.ClrType;
            if (!valueObject.IsAssignableTo(typeof(IValueObject)) || property.GetValueConverter() is not null) continue;

            var primitive = valueObject.GetProperty(ValueProperty)?.PropertyType;
            if (!supportedPrimitives.Contains(primitive)) continue;

            property.SetValueConverter(CreateConverter(valueObject, primitive!));
        }
    }

    private static ValueConverter CreateConverter(Type valueObject, Type primitive) =>
        (ValueConverter)Activator.CreateInstance(typeof(ValueObjectConverter<,>).MakeGenericType(valueObject, primitive))!;
}
