using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class VinculoTransacaoServiceTests
{
    /// <summary>A parcela em que a parcelada do fixture nasce: tem parcelas pagas antes dela e pendentes depois.</summary>
    private static readonly Parcela _parcelaDaCompra = (Parcela)(3, 10);

    [Theory, VinculoAutoData]
    public void Vincular_Quando_SimplesESaidaDeConta_Deve_PagarNaDataDaTransacao(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        ReaisNaoNegativo previsto = despesa.Pagamento.ValorProjetado;
        DateOnly projetada = despesa.Pagamento.DataProjetada;

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Pagamento.EstaPago.Should().BeTrue();
        despesa.Pagamento.IdTransacao.Should().Be(transacao.Id);
        despesa.Pagamento.DataEfetiva.Should().Be(transacao.Data);
        despesa.Pagamento.DataProjetada.Should().Be(projetada);
        despesa.Pagamento.ValorProjetado.Should().Be(previsto);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ValorDiferenteDoProjetado_Deve_RegistrarOValorDaTransacao(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        ReaisNaoNegativo projetado = despesa.Pagamento.ValorProjetado;

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Pagamento.ValorEfetivo.Should().Be(saida.ValorPago);
        despesa.Pagamento.ValorProjetado.Should().Be(projetado);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaECompraDoMesmoCartao_Deve_CobrarSemPagar(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento pendente = despesa.Pagamento;
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Cobranca.Should().Be(new Cobranca(transacao.Id, saida.ValorPago));
        despesa.Pagamento.Should().Be(pendente);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaDaCompra_Deve_CobrarSoAParcelaDoMesmoNumeroSemPagar(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento[] pagamentos = despesa.Parcelas.Select(p => p.Pagamento).ToArray();
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Parcelas[2].Cobranca.Should().Be(new Cobranca(transacao.Id, saida.ValorPago));
        despesa.Parcelas.Where(p => p.NumeroParcela != 3).Should().OnlyContain(p => p.Cobranca == null);
        despesa.Parcelas.Select(p => p.Pagamento).Should().Equal(pagamentos);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaVeioNaFaturaDoMesSeguinte_Deve_Cobrar(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        ParcelaDespesa terceira = despesa.Parcelas[2];
        VencimentoFatura vencimentoMesSeguinte = cartao.ObterVencimentoNoMes(terceira.MesReferencia.Posterior());
        Transacao transacao = transacoes.CopiarParaFatura(vencimentoMesSeguinte).DoCartao(cartao, saida.DaCompra(despesa, numero: 3));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        terceira.Cobranca.Should().Be(new Cobranca(transacao.Id, saida.ValorPago));
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaNasceuPagaSemTransacao_Deve_CobrarEContinuarPaga(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        ParcelaDespesa primeira = despesa.Parcelas[0];
        Pagamento paga = primeira.Pagamento;
        paga.EstaPago.Should().BeTrue();
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 1));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        primeira.Cobranca.Should().Be(new Cobranca(transacao.Id, saida.ValorPago));
        primeira.Pagamento.Should().Be(paga);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_TransacaoJaPagaOutraDespesa_Deve_RetornarErroComADespesa(
        DespesaSimples despesa,
        DespesaSimples outra,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, outra, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(outra.Id);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_TransacaoJaPagaEstaDespesa_Deve_RetornarErroComADespesa(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(despesa.Id);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_DespesaJaPagaPorOutraTransacao_Deve_RetornarDespesaJaPaga(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao primeira = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(primeira, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DaConta(outraSaida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroDespesaJaPaga.Instancia);
        despesa.Pagamento.IdTransacao.Should().Be(primeira.Id);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaJaCobradaPorOutraTransacao_Deve_RetornarDespesaJaCobrada(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao primeira = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(primeira, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        Transacao outra = transacoes.DoCartao(cartao, outraSaida.DaCompra(despesa, numero: 3));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(outra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroDespesaJaCobrada.Instancia);
        despesa.Parcelas[2].Cobranca!.IdTransacao.Should().Be(primeira.Id);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaJaCobradaPorOutraTransacao_Deve_RetornarDespesaJaCobrada(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao primeira = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(primeira, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, outraSaida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroDespesaJaCobrada.Instancia);
        despesa.Cobranca!.IdTransacao.Should().Be(primeira.Id);
    }

    [Theory]
    [InlineVinculoAutoData(50.00)]
    [InlineVinculoAutoData(0.00)]
    public void Vincular_Quando_TransacaoNaoEhSaida_Deve_RetornarErro(
        decimal valor,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.ComValor(valor));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoEhSaida.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_SimplesComSaidaDeCartao_Deve_RetornarOrigemIncompativel(
        Cartao cartao,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaComSaidaDeConta_Deve_RetornarOrigemIncompativel(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaComCompraDeOutroFinalDaMesmaFatura_Deve_Cobrar(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        SufixoCartao outroSufixo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        Transacao transacao = transacoes.DoCartao(outroFinal, saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(outroFinal), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Cobranca.Should().Be(new Cobranca(transacao.Id, saida.ValorPago));
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaComCompraDeCartaoDeOutraFatura_Deve_RetornarOrigemIncompativel(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Cartao outroBanco = cartao.EmOutroBanco();

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(outroBanco, saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(outroBanco), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaComCompraDaFaturaSeguinte_Deve_RetornarFaturaIncompativelSemCobrar(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao compraFaturaSeguinte = transacoes.CopiarParaFaturaSeguinte().DoCartao(cartao, saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(compraFaturaSeguinte, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroFaturaIncompativelComDespesa.Instancia);
        despesa.Cobranca.Should().BeNull();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_AdiadaComCompraDeOutroCartaoNaFaturaSeguinte_Deve_RetornarOrigemIncompativel(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Cartao outroBanco = cartao.EmOutroBanco();
        Transacao compraFaturaSeguinte = transacoes.CopiarParaFaturaSeguinte().DoCartao(outroBanco, saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(compraFaturaSeguinte, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(outroBanco), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_CartaoDaAdiadaForaDaLista_Deve_LancarExcecao(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Action act = () => VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("id");
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaDeOutroCartao_Deve_RetornarOrigemIncompativel(
        Cartao outroCartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(outroCartao, saida.DaCompra(despesa, numero: 3)), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_SaidaDeContaNaParcelada_Deve_RetornarParcelaIncompativel(
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroParcelaIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaNaSimples_Deve_RetornarParcelaIncompativel(
        Cartao cartao,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.ComParcela());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroParcelaIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaNaAdiada_Deve_RetornarParcelaIncompativel(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.ComParcela());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroParcelaIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_SemParcelaNaParcelada_Deve_RetornarParcelaIncompativel(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroParcelaIncompativelComDespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaDeOutraData_Deve_RetornarParcelaIncompativel(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        LancamentoCartao compra = saida.DaCompra(despesa.DataOcorrencia.AddDays(1), despesa.Descricao, (Parcela)(3, despesa.Parcelas.Count));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, compra), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroParcelaIncompativelComDespesa.Instancia);
    }

    // O beneficiário não bloqueia o vínculo: a parcela de outro texto, com ou sem alias, é cobrada.
    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaDeOutraDescricao_Deve_CobrarAParcela(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        TextoObrigatorio outraDescricao)
    {
        LancamentoCartao compra = saida.DaCompra(despesa.DataOcorrencia, outraDescricao, (Parcela)(3, despesa.Parcelas.Count));
        Transacao transacao = transacoes.DoCartao(cartao, compra);

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaDeOutroTotal_Deve_RetornarParcelaIncompativel(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        LancamentoCartao compra = saida.DaCompra(despesa.DataOcorrencia, despesa.Descricao, (Parcela)(3, despesa.Parcelas.Count + 2));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, compra), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroParcelaIncompativelComDespesa.Instancia);
    }

    [Theory, DomainAutoData]
    public void Vincular_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada despesa,
        [Frozen] IdUsuario outroUsuario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        transacao.IdUsuario.Should().Be(outroUsuario);

        Action act = () => VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacao");
    }

    [Theory, DomainAutoData]
    public void Vincular_Quando_DespesaQueUsaATransacaoDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        deOutroUsuario.IdUsuario.Should().NotBe(idUsuario);
        Transacao transacao = transacoes.DaConta(saida.AVista());

        Action act = () => VinculoTransacaoService.Vincular(transacao, despesa, deOutroUsuario, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesaQueUsaATransacao");
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_SaidaPagouFatura_Deve_RetornarErroComOPagamentoSemPagar(
        DespesaSimples despesa,
        Cartao cartao,
        MesReferencia mesFatura,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento pendente = despesa.Pagamento;
        Transacao transacao = transacoes.DaConta(saida.AVista());
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesFatura, transacao.Id, transacao.Data);

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            transacao,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoPagouFatura>()
            .Which.IdPagamentoFatura.Should().Be(pagamentosFaturas.Criados.Single().Id);
        despesa.Pagamento.Should().Be(pendente);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_SaidaPagouFaturaEOutraDespesa_Deve_RetornarErroComADespesa(
        DespesaSimples despesa,
        DespesaSimples outra,
        Cartao cartao,
        MesReferencia mesFatura,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesFatura, transacao.Id, transacao.Data);

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            transacao,
            despesa,
            outra,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(outra.Id);
    }

    [Theory, EmpresaAutoData]
    public void Vincular_Quando_AportePagouFatura_Deve_RetornarErroComOPagamento(
        Empresa empresa,
        DespesaSimples despesa,
        Cartao cartao,
        MesReferencia mesFatura,
        TransacoesDeTeste transacoes,
        LancamentoConta linha)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesFatura, aporte.Id, aporte.Data);

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            aporte,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario(),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoPagouFatura>()
            .Which.IdPagamentoFatura.Should().Be(pagamentosFaturas.Criados.Single().Id);
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());

        Action vincular = () => VinculoTransacaoService.Vincular(
            transacao,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(IdUsuario.FromNewVersion7Guid(), pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, TransferenciaAutoData]
    public void Vincular_Quando_SaidaEmTransferenciaPropria_Deve_RetornarErroComATransferencia(
        CenarioTransferencia cenario,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        TransacaoConta saida = cenario.ObterTransacao(transferencia.IdSaida);

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            saida,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: true);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>()
            .Which.IdTransferenciaPropria.Should().Be(transferencia.Id);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Vincular_Quando_TransferenciaPropriaDesfeita_Deve_PagarADespesaComASaida(
        CenarioTransferencia cenario,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(
            cenario.ObterTransacao(transferencia.IdSaida),
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Pagamento.IdTransacao.Should().Be(transferencia.IdSaida);
    }

    [Theory, TransferenciaAutoData]
    public void Vincular_Quando_TransferenciasPropriasDeOutroUsuario_Deve_LancarExcecao(
        CenarioTransferencia cenarioOutroUsuario,
        LancamentoConta linha,
        Fixture fixture)
    {
        fixture.Inject(IdUsuario.FromNewVersion7Guid());
        DespesaSimples despesa = fixture.Create<DespesaSimples>();
        TransacaoConta saida = fixture.Create<TransacoesDeTeste>().DaConta(linha.SemCategoria().ComoSaida());

        Action vincular = () => VinculoTransacaoService.Vincular(
            saida,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            cenarioOutroUsuario.Transferencias,
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        vincular.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }

    [Theory, EmpresaAutoData]
    public void Vincular_Quando_SaidaEhAporte_Deve_RetornarErroComAEmpresa(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            aporte,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario(),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: true);

        ErroTransacaoEhAporte erro = result.Should().Fail().Which.Should().BeOfType<ErroTransacaoEhAporte>().Subject;
        erro.IdEmpresa.Should().Be(empresa.Id);
        erro.RazaoSocial.Should().Be(empresa.RazaoSocial);
        erro.Descricao.Should().NotContain(empresa.RazaoSocial);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Vincular_Quando_EntradaDeTransferenciaPropria_Deve_RetornarNaoEhSaida(
        CenarioTransferencia cenario,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            cenario.ObterTransacao(transferencia.IdEntrada),
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoEhSaida.Instancia);
    }

    // O vínculo já gravado vale antes do aporte.
    [Theory, EmpresaAutoData]
    public void Vincular_Quando_AporteJaPagaOutraDespesa_Deve_RetornarErroComADespesa(
        Empresa empresa,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        DespesaSimples despesa,
        DespesaSimples despesaPaga)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            aporte,
            despesa,
            despesaPaga,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario(),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(despesaPaga.Id);
    }

    // A transferência já registrada vale antes do aporte.
    [Theory, TransferenciaAutoData]
    public void Vincular_Quando_AporteEmTransferenciaPropria_Deve_RetornarErroComATransferencia(
        CenarioTransferencia cenario,
        Empresa empresa,
        LancamentoConta linha,
        DespesaSimples despesa)
    {
        TransferenciaPropria transferencia = cenario.Transferir(empresa.MontarLinhaComCnpj(linha));

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(
            cenario.ObterTransacao(transferencia.IdSaida),
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            empresa.MontarEmpresasUsuario(),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>();
    }

    // A empresa vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Vincular_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(
        Empresa empresaOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        empresaOutroUsuario.IdUsuario.Should().NotBe(idUsuario);

        Action act = () => VinculoTransacaoService.Vincular(
            transacoes.DaConta(saida.AVista()),
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(despesa.IdUsuario, pagamentos: []),
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresaOutroUsuario.MontarEmpresasUsuario(),
            cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []),
            refazerVinculoDesfeito: false);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    // O cartão vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Vincular_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(
        Cartao deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        deOutroUsuario.IdUsuario.Should().NotBe(idUsuario);

        Action act = () => VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: deOutroUsuario.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesDoUsuario");
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_ParcelaCancelada_Deve_ReabrirSoEla(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 3));
        TransacaoCartao compraQuartaParcela = cenario.ImportarNaFaturaSeguinte(saida.DaCompra(despesa, numero: 4));

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(compraQuartaParcela, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Parcelas[3].Pagamento.EstaPendente.Should().BeTrue();
        despesa.Parcelas.Skip(4).Should().OnlyContain(p => p.FoiCancelada);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_SimplesPagaPelaSaida_Deve_VoltarParaPendente(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento original = despesa.Pagamento;
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Pagamento.Should().Be(original);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_AdiadaCobrada_Deve_TirarACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento original = despesa.Pagamento;
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Cobranca.Should().BeNull();
        despesa.Pagamento.Should().Be(original);
    }

    [Theory, VinculoCartaoUnicoAutoData]
    public void DesfazerVinculo_Quando_AdiadaEstornada_Deve_VoltarAPendenteSemCobranca(
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        Pagamento original = despesa.Pagamento;
        TransacaoCartao compra = cenario.CobrarEEstornar(despesa, saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Cobranca.Should().BeNull();
        despesa.Pagamento.Should().Be(original);
    }

    [Theory, VinculoCartaoUnicoAutoData]
    public void DesfazerVinculo_Quando_ParcelaEstornada_Deve_ReabrirElaEAsCanceladas(
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        Pagamento[] originais = despesa.Parcelas.Select(p => p.Pagamento).ToArray();
        TransacaoCartao compra = cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 3));

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(compra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Parcelas[2].Cobranca.Should().BeNull();
        despesa.Parcelas.Select(p => p.Pagamento).Should().Equal(originais);
    }

    [Theory, VinculoCartaoUnicoAutoData]
    public void DesfazerVinculo_Quando_CobrancaReabriuParcelaCancelada_Deve_CancelarDeNovo(
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 3));
        TransacaoCartao compraQuartaParcela = cenario.Cobrar(despesa, cenario.ImportarNaFaturaSeguinte(saida.DaCompra(despesa, numero: 4)));

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(compraQuartaParcela, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Parcelas[2].FoiEstornada.Should().BeTrue();
        despesa.Parcelas.Skip(3).Should().OnlyContain(p => p.FoiCancelada);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_AdiadaSemCobranca_Deve_RetornarNaoCobrou(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DoCartao(cartao, saida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoCobrouADespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_AdiadaCobradaPorOutraCompra_Deve_RetornarNaoCobrouEManterACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DoCartao(cartao, outraSaida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoCobrouADespesa.Instancia);
        despesa.Cobranca!.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_SaidaDeContaNaAdiada_Deve_RetornarNaoPagou(
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DaConta(saida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaCobrada_Deve_TirarSoACobrancaDela(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento[] originais = despesa.Parcelas.Select(p => p.Pagamento).ToArray();
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Parcelas.Should().OnlyContain(p => p.Cobranca == null);
        despesa.Parcelas.Select(p => p.Pagamento).Should().Equal(originais);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaNasceuPaga_Deve_TirarACobrancaEContinuarPaga(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Pagamento paga = despesa.Parcelas[0].Pagamento;
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 1));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Succeed();
        despesa.Parcelas[0].Cobranca.Should().BeNull();
        despesa.Parcelas[0].Pagamento.Should().Be(paga);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_AdiadaPagaPelaFatura_Deve_RetornarDespesaJaPagaEManterACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Transacao transacao = transacoes.DoCartao(cartao, compra.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
        PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        Cobranca cobranca = despesa.Cobranca!;

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroDespesaJaPaga.Instancia);
        despesa.Cobranca.Should().Be(cobranca);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaPagaPelaFatura_Deve_RetornarDespesaJaPagaEManterACobranca(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Transacao transacao = transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.Parcelas[2].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        Cobranca cobranca = despesa.Parcelas[2].Cobranca!;

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroDespesaJaPaga.Instancia);
        despesa.Parcelas[2].Cobranca.Should().Be(cobranca);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_AdiadaEmFaturaComPagamentoRegistrado_Deve_RetornarDespesaJaPagaEManterACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.MesReferencia);
        Transacao transacao = transacoes.DoCartao(cartao, compra.AVista());
        VinculoTransacaoService.Vincular(
            transacao,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartao.MontarCartoesUsuario(),
            refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, pagamentosFaturas);

        result.Should().Fail().Which.Should().Be(ErroDespesaJaPaga.Instancia);
        despesa.Cobranca.Should().Be(new Cobranca(transacao.Id, compra.ValorPago));
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaEmFaturaComPagamentoRegistrado_Deve_RetornarDespesaJaPagaEManterACobranca(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.Parcelas[2].MesReferencia);
        Transacao transacao = transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(
            transacao,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartao.MontarCartoesUsuario(),
            refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, pagamentosFaturas);

        result.Should().Fail().Which.Should().Be(ErroDespesaJaPaga.Instancia);
        despesa.Parcelas[2].Cobranca.Should().Be(new Cobranca(transacao.Id, compra.ValorPago));
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaNasceuPagaEmFaturaComPagamentoRegistrado_Deve_TirarACobrancaEContinuarPaga(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Pagamento paga = despesa.Parcelas[0].Pagamento;
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.Parcelas[0].MesReferencia);
        Transacao transacao = transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1));
        VinculoTransacaoService.Vincular(
            transacao,
            despesa,
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []),
            empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []),
            cartao.MontarCartoesUsuario(),
            refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacao, despesa, pagamentosFaturas);

        result.Should().Succeed();
        despesa.Parcelas[0].Cobranca.Should().BeNull();
        despesa.Parcelas[0].Pagamento.Should().Be(paga);
    }

    [Theory, VinculoCartaoUnicoAutoData]
    public void DesfazerVinculo_Quando_ApenasAFaturaDeOutroMesEstaPaga_Deve_TirarACobranca(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.Importar(saida.AVista());
        cenario.Cobrar(despesa, compra);
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.MesReferencia.Posterior());

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(compra, despesa, pagamentosFaturas);

        result.Should().Succeed();
        despesa.Cobranca.Should().BeNull();
    }

    [Theory, VinculoCartaoUnicoAutoData]
    public void DesfazerVinculo_Quando_AdiadaEstornadaEmFaturaComPagamentoRegistrado_Deve_TirarACobranca(
        Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.CobrarEEstornar(despesa, saida.AVista());
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.MesReferencia);

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(compra, despesa, pagamentosFaturas);

        result.Should().Succeed();
        despesa.Cobranca.Should().BeNull();
    }

    [Theory, VinculoCartaoUnicoAutoData]
    public void DesfazerVinculo_Quando_ParcelaEstornadaEmFaturaComPagamentoRegistrado_Deve_TirarACobranca(
        Cartao cartao,
        DespesaParcelada despesa,
        CenarioEstorno cenario,
        SaidaDeTeste saida)
    {
        TransacaoCartao compra = cenario.CobrarEEstornar(despesa, saida.DaCompra(despesa, numero: 3));
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.Parcelas[2].MesReferencia);

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(compra, despesa, pagamentosFaturas);

        result.Should().Succeed();
        despesa.Parcelas[2].Cobranca.Should().BeNull();
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_CompraNaoCobrouAdiadaDeFaturaPaga_Deve_RetornarNaoCobrou(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(despesa.MesReferencia);

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DoCartao(cartao, compra.AVista()), despesa, pagamentosFaturas);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoCobrouADespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_PagamentosFaturasDeOutroUsuario_Deve_LancarExcecao(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());

        Action act = () => VinculoTransacaoService.DesfazerVinculo(
            transacao,
            despesa,
            new PagamentosFaturas(IdUsuario.FromNewVersion7Guid(), pagamentos: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParceladaSemACompra_Deve_RetornarNaoCobrou(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3)), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoCobrouADespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaCobradaPorOutraCompra_Deve_RetornarNaoCobrouEManterACobranca(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        Transacao outra = transacoes.DoCartao(cartao, outraSaida.DaCompra(despesa, numero: 3));

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(outra, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoCobrouADespesa.Instancia);
        despesa.Parcelas[2].Cobranca!.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_SimplesPendente_Deve_RetornarNaoPagou(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DaConta(saida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_SimplesPagaPorOutraSaida_Deve_RetornarNaoPagouEContinuarPaga(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DaConta(outraSaida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
        despesa.Pagamento.IdTransacao.Should().Be(transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_CompraDoCartaoNaSimples_Deve_RetornarNaoCobrou(
        Cartao cartao,
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        UnitResult<Erro> result = VinculoTransacaoService.DesfazerVinculo(transacoes.DoCartao(cartao, saida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoCobrouADespesa.Instancia);
    }

    [Theory, DomainAutoData]
    public void DesfazerVinculo_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        DespesaSimples despesa,
        [Frozen] IdUsuario outroUsuario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        transacao.IdUsuario.Should().Be(outroUsuario);

        Action act = () => VinculoTransacaoService.DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacao");
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_SimplesPagaPelaSaida_Deve_RegistrarOVinculoDesfeito(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        despesa.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_AdiadaCobrada_Deve_RegistrarOVinculoDesfeito(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        despesa.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_ParcelaCobrada_Deve_RegistrarOVinculoDesfeito(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        despesa.VinculosDesfeitos.Should().Equal((VinculoDesfeito)transacao.Id);
    }

    [Theory, VinculoAutoData]
    public void DesfazerVinculo_Quando_TransacaoNaoEstaVinculada_Deve_FalharSemRegistrar(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        VinculoTransacaoService
            .DesfazerVinculo(transacoes.DaConta(saida.AVista()), despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Fail();

        despesa.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoDaSimplesFoiDesfeito_Deve_RefazerERemoverORegistro(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: true).Should().Succeed();

        despesa.UsaTransacao(transacao.Id).Should().BeTrue();
        despesa.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoDaAdiadaFoiDesfeito_Deve_RefazerERemoverORegistro(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: true).Should().Succeed();

        despesa.UsaTransacao(transacao.Id).Should().BeTrue();
        despesa.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoDaParceladaFoiDesfeito_Deve_RefazerERemoverORegistro(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: true).Should().Succeed();

        despesa.UsaTransacao(transacao.Id).Should().BeTrue();
        despesa.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoDaSimplesFoiDesfeitoSemPedidoParaRefazer_Deve_RetornarVinculoDesfeitoSemVincular(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroVinculoDesfeito.Instancia);
        despesa.UsaTransacao(transacao.Id).Should().BeFalse();
        despesa.VinculoFoiDesfeito(transacao.Id).Should().BeTrue();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoDaAdiadaFoiDesfeitoSemPedidoParaRefazer_Deve_RetornarVinculoDesfeitoSemVincular(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroVinculoDesfeito.Instancia);
        despesa.UsaTransacao(transacao.Id).Should().BeFalse();
        despesa.VinculoFoiDesfeito(transacao.Id).Should().BeTrue();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoDaParceladaFoiDesfeitoSemPedidoParaRefazer_Deve_RetornarVinculoDesfeitoSemVincular(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Fail().Which.Should().Be(ErroVinculoDesfeito.Instancia);
        despesa.UsaTransacao(transacao.Id).Should().BeFalse();
        despesa.VinculoFoiDesfeito(transacao.Id).Should().BeTrue();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_RefazerVinculoDesfeitoFalha_Deve_ManterORegistro(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();
        VinculoTransacaoService.Vincular(transacoes.DaConta(outraSaida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: true);

        result.Should().Fail().Which.Should().Be(ErroDespesaJaPaga.Instancia);
        despesa.VinculoFoiDesfeito(transacao.Id).Should().BeTrue();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_RefazVinculoDesfeito_Deve_DizerQueRefez(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: true);

        result.Should().Succeed().Which.RefezVinculoDesfeito.Should().BeTrue();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoNaoFoiDesfeito_Deve_DizerQueNaoRefez(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Result<VinculoTransacao, Erro> result = VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: true);

        result.Should().Succeed().Which.RefezVinculoDesfeito.Should().BeFalse();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_VinculoComOutraTransacaoFoiDesfeito_Deve_ManterORegistroDela(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        SaidaDeTeste outraSaida)
    {
        Transacao outraTransacao = transacoes.DaConta(outraSaida.AVista());
        VinculoTransacaoService.Vincular(outraTransacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(outraTransacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();
        Transacao transacao = transacoes.DaConta(saida.AVista());

        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        despesa.VinculoFoiDesfeito(outraTransacao.Id).Should().BeTrue();
        despesa.VinculoFoiDesfeito(transacao.Id).Should().BeFalse();
    }

    [Theory, VinculoAutoData]
    public void Vincular_Quando_InteiraNasceuPagaSemTransacao_Deve_AceitarOVinculo(
        DespesaSimples modelo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        // O fixture entrega a despesa pendente: aqui a mesma despesa nasce paga, pelo Criar.
        DespesaSimples despesa = DespesaSimples
            .Criar(modelo.IdUsuario, modelo.IdBeneficiario, modelo.Descricao, modelo.IdCategoria, modelo.DataOcorrencia, modelo.FormaPagamento, modelo.Pagamento.ValorProjetado)
            .Value;
        Transacao transacao = transacoes.DaConta(saida.AVista());

        UnitResult<Erro> result = VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false);

        result.Should().Succeed();
        despesa.Pagamento.IdTransacao.Should().Be(transacao.Id);
        despesa.Pagamento.ValorEfetivo.Should().Be(saida.ValorPago);
    }

    [Theory, VinculoAutoData]
    public void PagamentosRealizadosPor_Quando_SimplesPagaPelaTransacao_Deve_RetornarOPagamentoDaDespesa(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        IReadOnlyList<Pagamento> result = despesa.PagamentosRealizadosPor(transacao.Id);

        result.Should().Equal(despesa.Pagamento);
    }

    [Theory, VinculoAutoData]
    public void PagamentosRealizadosPor_Quando_InteiraPendente_Deve_RetornarVazio(DespesaSimples despesa, IdTransacao idTransacao)
    {
        IReadOnlyList<Pagamento> result = despesa.PagamentosRealizadosPor(idTransacao);

        result.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void PagamentosRealizadosPor_Quando_InteiraPagaPorOutraTransacao_Deve_RetornarVazio(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        IdTransacao outraTransacao)
    {
        VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        IReadOnlyList<Pagamento> result = despesa.PagamentosRealizadosPor(outraTransacao);

        result.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void PagamentosRealizadosPor_Quando_AdiadaCobradaPelaTransacao_Deve_RetornarVazio(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        IReadOnlyList<Pagamento> result = despesa.PagamentosRealizadosPor(transacao.Id);

        result.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void PagamentoCobradoPor_Quando_AdiadaCobradaPelaTransacao_Deve_RetornarOPagamentoDaDespesa(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<Pagamento> result = despesa.PagamentoCobradoPor(transacao.Id);

        result.Should().HaveValue(despesa.Pagamento);
    }

    [Theory, VinculoAutoData]
    public void PagamentoCobradoPor_Quando_AdiadaCobradaPorOutraTransacao_Deve_RetornarVazio(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        IdTransacao outraTransacao)
    {
        VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<Pagamento> result = despesa.PagamentoCobradoPor(outraTransacao);

        result.Should().HaveNoValue();
    }

    [Theory, VinculoAutoData]
    public void PagamentoCobradoPor_Quando_SimplesPagaPelaTransacao_Deve_RetornarVazio(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<Pagamento> result = despesa.PagamentoCobradoPor(transacao.Id);

        result.Should().HaveNoValue();
    }

    [Theory, VinculoAutoData]
    public void PagamentoCobradoPor_Quando_ParcelaCobradaPelaTransacao_Deve_RetornarOPagamentoDaParcela(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<Pagamento> result = despesa.PagamentoCobradoPor(transacao.Id);

        result.Should().HaveValue(despesa.Parcelas[2].Pagamento);
    }

    [Theory, VinculoAutoData]
    public void ParcelaCobradaPor_Quando_ParcelaCobradaPelaTransacao_Deve_RetornarAParcela(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<ParcelaDespesa> result = despesa.ParcelaCobradaPor(transacao.Id);

        result.Should().HaveValue(despesa.Parcelas[2]);
    }

    [Theory, VinculoAutoData]
    public void ParcelaCobradaPor_Quando_TransacaoNaoCobrouParcela_Deve_RetornarVazio(DespesaParcelada despesa, IdTransacao idTransacao)
    {
        Maybe<ParcelaDespesa> result = despesa.ParcelaCobradaPor(idTransacao);

        result.Should().HaveNoValue();
    }

    [Theory, VinculoAutoData]
    public void ParcelaCobradaPor_Quando_CobrancaDesfeita_Deve_RetornarVazio(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        VinculoTransacaoService
            .DesfazerVinculo(transacao, despesa, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []))
            .Should().Succeed();

        Maybe<ParcelaDespesa> result = despesa.ParcelaCobradaPor(transacao.Id);

        result.Should().HaveNoValue();
    }

    [Theory, VinculoAutoData]
    public void ParcelasPagasPor_Quando_ParcelaCobradaPelaTransacao_Deve_RetornarVazio(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        Transacao transacao = transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3));
        VinculoTransacaoService.Vincular(transacao, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        IReadOnlyList<ParcelaDespesa> result = despesa.ParcelasPagasPor(transacao.Id);

        result.Should().BeEmpty();
    }

    [Theory, VinculoAutoData]
    public void ValorVigenteDoMes_Quando_AdiadaCobrada_Deve_RetornarOValorCobrado(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<ReaisNaoNegativo> result = despesa.ValorVigenteDoMes(despesa.MesReferencia);

        result.Should().HaveValue(saida.ValorPago);
    }

    [Theory, VinculoAutoData]
    public void ValorVigenteDoMes_Quando_ParcelaPendenteCobrada_Deve_RetornarOValorCobrado(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 3)), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<ReaisNaoNegativo> result = despesa.ValorVigenteDoMes(despesa.Parcelas[2].MesReferencia);

        result.Should().HaveValue(saida.ValorPago);
    }

    [Theory, VinculoAutoData]
    public void ValorVigenteDoMes_Quando_ParcelaNasceuPagaECobrada_Deve_RetornarOValorEfetivo(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        ParcelaDespesa primeira = despesa.Parcelas[0];
        VinculoTransacaoService.Vincular(transacoes.DoCartao(cartao, saida.DaCompra(despesa, numero: 1)), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<ReaisNaoNegativo> result = despesa.ValorVigenteDoMes(primeira.MesReferencia);

        result.Should().HaveValue(primeira.Pagamento.ValorEfetivo!);
    }

    [Theory, VinculoAutoData]
    public void ValorVigenteDoMes_Quando_SimplesPagaComOutroValor_Deve_RetornarOValorEfetivo(
        DespesaSimples despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        VinculoTransacaoService.Vincular(transacoes.DaConta(saida.AVista()), despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(despesa.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();

        Maybe<ReaisNaoNegativo> result = despesa.ValorVigenteDoMes(despesa.MesReferencia);

        result.Should().HaveValue(saida.ValorPago);
    }

    /// <summary>Uma saída de dinheiro e os lançamentos que os testes derivam dela, com o valor nunca zerado.</summary>
    public sealed class SaidaDeTeste
    {
        private readonly DateOnly _data;
        private readonly decimal _valor;
        private readonly TextoObrigatorio _descricao;
        private readonly IdentidadeLancamento _identidade;

        public ReaisNaoNegativo ValorPago => (ReaisNaoNegativo)decimal.Abs(_valor);

        public SaidaDeTeste(DateOnly data, ReaisNaoNegativo valor, TextoObrigatorio descricao, IdentidadeLancamento identidade)
        {
            _data = data;
            _valor = (valor + 1m) * -1;
            _descricao = descricao;
            _identidade = identidade;
        }

        public LancamentoCartao AVista() => Criar(_data, _valor, _descricao, parcela: null);

        public LancamentoCartao ComParcela() => Criar(_data, _valor, _descricao, _parcelaDaCompra);

        public LancamentoCartao ComValor(decimal valor) => Criar(_data, valor, _descricao, parcela: null);

        public LancamentoCartao DaCompra(DespesaParcelada despesa, int numero) =>
            Criar(despesa.DataOcorrencia, _valor, despesa.Descricao, (Parcela)(numero, despesa.Parcelas.Count));

        /// <summary>Uma parcela com a chave escolhida pelo teste, para os casos de outra compra.</summary>
        public LancamentoCartao DaCompra(DateOnly data, TextoObrigatorio descricao, Parcela parcela) => Criar(data, _valor, descricao, parcela);

        private LancamentoCartao Criar(DateOnly data, decimal valor, TextoObrigatorio descricao, Parcela? parcela) =>
            LancamentoCartao.Criar(data, hora: null, valor, descricao, contraparte: null, parcela, categoriaBanco: null, _identidade);
    }

    /// <summary>
    /// Tudo sai do mesmo usuário, e a parcelada, na parcela 3 de 10, que tem parcelas pagas e pendentes.
    /// </summary>
    private sealed class VinculoAutoDataAttribute : DomainAutoDataAttribute
    {
        public VinculoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Register(() => _parcelaDaCompra);
            })
        {
        }
    }

    /// <summary>Como o <see cref="VinculoAutoDataAttribute"/>, com tudo do mesmo cartão, sem o teste precisar dele.</summary>
    private sealed class VinculoCartaoUnicoAutoDataAttribute : DomainAutoDataAttribute
    {
        public VinculoCartaoUnicoAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Freeze<Cartao>();
                fixture.Register(() => _parcelaDaCompra);
            })
        {
        }
    }

    private sealed class InlineVinculoAutoDataAttribute : InlineAutoDataAttribute
    {
        public InlineVinculoAutoDataAttribute(params object[] valores)
            : base(new VinculoAutoDataAttribute(), valores)
        {
        }
    }
}
