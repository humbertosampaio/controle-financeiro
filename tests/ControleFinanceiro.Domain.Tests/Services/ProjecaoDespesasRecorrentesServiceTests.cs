using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using SaidaConta = ControleFinanceiro.Domain.Tests.PagamentosFatura.PagamentosFaturasTests.SaidaConta;
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ProjecaoDespesasRecorrentesServiceTests
{
    [Theory, PixAutoData]
    public void ProjetarMes_Quando_MesAnteriorAoInicio_Deve_NaoProjetarNada([Frozen] MesInicioRecorrente mesInicio, DespesaRecorrente recorrente)
    {
        ProjetarSemCartao([recorrente], mesInicio.Value.Anterior()).Should().BeEmpty();
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_MesDoInicio_Deve_ProjetarAPrevista([Frozen] MesInicioRecorrente mesInicio, DespesaRecorrente recorrente)
    {
        DeveTerApenasAPrevista(ProjetarSemCartao([recorrente], mesInicio), recorrente, mesInicio);
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_FuturoDistante_Deve_ProjetarAPrevista([Frozen] MesInicioRecorrente mesInicio, DespesaRecorrente recorrente)
    {
        MesReferencia cinquentaAnosDepois = mesInicio.Value.Posterior(meses: 50 * 12);

        DeveTerApenasAPrevista(ProjetarSemCartao([recorrente], cinquentaAnosDepois), recorrente, cinquentaAnosDepois);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_CreditoSemFaturaImportada_Deve_ProjetarAPrevistaNoCartao(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes)
    {
        DespesasMes despesas = Projetar(cartao, [recorrente], gravadasMes: [], importacoes: [], mes);

        DeveTerApenasAPrevista(despesas, recorrente, mes);
        despesas.Single().Despesa.Should().BeOfType<DespesaAdiada>().Which.IdCartao.Should().Be(cartao.Id);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_CicloDoCartaoMuda_Deve_MudarOVencimentoEManterOId(
        Cartao cartao,
        DespesaRecorrente recorrente,
        CicloFatura outroCiclo,
        MesReferencia mes)
    {
        CartoesUsuario cartoes = cartao.MontarCartoesUsuario();
        Despesa antes = Projetar(cartao, [recorrente], gravadasMes: [], importacoes: [], mes).Single().Despesa;

        cartoes.AlterarCicloFatura(cartao, outroCiclo);
        Despesa depois = Projetar(cartao, [recorrente], gravadasMes: [], importacoes: [], mes).Single().Despesa;

        depois.Id.Should().Be(antes.Id);
        depois.Should().BeOfType<DespesaAdiada>()
            .Which.Pagamento.DataProjetada.Should().Be(outroCiclo.ObterVencimentoNoMes(mes));
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_ProjetadoDeNovo_Deve_DarOutraInstanciaDaMesmaDespesa(DespesaRecorrente recorrente, MesReferencia mes)
    {
        Despesa primeira = ProjetarSemCartao([recorrente], mes).Single().Despesa;
        Despesa segunda = ProjetarSemCartao([recorrente], mes).Single().Despesa;

        segunda.Should().NotBeSameAs(primeira).And.Be(primeira);
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_RecorrenteJaTemDespesaGravada_Deve_FicarSoComAGravada(DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesaSimples gravada = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        DespesaMes despesaMes = ProjetarSemCartao([recorrente], mes, gravada).Should().ContainSingle().Subject;

        despesaMes.Should().BeOfType<DespesaMesGravada>();
        despesaMes.Despesa.Should().BeSameAs(gravada);
        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.Registrada);
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_OutraRecorrenteJaTemDespesaGravada_Deve_ProjetarApenasAQueFalta(
        DespesaRecorrente comDespesa,
        DespesaRecorrente semDespesa,
        MesReferencia mes)
    {
        DespesaSimples gravada = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(comDespesa, mes);

        DespesasMes despesas = ProjetarSemCartao([comDespesa, semDespesa], mes, gravada);

        despesas.Should().HaveCount(2);
        despesas.OfType<DespesaMesGravada>().Should().ContainSingle().Which.Despesa.Should().BeSameAs(gravada);
        despesas.OfType<DespesaMesProjetada>().Should().ContainSingle().Which.Despesa.IdDespesaRecorrente.Should().Be(semDespesa.Id);
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_GravadasSemRecorrente_Deve_FicarRegistradasENoBalanco(DespesaSimples modelo, DespesaParcelada parcelada)
    {
        MesReferencia mes = parcelada.Parcelas[0].MesReferencia;
        DespesaSimples avulsa = DespesaSimples
            .Criar(modelo.IdUsuario, modelo.IdBeneficiario, modelo.Descricao, modelo.IdCategoria, mes.Inicio, modelo.FormaPagamento, modelo.Pagamento.ValorProjetado)
            .Value;

        DespesasMes despesas = ProjetarMes(avulsa.IdUsuario, recorrentes: [], mes, avulsa, parcelada);

        despesas.Should().HaveCount(2).And.OnlyContain(d => d.Situacao == SituacaoDespesaMes.Registrada);
        despesas.ListarDoBalanco().Select(d => d.Despesa).Should().Equal(avulsa, parcelada);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_FaturaImportadaPorOutroFinal_Deve_FicarAConferirEForaDoBalanco(
        Cartao cartao,
        SufixoCartao outroSufixo,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento)
    {
        Cartao cartaoOutroFinal = cartao.OutroFinal(outroSufixo);
        faturas.Importar(cartaoOutroFinal, vencimento);

        DespesasMes despesas = ProjecaoDespesasRecorrentesService.ProjetarMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(cartaoOutroFinal), gravadasMes: [], faturas.Importacoes, CriarSemPagamentos(cartao.IdUsuario), vencimento.Mes);

        DespesaMes despesaMes = despesas.Should().ContainSingle().Subject;
        despesaMes.Should().BeOfType<DespesaMesProjetada>();
        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        despesaMes.PossuiCompraCandidata.Should().BeFalse();
        despesas.ListarDoBalanco().Should().BeEmpty();
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_FaturaImportadaVenceNoutroDiaDoMes_Deve_FicarAConferir(
        Cartao cartao,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        MesReferencia mes)
    {
        DateOnly vencimentoProjetado = cartao.ObterVencimentoNoMes(mes);
        DateOnly outroDia = vencimentoProjetado.Day == 1 ? vencimentoProjetado.AddDays(1) : vencimentoProjetado.AddDays(-1);
        faturas.Importar(cartao, VencimentoFatura.Criar(outroDia));

        DespesasMes despesas = Projetar(cartao, [recorrente], gravadasMes: [], faturas.Importacoes, mes);

        despesas.Should().ContainSingle().Which.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_FaturaImportadaDeOutroCartao_Deve_ProjetarAPrevista(
        Cartao cartao,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento)
    {
        Cartao cartaoOutroBanco = cartao.EmOutroBanco();
        faturas.Importar(cartaoOutroBanco, vencimento);

        DespesasMes despesas = ProjecaoDespesasRecorrentesService.ProjetarMes(
            cartao.IdUsuario, [recorrente], cartao.MontarCartoesUsuario(cartaoOutroBanco), gravadasMes: [], faturas.Importacoes, CriarSemPagamentos(cartao.IdUsuario), vencimento.Mes);

        DeveTerApenasAPrevista(despesas, recorrente, vencimento.Mes);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_RecorrenteNoPixEFaturaImportada_Deve_ProjetarAPrevista(
        Cartao cartao,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Pix);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        faturas.Importar(cartao, vencimento);

        DespesasMes despesas = Projetar(cartao, [recorrente], gravadasMes: [], faturas.Importacoes, vencimento.Mes);

        DeveTerApenasAPrevista(despesas, recorrente, vencimento.Mes);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_FaturaImportadaDeOutroMes_Deve_ProjetarAPrevista(
        Cartao cartao,
        DespesaRecorrente recorrente,
        FaturasImportadasDeTeste faturas,
        VencimentoFatura vencimento)
    {
        faturas.Importar(cartao, vencimento);
        MesReferencia mesSeguinte = vencimento.Mes.Posterior();

        DeveTerApenasAPrevista(Projetar(cartao, [recorrente], gravadasMes: [], faturas.Importacoes, mesSeguinte), recorrente, mesSeguinte);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_CompraForaDaMargem_Deve_IndicarACandidataEContarSoACompra(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m);
        DespesaAdiada compra = cenario.Comprar(valor: 150m);

        DespesasMes despesas = cenario.Projetar([recorrente], compra);

        DespesaMes projetada = despesas.Should().ContainSingle(d => d is DespesaMesProjetada).Subject;
        projetada.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        projetada.PossuiCompraCandidata.Should().BeTrue();
        despesas.ListarDoBalanco().Select(d => d.Despesa).Should().Equal(compra);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_GravadaSemCobrancaEFaturaImportada_Deve_FicarAConferirENoBalanco(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m);
        DespesaAdiada gravada = cenario.Prever(valor: 100m).PrevistaPor(recorrente.Id);
        DespesaAdiada compra = cenario.Comprar(valor: 150m);

        DespesasMes despesas = cenario.Projetar([recorrente], gravada, compra);

        DespesaMes despesaMes = despesas.Obter(gravada.Id).Value;
        despesaMes.Should().BeOfType<DespesaMesGravada>();
        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        despesaMes.PossuiCompraCandidata.Should().BeTrue();
        despesas.ListarDoBalanco().Select(d => d.Despesa).Should().Equal(gravada, compra);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_GravadaSemCobrancaEFaturaImportadaSemCompra_Deve_FicarAConferirSemCandidata(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m);
        DespesaAdiada gravada = cenario.Prever(valor: 100m).PrevistaPor(recorrente.Id);

        DespesaMes despesaMes = cenario.Projetar([recorrente], gravada).Should().ContainSingle().Subject;

        despesaMes.Should().BeOfType<DespesaMesGravada>();
        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        despesaMes.PossuiCompraCandidata.Should().BeFalse();
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_GravadaSemCobrancaEFaturaNaoImportada_Deve_FicarRegistrada(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes)
    {
        DespesaAdiada gravada = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, mes);

        Projetar(cartao, [recorrente], [gravada], importacoes: [], mes)
            .Should().ContainSingle()
            .Which.Situacao.Should().Be(SituacaoDespesaMes.Registrada);
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_GravadaCobradaPelaFatura_Deve_FicarRegistrada(CenarioLigacaoRecorrente cenario)
    {
        DespesaRecorrente recorrente = cenario.CriarRecorrente(valor: 100m, margem: 0m);
        DespesaAdiada cobrada = cenario.ComprarPrevista(recorrente);

        cenario.Projetar([recorrente], cobrada)
            .Should().ContainSingle()
            .Which.Situacao.Should().Be(SituacaoDespesaMes.Registrada);
    }

    [Theory, PixAutoData]
    public void Obter_Quando_DespesaDoMes_Deve_RetornarADespesa(DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesasMes despesas = ProjetarSemCartao([recorrente], mes);

        despesas.Obter(IdDespesa.DaRecorrente(recorrente.Id, mes)).Should().HaveValue(despesas.Single());
    }

    [Theory, PixAutoData]
    public void Obter_Quando_DespesaDeOutroMes_Deve_RetornarVazio(DespesaRecorrente recorrente, MesReferencia mes, MesReferencia outroMes)
    {
        ProjetarSemCartao([recorrente], mes).Obter(IdDespesa.DaRecorrente(recorrente.Id, outroMes)).Should().HaveNoValue();
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_GravadaDeOutroMes_Deve_LancarExcecao(DespesaRecorrente recorrente, MesReferencia mes, MesReferencia outroMes)
    {
        DespesaSimples gravadaOutroMes = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, outroMes);

        Action act = () => ProjetarSemCartao([recorrente], mes, gravadaOutroMes);

        act.Should().ThrowExactly<ArgumentException>().WithMessage("A lista traz uma despesa de outro mês.*");
    }

    [Theory, PixAutoData]
    public void ProjetarMes_Quando_DuasGravadasDaMesmaRecorrente_Deve_LancarExcecao(DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesaSimples gravada = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);
        DespesaSimples repetida = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        Action act = () => ProjetarSemCartao([recorrente], mes, gravada, repetida);

        act.Should().ThrowExactly<ArgumentException>().WithMessage("A lista traz mais de uma despesa da mesma recorrente.*");
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_RecorrenteDaGravadaForaDaLista_Deve_LancarExcecao(Cartao cartao, DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesaAdiada gravada = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, mes);

        Action act = () => Projetar(cartao, recorrentes: [], [gravada], importacoes: [], mes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("recorrentes");
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_CartaoDaRecorrenteForaDaLista_Deve_LancarExcecao(DespesaRecorrente recorrente, MesReferencia mes)
    {
        Action act = () => ProjetarSemCartao([recorrente], mes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("id");
    }

    [Theory, DomainAutoData]
    public void ProjetarMes_Quando_RecorrenteDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, DespesaRecorrente recorrenteOutroUsuario, MesReferencia mes)
    {
        Action act = () => ProjetarMes(idUsuario, [recorrenteOutroUsuario], mes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("recorrentes");
    }

    [Theory, DomainAutoData]
    public void ProjetarMes_Quando_GravadaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, DespesaSimples despesaOutroUsuario)
    {
        Action act = () => ProjetarMes(idUsuario, recorrentes: [], despesaOutroUsuario.MesReferencia, despesaOutroUsuario);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("gravadasMes");
    }

    [Theory, DomainAutoData]
    public void ProjetarMes_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, Cartao cartaoOutroUsuario, MesReferencia mes)
    {
        Action act = () => ProjecaoDespesasRecorrentesService.ProjetarMes(
            idUsuario, recorrentes: [], cartaoOutroUsuario.MontarCartoesUsuario(), gravadasMes: [], importacoesFaturas: [], CriarSemPagamentos(idUsuario), mes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void ProjetarMes_Quando_ImportacaoDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, ImportacaoFatura importacaoOutroUsuario)
    {
        Action act = () => ProjecaoDespesasRecorrentesService.ProjetarMes(
            idUsuario,
            recorrentes: [],
            new CartoesUsuario(idUsuario, cartoes: []),
            gravadasMes: [],
            [importacaoOutroUsuario],
            CriarSemPagamentos(idUsuario),
            importacaoOutroUsuario.MesVencimento);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFaturas");
    }

    [Theory, DomainAutoData]
    public void ProjetarMes_Quando_PagamentosDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, IdUsuario idOutroUsuario, MesReferencia mes)
    {
        Action act = () => ProjecaoDespesasRecorrentesService.ProjetarMes(
            idUsuario,
            recorrentes: [],
            new CartoesUsuario(idUsuario, cartoes: []),
            gravadasMes: [],
            importacoesFaturas: [],
            CriarSemPagamentos(idOutroUsuario),
            mes);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_CobradaEmCartaoCoberto_Deve_TrazerOPagamentoPelaFatura(
        Cartao cartao,
        CenarioLigacaoRecorrente cenario,
        SaidaConta saida)
    {
        DespesaAdiada despesaCobrada = cenario.Comprar();

        DespesasMes despesas = ProjetarComFaturaPaga(cartao, recorrentes: [], [despesaCobrada], importacoes: [], despesaCobrada.MesReferencia, saida);

        despesas.Obter(despesaCobrada.Id).Value.Pagamento.Should().Be(despesaCobrada.Pagamento.PagarCom(saida.Id, saida.Data, despesaCobrada.ValorVigente));
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_ProjetadaEmCartaoCoberto_Deve_ContinuarPendente(
        Cartao cartao,
        DespesaRecorrente recorrente,
        MesReferencia mes,
        SaidaConta saida)
    {
        DespesasMes despesas = ProjetarComFaturaPaga(cartao, [recorrente], gravadasMes: [], importacoes: [], mes, saida);

        despesas.Should().ContainSingle().Which.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, CreditoAutoData]
    public void ProjetarMes_Quando_AConferirEmCartaoCoberto_Deve_ContinuarAConferirEPendente(
        Cartao cartao,
        DespesaRecorrente recorrente,
        ImportacaoFatura importacao,
        SaidaConta saida)
    {
        DespesasMes despesas = ProjetarComFaturaPaga(cartao, [recorrente], gravadasMes: [], [importacao], importacao.MesVencimento, saida);

        DespesaMes despesaMes = despesas.Should().ContainSingle().Subject;
        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.AConferir);
        despesaMes.Pagamento.EstaPendente.Should().BeTrue();
    }

    [Theory, CreditoAutoData]
    public void ListarPagasPor_Quando_SaidaPagouAFatura_Deve_TrazerSoAsCobradasDela(
        Cartao cartao,
        CenarioLigacaoRecorrente cenario,
        SaidaConta saida)
    {
        DespesaAdiada despesaCobrada = cenario.Comprar();
        DespesaAdiada outraDespesaCobrada = cenario.Comprar();
        DespesaAdiada despesaSemCobranca = cenario.Prever(despesaCobrada.ValorVigente);

        DespesasMes despesas = ProjetarComFaturaPaga(cartao, recorrentes: [], [despesaCobrada, despesaSemCobranca, outraDespesaCobrada], importacoes: [], despesaCobrada.MesReferencia, saida);

        despesas.ListarPagasPor(saida.Id).Select(d => d.Despesa).Should().Equal(despesaCobrada, outraDespesaCobrada);
    }

    [Theory, PixAutoData]
    public void ListarPagasPor_Quando_SaidaPagouUmaSimples_Deve_TrazerSoEla(
        TransacoesDeTeste transacoes,
        SaidaDeTeste saida,
        DespesaSimples despesaPaga,
        DespesaRecorrente recorrente)
    {
        TransacaoConta saidaConta = transacoes.DaConta(saida.AVista());
        VinculoTransacaoService
            .Vincular(
                saidaConta,
                despesaPaga,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(despesaPaga.IdUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(despesaPaga.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(despesaPaga.IdUsuario, empresas: []),
                cartoesDoUsuario: new CartoesUsuario(despesaPaga.IdUsuario, cartoes: []),
                refazerVinculoDesfeito: false)
            .Should()
            .Succeed();

        DespesasMes despesas = ProjetarMes(despesaPaga.IdUsuario, [recorrente], despesaPaga.MesReferencia, despesaPaga);

        despesas.Should().HaveCount(2);
        despesas.ListarPagasPor(saidaConta.Id).Should().ContainSingle().Which.Despesa.Should().Be(despesaPaga);
    }

    [Theory, CreditoAutoData]
    public void ListarPagasPor_Quando_OutraTransacao_Deve_RetornarVazio(
        Cartao cartao,
        CenarioLigacaoRecorrente cenario,
        SaidaConta saida,
        SaidaConta outraSaida)
    {
        DespesaAdiada despesaCobrada = cenario.Comprar();

        DespesasMes despesas = ProjetarComFaturaPaga(cartao, recorrentes: [], [despesaCobrada], importacoes: [], despesaCobrada.MesReferencia, saida);

        despesas.ListarPagasPor(outraSaida.Id).Should().BeEmpty();
    }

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

        despesa.DataOcorrencia.Should().Be(dataOcorrenciaEsperada);
    }

    [Theory, PixAutoData]
    public void ProjetarComPagamentoImediato_Deve_ManterOUsuarioDaRecorrente(DespesaRecorrente despesaRecorrente, MesReferencia mesReferencia)
    {
        DespesaSimples despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(despesaRecorrente, mesReferencia);

        despesa.IdUsuario.Should().Be(despesaRecorrente.IdUsuario);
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

        despesa.Id.Should().Be(IdDespesa.DaRecorrente(despesaRecorrente.Id, mesReferencia));
        despesa.DataOcorrencia.Should().Be(new DateOnly(anoOcorrenciaEsperado, mesOcorrenciaEsperado, diaOcorrencia));
        despesa.MesReferencia.Should().Be(mesReferencia);
        despesa.Pagamento.DataProjetada.Should().Be(new DateOnly(ano, mes, diaVencimento));
    }

    private static void DeveTerApenasAPrevista(DespesasMes despesas, DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesaMes despesaMes = despesas.Should().ContainSingle().Subject;
        despesaMes.Should().BeOfType<DespesaMesProjetada>();
        despesaMes.Situacao.Should().Be(SituacaoDespesaMes.Prevista);
        despesaMes.PossuiCompraCandidata.Should().BeFalse();
        despesaMes.Despesa.Id.Should().Be(IdDespesa.DaRecorrente(recorrente.Id, mes));
        despesaMes.Despesa.TemPagamentoNoMes(mes).Should().BeTrue();
        despesas.ListarDoBalanco().Select(d => d.Despesa).Should().Equal(despesaMes.Despesa);
    }

    private static DespesasMes ProjetarSemCartao(DespesaRecorrente[] recorrentes, MesReferencia mes, params Despesa[] gravadasMes) =>
        ProjetarMes(recorrentes[0].IdUsuario, recorrentes, mes, gravadasMes);

    private static DespesasMes ProjetarMes(IdUsuario idUsuario, DespesaRecorrente[] recorrentes, MesReferencia mes, params Despesa[] gravadasMes)
    {
        return ProjecaoDespesasRecorrentesService.ProjetarMes(
            idUsuario, recorrentes, new CartoesUsuario(idUsuario, cartoes: []), gravadasMes, importacoesFaturas: [], CriarSemPagamentos(idUsuario), mes);
    }

    private static DespesasMes Projetar(
        Cartao cartao,
        DespesaRecorrente[] recorrentes,
        Despesa[] gravadasMes,
        IReadOnlyList<ImportacaoFatura> importacoes,
        MesReferencia mes)
    {
        return ProjecaoDespesasRecorrentesService.ProjetarMes(
            cartao.IdUsuario, recorrentes, cartao.MontarCartoesUsuario(), gravadasMes, importacoes, CriarSemPagamentos(cartao.IdUsuario), mes);
    }

    /// <summary>As despesas do mês, com a fatura do cartão que vence nele paga pela saída.</summary>
    private static DespesasMes ProjetarComFaturaPaga(
        Cartao cartao,
        DespesaRecorrente[] recorrentes,
        Despesa[] gravadasMes,
        IReadOnlyList<ImportacaoFatura> importacoes,
        MesReferencia mes,
        SaidaConta saida)
    {
        return ProjecaoDespesasRecorrentesService.ProjetarMes(
            cartao.IdUsuario,
            recorrentes,
            cartao.MontarCartoesUsuario(),
            gravadasMes,
            importacoes,
            cartao.MontarPagamentosFaturas(mes, saida.Id, saida.Data),
            mes);
    }

    private static PagamentosFaturas CriarSemPagamentos(IdUsuario idUsuario) => new(idUsuario, pagamentos: []);

    /// <summary>Tudo do mesmo usuário, com as recorrentes no Pix, cuja despesa sai sem cartão.</summary>
    private sealed class PixAutoDataAttribute : DomainAutoDataAttribute
    {
        public PixAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Inject(FormaPagamento.Pix);
            })
        {
        }
    }
}
