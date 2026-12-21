using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Infrastructure.Pluggy.Extensions;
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
/// <item>O <c>executionStatus</c> do item é texto no SDK, e não enum: a leitura compara com os textos de
/// <see cref="ItemExtensions"/>. Pela documentação pública da Pluggy, o <c>PARTIAL_SUCCESS</c> vem com o item
/// <c>UPDATED</c>, e o <c>USER_AUTHORIZATION_EXPIRED</c> vem na primeira atualização depois de o consentimento vencer,
/// sem que ela diga com que <c>status</c>.</item>
/// <item>No cartão, o <c>number</c> termina no final do principal vigente, que pode não ter lançamentos, e o
/// <c>creditData.additionalCards</c> traz os finais dos adicionais, entre eles o virtual. O <c>holderType</c> vem vazio,
/// e nada separa o virtual do físico. O principal substituído só aparece nos lançamentos da fatura.</item>
/// <item>O <c>number</c> do principal e o de cada adicional vieram sempre, mascarados e com os 4 últimos dígitos. O
/// cartão ou o adicional que vier sem ele fica sem final, e o final aparece nos lançamentos; o que vier com outro
/// formato falha a leitura, porque a fonte mudou.</item>
/// </list>
/// </remarks>
public static class ConexaoPluggy
{
    public static Result<ConexaoOpenFinance, FalhaOpenFinance> Criar(Item item, IEnumerable<Account> contas)
    {
        return ConectoresPluggy.ObterBanco(item.Connector.Id)
            .ToResult(FalhasPluggy.RespostaInvalida("Uma conexão configurada é de um banco que o app não conhece."))
            .Bind(banco => CriarOrigens(banco, contas).Map(origens => (banco, origens)))
            .Bind(lida => ObterSituacao(item).Map(situacao => ConexaoOpenFinance.Criar(
                lida.banco,
                situacao,
                item.ConsentimentoVenceEm,
                lida.origens)));
    }

    /// <summary>
    /// A situação do item. O consentimento vencido, o <c>LOGIN_ERROR</c> e o <c>WAITING_USER_INPUT</c> pedem que o
    /// usuário renove a autorização, e o <c>CREATED</c> é o item que ainda não terminou a primeira atualização. O
    /// consentimento vencido vale com qualquer <c>status</c>. Falha com a situação que a leitura não conhece, que vem da
    /// Pluggy, e não de quem chama.
    /// </summary>
    private static Result<SituacaoConexaoOpenFinance, FalhaOpenFinance> ObterSituacao(Item item)
    {
        if (item.AutorizacaoExpirada)
            return SituacaoConexaoOpenFinance.Expirada;

        return item.Status switch
        {
            ItemStatus.UPDATED when item.AtualizacaoParcial => SituacaoConexaoOpenFinance.AtualizadaParcialmente,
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

        if (conta.EhCartao)
            return CriarCartao(banco, referencia, conta);

        if (conta.EhContaBanco)
            return CriarConta(banco, referencia, conta);

        return FalhasPluggy.RespostaInvalida("Uma conta da Pluggy tem um tipo que a leitura não conhece.");
    }

    private static Result<OrigemOpenFinance, FalhaOpenFinance> CriarConta(Banco banco, ReferenciaOpenFinance referencia, Account conta)
    {
        return ObterTipoConta(conta.Subtype)
            .Bind(tipo => ObterSufixo(conta).Map(sufixo => (tipo, sufixo)))
            .Map(OrigemOpenFinance (lida) => ContaOpenFinance.Criar(banco, referencia, lida.tipo, lida.sufixo));
    }

    private static Result<OrigemOpenFinance, FalhaOpenFinance> CriarCartao(Banco banco, ReferenciaOpenFinance referencia, Account conta)
    {
        return ObterSufixoPrincipal(conta)
            .Bind(principal => ObterSufixosAdicionais(conta).Map(adicionais => (principal, adicionais)))
            .Map(OrigemOpenFinance (lido) => CartaoOpenFinance.Criar(banco, referencia, lido.principal, lido.adicionais));
    }

    /// <summary>O final do <c>number</c> do cartão, que é o do principal vigente; vazio quando a Pluggy não traz o número.</summary>
    private static Result<SufixoCartao?, FalhaOpenFinance> ObterSufixoPrincipal(Account conta)
    {
        if (string.IsNullOrWhiteSpace(conta.Number))
            return (SufixoCartao?)null;

        return SufixoCartao.Criar(conta.FinalNumero)
            .Map(SufixoCartao? (sufixo) => sufixo)
            .MapError(_ => FalhasPluggy.RespostaInvalida("O número de um cartão da Pluggy não tem o formato esperado."));
    }

    /// <summary>Os finais dos adicionais, na ordem da Pluggy; o adicional sem <c>number</c> fica de fora.</summary>
    private static Result<SufixoCartao[], FalhaOpenFinance> ObterSufixosAdicionais(Account conta)
    {
        List<SufixoCartao> sufixos = [];

        foreach (AdditionalCard adicional in conta.CreditData?.AdditionalCards ?? [])
        {
            if (string.IsNullOrWhiteSpace(adicional.Number))
                continue;

            Result<SufixoCartao> sufixo = SufixoCartao.Criar(adicional.FinalNumero);

            if (sufixo.IsFailure)
                return FalhasPluggy.RespostaInvalida("O número de um cartão adicional da Pluggy não tem o formato esperado.");

            sufixos.Add(sufixo.Value);
        }

        return sufixos.ToArray();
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

    /// <summary>A mensagem de falha não cita o número.</summary>
    private static Result<SufixoConta, FalhaOpenFinance> ObterSufixo(Account conta)
    {
        return SufixoConta.Criar(conta.FinalNumero)
            .MapError(_ => FalhasPluggy.RespostaInvalida("O número de uma conta da Pluggy não tem o formato esperado."));
    }
}
