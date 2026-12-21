using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class JanelaSincronizacaoServiceTests
{
    [Fact]
    public void ObterPeriodoConta_Quando_SemImportacao_Deve_LerOsDozeMesesAteHoje()
    {
        DateOnly hoje = new(2026, 7, 15);

        Periodo result = JanelaSincronizacaoService.ObterPeriodoConta(Maybe.None, hoje);

        result.Should().Be(Periodo.Criar(new DateOnly(2025, 7, 15), hoje).Value);
    }

    [Fact]
    public void ObterPeriodoConta_Quando_SemImportacaoEm29DeFevereiro_Deve_ComecarEm28DeFevereiroDoAnoAnterior()
    {
        DateOnly hoje = new(2028, 2, 29);

        Periodo result = JanelaSincronizacaoService.ObterPeriodoConta(Maybe.None, hoje);

        result.Should().Be(Periodo.Criar(new DateOnly(2027, 2, 28), hoje).Value);
    }

    [Fact]
    public void ObterPeriodoConta_Quando_SemImportacaoNoInicioDoAno_Deve_ComecarNoAnoAnterior()
    {
        DateOnly hoje = new(2027, 1, 5);

        Periodo result = JanelaSincronizacaoService.ObterPeriodoConta(Maybe.None, hoje);

        result.Should().Be(Periodo.Criar(new DateOnly(2026, 1, 5), hoje).Value);
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoConta_Quando_ComImportacao_Deve_LerAReleituraDaUltima(
        ImportacaoExtrato ultimaImportacaoConta,
        byte diasDepoisFim)
    {
        DateOnly hoje = ultimaImportacaoConta.Periodo.Fim.AddDays(diasDepoisFim);

        Periodo result = JanelaSincronizacaoService.ObterPeriodoConta(ultimaImportacaoConta, hoje);

        result.Should().Be(ultimaImportacaoConta.ObterPeriodoReleitura(hoje));
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoConta_Quando_UltimaImportacaoHaMaisDeDozeMeses_Deve_ComecarDozeMesesAntesDeHoje(
        ImportacaoExtrato ultimaImportacaoConta)
    {
        DateOnly hoje = ultimaImportacaoConta.Periodo.Fim.AddMonths(13);
        DateOnly inicioHistorico = hoje.AddMonths(-12);

        Periodo result = JanelaSincronizacaoService.ObterPeriodoConta(ultimaImportacaoConta, hoje);

        result.Should().Be(Periodo.Criar(inicioHistorico, hoje).Value);
    }
}
