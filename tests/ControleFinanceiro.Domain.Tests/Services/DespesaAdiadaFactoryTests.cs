using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Beneficiarios;
using ControleFinanceiro.Tests.Shared.Cartoes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class DespesaAdiadaFactoryTests
{
    private const string DescricaoCompra = "LOJA DE EXEMPLO";
    private const string CategoriaCompra = "Eletrônicos";
    private static readonly DateOnly _dataCompra = new(2026, 03, 15);

    /// <summary>
    /// O vencimento exato da fatura que traz as compras, num dia que o cartão não pode ter (a faixa vai até o 24), para o
    /// teste distinguir a data exata da fatura do dia de vencimento do cartão.
    /// </summary>
    private static readonly VencimentoFatura _vencimento = (VencimentoFatura)new DateOnly(2026, 04, 25);

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CompraAVistaSemPrevisao_Deve_CriarAdiadaCobradaEPendente(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturaDeTeste fatura,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], novas);

        DespesaAdiada despesa = result.Should().ContainSingle().Subject;
        despesa.IdUsuario.Should().Be(idUsuario);
        despesa.IdBeneficiario.Should().Be(fatura.Beneficiarios.Single().Id);
        despesa.IdCategoria.Should().Be(fatura.Categorias.Single().Id);
        despesa.IdCartao.Should().Be(cartao.Id);
        despesa.IdDespesaRecorrente.Should().BeNull();
        despesa.Descricao.Should().Be((TextoObrigatorio)DescricaoCompra);
        despesa.DataOcorrencia.Should().Be(_dataCompra);
        despesa.MesReferencia.Should().Be(_vencimento.Mes);
        despesa.Cobranca.Should().Be(new Cobranca(novas.Single().Id, (ReaisNaoNegativo)99.90m));
        despesa.Pagamento.EstaPago.Should().BeFalse();
        despesa.Pagamento.ValorProjetado.Should().Be((ReaisNaoNegativo)99.90m);
        despesa.Pagamento.DataProjetada.Should().Be(_vencimento);
    }

    // A regressão da #185: o banco empurrou o fechamento do dia 3 para o dia 6, e a compra do dia 4 veio na fatura que vence
    // no mês dela. Pelo dia de fechamento cadastrado, ela cairia na fatura do mês seguinte.
    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CompraDepoisDoFechamentoCadastrado_Deve_CriarNaFaturaDaImportacao(
        Cartao cartao,
        SufixoCartao outroSufixo,
        FaturaDeTeste fatura,
        LancamentoCartao compra)
    {
        Cartao cartaoFechamentoDia3 = cartao.OutroFinal(outroSufixo, CicloFatura.Criar((DiaVencimentoCartao)10, (DiaFechamentoCartao)3));
        VencimentoFatura vencimentoEmpurrado = (VencimentoFatura)new DateOnly(2026, 03, 13);
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartaoFechamentoDia3, vencimentoEmpurrado, Compra(compra.Identidade, data: new DateOnly(2026, 03, 04)));

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartaoFechamentoDia3.MontarCartoesUsuario(), adiadasDoUsuario: [], vencimentoEmpurrado, novas);

        DespesaAdiada despesa = result.Should().ContainSingle().Subject;
        despesa.MesReferencia.Should().Be((MesReferencia)(03, 2026));
        despesa.Pagamento.DataProjetada.Should().Be(vencimentoEmpurrado);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_TransacaoDeOutraFatura_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        Action act = () => fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], (VencimentoFatura)new DateOnly(2026, 05, 25), novas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesNovas");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CompraParcelada_Deve_NaoCriar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, Compra(compra.Identidade, parcela: (Parcela)(3, 10)));

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], novas);

        result.Should().BeEmpty();
    }

    /// <remarks>O pagamento da fatura e o estorno chegam no cartão como entrada.</remarks>
    [Theory]
    [InlineCompraAutoData(99.90)]
    [InlineCompraAutoData(0)]
    public void CriarDaFatura_Quando_NaoEhSaida_Deve_NaoCriar(decimal valor, Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, Compra(compra.Identidade, valor: valor));

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], novas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_DescricaoNormalizaParaVazio_Deve_NaoCriar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, Compra(compra.Identidade, descricao: "\u0301"));

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], novas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_SemCategoriaDoBanco_Deve_CriarSemCategoria(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, Compra(compra.Identidade, categoria: null));

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], novas);

        result.Should().ContainSingle().Which.IdCategoria.Should().BeNull();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrevisaoNoMesmoCartao_Deve_NaoCriarNemCobrarAPrevisao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);
        DespesaAdiada previsao = fatura.PrevisaoDe(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), [previsao], novas);

        result.Should().BeEmpty();
        previsao.Cobranca.Should().BeNull();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrevisaoEmOutroFinalDaMesmaFatura_Deve_NaoCriar(
        Cartao cartao,
        SufixoCartao outroSufixo,
        FaturaDeTeste fatura,
        LancamentoCartao compra)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(outroFinal), [fatura.PrevisaoDe(outroFinal, compra)], novas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrevisaoEmCartaoDeOutraFatura_Deve_Criar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        Cartao outroBanco = cartao.EmOutroBanco();
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(outroBanco), [fatura.PrevisaoDe(outroBanco, compra)], novas);

        result.Should().ContainSingle();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrevisaoDeOutroBeneficiario_Deve_Criar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, Compra(compra.Identidade, descricao: "OUTRA LOJA"));

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), [fatura.PrevisaoDe(cartao, compra)], novas);

        result.Should().ContainSingle();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrevisaoDeOutroMes_Deve_Criar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);
        MesReferencia mesSeguinte = _vencimento.Mes.Posterior();

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), [fatura.PrevisaoDe(cartao, compra, mesSeguinte)], novas);

        result.Should().ContainSingle();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_PrevisaoJaCobrada_Deve_Criar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra, LancamentoCartao outraCompra)
    {
        DespesaAdiada jaCobrada = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], fatura.Importar(cartao, compra)).Single();
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, outraCompra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), [jaCobrada], novas);

        result.Should().ContainSingle();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_DuasComprasEUmaPrevisao_Deve_CriarSoADaSegunda(
        Cartao cartao,
        FaturaDeTeste fatura,
        LancamentoCartao compra,
        LancamentoCartao outraCompra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra, outraCompra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), [fatura.PrevisaoDe(cartao, compra)], novas);

        result.Should().ContainSingle().Which.Cobranca!.IdTransacao.Should().Be(novas[1].Id);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_DuasComprasEmFinaisDaMesmaFaturaEUmaPrevisao_Deve_CriarUma(
        Cartao cartao,
        SufixoCartao outroSufixo,
        FaturaDeTeste fatura,
        LancamentoCartao compra,
        LancamentoCartao outraCompra)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra)
            .Concat(fatura.Importar(outroFinal, outraCompra))
            .ToArray();

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(outroFinal), [fatura.PrevisaoDe(cartao, compra)], novas);

        result.Should().ContainSingle().Which.IdCartao.Should().Be(outroFinal.Id);
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_DuasComprasEDuasPrevisoes_Deve_NaoCriar(
        Cartao cartao,
        FaturaDeTeste fatura,
        LancamentoCartao compra,
        LancamentoCartao outraCompra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra, outraCompra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadas(
            cartao.MontarCartoesUsuario(),
            [fatura.PrevisaoDe(cartao, compra), fatura.PrevisaoDe(cartao, outraCompra)],
            novas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CartaoDaCompraForaDaLista_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        Action act = () => fatura.CriarAdiadas(new CartoesUsuario(cartao.IdUsuario, cartoes: []), adiadasDoUsuario: [], novas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("id");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_BeneficiarioSemAlias_Deve_NaoCriar(IdUsuario idUsuario, Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = DespesaAdiadaFactory.CriarDaFatura(
            idUsuario,
            new BeneficiariosUsuario(idUsuario, beneficiarios: []),
            fatura.Categorias,
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            _vencimento,
            novas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CategoriaSemAlias_Deve_CriarSemCategoria(IdUsuario idUsuario, Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = DespesaAdiadaFactory.CriarDaFatura(
            idUsuario,
            fatura.Beneficiarios,
            new CategoriasUsuario(idUsuario, categorias: []),
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            _vencimento,
            novas);

        result.Should().ContainSingle().Which.IdCategoria.Should().BeNull();
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        Action act = () => DespesaAdiadaFactory.CriarDaFatura(
            cartao.IdUsuario,
            BeneficiariosResolvidos.Dos(IdUsuario.FromNewVersion7Guid(), [compra]),
            fatura.Categorias,
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            _vencimento,
            novas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiariosUsuario");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        Action act = () => DespesaAdiadaFactory.CriarDaFatura(
            cartao.IdUsuario,
            fatura.Beneficiarios,
            CategoriasResolvidas.Dos(IdUsuario.FromNewVersion7Guid(), [compra]),
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            _vencimento,
            novas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("categoriasUsuario");
    }

    // O cartão e a despesa vêm antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void CriarDaFatura_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(
        Cartao deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        FaturaDeTeste fatura)
    {
        deOutroUsuario.IdUsuario.Should().NotBe(idUsuario);

        Action act = () => fatura.CriarAdiadas(deOutroUsuario.MontarCartoesUsuario(), adiadasDoUsuario: [], transacoesNovas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesDoUsuario");
    }

    [Theory, DomainAutoData]
    public void CriarDaFatura_Quando_AdiadaDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        FaturaDeTeste fatura)
    {
        deOutroUsuario.IdUsuario.Should().NotBe(idUsuario);

        Action act = () => fatura.CriarAdiadas(new CartoesUsuario(idUsuario, cartoes: []), [deOutroUsuario], transacoesNovas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("adiadasDoUsuario");
    }

    [Theory, CompraAutoData]
    public void CriarDaFatura_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> novas = fatura.Importar(cartao, compra);

        IdUsuario idUsuario = IdUsuario.FromNewVersion7Guid();


        Action act = () => DespesaAdiadaFactory.CriarDaFatura(
            idUsuario,
            new BeneficiariosUsuario(idUsuario, beneficiarios: []),
            new CategoriasUsuario(idUsuario, categorias: []),
            cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []),
            adiadasDoUsuario: [],
            _vencimento,
            novas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesNovas");
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_CompraAVistaSemCobranca_Deve_CriarAdiadaNoVencimentoDaImportacao(
        IdUsuario idUsuario,
        Cartao cartao,
        FaturaDeTeste fatura,
        LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadasDoAlias(compra, cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], saidas);

        DespesaAdiada despesa = result.Should().ContainSingle().Subject;
        despesa.IdUsuario.Should().Be(idUsuario);
        despesa.IdBeneficiario.Should().Be(fatura.BeneficiarioDe(compra).Id);
        despesa.IdCategoria.Should().Be(fatura.Categorias.Single().Id);
        despesa.IdCartao.Should().Be(cartao.Id);
        despesa.Cobranca.Should().Be(new Cobranca(saidas.Single().Id, (ReaisNaoNegativo)99.90m));
        despesa.Pagamento.EstaPago.Should().BeFalse();
        despesa.Pagamento.DataProjetada.Should().Be(_vencimento);
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_ComprasEmDuasFaturas_Deve_CriarCadaUmaNoVencimentoDaSua(
        Cartao cartao,
        FaturaDeTeste fatura,
        LancamentoCartao compra,
        LancamentoCartao outraCompra)
    {
        VencimentoFatura vencimentoSeguinte = (VencimentoFatura)_vencimento.Value.AddMonths(1);
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra)
            .Concat(fatura.Importar(cartao, vencimentoSeguinte, outraCompra))
            .ToArray();

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadasDoAlias(compra, cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], saidas);

        result.Select(d => d.Pagamento.DataProjetada).Should().Equal(_vencimento, vencimentoSeguinte);
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_ComprasDeDoisAliases_Deve_CriarApenasADoAlias(
        Cartao cartao,
        FaturaDeTeste fatura,
        LancamentoCartao compra,
        LancamentoCartao outraCompra)
    {
        LancamentoCartao compraOutroAlias = Compra(outraCompra.Identidade, descricao: "OUTRA LOJA");
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra, compraOutroAlias);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadasDoAlias(compra, cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], saidas);

        result.Should().ContainSingle().Which.Cobranca!.IdTransacao.Should().Be(saidas[0].Id);
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_CompraJaCobrada_Deve_NaoCriar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);
        DespesaAdiada jaCobrada = fatura.CriarAdiadas(cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], saidas).Single();

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadasDoAlias(compra, cartao.MontarCartoesUsuario(), [jaCobrada], saidas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_PrevisaoDoBeneficiario_Deve_NaoCriarNemCobrarAPrevisao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);
        DespesaAdiada previsao = fatura.PrevisaoDe(cartao, compra);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadasDoAlias(compra, cartao.MontarCartoesUsuario(), [previsao], saidas);

        result.Should().BeEmpty();
        previsao.Cobranca.Should().BeNull();
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_CompraParcelada_Deve_NaoCriar(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        LancamentoCartao parcelada = Compra(compra.Identidade, parcela: (Parcela)(3, 10));
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, parcelada);

        IReadOnlyList<DespesaAdiada> result = fatura.CriarAdiadasDoAlias(parcelada, cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], saidas);

        result.Should().BeEmpty();
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_CategoriaSemAlias_Deve_CriarSemCategoria(IdUsuario idUsuario, Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);
        Beneficiario beneficiario = fatura.BeneficiarioDe(compra);

        IReadOnlyList<DespesaAdiada> result = DespesaAdiadaFactory.CriarDoAlias(
            idUsuario,
            beneficiario,
            compra.AliasTextoBeneficiario!,
            new CategoriasUsuario(idUsuario, categorias: []),
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            fatura.Importacoes,
            saidas);

        result.Should().ContainSingle().Which.IdCategoria.Should().BeNull();
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_BeneficiarioSemOAlias_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);

        Action act = () => fatura.CriarAdiadasDoAlias(compra, (Alias)"OUTRA LOJA", cartao.MontarCartoesUsuario(), adiadasDoUsuario: [], saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("alias");
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_ImportacaoForaDaLista_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);

        Action act = () => DespesaAdiadaFactory.CriarDoAlias(
            idUsuario,
            fatura.BeneficiarioDe(compra),
            compra.AliasTextoBeneficiario!,
            fatura.Categorias,
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            importacoesFatura: [],
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFatura");
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_BeneficiarioDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);
        Beneficiario beneficiarioOutroUsuario = BeneficiariosResolvidos.Dos(IdUsuario.FromNewVersion7Guid(), [compra]).Single();

        Action act = () => DespesaAdiadaFactory.CriarDoAlias(
            cartao.IdUsuario,
            beneficiarioOutroUsuario,
            compra.AliasTextoBeneficiario!,
            fatura.Categorias,
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            fatura.Importacoes,
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("beneficiario");
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_CategoriaDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);

        Action act = () => DespesaAdiadaFactory.CriarDoAlias(
            cartao.IdUsuario,
            fatura.BeneficiarioDe(compra),
            compra.AliasTextoBeneficiario!,
            CategoriasResolvidas.Dos(IdUsuario.FromNewVersion7Guid(), [compra]),
            cartao.MontarCartoesUsuario(),
            adiadasDoUsuario: [],
            fatura.Importacoes,
            saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("categoriasUsuario");
    }

    [Theory, CompraAutoData]
    public void CriarDoAlias_Quando_CartoesDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, FaturaDeTeste fatura, LancamentoCartao compra)
    {
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);
        CartoesUsuario cartoesOutroUsuario = new(IdUsuario.FromNewVersion7Guid(), cartoes: []);

        Action act = () => fatura.CriarAdiadasDoAlias(compra, cartoesOutroUsuario, adiadasDoUsuario: [], saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesDoUsuario");
    }

    // A despesa vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void CriarDoAlias_Quando_AdiadaDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada adiadaOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        FaturaDeTeste fatura,
        IdentidadeLancamento identidade)
    {
        adiadaOutroUsuario.IdUsuario.Should().NotBe(idUsuario);
        LancamentoCartao compra = Compra(identidade);
        IReadOnlyList<TransacaoCartao> saidas = fatura.Importar(cartao, compra);

        Action act = () => fatura.CriarAdiadasDoAlias(compra, cartao.MontarCartoesUsuario(), [adiadaOutroUsuario], saidas);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("adiadasDoUsuario");
    }

    /// <param name="parcela">Nula na compra à vista.</param>
    private static LancamentoCartao Compra(
        IdentidadeLancamento identidade,
        Parcela? parcela = null,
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
            textoContraparte: null,
            parcela,
            categoria,
            identidade);
    }

    /// <summary>
    /// A fatura importada no teste, com as adiadas e as previsões criadas com os mesmos beneficiários e categorias das
    /// compras.
    /// </summary>
    public sealed class FaturaDeTeste : FaturasImportadasDeTeste
    {
        public FaturaDeTeste(IdUsuario idUsuario, Periodo periodo, DateTimeOffset importadaEm)
            : base(idUsuario, periodo, importadaEm)
        {
        }

        /// <summary>As compras importadas numa fatura que vence em <see cref="_vencimento"/>.</summary>
        public IReadOnlyList<TransacaoCartao> Importar(Cartao cartao, params LancamentoCartao[] compras) => Importar(cartao, _vencimento, compras);

        /// <summary>As adiadas da fatura que vence em <see cref="_vencimento"/>.</summary>
        public IReadOnlyList<DespesaAdiada> CriarAdiadas(
            CartoesUsuario cartoesDoUsuario,
            IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
            IReadOnlyList<TransacaoCartao> transacoesNovas)
        {
            return CriarAdiadas(cartoesDoUsuario, adiadasDoUsuario, _vencimento, transacoesNovas);
        }

        public IReadOnlyList<DespesaAdiada> CriarAdiadas(
            CartoesUsuario cartoesDoUsuario,
            IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
            VencimentoFatura vencimento,
            IReadOnlyList<TransacaoCartao> transacoesNovas)
        {
            return DespesaAdiadaFactory.CriarDaFatura(
                IdUsuario,
                Beneficiarios,
                Categorias,
                cartoesDoUsuario,
                adiadasDoUsuario,
                vencimento,
                transacoesNovas);
        }

        /// <summary>As adiadas do alias da <paramref name="compra"/>, com o beneficiário que o tem.</summary>
        public IReadOnlyList<DespesaAdiada> CriarAdiadasDoAlias(
            LancamentoCartao compra,
            CartoesUsuario cartoesDoUsuario,
            IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
            IEnumerable<TransacaoCartao> saidasAlias)
        {
            return CriarAdiadasDoAlias(compra, compra.AliasTextoBeneficiario!, cartoesDoUsuario, adiadasDoUsuario, saidasAlias);
        }

        /// <summary>As adiadas do <paramref name="alias"/>, com o beneficiário da <paramref name="compra"/>.</summary>
        public IReadOnlyList<DespesaAdiada> CriarAdiadasDoAlias(
            LancamentoCartao compra,
            Alias alias,
            CartoesUsuario cartoesDoUsuario,
            IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
            IEnumerable<TransacaoCartao> saidasAlias)
        {
            return DespesaAdiadaFactory.CriarDoAlias(
                IdUsuario,
                BeneficiarioDe(compra),
                alias,
                Categorias,
                cartoesDoUsuario,
                adiadasDoUsuario,
                Importacoes,
                saidasAlias);
        }

        /// <summary>A adiada que prevê a compra no cartão, na fatura que vence em <see cref="_vencimento"/>.</summary>
        public DespesaAdiada PrevisaoDe(Cartao cartao, LancamentoCartao compra) => PrevisaoDe(cartao, compra, _vencimento.Mes);

        /// <summary>A adiada que prevê a compra no cartão: mesmo beneficiário, no mês de vencimento pedido, sem cobrança.</summary>
        public DespesaAdiada PrevisaoDe(Cartao cartao, LancamentoCartao compra, MesReferencia mesVencimento)
        {
            Resolver([compra]);

            return DespesaAdiada.Criar(
                IdUsuario,
                BeneficiarioDe(compra).Id,
                compra.Descricao,
                idCategoria: null,
                compra.Data,
                compra.ValorAbsoluto,
                cartao.Id,
                cartao.ObterVencimentoNoMes(mesVencimento));
        }
    }

    /// <summary>Tudo sai do mesmo usuário, e o <see cref="Lancamento"/> do teste é a compra à vista padrão.</summary>
    private sealed class CompraAutoDataAttribute : DomainAutoDataAttribute
    {
        public CompraAutoDataAttribute()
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
