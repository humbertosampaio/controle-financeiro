using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Sugestoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Sugestoes;

/// <summary>
/// Monta a <see cref="SugestaoVinculo"/> pelo <see cref="SugestaoVinculo.Criar"/>, sem alternativas: o teste que as quer
/// usa o <see cref="SugestoesDeTeste.ComAlternativas"/>. O resto vem do contexto: um <c>[Frozen] IdTransacao</c> no teste
/// chega até ela.
/// </summary>
public sealed class SugestaoVinculoGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(SugestaoVinculo))
            return new NoSpecimen();

        return SugestaoVinculo
            .Criar(
                context.Create<IdTransacao>(),
                context.Create<IdDespesa>(),
                context.Create<NivelConfianca>(),
                context.Create<CriteriosSugestao>(),
                context.Create<TextoObrigatorio>(),
                alternativas: [])
            .Value;
    }
}
