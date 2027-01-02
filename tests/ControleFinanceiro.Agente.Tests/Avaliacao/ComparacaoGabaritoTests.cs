using AutoFixture;
using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Sugestoes;

namespace ControleFinanceiro.Agente.Tests.Avaliacao;

public sealed class ComparacaoGabaritoTests
{
    [Theory, DomainAutoData]
    public void Comparar_Quando_SugeriuADespesaDoGabarito_Deve_ContarAcerto([Frozen] IdTransacao idTransacao, SugestaoVinculo sugestao)
    {
        VinculoEsperado par = NoMes(idTransacao, sugestao.IdDespesa);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([par], [sugestao], Relato());

        result.Transacoes.Should().ContainSingle().Which.Resultado.Should().Be(ResultadoAvaliacao.Acerto);
        result.ComVinculoNoMes.Should().Be(new ContagemAvaliacao(Acerto: 1, Erro: 0, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 0));
        result.TaxaAcerto.Should().Be(1m);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_SugeriuOutraDespesa_Deve_ContarErro(
        [Frozen] IdTransacao idTransacao,
        SugestaoVinculo sugestao,
        IdDespesa despesaEsperada)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(idTransacao, despesaEsperada)], [sugestao], Relato());

        TransacaoAvaliada avaliada = result.Transacoes.Single();
        avaliada.Resultado.Should().Be(ResultadoAvaliacao.Erro);
        avaliada.IdDespesaEsperada.Should().Be(despesaEsperada);
        avaliada.IdDespesaSugerida.Should().Be(sugestao.IdDespesa);
        result.TaxaAcerto.Should().Be(0m);
    }

    /// <summary>A taxa mede a despesa sugerida: acertar só na alternativa ainda é erro.</summary>
    [Theory, DomainAutoData]
    public void Comparar_Quando_DespesaDoGabaritoEhAlternativa_Deve_ContarErro(
        [Frozen] IdTransacao idTransacao,
        SugestaoVinculo sugestao,
        IdDespesa despesaEsperada)
    {
        SugestaoVinculo sugestaoAmbigua = sugestao.ComAlternativas(despesaEsperada);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(idTransacao, despesaEsperada)], [sugestaoAmbigua], Relato());

        result.Transacoes.Should().ContainSingle().Which.Resultado.Should().Be(ResultadoAvaliacao.Erro);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_ParNoMesRegistradoSemSugestao_Deve_ContarSemSugestaoNoGrupoComVinculo(
        IdTransacao idTransacao,
        IdDespesa idDespesa)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(idTransacao, idDespesa)], sugestoes: [], Relato(semSugestao: [idTransacao]));

        result.ComVinculoNoMes.SemSugestao.Should().Be(1);
        result.ComVinculoNoMes.Total.Should().Be(1);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_ParNoMesNaoAvaliado_Deve_ContarNaoAvaliada(IdTransacao idTransacao, IdDespesa idDespesa)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(idTransacao, idDespesa)], sugestoes: [], Relato(naoAvaliadas: [idTransacao]));

        result.ComVinculoNoMes.NaoAvaliada.Should().Be(1);
        result.TaxaAcerto.Should().Be(0m);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_SugeriuSemParNoGabarito_Deve_ContarSugestaoIndevida(SugestaoVinculo sugestao)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], [sugestao], Relato());

        result.SemVinculo.Should().Be(new ContagemAvaliacao(Acerto: 0, Erro: 0, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 1));
        result.ComVinculoNoMes.Total.Should().Be(0);
        result.TaxaAcerto.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_SemParERegistradaSemSugestao_Deve_ContarSemSugestaoNoGrupoSemVinculo(IdTransacao idTransacao)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], sugestoes: [], Relato(semSugestao: [idTransacao]));

        result.SemVinculo.SemSugestao.Should().Be(1);
        result.Transacoes.Single().Grupo.Should().Be(GrupoAvaliacao.SemVinculo);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_SemParENaoAvaliada_Deve_ContarNaoAvaliadaNoGrupoSemVinculo(IdTransacao idTransacao)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], sugestoes: [], Relato(naoAvaliadas: [idTransacao]));

        result.SemVinculo.NaoAvaliada.Should().Be(1);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_DespesaDoParEmOutroMes_Deve_ContarAParteForaDaTaxa(
        [Frozen] IdTransacao idTransacao,
        SugestaoVinculo sugestao)
    {
        VinculoEsperado parForaDoMes = new(idTransacao, sugestao.IdDespesa, DespesaNoMes: false, TransacaoNoMes: true, ApenasDocumento: false);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([parForaDoMes], [sugestao], Relato());

        result.ForaDoMes.Acerto.Should().Be(1);
        result.ComVinculoNoMes.Total.Should().Be(0);
        result.PorConfianca.Values.Sum(contagem => contagem.Total).Should().Be(0);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_TransacaoDoParEmOutroMes_Deve_ContarADespesaAParte(IdTransacao idTransacao, IdDespesa idDespesa)
    {
        VinculoEsperado parTransacaoForaDoMes = new(idTransacao, idDespesa, DespesaNoMes: true, TransacaoNoMes: false, ApenasDocumento: false);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([parTransacaoForaDoMes], sugestoes: [], Relato());

        result.QuantidadeDespesasComTransacaoForaDoMes.Should().Be(1);
        result.Transacoes.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Comparar_Deve_ContarPorNivelDeConfianca([Frozen] IdTransacao idTransacao, SugestaoVinculo sugestao)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(idTransacao, sugestao.IdDespesa)], [sugestao], Relato());

        result.PorConfianca[sugestao.Confianca].Acerto.Should().Be(1);
        result.PorConfianca
            .Where(nivel => nivel.Key != sugestao.Confianca)
            .Should().OnlyContain(nivel => nivel.Value.Total == 0);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_ConfiancaAlta_Deve_ContarNosDoisLimiares(Fixture fixture)
    {
        SugestaoVinculo sugestao = CriarSugestaoCom(fixture, NivelConfianca.Alta);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(sugestao.IdTransacao, sugestao.IdDespesa)], [sugestao], Relato());

        result.Transacoes.Single().LimiaresVinculoAutomatico.Should().Equal(NivelConfianca.Media, NivelConfianca.Alta);
        result.PorLimiarVinculoAutomatico[NivelConfianca.Media].Acerto.Should().Be(1);
        result.PorLimiarVinculoAutomatico[NivelConfianca.Alta].Acerto.Should().Be(1);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_ConfiancaMedia_Deve_ContarApenasNoLimiarMedia(Fixture fixture)
    {
        SugestaoVinculo sugestao = CriarSugestaoCom(fixture, NivelConfianca.Media);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([NoMes(sugestao.IdTransacao, sugestao.IdDespesa)], [sugestao], Relato());

        result.PorLimiarVinculoAutomatico[NivelConfianca.Media].Acerto.Should().Be(1);
        result.PorLimiarVinculoAutomatico[NivelConfianca.Alta].Total.Should().Be(0);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_ConfiancaBaixa_Deve_NaoContarEmNenhumLimiar(Fixture fixture)
    {
        SugestaoVinculo sugestao = CriarSugestaoCom(fixture, NivelConfianca.Baixa);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], [sugestao], Relato());

        result.Transacoes.Single().LimiaresVinculoAutomatico.Should().BeEmpty();
        result.PorLimiarVinculoAutomatico.Values.Should().OnlyContain(contagem => contagem.Total == 0);
    }

    /// <summary>A alternativa torna a sugestão ambígua, e o agente a deixa pendente qualquer que seja a confiança.</summary>
    [Theory, DomainAutoData]
    public void Comparar_Quando_ConfiancaAltaComAlternativa_Deve_NaoContarEmNenhumLimiar(Fixture fixture, IdDespesa alternativa)
    {
        SugestaoVinculo sugestaoAmbigua = CriarSugestaoCom(fixture, NivelConfianca.Alta).ComAlternativas(alternativa);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], [sugestaoAmbigua], Relato());

        result.PorLimiarVinculoAutomatico.Values.Should().OnlyContain(contagem => contagem.Total == 0);
    }

    /// <summary>Os três jeitos de errar: outra despesa no mês, outra despesa fora do mês e a transação sem par.</summary>
    [Theory, DomainAutoData]
    public void Comparar_Quando_SugestoesErradasNosTresGrupos_Deve_ContarTodasNaTaxaDoLimiar(Fixture fixture, IdDespesa despesaEsperada)
    {
        SugestaoVinculo sugestaoCerta = CriarSugestaoCom(fixture, NivelConfianca.Alta);
        SugestaoVinculo sugestaoErradaNoMes = CriarSugestaoCom(fixture, NivelConfianca.Alta);
        SugestaoVinculo sugestaoErradaForaDoMes = CriarSugestaoCom(fixture, NivelConfianca.Alta);
        SugestaoVinculo sugestaoIndevida = CriarSugestaoCom(fixture, NivelConfianca.Alta);
        VinculoEsperado parForaDoMes = NoMes(sugestaoErradaForaDoMes.IdTransacao, despesaEsperada) with { DespesaNoMes = false };

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(
            [NoMes(sugestaoCerta.IdTransacao, sugestaoCerta.IdDespesa), NoMes(sugestaoErradaNoMes.IdTransacao, despesaEsperada), parForaDoMes],
            [sugestaoCerta, sugestaoErradaNoMes, sugestaoErradaForaDoMes, sugestaoIndevida],
            Relato());

        ContagemAvaliacao contagem = result.PorLimiarVinculoAutomatico[NivelConfianca.Alta];
        contagem.Should().Be(new ContagemAvaliacao(Acerto: 1, Erro: 2, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 1));
        contagem.TaxaSugestoesErradas.Should().Be(0.75m);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_SemSugestaoNoLimiar_Deve_DarTaxaSugestoesErradasNula(IdTransacao idTransacaoSemSugestao, IdTransacao idTransacaoNaoAvaliada)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], sugestoes: [], Relato([idTransacaoSemSugestao], [idTransacaoNaoAvaliada]));

        result.PorLimiarVinculoAutomatico.Keys.Should().BeEquivalentTo([NivelConfianca.Media, NivelConfianca.Alta]);
        result.PorLimiarVinculoAutomatico.Values.Should().OnlyContain(contagem => contagem.TaxaSugestoesErradas == null);
    }

    [Theory, DomainAutoData]
    public void Comparar_Quando_ParApenasPeloDocumento_Deve_ContarNoEfeitoDaMascara(
        IdTransacao outraTransacao,
        [Frozen] IdTransacao idTransacao,
        SugestaoVinculo sugestao,
        IdDespesa outraDespesa)
    {
        VinculoEsperado apenasDocumento = new(idTransacao, outraDespesa, DespesaNoMes: true, TransacaoNoMes: true, ApenasDocumento: true);
        VinculoEsperado peloNome = NoMes(outraTransacao, outraDespesa);

        RelatorioAvaliacao result = ComparacaoGabarito.Comparar([apenasDocumento, peloNome], [sugestao], Relato(naoAvaliadas: [outraTransacao]));

        result.ApenasDocumento.Should().Be(new ContagemAvaliacao(Acerto: 0, Erro: 1, SemSugestao: 0, NaoAvaliada: 0, SugestaoIndevida: 0));
        result.ComVinculoNoMes.Total.Should().Be(2);
    }

    [Theory, DomainAutoData]
    public void Comparar_Deve_LevarOsTokensDoRelato(UsoTokens uso)
    {
        RelatorioAvaliacao result = ComparacaoGabarito.Comparar(gabarito: [], sugestoes: [], Relato(uso: uso));

        result.Uso.Should().Be(uso);
    }

    private static SugestaoVinculo CriarSugestaoCom(Fixture fixture, NivelConfianca confianca)
    {
        fixture.Inject(confianca);
        return fixture.Create<SugestaoVinculo>();
    }

    private static VinculoEsperado NoMes(IdTransacao idTransacao, IdDespesa idDespesa) =>
        new(idTransacao, idDespesa, DespesaNoMes: true, TransacaoNoMes: true, ApenasDocumento: false);

    private static RelatoConciliacao Relato(IdTransacao[]? semSugestao = null, IdTransacao[]? naoAvaliadas = null, UsoTokens? uso = null)
    {
        TransacaoSemSugestao[] registradas = (semSugestao ?? [])
            .Select(id => new TransacaoSemSugestao(id, (TextoObrigatorio)"Nenhuma despesa combina."))
            .ToArray();

        return new RelatoConciliacao(Aceitas: [], registradas, naoAvaliadas ?? [], uso ?? new UsoTokens(Entrada: 0, Saida: 0));
    }
}
