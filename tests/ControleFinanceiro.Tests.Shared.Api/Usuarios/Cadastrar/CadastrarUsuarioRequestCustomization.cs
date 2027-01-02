using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;

namespace ControleFinanceiro.Tests.Shared.Api.Usuarios.Cadastrar;

/// <summary>
/// Monta o <see cref="CadastrarUsuarioRequest"/> a partir de um <see cref="Usuario"/> do fixture: como os
/// value objects só existem válidos, a requisição também é. Com <c>[Frozen] Usuario</c> no teste, a
/// requisição sai do mesmo usuário que o teste espera encontrar no banco.
/// </summary>
public sealed class CadastrarUsuarioRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Usuario usuario) => new CadastrarUsuarioRequest
        {
            Nome = usuario.Nome,
            RendaBruta = usuario.RendaBruta,
            DescontosSalariais = usuario.DescontosSalariais
                .Select(desconto => new DescontoSalarialDto
                {
                    Descricao = desconto.Descricao,
                    Valor = desconto.Valor,
                })
                .ToList(),
        });
    }
}
