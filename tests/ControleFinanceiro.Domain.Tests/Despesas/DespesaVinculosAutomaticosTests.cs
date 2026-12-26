using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Tests.Services;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Despesas;

/// <summary>Os vínculos automáticos que a <see cref="Despesa"/> guarda, seja qual for a filha.</summary>
public sealed class DespesaVinculosAutomaticosTests
{
    [Theory, VinculoAutomaticoAutoData]
    public void DesfazerVinculo_Quando_VinculoAutomatico_Deve_ManterORegistro(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registro = cenario.Vincular(cenario.Saida, sut);

        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();

        sut.VinculosAutomaticos.Should().Equal(registro);
        sut.VinculoFoiDesfeito(cenario.Saida.Id).Should().BeTrue();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_AutomaticoDesfeitoERefeitoAMao_Deve_RemoverORegistro(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        cenario.Vincular(cenario.Saida, sut);
        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();

        CenarioVinculoAutomatico.VincularAMao(cenario.Saida, sut);

        sut.VinculosAutomaticos.Should().BeEmpty();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_AutomaticoDesfeitoEOutraSaidaVinculadaAMao_Deve_ManterORegistro(
        DespesaSimples sut,
        CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registro = cenario.Vincular(cenario.Saida, sut);
        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();

        CenarioVinculoAutomatico.VincularAMao(cenario.OutraSaida, sut);

        sut.VinculosAutomaticos.Should().Equal(registro);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void Vincular_Quando_AMaoFalha_Deve_ManterORegistro(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registro = cenario.Vincular(cenario.Saida, sut);
        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();
        CenarioVinculoAutomatico.VincularAMao(cenario.OutraSaida, sut);

        VinculoTransacaoService
            .Vincular(
                cenario.Saida,
                sut,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                cartoesDoUsuario: new CartoesUsuario(sut.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: true)
            .Should().FailWith(ErroDespesaJaPaga.Instancia);

        sut.VinculosAutomaticos.Should().Equal(registro);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculosAutomaticos_Quando_AutomaticoDesfeitoEOutroFeito_Deve_GuardarOsDois(
        DespesaSimples sut,
        CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico desfeito = cenario.Vincular(cenario.Saida, sut);
        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();

        VinculoAutomatico vigente = cenario.Vincular(cenario.OutraSaida, sut);

        sut.VinculosAutomaticos.Should().Equal(desfeito, vigente);
        sut.VinculoAutomaticoDoMes(sut.MesReferencia).Should().HaveValue(vigente);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoEhAutomatico_Quando_FeitoPeloAgente_Deve_SerVerdadeiro(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        cenario.Vincular(cenario.Saida, sut);

        sut.VinculoEhAutomatico(cenario.Saida.Id).Should().BeTrue();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoEhAutomatico_Quando_FeitoAMao_Deve_SerFalso(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        CenarioVinculoAutomatico.VincularAMao(cenario.Saida, sut);

        sut.VinculoEhAutomatico(cenario.Saida.Id).Should().BeFalse();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoEhAutomatico_Quando_Desfeito_Deve_SerFalso(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        cenario.Vincular(cenario.Saida, sut);
        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();

        sut.VinculoEhAutomatico(cenario.Saida.Id).Should().BeFalse();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoAutomaticoDoMes_Quando_SimplesPagaPelaSaida_Deve_SerORegistro(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registro = cenario.Vincular(cenario.Saida, sut);

        sut.VinculoAutomaticoDoMes(sut.MesReferencia).Should().HaveValue(registro);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoAutomaticoDoMes_Quando_AdiadaCobradaPelaCompra_Deve_SerORegistro(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        CenarioVinculoAutomatico cenario)
    {
        VinculoAutomatico registro = cenario.Vincular(cenario.CriarCompra(cartao), sut, cartao);

        sut.VinculoAutomaticoDoMes(sut.MesReferencia).Should().HaveValue(registro);
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoAutomaticoDoMes_Quando_AdiadaCobradaPelaCompraEOutroMes_Deve_SerVazio(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        CenarioVinculoAutomatico cenario)
    {
        cenario.Vincular(cenario.CriarCompra(cartao), sut, cartao);

        sut.VinculoAutomaticoDoMes(sut.MesReferencia.Posterior()).Should().HaveNoValue();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoAutomaticoDoMes_Quando_ParcelaCobradaPelaCompra_Deve_SerORegistroSoNoMesDela(
        Cartao cartao,
        CenarioVinculoAutomatico cenario)
    {
        (DespesaParcelada sut, TransacaoCartao compra) = cenario.CriarParcelada(cartao, Parcela.Criar(numero: 3, total: 10).Value);
        VinculoAutomatico registro = cenario.Vincular(compra, sut);

        sut.VinculoAutomaticoDoMes(compra.MesDespesa).Should().HaveValue(registro);
        sut.VinculoAutomaticoDoMes(compra.MesDespesa.Posterior()).Should().HaveNoValue();
    }

    [Theory, VinculoAutomaticoAutoData]
    public void VinculoAutomaticoDoMes_Quando_SimplesPagaPelaSaidaEOutroMes_Deve_SerVazio(DespesaSimples sut, CenarioVinculoAutomatico cenario)
    {
        cenario.Vincular(cenario.Saida, sut);

        sut.VinculoAutomaticoDoMes(sut.MesReferencia.Posterior()).Should().HaveNoValue();
    }

    // O registro da saída desfeita continua na despesa, e quem a pagou foi a outra.
    [Theory, VinculoAutomaticoAutoData]
    public void VinculoAutomaticoDoMes_Quando_AutomaticoDesfeitoEOutraSaidaVinculadaAMao_Deve_SerVazio(
        DespesaSimples sut,
        CenarioVinculoAutomatico cenario)
    {
        cenario.Vincular(cenario.Saida, sut);
        VinculoTransacaoService.DesfazerVinculo(cenario.Saida, sut).Should().Succeed();
        CenarioVinculoAutomatico.VincularAMao(cenario.OutraSaida, sut);

        sut.VinculoAutomaticoDoMes(sut.MesReferencia).Should().HaveNoValue();
    }
}
