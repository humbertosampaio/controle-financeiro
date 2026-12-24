using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

/// <summary>O <see cref="DomainAutoDataAttribute"/> com o texto da <see cref="TextoSemDocumentoCustomization"/>.</summary>
public sealed class TextoSemDocumentoAutoDataAttribute : DomainAutoDataAttribute
{
    public TextoSemDocumentoAutoDataAttribute()
        : base(fixture => fixture.Customize(new TextoSemDocumentoCustomization()))
    {
    }
}
