using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// Uma conexão que o usuário autorizou no Open Finance, num banco: a situação dela, o vencimento do consentimento e as
/// contas e os cartões que ela dá a ler.
/// </summary>
public sealed class ConexaoOpenFinance : ValueObject
{
    /// <summary>Com quantos dias de antecedência o vencimento do consentimento vira aviso.</summary>
    internal const int DiasAvisoConsentimento = 30;

    private const string RenovacaoMudaIdentificador =
        "Ao renovar a autorização, a conexão muda de identificador e precisa ser atualizada na configuração.";

    private const string ExtratoFaturasPodemVirIncompletos = "o extrato e as faturas podem vir incompletos.";

    public Banco Banco { get; }
    public SituacaoConexaoOpenFinance Situacao { get; }

    /// <summary>O dia em que o consentimento vence; vazio quando a fonte não informa.</summary>
    public DateOnly? ConsentimentoVenceEm { get; }

    /// <summary>As contas e os cartões, na ordem da fonte.</summary>
    public IReadOnlyList<OrigemOpenFinance> Origens { get; }

    /// <summary>As origens que são conta, na ordem da fonte.</summary>
    public IReadOnlyList<ContaOpenFinance> Contas { get; }

    /// <summary>As origens que são cartão, na ordem da fonte.</summary>
    public IReadOnlyList<CartaoOpenFinance> Cartoes { get; }

    private ConexaoOpenFinance(
        Banco banco,
        SituacaoConexaoOpenFinance situacao,
        DateOnly? consentimentoVenceEm,
        IEnumerable<OrigemOpenFinance> origens)
    {
        Banco = banco;
        Situacao = situacao;
        ConsentimentoVenceEm = consentimentoVenceEm;
        Origens = origens.ToList().AsReadOnly();
        Contas = Origens.OfType<ContaOpenFinance>().ToList().AsReadOnly();
        Cartoes = Origens.OfType<CartaoOpenFinance>().ToList().AsReadOnly();
    }

    /// <exception cref="ArgumentException">Quando uma origem é de outro banco.</exception>
    public static ConexaoOpenFinance Criar(
        Banco banco,
        SituacaoConexaoOpenFinance situacao,
        DateOnly? consentimentoVenceEm,
        IEnumerable<OrigemOpenFinance> origens)
    {
        List<OrigemOpenFinance> lista = origens.ToList();

        if (lista.Any(origem => origem.Banco != banco))
            throw new ArgumentException("Toda origem da conexão é do banco dela.", nameof(origens));

        return new ConexaoOpenFinance(banco, situacao, consentimentoVenceEm, lista);
    }

    /// <summary>
    /// Confere que a autorização vale: falha quando a conexão está <see cref="SituacaoConexaoOpenFinance.Expirada"/>, e
    /// então as origens dela não se leem.
    /// </summary>
    public Result ConferirAutorizacao()
    {
        return Result.FailureIf(
            Situacao == SituacaoConexaoOpenFinance.Expirada,
            $"A autorização da conexão com o {Banco} expirou: renove-a no Open Finance. {RenovacaoMudaIdentificador}");
    }

    /// <summary>
    /// Confere que o consentimento não está perto de vencer: falha, como aviso, quando ele vence em até
    /// <see cref="DiasAvisoConsentimento"/> dias depois de <paramref name="hoje"/>, ou já venceu. Passa quando a fonte não
    /// informa o vencimento.
    /// </summary>
    public Result ConferirConsentimento(DateOnly hoje)
    {
        if (ConsentimentoVenceEm is not DateOnly vencimento)
            return Result.Success();

        return Result.FailureIf(
            ConsentimentoVenceEmBreve(vencimento, hoje),
            $"O consentimento da conexão com o {Banco} vence em {vencimento.ToStringPtBr()}: renove a autorização antes disso. {RenovacaoMudaIdentificador}");
    }

    /// <summary>
    /// O consentimento vence em até <see cref="DiasAvisoConsentimento"/> dias depois de <paramref name="hoje"/>, ou já
    /// venceu.
    /// </summary>
    private static bool ConsentimentoVenceEmBreve(DateOnly vencimento, DateOnly hoje)
    {
        return vencimento <= hoje.AddDays(DiasAvisoConsentimento);
    }

    /// <summary>
    /// Confere que a última atualização da conexão terminou com todos os dados: falha, como aviso, quando a conexão está
    /// <see cref="SituacaoConexaoOpenFinance.Atualizando"/>, <see cref="SituacaoConexaoOpenFinance.Desatualizada"/> ou
    /// <see cref="SituacaoConexaoOpenFinance.AtualizadaParcialmente"/>, porque o extrato e as faturas podem vir incompletos.
    /// </summary>
    public Result ConferirAtualizacao()
    {
        if (Situacao == SituacaoConexaoOpenFinance.Atualizando)
            return Result.Failure($"A conexão com o {Banco} está sendo atualizada: {ExtratoFaturasPodemVirIncompletos}");

        if (Situacao == SituacaoConexaoOpenFinance.Desatualizada)
            return Result.Failure($"A última atualização da conexão com o {Banco} falhou: o extrato e as faturas são os da atualização anterior.");

        if (Situacao == SituacaoConexaoOpenFinance.AtualizadaParcialmente)
            return Result.Failure($"A última atualização da conexão com o {Banco} terminou sem alguns dados: {ExtratoFaturasPodemVirIncompletos}");

        return Result.Success();
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Banco;
        yield return Situacao;
        yield return ConsentimentoVenceEm;

        foreach (OrigemOpenFinance origem in Origens)
            yield return origem;
    }
}
