using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// A compra lançada na fatura do cartão: a transação do cartão que cobrou a despesa e o valor que ela fixou. Cobrar não é
/// pagar: quem paga a despesa do cartão é a saída da conta que pagou a fatura.
/// </summary>
public sealed class Cobranca : ValueObject
{
    public IdTransacao IdTransacao { get; }
    public ReaisNaoNegativo Valor { get; }

    /// <summary>A entrada da mesma fatura que devolveu a compra inteira, ou nulo enquanto nenhuma a devolveu.</summary>
    public IdTransacao? IdTransacaoEstorno { get; }

    /// <summary>Verdadeiro quando um estorno devolveu a compra: a despesa não é mais gasto.</summary>
    public bool FoiEstornada => IdTransacaoEstorno is not null;

    public Cobranca(IdTransacao idTransacao, ReaisNaoNegativo valor)
        : this(idTransacao, valor, idTransacaoEstorno: null)
    {
    }

    private Cobranca(IdTransacao idTransacao, ReaisNaoNegativo valor, IdTransacao? idTransacaoEstorno)
    {
        IdTransacao = idTransacao;
        Valor = valor;
        IdTransacaoEstorno = idTransacaoEstorno;
    }

    /// <summary>
    /// A mesma cobrança, agora devolvida pelo estorno. A já estornada falha com <see cref="ErroCobrancaJaEstornada"/>.
    /// </summary>
    /// <remarks>Interno porque só o <see cref="Services.ConciliacaoEstornosService"/> confere que o estorno é desta compra.</remarks>
    internal Result<Cobranca, Erro> Estornar(IdTransacao idTransacaoEstorno)
    {
        if (FoiEstornada)
            return ErroCobrancaJaEstornada.Instancia;

        return new Cobranca(IdTransacao, Valor, idTransacaoEstorno);
    }

    /// <summary>
    /// Verdadeiro quando a cobrança foi estornada e a transação é a compra devolvida ou o estorno que a devolveu.
    /// </summary>
    public bool TemEstornoCom(IdTransacao idTransacao) =>
        FoiEstornada && (IdTransacao == idTransacao || IdTransacaoEstorno == idTransacao);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return IdTransacao;
        yield return Valor;
        yield return IdTransacaoEstorno;
    }
}
