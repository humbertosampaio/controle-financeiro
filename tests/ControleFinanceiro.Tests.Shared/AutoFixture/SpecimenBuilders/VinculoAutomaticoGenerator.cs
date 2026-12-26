using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders;

/// <summary>
/// Monta o <see cref="VinculoAutomatico"/> pelo <see cref="VinculoAutomatico.Criar"/>, com uma das confianças que o
/// permitem. O resto vem do contexto: um <c>[Frozen] IdTransacao</c> no teste chega até ele. O momento vai até os
/// microssegundos, a precisão do Postgres, para o registro lido de volta ser igual ao gravado.
/// </summary>
public sealed class VinculoAutomaticoGenerator : ISpecimenBuilder
{
    private static readonly NivelConfianca[] _confiancas = NivelConfianca.List.Where(nivel => nivel.PermiteVinculoAutomatico).ToArray();

    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(VinculoAutomatico))
            return new NoSpecimen();

        DateTimeOffset registradoEm = context.Create<DateTimeOffset>().ToUniversalTime();

        return VinculoAutomatico
            .Criar(
                context.Create<IdTransacao>(),
                Random.Shared.GetItems(_confiancas, length: 1)[0],
                context.CreateMany<CriterioSugestao>(),
                registradoEm.AddTicks(registradoEm.Ticks % TimeSpan.TicksPerMicrosecond * -1))
            .Value;
    }
}
