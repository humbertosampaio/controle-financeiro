using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Agente.Tests.Avaliacao;

public sealed class RelatorioAvaliacaoTests
{
    /// <summary>1 acerto em 1 e 1 em 3 dão 2 em 4, e não a média das taxas, 0,67.</summary>
    [Theory, DomainAutoData]
    public void Somar_Deve_CalcularATaxaDeAcertoPelasContagensSomadas(TransacaoAvaliada transacao, UsoTokens uso)
    {
        TransacaoAvaliada transacaoAcerto = transacao with { Grupo = GrupoAvaliacao.ComVinculoNoMes, Resultado = ResultadoAvaliacao.Acerto };
        TransacaoAvaliada transacaoErro = transacaoAcerto with { Resultado = ResultadoAvaliacao.Erro };
        RelatorioAvaliacao relatorioMesUmCaso = RelatorioAvaliacao.De([transacaoAcerto], quantidadeDespesasComTransacaoForaDoMes: 0, uso);
        RelatorioAvaliacao relatorioMesTresCasos = RelatorioAvaliacao.De([transacaoAcerto, transacaoErro, transacaoErro], quantidadeDespesasComTransacaoForaDoMes: 0, uso);

        RelatorioAvaliacao result = RelatorioAvaliacao.Somar([relatorioMesUmCaso, relatorioMesTresCasos]);

        result.ComVinculoNoMes.Should().Be(new ContagemAvaliacao(Acerto: 2, Erro: 2, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 0));
        result.TaxaAcerto.Should().Be(0.5m);
    }

    [Theory, DomainAutoData]
    public void Somar_Deve_CalcularATaxaDeSugestoesErradasDoLimiarPelasContagensSomadas(TransacaoAvaliada transacao, UsoTokens uso)
    {
        TransacaoAvaliada transacaoAcerto = transacao with
        {
            Grupo = GrupoAvaliacao.ComVinculoNoMes,
            Resultado = ResultadoAvaliacao.Acerto,
            LimiaresVinculoAutomatico = [NivelConfianca.Media],
        };
        TransacaoAvaliada transacaoErro = transacaoAcerto with { Resultado = ResultadoAvaliacao.Erro };
        RelatorioAvaliacao relatorioMesUmErro = RelatorioAvaliacao.De([transacaoErro], quantidadeDespesasComTransacaoForaDoMes: 0, uso);
        RelatorioAvaliacao relatorioMesTresAcertos = RelatorioAvaliacao.De([transacaoAcerto, transacaoAcerto, transacaoAcerto], quantidadeDespesasComTransacaoForaDoMes: 0, uso);

        RelatorioAvaliacao result = RelatorioAvaliacao.Somar([relatorioMesUmErro, relatorioMesTresAcertos]);

        result.PorLimiarVinculoAutomatico[NivelConfianca.Media].TaxaSugestoesErradas.Should().Be(0.25m);
        result.PorLimiarVinculoAutomatico[NivelConfianca.Alta].TaxaSugestoesErradas.Should().BeNull();
    }

    /// <summary>O par da saída que pagou com atraso: a transação está num mês, e a despesa, no outro.</summary>
    [Theory, DomainAutoData]
    public void Somar_Quando_ParEntreDoisMeses_Deve_ContarUmaVezEmCadaContadorEForaDaTaxaDeAcerto(TransacaoAvaliada transacao, UsoTokens uso)
    {
        TransacaoAvaliada transacaoForaDoMes = transacao with { Grupo = GrupoAvaliacao.ForaDoMes, Resultado = ResultadoAvaliacao.Acerto };
        RelatorioAvaliacao relatorioMesDespesa = RelatorioAvaliacao.De(transacoes: [], quantidadeDespesasComTransacaoForaDoMes: 1, uso);
        RelatorioAvaliacao relatorioMesTransacao = RelatorioAvaliacao.De([transacaoForaDoMes], quantidadeDespesasComTransacaoForaDoMes: 0, uso);

        RelatorioAvaliacao result = RelatorioAvaliacao.Somar([relatorioMesDespesa, relatorioMesTransacao]);

        result.ForaDoMes.Total.Should().Be(1);
        result.QuantidadeDespesasComTransacaoForaDoMes.Should().Be(1);
        result.TaxaAcerto.Should().BeNull();
        result.ApenasDocumento.TaxaAcerto.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Somar_Deve_SomarOsTokensEAsDespesasComTransacaoForaDoMes(UsoTokens primeiroUso, UsoTokens segundoUso)
    {
        RelatorioAvaliacao primeiroRelatorio = RelatorioAvaliacao.De(transacoes: [], quantidadeDespesasComTransacaoForaDoMes: 1, primeiroUso);
        RelatorioAvaliacao segundoRelatorio = RelatorioAvaliacao.De(transacoes: [], quantidadeDespesasComTransacaoForaDoMes: 2, segundoUso);

        RelatorioAvaliacao result = RelatorioAvaliacao.Somar([primeiroRelatorio, segundoRelatorio]);

        result.QuantidadeDespesasComTransacaoForaDoMes.Should().Be(3);
        result.Uso.Should().Be(new UsoTokens(primeiroUso.Entrada + segundoUso.Entrada, primeiroUso.Saida + segundoUso.Saida));
    }
}
