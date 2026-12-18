using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.OpenFinance;

/// <summary>
/// Porta de leitura do Open Finance: as conexões autorizadas pelo usuário, o extrato de uma conta num período e as
/// faturas fechadas de um cartão. Devolve os mesmos value objects da importação de arquivo, e o provedor fica no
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
    /// Falha quando a fonte não está configurada, quando o provedor recusa a credencial ou está fora do ar, ou quando uma
    /// conexão configurada não existe mais nele.
    /// </summary>
    Task<Result<IReadOnlyList<ConexaoOpenFinance>, FalhaOpenFinance>> ListarConexoesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// O extrato da conta no período: só os lançamentos já efetivados, com a data no período, com as duas pontas.
    /// </summary>
    Task<Result<ExtratoOpenFinance, FalhaOpenFinance>> LerExtratoAsync(
        ContaOpenFinance conta,
        Periodo periodo,
        CancellationToken cancellationToken);

    /// <summary>
    /// As faturas fechadas do cartão cujos lançamentos efetivados caem no período, uma por fatura, com o vencimento
    /// exato, em ordem de vencimento. Vazia quando nenhum lançamento do período é de fatura fechada.
    /// </summary>
    /// <remarks>
    /// A fatura traz só os lançamentos do período: quem chama escolhe o início depois do fechamento da última fatura já
    /// importada, para cada fatura vir inteira. A fatura que fechou antes do início do período fica de fora.
    /// </remarks>
    Task<Result<IReadOnlyList<Fatura>, FalhaOpenFinance>> LerFaturasFechadasAsync(
        CartaoOpenFinance cartao,
        Periodo periodo,
        CancellationToken cancellationToken);
}
