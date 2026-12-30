using ControleFinanceiro.Domain.Shared.ValueObjects;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.VincularTransacao;

/// <summary>O <see cref="MesReferencia"/> da despesa na API: o do pagamento dela, ou o de uma das parcelas.</summary>
public sealed record class MesDespesaDto
{
    public int Ano { get; init; }

    /// <summary>De 1 a 12.</summary>
    public int Mes { get; init; }
}
