using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Cartoes;

public sealed class CicloFaturaTests
{
    [Theory, DomainAutoData]
    public void VencimentoNoMes_Deve_SerODiaDeVencimentoDoCicloNoMes(CicloFatura sut, MesReferencia mesVencimento)
    {
        VencimentoFatura result = sut.VencimentoNoMes(mesVencimento);

        result.Should().Be(VencimentoFatura.Projetado(mesVencimento, sut.DiaVencimento));
    }

    [Theory]
    [InlineData(10, 20, 3, 2026, 5, 2026, 3)]
    [InlineData(10, 20, 3, 2026, 10, 2026, 3)]
    [InlineData(10, 20, 3, 2026, 11, 2026, 2)]
    [InlineData(10, 20, 1, 2027, 11, 2026, 12)]
    [InlineData(25, 5, 4, 2026, 5, 2026, 3)]
    [InlineData(25, 5, 4, 2026, 25, 2026, 3)]
    [InlineData(25, 5, 4, 2026, 26, 2026, 2)]
    [InlineData(25, 5, 1, 2027, 5, 2026, 12)]
    [InlineData(25, 5, 2, 2027, 26, 2026, 12)]
    [InlineData(15, 15, 4, 2026, 15, 2026, 3)]
    [InlineData(15, 15, 4, 2026, 16, 2026, 2)]
    [InlineData(31, 7, 4, 2026, 28, 2026, 3)]
    public void DataOcorrenciaQueVenceEm_Deve_RecuarAteOMesDaCompra(
        int diaFechamento,
        int diaVencimento,
        int mesVencimento,
        int anoVencimento,
        int dia,
        int anoEsperado,
        int mesEsperado)
    {
        CicloFatura sut = CicloFatura.Criar((DiaVencimentoCartao)diaVencimento, (DiaFechamentoCartao)diaFechamento);

        DateOnly result = sut.DataOcorrenciaQueVenceEm(
            (MesReferencia)(mesVencimento, anoVencimento),
            (DiaOcorrenciaRecorrente)dia);

        result.Should().Be(new DateOnly(anoEsperado, mesEsperado, dia));
    }
}
