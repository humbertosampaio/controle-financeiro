using Ardalis.SmartEnum;
using AutoFixture.Kernel;
using System.Reflection;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders;

/// <summary>Sorteia um dos elementos de qualquer <see cref="SmartEnum{TEnum, TValue}"/>.</summary>
public sealed class SmartEnumGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type { IsAbstract: false } tipo || ObterBaseSmartEnum(tipo) is not Type baseSmartEnum)
            return new NoSpecimen();

        PropertyInfo lista = baseSmartEnum.GetProperty(nameof(SmartEnum<,>.List), BindingFlags.Public | BindingFlags.Static)!;
        object[] elementos = ((IEnumerable<object>)lista.GetValue(obj: null)!).ToArray();

        return elementos[Random.Shared.Next(elementos.Length)];
    }

    private static Type? ObterBaseSmartEnum(Type tipo)
    {
        for (Type? atual = tipo.BaseType; atual is not null; atual = atual.BaseType)
        {
            if (atual.IsGenericType && atual.GetGenericTypeDefinition() == typeof(SmartEnum<,>))
                return atual;
        }

        return null;
    }
}
