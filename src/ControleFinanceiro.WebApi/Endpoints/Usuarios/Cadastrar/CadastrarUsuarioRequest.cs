namespace ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;

public sealed record class CadastrarUsuarioRequest
{
    public string Nome { get; init; } = string.Empty;
}