namespace ControleFinanceiro.WebApi.Endpoints.Empresas.Listar;

/// <param name="Empresas">Todas as empresas do usuário, em ordem alfabética de razão social.</param>
public sealed record class ListarEmpresasResponse(IReadOnlyList<ListarEmpresasResponse.Empresa> Empresas)
{
    /// <param name="Cnpj">Inteiro e sem a máscara: é dado público.</param>
    /// <param name="Aliases">Os textos com que a empresa aparece no extrato, como foram cadastrados.</param>
    public sealed record class Empresa(Guid Id, string Cnpj, string RazaoSocial, IReadOnlyList<string> Aliases);
}
