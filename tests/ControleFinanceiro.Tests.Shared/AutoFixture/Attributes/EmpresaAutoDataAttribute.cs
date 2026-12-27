using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

/// <summary>
/// Tudo sai do mesmo usuário, inclusive o <see cref="Usuario"/>, que a empresa exige inteiro e que o
/// <see cref="UsuarioUnicoAutoDataAttribute"/> deixa com outro id.
/// </summary>
public sealed class EmpresaAutoDataAttribute : DomainAutoDataAttribute
{
    public EmpresaAutoDataAttribute()
        : base(fixture => fixture.Inject(fixture.Freeze<Usuario>().Id))
    {
    }
}
