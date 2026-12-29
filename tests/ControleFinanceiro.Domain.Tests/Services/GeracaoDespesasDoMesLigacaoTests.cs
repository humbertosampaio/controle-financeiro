using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

/// <summary>
/// A geração do mês com a fatura do cartão já importada: a compra que ela trouxe é ligada à recorrente, e nenhuma despesa nasce.
/// </summary>
public sealed class GeracaoDespesasDoMesLigacaoTests
{
    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_UmaCompraDentroDaMargem_Deve_LigarComACategoriaDaRecorrenteMantendoOResto(
        CenarioLigacaoRecorrente cenario,
        CategoriaDespesa categoriaAnterior)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(120m);
        AlteracaoCategoriaDespesaService.Alterar(compra, categoriaAnterior).Should().Succeed();
        cenario.TrocarCompra(compra);
        VinculoDesfeito[] vinculosDesfeitos = compra.VinculosDesfeitos.ToArray();
        TextoObrigatorio descricao = compra.Descricao;
        Cobranca cobranca = compra.Cobranca!;
        Pagamento pagamento = compra.Pagamento;

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: []);
        compra.IdDespesaRecorrente.Should().Be(recorrente.Id);
        compra.LigacaoRecorrente.Should().Be(LigacaoRecorrente.Vigente);
        compra.Descricao.Should().Be(descricao);
        compra.Cobranca.Should().Be(cobranca);
        compra.Pagamento.Should().Be(pagamento);
        compra.IdCategoria.Should().Be(recorrente.IdCategoria);
        vinculosDesfeitos.Should().NotBeEmpty();
        compra.VinculosDesfeitos.Should().Equal(vinculosDesfeitos);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_InicioNoMesDoVencimento_Deve_LigarACompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(100m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m, (MesInicioRecorrente)compra.MesReferencia);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: []);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_InicioDepoisDoMesDoVencimento_Deve_DeixarACompraComoEstava(
        CenarioLigacaoRecorrente cenario,
        CategoriaDespesa categoriaCompra)
    {
        DespesaAdiada compra = cenario.Comprar(100m);
        AlteracaoCategoriaDespesaService.Alterar(compra, categoriaCompra).Should().Succeed();
        DespesaRecorrente recorrenteNaoVigente = cenario.CriarRecorrente(
            valor: 100m,
            margem: 0m,
            (MesInicioRecorrente)compra.MesReferencia.Posterior());

        GeracaoDespesasDoMes result = cenario.Gerar([recorrenteNaoVigente], compra);

        DeveTerSeparado(result, ligadas: [], aConfirmar: [], semCompra: []);
        compra.IdDespesaRecorrente.Should().BeNull();
        compra.LigacaoRecorrente.Should().BeNull();
        compra.IdCategoria.Should().Be(categoriaCompra.Id);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraLigada_Deve_DeixarADespesaForaDaConciliacao(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(100m);

        cenario.Gerar([cenario.CriarRecorrente(valor: 100m, margem: 20m)], compra);

        compra.PassaPelaConciliacao.Should().BeFalse();
        compra.TemVinculoConfirmado.Should().BeFalse();
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_GeradoDeNovoDepoisDeLigar_Deve_NaoMudarNada(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(110m);
        cenario.Gerar([recorrente], compra);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [], aConfirmar: [], semCompra: []);
        compra.IdDespesaRecorrente.Should().Be(recorrente.Id);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_ValorForaDaMargem_Deve_DeixarAConfirmar(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(120m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 10m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [], aConfirmar: [recorrente], semCompra: []);
        compra.IdDespesaRecorrente.Should().BeNull();
        compra.LigacaoRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_DuasComprasDentroDaMargem_Deve_DeixarAConfirmar(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada[] compras = [cenario.Comprar(100m), cenario.Comprar(110m)];
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compras);

        DeveTerSeparado(result, ligadas: [], aConfirmar: [recorrente], semCompra: []);
        compras.Should().OnlyContain(compra => compra.IdDespesaRecorrente == null);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_UmaCompraDentroEOutraForaDaMargem_Deve_LigarADeDentro(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraDentroMargem = cenario.Comprar(110m);
        DespesaAdiada compraForaMargem = cenario.Comprar(200m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compraForaMargem, compraDentroMargem);

        DeveTerSeparado(result, ligadas: [compraDentroMargem], aConfirmar: [], semCompra: []);
        compraDentroMargem.IdDespesaRecorrente.Should().Be(recorrente.Id);
        compraForaMargem.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraServeADuasRecorrentes_Deve_DeixarAsDuasAConfirmar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente[] recorrentes = [cenario.CriarRecorrente(valor: 100m, margem: 20m), cenario.CriarRecorrente(valor: 110m, margem: 20m)];
        DespesaAdiada compra = cenario.Comprar(105m);

        GeracaoDespesasDoMes result = cenario.Gerar(recorrentes, compra);

        DeveTerSeparado(result, ligadas: [], aConfirmar: recorrentes, semCompra: []);
        compra.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_DuasRecorrentesComValoresDistantes_Deve_LigarCadaUmaASuaCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteBarata = cenario.CriarRecorrente(valor: 50m, margem: 20m);
        DespesaRecorrente recorrenteCara = cenario.CriarRecorrente(valor: 200m, margem: 20m);
        DespesaAdiada compraCara = cenario.Comprar(210m);
        DespesaAdiada compraBarata = cenario.Comprar(45m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrenteBarata, recorrenteCara], compraCara, compraBarata);

        DeveTerSeparado(result, ligadas: [compraBarata, compraCara], aConfirmar: [], semCompra: []);
        compraBarata.IdDespesaRecorrente.Should().Be(recorrenteBarata.Id);
        compraCara.IdDespesaRecorrente.Should().Be(recorrenteCara.Id);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_UnicaCompraForaDaMargemFoiLigadaAOutraRecorrente_Deve_DeixarSemCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteSemCompra = cenario.CriarRecorrente(valor: 50m, margem: 20m);
        DespesaRecorrente recorrenteCompra = cenario.CriarRecorrente(valor: 200m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(200m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrenteSemCompra, recorrenteCompra], compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: [recorrenteSemCompra]);
        compra.IdDespesaRecorrente.Should().Be(recorrenteCompra.Id);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraEstornada_Deve_DeixarSemCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.ComprarEEstornar(100m);

        DeveDeixarSemCompra(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_LigacaoDesfeita_Deve_DeixarSemCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.ComprarELigar(100m);
        compra.DesfazerLigacaoRecorrente().Should().Succeed();

        DeveDeixarSemCompra(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_DespesaAvulsaSemCobranca_Deve_DeixarSemCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada despesaAvulsa = cenario.Prever(100m);

        DeveDeixarSemCompra(cenario, despesaAvulsa);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraDeOutroBeneficiario_Deve_DeixarSemCompra(CenarioLigacaoRecorrente cenario, IdBeneficiario idOutroBeneficiario)
    {
        DespesaAdiada compra = cenario.Comprar(valor: 100m, idOutroBeneficiario);

        DeveDeixarSemCompra(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraDaDespesaJaGeradaPorOutraRecorrente_Deve_DeixarSemCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteComDespesa = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaRecorrente outraRecorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarGerada(recorrenteComDespesa);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrenteComDespesa, outraRecorrente], compra);

        DeveTerSeparado(result, ligadas: [], aConfirmar: [], semCompra: [outraRecorrente]);
        result.JaComDespesa.Should().Equal(recorrenteComDespesa);
        compra.IdDespesaRecorrente.Should().Be(recorrenteComDespesa.Id);
        compra.LigacaoRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraNoCartaoDeOutroBanco_Deve_DeixarSemCompra(Cartao cartao, CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.ComprarNoCartao(cartao.EmOutroBanco(), valor: 100m);

        DeveDeixarSemCompra(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraNoutroFinalDaMesmaFatura_Deve_Ligar(
        Cartao cartao,
        SufixoCartao outroSufixo,
        CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarNoCartao(cartao.OutroFinal(outroSufixo), valor: 100m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: []);
        compra.IdDespesaRecorrente.Should().Be(recorrente.Id);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_ValorCobradoDentroDaMargemEPrevistoFora_Deve_Ligar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarPrevista(valorPrevisto: 200m, valorCobrado: 110m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: []);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraServeTambemARecorrenteComDespesa_Deve_LigarASemDespesa(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteComDespesa = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaRecorrente recorrenteSemDespesa = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada despesaGerada = cenario.ComprarGerada(recorrenteComDespesa);
        DespesaAdiada compra = cenario.Comprar(105m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrenteComDespesa, recorrenteSemDespesa], despesaGerada, compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: []);
        compra.IdDespesaRecorrente.Should().Be(recorrenteSemDespesa.Id);
    }

    [Theory, CreditoAutoData]
    public void GerarParaMes_Quando_CompraJaPagaPelaFatura_Deve_LigarMantendoOPagamento(
        CenarioLigacaoRecorrente cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.PagarFatura(compra, transacoes.DaConta(saida.AVista()));
        Pagamento pagamento = compra.Pagamento;

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], compra);

        DeveTerSeparado(result, ligadas: [compra], aConfirmar: [], semCompra: []);
        pagamento.FoiPagoPorTransacao.Should().BeTrue();
        compra.Pagamento.Should().Be(pagamento);
    }

    private static void DeveDeixarSemCompra(CenarioLigacaoRecorrente cenario, DespesaAdiada despesa)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);

        GeracaoDespesasDoMes result = cenario.Gerar([recorrente], despesa);

        DeveTerSeparado(result, ligadas: [], aConfirmar: [], semCompra: [recorrente]);
        despesa.IdDespesaRecorrente.Should().BeNull();
    }

    /// <summary>Com a fatura importada, a geração não cria nenhuma despesa.</summary>
    private static void DeveTerSeparado(
        GeracaoDespesasDoMes geracao,
        DespesaAdiada[] ligadas,
        DespesaRecorrente[] aConfirmar,
        DespesaRecorrente[] semCompra)
    {
        geracao.Geradas.Should().BeEmpty();
        geracao.Ligadas.Should().BeEquivalentTo(ligadas);
        geracao.AConfirmar.Should().Equal(aConfirmar);
        geracao.SemCompra.Should().Equal(semCompra);
    }
}
