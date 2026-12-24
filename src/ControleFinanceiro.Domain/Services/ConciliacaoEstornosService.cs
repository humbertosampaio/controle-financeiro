using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ParEstorno = (ControleFinanceiro.Domain.Transacoes.TransacaoCartao Estorno, ControleFinanceiro.Domain.Transacoes.TransacaoCartao Compra);

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Liga cada estorno da fatura do cartão à cobrança da compra que ele devolveu, reconhecida pelo
/// <see cref="TransacaoCartao.EhEstornoDe"/>, e a despesa ou a parcela fica estornada. Só vale o par único nos dois
/// sentidos: um estorno só para a compra e uma compra só para o estorno, tenha ela despesa ou não. O estorno sem par, com
/// empate ou de compra ainda sem despesa não é ligado por palpite. Só as despesas mudam, cada uma sozinha, e as transações
/// são apenas lidas. A idempotência vem do estado, porque só entram transações que nenhum estorno já ligou.
/// </summary>
public static class ConciliacaoEstornosService
{
    /// <param name="transacoesFaturas">
    /// Todas as transações das faturas a conciliar, e só do usuário: sem uma das compras iguais, o empate não aparece.
    /// </param>
    /// <param name="despesasCobradas">As despesas que alguma compra dessas faturas cobrou, e só as do usuário.</param>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    /// <exception cref="InvalidOperationException">Quando o estorno falha depois do emparelhamento: é bug.</exception>
    public static ConciliacaoEstornos Conciliar(
        IdUsuario idUsuario,
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas,
        IReadOnlyCollection<Despesa> despesasCobradas)
    {
        transacoesFaturas.ConferirDono(idUsuario, nameof(transacoesFaturas));
        despesasCobradas.ConferirDono(idUsuario, nameof(despesasCobradas));

        TransacaoCartao[] transacoesSemEstornoLigado = ObterTransacoesSemEstornoLigado(transacoesFaturas, despesasCobradas);

        int ligados = 0;
        foreach (ParEstorno par in Emparelhar(transacoesSemEstornoLigado))
        {
            Maybe<IDespesaDoCartao> despesaCobrada = ObterDespesaCobrada(par.Compra, despesasCobradas);
            if (despesaCobrada.HasNoValue)
                continue;

            Estornar(despesaCobrada.Value, par);
            ligados++;
        }

        return new ConciliacaoEstornos(ligados, transacoesSemEstornoLigado.Count(t => t.EhEntrada) - ligados);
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

        return ObterTransacoesSemEstornoLigado(transacoesFaturas, despesasCobradas)
            .Where(transacao => transacao.EhEntrada && transacao.CompoeTotalFatura(fatura))
            .ToList();
    }

    /// <summary>As transações que nenhuma cobrança estornada guarda, nem como a compra, nem como o estorno.</summary>
    private static TransacaoCartao[] ObterTransacoesSemEstornoLigado(
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas,
        IReadOnlyCollection<Despesa> despesasCobradas)
    {
        IDespesaDoCartao[] despesasDoCartao = despesasCobradas.OfType<IDespesaDoCartao>().ToArray();

        return transacoesFaturas
            .Where(transacao => !Array.Exists(despesasDoCartao, despesa => despesa.TemEstornoCom(transacao.Id)))
            .ToArray();
    }

    /// <summary>Os pares em que o estorno só devolve aquela compra e a compra só é devolvida por aquele estorno.</summary>
    private static ParEstorno[] Emparelhar(TransacaoCartao[] transacoesSemEstornoLigado)
    {
        ParEstorno[] pares = transacoesSemEstornoLigado
            .SelectMany(estorno => transacoesSemEstornoLigado
                .Where(estorno.EhEstornoDe)
                .Select(compra => (Estorno: estorno, Compra: compra)))
            .ToArray();

        return pares
            .Where(par => pares.Count(outro => outro.Estorno == par.Estorno) == 1)
            .Where(par => pares.Count(outro => outro.Compra == par.Compra) == 1)
            .ToArray();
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
