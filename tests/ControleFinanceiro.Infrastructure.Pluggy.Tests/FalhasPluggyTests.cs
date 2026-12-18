using ControleFinanceiro.Application.OpenFinance;
using Pluggy.SDK.Errors;
using System.Net;

namespace ControleFinanceiro.Infrastructure.Pluggy.Tests;

public sealed class FalhasPluggyTests
{
    /// <summary>O código que o SDK põe na exceção quando nem houve resposta.</summary>
    private const HttpStatusCode SemResposta = 0;

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public void Traduzir_Quando_CredencialRecusada_Deve_SerAutenticacao(HttpStatusCode codigo)
    {
        FalhaOpenFinance falha = FalhasPluggy.Traduzir(new ApiException(codigo));

        falha.Tipo.Should().Be(TipoFalhaOpenFinance.Autenticacao);
    }

    [Fact]
    public void Traduzir_Quando_ItemNaoEncontrado_Deve_SerConexaoExpirada()
    {
        FalhaOpenFinance falha = FalhasPluggy.Traduzir(new ApiException(HttpStatusCode.NotFound));

        falha.Tipo.Should().Be(TipoFalhaOpenFinance.ConexaoExpirada);
    }

    [Theory]
    [InlineData(SemResposta)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public void Traduzir_Quando_SemRespostaExcessoChamadasOuErroServidor_Deve_SerIndisponivel(HttpStatusCode codigo)
    {
        FalhaOpenFinance falha = FalhasPluggy.Traduzir(new ApiException(codigo));

        falha.Tipo.Should().Be(TipoFalhaOpenFinance.Indisponivel);
    }

    [Fact]
    public void Traduzir_Quando_OutroCodigo_Deve_SerRespostaInvalidaApenasComOCodigo()
    {
        FalhaOpenFinance falha = FalhasPluggy.Traduzir(new ApiException(HttpStatusCode.BadRequest));

        falha.Should().Be(new FalhaOpenFinance(TipoFalhaOpenFinance.RespostaInvalida, "A Pluggy recusou o pedido, com o código HTTP 400."));
    }
}
