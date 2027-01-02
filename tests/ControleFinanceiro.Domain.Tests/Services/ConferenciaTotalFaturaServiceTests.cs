using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ConferenciaTotalFaturaServiceTests
{
    // O exemplo da issue: a fatura cobra R$ 150,00 e só tem R$ 130,00 gravados.
    [Theory, DomainAutoData]
    public void Conferir_Quando_GravadasSomamMenosQueOTotal_Deve_ApontarAFalta(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimento,
        LancamentoCartao linha)
    {
        LancamentoCartao[] compras = [linha.NoCartaoComValor(-100m), linha.NoCartaoComValor(-30m)];
        cenario.ImportarFatura(cartao, vencimento, compras);
        FaturaOpenFinance fatura = cartao.FaturaComTotal(vencimento, total: 150m, compras);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        DiferencaTotalFatura diferenca = result.Should().ContainSingle().Subject;
        diferenca.Vencimento.Should().Be(vencimento);
        diferenca.Valor.Should().Be((Reais)20m);
    }

    [Theory, DomainAutoData]
    public void Conferir_Quando_DoisFinaisSomamOTotal_Deve_NaoApontarDiferenca(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        SufixoCartao outroSufixo,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimento,
        LancamentoCartao linha)
    {
        Cartao outroFinal = cartao.OutroFinal(outroSufixo);
        LancamentoCartao compra = linha.NoCartaoComValor(-100m);
        cenario.ImportarFatura(cartao, vencimento, compra);
        cenario.ImportarFatura(outroFinal, vencimento, linha.NoCartaoComValor(-50m));
        FaturaOpenFinance fatura = cartao.FaturaComTotal(vencimento, total: 150m, compra);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(outroFinal),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Conferir_Quando_CompraMenosEstornoDaOTotal_Deve_NaoApontarDiferenca(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimento,
        LancamentoCartao linha)
    {
        LancamentoCartao[] compraEEstorno = [linha.NoCartaoComValor(-150m), linha.NoCartaoComValor(20m)];
        cenario.ImportarFatura(cartao, vencimento, compraEEstorno);
        FaturaOpenFinance fatura = cartao.FaturaComTotal(vencimento, total: 130m, compraEEstorno);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        result.Should().BeEmpty();
    }

    // A parcela antiga foi gravada numa sincronização anterior, e a fonte deixou de devolvê-la.
    [Theory, DomainAutoData]
    public void Conferir_Quando_FaturaLidaNaoTrazParcelaGravada_Deve_SomarOGravado(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimento,
        LancamentoCartao linha)
    {
        LancamentoCartao compra = linha.NoCartaoComValor(-100m);
        LancamentoCartao parcelaAntiga = linha.NoCartaoComValor(-50m);
        cenario.ImportarFatura(cartao, vencimento, compra, parcelaAntiga);
        FaturaOpenFinance fatura = cartao.FaturaComTotal(vencimento, total: 150m, compra);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Conferir_Quando_FaturaSemImportacao_Deve_NaoConferir(
        Cartao cartao,
        VencimentoFatura vencimento,
        LancamentoCartao linha)
    {
        FaturaOpenFinance fatura = cartao.FaturaComTotal(vencimento, total: 150m, linha);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            cartao.IdUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            importacoesFatura: [],
            transacoesFaturas: []);

        result.Should().BeEmpty();
    }

    [Theory, VencimentoCicloCartaoAutoData]
    public void Conferir_Quando_ImportadaComOutraDataNoMesmoMes_Deve_NaoConferir(
        [Frozen] IdUsuario idUsuario,
        [Frozen] MesReferencia mes,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimentoImportado,
        DiaVencimentoCartao outroDia,
        LancamentoCartao linha)
    {
        LancamentoCartao compra = linha.NoCartaoComValor(-130m);
        cenario.ImportarFatura(cartao, vencimentoImportado, compra);
        FaturaOpenFinance fatura = cartao.FaturaComTotal(VencimentoFatura.Projetado(mes, outroDia), total: 150m, compra);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        result.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Conferir_Quando_FaturaSemTotal_Deve_NaoApontarDiferenca(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimento,
        LancamentoCartao compra)
    {
        cenario.ImportarFatura(cartao, vencimento, compra.SemCategoria());
        FaturaOpenFinance fatura = cartao.FaturaCom(vencimento, compra);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        result.Should().BeEmpty();
    }

    // A fatura do mês seguinte vem primeiro: a ordem é a recebida, e não a do vencimento.
    [Theory, DomainAutoData]
    public void Conferir_Quando_DuasFaturasNaoFecham_Deve_ApontarCadaUmaNaOrdemRecebida(
        [Frozen] IdUsuario idUsuario,
        Cartao cartao,
        CenarioPagamentoFatura cenario,
        VencimentoFatura vencimento,
        LancamentoCartao linha)
    {
        VencimentoFatura vencimentoSeguinte = (VencimentoFatura)vencimento.Value.AddMonths(1);
        LancamentoCartao compra = linha.NoCartaoComValor(-130m);
        LancamentoCartao compraSeguinte = linha.NoCartaoComValor(-80m);
        cenario.ImportarFatura(cartao, vencimento, compra);
        cenario.ImportarFatura(cartao, vencimentoSeguinte, compraSeguinte);
        FaturaOpenFinance comFalta = cartao.FaturaComTotal(vencimento, total: 150m, compra);
        FaturaOpenFinance comSobra = cartao.FaturaComTotal(vencimentoSeguinte, total: 70m, compraSeguinte);

        IReadOnlyList<DiferencaTotalFatura> result = ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [comSobra, comFalta],
            cartao.MontarCartoesUsuario(),
            cenario.Importacoes,
            cenario.TransacoesFaturas);

        result.Select(diferenca => (diferenca.Vencimento, diferenca.Valor)).Should().Equal(
            (vencimentoSeguinte, (Reais)(-10m)),
            (vencimento, (Reais)20m));
    }

    [Theory, DomainAutoData]
    public void Conferir_Quando_CartoesDeOutroUsuario_Deve_LancarExcecao(Cartao cartaoOutroUsuario, IdUsuario idUsuario, FaturaOpenFinance fatura)
    {
        Action act = () => ConferenciaTotalFaturaService.Conferir(
            idUsuario,
            [fatura],
            cartaoOutroUsuario.MontarCartoesUsuario(),
            importacoesFatura: [],
            transacoesFaturas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("cartoesUsuario");
    }

    [Theory, DomainAutoData]
    public void Conferir_Quando_ImportacaoDeOutroUsuario_Deve_LancarExcecao(Cartao cartao, ImportacaoFatura importacaoOutroUsuario, FaturaOpenFinance fatura)
    {
        Action act = () => ConferenciaTotalFaturaService.Conferir(
            cartao.IdUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            [importacaoOutroUsuario],
            transacoesFaturas: []);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("importacoesFatura");
    }

    // O cartão vem antes do [Frozen]: só o que é pedido depois dele sai do usuário congelado.
    [Theory, DomainAutoData]
    public void Conferir_Quando_TransacaoDeOutroUsuario_Deve_LancarExcecao(
        Cartao cartao,
        FaturaOpenFinance fatura,
        [Frozen] IdUsuario idOutroUsuario,
        Cartao cartaoOutroUsuario,
        TransacoesDeTeste transacoes,
        LancamentoCartao linha)
    {
        TransacaoCartao transacaoOutroUsuario = transacoes.DoCartao(cartaoOutroUsuario, linha.SemCategoria());
        transacaoOutroUsuario.IdUsuario.Should().Be(idOutroUsuario);

        Action act = () => ConferenciaTotalFaturaService.Conferir(
            cartao.IdUsuario,
            [fatura],
            cartao.MontarCartoesUsuario(),
            importacoesFatura: [],
            [transacaoOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("transacoesFaturas");
    }
}
