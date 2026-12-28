namespace ControleFinanceiro.WebApi.Endpoints.Despesas.AlterarRecorrente;

public sealed record class AlterarDespesaRecorrenteRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdDespesaRecorrente { get; init; }

    /// <summary>
    /// A <see cref="Domain.Despesas.MargemValor"/> nova, em porcentagem do valor da recorrente, de 0 a 100. Obrigatória por
    /// ser o único campo que a rota altera: sem ela, a requisição não muda nada.
    /// </summary>
    public decimal? MargemValor { get; init; }
}
