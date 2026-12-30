using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class JanelaSincronizacaoTests
{
    [Theory, DomainAutoData]
    public void ObterPeriodoConta_Quando_SemImportacao_Deve_LerOsDozeMesesAteHoje(DateOnly hoje)
    {
        Periodo result = JanelaSincronizacao.Criar(hoje, Maybe.None).Value.ObterPeriodoConta(Maybe.None);

        result.Should().Be(Periodo.Criar(hoje.AddMonths(-12), hoje).Value);
    }

    [Fact]
    public void ObterPeriodoConta_Quando_SemImportacaoEm29DeFevereiro_Deve_ComecarEm28DeFevereiroDoAnoAnterior()
    {
        DateOnly hoje = new(2028, 2, 29);

        Periodo result = JanelaSincronizacao.Criar(hoje, Maybe.None).Value.ObterPeriodoConta(Maybe.None);

        result.Should().Be(Periodo.Criar(new DateOnly(2027, 2, 28), hoje).Value);
    }

    [Fact]
    public void ObterPeriodoConta_Quando_SemImportacaoNoInicioDoAno_Deve_ComecarNoAnoAnterior()
    {
        DateOnly hoje = new(2027, 1, 5);

        Periodo result = JanelaSincronizacao.Criar(hoje, Maybe.None).Value.ObterPeriodoConta(Maybe.None);

        result.Should().Be(Periodo.Criar(new DateOnly(2026, 1, 5), hoje).Value);
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoConta_Quando_ComImportacao_Deve_LerAReleituraDaUltima(
        ImportacaoExtrato ultimaImportacaoConta,
        byte diasDepoisFim)
    {
        DateOnly hoje = ultimaImportacaoConta.Periodo.Fim.AddDays(diasDepoisFim);

        Periodo result = JanelaSincronizacao.Criar(hoje, Maybe.None).Value.ObterPeriodoConta(ultimaImportacaoConta);

        result.Should().Be(ultimaImportacaoConta.ObterPeriodoReleitura(hoje));
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoConta_Quando_UltimaImportacaoHaMaisDeDozeMeses_Deve_ComecarDozeMesesAntesDeHoje(
        ImportacaoExtrato ultimaImportacaoConta)
    {
        DateOnly hoje = ultimaImportacaoConta.Periodo.Fim.AddMonths(13);
        DateOnly inicioHistorico = hoje.AddMonths(-12);

        Periodo result = JanelaSincronizacao.Criar(hoje, Maybe.None).Value.ObterPeriodoConta(ultimaImportacaoConta);

        result.Should().Be(Periodo.Criar(inicioHistorico, hoje).Value);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PeriodoEscolhidoTerminaAntesDeHoje_Deve_DarOEscolhidoAsContas(DateOnly hoje)
    {
        Periodo escolhido = Periodo.Criar(hoje.AddMonths(-6), hoje.AddDays(-10)).Value;

        Result<JanelaSincronizacao, ErroPeriodoFuturo> result = JanelaSincronizacao.Criar(hoje, escolhido);

        result.Should().Succeed().Which.ObterPeriodoConta(Maybe.None).Should().Be(escolhido);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PeriodoEscolhidoComecaAntesDosDozeMesesETerminaHoje_Deve_DarOEscolhidoAsContas(DateOnly hoje)
    {
        DateOnly inicioAntesDozeMeses = hoje.AddYears(-5);
        Periodo escolhido = Periodo.Criar(inicioAntesDozeMeses, hoje).Value;

        Result<JanelaSincronizacao, ErroPeriodoFuturo> result = JanelaSincronizacao.Criar(hoje, escolhido);

        result.Should().Succeed().Which.ObterPeriodoConta(Maybe.None).Should().Be(escolhido);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PeriodoEscolhidoTerminaDepoisDeHoje_Deve_FalharPeriodoFuturo(DateOnly hoje)
    {
        DateOnly amanha = hoje.AddDays(1);
        Periodo escolhido = Periodo.Criar(hoje.AddMonths(-1), amanha).Value;

        Result<JanelaSincronizacao, ErroPeriodoFuturo> result = JanelaSincronizacao.Criar(hoje, escolhido);

        result.Should().Fail().Which.Should().Be(ErroPeriodoFuturo.Instancia);
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoConta_Quando_PeriodoEscolhido_Deve_DarOEscolhidoMesmoComImportacao(ImportacaoExtrato ultimaImportacaoConta)
    {
        DateOnly hoje = ultimaImportacaoConta.Periodo.Fim.AddDays(1);
        Periodo escolhido = Periodo.Criar(hoje.AddMonths(-6), hoje).Value;
        JanelaSincronizacao sut = JanelaSincronizacao.Criar(hoje, escolhido).Value;

        Periodo result = sut.ObterPeriodoConta(ultimaImportacaoConta);

        result.Should().Be(escolhido);
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoCartao_Quando_SemPeriodoEscolhido_Deve_LerOsDozeMesesAteHoje(DateOnly hoje)
    {
        DateOnly inicioHistorico = hoje.AddMonths(-12);

        Periodo result = JanelaSincronizacao.Criar(hoje, Maybe.None).Value.ObterPeriodoCartao();

        result.Should().Be(Periodo.Criar(inicioHistorico, hoje).Value);
    }

    [Theory, DomainAutoData]
    public void ObterPeriodoCartao_Quando_PeriodoEscolhidoComecaAntesDosDozeMeses_Deve_DarOEscolhido(DateOnly hoje)
    {
        DateOnly inicioAntesDozeMeses = hoje.AddYears(-5);
        Periodo escolhido = Periodo.Criar(inicioAntesDozeMeses, hoje.AddDays(-10)).Value;
        JanelaSincronizacao sut = JanelaSincronizacao.Criar(hoje, escolhido).Value;

        Periodo result = sut.ObterPeriodoCartao();

        result.Should().Be(escolhido);
    }
}
