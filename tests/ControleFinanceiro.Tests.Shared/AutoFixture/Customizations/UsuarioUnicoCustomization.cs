using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;

/// <summary>Congela o <see cref="IdUsuario"/>: tudo que o fixture montar sai do mesmo usuário. É opt-in.</summary>
public sealed class UsuarioUnicoCustomization : ICustomization
{
    public void Customize(IFixture fixture) => fixture.Freeze<IdUsuario>();
}
