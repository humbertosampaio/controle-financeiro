using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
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
using SaidaDeTeste = ControleFinanceiro.Domain.Tests.Services.VinculoTransacaoServiceTests.SaidaDeTeste;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class PagamentoFaturaServiceTests
{
    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_FaturaImportadaSemDespesa_Deve_RegistrarOPagamentoComASaida(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentosFaturas pagamentosFaturas = new(cartao.IdUsuario, pagamentos: []);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            saida,
            FaturaDe(cartao, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        PagamentoFatura registrado = pagamentosFaturas.Criados.Should().ContainSingle().Subject;
        result.Should().SucceedWith(registrado);
        registrado.IdSaida.Should().Be(saida.Id);
        registrado.Data.Should().Be(saida.Data);
        registrado.Cartoes.Should().Equal(CartaoFaturaPaga.Criar(cartao.Id, importacao.Vencimento.Mes));
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_ApenasOutroFinalTemImportacao_Deve_CobrirOsDoisFinais(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        SufixoCartao outroSufixo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        MesReferencia mesVencimento = importacao.Vencimento.Mes;

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaCartao.DoCartao(outroFinal.Id, cartao.MontarCartoesUsuario(outroFinal), mesVencimento),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Cartoes.Should().BeEquivalentTo(
            [CartaoFaturaPaga.Criar(cartao.Id, mesVencimento), CartaoFaturaPaga.Criar(outroFinal.Id, mesVencimento)]);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_DespesaCobrada_Deve_DeixarADespesaComoEsta(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Pagamento pendente = despesa.Pagamento;
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentosFaturas pagamentosFaturas = new(cartao.IdUsuario, pagamentos: []);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            saida,
            FaturaDe(cartao, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed();
        despesa.Pagamento.Should().Be(pendente);
        PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, pagamentosFaturas).Value
            .IdTransacao.Should().Be(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_NenhumFinalImportadoNoMes_Deve_RetornarFaturaNaoImportadaSemRegistrar(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        PagamentosFaturas pagamentosFaturas = new(cartao.IdUsuario, pagamentos: []);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartao, importacao.Vencimento.Mes.Posterior()),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaNaoImportada.Instancia);
        pagamentosFaturas.Should().BeEmpty();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_MesmaSaidaDepoisDeFinalNovo_Deve_IncluirOFinalNoMesmoPagamento(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        SufixoCartao outroSufixo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        MesReferencia mesVencimento = importacao.Vencimento.Mes;
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesVencimento, saida.Id, saida.Data);
        PagamentoFatura existente = pagamentosFaturas.Single();
        Cartao finalNovo = cartao.OutroFinal(outroSufixo);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            saida,
            FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(finalNovo), mesVencimento),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().SucceedWith(existente);
        existente.Cobre(finalNovo.Id, mesVencimento).Should().BeTrue();
        pagamentosFaturas.Should().Equal(existente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_UnicaDespesaEstornada_Deve_ManterOPagamentoERecusarOutraSaida(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        SaidaDeTeste outroPagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        cenario.Cobrar(despesa, cenario.Importar(compra.AVista()));
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(importacao.Vencimento.Mes, saida.Id, saida.Data);
        cenario.Importar(compra.AVista().MontarEstorno());
        cenario.Conciliar(despesa).ComCobranca.Should().ContainSingle();

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DaConta(outroPagamento.AVista()),
            FaturaDe(cartao, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaPagaPorOutraSaida.Instancia);
        pagamentosFaturas.Should().ContainSingle().Which.IdSaida.Should().Be(saida.Id);
        PagamentoDespesaMesService.Obter(despesa, despesa.MesReferencia, pagamentosFaturas).Value
            .FoiEstornado.Should().BeTrue();
    }

    // O fato já gravado vale antes do aporte.
    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteJaUsadoPorUmaDespesa_Deve_RetornarJaVinculadaComADespesa(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        Empresa empresa,
        LancamentoConta linha,
        DespesaSimples simples,
        TransacoesDeTeste transacoes)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        PagamentosFaturas pagamentosFaturas = new(cartao.IdUsuario, pagamentos: []);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            FaturaDe(cartao, importacao.Vencimento.Mes),
            [importacao],
            simples,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(simples.Id);
        pagamentosFaturas.Should().BeEmpty();
    }

    // O fato já gravado vale antes do aporte.
    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteJaPagouAFaturaDeOutroMes_Deve_RetornarPagaOutraFatura(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        Empresa empresa,
        LancamentoConta linha,
        TransacoesDeTeste transacoes)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        MesReferencia mesVencimento = importacao.Vencimento.Mes;

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            FaturaDe(cartao, mesVencimento),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            cartao.MontarPagamentosFaturas(mesVencimento.Posterior(), aporte.Id, aporte.Data),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail().Which.Should().Be(ErroTransacaoPagaOutraFatura.Instancia);
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteEFaturaNaoImportada_Deve_RetornarErroComAEmpresa(
        [Frozen] Cartao cartao,
        Empresa empresa,
        LancamentoConta linha,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEhAporte>()
            .Which.IdEmpresa.Should().Be(empresa.Id);
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_TransferenciaPropriaEFaturaNaoImportada_Deve_RetornarEmTransferencia(
        [Frozen] Cartao cartao,
        CenarioTransferencia cenario,
        LancamentoConta linha,
        MesReferencia mesVencimento)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            cenario.ObterTransacao(transferencia.IdSaida),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>()
            .Which.IdTransferenciaPropria.Should().Be(transferencia.Id);
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_TransferenciaDesfeitaEFaturaImportada_Deve_RegistrarOPagamento(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        CenarioTransferencia cenario,
        LancamentoConta linha)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            cenario.ObterTransacao(transferencia.IdSaida),
            FaturaDe(cartao, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            cenario.Transferencias,
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.IdSaida.Should().Be(transferencia.IdSaida);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_SaidaDoCartaoEFaturaNaoImportada_Deve_RetornarOrigemIncompativel(
        [Frozen] Cartao cartao,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DoCartao(cartao, pagamento.AVista()),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_EntradaEFaturaNaoImportada_Deve_RetornarNaoEhSaida(
        [Frozen] Cartao cartao,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.ComValor(50m)),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoEhSaida.Instancia);
    }

    // O cartão vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Pagar_Quando_FaturaDeOutroUsuario_Deve_RetornarFaturaNaoImportadaSemRegistrar(
        Cartao cartaoOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        ImportacaoFatura importacao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        PagamentosFaturas pagamentosFaturas = new(idUsuario, pagamentos: []);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartaoOutroUsuario, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(idUsuario, transferencias: []),
            new EmpresasUsuario(idUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaNaoImportada.Instancia);
        pagamentosFaturas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_ImportacaoDeOutroUsuarioNoRegistro_Deve_LancarExcecao(
        ImportacaoFatura importacaoOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartao, mesVencimento),
            [importacaoOutroUsuario],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFaturasMes");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_DespesaQueUsaASaidaDeOutroUsuarioNoRegistro_Deve_LancarExcecao(
        DespesaSimples despesaOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaOutroUsuario,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesaQueUsaATransacao");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_PagamentosDeOutroUsuarioNoRegistro_Deve_LancarExcecao(
        IdUsuario idOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(idOutroUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_TransferenciasDeOutroUsuarioNoRegistro_Deve_LancarExcecao(
        IdUsuario idOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(idOutroUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_EmpresasDeOutroUsuarioNoRegistro_Deve_LancarExcecao(
        IdUsuario idOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            FaturaDe(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(idOutroUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_AdiadaCobradaEPendente_Deve_PagarComADataDaSaidaEOValorCobrado(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Transacao saida = transacoes.DaConta(pagamento.AVista());

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Pagas.Should().Equal(despesa);
        despesa.Pagamento.EstaPago.Should().BeTrue();
        despesa.Pagamento.IdTransacao.Should().Be(saida.Id);
        despesa.Pagamento.DataEfetiva.Should().Be(saida.Data);
        despesa.Pagamento.ValorEfetivo.Should().Be(compra.ValorPago);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Deve_DevolverOTotalCobradoDasDespesasPagas(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        DespesaAdiada outra,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste outraCompra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Cobrar(outra, cartao, transacoes.DoCartao(cartao, outraCompra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa, outra], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Total.Value.Should().Be(compra.ValorPago.Value + outraCompra.ValorPago.Value);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_ParcelasCobradas_Deve_SomarSoAParcelaDoMesNoTotal(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste outraCompra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1)));
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, outraCompra.DaCompra(despesa, numero: 2)));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.Parcelas[0].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Total.Should().Be(compra.ValorPago);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_ParcelasCobradas_Deve_PagarSoAParcelaDoMes(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1)));
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 2)));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        Pagamento segunda = despesa.Parcelas[1].Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, despesa.Parcelas[0].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Pagas.Should().Equal(despesa);
        despesa.Parcelas[0].Pagamento.IdTransacao.Should().Be(saida.Id);
        despesa.Parcelas[0].Pagamento.DataEfetiva.Should().Be(saida.Data);
        despesa.Parcelas[0].Pagamento.ValorEfetivo.Should().Be(compra.ValorPago);
        despesa.Parcelas[1].Pagamento.Should().Be(segunda);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_DoisFinaisDaMesmaFatura_Deve_PagarAsCobrancasDosDois(
        [Frozen] Cartao cartao,
        DespesaAdiada doCartao,
        SufixoCartao outroSufixo,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        Fixture fixture)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        DespesaAdiada doOutroFinal = AdiadaDo(outroFinal, fixture);
        Cobrar(doCartao, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Cobrar(doOutroFinal, outroFinal, transacoes.DoCartao(outroFinal, compra.AVista()));
        Transacao saida = transacoes.DaConta(pagamento.AVista());

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, doCartao.MesReferencia, cartao.MontarCartoesUsuario(outroFinal), [doCartao, doOutroFinal], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Pagas.Should().Equal(doCartao, doOutroFinal);
        doOutroFinal.Pagamento.IdTransacao.Should().Be(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_CartaoDeOutraFatura_Deve_DeixarADespesaDeleComoEsta(
        [Frozen] Cartao cartao,
        DespesaAdiada doCartao,
        SufixoCartao outroSufixo,
        DiaVencimentoCartao outroVencimento,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        Fixture fixture)
    {
        Cartao outroCartao = cartao.OutroFinal(outroSufixo, CicloFatura.Criar(outroVencimento, cartao.CicloFatura.DiaFechamento));
        DespesaAdiada doOutroCartao = AdiadaDo(outroCartao, fixture);
        Cobrar(doCartao, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Cobrar(doOutroCartao, outroCartao, transacoes.DoCartao(outroCartao, compra.AVista()));
        Pagamento pendente = doOutroCartao.Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, doCartao.MesReferencia, cartao.MontarCartoesUsuario(outroCartao), [doCartao, doOutroCartao], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Pagas.Should().Equal(doCartao);
        doOutroCartao.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_SimplesNoMes_Deve_DeixarASimplesComoEsta(
        [Frozen] Cartao cartao,
        DespesaAdiada adiada,
        DespesaSimples simples,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(adiada, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Pagamento pendente = simples.Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, adiada.MesReferencia, cartao.MontarCartoesUsuario(), [simples, adiada], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Pagas.Should().Equal(adiada);
        simples.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_OutroMes_Deve_RetornarSemCobrancaPendenteEDeixarADespesaComoEsta(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Pagamento pendente = despesa.Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.MesReferencia.Posterior(), cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaSemCobrancaPendente.Instancia);
        despesa.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_PendenteSemCobranca_Deve_RetornarSemCobrancaPendenteEDeixarADespesaComoEsta(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Pagamento pendente = despesa.Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaSemCobrancaPendente.Instancia);
        despesa.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_OutraSaidaJaPagouAFatura_Deve_RetornarPagaPorOutraSaidaSemPagarNemTrocarOPagamento(
        [Frozen] Cartao cartao,
        DespesaAdiada paga,
        DespesaAdiada nova,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        SaidaDeTeste outroPagamento)
    {
        Cobrar(paga, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, paga.MesReferencia, cartao.MontarCartoesUsuario(), [paga, nova], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        Cobrar(nova, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Pagamento pago = paga.Pagamento;
        Pagamento pendente = nova.Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(outroPagamento.AVista()), cartao, paga.MesReferencia, cartao.MontarCartoesUsuario(), [paga, nova], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaPagaPorOutraSaida.Instancia);
        paga.Pagamento.Should().Be(pago);
        nova.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_ParcelaNasceuPagaECobrada_Deve_RetornarSemCobrancaPendenteEManterOPagamento(
        [Frozen] Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        Fixture fixture)
    {
        fixture.Inject((Parcela)(3, 10));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1)));
        Pagamento paga = despesa.Parcelas[0].Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.Parcelas[0].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaSemCobrancaPendente.Instancia);
        despesa.Parcelas[0].Pagamento.Should().Be(paga);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_MesmaSaidaDepoisDeNovaCobranca_Deve_PagarSoANova(
        [Frozen] Cartao cartao,
        DespesaAdiada primeira,
        DespesaAdiada nova,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        Cobrar(primeira, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        PagamentoFaturaService.Pagar(saida, cartao, primeira.MesReferencia, cartao.MontarCartoesUsuario(), [primeira, nova], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        Cobrar(nova, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, primeira.MesReferencia, cartao.MontarCartoesUsuario(), [primeira, nova], [primeira], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Pagas.Should().Equal(nova);
        nova.Pagamento.IdTransacao.Should().Be(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_SaidaJaPagouOutroMes_Deve_RetornarPagaOutraFatura(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        PagamentoFaturaService.Pagar(saida, cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, despesa.MesReferencia.Posterior(), cartao.MontarCartoesUsuario(), despesasDoMes: [], [despesa], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoPagaOutraFatura.Instancia);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_SaidaJaPagouOutraFatura_Deve_RetornarPagaOutraFaturaSemPagar(
        [Frozen] Cartao cartao,
        DespesaAdiada doCartao,
        SufixoCartao outroSufixo,
        DiaVencimentoCartao outroVencimento,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        Fixture fixture)
    {
        Cartao outroCartao = cartao.OutroFinal(outroSufixo, CicloFatura.Criar(outroVencimento, cartao.CicloFatura.DiaFechamento));
        DespesaAdiada doOutroCartao = AdiadaDo(outroCartao, fixture);
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        Cobrar(doOutroCartao, outroCartao, transacoes.DoCartao(outroCartao, compra.AVista()));
        PagamentoFaturaService.Pagar(saida, outroCartao, doOutroCartao.MesReferencia, cartao.MontarCartoesUsuario(outroCartao), [doOutroCartao], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(outroCartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(outroCartao.IdUsuario, empresas: [])).Should().Succeed();
        Cobrar(doCartao, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Pagamento pendente = doCartao.Pagamento;

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, doCartao.MesReferencia, cartao.MontarCartoesUsuario(outroCartao), [doCartao], [doOutroCartao], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoPagaOutraFatura.Instancia);
        doCartao.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_SaidaJaPagaUmaSimples_Deve_RetornarJaVinculadaComASimples(
        [Frozen] Cartao cartao,
        DespesaAdiada adiada,
        DespesaSimples simples,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        VinculoTransacaoService.Vincular(saida, simples, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(simples.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(simples.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(simples.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(simples.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        Cobrar(adiada, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(saida, cartao, adiada.MesReferencia, cartao.MontarCartoesUsuario(), [adiada], [simples], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(simples.Id);
        adiada.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_SaidaEmTransferenciaPropria_Deve_RetornarEmTransferenciaSemPagar(
        [Frozen] Cartao cartao,
        CenarioTransferencia cenario,
        LancamentoConta linha,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(
            cenario.ObterTransacao(transferencia.IdSaida),
            cartao,
            despesa.MesReferencia,
            cartao.MontarCartoesUsuario(),
            [despesa],
            despesasPagasPelaSaida: [],
            cenario.Transferencias,
            empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEmTransferenciaPropria>()
            .Which.IdTransferenciaPropria.Should().Be(transferencia.Id);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_TransferenciaPropriaDesfeita_Deve_PagarADespesaComASaida(
        [Frozen] Cartao cartao,
        CenarioTransferencia cenario,
        LancamentoConta linha,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        TransferenciaPropria transferencia = cenario.Transferir(linha);
        transferencia.Desfazer().Should().Succeed();
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(
            cenario.ObterTransacao(transferencia.IdSaida),
            cartao,
            despesa.MesReferencia,
            cartao.MontarCartoesUsuario(),
            [despesa],
            despesasPagasPelaSaida: [],
            cenario.Transferencias,
            empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed();
        despesa.Pagamento.IdTransacao.Should().Be(transferencia.IdSaida);
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_TransferenciasPropriasDeOutroUsuario_Deve_LancarExcecao(
        CenarioTransferencia cenarioOutroUsuario,
        LancamentoConta linha,
        Fixture fixture)
    {
        fixture.Inject(IdUsuario.FromNewVersion7Guid());
        Cartao cartao = fixture.Create<Cartao>();
        TransacaoConta saida = fixture.Create<TransacoesDeTeste>().DaConta(linha.SemCategoria().ComoSaida());

        Action pagar = () => PagamentoFaturaService.Pagar(
            saida,
            cartao,
            fixture.Create<MesReferencia>(),
            cartao.MontarCartoesUsuario(),
            despesasDoMes: [],
            despesasPagasPelaSaida: [],
            cenarioOutroUsuario.Transferencias,
            empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        pagar.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_SaidaEhAporte_Deve_RetornarErroComAEmpresaSemPagar(
        [Frozen] Cartao cartao,
        Empresa empresa,
        LancamentoConta linha,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            cartao,
            despesa.MesReferencia,
            cartao.MontarCartoesUsuario(),
            [despesa],
            despesasPagasPelaSaida: [],
            transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEhAporte>()
            .Which.IdEmpresa.Should().Be(empresa.Id);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    // O pagamento já gravado vale antes do aporte.
    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteJaPagaUmaSimples_Deve_RetornarJaVinculadaComASimples(
        [Frozen] Cartao cartao,
        Empresa empresa,
        LancamentoConta linha,
        DespesaSimples simples,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            cartao,
            mesVencimento,
            cartao.MontarCartoesUsuario(),
            despesasDoMes: [],
            [simples],
            transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(simples.Id);
    }

    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteJaPagouOutroMes_Deve_RetornarPagaOutraFatura(
        [Frozen] Cartao cartao,
        Empresa empresa,
        LancamentoConta linha,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        PagamentoFaturaService
            .Pagar(
                aporte,
                cartao,
                despesa.MesReferencia,
                cartao.MontarCartoesUsuario(),
                [despesa],
                despesasPagasPelaSaida: [],
                transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []))
            .Should().Succeed();

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            cartao,
            despesa.MesReferencia.Posterior(),
            cartao.MontarCartoesUsuario(),
            despesasDoMes: [],
            [despesa],
            transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail().Which.Should().Be(ErroTransacaoPagaOutraFatura.Instancia);
    }

    // A empresa vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Pagar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(
        Empresa empresaOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            cartao,
            mesVencimento,
            cartao.MontarCartoesUsuario(),
            despesasDoMes: [],
            despesasPagasPelaSaida: [],
            transferenciasProprias: new TransferenciasProprias(idUsuario, transferencias: []),
            empresaOutroUsuario.MontarEmpresasUsuario());

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_SaidaDoCartao_Deve_RetornarOrigemIncompativel(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DoCartao(cartao, pagamento.AVista()), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroOrigemIncompativelComDespesa.Instancia);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory]
    [InlinePagamentoFaturaAutoData(50.00)]
    [InlinePagamentoFaturaAutoData(0.00)]
    public void Pagar_Quando_TransacaoNaoEhSaida_Deve_RetornarNaoEhSaida(
        decimal valor,
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.ComValor(valor)), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoEhSaida.Instancia);
        despesa.Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_CartaoDeOutroUsuario_Deve_LancarExcecao(
        Cartao deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        saida.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(saida, deOutroUsuario, mesVencimento, cartoesDoUsuario: new CartoesUsuario(idUsuario, cartoes: []), despesasDoMes: [], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(idUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(idUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartao");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_DespesaDoMesDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, deOutroUsuario.MesReferencia, cartao.MontarCartoesUsuario(), [deOutroUsuario], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasDoMes");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_CartaoDaListaDeOutroUsuario_Deve_LancarExcecao(
        Cartao deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento,
        MesReferencia mesVencimento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, mesVencimento, deOutroUsuario.MontarCartoesUsuario(), despesasDoMes: [], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesDoUsuario");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_DespesaPagaPelaSaidaDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        cartao.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, deOutroUsuario.MesReferencia, cartao.MontarCartoesUsuario(), despesasDoMes: [], [deOutroUsuario], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPagasPelaSaida");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_TarifaEstornadaNaFatura_Deve_SomarSoACompraNoTotal(
        [Frozen] Cartao cartao,
        DespesaAdiada despesaCompra,
        DespesaAdiada despesaTarifa,
        CenarioEstorno cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste linhaCompra,
        SaidaDeTeste linhaTarifa,
        SaidaDeTeste pagamento)
    {
        cenario.Cobrar(despesaCompra, cenario.Importar(linhaCompra.ComValor(-100m)));
        cenario.CobrarEEstornar(despesaTarifa, linhaTarifa.ComValor(-20m));

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.ComValor(-100m)), cartao, despesaCompra.MesReferencia, cartao.MontarCartoesUsuario(), [despesaCompra, despesaTarifa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Succeed().Which.Total.Value.Should().Be(100m);
        despesaTarifa.Pagamento.FoiEstornado.Should().BeTrue();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_TodasAsDespesasEstornadas_Deve_RetornarFaturaSemCobrancaPendente(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        CenarioEstorno cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        cenario.CobrarEEstornar(despesa, compra.AVista());

        Result<DespesasPagasFatura, Erro> result = PagamentoFaturaService.Pagar(transacoes.DaConta(pagamento.AVista()), cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaSemCobrancaPendente.Instancia);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_EstornoChegaDepoisDoPagamento_Deve_SoltarASaidaSoDaEstornada(
        [Frozen] Cartao cartao,
        DespesaAdiada despesaDevolvida,
        DespesaAdiada despesaMantida,
        CenarioEstorno cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compraDevolvida,
        SaidaDeTeste compraMantida,
        SaidaDeTeste pagamento)
    {
        cenario.Cobrar(despesaDevolvida, cenario.Importar(compraDevolvida.AVista()));
        cenario.Cobrar(despesaMantida, cenario.Importar(compraMantida.AVista()));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, despesaMantida.MesReferencia, cartao.MontarCartoesUsuario(), [despesaDevolvida, despesaMantida], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        cenario.Importar(compraDevolvida.AVista().MontarEstorno());

        cenario.Conciliar(despesaDevolvida, despesaMantida);

        despesaDevolvida.Pagamento.FoiEstornado.Should().BeTrue();
        despesaDevolvida.Pagamento.IdTransacao.Should().BeNull();
        despesaDevolvida.Pagamento.DataEfetiva.Should().BeNull();
        despesaDevolvida.Pagamento.ValorEfetivo.Should().BeNull();
        despesaMantida.Pagamento.IdTransacao.Should().Be(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_FaturaTemDespesaEstornada_Deve_PreservarOEstornoAoDesfazerEAoPagarDeNovo(
        [Frozen] Cartao cartao,
        DespesaAdiada despesaEstornada,
        DespesaAdiada despesaMantida,
        CenarioEstorno cenario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compraEstornada,
        SaidaDeTeste compraMantida,
        SaidaDeTeste pagamento)
    {
        cenario.CobrarEEstornar(despesaEstornada, compraEstornada.AVista());
        cenario.Cobrar(despesaMantida, cenario.Importar(compraMantida.AVista()));
        Cobranca cobrancaEstornada = despesaEstornada.Cobranca!;
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        Result<DespesasPagasFatura, Erro> PagarFatura() => PagamentoFaturaService.Pagar(saida, cartao, despesaMantida.MesReferencia, cartao.MontarCartoesUsuario(), [despesaEstornada, despesaMantida], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: []));
        PagarFatura().Should().Succeed();

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(saida, [despesaMantida]);

        result.Should().Succeed();
        despesaMantida.Pagamento.EstaPendente.Should().BeTrue();
        PagarFatura().Should().Succeed().Which.Pagas.Should().Equal(despesaMantida);
        despesaEstornada.Cobranca.Should().Be(cobrancaEstornada);
        despesaEstornada.Pagamento.FoiEstornado.Should().BeTrue();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_AdiadaPagaPelaSaida_Deve_VoltarAPendenteComACobranca(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Pagamento pendente = despesa.Pagamento;
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Cobranca? cobranca = despesa.Cobranca;
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(saida, [despesa]);

        result.Should().Succeed();
        despesa.Pagamento.Should().Be(pendente);
        despesa.Cobranca.Should().Be(cobranca);
        despesa.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_ParcelasPagasPorSaidasDiferentes_Deve_VoltarSoADaSaida(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        SaidaDeTeste outroPagamento)
    {
        Pagamento pendente = despesa.Parcelas[0].Pagamento;
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1)));
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 2)));
        Cobranca? cobranca = despesa.Parcelas[0].Cobranca;
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, despesa.Parcelas[0].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        PagamentoFaturaService.Pagar(transacoes.DaConta(outroPagamento.AVista()), cartao, despesa.Parcelas[1].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        Pagamento segunda = despesa.Parcelas[1].Pagamento;

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(saida, [despesa]);

        result.Should().Succeed();
        despesa.Parcelas[0].Pagamento.Should().Be(pendente);
        despesa.Parcelas[0].Cobranca.Should().Be(cobranca);
        despesa.Parcelas[1].Pagamento.Should().Be(segunda);
        despesa.VinculosDesfeitos.Should().BeEmpty();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_ParcelaNasceuPaga_Deve_DeixarAParcelaPaga(
        [Frozen] Cartao cartao,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento,
        Fixture fixture)
    {
        fixture.Inject((Parcela)(2, 10));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 2)));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, despesa.Parcelas[1].MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        Pagamento paga = despesa.Parcelas[0].Pagamento;

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(saida, [despesa]);

        result.Should().Succeed();
        despesa.Parcelas[0].Pagamento.Should().Be(paga);
        despesa.Parcelas[1].Pagamento.EstaPago.Should().BeFalse();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_SimplesPagaPelaMesmaSaida_Deve_DeixarASimplesPaga(
        [Frozen] Cartao cartao,
        DespesaAdiada adiada,
        DespesaSimples simples,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(adiada, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, adiada.MesReferencia, cartao.MontarCartoesUsuario(), [adiada], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();
        VinculoTransacaoService.Vincular(saida, simples, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(simples.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(simples.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(simples.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(simples.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        Pagamento paga = simples.Pagamento;

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(saida, [simples, adiada]);

        result.Should().Succeed();
        adiada.Pagamento.EstaPago.Should().BeFalse();
        simples.Pagamento.Should().Be(paga);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_SaidaSoPagouSimples_Deve_RetornarNaoPagouADespesaEDeixarASimplesPaga(
        DespesaSimples simples,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        VinculoTransacaoService.Vincular(saida, simples, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(simples.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(simples.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(simples.IdUsuario, empresas: []), cartoesDoUsuario: new CartoesUsuario(simples.IdUsuario, cartoes: []), refazerVinculoDesfeito: false).Should().Succeed();
        Pagamento paga = simples.Pagamento;

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(saida, [simples]);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
        simples.Pagamento.Should().Be(paga);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_DespesaDoCartaoNaoPagaPelaSaida_Deve_RetornarNaoPagouADespesa(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Pagamento pendente = despesa.Pagamento;

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(transacoes.DaConta(pagamento.AVista()), [despesa]);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
        despesa.Pagamento.Should().Be(pendente);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Desfazer_Quando_ParceladaSemParcelaPagaPelaSaida_Deve_RetornarNaoPagouADespesa(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1)));
        Pagamento pendente = despesa.Parcelas[0].Pagamento;

        UnitResult<Erro> result = PagamentoFaturaService.Desfazer(transacoes.DaConta(pagamento.AVista()), [despesa]);

        result.Should().Fail().Which.Should().Be(ErroTransacaoNaoPagouADespesa.Instancia);
        despesa.Parcelas[0].Pagamento.Should().Be(pendente);
    }

    [Theory, DomainAutoData]
    public void Desfazer_Quando_DespesaDeOutroUsuario_Deve_LancarExcecao(
        DespesaAdiada deOutroUsuario,
        [Frozen] IdUsuario idUsuario,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        saida.IdUsuario.Should().Be(idUsuario);

        Action act = () => PagamentoFaturaService.Desfazer(saida, [deOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesasPagasPelaSaida");
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_AdiadaPagaPelaFatura_Deve_DevolverASaida(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        Transacao saida = PagarAdiada(despesa, cartao, transacoes, compra, pagamento);

        despesa.SaidaPagamentoFatura(FaturaDe(cartao, despesa.MesReferencia)).Should().HaveValue(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_AdiadaCobradaEPendente_Deve_SerVazia(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        despesa.SaidaPagamentoFatura(FaturaDe(cartao, despesa.MesReferencia)).Should().HaveNoValue();
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_AdiadaDeOutraFatura_Deve_SerVazia(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        PagarAdiada(despesa, cartao, transacoes, compra, pagamento);

        despesa.SaidaPagamentoFatura(FaturaDe(cartao, despesa.MesReferencia.Posterior())).Should().HaveNoValue();
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_ParcelaDoMesPagaPelaFatura_Deve_DevolverASaida(
        [Frozen] Cartao cartao,
        DespesaParcelada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste pagamento)
    {
        MesReferencia mesVencimento = despesa.Parcelas[0].MesReferencia;
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.DaCompra(despesa, numero: 1)));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, mesVencimento, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();

        despesa.SaidaPagamentoFatura(FaturaDe(cartao, mesVencimento)).Should().HaveValue(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_ParcelaNasceuPaga_Deve_SerVazia([Frozen] Cartao cartao, Fixture fixture)
    {
        fixture.Inject((Parcela)(3, 10));
        DespesaParcelada despesa = fixture.Create<DespesaParcelada>();

        despesa.SaidaPagamentoFatura(FaturaDe(cartao, despesa.Parcelas[0].MesReferencia)).Should().HaveNoValue();
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_DuasDespesasPagasPelaSaida_Deve_DevolverASaida(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        DespesaAdiada outra,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra,
        SaidaDeTeste outraCompra,
        SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Cobrar(outra, cartao, transacoes.DoCartao(cartao, outraCompra.AVista()));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa, outra], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();

        Maybe<IdTransacao> result = PagamentoFaturaService.SaidaPagamentoFatura(FaturaDe(cartao, despesa.MesReferencia), [despesa, outra]);

        result.Should().HaveValue(saida.Id);
    }

    [Theory, PagamentoFaturaAutoData]
    public void SaidaPagamentoFatura_Quando_NenhumaDespesaPaga_Deve_SerVazia(
        [Frozen] Cartao cartao,
        DespesaAdiada despesa,
        TransacoesDeTeste transacoes,
        SaidaDeTeste compra)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));

        PagamentoFaturaService.SaidaPagamentoFatura(FaturaDe(cartao, despesa.MesReferencia), [despesa]).Should().HaveNoValue();
    }

    /// <summary>Cobra a adiada pela compra e paga a fatura dela pelo pagamento, que é a saída devolvida.</summary>
    private static Transacao PagarAdiada(DespesaAdiada despesa, Cartao cartao, TransacoesDeTeste transacoes, SaidaDeTeste compra, SaidaDeTeste pagamento)
    {
        Cobrar(despesa, cartao, transacoes.DoCartao(cartao, compra.AVista()));
        Transacao saida = transacoes.DaConta(pagamento.AVista());
        PagamentoFaturaService.Pagar(saida, cartao, despesa.MesReferencia, cartao.MontarCartoesUsuario(), [despesa], despesasPagasPelaSaida: [], transferenciasProprias: new TransferenciasProprias(cartao.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(cartao.IdUsuario, empresas: [])).Should().Succeed();

        return saida;
    }

    private static FaturaCartao FaturaDe(Cartao cartao, MesReferencia mesVencimento) => FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento);

    private static void Cobrar(Despesa despesa, Cartao cartao, Transacao compra)
    {
        VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
    }

    /// <summary>
    /// Uma despesa adiada do cartão montado no teste, na mesma data das demais, que vence no mês dela.
    /// </summary>
    private static DespesaAdiada AdiadaDo(Cartao cartao, Fixture fixture)
    {
        fixture.Inject(cartao);
        return fixture.Create<DespesaAdiada>();
    }

    /// <summary>
    /// Tudo sai do mesmo usuário e na mesma data, para as compras dos finais da mesma fatura caírem no mesmo mês de
    /// vencimento. A parcelada nasce na primeira de 10 parcelas, que vence nesse mês, com as outras pendentes depois.
    /// </summary>
    private sealed class PagamentoFaturaAutoDataAttribute : DomainAutoDataAttribute
    {
        public PagamentoFaturaAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Freeze<DateOnly>();
                fixture.Register(() => (Parcela)(1, 10));
            })
        {
        }
    }

    private sealed class InlinePagamentoFaturaAutoDataAttribute : InlineAutoDataAttribute
    {
        public InlinePagamentoFaturaAutoDataAttribute(params object[] valores)
            : base(new PagamentoFaturaAutoDataAttribute(), valores)
        {
        }
    }
}
