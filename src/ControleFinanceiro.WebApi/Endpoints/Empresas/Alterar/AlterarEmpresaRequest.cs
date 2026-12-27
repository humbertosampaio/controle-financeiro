namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;

public sealed record class AlterarEmpresaRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdEmpresa { get; init; }

    /// <inheritdoc cref="Cadastrar.CadastrarEmpresaRequest.Cnpj"/>
    public string Cnpj { get; init; } = string.Empty;

    /// <inheritdoc cref="Cadastrar.CadastrarEmpresaRequest.RazaoSocial"/>
    public string RazaoSocial { get; init; } = string.Empty;

    /// <summary>Todos os aliases da empresa, e não só os novos: o que ficar de fora deixa de ser dela.</summary>
    /// <remarks>O que cada um deve trazer está no <see cref="Cadastrar.CadastrarEmpresaRequest.Aliases"/>.</remarks>
    public IReadOnlyList<string> Aliases { get; init; } = [];
}
