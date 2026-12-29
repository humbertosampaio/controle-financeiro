using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas;

/// <summary>
/// O <see cref="MesInicioRecorrente"/> na API: o primeiro mês da recorrente, que é o mês de referência da despesa. No
/// crédito, é o do vencimento da fatura.
/// </summary>
public sealed record class InicioRecorrenteDto
{
    public int Ano { get; init; }

    /// <summary>De 1 a 12.</summary>
    public int Mes { get; init; }
}
