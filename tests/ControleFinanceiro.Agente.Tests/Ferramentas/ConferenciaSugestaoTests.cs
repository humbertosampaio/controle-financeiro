using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Tests.Infraestrutura;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using System.ComponentModel.DataAnnotations;

namespace ControleFinanceiro.Agente.Tests.Ferramentas;

public sealed class ConferenciaSugestaoTests
{
    private const string Motivo = "O beneficiário e o valor batem.";

    private readonly EstadoConciliacao _estado = new();

    [Theory, DomainAutoData]
    public void ConferirSugestao_Quando_ParListado_Deve_MontarASugestao(
        Guid idTransacao,
        Guid idDespesa,
        NivelConfianca confianca,
        CriterioSugestao criterio)
    {
        Listar(idTransacao, idDespesa);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado =
            ConferenciaSugestao.ConferirSugestao(_estado, idTransacao, idDespesa, confianca.Name, [criterio.Name], Motivo, alternativas: null);

        SugestaoVinculo sugestao = resultado.Should().Succeed().Subject;
        sugestao.IdTransacao.Should().Be(IdTransacao.From(idTransacao));
        sugestao.IdDespesa.Should().Be(IdDespesa.From(idDespesa));
        sugestao.Confianca.Should().Be(confianca);
        sugestao.Criterios.Itens.Should().Equal(criterio);
        sugestao.Motivo.Value.Should().Be(Motivo);
        sugestao.Alternativas.Should().BeEmpty();
    }

