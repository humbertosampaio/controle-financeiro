using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class DespesaRecorrenteTests
{
    [Theory, DomainAutoData]
    public void AlterarMargemValor_Quando_OutraMargem_Deve_TrocarERegistrarOEvento(DespesaRecorrente sut, MargemValor outraMargem)
    {
        sut.AlterarMargemValor(outraMargem);

        sut.MargemValor.Should().Be(outraMargem);
        sut.Eventos
            .OfType<MargemRecorrenteAlteradaEvent>()
            .Should()
            .Equal(new MargemRecorrenteAlteradaEvent(sut.IdUsuario, sut.Id));
    }

    [Theory, DomainAutoData]
    public void AlterarMargemValor_Quando_MesmaMargem_Deve_NaoRegistrarEvento(DespesaRecorrente sut)
    {
        sut.AlterarMargemValor(sut.MargemValor);

        sut.Eventos.OfType<MargemRecorrenteAlteradaEvent>().Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void AlterarValor_Quando_OutroValor_Deve_TrocarERegistrarOEvento(DespesaRecorrente sut, ReaisNaoNegativo outroValor)
    {
        sut.AlterarValor(outroValor);

        sut.Valor.Should().Be(outroValor);
        sut.Eventos
            .OfType<ValorRecorrenteAlteradoEvent>()
            .Should()
            .Equal(new ValorRecorrenteAlteradoEvent(sut.IdUsuario, sut.Id));
    }

    [Theory, DomainAutoData]
    public void AlterarValor_Quando_MesmoValor_Deve_NaoRegistrarEvento(DespesaRecorrente sut)
    {
        sut.AlterarValor(sut.Valor);

        sut.Eventos.OfType<ValorRecorrenteAlteradoEvent>().Should().BeEmpty();
    }

    [Theory, Valor100Margem20AutoData]
    public void ValorEstaProximoDe_Quando_NoLimiteDaMargem_Deve_SerVerdadeiro(DespesaRecorrente sut)
    {
        sut.ValorEstaProximoDe((ReaisNaoNegativo)120m).Should().BeTrue();
    }

    /// <remarks>O limite é da recorrente, e não da compra: 100 está a 20% de 125, mas 125 a mais de 20% de 100.</remarks>
    [Theory, Valor100Margem20AutoData]
    public void ValorEstaProximoDe_Quando_ForaDaMargemDaRecorrente_Deve_SerFalso(DespesaRecorrente sut)
    {
        sut.ValorEstaProximoDe((ReaisNaoNegativo)125m).Should().BeFalse();
    }

    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(1)]
    public void EstaVigenteEm_Quando_NoInicioOuDepois_Deve_SerVerdadeiro(int mesesDepoisInicio, DespesaRecorrente sut)
    {
        sut.EstaVigenteEm(sut.MesInicio.Value.Posterior(mesesDepoisInicio)).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void EstaVigenteEm_Quando_MesAnteriorAoInicio_Deve_SerFalso(DespesaRecorrente sut)
    {
        sut.EstaVigenteEm(sut.MesInicio.Value.Anterior()).Should().BeFalse();
    }

    /// <summary>A recorrente de 100, com margem de 20%.</summary>
    private sealed class Valor100Margem20AutoDataAttribute : DomainAutoDataAttribute
    {
        public Valor100Margem20AutoDataAttribute()
            : base(fixture =>
            {
                fixture.Inject((ReaisNaoNegativo)100m);
                fixture.Inject((MargemValor)20m);
            })
        {
        }
    }
}
