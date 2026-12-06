using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders;

/// <summary>
/// Monta a <see cref="SugestaoVinculo"/> pelo <see cref="SugestaoVinculo.Criar"/>, com os campos pedidos ao contexto: um
/// <c>[Frozen] IdTransacao</c> ou <c>[Frozen] IdDespesa</c> no teste chega até a sugestão.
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
                context.CreateMany<CriterioSugestao>(),
                context.Create<TextoObrigatorio>())
            .Value;
    }
}
