using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Tests.Infraestrutura;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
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

        _sut.TransacaoListada(IdTransacao.From(primeira)).Should().BeTrue();
        _sut.TransacaoListada(IdTransacao.From(segunda)).Should().BeTrue();
    }

    [Theory, AutoData]
    public void AnotarListagem_Quando_DespesasPendentes_Deve_ListarODaDespesa(Guid idDespesa)
    {
        _sut.AnotarListagem(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(idDespesa));

        _sut.DespesaListada(IdDespesa.From(idDespesa)).Should().BeTrue();
    }

    /// <summary>Só as duas listagens dizem o que a conversa pode sugerir: os ids de outra ferramenta não contam.</summary>
    [Theory, AutoData]
    public void AnotarListagem_Quando_OutraFerramenta_Deve_NaoListar(Guid idTransacao)
    {
        _sut.AnotarListagem(Tools.ListarTransacoes, ServidorDeTeste.TransacoesListadas(idTransacao));

        _sut.TransacaoListada(IdTransacao.From(idTransacao)).Should().BeFalse();
    }

    [Theory, AutoData]
    public void AnotarListagem_Quando_ListagemFalhou_Deve_NaoListarNada(UsoTokens uso)
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, conteudo: null);

        _sut.Relatar(uso).NaoAvaliadas.Should().BeEmpty();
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

    /// <summary>A mesma transação listada de novo, numa segunda chamada da listagem, não aparece duas vezes no relato.</summary>
    [Theory, AutoData]
    public void Relatar_Quando_TransacaoListadaDuasVezes_Deve_AparecerUmaVez(Guid idTransacao, UsoTokens uso)
    {
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));
        _sut.AnotarListagem(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao));

        _sut.Relatar(uso).NaoAvaliadas.Should().Equal(IdTransacao.From(idTransacao));
    }
}
