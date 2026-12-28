namespace ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;

public sealed record class ListarMovimentosEmpresaDoMesRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da query string.</summary>
    public int Ano { get; init; }

    /// <summary>Vem da query string.</summary>
    public int Mes { get; init; }
}
