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
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Empresas;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.Tests.Shared.Transferencias;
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
            CriarFatura(cartao, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        PagamentoFatura pagamentoRegistrado = pagamentosFaturas.Criados.Should().ContainSingle().Subject;
        result.Should().SucceedWith(pagamentoRegistrado);
        pagamentoRegistrado.IdSaida.Should().Be(saida.Id);
        pagamentoRegistrado.Data.Should().Be(saida.Data);
        pagamentoRegistrado.Cartoes.Should().Equal(CartaoFaturaPaga.Criar(cartao.Id, importacao.Vencimento.Mes));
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
            CriarFatura(cartao, importacao.Vencimento.Mes),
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
            CriarFatura(cartao, importacao.Vencimento.Mes.Posterior()),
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
        PagamentoFatura pagamentoExistente = pagamentosFaturas.Single();
        Cartao finalNovo = cartao.OutroFinal(outroSufixo);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            saida,
            FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(finalNovo), mesVencimento),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().SucceedWith(pagamentoExistente);
        pagamentoExistente.Cobre(finalNovo.Id, mesVencimento).Should().BeTrue();
        pagamentosFaturas.Should().Equal(pagamentoExistente);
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
            CriarFatura(cartao, importacao.Vencimento.Mes),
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

    // Os fatos já gravados valem antes do aporte, e a despesa, antes da outra fatura.
    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteJaUsadoPorUmaDespesaEPorOutraFatura_Deve_RetornarJaVinculadaComADespesa(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        Empresa empresa,
        LancamentoConta linha,
        DespesaSimples simples,
        TransacoesDeTeste transacoes)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        FaturaCartao fatura = CriarFatura(cartao, importacao.Vencimento.Mes);
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(importacao.Vencimento.Mes.Posterior(), aporte.Id, aporte.Data);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            fatura,
            [importacao],
            simples,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoJaVinculada>()
            .Which.IdDespesa.Should().Be(simples.Id);
        pagamentosFaturas.FaturaEstaPaga(fatura).Should().BeFalse();
    }

    // O fato já gravado vale antes do aporte.
    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_AporteJaPagouAFaturaDeOutroMes_Deve_RetornarPagouOutraFatura(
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
            CriarFatura(cartao, mesVencimento),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            cartao.MontarPagamentosFaturas(mesVencimento.Posterior(), aporte.Id, aporte.Data),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail().Which.Should().Be(ErroTransacaoPagouOutraFatura.Instancia);
    }

    // A empresa cadastrada depois do pagamento faz da saída um aporte: repetir é recusado, e o final novo não entra.
    [Theory, TransferenciaAutoData]
    public void Pagar_Quando_SaidaDoPagamentoVirouAporte_Deve_RetornarErroComAEmpresaSemIncluirOFinalNovo(
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        SufixoCartao outroSufixo,
        Empresa empresa,
        LancamentoConta linha,
        TransacoesDeTeste transacoes)
    {
        TransacaoConta aporte = transacoes.DaConta(empresa.MontarLinhaComCnpj(linha).ComoSaida());
        MesReferencia mesVencimento = importacao.Vencimento.Mes;
        PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesVencimento, aporte.Id, aporte.Data);
        Cartao finalNovo = cartao.OutroFinal(outroSufixo);

        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            aporte,
            FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(finalNovo), mesVencimento),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            empresa.MontarEmpresasUsuario());

        result.Should().Fail()
            .Which.Should().BeOfType<ErroTransacaoEhAporte>()
            .Which.IdEmpresa.Should().Be(empresa.Id);
        pagamentosFaturas.Single().Cobre(finalNovo.Id, mesVencimento).Should().BeFalse();
    }

    [Theory, PagamentoFaturaAutoData]
    public void Pagar_Quando_FaturaNaoImportadaEPagaPorOutraSaida_Deve_RetornarFaturaNaoImportada(
        [Frozen] Cartao cartao,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes,
        SaidaDeTeste pagamento)
    {
        Result<PagamentoFatura, Erro> result = PagamentoFaturaService.Pagar(
            transacoes.DaConta(pagamento.AVista()),
            CriarFatura(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            cartao.MontarPagamentosFaturas(mesVencimento),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaNaoImportada.Instancia);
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
            CriarFatura(cartao, mesVencimento),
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
            CriarFatura(cartao, mesVencimento),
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
            CriarFatura(cartao, importacao.Vencimento.Mes),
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
            CriarFatura(cartao, mesVencimento),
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
            CriarFatura(cartao, mesVencimento),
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
            CriarFatura(cartaoOutroUsuario, importacao.Vencimento.Mes),
            [importacao],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            pagamentosFaturas,
            new TransferenciasProprias(idUsuario, transferencias: []),
            new EmpresasUsuario(idUsuario, empresas: []));

        result.Should().Fail().Which.Should().Be(ErroFaturaNaoImportada.Instancia);
        pagamentosFaturas.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_ImportacaoDeOutroUsuario_Deve_LancarExcecao(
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
            CriarFatura(cartao, mesVencimento),
            [importacaoOutroUsuario],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFaturasMes");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_DespesaQueUsaASaidaDeOutroUsuario_Deve_LancarExcecao(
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
            CriarFatura(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaOutroUsuario,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("despesaQueUsaATransacao");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_PagamentosDeOutroUsuario_Deve_LancarExcecao(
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
            CriarFatura(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(idOutroUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("pagamentosFaturas");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_TransferenciasDeOutroUsuario_Deve_LancarExcecao(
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
            CriarFatura(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(idOutroUsuario, transferencias: []),
            new EmpresasUsuario(cartao.IdUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transferenciasProprias");
    }

    [Theory, DomainAutoData]
    public void Pagar_Quando_EmpresasDeOutroUsuario_Deve_LancarExcecao(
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
            CriarFatura(cartao, mesVencimento),
            importacoesFaturasMes: [],
            despesaQueUsaATransacao: Maybe<Despesa>.None,
            new PagamentosFaturas(cartao.IdUsuario, pagamentos: []),
            new TransferenciasProprias(cartao.IdUsuario, transferencias: []),
            new EmpresasUsuario(idOutroUsuario, empresas: []));

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("empresasUsuario");
    }

    private static FaturaCartao CriarFatura(Cartao cartao, MesReferencia mesVencimento) => FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), mesVencimento);

    private static void Cobrar(Despesa despesa, Cartao cartao, Transacao compra)
    {
        VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
    }

    /// <summary>Tudo sai do mesmo usuário e na mesma data, para a despesa vencer no mês da fatura importada.</summary>
    private sealed class PagamentoFaturaAutoDataAttribute : DomainAutoDataAttribute
    {
        public PagamentoFaturaAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Freeze<IdUsuario>();
                fixture.Freeze<DateOnly>();
            })
        {
        }
    }
}
