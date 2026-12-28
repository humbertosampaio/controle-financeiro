namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;

public sealed record class AlterarBeneficiarioRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdBeneficiario { get; init; }

    /// <summary>
    /// O nome novo. Obrigatório por ser o único campo que a rota altera: sem ele, a requisição não muda nada.
    /// </summary>
    public string Nome { get; init; } = string.Empty;
}
