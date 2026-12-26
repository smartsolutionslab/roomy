using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace SmartSolutionsLab.Roomy.Infrastructure.Persistence.EfCore;

public sealed class ValueObjectConverter<TValueObject, TPrimitive>() : ValueConverter<TValueObject, TPrimitive>(ToPrimitive(), FromPrimitive())
{
    private static Expression<Func<TValueObject, TPrimitive>> ToPrimitive()
    {
        var valueObject = Expression.Parameter(typeof(TValueObject), "valueObject");
        return Expression.Lambda<Func<TValueObject, TPrimitive>>(
            Expression.Property(valueObject, ValueObjectConvention.ValueProperty), valueObject);
    }

    private static Expression<Func<TPrimitive, TValueObject>> FromPrimitive()
    {
        var primitive = Expression.Parameter(typeof(TPrimitive), "primitive");
        return Expression.Lambda<Func<TPrimitive, TValueObject>>(
            Expression.Call(typeof(TValueObject), ValueObjectConvention.FactoryMethod, typeArguments: null, primitive), primitive);
    }
}
