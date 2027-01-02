using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Transacoes;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Transacoes;

/// <summary>
/// A contraparte com todos os dados, que só a de mesma titularidade tem. O <see cref="LancamentoGenerator"/> não a usa: o
/// lançamento gerado só traz o texto, e o caso que precisa da titularidade a declara.
/// </summary>
internal sealed class ContraparteCustomization : ICustomization
{
    public void Customize(IFixture fixture) =>
        fixture.Register((TextoObrigatorio texto, Ispb ispb) => Contraparte.DeMesmaTitularidade(texto, ispb));
}
