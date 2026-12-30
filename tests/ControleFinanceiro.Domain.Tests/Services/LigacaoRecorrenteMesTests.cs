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
/// A ligação dentro de um mês com a fatura importada: a regra do par sem dúvida, e a recorrente que fica com compra candidata
/// quando há dúvida. A ligação em vários meses está nos <see cref="LigacaoRecorrenteServiceTests"/>.
/// </summary>
public sealed class LigacaoRecorrenteMesTests
{
    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_UmaCompraDentroDaMargem_Deve_LigarComACategoriaDaRecorrenteMantendoOResto(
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

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().Equal(compra);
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
    public void LigarCompras_Quando_InicioNoMesDoVencimento_Deve_LigarACompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(100m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m, (MesInicioRecorrente)compra.MesReferencia);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().Equal(compra);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_InicioDepoisDoMesDoVencimento_Deve_DeixarACompraComoEstava(
        CenarioLigacaoRecorrente cenario,
        CategoriaDespesa categoriaCompra)
    {
        DespesaAdiada compra = cenario.Comprar(100m);
        AlteracaoCategoriaDespesaService.Alterar(compra, categoriaCompra).Should().Succeed();
        DespesaRecorrente recorrenteNaoVigente = cenario.CriarRecorrente(
            valor: 100m,
            margem: 0m,
            (MesInicioRecorrente)compra.MesReferencia.Posterior());

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrenteNaoVigente], compra);

