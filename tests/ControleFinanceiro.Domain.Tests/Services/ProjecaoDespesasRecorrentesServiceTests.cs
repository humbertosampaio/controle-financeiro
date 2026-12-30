using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ProjecaoDespesasRecorrentesServiceTests
{
    [Theory, DomainAutoData]
    public void ProjetarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_SerDoUsuarioDaRecorrente(
        [Frozen] Cartao cartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaAdiada despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        despesa.IdUsuario.Should().Be(despesaRecorrente.IdUsuario);
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_UsarVencimentoDoCartao(
        [Frozen] DiaVencimentoCartao diaVencimento,
        [Frozen] Cartao cartao,
        Fixture fixture)
    {
        MesReferencia mesReferencia = MesReferencia.Criar(mes: 03, ano: 2026).Value;
        DateOnly vencimentoEsperado = new DateOnly(2026, 03, diaVencimento);
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaAdiada despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        despesa.Pagamento.DataProjetada.Should().Be(vencimentoEsperado);
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_GuardarOIdDoCartao(
        [Frozen] Cartao cartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaAdiada despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        despesa.IdCartao.Should().Be(cartao.Id);
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoAdiado_Quando_CreditoComCartaoDiferenteDoDaRecorrente_Deve_LancarExcecao(
        MesReferencia mesReferencia,
        Cartao outroCartao,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, outroCartao, mesReferencia);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoImediato_Quando_RecorrenteNoCredito_Deve_LancarExcecao(
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(despesaRecorrente, mesReferencia);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory]
    [InlineDomainAutoData(1)] // Pix
    [InlineDomainAutoData(3)] // Boleto
    public void ProjetarComPagamentoAdiado_Quando_CartaoEmRecorrenteSemCartao_Deve_LancarExcecao(
        int valorFormaPagamento,
        MesReferencia mesReferencia,
        Cartao cartao,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.FromValue(valorFormaPagamento));
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        Action act = () => ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoImediato_Quando_FormaPagamentoPix_Deve_OcorrerNoDiaDaRecorrente(
        [Frozen] DiaOcorrenciaRecorrente diaOcorrencia,
        Fixture fixture)
    {
        MesReferencia mesReferencia = MesReferencia.Criar(mes: 03, ano: 2026).Value;
        DateOnly dataOcorrenciaEsperada = new DateOnly(2026, 03, diaOcorrencia);
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaSimples despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(despesaRecorrente, mesReferencia);

        despesa.IdUsuario.Should().Be(despesaRecorrente.IdUsuario);
        despesa.DataOcorrencia.Should().Be(dataOcorrenciaEsperada);
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoImediato_Quando_FormaPagamentoBoleto_Deve_OcorrerNoDiaDaRecorrente(
        [Frozen] DiaOcorrenciaRecorrente diaOcorrencia,
        Fixture fixture)
    {
        MesReferencia mesReferencia = MesReferencia.Criar(mes: 03, ano: 2026).Value;
        DateOnly dataOcorrenciaEsperada = new DateOnly(2026, 03, diaOcorrencia);
        fixture.Inject(FormaPagamento.Boleto);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaSimples despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(despesaRecorrente, mesReferencia);

        despesa.DataOcorrencia.Should().Be(dataOcorrenciaEsperada);
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoImediato_Quando_FormaPagamentoPix_Deve_RetornarDespesaPendenteDaRecorrente(
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaSimples despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(despesaRecorrente, mesReferencia);

        despesa.IdDespesaRecorrente.Should().Be(despesaRecorrente.Id);
        despesa.Pagamento.Status.Should().Be(StatusPagamento.Pendente);
        despesa.Pagamento.DataProjetada.Should().Be(despesa.DataOcorrencia);
        despesa.Pagamento.DataEfetiva.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void ProjetarComPagamentoAdiado_Quando_FormaPagamentoCredito_Deve_GuardarARecorrente(
        [Frozen] Cartao cartao,
        MesReferencia mesReferencia,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaAdiada despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        despesa.IdDespesaRecorrente.Should().Be(despesaRecorrente.Id);
    }

    [Theory]
    // No próprio mês do pagamento.
    [InlineDomainAutoData(10, 20, 5, 3, 2026, 2026, 3)]
    // Um mês antes.
    [InlineDomainAutoData(10, 20, 11, 3, 2026, 2026, 2)]
    [InlineDomainAutoData(25, 5, 5, 4, 2026, 2026, 3)]
    [InlineDomainAutoData(15, 15, 15, 4, 2026, 2026, 3)]
    // Dois meses antes.
    [InlineDomainAutoData(25, 5, 26, 4, 2026, 2026, 2)]
    [InlineDomainAutoData(15, 15, 16, 4, 2026, 2026, 2)]
    // Na virada do ano.
    [InlineDomainAutoData(25, 5, 5, 1, 2027, 2026, 12)]
    [InlineDomainAutoData(25, 5, 26, 2, 2027, 2026, 12)]
    public void ProjetarComPagamentoAdiado_Deve_PorAOcorrenciaNaFaturaQueVenceNoMesDeReferencia(
        int diaFechamento,
        int diaVencimento,
        int diaOcorrencia,
        int mes,
        int ano,
        int anoOcorrenciaEsperado,
        int mesOcorrenciaEsperado,
        Fixture fixture)
    {
        MesReferencia mesReferencia = (MesReferencia)(mes, ano);
        fixture.Inject((DiaFechamentoCartao)diaFechamento);
        fixture.Inject((DiaVencimentoCartao)diaVencimento);
        fixture.Inject((DiaOcorrenciaRecorrente)diaOcorrencia);
        fixture.Inject(FormaPagamento.Credito);
        Cartao cartao = fixture.Freeze<Cartao>();
        DespesaRecorrente despesaRecorrente = fixture.Create<DespesaRecorrente>();

        DespesaAdiada despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(despesaRecorrente, cartao, mesReferencia);

        despesa.DataOcorrencia.Should().Be(new DateOnly(anoOcorrenciaEsperado, mesOcorrenciaEsperado, diaOcorrencia));
        despesa.MesReferencia.Should().Be(mesReferencia);
        despesa.Pagamento.DataProjetada.Should().Be(new DateOnly(ano, mes, diaVencimento));
    }
}
