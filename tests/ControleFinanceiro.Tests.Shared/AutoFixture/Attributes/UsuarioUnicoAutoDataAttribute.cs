using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

/// <summary>Tudo que o fixture montar sai do mesmo usuário, como a conta e a transação do <see cref="TransacoesDeTeste"/>.</summary>
public class UsuarioUnicoAutoDataAttribute : DomainAutoDataAttribute
{
    public UsuarioUnicoAutoDataAttribute()
        : base(fixture => fixture.Customize(new UsuarioUnicoCustomization()))
    {
    }

    /// <param name="config">O cenário da classe de teste, aplicado depois de congelar o usuário.</param>
    protected UsuarioUnicoAutoDataAttribute(Action<IFixture> config)
        : base(fixture =>
        {
            fixture.Customize(new UsuarioUnicoCustomization());
            config(fixture);
        })
    {
    }
}
