using AutoFixture.Xunit2;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Tests.Infraestrutura;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.AI;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Tests.Avaliacao;

public sealed class GabaritoConciliacaoTests
{
    [Theory, AutoData]
    public async Task Ler_Deve_DevolverOsParesComAsMarcas(Guid idTransacao, Guid idDespesa)
    {
        JsonObject gabarito = ServidorDeTeste.VinculosConfirmados((idTransacao, idDespesa, DespesaNoMes: true, TransacaoNoMes: false, ApenasDocumento: true));

        Result<IReadOnlyList<VinculoEsperado>> result = GabaritoConciliacao.Ler(await ChamarAsync(gabarito));

        result.Should().Succeed().Which.Should().Equal(
            new VinculoEsperado(IdTransacao.From(idTransacao), IdDespesa.From(idDespesa), DespesaNoMes: true, TransacaoNoMes: false, ApenasDocumento: true));
    }

    [Fact]
    public async Task Ler_Quando_Vazio_Deve_DevolverListaVazia()
    {
        Result<IReadOnlyList<VinculoEsperado>> result = GabaritoConciliacao.Ler(await ChamarAsync(ServidorDeTeste.VinculosConfirmados()));

        result.Should().Succeed().Which.Should().BeEmpty();
    }

    [Fact]
    public async Task Ler_Quando_ServidorDevolveErro_Deve_FalharComOMotivo()
    {
        JsonObject erro = new() { ["erro"] = new JsonObject { ["mensagem"] = "O mês é inválido." } };

        Result<IReadOnlyList<VinculoEsperado>> result = GabaritoConciliacao.Ler(await ChamarAsync(erro));

        result.Should().FailWith("A ferramenta listar_vinculos_confirmados do servidor MCP devolveu erro: O mês é inválido.");
    }

    private static async Task<object?> ChamarAsync(JsonObject conteudo) =>
        await ServidorDeTeste.Ferramenta(Tools.ListarVinculosConfirmados, conteudo).InvokeAsync(new AIFunctionArguments());
}
