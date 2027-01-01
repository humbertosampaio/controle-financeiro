namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Alterar;

/// <summary>Só os campos informados mudam, e pelo menos um é obrigatório.</summary>
public sealed record class AlterarBeneficiarioRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdBeneficiario { get; init; }

    public string? Nome { get; init; }

    /// <summary>
    /// A categoria a definir ou a pôr no lugar da atual. Ausente ou nula, não desassocia a atual: isso é o DELETE
    /// beneficiarios/{idBeneficiario}/associacao-categoria.
    /// </summary>
    public Guid? IdCategoria { get; init; }
}
