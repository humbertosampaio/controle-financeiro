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

    [Theory, DomainAutoData]
    public void ConferirPeriodoEscolhido_Quando_DentroDoHistorico_Deve_DevolverOPeriodoEscolhido(DateOnly hoje)
    {
        Periodo escolhido = Periodo.Criar(hoje.AddMonths(-6), hoje.AddDays(-10)).Value;

        Result<Periodo, ErroPeriodoForaHistorico> result = JanelaSincronizacaoService.ConferirPeriodoEscolhido(escolhido, hoje);

        result.Should().Succeed().Which.Should().Be(escolhido);
    }

    [Theory, DomainAutoData]
    public void ConferirPeriodoEscolhido_Quando_NasDuasPontasDoHistorico_Deve_DevolverOPeriodoEscolhido(DateOnly hoje)
    {
        DateOnly inicioHistorico = hoje.AddMonths(-12);
        Periodo escolhido = Periodo.Criar(inicioHistorico, hoje).Value;

        Result<Periodo, ErroPeriodoForaHistorico> result = JanelaSincronizacaoService.ConferirPeriodoEscolhido(escolhido, hoje);

        result.Should().Succeed().Which.Should().Be(escolhido);
    }

    [Theory, DomainAutoData]
    public void ConferirPeriodoEscolhido_Quando_FimDepoisDeHoje_Deve_FalharForaDoHistorico(DateOnly hoje)
    {
        DateOnly amanha = hoje.AddDays(1);
        Periodo escolhido = Periodo.Criar(hoje.AddMonths(-1), amanha).Value;

        Result<Periodo, ErroPeriodoForaHistorico> result = JanelaSincronizacaoService.ConferirPeriodoEscolhido(escolhido, hoje);

        result.Should().Fail().Which.Should().Be(ErroPeriodoForaHistorico.Instancia);
    }

    [Theory, DomainAutoData]
    public void ConferirPeriodoEscolhido_Quando_InicioAntesDoHistorico_Deve_FalharForaDoHistorico(DateOnly hoje)
    {
        DateOnly vesperaHistorico = hoje.AddMonths(-12).AddDays(-1);
        Periodo escolhido = Periodo.Criar(vesperaHistorico, hoje.AddMonths(-1)).Value;

        Result<Periodo, ErroPeriodoForaHistorico> result = JanelaSincronizacaoService.ConferirPeriodoEscolhido(escolhido, hoje);

        result.Should().Fail().Which.Should().Be(ErroPeriodoForaHistorico.Instancia);
    }
}
