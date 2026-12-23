using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class DespesaParceladaFactoryTests
{
    private const string DescricaoCompra = "LOJA DE EXEMPLO";
    private const string CategoriaCompra = "Eletrônicos";
    private const string TextoQueNormalizaParaVazio = "́";
    private const string OutroTextoCompra = "LOJA DE EXEMPLO FILIAL CENTRO";
    private static readonly DateOnly _dataCompra = new(2026, 03, 15);

    /// <summary>
    /// O vencimento exato da fatura que traz a parcela 3 da compra, num dia que o cartão não pode ter (a faixa vai até o
    /// 24), para o teste distinguir a data exata da fatura do dia de vencimento do cartão.
    /// </summary>
    private static readonly VencimentoFatura _vencimento = (VencimentoFatura)new DateOnly(2026, 05, 25);

    /// <summary>Os beneficiários que o teste já resolveu, para a compra vista de novo cair no mesmo.</summary>
    private readonly List<Beneficiario> _beneficiarios = [];

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CompraSemDespesa_Deve_CriarADespesaDoCartao([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<Beneficiario> beneficiarios = BeneficiariosResolvidos.Dos(idUsuario, [compra]);
        IReadOnlyList<CategoriaDespesa> categorias = CategoriasResolvidas.Dos(idUsuario, [compra]);

        IReadOnlyList<DespesaParcelada> result = DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            beneficiarios,
            categorias,
            cartao,
            cartao.FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        DespesaParcelada despesa = result.Should().ContainSingle().Subject;
        MesReferencia mesPrimeiraParcela = (MesReferencia)(03, 2026);
        despesa.IdUsuario.Should().Be(idUsuario);
        despesa.IdBeneficiario.Should().Be(beneficiarios.Single().Id);
        despesa.IdCategoria.Should().Be(categorias.Single().Id);
        despesa.IdCartao.Should().Be(cartao.Id);
        despesa.Descricao.Should().Be((TextoObrigatorio)DescricaoCompra);
        despesa.DataOcorrencia.Should().Be(_dataCompra);
        despesa.Parcelas.Should().HaveCount(10);
        despesa.Parcelas[0].MesReferencia.Should().Be(mesPrimeiraParcela);
        despesa.Parcelas[0].Pagamento.DataProjetada.Should().Be(mesPrimeiraParcela.NoDia(cartao.CicloFatura.DiaVencimento).Value);
        despesa.Parcelas[2].Pagamento.DataProjetada.Should().Be(_vencimento);
        despesa.Parcelas.Should().OnlyContain(p => p.Pagamento.ValorProjetado == (ReaisPositivo)99.90m);
        despesa.Parcelas.Count(p => p.Pagamento.EstaPago).Should().Be(2);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CompraAVista_Deve_NaoCriar([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            parceladas: [],
            Compra(compra.Identidade, numero: null));

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineCompraAutoData(99.90)]
    [InlineCompraAutoData(0)]
    public void CriarDaFatura_Quando_NaoEhSaida_Deve_NaoCriar(decimal valor, [Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            parceladas: [],
            Compra(compra.Identidade, valor: valor));

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_DescricaoNormalizaParaVazio_Deve_NaoCriar([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            parceladas: [],
            Compra(compra.Identidade, descricao: TextoQueNormalizaParaVazio));

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineCompraAutoData(null)]
    [InlineCompraAutoData(TextoQueNormalizaParaVazio)]
    public void CriarDaFatura_Quando_SemCategoriaDoBanco_Deve_CriarSemCategoria(string? categoriaBanco, [Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            parceladas: [],
            Compra(compra.Identidade, categoria: categoriaBanco));

        result.Should().ContainSingle().Which.IdCategoria.Should().BeNull();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CompraJaTemDespesa_Deve_NaoCriarNemAlterar([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, numero: 4, valor: -120m));

        result.Should().BeEmpty();
        existente.Parcelas.Count(p => p.Pagamento.EstaPago).Should().Be(2);
        existente.Parcelas.Should().OnlyContain(p => p.Pagamento.ValorProjetado == (ReaisPositivo)99.90m);
    }

    [Theory]
    [InlineCompraAutoData("loja de exemplo")]
    [InlineCompraAutoData("LÓJA DE EXEMPLO")]
    [InlineCompraAutoData("  LOJA   DE  EXEMPLO ")]
    public void CriarDaFatura_Quando_DescricaoDifereNaForma_Deve_ReconhecerAMesmaCompra(
        string descricao,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, descricao: descricao));

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_OutroTextoDoMesmoBeneficiario_Deve_NaoCriar([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();
        BeneficiariosResolvidos.AtribuirAlias(_beneficiarios, _beneficiarios.Single(), OutroTextoCompra);

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, numero: 4, descricao: OutroTextoCompra));

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_OutroBeneficiarioNoMesmoDia_Deve_CriarOutraDespesa([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, descricao: OutroTextoCompra));

        result.Should().ContainSingle().Which.IdBeneficiario.Should().NotBe(existente.IdBeneficiario);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_GemeasDeTextosDoMesmoBeneficiario_Deve_CriarUmaPorCompra([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        _beneficiarios.AddRange(BeneficiariosResolvidos.Dos(idUsuario, [compra]));
        BeneficiariosResolvidos.AtribuirAlias(_beneficiarios, _beneficiarios.Single(), OutroTextoCompra);

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            parceladas: [],
            compra,
            Compra(compra.Identidade, descricao: OutroTextoCompra));

        result.Should().HaveCount(2).And.OnlyContain(d => d.IdBeneficiario == _beneficiarios.Single().Id);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_OutroTotal_Deve_CriarOutraDespesa([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, total: 12));

        result.Should().ContainSingle();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_OutraData_Deve_CriarOutraDespesa([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, data: _dataCompra.AddDays(1)));

        result.Should().ContainSingle();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_OutroCartao_Deve_CriarOutraDespesa([Frozen] IdUsuario idUsuario, Cartao cartao, Cartao outroCartao, LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, outroCartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(idUsuario, cartao, [existente], compra);

        result.Should().ContainSingle();
    }

    [Theory]
    [InlineCompraAutoData(0, 2)]
    [InlineCompraAutoData(1, 1)]
    [InlineCompraAutoData(2, 0)]
    public void CriarDaFatura_Quando_ComprasGemeas_Deve_CriarSoAsQueFaltam(
        int quantidadeExistentes,
        int quantidadeEsperada,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        LancamentoCartao compra)
    {
        DespesaParcelada[] existentes = CriarDaFatura(idUsuario, cartao, parceladas: [], compra, compra)
            .Take(quantidadeExistentes)
            .ToArray();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(idUsuario, cartao, existentes, compra, compra);

        result.Should().HaveCount(quantidadeEsperada);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrimeiraGemeaJaTemDespesa_Deve_CriarADeOutroValor(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        LancamentoCartao compra)
    {
        LancamentoCartao outraGemea = Compra(compra.Identidade, valor: -120m);
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(idUsuario, cartao, [existente], compra, outraGemea);

        result.Should()
            .ContainSingle()
            .Which.Parcelas.Should().OnlyContain(p => p.ValorProjetado == outraGemea.ValorAbsoluto);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_SegundaGemeaJaTemDespesa_Deve_CriarADeOutroValor(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        LancamentoCartao compra)
    {
        LancamentoCartao outraGemea = Compra(compra.Identidade, valor: -120m);
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], outraGemea).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(idUsuario, cartao, [existente], compra, outraGemea);

        result.Should()
            .ContainSingle()
            .Which.Parcelas.Should().OnlyContain(p => p.ValorProjetado == compra.ValorAbsoluto);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_EmpateEntreNumeros_Deve_UsarOMenor([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            parceladas: [],
            Compra(compra.Identidade, numero: 4),
            Compra(compra.Identidade, numero: 3));

        result.Should().ContainSingle().Which.Parcelas.Count(p => p.Pagamento.EstaPago).Should().Be(2);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_DuasParcelasDaCompraQueJaTemDespesa_Deve_NaoCriar(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        LancamentoCartao compra)
    {
        DespesaParcelada existente = CriarDaFatura(idUsuario, cartao, parceladas: [], compra).Single();

        IReadOnlyList<DespesaParcelada> result = CriarDaFatura(
            idUsuario,
            cartao,
            [existente],
            Compra(compra.Identidade, numero: 4),
            Compra(compra.Identidade, numero: 3));

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        Action act = () => CriarDaFatura(idUsuario, cartao, parceladas: [], compra);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartao");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IdUsuario outroUsuario = IdUsuario.FromNewVersion7Guid();
        Action act = () => DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            BeneficiariosResolvidos.Dos(outroUsuario, [compra]),
            CategoriasResolvidas.Dos(idUsuario, [compra]),
            cartao,
            cartao.FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiariosDoUsuario");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecao([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IdUsuario outroUsuario = IdUsuario.FromNewVersion7Guid();
        Action act = () => DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            BeneficiariosResolvidos.Dos(idUsuario, [compra]),
            CategoriasResolvidas.Dos(outroUsuario, [compra]),
            cartao,
            cartao.FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("categoriasDoUsuario");
    }

    // A despesa vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_ParceladaDeOutroUsuario_Deve_LancarExcecao(
        DespesaParcelada deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        LancamentoCartao compra)
    {
        Action act = () => CriarDaFatura(idUsuario, cartao, [deOutroUsuario], compra);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("parceladasDoUsuario");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_BeneficiarioSemAlias_Deve_NaoCriar([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            beneficiariosDoUsuario: [],
            CategoriasResolvidas.Dos(idUsuario, [compra]),
            cartao,
            cartao.FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CategoriaSemAlias_Deve_CriarSemCategoria([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        IReadOnlyList<DespesaParcelada> result = DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            BeneficiariosResolvidos.Dos(idUsuario, [compra]),
            categoriasDoUsuario: [],
            cartao,
            cartao.FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        result.Should().ContainSingle().Which.IdCategoria.Should().BeNull();
    }

    /// <summary>A fatura com os lançamentos, cujos textos ainda sem beneficiário ganham um.</summary>
    private IReadOnlyList<DespesaParcelada> CriarDaFatura(
        IdUsuario idUsuario,
        Cartao cartao,
        IReadOnlyCollection<DespesaParcelada> parceladas,
        params LancamentoCartao[] lancamentos)
    {
        _beneficiarios.AddRange(BeneficiariosResolvidos.Novos(idUsuario, _beneficiarios, lancamentos));

        return DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            _beneficiarios,
            CategoriasResolvidas.Dos(idUsuario, lancamentos),
            cartao,
            cartao.FaturaCom(_vencimento, lancamentos),
            parceladas);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_FaturaDeOutroBanco_Deve_LancarExcecao([Frozen] IdUsuario idUsuario, Cartao cartao, LancamentoCartao compra)
    {
        Action act = () => DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            BeneficiariosResolvidos.Dos(idUsuario, [compra]),
            CategoriasResolvidas.Dos(idUsuario, [compra]),
            cartao,
            cartao.EmOutroBanco().FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("fatura");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_FaturaSemOFinalDoCartao_Deve_LancarExcecao(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        SufixoCartao outroSufixo,
        LancamentoCartao compra)
    {
        Action act = () => DespesaParceladaFactory.CriarDaFatura(
            idUsuario,
            BeneficiariosResolvidos.Dos(idUsuario, [compra]),
            CategoriasResolvidas.Dos(idUsuario, [compra]),
            cartao,
            cartao.OutroFinal(outroSufixo).FaturaCom(_vencimento, compra),
            parceladasDoUsuario: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("fatura");
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_ParcelaSemDespesa_Deve_CriarNoVencimentoDaImportacao(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra);

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, compra, cartao, parceladas: [], saidas);

        DespesaParcelada despesa = result.Should().ContainSingle().Subject;
        MesReferencia mesPrimeiraParcela = (MesReferencia)(03, 2026);
        despesa.IdUsuario.Should().Be(idUsuario);
        despesa.IdBeneficiario.Should().Be(faturas.BeneficiarioDe(compra).Id);
        despesa.IdCategoria.Should().Be(faturas.Categorias.Single().Id);
        despesa.IdCartao.Should().Be(cartao.Id);
        despesa.Descricao.Should().Be((TextoObrigatorio)DescricaoCompra);
        despesa.Parcelas.Should().HaveCount(10);
        despesa.Parcelas[0].Pagamento.DataProjetada.Should().Be(mesPrimeiraParcela.NoDia(cartao.CicloFatura.DiaVencimento).Value);
        despesa.Parcelas[2].Pagamento.DataProjetada.Should().Be(_vencimento);
        despesa.Parcelas.Count(p => p.Pagamento.EstaPago).Should().Be(2);
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_CompraEmDuasFaturas_Deve_CriarDaMaisAntiga(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra,
        LancamentoCartao parcelaSeguinte)
    {
        VencimentoFatura vencimentoSeguinte = (VencimentoFatura)_vencimento.Value.AddMonths(1);
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, vencimentoSeguinte, Compra(parcelaSeguinte.Identidade, numero: 4))
            .Concat(faturas.Importar(cartao, _vencimento, compra))
            .ToArray();

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, compra, cartao, parceladas: [], saidas);

        DespesaParcelada despesa = result.Should().ContainSingle().Subject;
        despesa.Parcelas[2].Pagamento.DataProjetada.Should().Be(_vencimento);
        despesa.Parcelas.Count(p => p.Pagamento.EstaPago).Should().Be(2);
    }

    // A compra vista pela primeira vez na fatura seguinte, antes de o alias ser tratado, já ganhou a despesa dela.
    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_DespesaCriadaDeParcelaPosterior_Deve_NaoCriar(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra,
        LancamentoCartao parcelaSeguinte)
    {
        VencimentoFatura vencimentoSeguinte = (VencimentoFatura)_vencimento.Value.AddMonths(1);
        IReadOnlyList<TransacaoCartao> saidasSeguinte = faturas.Importar(cartao, vencimentoSeguinte, Compra(parcelaSeguinte.Identidade, numero: 4));
        DespesaParcelada existente = CriarDoAlias(faturas, compra, cartao, parceladas: [], saidasSeguinte).Single();
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra).Concat(saidasSeguinte).ToArray();

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, compra, cartao, [existente], saidas);

        result.Should().BeEmpty();
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_DespesaDeOutroAliasDoBeneficiario_Deve_NaoCriar(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra,
        LancamentoCartao parcelaSeguinte)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra);
        DespesaParcelada existente = CriarDoAlias(faturas, compra, cartao, parceladas: [], saidas).Single();
        BeneficiariosResolvidos.AtribuirAlias(faturas.Beneficiarios, faturas.BeneficiarioDe(compra), OutroTextoCompra);
        LancamentoCartao parcelaOutroTexto = Compra(parcelaSeguinte.Identidade, numero: 4, descricao: OutroTextoCompra);
        VencimentoFatura vencimentoSeguinte = (VencimentoFatura)_vencimento.Value.AddMonths(1);
        IReadOnlyList<TransacaoCartao> saidasOutroTexto = faturas.Importar(cartao, vencimentoSeguinte, parcelaOutroTexto);

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, parcelaOutroTexto, cartao, [existente], saidasOutroTexto);

        result.Should().BeEmpty();
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_ComprasGemeas_Deve_CriarUmaPorCompra(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra,
        LancamentoCartao gemea)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra, gemea);

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, compra, cartao, parceladas: [], saidas);

        result.Should().HaveCount(2);
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_ComprasDeDoisAliases_Deve_CriarApenasADoAlias(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra,
        LancamentoCartao outraCompra)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra, Compra(outraCompra.Identidade, descricao: "OUTRA LOJA"));

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, compra, cartao, parceladas: [], saidas);

        result.Should().ContainSingle().Which.Descricao.Should().Be((TextoObrigatorio)DescricaoCompra);
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_CompraAVista_Deve_NaoCriar(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra)
    {
        LancamentoCartao compraAVista = Compra(compra.Identidade, numero: null);
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compraAVista);

        IReadOnlyList<DespesaParcelada> result = CriarDoAlias(faturas, compraAVista, cartao, parceladas: [], saidas);

        result.Should().BeEmpty();
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_BeneficiarioSemOAlias_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra);

        Action act = () => DespesaParceladaFactory.CriarDoAlias(
            idUsuario,
            faturas.BeneficiarioDe(compra),
            (Alias)"OUTRA LOJA",
            faturas.Categorias,
            cartao.MontarCartoesUsuario(),
            parceladasDoUsuario: [],
            faturas.Importacoes,
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("alias");
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_ImportacaoForaDaLista_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra);

        Action act = () => DespesaParceladaFactory.CriarDoAlias(
            idUsuario,
            faturas.BeneficiarioDe(compra),
            compra.AliasTextoBeneficiario!,
            faturas.Categorias,
            cartao.MontarCartoesUsuario(),
            parceladasDoUsuario: [],
            importacoesFatura: [],
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFatura");
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_CartaoForaDaLista_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra);

        Action act = () => DespesaParceladaFactory.CriarDoAlias(
            idUsuario,
            faturas.BeneficiarioDe(compra),
            compra.AliasTextoBeneficiario!,
            faturas.Categorias,
            cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []),
            parceladasDoUsuario: [],
            faturas.Importacoes,
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesDoUsuario");
    }

    [Theory, CompraFaturasImportadasAutoData]
    public void CriarDoAlias_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = faturas.Importar(cartao, _vencimento, compra);
        Beneficiario beneficiarioOutroUsuario = BeneficiariosResolvidos.Dos(IdUsuario.FromNewVersion7Guid(), [compra]).Single();

        Action act = () => DespesaParceladaFactory.CriarDoAlias(
            idUsuario,
            beneficiarioOutroUsuario,
            compra.AliasTextoBeneficiario!,
            faturas.Categorias,
            cartao.MontarCartoesUsuario(),
            parceladasDoUsuario: [],
            faturas.Importacoes,
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiario");
    }

    private static IReadOnlyList<DespesaParcelada> CriarDoAlias(
        FaturasImportadasDeTeste faturas,
        LancamentoCartao compra,
        Cartao cartao,
        IReadOnlyCollection<DespesaParcelada> parceladas,
        IEnumerable<TransacaoCartao> saidasAlias)
    {
        return DespesaParceladaFactory.CriarDoAlias(
            cartao.IdUsuario,
            faturas.BeneficiarioDe(compra),
            compra.AliasTextoBeneficiario!,
            faturas.Categorias,
            cartao.MontarCartoesUsuario(),
            parceladas,
            faturas.Importacoes,
            saidasAlias);
    }

    /// <param name="numero">Nulo na compra à vista.</param>
    private static LancamentoCartao Compra(
        IdentidadeLancamento identidade,
        int? numero = 3,
        int total = 10,
        decimal valor = -99.90m,
        DateOnly? data = null,
        string descricao = DescricaoCompra,
        string? categoria = CategoriaCompra)
    {
        return LancamentoCartao.Criar(
            data ?? _dataCompra,
            hora: null,
            valor,
            (TextoObrigatorio)descricao,
            contraparte: null,
            numero is int n ? (Parcela)(n, total) : null,
            categoria,
            identidade);
    }

    /// <summary>Entrega a compra parcelada padrão no parâmetro <see cref="Lancamento"/> do teste.</summary>
    private sealed class CompraAutoDataAttribute : DomainAutoDataAttribute
    {
        public CompraAutoDataAttribute()
            : base(fixture => fixture.Register((IdentidadeLancamento identidade) => Compra(identidade)))
        {
        }
    }

    /// <summary>Como o <see cref="CompraAutoDataAttribute"/>, com tudo do mesmo usuário, o das faturas importadas.</summary>
    private sealed class CompraFaturasImportadasAutoDataAttribute : DomainAutoDataAttribute
    {
        public CompraFaturasImportadasAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Register((IdentidadeLancamento identidade) => Compra(identidade));
            })
        {
        }
    }

    private sealed class InlineCompraAutoDataAttribute : InlineAutoDataAttribute
    {
        public InlineCompraAutoDataAttribute(params object?[]? values)
            : base(new CompraAutoDataAttribute(), values)
        {
        }
    }
}
