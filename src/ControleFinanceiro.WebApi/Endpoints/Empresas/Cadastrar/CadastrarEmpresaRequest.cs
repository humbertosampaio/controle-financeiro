namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;

public sealed record class CadastrarEmpresaRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    /// <summary>Com ou sem a máscara.</summary>
    public string Cnpj { get; init; } = string.Empty;

    /// <summary>Só para exibir: não serve para reconhecer a empresa numa transação.</summary>
    public string RazaoSocial { get; init; } = string.Empty;

    /// <summary>
    /// Os textos com que a empresa aparece no extrato, ao menos um. Cada um deve trazer só o nome da empresa, sem palavras do
    /// banco como PIX, sem o nome do usuário e sem documento: toda transação da conta com ele passa a ser da empresa.
    /// </summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];
}
