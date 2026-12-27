namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;

public sealed record class ListarTransferenciasPropriasDoMesRequest
{
    /// <summary>Vem da rota.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da query string.</summary>
    public int Ano { get; init; }

    /// <summary>Vem da query string.</summary>
    public int Mes { get; init; }
}
