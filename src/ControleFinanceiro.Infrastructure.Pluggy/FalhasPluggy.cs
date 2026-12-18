using ControleFinanceiro.Application.OpenFinance;
using Pluggy.SDK.Errors;
using System.Net;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>
/// As falhas da fonte, com mensagens fixas. Nenhuma traz o corpo da resposta da Pluggy nem a mensagem da exceção,
/// que podem citar dados das contas: só o código HTTP.
/// </summary>
internal static class FalhasPluggy
{
    public static readonly FalhaOpenFinance Autenticacao = new(
        TipoFalhaOpenFinance.Autenticacao,
        "A Pluggy recusou as credenciais configuradas.");

    public static readonly FalhaOpenFinance ConexaoExpirada = new(
        TipoFalhaOpenFinance.ConexaoExpirada,
        "Uma conexão configurada não existe mais na Pluggy: renove a autorização no MeuPluggy e atualize os itens na configuração do host.");

    public static readonly FalhaOpenFinance Indisponivel = new(
        TipoFalhaOpenFinance.Indisponivel,
        "A Pluggy está indisponível ou recusou o pedido por excesso de chamadas: tente de novo mais tarde.");

    /// <summary>A resposta que a fonte não entende, sem o conteúdo dela.</summary>
    public static FalhaOpenFinance RespostaInvalida(string motivo) => new(TipoFalhaOpenFinance.RespostaInvalida, motivo);

    /// <summary>
    /// A falha de uma chamada à Pluggy. O SDK lança a <see cref="ApiException"/> com o código HTTP, e o código zero
    /// quando nem houve resposta.
    /// </summary>
    public static FalhaOpenFinance Traduzir(ApiException excecao)
    {
        return excecao.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => Autenticacao,
            HttpStatusCode.NotFound => ConexaoExpirada,
            0 or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => Indisponivel,
            >= HttpStatusCode.InternalServerError => Indisponivel,
            _ => RespostaInvalida($"A Pluggy recusou o pedido, com o código HTTP {(int)excecao.StatusCode}."),
        };
    }
}
