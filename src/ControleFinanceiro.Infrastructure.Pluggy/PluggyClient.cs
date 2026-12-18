using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Infrastructure.Pluggy.Options;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Pluggy.SDK;
using Pluggy.SDK.Errors;
using Pluggy.SDK.Model;
using Polly;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>
/// As chamadas à Pluggy de uma sincronização, pelo <see cref="PluggyAPI"/> do SDK, que autentica na primeira chamada e
/// guarda a apiKey, que vale 2 horas e que ele não renova. Por isso a instância vive o tempo de uma sincronização, e
/// nunca é singleton.
/// </summary>
/// <remarks>
/// É um client tipado: o <see cref="HttpClient"/> vem do <see cref="IHttpClientFactory"/>, com a resiliência do host. O SDK não aceita
/// <see cref="CancellationToken"/>: o cancelamento deixa de esperar a chamada, que termina sozinha. Toda falha prevista
/// vira <see cref="FalhaOpenFinance"/>, e o tipo do SDK nunca sai deste projeto.
/// </remarks>
internal sealed class PluggyClient
{
    private readonly PluggyAPI _api;

    public PluggyClient(HttpClient httpClient, IOptions<PluggyOptions> opcoes)
    {
        PluggyOptions pluggyOptions = opcoes.Value;

        _api = new PluggyAPI(pluggyOptions.ClientId, pluggyOptions.ClientSecret, httpClient, pluggyOptions.Url.ToString().TrimEnd('/'));
        Itens = pluggyOptions.Itens;
    }

    /// <summary>Os itemIds configurados.</summary>
    public IReadOnlyList<Guid> Itens { get; }

    /// <summary>O item da conexão, com o conector, a situação e o vencimento do consentimento.</summary>
    public Task<Result<Item, FalhaOpenFinance>> ObterItemAsync(Guid idItem, CancellationToken cancellationToken) =>
        ChamarAsync(_api.FetchItem(idItem), cancellationToken);

    /// <summary>As contas e os cartões do item.</summary>
    public Task<Result<IList<Account>, FalhaOpenFinance>> ListarContasAsync(Guid idItem, CancellationToken cancellationToken) =>
        ChamarAsync(ListarContasAsync(idItem), cancellationToken);

    /// <summary>
    /// As transações da conta ou do cartão no período, de todas as páginas do cursor do <c>/v2/transactions</c>. Pede um
    /// dia a mais de cada lado, porque a Pluggy filtra pela data em UTC: as pontas do período em Brasília vêm inteiras,
    /// e quem lê descarta o que cai fora dele.
    /// </summary>
    public Task<Result<IList<Transaction>, FalhaOpenFinance>> ListarTransacoesAsync(
        Guid idConta,
        Periodo periodo,
        CancellationToken cancellationToken)
    {
        TransactionCursorParameters parametros = new()
        {
            DateFrom = periodo.Inicio.AddDays(-1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            DateTo = periodo.Fim.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
        };

        return ChamarAsync(_api.FetchAllTransactions(idConta, parametros), cancellationToken);
    }

    private async Task<IList<Account>> ListarContasAsync(Guid idItem)
    {
        PageResults<Account> contas = await _api.FetchAccounts(idItem, type: null);

        return contas.Results;
    }

    /// <summary>
    /// Espera a chamada. Falha com a tradução da <see cref="FalhasPluggy"/> quando a Pluggy recusa, não responde ou
    /// responde o que o SDK não lê.
    /// </summary>
    private static async Task<Result<T, FalhaOpenFinance>> ChamarAsync<T>(Task<T> chamada, CancellationToken cancellationToken)
    {
        try
        {
            return await chamada.WaitAsync(cancellationToken);
        }
        catch (ApiException excecao)
        {
            return FalhasPluggy.Traduzir(excecao);
        }
        catch (Exception excecao) when (excecao is HttpRequestException or ExecutionRejectedException or TimeoutException)
        {
            return FalhasPluggy.Indisponivel;
        }
        catch (JsonException)
        {
            return FalhasPluggy.RespostaInvalida("A Pluggy respondeu num formato que a leitura não entende.");
        }
    }
}
