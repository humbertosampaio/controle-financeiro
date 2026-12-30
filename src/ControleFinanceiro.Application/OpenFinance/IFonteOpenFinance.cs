using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Porta de leitura do Open Finance: as conexões autorizadas pelo usuário, o extrato de uma conta num período e as
/// faturas fechadas de um cartão. Devolve os value objects do domínio que a importação recebe, e o provedor fica no
/// adaptador.
/// </summary>
/// <remarks>
/// Uma instância serve a uma sincronização: o adaptador pode autenticar uma vez e reaproveitar a credencial entre as
/// chamadas dela. As mensagens de falha nunca trazem o corpo da resposta do provedor.
/// </remarks>
public interface IFonteOpenFinance
{
    /// <summary>
    /// As conexões configuradas, com a situação, o vencimento do consentimento e as contas e os cartões de cada uma.
    /// Falha quando o provedor recusa a credencial ou está fora do ar, ou quando uma conexão configurada não existe mais
    /// nele.
    /// </summary>
    Task<Result<IReadOnlyList<ConexaoOpenFinance>, FalhaOpenFinance>> ListarConexoesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// O extrato da conta no período: só os lançamentos já efetivados, com a data no período, com as duas pontas.
    /// </summary>
    Task<Result<Extrato, FalhaOpenFinance>> LerExtratoAsync(
        ContaOpenFinance conta,
        Periodo periodo,
        CancellationToken cancellationToken);

    /// <summary>
    /// As faturas fechadas do cartão cujos lançamentos efetivados caem no período, uma por fatura, com o vencimento
    /// exato e, quando a fonte o informa, o total que o banco cobrou, em ordem de vencimento. Vazia quando nenhum lançamento
    /// do período é de fatura fechada.
    /// </summary>
    /// <remarks>
    /// A fatura que fechou ou começou antes do início do período, ou fechou depois do fim, fica de fora, para não vir
    /// cortada, e quem chama não precisa alinhar as pontas com um fechamento. Da mais antiga que a fonte lista
    /// não se sabe o começo, e da sem fechamento, nenhuma das pontas: elas vêm, e podem trazer só parte dos lançamentos.
    /// </remarks>
    Task<Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance>> LerFaturasFechadasAsync(
        CartaoOpenFinance cartao,
        Periodo periodo,
        CancellationToken cancellationToken);
}
