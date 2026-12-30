using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Despesas;

public sealed class PagamentoTests
{
    [Theory, DomainAutoData]
    public void Pendente_Deve_CriarPagamentoPendente(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento pagamento = Pagamento.Pendente(valor, dataProjetada);

        pagamento.ValorProjetado.Should().Be(valor);
        pagamento.Status.Should().Be(StatusPagamento.Pendente);
        pagamento.DataProjetada.Should().Be(dataProjetada);
        pagamento.DataEfetiva.Should().BeNull();
        pagamento.ValorEfetivo.Should().BeNull();
        pagamento.IdTransacao.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void ValorVigenteCom_Quando_PendenteSemCobranca_Deve_RetornarOValorProjetado(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        ReaisNaoNegativo result = Pagamento.Pendente(valor, dataProjetada).ValorVigenteCom(cobranca: null);

        result.Should().Be(valor);
    }

    [Theory, DomainAutoData]
    public void ValorVigenteCom_Quando_PendenteCobrado_Deve_RetornarOValorCobrado(ReaisNaoNegativo valor, DateOnly dataProjetada, Cobranca cobranca)
    {
        ReaisNaoNegativo result = Pagamento.Pendente(valor, dataProjetada).ValorVigenteCom(cobranca);

        result.Should().Be(cobranca.Valor);
    }

    [Theory, DomainAutoData]
    public void ValorVigenteCom_Quando_PagoECobrado_Deve_RetornarOValorEfetivo(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        DateOnly dataEfetiva,
        Cobranca cobranca)
    {
        Pagamento pago = Pagamento.Pago(valor, dataProjetada, dataEfetiva);

        ReaisNaoNegativo result = pago.ValorVigenteCom(cobranca);

        result.Should().Be(pago.ValorEfetivo);
    }

    [Theory, DomainAutoData]
    public void PagarPelaFatura_Quando_PendenteCobrado_Deve_PagarComADataDaSaidaEOValorCobrado(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        Cobranca cobranca,
        IdTransacao idSaida,
        DateOnly dataPagamento)
    {
        Pagamento pendente = Pagamento.Pendente(valor, dataProjetada);

        Maybe<Pagamento> result = pendente.PagarPelaFatura(cobranca, idSaida, dataPagamento);

        result.Should().HaveValue(pendente.PagarCom(idSaida, dataPagamento, cobranca.Valor));
    }

    [Theory, DomainAutoData]
    public void PagarPelaFatura_Quando_PendenteSemCobranca_Deve_RetornarNada(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idSaida,
        DateOnly dataPagamento)
    {
        Maybe<Pagamento> result = Pagamento.Pendente(valor, dataProjetada).PagarPelaFatura(cobranca: null, idSaida, dataPagamento);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void PagarPelaFatura_Quando_JaPago_Deve_RetornarNada(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        DateOnly dataEfetiva,
        Cobranca cobranca,
        IdTransacao idSaida,
        DateOnly dataPagamento)
    {
        Maybe<Pagamento> result = Pagamento.Pago(valor, dataProjetada, dataEfetiva).PagarPelaFatura(cobranca, idSaida, dataPagamento);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void PagarPelaFatura_Quando_Estornado_Deve_RetornarNada(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        Cobranca cobranca,
        IdTransacao idSaida,
        DateOnly dataPagamento)
    {
        Maybe<Pagamento> result = Pagamento.Pendente(valor, dataProjetada).Estornar().PagarPelaFatura(cobranca, idSaida, dataPagamento);

        result.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void Pago_Deve_CriarPagamentoPago(ReaisNaoNegativo valor, DateOnly dataProjetada, DateOnly dataEfetiva)
    {
        Pagamento pagamento = Pagamento.Pago(valor, dataProjetada, dataEfetiva);

        pagamento.ValorProjetado.Should().Be(valor);
        pagamento.Status.Should().Be(StatusPagamento.Pago);
        pagamento.DataProjetada.Should().Be(dataProjetada);
        pagamento.DataEfetiva.Should().Be(dataEfetiva);
        pagamento.ValorEfetivo.Should().Be(valor);
        pagamento.IdTransacao.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Pendente_Deve_GuardarOMesDaDataProjetada(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento pagamento = Pagamento.Pendente(valor, dataProjetada);

        pagamento.MesReferencia.Should().Be((MesReferencia)dataProjetada);
    }

    [Theory, DomainAutoData]
    public void Pago_Deve_GuardarOMesDaDataProjetada(ReaisNaoNegativo valor, DateOnly dataProjetada, DateOnly dataEfetiva)
    {
        Pagamento pagamento = Pagamento.Pago(valor, dataProjetada, dataEfetiva);

        pagamento.MesReferencia.Should().Be((MesReferencia)dataProjetada);
    }

    [Theory, DomainAutoData]
    public void EstaPago_Quando_PagamentoPendente_Deve_RetornarFalse(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento pagamento = Pagamento.Pendente(valor, dataProjetada);

        pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void EstaPago_Quando_PagamentoPago_Deve_RetornarTrue(ReaisNaoNegativo valor, DateOnly dataProjetada, DateOnly dataEfetiva)
    {
        Pagamento pagamento = Pagamento.Pago(valor, dataProjetada, dataEfetiva);

        pagamento.EstaPago.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void EstaPendente_Quando_PagamentoPendente_Deve_SerVerdadeiro(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento.Pendente(valor, dataProjetada).EstaPendente.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void EstaPendente_Quando_PagamentoPago_Deve_SerFalso(ReaisNaoNegativo valor, DateOnly dataProjetada, DateOnly dataEfetiva)
    {
        Pagamento.Pago(valor, dataProjetada, dataEfetiva).EstaPendente.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Estornar_Quando_PagoPorTransacao_Deve_FicarEstornadoSemOsEfetivosEPreservarOPrevisto(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento pago = Pagamento.Pendente(valor, dataProjetada).PagarCom(idTransacao, dataEfetiva, valorEfetivo);

        Pagamento result = pago.Estornar();

        result.FoiEstornado.Should().BeTrue();
        result.EstaPago.Should().BeFalse();
        result.EstaPendente.Should().BeFalse();
        result.DataEfetiva.Should().BeNull();
        result.ValorEfetivo.Should().BeNull();
        result.IdTransacao.Should().BeNull();
        result.Reabrir().Should().Be(Pagamento.Pendente(valor, dataProjetada));
    }

    [Theory, DomainAutoData]
    public void Cancelar_Quando_Pendente_Deve_FicarCanceladoEPreservarOPrevisto(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento pendente = Pagamento.Pendente(valor, dataProjetada);

        Pagamento result = pendente.Cancelar();

        result.FoiCancelado.Should().BeTrue();
        result.EstaPago.Should().BeFalse();
        result.EstaPendente.Should().BeFalse();
        result.Reabrir().Should().Be(pendente);
    }

    [Theory, DomainAutoData]
    public void PagarCom_Deve_RegistrarOsEfetivosEPreservarOPrevisto(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento result = Pagamento.Pendente(valor, dataProjetada).PagarCom(idTransacao, dataEfetiva, valorEfetivo);

        result.Status.Should().Be(StatusPagamento.Pago);
        result.ValorProjetado.Should().Be(valor);
        result.DataProjetada.Should().Be(dataProjetada);
        result.DataEfetiva.Should().Be(dataEfetiva);
        result.ValorEfetivo.Should().Be(valorEfetivo);
        result.IdTransacao.Should().Be(idTransacao);
    }

    [Theory, DomainAutoData]
    public void Reabrir_Deve_VoltarParaPendenteSemOsEfetivos(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento pago = Pagamento.Pendente(valor, dataProjetada).PagarCom(idTransacao, dataEfetiva, valorEfetivo);

        Pagamento result = pago.Reabrir();

        result.Should().Be(Pagamento.Pendente(valor, dataProjetada));
    }

    [Theory, DomainAutoData]
    public void PagarCom_Deve_PreservarOMes(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento result = Pagamento.Pendente(valor, dataProjetada).PagarCom(idTransacao, dataEfetiva, valorEfetivo);

        result.MesReferencia.Should().Be((MesReferencia)dataProjetada);
    }

    [Theory, DomainAutoData]
    public void Reabrir_Deve_PreservarOMes(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento pago = Pagamento.Pendente(valor, dataProjetada).PagarCom(idTransacao, dataEfetiva, valorEfetivo);

        Pagamento result = pago.Reabrir();

        result.MesReferencia.Should().Be((MesReferencia)dataProjetada);
    }

    [Theory, DomainAutoData]
    public void Reabrir_Quando_PagoPelaTransacao_Deve_VoltarParaPendenteSemOsEfetivos(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento pago = Pagamento.Pendente(valor, dataProjetada).PagarCom(idTransacao, dataEfetiva, valorEfetivo);

        Result<Pagamento, Erro> result = pago.Reabrir(idTransacao);

        result.Should().Succeed().Which.Should().Be(Pagamento.Pendente(valor, dataProjetada));
    }

    [Theory, DomainAutoData]
    public void Reabrir_Quando_PagoPorOutraTransacao_Deve_RetornarNaoPagouADespesa(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        IdTransacao idTransacao,
        IdTransacao outraTransacao,
        DateOnly dataEfetiva,
        ReaisNaoNegativo valorEfetivo)
    {
        Pagamento pago = Pagamento.Pendente(valor, dataProjetada).PagarCom(outraTransacao, dataEfetiva, valorEfetivo);

        Result<Pagamento, Erro> result = pago.Reabrir(idTransacao);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
    }

    [Theory, DomainAutoData]
    public void Reabrir_Quando_Pendente_Deve_RetornarNaoPagouADespesa(ReaisNaoNegativo valor, DateOnly dataProjetada, IdTransacao idTransacao)
    {
        Result<Pagamento, Erro> result = Pagamento.Pendente(valor, dataProjetada).Reabrir(idTransacao);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
    }

    [Theory, DomainAutoData]
    public void Reabrir_Quando_NasceuPago_Deve_RetornarNaoPagouADespesa(
        ReaisNaoNegativo valor,
        DateOnly dataProjetada,
        DateOnly dataEfetiva,
        IdTransacao idTransacao)
    {
        Result<Pagamento, Erro> result = Pagamento.Pago(valor, dataProjetada, dataEfetiva).Reabrir(idTransacao);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
    }

    [Theory, DomainAutoData]
    public void ReprojetarPara_Quando_Pendente_Deve_TrocarApenasAData(
        ReaisNaoNegativo valor,
        MesReferencia mes,
        DiaVencimentoCartao dia,
        DiaVencimentoCartao outroDia)
    {
        Pagamento pendente = Pagamento.Pendente(valor, VencimentoFatura.Projetado(mes, dia));
        DateOnly novaData = VencimentoFatura.Projetado(mes, outroDia);

        Pagamento result = pendente.ReprojetarPara(novaData);

        result.Should().Be(Pagamento.Pendente(valor, novaData));
        result.MesReferencia.Should().Be(mes);
    }

    [Theory, DomainAutoData]
    public void ReprojetarPara_Quando_Pago_Deve_LancarExcecao(ReaisNaoNegativo valor, DateOnly dataProjetada, DateOnly dataEfetiva)
    {
        Pagamento pago = Pagamento.Pago(valor, dataProjetada, dataEfetiva);

        Action act = () => pago.ReprojetarPara(dataProjetada);

        act.Should().ThrowExactly<InvalidOperationException>();
    }

    [Theory, DomainAutoData]
    public void ReprojetarPara_Quando_Estornado_Deve_LancarExcecao(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento estornado = Pagamento.Pendente(valor, dataProjetada).Estornar();

        Action act = () => estornado.ReprojetarPara(dataProjetada);

        act.Should().ThrowExactly<InvalidOperationException>();
    }

    [Theory, DomainAutoData]
    public void ReprojetarPara_Quando_Cancelado_Deve_LancarExcecao(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento cancelado = Pagamento.Pendente(valor, dataProjetada).Cancelar();

        Action act = () => cancelado.ReprojetarPara(dataProjetada);

        act.Should().ThrowExactly<InvalidOperationException>();
    }

    [Theory, DomainAutoData]
    public void ReprojetarPara_Quando_DataDeOutroMes_Deve_LancarExcecao(ReaisNaoNegativo valor, DateOnly dataProjetada)
    {
        Pagamento pendente = Pagamento.Pendente(valor, dataProjetada);

        Action act = () => pendente.ReprojetarPara(dataProjetada.AddMonths(1));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("dataProjetada");
    }
}