        result.Should().BeEmpty();
        compra.IdDespesaRecorrente.Should().BeNull();
        compra.LigacaoRecorrente.Should().BeNull();
        compra.IdCategoria.Should().Be(categoriaCompra.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraLigada_Deve_DeixarADespesaForaDaConciliacao(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(100m);

        cenario.Ligar([cenario.CriarRecorrente(valor: 100m, margem: 20m)], compra);

        compra.PassaPelaConciliacao.Should().BeFalse();
        compra.TemVinculoConfirmado.Should().BeFalse();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_ValorForaDaMargem_Deve_NaoLigarEDeixarACandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.Comprar(120m);
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 10m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().BeEmpty();
        DeveFicarAConferir(cenario, recorrente, [recorrente], possuiCompraCandidata: true, compra);
        compra.IdDespesaRecorrente.Should().BeNull();
        compra.LigacaoRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_DuasComprasDentroDaMargem_Deve_NaoLigarEDeixarACandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada[] compras = [cenario.Comprar(100m), cenario.Comprar(110m)];
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compras);

        result.Should().BeEmpty();
        DeveFicarAConferir(cenario, recorrente, [recorrente], possuiCompraCandidata: true, compras);
        compras.Should().OnlyContain(compra => compra.IdDespesaRecorrente == null);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_UmaCompraDentroEOutraForaDaMargem_Deve_LigarADeDentro(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compraDentroMargem = cenario.Comprar(110m);
        DespesaAdiada compraForaMargem = cenario.Comprar(200m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compraForaMargem, compraDentroMargem);

        result.Should().Equal(compraDentroMargem);
        compraDentroMargem.IdDespesaRecorrente.Should().Be(recorrente.Id);
        compraForaMargem.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraServeADuasRecorrentes_Deve_DeixarACandidataNasDuas(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente[] recorrentes = [cenario.CriarRecorrente(valor: 100m, margem: 20m), cenario.CriarRecorrente(valor: 110m, margem: 20m)];
        DespesaAdiada compra = cenario.Comprar(105m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar(recorrentes, compra);

        result.Should().BeEmpty();
        recorrentes.Should().AllSatisfy(recorrente => DeveFicarAConferir(cenario, recorrente, recorrentes, possuiCompraCandidata: true, compra));
        compra.IdDespesaRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_DuasRecorrentesComValoresDistantes_Deve_LigarCadaUmaASuaCompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteBarata = cenario.CriarRecorrente(valor: 50m, margem: 20m);
        DespesaRecorrente recorrenteCara = cenario.CriarRecorrente(valor: 200m, margem: 20m);
        DespesaAdiada compraCara = cenario.Comprar(210m);
        DespesaAdiada compraBarata = cenario.Comprar(45m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrenteBarata, recorrenteCara], compraCara, compraBarata);

        result.Should().BeEquivalentTo([compraBarata, compraCara]);
        compraBarata.IdDespesaRecorrente.Should().Be(recorrenteBarata.Id);
        compraCara.IdDespesaRecorrente.Should().Be(recorrenteCara.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_UnicaCompraForaDaMargemFoiLigadaAOutraRecorrente_Deve_DeixarSemCandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteSemCompra = cenario.CriarRecorrente(valor: 50m, margem: 20m);
        DespesaRecorrente recorrenteCompra = cenario.CriarRecorrente(valor: 200m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(200m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrenteSemCompra, recorrenteCompra], compra);

        result.Should().Equal(compra);
        DeveFicarAConferir(cenario, recorrenteSemCompra, [recorrenteSemCompra, recorrenteCompra], possuiCompraCandidata: false, compra);
        compra.IdDespesaRecorrente.Should().Be(recorrenteCompra.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraEstornada_Deve_DeixarSemCandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.ComprarEEstornar(100m);

        DeveDeixarSemCandidata(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_LigacaoDesfeita_Deve_DeixarSemCandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.ComprarELigar(100m);
        compra.DesfazerLigacaoRecorrente().Should().Succeed();

        DeveDeixarSemCandidata(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_DespesaAvulsaSemCobranca_Deve_DeixarSemCandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada despesaAvulsa = cenario.Prever(100m);

        DeveDeixarSemCandidata(cenario, despesaAvulsa);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraDeOutroBeneficiario_Deve_DeixarSemCandidata(CenarioLigacaoRecorrente cenario, IdBeneficiario idOutroBeneficiario)
    {
        DespesaAdiada compra = cenario.Comprar(valor: 100m, idOutroBeneficiario);

        DeveDeixarSemCandidata(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraDaDespesaPrevistaPorOutraRecorrente_Deve_DeixarSemCandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteComDespesa = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaRecorrente outraRecorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarPrevista(recorrenteComDespesa);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrenteComDespesa, outraRecorrente], compra);

        result.Should().BeEmpty();
        DeveFicarAConferir(cenario, outraRecorrente, [recorrenteComDespesa, outraRecorrente], possuiCompraCandidata: false, compra);
        compra.IdDespesaRecorrente.Should().Be(recorrenteComDespesa.Id);
        compra.LigacaoRecorrente.Should().BeNull();
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraNoCartaoDeOutroBanco_Deve_DeixarSemCandidata(Cartao cartao, CenarioLigacaoRecorrente cenario)
    {
        DespesaAdiada compra = cenario.ComprarNoCartao(cartao.EmOutroBanco(), valor: 100m);

        DeveDeixarSemCandidata(cenario, compra);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraNoutroFinalDaMesmaFatura_Deve_Ligar(
        Cartao cartao,
        SufixoCartao outroSufixo,
        CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarNoCartao(cartao.OutroFinal(outroSufixo), valor: 100m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().Equal(compra);
        compra.IdDespesaRecorrente.Should().Be(recorrente.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_ValorCobradoDentroDaMargemEPrevistoFora_Deve_Ligar(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.ComprarAvulsa(valorPrevisto: 200m, valorCobrado: 110m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().Equal(compra);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraServeTambemARecorrenteComDespesa_Deve_LigarASemDespesa(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrenteComDespesa = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaRecorrente recorrenteSemDespesa = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada despesaPrevista = cenario.ComprarPrevista(recorrenteComDespesa);
        DespesaAdiada compra = cenario.Comprar(105m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrenteComDespesa, recorrenteSemDespesa], despesaPrevista, compra);

        result.Should().Equal(compra);
        compra.IdDespesaRecorrente.Should().Be(recorrenteSemDespesa.Id);
    }

    [Theory, CreditoAutoData]
    public void LigarCompras_Quando_CompraJaPagaPelaFatura_Deve_LigarMantendoOPagamento(
        CenarioLigacaoRecorrente cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);
        DespesaAdiada compra = cenario.Comprar(100m);
        cenario.PagarFatura(compra, transacoes.DaConta(saida.AVista()));
        Pagamento pagamento = compra.Pagamento;

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], compra);

        result.Should().Equal(compra);
        pagamento.FoiPagoPorTransacao.Should().BeTrue();
        compra.Pagamento.Should().Be(pagamento);
    }

    private static void DeveDeixarSemCandidata(CenarioLigacaoRecorrente cenario, DespesaAdiada despesa)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 20m);

        IReadOnlyList<DespesaAdiada> result = cenario.Ligar([recorrente], despesa);

        result.Should().BeEmpty();
        DeveFicarAConferir(cenario, recorrente, [recorrente], possuiCompraCandidata: false, despesa);
        despesa.IdDespesaRecorrente.Should().BeNull();
    }

    /// <summary>
    /// A situação prova que a fatura do mês conta como importada: sem ela, a despesa também não teria compra candidata.
    /// </summary>
    private static void DeveFicarAConferir(
        CenarioLigacaoRecorrente cenario,
        DespesaRecorrente recorrente,
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        bool possuiCompraCandidata,
        params DespesaAdiada[] despesas)
    {
        DespesaMes despesaMes = cenario
            .Projetar(recorrentes, despesas)
            .Single(despesa => despesa.Despesa.IdDespesaRecorrente == recorrente.Id);

        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        despesaMes.PossuiCompraCandidata.Should().Be(possuiCompraCandidata);
    }
}
