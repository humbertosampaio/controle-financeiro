using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;

namespace ControleFinanceiro.Tests.Shared.Api.Empresas.Alterar;

/// <summary>
/// Monta o <see cref="AlterarEmpresaRequest"/> com o CNPJ e os aliases de uma <see cref="Empresa"/> do fixture. A razão
/// social vem à parte, porque a do gerador é sempre a mesma. O
/// <see cref="AlterarEmpresaRequest.IdEmpresa"/> fica de fora: vem da rota, que vence o corpo.
/// </summary>
public sealed class AlterarEmpresaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Empresa empresa, TextoObrigatorio razaoSocial) => new AlterarEmpresaRequest
        {
            Cnpj = empresa.Cnpj,
            RazaoSocial = razaoSocial,
            Aliases = empresa.Aliases.Select(alias => alias.TextoOriginal).ToArray(),
        });
    }
}
