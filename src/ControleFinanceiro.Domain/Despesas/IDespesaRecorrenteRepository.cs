namespace ControleFinanceiro.Domain.Despesas;

/// <summary>Enxerga só as despesas recorrentes do usuário atual.</summary>
public interface IDespesaRecorrenteRepository
{
    Task<IReadOnlyList<DespesaRecorrente>> ListarAsync(CancellationToken cancellationToken);

    /// <summary>A recorrente de outro usuário não é encontrada, como a que não existe.</summary>
    Task<Maybe<DespesaRecorrente>> ObterAsync(IdDespesaRecorrente idDespesaRecorrente, CancellationToken cancellationToken);

    Task AdicionarAsync(DespesaRecorrente despesaRecorrente, CancellationToken cancellationToken);
}
