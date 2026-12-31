using Ardalis.SmartEnum;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;
using Vogen;

namespace ControleFinanceiro.Application.Validation;

public static class CustomValidators
{
    /// <summary>
    /// O maior valor que uma coluna de dinheiro guarda. É limite de armazenamento, e não regra do domínio: as somas, que não
    /// vão ao banco, podem passar dele.
    /// </summary>
    private static readonly Reais _tetoDinheiro = 999_999_999_999.99m;

    extension<T, TProperty>(IRuleBuilder<T, TProperty> ruleBuilder)
    {
        public IRuleBuilderOptionsConditions<T, TProperty> MustBeEntity<TEntity, TEntityId>(
            Func<TProperty, Result<TEntity>> factoryMethod)
            where TEntity : Entity<TEntityId>
            where TEntityId : IComparable<TEntityId>
        {
            return ruleBuilder.Custom((property, context) =>
            {
                factoryMethod(property).TapError(error => context.AddFailure(error));
            });
        }

        public IRuleBuilderOptionsConditions<T, TProperty> MustBeValueObject<TValueObject>(
            Func<TProperty, Result<TValueObject>> factoryMethod)
            where TValueObject : ValueObject
        {
            return ruleBuilder.Custom((property, context) =>
            {
                factoryMethod(property).TapError(error => context.AddFailure(error));
            });
        }
    }

    extension<T, TValue>(IRuleBuilder<T, TValue?> ruleBuilder)
        where TValue : struct
    {
        /// <summary>
        /// Como o <c>MustBeValueObject</c> do valor obrigatório, mas o ausente passa: só o informado é conferido.
        /// </summary>
        public IRuleBuilderOptionsConditions<T, TValue?> MustBeValueObject<TValueObject>(
            Func<TValue, Result<TValueObject>> factoryMethod)
            where TValueObject : ValueObject
        {
            return ruleBuilder.Custom((property, context) =>
            {
                if (property is TValue informado)
                    factoryMethod(informado).TapError(error => context.AddFailure(error));
            });
        }
    }

    extension<T>(IRuleBuilder<T, decimal> ruleBuilder)
    {
        /// <summary>
        /// Um valor em dinheiro que o <paramref name="factoryMethod"/> aceita e que, já arredondado para centavos, cabe na
        /// coluna que o guarda.
        /// </summary>
        public IRuleBuilderOptionsConditions<T, decimal> MustBeDinheiro<TReais>(Func<decimal, Result<TReais>> factoryMethod)
            where TReais : Reais
        {
            return ruleBuilder
                .MustBeValueObject((decimal valor) => CriarAteTeto(valor, factoryMethod));
        }
    }

    extension<T>(IRuleBuilder<T, decimal?> ruleBuilder)
    {
        /// <summary>Como o <c>MustBeDinheiro</c> do valor obrigatório, mas o ausente passa: só o informado é conferido.</summary>
        public IRuleBuilderOptionsConditions<T, decimal?> MustBeDinheiro<TReais>(Func<decimal, Result<TReais>> factoryMethod)
            where TReais : Reais
        {
            return ruleBuilder
                .MustBeValueObject((decimal valor) => CriarAteTeto(valor, factoryMethod));
        }
    }

    extension<T, TProperty>(IRuleBuilder<T, TProperty> ruleBuilder)
    {
        public IRuleBuilderOptionsConditions<T, TProperty> MustBeId<TId>(
            Func<TProperty, ValueObjectOrError<TId>> tryFrom)
        {
            return ruleBuilder.Custom((property, context) =>
            {
                ValueObjectOrError<TId> resultado = tryFrom(property);
                if (!resultado.IsSuccess)
                    context.AddFailure(resultado.Error.ErrorMessage);
            });
        }
    }

    extension<T>(IRuleBuilder<T, Guid?> ruleBuilder)
    {
        /// <summary>Como o <c>MustBeId</c> do id obrigatório, mas o id ausente passa: só o informado é conferido.</summary>
        public IRuleBuilderOptionsConditions<T, Guid?> MustBeId<TId>(Func<Guid, ValueObjectOrError<TId>> tryFrom)
        {
            return ruleBuilder.Custom((property, context) =>
            {
                if (property is not Guid informado)
                    return;

                ValueObjectOrError<TId> resultado = tryFrom(informado);
                if (!resultado.IsSuccess)
                    context.AddFailure(resultado.Error.ErrorMessage);
            });
        }
    }

    extension<T, TValue>(IRuleBuilder<T, TValue> ruleBuilder)
        where TValue : IEquatable<TValue>, IComparable<TValue>
    {
        public IRuleBuilderOptionsConditions<T, TValue> MustBeSmartEnum<TEnum>(IEnumerable<TEnum> conhecidos)
            where TEnum : SmartEnum<TEnum, TValue>
        {
            return ruleBuilder.Custom((property, context) =>
            {
                if (!conhecidos.Any(item => item.Value.Equals(property)))
                    context.AddFailure($"'{property}' não é um código de {typeof(TEnum).Name} conhecido");
            });
        }
    }

    extension<T>(IRuleBuilder<T, int> ruleBuilder)
    {
        /// <summary>O mês de um <see cref="MesReferencia"/>, de 1 a 12.</summary>
        public IRuleBuilderOptionsConditions<T, int> MustBeMes()
        {
            return ruleBuilder
                .MustBeValueObject(mes => MesReferencia.Criar(mes, ano: 1));
        }

        /// <summary>O ano de um <see cref="MesReferencia"/>, de 1 a 9999.</summary>
        public IRuleBuilderOptionsConditions<T, int> MustBeAno()
        {
            return ruleBuilder
                .MustBeValueObject(ano => MesReferencia.Criar(mes: 1, ano));
        }
    }

    extension<T>(IRuleBuilder<T, string?> ruleBuilder)
    {
        public IRuleBuilderOptionsConditions<T, string?> MustBeTextoObrigatorio()
        {
            return ruleBuilder
                .MustBeValueObject(property => TextoObrigatorio.Criar(property));
        }
    }

    private static Result<TReais> CriarAteTeto<TReais>(decimal valor, Func<decimal, Result<TReais>> factoryMethod)
        where TReais : Reais
    {
        return factoryMethod(valor)
            .Ensure(reais => reais <= _tetoDinheiro, $"O valor deve ser de até {_tetoDinheiro}");
    }
}