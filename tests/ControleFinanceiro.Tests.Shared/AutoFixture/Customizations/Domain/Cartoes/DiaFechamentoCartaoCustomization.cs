using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Cartoes;

/// <summary>
/// Traz qualquer inteiro para 1–31 e não repete o dia até usar os 31, como a
/// <see cref="DiaVencimentoCartaoCustomization"/>.
/// </summary>
internal sealed class DiaFechamentoCartaoCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new DistinctSpecimenBuilder<DiaFechamentoCartao>(
            new SpecimenFactory<int, DiaFechamentoCartao>(dia => (DiaFechamentoCartao)(dia % DiaFechamentoCartao.Maximo + 1)),
            janela: DiaFechamentoCartao.Maximo - DiaFechamentoCartao.Minimo));
    }
}
