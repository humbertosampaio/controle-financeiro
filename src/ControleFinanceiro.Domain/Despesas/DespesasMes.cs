using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using System.Collections;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// As despesas de um mês, gravadas e projetadas: todas com pagamento nele, e no máximo uma de cada recorrente.
/// </summary>
/// <remarks>
/// Só o <see cref="Services.ProjecaoDespesasRecorrentesService"/> a monta, porque ele confere o dono, calcula o pagamento de
/// cada uma no mês e projeta as que faltam.
/// </remarks>
public sealed class DespesasMes : IReadOnlyCollection<DespesaMes>
{
    private readonly DespesaMes[] _despesas;

    public MesReferencia Mes { get; }

    public int Count => _despesas.Length;

    /// <param name="despesas">As despesas do mês, cada uma com o pagamento dele.</param>
    /// <exception cref="ArgumentException">Quando uma recorrente tem mais de uma despesa: é bug de quem chama.</exception>
    internal DespesasMes(MesReferencia mes, IEnumerable<DespesaMes> despesas)
    {
        DespesaMes[] despesasMes = despesas.ToArray();

        bool existeRecorrenteRepetida = despesasMes
            .Where(d => d.Despesa.IdDespesaRecorrente is not null)
            .GroupBy(d => d.Despesa.IdDespesaRecorrente)
            .Any(despesasRecorrente => despesasRecorrente.Count() > 1);

        if (existeRecorrenteRepetida)
            throw new ArgumentException("A lista traz mais de uma despesa da mesma recorrente.", nameof(despesas));

        Mes = mes;
        _despesas = despesasMes;
    }

    /// <summary>A despesa com o id, gravada ou projetada; vazio quando ela não é do mês.</summary>
    public Maybe<DespesaMes> Obter(IdDespesa idDespesa) => _despesas.TryFirst(d => d.Despesa.Id == idDespesa);

    /// <summary>
    /// As despesas cujo pagamento do mês a transação fez: a simples, pela própria saída, ou as da fatura que a saída pagou.
    /// </summary>
    public IReadOnlyList<DespesaMes> ListarPagasPor(IdTransacao idTransacao) =>
        _despesas.Where(d => d.Pagamento.IdTransacao == idTransacao).ToArray();

    /// <summary>As despesas que contam no balanço do mês (<see cref="DespesaMes.EntraNoBalanco"/>).</summary>
    public IReadOnlyList<Despesa> ListarDoBalanco()
    {
        return _despesas
            .Where(d => d.EntraNoBalanco)
            .Select(d => d.Despesa)
            .ToArray();
    }

    public IEnumerator<DespesaMes> GetEnumerator() => _despesas.AsEnumerable().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
