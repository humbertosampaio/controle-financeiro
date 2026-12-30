using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// O pagamento da fatura anterior que a fatura traz, como veio da fonte: é dado da fatura, e não uma transação, porque o
/// dinheiro saiu da conta, onde a saída já é a transação. O final é o que a fonte deu, que pode não ser de cartão nenhum,
/// como o <c>0000</c> do Mercado Pago: o pagamento é sempre do principal vigente. A descrição fica no banco local e não
/// vai ao modelo.
/// </summary>
public sealed class PagamentoFaturaAnterior : ValueObject
{
    public DateOnly Data { get; private set; }
    public ReaisNaoNegativo Valor { get; private set; } = null!;
    public TextoObrigatorio Descricao { get; private set; } = null!;

    /// <summary>O final que a fonte deu ao lançamento do pagamento.</summary>
    public SufixoCartao Sufixo { get; private set; } = null!;

    private PagamentoFaturaAnterior()
    {
    }

    private PagamentoFaturaAnterior(DateOnly data, ReaisNaoNegativo valor, TextoObrigatorio descricao, SufixoCartao sufixo)
    {
        Data = data;
        Valor = valor;
        Descricao = descricao;
        Sufixo = sufixo;
    }

    public static PagamentoFaturaAnterior Criar(DateOnly data, ReaisNaoNegativo valor, TextoObrigatorio descricao, SufixoCartao sufixo) =>
        new(data, valor, descricao, sufixo);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Data;
        yield return Valor;
        yield return Descricao;
        yield return Sufixo;
    }
}
