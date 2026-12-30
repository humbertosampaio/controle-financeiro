using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Despesas.Eventos;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class AlteracaoInicioRecorrenteServiceTests
{
    [Theory, PixAutoData]
    public void Alterar_Quando_SemDespesaGravada_Deve_TrocarOInicioERegistrarOEvento(DespesaRecorrente recorrente, MesReferencia novoInicio)
    {
        UnitResult<Erro> result = AlteracaoInicioRecorrenteService.Alterar(recorrente, despesasGravadas: [], (MesInicioRecorrente)novoInicio);

        result.Should().Succeed();
        recorrente.MesInicio.Value.Should().Be(novoInicio);
        recorrente.Eventos.OfType<InicioRecorrenteAlteradoEvent>()
            .Should().Equal(new InicioRecorrenteAlteradoEvent(recorrente.IdUsuario, recorrente.Id));
    }

    [Theory]
    [InlinePixAutoData(0)]
    [InlinePixAutoData(1)]
    public void Alterar_Quando_PrimeiraDespesaNoInicioOuDepois_Deve_TrocarOInicio(
        int mesesAntesPrimeiraDespesa,
        DespesaRecorrente recorrente,
        MesReferencia primeiroMes)
    {
        MesReferencia novoInicio = primeiroMes.Anterior(mesesAntesPrimeiraDespesa);
        DespesaInteira[] despesas = [Projetar(recorrente, primeiroMes.Posterior()), Projetar(recorrente, primeiroMes)];

        UnitResult<Erro> result = AlteracaoInicioRecorrenteService.Alterar(recorrente, despesas, (MesInicioRecorrente)novoInicio);

        result.Should().Succeed();
        recorrente.MesInicio.Value.Should().Be(novoInicio);
    }

    [Theory, PixAutoData]
    public void Alterar_Quando_DespesaGravadaAntesDoInicio_Deve_RetornarErroComOPrimeiroMes(
        DespesaRecorrente recorrente,
        MesReferencia primeiroMes)
    {
        MesInicioRecorrente inicioOriginal = recorrente.MesInicio;
        MesReferencia novoInicio = primeiroMes.Posterior();
        DespesaInteira[] despesas = [Projetar(recorrente, novoInicio), Projetar(recorrente, primeiroMes)];

        UnitResult<Erro> result = AlteracaoInicioRecorrenteService.Alterar(recorrente, despesas, (MesInicioRecorrente)novoInicio);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroInicioPosteriorDespesaGravada>()
            .Which.PrimeiroMesGravado.Should().Be(primeiroMes);
        recorrente.MesInicio.Should().Be(inicioOriginal);
    }

    [Theory, PixAutoData]
    public void Alterar_Quando_InicioAtualComDespesaGravadaAntes_Deve_ManterOInicioSemRegistrarEvento(
        [Frozen] MesInicioRecorrente inicioAtual,
        DespesaRecorrente recorrente)
    {
        DespesaInteira despesaAnteriorInicio = Projetar(recorrente, inicioAtual.Value.Anterior());

        UnitResult<Erro> result = AlteracaoInicioRecorrenteService.Alterar(recorrente, [despesaAnteriorInicio], inicioAtual);

        result.Should().Succeed();
        recorrente.MesInicio.Should().Be(inicioAtual);
        recorrente.Eventos.OfType<InicioRecorrenteAlteradoEvent>().Should().BeEmpty();
    }

    [Theory, PixAutoData]
    public void Alterar_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(
        DespesaRecorrente recorrente,
        DespesaRecorrente recorrenteOutroUsuario,
        MesReferencia mes)
    {
        Action act = () => AlteracaoInicioRecorrenteService.Alterar(recorrente, [Projetar(recorrenteOutroUsuario, mes)], (MesInicioRecorrente)mes);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("despesasGravadas")
            .WithMessage("A lista traz um item de outro usuário.*");
    }

    [Theory, PixAutoData]
    public void Alterar_Quando_DespesaDeOutraRecorrente_Deve_LancarExcecao(Fixture fixture, MesReferencia mes)
    {
        fixture.Freeze<IdUsuario>();
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        DespesaRecorrente outraRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => AlteracaoInicioRecorrenteService.Alterar(recorrente, [Projetar(outraRecorrente, mes)], (MesInicioRecorrente)mes);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("despesasGravadas")
            .WithMessage("A lista traz uma despesa que não é da recorrente.*");
    }

    private static DespesaInteira Projetar(DespesaRecorrente recorrente, MesReferencia mes) =>
        ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

    /// <summary>As recorrentes no Pix, cuja despesa do mês sai sem cartão.</summary>
    private sealed class PixAutoDataAttribute : DomainAutoDataAttribute
    {
        public PixAutoDataAttribute()
            : base(fixture => fixture.Inject(FormaPagamento.Pix))
        {
        }
    }

    private sealed class InlinePixAutoDataAttribute : InlineAutoDataAttribute
    {
        public InlinePixAutoDataAttribute(params object?[]? values)
            : base(new PixAutoDataAttribute(), values)
        {
        }
    }
}
