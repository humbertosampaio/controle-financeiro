using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Tests.Services;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class DespesaAdiadaTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_VencimentoPosteriorADataOcorrencia_Deve_RetornarSucesso(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        IdCategoriaDespesa idCategoria,
        ReaisNaoNegativo valor,
        IdCartao idCartao)
    {
        DateOnly dataOcorrencia = new(2026, 02, 05);
        MesReferencia mesVencimento = (MesReferencia)(04, 2026);
        VencimentoFatura vencimento = VencimentoFatura.Projetado(mesVencimento, (DiaVencimentoCartao)05);
        DateOnly dataProjetadaPagamentoEsperada = new(2026, 04, 05);

        DespesaAdiada result = DespesaAdiada.Criar(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria,
            dataOcorrencia,
            valor,
            idCartao,
            vencimento);

        result.IdUsuario.Should().Be(idUsuario);
        result.IdBeneficiario.Should().Be(idBeneficiario);
        result.Descricao.Should().Be(descricao);
        result.IdCategoria.Should().Be(idCategoria);
        result.DataOcorrencia.Should().Be(dataOcorrencia);
        result.FormaPagamento.Should().Be(FormaPagamento.Credito);
        result.IdCartao.Should().Be(idCartao);
        result.MesReferencia.Should().Be(mesVencimento);

        Pagamento pagamento = result.Pagamento;
        pagamento.DataProjetada.Should().Be(dataProjetadaPagamentoEsperada);
        pagamento.DataEfetiva.Should().BeNull();
        pagamento.Status.Should().Be(StatusPagamento.Pendente);
        pagamento.ValorProjetado.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesVencimentoAnteriorAoDaOcorrencia_Deve_LancarExcecao(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        TextoObrigatorio descricao,
        ReaisNaoNegativo valor,
        IdCartao idCartao,
        DiaVencimentoCartao diaVencimento)
    {
        Action act = () => DespesaAdiada.Criar(
            idUsuario,
            idBeneficiario,
            descricao,
            idCategoria: null,
            new DateOnly(2026, 03, 05),
            valor,
            idCartao,
            VencimentoFatura.Projetado((MesReferencia)(02, 2026), diaVencimento));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("vencimento");
    }

    [Theory, PagaPelaFaturaAutoData]
    public void EstaPagaPelaFatura_Quando_PagaPelaSaida_Deve_SerVerdadeiro(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.EstaPagaPelaFatura(FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), sut.MesReferencia)).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void EstaPagaPelaFatura_Quando_CobradaEPendente_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Cobrar(sut, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        sut.EstaPagaPelaFatura(FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), sut.MesReferencia)).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void EstaPagaPelaFatura_Quando_FaturaDeOutroMes_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.EstaPagaPelaFatura(FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), sut.MesReferencia.Posterior())).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void EstaPagaPelaFatura_Quando_FaturaDeOutroCartao_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();

        sut.EstaPagaPelaFatura(FaturaCartao.DoCartao(cartaoOutroBanco.Id, cartaoOutroBanco.MontarCartoesUsuario(), sut.MesReferencia)).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void UsaTransacao_Quando_CobradaPelaCompra_Deve_SerVerdadeiro(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        Cobrar(sut, cartao, transacaoCompra);

        sut.UsaTransacao(transacaoCompra.Id).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void UsaTransacao_Quando_PagaPelaSaidaDaFatura_Deve_SerVerdadeiro(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        TransacaoConta saidaFatura = CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.UsaTransacao(saidaFatura.Id).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void UsaTransacao_Quando_OutraTransacao_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        IdTransacao outraTransacao)
    {
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.UsaTransacao(outraTransacao).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculo_Quando_PendenteSemCobranca_Deve_SerVerdadeiro(DespesaAdiada sut)
    {
        sut.AguardaVinculo(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculo_Quando_OutroMes_Deve_SerFalso(DespesaAdiada sut)
    {
        sut.AguardaVinculo(sut.MesReferencia.Anterior()).Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void AguardaVinculo_Quando_MesmoMesDeOutroAno_Deve_SerFalso(DespesaAdiada sut)
    {
        sut.AguardaVinculo(sut.MesReferencia.Posterior(meses: 12)).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void AguardaVinculo_Quando_CobradaEPendenteDaFatura_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Cobrar(sut, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        sut.AguardaVinculo(sut.MesReferencia).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void TransacaoVinculoConfirmado_Quando_NascidaDaRecorrenteECobrada_Deve_SerACompra(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        Cobrar(sut, cartao, transacaoCompra);

        sut.TransacaoVinculoConfirmado.Should().HaveValue(transacaoCompra.Id);
    }

    [Theory, PagaPelaFaturaAutoData]
    public void TransacaoVinculoConfirmado_Quando_NascidaDaRecorrenteEPagaPelaFatura_Deve_SerACompra(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.TransacaoVinculoConfirmado.Should().HaveValue(sut.Cobranca!.IdTransacao);
    }

    [Theory, DomainAutoData]
    public void TransacaoVinculoConfirmado_Quando_NascidaDaRecorrenteEPendente_Deve_SerVazia(DespesaAdiada modelo, IdDespesaRecorrente idDespesaRecorrente)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);

        sut.TransacaoVinculoConfirmado.Should().HaveNoValue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void TransacaoVinculoConfirmado_Quando_CobradaSemRecorrente_Deve_SerVazia(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Cobrar(sut, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        sut.TransacaoVinculoConfirmado.Should().HaveNoValue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void UsaTransacaoSemVinculoConfirmado_Quando_CompraDoVinculoConfirmado_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        Cobrar(sut, cartao, transacaoCompra);

        sut.UsaTransacaoSemVinculoConfirmado(transacaoCompra.Id).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void UsaTransacaoSemVinculoConfirmado_Quando_SaidaDaFatura_Deve_SerVerdadeiro(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        TransacaoConta saidaFatura = CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.UsaTransacaoSemVinculoConfirmado(saidaFatura.Id).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void UsaTransacaoSemVinculoConfirmado_Quando_CompraSemRecorrente_Deve_SerVerdadeiro(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        TransacaoCartao transacaoCompra = transacoes.DoCartao(cartao, compra.AVista());
        Cobrar(sut, cartao, transacaoCompra);

        sut.UsaTransacaoSemVinculoConfirmado(transacaoCompra.Id).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void AguardaVinculoReaberto_Quando_CobradaPeloVinculoConfirmado_Deve_SerVerdadeiro(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        sut.AguardaVinculoReaberto(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void AguardaVinculoReaberto_Quando_CobradaSemRecorrente_Deve_SerFalso(
        [Frozen] Cartao cartao,
        DespesaAdiada sut,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Cobrar(sut, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        sut.AguardaVinculoReaberto(sut.MesReferencia).Should().BeFalse();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void ReabrirVinculo_Quando_Cobrada_Deve_TirarACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        Cobrar(sut, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        UnitResult<Erro> result = sut.ReabrirVinculo();

        result.Should().Succeed();
        sut.Cobranca.Should().BeNull();
        sut.AguardaVinculo(sut.MesReferencia).Should().BeTrue();
    }

    [Theory, PagaPelaFaturaAutoData]
    public void ReabrirVinculo_Quando_PagaPelaFatura_Deve_VoltarAPendenteSemCobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        Pagamento pendente = sut.Pagamento;
        CobrarEPagar(sut, cartao, transacoes, compra, pagamento);

        UnitResult<Erro> result = sut.ReabrirVinculo();

        result.Should().Succeed();
        sut.Cobranca.Should().BeNull();
        sut.Pagamento.Should().Be(pendente);
    }

    [Theory, PagaPelaFaturaAutoData]
    public void ReabrirVinculo_Quando_Estornada_Deve_VoltarAPendenteSemCobranca(
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente,
        CenarioEstorno cenario,
        SaidaDeTeste compra)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);
        Pagamento pendente = sut.Pagamento;
        cenario.CobrarEEstornar(sut, compra.AVista());

        UnitResult<Erro> result = sut.ReabrirVinculo();

        result.Should().Succeed();
        sut.Cobranca.Should().BeNull();
        sut.Pagamento.Should().Be(pendente);
    }

    [Theory, CreditoAutoData]
    public void DesfazerLigacaoRecorrente_Quando_Ligada_Deve_TirarARecorrenteEManterOResto(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada sut = cenario.ComprarELigar();
        IdCategoriaDespesa? idCategoria = sut.IdCategoria;
        Cobranca cobranca = sut.Cobranca!;
        Pagamento pagamento = sut.Pagamento;

        UnitResult<Erro> result = sut.DesfazerLigacaoRecorrente();

        result.Should().Succeed();
        sut.IdDespesaRecorrente.Should().BeNull();
        sut.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Desfeita);
        sut.IdCategoria.Should().NotBeNull().And.Be(idCategoria);
        sut.Cobranca.Should().Be(cobranca);
        sut.Pagamento.Should().Be(pagamento);
    }

    [Theory, CreditoAutoData]
    public void DesfazerLigacaoRecorrente_Quando_PagaPelaFatura_Deve_TirarARecorrenteEManterOPagamento(
        [Frozen] Cartao cartao,
        CenarioLigacaoRecorrente cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        DespesaAdiada sut = cenario.ComprarELigar();
        TransacaoConta saidaFatura = PagarFatura(sut, cartao, transacoes, pagamento);

        UnitResult<Erro> result = sut.DesfazerLigacaoRecorrente();

        result.Should().Succeed();
        sut.IdDespesaRecorrente.Should().BeNull();
        sut.Pagamento.IdTransacao.Should().Be(saidaFatura.Id);
    }

    [Theory, CreditoAutoData]
    public void DesfazerLigacaoRecorrente_Quando_JaDesfeita_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada sut = cenario.ComprarELigar();
        sut.DesfazerLigacaoRecorrente().Should().Succeed();

        UnitResult<Erro> result = sut.DesfazerLigacaoRecorrente();

        result.Should().FailWith(ErroDespesaNaoLigadaRecorrente.Instancia);
        sut.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Desfeita);
    }

    [Theory, DomainAutoData]
    public void DesfazerLigacaoRecorrente_Quando_NascidaDaRecorrente_Deve_FalharEManterARecorrente(
        DespesaAdiada modelo,
        IdDespesaRecorrente idDespesaRecorrente)
    {
        DespesaAdiada sut = modelo.PrevistaPor(idDespesaRecorrente);

        UnitResult<Erro> result = sut.DesfazerLigacaoRecorrente();

        result.Should().FailWith(ErroDespesaNaoLigadaRecorrente.Instancia);
        sut.IdDespesaRecorrente.Should().Be(idDespesaRecorrente);
    }

    [Theory, CreditoAutoData]
    public void DesfazerLigacaoRecorrente_Quando_CompraAvulsa_Deve_Falhar(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada sut = cenario.Comprar();

        UnitResult<Erro> result = sut.DesfazerLigacaoRecorrente();

        result.Should().FailWith(ErroDespesaNaoLigadaRecorrente.Instancia);
        sut.LigacaoRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void PassaPelaConciliacao_Quando_LigadaComOVinculoRefeito_Deve_ContinuarFora(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada sut = cenario.ComprarELigar();

        cenario.TrocarCompra(sut);

        sut.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
        sut.PassaPelaConciliacao.Should().BeFalse();
        sut.TemVinculoConfirmado.Should().BeFalse();
    }

    /// <returns>A saída da conta que pagou a fatura.</returns>
    private static TransacaoConta CobrarEPagar(DespesaAdiada despesa, Cartao cartao, TransacoesDeTeste transacoes, SaidaDeTeste compra, SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        return PagarFatura(despesa, cartao, transacoes, pagamento);
    }

    /// <returns>A saída da conta que pagou a fatura.</returns>
    private static TransacaoConta PagarFatura(DespesaAdiada despesa, Cartao cartao, TransacoesDeTeste transacoes, SaidaDeTeste pagamento)
    {
        TransacaoConta saidaFatura = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService
            .Pagar(saidaFatura, cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []))
            .Should().Succeed();
        return saidaFatura;
    }

    private static void Cobrar(DespesaAdiada despesa, Cartao cartao, Transacao compra)
    {
        VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
    }

    /// <summary>Tudo sai do mesmo usuário, do mesmo cartão e na mesma data, para a compra cair no mês de vencimento da despesa.</summary>
    private sealed class PagaPelaFaturaAutoDataAttribute : DomainAutoDataAttribute
    {
        public PagaPelaFaturaAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Freeze<DateOnly>();
                fixture.Freeze<Cartao>();
            })
        {
        }
    }
}