    [Theory]
    [InlineAutoData("Média", "Beneficiario")]
    [InlineAutoData("Media", "Beneficiário")]
    [InlineAutoData("média", "beneficiario")]
    [InlineAutoData("MEDIA", "BENEFICIÁRIO")]
    public void ConferirSugestao_Quando_NomeComOutraGrafia_Deve_LerConfiancaECriterio(
        string confianca,
        string criterio,
        Guid idTransacao,
        Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado =
            ConferenciaSugestao.ConferirSugestao(_estado, idTransacao, idDespesa, confianca, [criterio], Motivo, alternativas: null);

        SugestaoVinculo sugestao = resultado.Should().Succeed().Subject;
        sugestao.Confianca.Should().Be(NivelConfianca.Media);
        sugestao.Criterios.Itens.Should().Equal(CriterioSugestao.Beneficiario);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_TransacaoNaoListada_Deve_RecusarComTransacaoDesconhecida(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraTransacao)
    {
        Listar(idTransacao, idDespesa);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(outraTransacao, idDespesa);

        resultado.Should().FailWith(MotivoRecusaSugestao.TransacaoDesconhecida);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_DespesaNaoListada_Deve_RecusarComDespesaDesconhecida(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraDespesa)
    {
        Listar(idTransacao, idDespesa);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(idTransacao, outraDespesa);

        resultado.Should().FailWith(MotivoRecusaSugestao.DespesaDesconhecida);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_ConfiancaForaDaLista_Deve_RecusarComConfiancaInvalida(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSugestao(
            _estado,
            idTransacao,
            idDespesa,
            "Altissima",
            [CriterioSugestao.Valor.Name],
            Motivo,
            alternativas: null);

        resultado.Should().FailWith(MotivoRecusaSugestao.ConfiancaInvalida);
    }

    [Theory]
    [InlineAutoData("Categoria")]
    [InlineAutoData(null)]
    public void ConferirSugestao_Quando_CriterioForaDaListaOuAusente_Deve_RecusarComCriterioInvalido(
        string? criterio,
        Guid idTransacao,
        Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);
        string[] criterios = criterio is null ? [] : [criterio];

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado =
            ConferenciaSugestao.ConferirSugestao(_estado, idTransacao, idDespesa, NivelConfianca.Alta.Name, criterios, Motivo, alternativas: null);

        resultado.Should().FailWith(MotivoRecusaSugestao.CriterioInvalido);
    }

    [Theory]
    [InlineAutoData("")]
    [InlineAutoData("   ")]
    public void ConferirSugestao_Quando_MotivoVazio_Deve_RecusarComMotivoVazio(string motivo, Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSugestao(
            _estado,
            idTransacao,
            idDespesa,
            NivelConfianca.Alta.Name,
            [CriterioSugestao.Valor.Name],
            motivo,
            alternativas: null);

        resultado.Should().FailWith(MotivoRecusaSugestao.MotivoVazio);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_TransacaoJaSugerida_Deve_RecusarComTransacaoJaAvaliada(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraDespesa)
    {
        Listar(idTransacao, idDespesa);
        _estado.AnotarListagem(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(outraDespesa));
        _estado.RegistrarAceita(Conferir(idTransacao, idDespesa).Value);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(idTransacao, outraDespesa);

        resultado.Should().FailWith(MotivoRecusaSugestao.TransacaoJaAvaliada);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_TransacaoRegistradaSemSugestao_Deve_RecusarComTransacaoJaAvaliada(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);
        _estado.RegistrarSemSugestao(ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, Motivo).Value);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(idTransacao, idDespesa);

        resultado.Should().FailWith(MotivoRecusaSugestao.TransacaoJaAvaliada);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_DespesaSugeridaParaOutraTransacao_Deve_RecusarComDespesaJaSugerida(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraTransacao)
    {
        Listar(idTransacao, idDespesa);
        _estado.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(outraTransacao));
        _estado.RegistrarAceita(Conferir(idTransacao, idDespesa).Value);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(outraTransacao, idDespesa);

        resultado.Should().FailWith(MotivoRecusaSugestao.DespesaJaSugerida);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_PreviaIndisponivel_Deve_RecusarComPreviaIndisponivel(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);
        _estado.RegistrarPreviaIndisponivel(IdTransacao.From(idTransacao));

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(idTransacao, idDespesa);

        resultado.Should().FailWith(MotivoRecusaSugestao.PreviaIndisponivel);
    }

    /// <summary>Só a transação ficou sem conferência: a despesa continua livre para outra.</summary>
    [Theory, AutoData]
    public void ConferirSugestao_Quando_PreviaIndisponivelDeOutraTransacao_Deve_AceitarADespesa(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraTransacao)
    {
        Listar(idTransacao, idDespesa);
        _estado.RegistrarPreviaIndisponivel(IdTransacao.From(outraTransacao));

        Conferir(idTransacao, idDespesa).Should().Succeed();
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_AlternativasListadas_Deve_LevalasNaOrdem(
        Guid idTransacao,
        Guid idDespesa,
        Guid primeiraAlternativa,
        Guid segundaAlternativa)
    {
        Listar(idTransacao, idDespesa, primeiraAlternativa, segundaAlternativa);

        Conferir(idTransacao, idDespesa, primeiraAlternativa, segundaAlternativa)
            .Should().Succeed()
            .Which.Alternativas.Should().Equal(IdDespesa.From(primeiraAlternativa), IdDespesa.From(segundaAlternativa));
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_AlternativaNaoListada_Deve_RecusarComAlternativaInvalida(
        Guid idTransacao,
        Guid idDespesa,
        Guid alternativaListada,
        Guid alternativaNaoListada)
    {
        Listar(idTransacao, idDespesa, alternativaListada);

        Result<SugestaoVinculo, MotivoRecusaSugestao> resultado = Conferir(idTransacao, idDespesa, alternativaListada, alternativaNaoListada);

        resultado.Should().FailWith(MotivoRecusaSugestao.AlternativaInvalida);
    }

    /// <summary>O modelo preenche o campo opcional com zeros, e o id do domínio não aceita o GUID vazio.</summary>
    [Theory, AutoData]
    public void ConferirSugestao_Quando_AlternativaVazia_Deve_RecusarComAlternativaInvalida(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Conferir(idTransacao, idDespesa, Guid.Empty).Should().FailWith(MotivoRecusaSugestao.AlternativaInvalida);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_AlternativaIgualADespesa_Deve_RecusarComAlternativaInvalida(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Conferir(idTransacao, idDespesa, idDespesa).Should().FailWith(MotivoRecusaSugestao.AlternativaInvalida);
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_AlternativasEmExcesso_Deve_RecusarComAlternativaInvalida(
        Guid idTransacao,
        Guid idDespesa,
        [MinLength(3), MaxLength(3)] Guid[] alternativas)
    {
        Listar(idTransacao, [idDespesa, .. alternativas]);

        Conferir(idTransacao, idDespesa, alternativas).Should().FailWith(MotivoRecusaSugestao.AlternativaInvalida);
    }

    /// <summary>A alternativa não ocupa a despesa, que segue livre para ser a sugerida de outra transação.</summary>
    [Theory, AutoData]
    public void ConferirSugestao_Quando_DespesaAlternativaDeOutraTransacao_Deve_Aceitar(
        Guid idTransacao,
        Guid idDespesa,
        Guid alternativa,
        Guid outraTransacao)
    {
        Listar(idTransacao, idDespesa, alternativa);
        _estado.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(outraTransacao));
        _estado.RegistrarAceita(Conferir(idTransacao, idDespesa, alternativa).Value);

        Conferir(outraTransacao, alternativa).Should().Succeed();
    }

    [Theory, AutoData]
    public void ConferirSugestao_Quando_AlternativaSugeridaParaOutraTransacao_Deve_Aceitar(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraTransacao,
        Guid outraDespesa)
    {
        Listar(idTransacao, idDespesa, outraDespesa);
        _estado.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(outraTransacao));
        _estado.RegistrarAceita(Conferir(idTransacao, idDespesa).Value);

        Conferir(outraTransacao, outraDespesa, idDespesa).Should().Succeed();
    }

    [Theory, AutoData]
    public void ConferirSemSugestao_Quando_TransacaoListada_Deve_MontarATransacaoSemSugestao(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Result<TransacaoSemSugestao, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, Motivo);

        TransacaoSemSugestao semSugestao = resultado.Should().Succeed().Subject;
        semSugestao.IdTransacao.Should().Be(IdTransacao.From(idTransacao));
        semSugestao.Motivo.Value.Should().Be(Motivo);
    }

    [Theory, AutoData]
    public void ConferirSemSugestao_Quando_TransacaoNaoListada_Deve_RecusarComTransacaoDesconhecida(
        Guid idTransacao,
        Guid idDespesa,
        Guid outraTransacao)
    {
        Listar(idTransacao, idDespesa);

        Result<TransacaoSemSugestao, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSemSugestao(_estado, outraTransacao, Motivo);

        resultado.Should().FailWith(MotivoRecusaSugestao.TransacaoDesconhecida);
    }

    [Theory]
    [InlineAutoData("")]
    [InlineAutoData("   ")]
    public void ConferirSemSugestao_Quando_MotivoVazio_Deve_RecusarComMotivoVazio(string motivo, Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);

        Result<TransacaoSemSugestao, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, motivo);

        resultado.Should().FailWith(MotivoRecusaSugestao.MotivoVazio);
    }

    [Theory, AutoData]
    public void ConferirSemSugestao_Quando_TransacaoJaSugerida_Deve_RecusarComTransacaoJaAvaliada(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);
        _estado.RegistrarAceita(Conferir(idTransacao, idDespesa).Value);

        Result<TransacaoSemSugestao, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, Motivo);

