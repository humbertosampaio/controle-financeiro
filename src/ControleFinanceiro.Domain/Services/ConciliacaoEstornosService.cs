using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ParEstorno = (ControleFinanceiro.Domain.Transacoes.TransacaoCartao Estorno, ControleFinanceiro.Domain.Transacoes.TransacaoCartao Compra);

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Registra cada estorno da fatura do cartão na cobrança da compra que ele devolveu, reconhecida pelo
/// <see cref="TransacaoCartao.EhEstornoDe"/>, e a despesa ou a parcela fica estornada. Só vale o par único nos dois
/// sentidos: um estorno só para a compra e uma compra só para o estorno, tenha ela despesa ou não. O estorno sem par, com
/// empate ou de compra ainda sem despesa não é registrado por palpite. Só as despesas mudam, cada uma sozinha, e as transações
/// são apenas lidas. A idempotência vem do estado, porque só entram transações que nenhuma cobrança estornada guarda.
/// </summary>
public static class ConciliacaoEstornosService
{
    /// <param name="transacoesFaturas">
    /// Todas as transações das faturas a conciliar, e só do usuário: sem uma das compras iguais, o empate não aparece.
    /// </param>
    /// <param name="despesas">As despesas do usuário, entre elas todas as que alguma compra dessas faturas cobrou; as outras são ignoradas.</param>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    /// <exception cref="InvalidOperationException">Quando o estorno falha depois do emparelhamento: é bug.</exception>
    public static ConciliacaoEstornos Conciliar(
        IdUsuario idUsuario,
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas,
        IReadOnlyCollection<Despesa> despesas)
    {
        transacoesFaturas.ConferirDono(idUsuario, nameof(transacoesFaturas));
        despesas.ConferirDono(idUsuario, nameof(despesas));

        TransacaoCartao[] transacoesSemEstornoRegistrado = ObterTransacoesSemEstornoRegistrado(transacoesFaturas, despesas);

        List<TransacaoCartao> comCobranca = [];
        foreach (ParEstorno par in Emparelhar(transacoesSemEstornoRegistrado))
        {
            Maybe<IDespesaDoCartao> despesaCobrada = ObterDespesaCobrada(par.Compra, despesas);
            if (despesaCobrada.HasNoValue)
                continue;

            Estornar(despesaCobrada.Value, par);
            comCobranca.Add(par.Estorno);
        }

        TransacaoCartao[] semCobranca = transacoesSemEstornoRegistrado
            .Where(transacao => transacao.EhEntrada)
            .Except(comCobranca)
            .ToArray();

        return new ConciliacaoEstornos(comCobranca, semCobranca);
    }

    /// <summary>
    /// Os estornos da <paramref name="fatura"/> que nenhuma despesa guarda, e que por isso o pagamento dela não desconta.
    /// Entra também o de compra sem despesa e o que ainda não foi conciliado. Nada é alterado.
    /// </summary>
    /// <param name="transacoesFaturas">As transações da fatura; as de outra são ignoradas.</param>
    /// <param name="despesasCobradas">As despesas que alguma compra da fatura cobrou.</param>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    public static IReadOnlyList<TransacaoCartao> ListarEstornosSemCobranca(
        IdUsuario idUsuario,
        FaturaCartao fatura,
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas,
        IReadOnlyCollection<Despesa> despesasCobradas)
    {
        transacoesFaturas.ConferirDono(idUsuario, nameof(transacoesFaturas));
        despesasCobradas.ConferirDono(idUsuario, nameof(despesasCobradas));

        return ObterTransacoesSemEstornoRegistrado(transacoesFaturas, despesasCobradas)
            .Where(transacao => transacao.EhEntrada && transacao.CompoeTotalFatura(fatura))
            .ToList();
    }

    /// <summary>As transações que nenhuma cobrança estornada guarda, nem como a compra, nem como o estorno.</summary>
    private static TransacaoCartao[] ObterTransacoesSemEstornoRegistrado(
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas,
        IReadOnlyCollection<Despesa> despesasCobradas)
    {
        IDespesaDoCartao[] despesasDoCartao = despesasCobradas.OfType<IDespesaDoCartao>().ToArray();

        return transacoesFaturas
            .Where(transacao => !Array.Exists(despesasDoCartao, despesa => despesa.TemEstornoCom(transacao.Id)))
            .ToArray();
    }

    /// <summary>Os pares em que o estorno só devolve aquela compra e a compra só é devolvida por aquele estorno.</summary>
    private static ParesUnicos<TransacaoCartao, TransacaoCartao> Emparelhar(TransacaoCartao[] transacoesSemEstornoRegistrado)
    {
        IEnumerable<ParEstorno> paresPossiveis = transacoesSemEstornoRegistrado
            .SelectMany(estorno => transacoesSemEstornoRegistrado
                .Where(estorno.EhEstornoDe)
                .Select(compra => (Estorno: estorno, Compra: compra)));

        return new ParesUnicos<TransacaoCartao, TransacaoCartao>(paresPossiveis);
    }

    /// <summary>A despesa que a compra cobrou, vazia quando o texto dela ainda não é alias de nenhum beneficiário.</summary>
    private static Maybe<IDespesaDoCartao> ObterDespesaCobrada(TransacaoCartao compra, IReadOnlyCollection<Despesa> despesasCobradas)
    {
        return despesasCobradas
            .Where(despesa => despesa.PagamentoCobradoPor(compra.Id).HasValue)
            .OfType<IDespesaDoCartao>()
            .TryFirst();
    }

    private static void Estornar(IDespesaDoCartao despesa, ParEstorno par)
    {
        UnitResult<Erro> result = despesa.EstornarCobranca(par.Compra.Id, par.Estorno.Id);

        // A despesa foi achada pela compra, e a compra já estornada não entra no emparelhamento.
        if (result.IsFailure)
            throw new InvalidOperationException($"Estorno recusado na conciliação dos estornos: {result.Error}");
    }
}
