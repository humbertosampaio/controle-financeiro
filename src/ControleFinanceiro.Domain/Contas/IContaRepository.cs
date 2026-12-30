namespace ControleFinanceiro.Domain.Contas;

/// <summary>Enxerga só as contas do usuário atual.</summary>
public interface IContaRepository
{
    /// <summary>Todas as contas do usuário atual, na coleção que confere a regra entre elas.</summary>
    Task<ContasUsuario> ListarAsync(CancellationToken cancellationToken);

    Task AdicionarAsync(ContaBancaria conta, CancellationToken cancellationToken);
}
