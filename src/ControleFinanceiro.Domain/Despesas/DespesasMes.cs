using ControleFinanceiro.Domain.Shared.ValueObjects;
using System.Collections;

namespace ControleFinanceiro.Domain.Despesas;

/// <summary>
/// As despesas de um mês, gravadas e projetadas: todas com pagamento nele, e no máximo uma de cada recorrente.
/// </summary>
/// <remarks>
/// Só o <see cref="Services.ProjecaoDespesasRecorrentesService"/> a monta, porque ele confere o dono e projeta as que faltam.
/// </remarks>
public sealed class DespesasMes : IReadOnlyCollection<DespesaMes>
{
    private readonly DespesaMes[] _despesas;

    public MesReferencia Mes { get; }

    public int Count => _despesas.Length;

    /// <exception cref="ArgumentException">
    /// Quando uma despesa não tem pagamento no mês ou uma recorrente tem mais de uma: os dois são bug de quem chama.
    /// </exception>
    internal DespesasMes(MesReferencia mes, IEnumerable<DespesaMes> despesas)
    {
        DespesaMes[] despesasMes = despesas.ToArray();

        if (despesasMes.Any(d => !d.Despesa.TemPagamentoNoMes(mes)))
            throw new ArgumentException("A lista traz uma despesa de outro mês.", nameof(despesas));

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
