using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Tests.Infraestrutura;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Agente.Tests.Conversa;

public sealed class EstadoConciliacaoTests
{
    private readonly EstadoConciliacao _sut = new();

    [Theory, AutoData]
    public void AnotarListagem_Quando_TransacoesSemVinculo_Deve_ListarCadaId(Guid primeira, Guid segunda)
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(primeira, segunda));

        _sut.ConferirTransacao(IdTransacao.From(primeira)).Should().Succeed();
        _sut.ConferirTransacao(IdTransacao.From(segunda)).Should().Succeed();
    }

    [Theory, AutoData]
    public void AnotarListagem_Quando_DespesasPendentes_Deve_ListarODaDespesa(Guid idDespesa)
    {
        _sut.AnotarListagem(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(idDespesa));

        _sut.DespesaListada(IdDespesa.From(idDespesa)).Should().BeTrue();
    }

    /// <summary>Uma listagem nova sem regra aqui iria ao modelo sem que ninguém conferisse se trouxe a lista.</summary>
    [Theory, AutoData]
    public void AnotarListagem_Quando_OutraFerramenta_Deve_Lancar(Guid idTransacao)
    {
        Action anotar = () => _sut.AnotarListagem(Tools.ListarTransacoes, ServidorDeTeste.TransacoesListadas(idTransacao));

        anotar.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(Tools.ListarTransacoesSemVinculo)]
    [InlineData(Tools.ListarDespesasPendentes)]
    public void AnotarListagem_Quando_ListagemFalhou_Deve_Falhar(string listagem)
    {
        _sut.AnotarListagem(listagem, conteudo: null)
            .Should().FailWith($"A ferramenta {listagem} do servidor MCP falhou; veja o log do servidor.");
    }

    /// <summary>O mês sem transações termina com sucesso, e não como o que não foi lido.</summary>
    [Fact]
    public void AnotarListagem_Quando_SemTransacoes_Deve_TerSucesso()
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas()).Should().Succeed();
    }

    [Fact]
    public void AnotarListagem_Quando_SemDespesas_Deve_TerSucesso()
    {
        _sut.AnotarListagem(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas()).Should().Succeed();
    }

    [Theory, AutoData]
    public void Relatar_Quando_TransacaoListadaSemRegistro_Deve_FicarNaoAvaliada(Guid avaliada, Guid naoAvaliada, UsoTokens uso)
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(avaliada, naoAvaliada));
        _sut.RegistrarSemSugestao(new TransacaoSemSugestao(IdTransacao.From(avaliada), (TextoObrigatorio)"Nenhuma despesa serve."));

        RelatoConciliacao relato = _sut.Relatar(uso);

        relato.NaoAvaliadas.Should().Equal(IdTransacao.From(naoAvaliada));
        relato.Uso.Should().Be(uso);
    }

    [Theory, DomainAutoData]
    public void Relatar_Quando_TransacaoRegistradaSemSugestao_Deve_TrazerOMotivo(TransacaoSemSugestao semSugestao, UsoTokens uso)
    {
        _sut.RegistrarSemSugestao(semSugestao);

        _sut.Relatar(uso).SemSugestao.Should().Equal(semSugestao);
    }

    [Theory, DomainAutoData]
    public void Relatar_Quando_SugestoesAceitas_Deve_TrazerNaOrdemDoRegistro(SugestaoVinculo primeiraSugestao, SugestaoVinculo segundaSugestao, UsoTokens uso)
    {
        _sut.RegistrarAceita(primeiraSugestao);
        _sut.RegistrarAceita(segundaSugestao);

        _sut.Relatar(uso).Aceitas.Should().Equal(primeiraSugestao, segundaSugestao);
    }

    [Theory, AutoData]
    public void Relatar_Quando_PreviaIndisponivel_Deve_FicarNaoAvaliada(Guid idTransacao, UsoTokens uso)
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));

        _sut.RegistrarPreviaIndisponivel(IdTransacao.From(idTransacao));

        _sut.Relatar(uso).NaoAvaliadas.Should().Equal(IdTransacao.From(idTransacao));
    }

    /// <summary>A mesma transação listada de novo, numa segunda chamada da listagem, não aparece duas vezes no relato.</summary>
    [Theory, AutoData]
    public void Relatar_Quando_TransacaoListadaDuasVezes_Deve_AparecerUmaVez(Guid idTransacao, UsoTokens uso)
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));

        _sut.Relatar(uso).NaoAvaliadas.Should().Equal(IdTransacao.From(idTransacao));
    }
}
