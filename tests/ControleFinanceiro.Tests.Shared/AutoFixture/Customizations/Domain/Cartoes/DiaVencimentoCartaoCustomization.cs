using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.Customizations.Domain.Cartoes;

/// <summary>
/// Traz qualquer inteiro para 1–24 e não repete o dia até usar os 24: dois dias pedidos no mesmo teste, ou o
/// dia de um cartão do fixture e outro pedido à parte, saem sempre diferentes.
/// </summary>
/// <remarks>
/// Fica nos dias em que o vencimento empurrado pelo banco, até o <see cref="Cartao.ToleranciaDiasVencimento"/>, não
/// muda de mês: depois deles, a fatura pode cair no mês seguinte, um risco aceito na #302.
/// </remarks>
internal sealed class DiaVencimentoCartaoCustomization : ICustomization
{
    private const int DiaMaximoSemMudarMes = DiaValidoEmTodoMes.Maximo - Cartao.ToleranciaDiasVencimento;

    public void Customize(IFixture fixture)
    {
        fixture.Customizations.Add(new DistinctSpecimenBuilder<DiaVencimentoCartao>(
            new SpecimenFactory<int, DiaVencimentoCartao>(dia => (DiaVencimentoCartao)(dia % DiaMaximoSemMudarMes + 1)),
            janela: DiaMaximoSemMudarMes - DiaVencimentoCartao.Minimo));
    }
}
