using Bogus.DataSets;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Realistas;

/// <summary>
/// Usuário com nome completo em pt-BR.
/// </summary>
public sealed class UsuarioRealistaCustomization : ICustomization
{
    private readonly Name _nomes;

    public UsuarioRealistaCustomization(Name nomes)
    {
        _nomes = nomes;
    }

    public void Customize(IFixture fixture)
    {
        fixture.Register(() => Usuario.Criar((TextoObrigatorio)_nomes.FullName()));
    }
}
