using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>Uma linha do extrato de uma conta, que nunca traz parcela nem a marca de pagamento da fatura.</summary>
public sealed class LancamentoConta : Lancamento
{
    private LancamentoConta(
        DateOnly data,
        TimeOnly? hora,
        Reais valor,
        TextoObrigatorio descricao,
        Contraparte contraparte,
        string? categoriaBanco,
        OperacaoInvestimento operacaoInvestimento,
        IdentidadeLancamento identidade)
            : base(data, hora, valor, descricao, contraparte, categoriaBanco, identidade)
    {
        OperacaoInvestimento = ObterOperacaoPeloSentido(operacaoInvestimento);
    }

    /// <summary>
    /// A operação de investimento que a fonte informou, com o rendimento só na entrada; fora da identidade, para a releitura não
    /// duplicar a linha.
    /// </summary>
    public OperacaoInvestimento OperacaoInvestimento { get; }

    public static LancamentoConta Criar(
        DateOnly data,
        TimeOnly? hora,
        Reais valor,
        TextoObrigatorio descricao,
        Contraparte contraparte,
        string? categoriaBanco,
        OperacaoInvestimento operacaoInvestimento,
        IdentidadeLancamento identidade)
    {
        return new LancamentoConta(data, hora, valor, descricao, contraparte, categoriaBanco, operacaoInvestimento, identidade);
    }

    /// <summary>O texto da contraparte na saída, nulo em boleto e tarifa.</summary>
    public override string? TextoBeneficiario => TextoBeneficiarioDe(EhSaida, Contraparte);

    /// <summary>A regra do <see cref="TextoBeneficiario"/>, também para a transação, que não guarda o lançamento.</summary>
    internal static string? TextoBeneficiarioDe(bool ehSaida, Contraparte contraparte) => ehSaida ? contraparte.Texto : null;

    /// <summary>Só o que entra na conta é rendimento: o que sai numa operação de investimento é o dinheiro investido.</summary>
    private OperacaoInvestimento ObterOperacaoPeloSentido(OperacaoInvestimento informada) =>
        informada == OperacaoInvestimento.Rendimento && !EhEntrada ? OperacaoInvestimento.Capital : informada;

    protected override IEnumerable<object?> ComponentesIgualdadeOrigem() => [OperacaoInvestimento];
}
