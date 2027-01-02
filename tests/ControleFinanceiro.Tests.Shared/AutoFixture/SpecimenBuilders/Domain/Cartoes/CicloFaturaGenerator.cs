using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Cartoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Cartoes;

/// <summary>
/// Monta o <see cref="CicloFatura"/> pelo <c>Criar</c>, com os dias do contexto: sem ele, o AutoFixture escolhe outro
/// método estático do tipo, como o <c>Estimar</c>, e o <c>[Frozen]</c> dos dias não chega ao ciclo.
/// </summary>
public sealed class CicloFaturaGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(CicloFatura))
            return new NoSpecimen();

        return CicloFatura.Criar(context.Create<DiaVencimentoCartao>(), context.Create<DiaFechamentoCartao>());
    }
}
