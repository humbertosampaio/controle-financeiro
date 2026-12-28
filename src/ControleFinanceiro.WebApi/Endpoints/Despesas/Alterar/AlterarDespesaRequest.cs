namespace ControleFinanceiro.WebApi.Endpoints.Despesas.Alterar;

public sealed record class AlterarDespesaRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdDespesa { get; init; }

    /// <summary>
    /// A categoria nova. Obrigatória por ser o único campo que a rota altera: sem ela, a requisição não muda nada.
    /// </summary>
    public Guid IdCategoria { get; init; }
}
