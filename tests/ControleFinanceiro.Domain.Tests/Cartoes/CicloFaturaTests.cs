using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Cartoes;

public sealed class CicloFaturaTests
{
    [Theory, DomainAutoData]
    public void ObterVencimentoNoMes_Deve_SerODiaDeVencimentoDoCicloNoMes(CicloFatura sut, MesReferencia mesVencimento)
    {
        VencimentoFatura result = sut.ObterVencimentoNoMes(mesVencimento);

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

    [Fact]
    public void Padrao_Deve_VencerNoDia1EFecharNoDia25()
    {
        CicloFatura.Padrao.Should().Be(CicloFatura.Criar((DiaVencimentoCartao)1, (DiaFechamentoCartao)25));
    }

    [Theory, DomainAutoData]
    public void Estimar_Deve_SerODiaMaisFrequenteDeCadaDataComOrigemOpenFinance(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance[] faturas =
        [
            modelo.Em(new DateOnly(2026, 03, 10), new DateOnly(2026, 03, 02)),
            modelo.Em(new DateOnly(2026, 04, 13), new DateOnly(2026, 04, 03)),
            modelo.Em(new DateOnly(2026, 05, 10), new DateOnly(2026, 05, 03)),
        ];

        CicloEstimado result = CicloFatura.Estimar(faturas);

        result.Should().Be(new CicloEstimado(
            CicloFatura.Criar((DiaVencimentoCartao)10, (DiaFechamentoCartao)3),
            OrigemCicloFatura.OpenFinance));
    }

    [Theory, DomainAutoData]
    public void Estimar_Quando_Empate_Deve_SerODiaDaDataMaisRecente(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance[] faturas =
        [
            modelo.Em(new DateOnly(2026, 05, 12), new DateOnly(2026, 04, 28)),
            modelo.Em(new DateOnly(2026, 03, 10), new DateOnly(2026, 02, 28)),
            modelo.Em(new DateOnly(2026, 04, 12), new DateOnly(2026, 03, 31)),
            modelo.Em(new DateOnly(2026, 02, 10), new DateOnly(2026, 01, 31)),
        ];

        CicloEstimado result = CicloFatura.Estimar(faturas);

        result.Ciclo.Should().Be(CicloFatura.Criar((DiaVencimentoCartao)12, (DiaFechamentoCartao)28));
    }

    [Theory, DomainAutoData]
    public void Estimar_Quando_VencimentoDepoisDoDia28_Deve_SerODiaComoVeio(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance[] faturas = [modelo.Em(new DateOnly(2026, 03, 30), new DateOnly(2026, 03, 21))];

        CicloEstimado result = CicloFatura.Estimar(faturas);

        result.Ciclo.DiaVencimento.Should().Be((DiaVencimentoCartao)30);
    }

    [Theory, DomainAutoData]
    public void Estimar_Quando_FaturaSemFechamento_Deve_SerOPadrao(FaturaOpenFinance modelo)
    {
        FaturaOpenFinance[] faturas =
        [
            modelo.Em(new DateOnly(2026, 03, 10), new DateOnly(2026, 03, 02)),
            modelo.Em(new DateOnly(2026, 04, 10), fechamento: null),
        ];

        CicloEstimado result = CicloFatura.Estimar(faturas);

        result.Should().Be(new CicloEstimado(CicloFatura.Padrao, OrigemCicloFatura.Padrao));
    }

    [Fact]
    public void Estimar_Quando_SemFaturas_Deve_SerOPadrao()
    {
        CicloEstimado result = CicloFatura.Estimar([]);

        result.Should().Be(new CicloEstimado(CicloFatura.Padrao, OrigemCicloFatura.Padrao));
    }

    [Fact]
    public void ObterVencimentoNoMes_Quando_MesSemODia_Deve_SerOUltimoDiaDoMes()
    {
        CicloFatura sut = CicloFatura.Criar((DiaVencimentoCartao)31, (DiaFechamentoCartao)20);

        VencimentoFatura result = sut.ObterVencimentoNoMes((MesReferencia)(02, 2026));

        result.Value.Should().Be(new DateOnly(2026, 02, 28));
    }
}

file static class FaturasCicloDeTeste
{
    extension(FaturaOpenFinance modelo)
    {
        /// <summary>A fatura com os lançamentos do modelo, no vencimento e no fechamento pedidos.</summary>
        public FaturaOpenFinance Em(DateOnly vencimento, DateOnly? fechamento)
        {
            return FaturaOpenFinance
                .Criar(modelo.Banco, (VencimentoFatura)vencimento, fechamento, modelo.TotalCobrado, modelo.Lancamentos, pagamentosAnteriores: [])
                .Value;
        }
    }
}
