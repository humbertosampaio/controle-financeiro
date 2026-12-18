using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy;

/// <summary>A <see cref="ConexaoOpenFinance"/> de um item da Pluggy e das contas dele.</summary>
/// <remarks>
/// O que se viu nos itens e nas contas reais do MeuPluggy (#29), e de que a leitura depende:
/// <list type="bullet">
/// <item>O item traz o conector do banco de origem (<see cref="ConectoresPluggy"/>), e não o do MeuPluggy.</item>
/// <item>A conta do banco é <c>BANK</c>, de subtipo <c>CHECKING_ACCOUNT</c> ou <c>SAVINGS_ACCOUNT</c>, e o cartão é
/// <c>CREDIT</c>. O subtipo não distingue a conta de pagamento da conta corrente: a conta do Mercado Pago vem como
/// corrente.</item>
/// <item>O <c>number</c> da conta tem o dígito verificador no fim, com ou sem separador, e tamanhos diferentes por banco.
/// Só os 4 últimos caracteres são lidos, numa variável local.</item>
/// <item>O vencimento do consentimento vem em UTC, com hora.</item>
/// </list>
/// </remarks>
internal static class ConexaoPluggy
{
    public static Result<ConexaoOpenFinance, FalhaOpenFinance> Criar(Item item, IEnumerable<Account> contas)
    {
        return ConectoresPluggy.ObterBanco(item.Connector.Id)
            .ToResult(FalhasPluggy.RespostaInvalida("Uma conexão configurada é de um banco que o app não conhece."))
            .Bind(banco => CriarOrigens(banco, contas).Map(origens => (banco, origens)))
            .Bind(lida => ObterSituacao(item.Status).Map(situacao => ConexaoOpenFinance.Criar(
                lida.banco,
                situacao,
                item.ConsentExpiresAt is DateTime vencimento ? DatasPluggy.ObterDataBrasilia(vencimento) : null,
                lida.origens)));
    }

    /// <summary>
    /// A situação do item. O <c>LOGIN_ERROR</c> e o <c>WAITING_USER_INPUT</c> pedem que o usuário renove a autorização,
    /// e o <c>CREATED</c> é o item que ainda não terminou a primeira atualização. Falha com a situação que a leitura não
    /// conhece, que vem da Pluggy, e não de quem chama.
    /// </summary>
    private static Result<SituacaoConexaoOpenFinance, FalhaOpenFinance> ObterSituacao(ItemStatus status)
    {
        return status switch
        {
            ItemStatus.UPDATED => SituacaoConexaoOpenFinance.Atualizada,
            ItemStatus.UPDATING or ItemStatus.CREATED => SituacaoConexaoOpenFinance.Atualizando,
            ItemStatus.OUTDATED => SituacaoConexaoOpenFinance.Desatualizada,
            ItemStatus.LOGIN_ERROR or ItemStatus.WAITING_USER_INPUT => SituacaoConexaoOpenFinance.Expirada,
            _ => FalhasPluggy.RespostaInvalida("Uma conexão da Pluggy está numa situação que a leitura não conhece."),
        };
    }

    private static Result<List<OrigemOpenFinance>, FalhaOpenFinance> CriarOrigens(Banco banco, IEnumerable<Account> contas)
    {
        List<OrigemOpenFinance> origens = [];

        foreach (Account conta in contas)
        {
            Result<OrigemOpenFinance, FalhaOpenFinance> origem = CriarOrigem(banco, conta);

            if (origem.IsFailure)
                return origem.Error;

            origens.Add(origem.Value);
        }

        return origens;
    }

    private static Result<OrigemOpenFinance, FalhaOpenFinance> CriarOrigem(Banco banco, Account conta)
    {
        ReferenciaOpenFinance referencia = (ReferenciaOpenFinance)conta.Id.ToString();

        return conta.Type switch
        {
            AccountType.CREDIT => CartaoOpenFinance.Criar(banco, referencia),
            AccountType.BANK => CriarConta(banco, referencia, conta),
            _ => FalhasPluggy.RespostaInvalida("Uma conta da Pluggy tem um tipo que a leitura não conhece."),
        };
    }

    private static Result<OrigemOpenFinance, FalhaOpenFinance> CriarConta(Banco banco, ReferenciaOpenFinance referencia, Account conta)
    {
        return ObterTipoConta(conta.Subtype)
            .Bind(tipo => ObterSufixo(conta.Number).Map(sufixo => (tipo, sufixo)))
            .Map(OrigemOpenFinance (lida) => ContaOpenFinance.Criar(banco, referencia, lida.tipo, lida.sufixo));
    }

    private static Result<TipoConta, FalhaOpenFinance> ObterTipoConta(AccountSubtype subtipo)
    {
        return subtipo switch
        {
            AccountSubtype.CHECKING_ACCOUNT => TipoConta.ContaCorrente,
            AccountSubtype.SAVINGS_ACCOUNT => TipoConta.ContaPoupanca,
            _ => FalhasPluggy.RespostaInvalida("Uma conta do banco na Pluggy tem um subtipo que a leitura não conhece."),
        };
    }

    /// <summary>Os 4 últimos caracteres do número, sem separadores. A mensagem de falha não cita o número.</summary>
    private static Result<SufixoConta, FalhaOpenFinance> ObterSufixo(string? numero)
    {
        string semSeparadores = string.Concat((numero ?? string.Empty).Where(char.IsAsciiLetterOrDigit));
        string final = semSeparadores.Length >= SufixoConta.QuantidadeCaracteres
            ? semSeparadores[^SufixoConta.QuantidadeCaracteres..]
            : semSeparadores;

        return SufixoConta.Criar(final)
            .MapError(_ => FalhasPluggy.RespostaInvalida("O número de uma conta da Pluggy não tem o formato esperado."));
    }
}
