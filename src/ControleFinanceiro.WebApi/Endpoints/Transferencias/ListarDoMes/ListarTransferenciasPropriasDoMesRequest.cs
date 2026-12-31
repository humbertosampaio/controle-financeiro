namespace ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;

public sealed record class ListarTransferenciasPropriasDoMesRequest
{
    /// <summary>Vem da query string.</summary>
    public int Ano { get; init; }

    /// <summary>Vem da query string.</summary>
    public int Mes { get; init; }
}
