using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;

namespace ControleFinanceiro.WebApi.Tests.Empresas.Cadastrar;

/// <summary>
/// Monta o <see cref="CadastrarEmpresaRequest"/> com o CNPJ e os aliases de uma <see cref="Empresa"/> do fixture. A razão
/// social vem à parte, porque a do gerador é sempre a mesma. O <see cref="CadastrarEmpresaRequest.IdUsuario"/> fica de fora:
/// vem da rota, que vence o corpo.
/// </summary>
internal sealed class CadastrarEmpresaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Empresa empresa, TextoObrigatorio razaoSocial) => new CadastrarEmpresaRequest
        {
            Cnpj = empresa.Cnpj,
            RazaoSocial = razaoSocial,
            Aliases = empresa.Aliases.Select(alias => alias.TextoOriginal).ToArray(),
        });
    }
}