        resultado.Should().FailWith(MotivoRecusaSugestao.TransacaoJaAvaliada);
    }

    [Theory, AutoData]
    public void ConferirSemSugestao_Quando_TransacaoRegistradaSemSugestao_Deve_RecusarComTransacaoJaAvaliada(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);
        _estado.RegistrarSemSugestao(ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, Motivo).Value);

        Result<TransacaoSemSugestao, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, Motivo);

        resultado.Should().FailWith(MotivoRecusaSugestao.TransacaoJaAvaliada);
    }

    /// <summary>O registro sem sugestão esconderia que a transação não foi conferida.</summary>
    [Theory, AutoData]
    public void ConferirSemSugestao_Quando_PreviaIndisponivel_Deve_RecusarComPreviaIndisponivel(Guid idTransacao, Guid idDespesa)
    {
        Listar(idTransacao, idDespesa);
        _estado.RegistrarPreviaIndisponivel(IdTransacao.From(idTransacao));

        Result<TransacaoSemSugestao, MotivoRecusaSugestao> resultado = ConferenciaSugestao.ConferirSemSugestao(_estado, idTransacao, Motivo);

        resultado.Should().FailWith(MotivoRecusaSugestao.PreviaIndisponivel);
    }

    /// <summary>A transação e as despesas já listadas na conversa.</summary>
    private void Listar(Guid idTransacao, params Guid[] idsDespesas)
    {
        _estado.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));
        _estado.AnotarListagem(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(idsDespesas));
    }

    /// <summary>Uma sugestão válida para o par, para os casos em que só os ids decidem.</summary>
    private Result<SugestaoVinculo, MotivoRecusaSugestao> Conferir(Guid idTransacao, Guid idDespesa, params Guid[] alternativas)
    {
        return ConferenciaSugestao.ConferirSugestao(
            _estado,
            idTransacao,
            idDespesa,
            NivelConfianca.Alta.Name,
            [CriterioSugestao.Valor.Name],
            Motivo,
            alternativas);
    }
}
