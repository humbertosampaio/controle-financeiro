namespace ControleFinanceiro.WebApi.Endpoints.Beneficiarios.Listar;

/// <param name="Beneficiarios">Todos os beneficiários do usuário, em ordem alfabética de nome.</param>
public sealed record class ListarBeneficiariosResponse(IReadOnlyList<ListarBeneficiariosResponse.Beneficiario> Beneficiarios)
{
    /// <param name="IdCategoria">A categoria do que foi pago a ele e não tem categoria própria, ou nula sem uma associada.</param>
    /// <param name="Aliases">Os textos de beneficiário associados a ele, como vieram, na ordem em que entraram.</param>
    public sealed record class Beneficiario(Guid Id, string Nome, Guid? IdCategoria, IReadOnlyList<string> Aliases);
}
