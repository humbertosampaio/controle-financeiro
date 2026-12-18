using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>
/// A <see cref="IFonteOpenFinance"/> pela Pluggy, com o conector MeuPluggy: as conexões são os itens configurados, e
/// cada leitura passa pelo mesmo <see cref="PluggyClient"/>, que autentica uma vez por instância.
/// </summary>
internal sealed class FontePluggy : IFonteOpenFinance
{
    private readonly PluggyClient _pluggyClient;

    public FontePluggy(PluggyClient pluggyClient)
    {
        _pluggyClient = pluggyClient;
    }

    public async Task<Result<IReadOnlyList<ConexaoOpenFinance>, FalhaOpenFinance>> ListarConexoesAsync(CancellationToken cancellationToken)
    {
        List<ConexaoOpenFinance> conexoes = [];

        foreach (Guid idItem in _pluggyClient.Itens)
        {
            Result<ConexaoOpenFinance, FalhaOpenFinance> conexao = await LerConexaoAsync(idItem, cancellationToken);

            if (conexao.IsFailure)
                return conexao.Error;

            conexoes.Add(conexao.Value);
        }

        return conexoes;
    }

    public async Task<Result<ExtratoOpenFinance, FalhaOpenFinance>> LerExtratoAsync(
        ContaOpenFinance conta,
        Periodo periodo,
        CancellationToken cancellationToken)
    {
        return await _pluggyClient
            .ListarTransacoesAsync(ObterIdConta(conta), periodo, cancellationToken)
            .Bind(transacoes => ExtratoPluggy.Criar(conta, periodo, transacoes));
    }

    public Task<Result<IReadOnlyList<Fatura>, FalhaOpenFinance>> LerFaturasFechadasAsync(
        CartaoOpenFinance cartao,
        Periodo periodo,
        CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <summary>A referência da origem é o id da conta na Pluggy, que esta fonte mesma deu na listagem das conexões.</summary>
    private static Guid ObterIdConta(OrigemOpenFinance origem) => Guid.Parse(origem.Referencia);

    private async Task<Result<ConexaoOpenFinance, FalhaOpenFinance>> LerConexaoAsync(Guid idItem, CancellationToken cancellationToken)
    {
        Result<Item, FalhaOpenFinance> item = await _pluggyClient.ObterItemAsync(idItem, cancellationToken);

        if (item.IsFailure)
            return item.Error;

        return await _pluggyClient
            .ListarContasAsync(idItem, cancellationToken)
            .Bind(contas => ConexaoPluggy.Criar(item.Value, contas));
    }
}
