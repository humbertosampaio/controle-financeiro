using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Worker.OpenFinance;

/// <summary>
/// A <see cref="IFonteOpenFinance"/> do worker, que não sincroniza: não tem conexão nenhuma, e por isso não lê extrato
/// nem fatura. Existe porque o <c>AddApplication</c> registra todo app service, inclusive os da sincronização, e o
/// worker não tem a configuração da Pluggy.
/// </summary>
internal sealed class FonteOpenFinanceAusente : IFonteOpenFinance
{
    private const string SemLeitura = "O worker não lê o Open Finance: ele não tem conexão nenhuma.";

    public Task<Result<IReadOnlyList<ConexaoOpenFinance>, FalhaOpenFinance>> ListarConexoesAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(Result.Success<IReadOnlyList<ConexaoOpenFinance>, FalhaOpenFinance>([]));
    }

    /// <exception cref="InvalidOperationException">Sempre: sem conexão, não há conta a ler.</exception>
    public Task<Result<Extrato, FalhaOpenFinance>> LerExtratoAsync(ContaOpenFinance conta, Periodo periodo, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException(SemLeitura);
    }

    /// <exception cref="InvalidOperationException">Sempre: sem conexão, não há cartão a ler.</exception>
    public Task<Result<IReadOnlyList<Fatura>, FalhaOpenFinance>> LerFaturasFechadasAsync(
        CartaoOpenFinance cartao,
        Periodo periodo,
        CancellationToken cancellationToken)
    {
        throw new InvalidOperationException(SemLeitura);
    }
}
