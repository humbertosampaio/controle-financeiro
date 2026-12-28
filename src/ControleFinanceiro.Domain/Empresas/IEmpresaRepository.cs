namespace ControleFinanceiro.Domain.Empresas;

/// <summary>Enxerga só as empresas do usuário atual.</summary>
public interface IEmpresaRepository
{
    /// <summary>Todas as empresas do usuário atual, na ordem do cadastro, na coleção que confere as regras entre elas.</summary>
    Task<EmpresasUsuario> ListarAsync(CancellationToken cancellationToken);

    Task AdicionarAsync(Empresa empresa, CancellationToken cancellationToken);
}
