using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Options;
using ControleFinanceiro.Agente.Tests.Infraestrutura;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using NSubstitute;
using Opcoes = Microsoft.Extensions.Options.Options;

namespace ControleFinanceiro.Agente.Tests.Conversa;

public sealed class ConversaConciliacaoTests
{
    private const int Ano = 2026;
    private const int Mes = 3;

    private readonly IDestinoSugestoes _destinoSugestoes = Substitute.For<IDestinoSugestoes>();

    [Theory, AutoData]
    public async Task ConciliarAsync_Quando_ModeloRegistraSugestao_Deve_EntregarERelatar(Guid idTransacao, Guid idDespesa)
    {
        ModeloDeTeste modelo = new(
            ModeloDeTeste.Chamando(Listagem(Tools.ListarTransacoesSemVinculo), Listagem(Tools.ListarDespesasPendentes)),
            ModeloDeTeste.Chamando((RegistrarSugestaoFerramenta.NomeRegistrarSugestao, Sugestao(idTransacao, idDespesa))),
            ModeloDeTeste.Concluindo());

        Result<RelatoConciliacao> result = await Conciliar(modelo, Ferramentas(idTransacao, idDespesa));

        RelatoConciliacao relato = result.Should().Succeed().Subject;
        relato.QuantidadeAceitas.Should().Be(1);
        relato.NaoAvaliadas.Should().BeEmpty();
        await _destinoSugestoes.Received(1).EntregarAsync(
            Arg.Is<SugestaoVinculo>(sugestao => sugestao.IdTransacao == IdTransacao.From(idTransacao)),
            Arg.Any<CancellationToken>());
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Quando_ModeloNaoTrataTransacaoListada_Deve_RelatarComoNaoAvaliada(Guid idTransacao, Guid idDespesa)
    {
        ModeloDeTeste modelo = new(
            ModeloDeTeste.Chamando(Listagem(Tools.ListarTransacoesSemVinculo)),
            ModeloDeTeste.Concluindo());

        Result<RelatoConciliacao> result = await Conciliar(modelo, Ferramentas(idTransacao, idDespesa));

        result.Should().Succeed().Which.NaoAvaliadas.Should().Equal(IdTransacao.From(idTransacao));
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Quando_ModeloPedeFerramentaNaoOferecida_Deve_ResponderSemExecutar(Guid idTransacao, Guid idDespesa)
    {
        ModeloDeTeste modelo = new(
            ModeloDeTeste.Chamando((Tools.ConfirmarVinculo, Sugestao(idTransacao, idDespesa))),
            ModeloDeTeste.Concluindo());

        await Conciliar(modelo, Ferramentas(idTransacao, idDespesa));

        modelo.ResultadosDevolvidos.Single().Result.Should().Be("Ferramenta desconhecida: nada foi executado.");
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Quando_FerramentaLanca_Deve_ResponderSemAMensagemDaExcecao(Guid idDespesa)
    {
        const string Segredo = "conta 12345-6";
        AIFunction listagemQueLanca = AIFunctionFactory.Create(
            new Func<int, int, string>((ano, mes) => throw new InvalidOperationException(Segredo)),
            Tools.ListarTransacoesSemVinculo);
        FerramentasConciliacao ferramentas = new(
            [listagemQueLanca, ServidorDeTeste.Ferramenta(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(idDespesa))],
            ServidorDeTeste.PreverVinculoAceito());
        ModeloDeTeste modelo = new(ModeloDeTeste.Chamando(Listagem(Tools.ListarTransacoesSemVinculo)), ModeloDeTeste.Concluindo());

        await Conciliar(modelo, ferramentas);

        modelo.ResultadosDevolvidos.Single().Result.Should().Be("A ferramenta falhou. Siga com as demais transações.");
        modelo.Enviadas.SelectMany(mensagens => mensagens).Select(mensagem => mensagem.Text).Should().NotContain(texto => texto.Contains(Segredo));
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Quando_ModeloPassaDoMaximoIteracoes_Deve_Falhar(Guid idTransacao, Guid idDespesa)
    {
        ModeloDeTeste modelo = new(
            ModeloDeTeste.Chamando(Listagem(Tools.ListarTransacoesSemVinculo)),
            ModeloDeTeste.Chamando(Listagem(Tools.ListarTransacoesSemVinculo)),
            ModeloDeTeste.Concluindo());

        Result<RelatoConciliacao> result = await Conciliar(modelo, Ferramentas(idTransacao, idDespesa), maximoIteracoes: 2);

        result.Should().FailWith("A conciliação passou de 2 idas ao modelo sem terminar; as sugestões já entregues ficam.");
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Quando_ModeloPedeOutroMes_Deve_ListarOMesDaConciliacao(Guid idTransacao)
    {
        List<(int Ano, int Mes)> pedidos = [];
        AIFunction listagem = AIFunctionFactory.Create(
            (int ano, int mes) =>
            {
                pedidos.Add((ano, mes));
                return ServidorDeTeste.TransacoesListadas(idTransacao).ToJsonString();
            },
            Tools.ListarTransacoesSemVinculo);
        FerramentasConciliacao ferramentas = new([listagem], ServidorDeTeste.PreverVinculoAceito());
        Dictionary<string, object?> outroMes = new() { [Tools.Parametros.Ano] = Ano - 1, [Tools.Parametros.Mes] = Mes + 1 };
        ModeloDeTeste modelo = new(
            ModeloDeTeste.Chamando((Tools.ListarTransacoesSemVinculo, outroMes)),
            ModeloDeTeste.Concluindo());

        await Conciliar(modelo, ferramentas);

        pedidos.Should().Equal((Ano, Mes));
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Deve_OferecerApenasAsListagensEAsFerramentasLocais(Guid idTransacao, Guid idDespesa)
    {
        ModeloDeTeste modelo = new(ModeloDeTeste.Concluindo());

        await Conciliar(modelo, Ferramentas(idTransacao, idDespesa));

        modelo.Opcoes.Single()!.Tools!.Select(ferramenta => ferramenta.Name).Should().BeEquivalentTo(
            Tools.ListarTransacoesSemVinculo,
            Tools.ListarDespesasPendentes,
            RegistrarSugestaoFerramenta.NomeRegistrarSugestao,
            RegistrarSugestaoFerramenta.NomeRegistrarSemSugestao);
    }

    [Theory, AutoData]
    public async Task ConciliarAsync_Deve_SomarOUsoDeTodasAsIdas(Guid idTransacao, Guid idDespesa)
    {
        ChatResponse primeira = ModeloDeTeste.Chamando(Listagem(Tools.ListarTransacoesSemVinculo));
        primeira.Usage = new UsageDetails { InputTokenCount = 100, OutputTokenCount = 10 };
        ChatResponse segunda = ModeloDeTeste.Concluindo();
        segunda.Usage = new UsageDetails { InputTokenCount = 200, OutputTokenCount = 20 };
        ModeloDeTeste modelo = new(primeira, segunda);

        Result<RelatoConciliacao> result = await Conciliar(modelo, Ferramentas(idTransacao, idDespesa));

        result.Should().Succeed().Which.Uso.Should().Be(new UsoTokens(Entrada: 300, Saida: 30));
    }

    /// <summary>O servidor com uma transação sem vínculo e uma despesa pendente, que a prévia aceita.</summary>
    private static FerramentasConciliacao Ferramentas(Guid idTransacao, Guid idDespesa)
    {
        return new FerramentasConciliacao(
            [
                ServidorDeTeste.Ferramenta(Tools.ListarTransacoesSemVinculo, ServidorDeTeste.TransacoesListadas(idTransacao)),
                ServidorDeTeste.Ferramenta(Tools.ListarDespesasPendentes, ServidorDeTeste.DespesasListadas(idDespesa)),
            ],
            ServidorDeTeste.PreverVinculoAceito());
    }

    private static (string, Dictionary<string, object?>) Listagem(string nome) => (nome, new() { [Tools.Parametros.Ano] = Ano, [Tools.Parametros.Mes] = Mes });

    private static Dictionary<string, object?> Sugestao(Guid idTransacao, Guid idDespesa)
    {
        return new Dictionary<string, object?>
        {
            [Tools.Parametros.IdTransacao] = idTransacao,
            [Tools.Parametros.IdDespesa] = idDespesa,
            ["confianca"] = NivelConfianca.Alta.Name,
            ["criterios"] = new[] { CriterioSugestao.Valor.Name },
            ["motivo"] = "O valor bate.",
        };
    }

    private Task<Result<RelatoConciliacao>> Conciliar(ModeloDeTeste modelo, FerramentasConciliacao ferramentas, int maximoIteracoes = 30)
    {
        ConversaConciliacao sut = new(
            modelo.Cliente,
            _destinoSugestoes,
            Opcoes.Create(new AgenteOptions { Modelo = "modelo", MaximoIteracoes = maximoIteracoes }));

        return sut.ConciliarAsync(Ano, Mes, ferramentas, CancellationToken.None);
    }
}
