using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Importacoes;

/// <summary>
/// Monta a <see cref="DiferencaTotalFatura"/> pelo <see cref="FaturaOpenFinance.ConferirTotalCom"/>, a única entrada: uma
/// falta, com o gravado abaixo do total da fatura do contexto.
/// </summary>
public sealed class DiferencaTotalFaturaGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(DiferencaTotalFatura))
            return new NoSpecimen();

        FaturaOpenFinance fatura = context.Create<FaturaOpenFinance>();
        Reais totalGravado = fatura.TotalCobrado! - context.Create<ReaisNaoNegativo>();

        return fatura.ConferirTotalCom(totalGravado).Error;
    }
}
