using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.OpenFinance;
using CSharpFunctionalExtensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Tests;

public sealed class FaturasPluggyTests
{
    private const int DiasFechamentoAteVencimento = 7;
    private const string OperacaoPagamentoFatura = "PAGAMENTO_FATURA";
    private const string FinalCartao = "1234";

    [Theory, DomainAutoData]
    public void Criar_Deve_LerOBancoEOVencimentoNoDiaUtc(CartaoOpenFinance cartao, Periodo periodo)
    {
        DateOnly diaVencimento = periodo.Fim.AddDays(DiasFechamentoAteVencimento);
        Bill fatura = CriarFatura(periodo);
        fatura.DueDate = InstantesPluggy.ObterMeiaNoiteUtc(diaVencimento);

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [CriarCompra(fatura, periodo.Inicio)], [fatura]).Value.Single();

        lida.Banco.Should().Be(cartao.Banco);
        lida.Vencimento.Should().Be((VencimentoFatura)diaVencimento);
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_LerOFechamentoNoDiaUtc(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [CriarCompra(fatura, periodo.Inicio)], [fatura]).Value.Single();

        lida.Fechamento.Should().Be(periodo.Fim);
    }

    // O double do caso não guarda os centavos exatos: 0,1 + 0,2 dá 0,30000000000000004.
    [Theory, DomainAutoData]
    public void Criar_Deve_LerOTotalArredondadoEmCentavos(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.TotalAmount = 0.1 + 0.2;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [CriarCompra(fatura, periodo.Inicio)], [fatura]).Value.Single();

        lida.TotalCobrado.Should().Be((Reais)0.30m);
    }

    // A fatura em que sobra crédito: o sinal é o da fonte, e não invertido como o das transações.
    [Theory, DomainAutoData]
    public void Criar_Quando_TotalNegativo_Deve_LerComOSinal(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.TotalAmount = -20;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [CriarCompra(fatura, periodo.Inicio)], [fatura]).Value.Single();

        lida.TotalCobrado.Should().Be((Reais)(-20m));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaSemTotal_Deve_LerSemTotal(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.TotalAmount = null;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [CriarCompra(fatura, periodo.Inicio)], [fatura]).Value.Single();

        lida.TotalCobrado.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaSemFechamento_Deve_LerSemFechamento(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.BillClosingDate = null;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [CriarCompra(fatura, periodo.Inicio)], [fatura]).Value.Single();

        lida.Fechamento.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_InverterOSinalParaACompraSairNegativaEOEstornoPositivo(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        compra.Amount = 123.45;
        Transaction estorno = CriarCompra(fatura, periodo.Inicio);
        estorno.Amount = -35;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [compra, estorno], [fatura]).Value.Single();

        lida.Lancamentos.Select(l => l.Lancamento.Valor).Should().Equal((Reais)(-123.45m), (Reais)35m);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CompraAVista_Deve_LerADataDoLancamentoEmBrasiliaSemParcela(
        CartaoOpenFinance cartao,
        Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        compra.Date = InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 23, minuto: 30);

        LancamentoCartao lancamento = FaturasPluggy.Criar(cartao, periodo, [compra], [fatura]).Value.Single().Lancamentos.Single().Lancamento;

        lancamento.Data.Should().Be(periodo.Inicio);
        lancamento.Parcela.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CompraParcelada_Deve_LerAParcelaComADataDaCompraOriginalEmBrasilia(
        CartaoOpenFinance cartao,
        Periodo periodo)
    {
        DateOnly diaCompraOriginal = periodo.Inicio.AddMonths(-2);
        Bill fatura = CriarFatura(periodo);
        Transaction parcela = CriarCompra(fatura, periodo.Inicio);
        parcela.CreditCardMetadata.InstallmentNumber = 3;
        parcela.CreditCardMetadata.TotalInstallments = 10;
        parcela.CreditCardMetadata.PurchaseDate = InstantesPluggy.ObterEmBrasilia(diaCompraOriginal, hora: 22, minuto: 0);

        LancamentoCartao lancamento = FaturasPluggy.Criar(cartao, periodo, [parcela], [fatura]).Value.Single().Lancamentos.Single().Lancamento;

        lancamento.Parcela.Should().Be((Parcela)(3, 10));
        lancamento.Data.Should().Be(diaCompraOriginal);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ParcelaUmDeUm_Deve_SerAVista(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        compra.CreditCardMetadata.InstallmentNumber = 1;
        compra.CreditCardMetadata.TotalInstallments = 1;

        LancamentoCartao lancamento = FaturasPluggy.Criar(cartao, periodo, [compra], [fatura]).Value.Single().Lancamentos.Single().Lancamento;

        lancamento.Parcela.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_NumeroParcelaAlemDoTotal_Deve_Falhar(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction parcela = CriarCompra(fatura, periodo.Inicio);
        parcela.CreditCardMetadata.InstallmentNumber = 11;
        parcela.CreditCardMetadata.TotalInstallments = 10;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [parcela], [fatura]);

        result.Should().FailWith(CriarRespostaInvalida("Uma parcela do cartão na Pluggy tem o número fora do total."));
    }

    [Theory]
    [InlineDomainAutoData("**** **** **** 4321")]
    [InlineDomainAutoData("5502********4321")]
    [InlineDomainAutoData("4321")]
    public void Criar_Quando_NumeroCartaoComOuSemMascara_Deve_LerOsQuatroUltimosDigitos(
        string numeroCartao,
        CartaoOpenFinance cartao,
        Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        compra.CreditCardMetadata.CardNumber = numeroCartao;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [compra], [fatura]).Value.Single();

        lida.Sufixos.Should().Equal((SufixoCartao)"4321");
    }

    [Theory]
    [InlineDomainAutoData("**** **** **** ****")]
    [InlineDomainAutoData("")]
    public void Criar_Quando_NumeroCartaoSemFinal_Deve_Falhar(string numeroCartao, CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        compra.CreditCardMetadata.CardNumber = numeroCartao;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [compra], [fatura]);

        result.Should().FailWith(CriarRespostaInvalida("Uma transação do cartão na Pluggy não traz o final do cartão."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PagamentoFaturaAnterior_Deve_LerAParteDosLancamentosComValorPositivo(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        Transaction pagamento = CriarCompra(fatura, periodo.Fim);
        pagamento.OperationType = OperacaoPagamentoFatura;
        pagamento.Amount = -500;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [compra, pagamento], [fatura]).Value.Single();

        lida.Lancamentos.Should().ContainSingle();
        PagamentoFaturaAnterior pagamentoLido = lida.PagamentosAnteriores.Should().ContainSingle().Subject;
        pagamentoLido.Data.Should().Be(periodo.Fim);
        pagamentoLido.Valor.Should().Be((ReaisNaoNegativo)500m);
        pagamentoLido.Descricao.Should().Be((TextoObrigatorio)pagamento.DescriptionRaw);
        pagamentoLido.Sufixo.Should().Be((SufixoCartao)FinalCartao);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SoPagamentoFaturaAnterior_Deve_LerAFaturaSemLancamentos(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction pagamento = CriarCompra(fatura, periodo.Inicio);
        pagamento.OperationType = OperacaoPagamentoFatura;
        pagamento.Amount = -500;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [pagamento], [fatura]).Value.Single();

        lida.Lancamentos.Should().BeEmpty();
        lida.PagamentosAnteriores.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TransacaoSemDescricaoNemFinal_Deve_FalharComOsDoisMotivos(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction compra = CriarCompra(fatura, periodo.Inicio);
        compra.DescriptionRaw = " ";
        compra.CreditCardMetadata.CardNumber = null;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [compra], [fatura]);

        result.Should().FailWith(CriarRespostaInvalida(
            "Uma transação da Pluggy não tem descrição. Uma transação do cartão na Pluggy não traz o final do cartão."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PagamentoFaturaAnteriorSemDescricaoComValorCompra_Deve_FalharComOsDoisMotivos(
        CartaoOpenFinance cartao,
        Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction pagamento = CriarCompra(fatura, periodo.Inicio);
        pagamento.OperationType = OperacaoPagamentoFatura;
        pagamento.DescriptionRaw = " ";
        pagamento.Amount = 500;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [pagamento], [fatura]);

        result.Should().FailWith(CriarRespostaInvalida(
            "Uma transação da Pluggy não tem descrição. Um pagamento da fatura anterior na Pluggy tem o valor de uma compra."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PagamentoFaturaAnteriorComValorCompra_Deve_Falhar(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction pagamento = CriarCompra(fatura, periodo.Inicio);
        pagamento.OperationType = OperacaoPagamentoFatura;
        pagamento.Amount = 500;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [pagamento], [fatura]);

        result.Should().FailWith(CriarRespostaInvalida("Um pagamento da fatura anterior na Pluggy tem o valor de uma compra."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TransacaoPendente_Deve_DeixarDeFora(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction efetivada = CriarCompra(fatura, periodo.Inicio);
        Transaction pendente = CriarCompra(fatura, periodo.Inicio);
        pendente.Status = TransactionStatus.PENDING;

        FaturaOpenFinance lida = FaturasPluggy.Criar(cartao, periodo, [efetivada, pendente], [fatura]).Value.Single();

        lida.Lancamentos.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TransacaoSemFatura_Deve_DeixarDeFora(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction faturaAberta = CriarCompra(fatura, periodo.Inicio);
        faturaAberta.CreditCardMetadata.BillId = null;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [faturaAberta], [fatura]);

        result.Should().Succeed().Which.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaNaoListada_Deve_Falhar(CartaoOpenFinance cartao, Periodo periodo)
    {
        Transaction compra = CriarCompra(CriarFatura(periodo), periodo.Inicio);

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(cartao, periodo, [compra], faturas: []);

        result.Should().FailWith(CriarRespostaInvalida("Uma transação do cartão aponta uma fatura que a Pluggy não lista."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaFechouAntesInicioPeriodo_Deve_DeixarDeFora(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Inicio.AddDays(-1));

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(
            cartao,
            periodo,
            [CriarCompra(fatura, periodo.Inicio)],
            [fatura]);

        result.Should().Succeed().Which.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaFechouDepoisFimPeriodo_Deve_DeixarDeFora(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Fim.AddDays(1));

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(
            cartao,
            periodo,
            [CriarCompra(fatura, periodo.Fim)],
            [fatura]);

        result.Should().Succeed().Which.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaAnteriorFechouAntesVesperaInicioPeriodo_Deve_DeixarDeFora(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Bill anterior = CriarFatura(periodo);
        anterior.BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Inicio.AddDays(-2));

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(
            cartao,
            periodo,
            [CriarCompra(fatura, periodo.Inicio)],
            [fatura, anterior]);

        result.Should().Succeed().Which.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaAnteriorFechouNaVesperaInicioPeriodo_Deve_Incluir(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Bill anterior = CriarFatura(periodo);
        anterior.BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Inicio.AddDays(-1));
        Bill antesAnterior = CriarFatura(periodo);
        antesAnterior.BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Inicio.AddMonths(-1));

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(
            cartao,
            periodo,
            [CriarCompra(fatura, periodo.Inicio)],
            [antesAnterior, fatura, anterior]);

        result.Should().Succeed().Which.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaFechouNoInicioPeriodoSemAnteriorNaLista_Deve_Incluir(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Inicio);

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(
            cartao,
            periodo,
            [CriarCompra(fatura, periodo.Inicio)],
            [fatura]);

        result.Should().Succeed().Which.Should().ContainSingle();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_FaturaSemVencimento_Deve_Falhar(CartaoOpenFinance cartao, Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        fatura.DueDate = null;

        Result<IReadOnlyList<FaturaOpenFinance>, FalhaOpenFinance> result = FaturasPluggy.Criar(
            cartao,
            periodo,
            [CriarCompra(fatura, periodo.Inicio)],
            [fatura]);

        result.Should().FailWith(CriarRespostaInvalida("Uma fatura fechada da Pluggy não tem vencimento."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TransacoesDeVariasFaturas_Deve_AgruparPorFaturaEmOrdemVencimento(
        CartaoOpenFinance cartao,
        Periodo periodo)
    {
        Bill anterior = CriarFatura(periodo);
        Bill posterior = CriarFatura(periodo);
        posterior.DueDate = anterior.DueDate!.Value.AddMonths(1);

        Transaction[] transacoes =
        [
            CriarCompra(posterior, periodo.Inicio),
            CriarCompra(anterior, periodo.Inicio),
            CriarCompra(posterior, periodo.Inicio),
        ];

        IReadOnlyList<FaturaOpenFinance> lidas = FaturasPluggy.Criar(cartao, periodo, transacoes, [posterior, anterior]).Value;

        lidas.Select(f => f.Vencimento).Should().Equal(
            (VencimentoFatura)DateOnly.FromDateTime(anterior.DueDate.Value),
            (VencimentoFatura)DateOnly.FromDateTime(posterior.DueDate.Value));
        lidas.Select(f => f.Lancamentos.Count).Should().Equal(1, 2);
    }

    [Theory, DomainAutoData]
    public void TemFaturaFechada_Quando_TransacaoEfetivadaDeFaturaFechadaNoPeriodo_Deve_SerVerdadeiro(Periodo periodo)
    {
        Transaction compra = CriarCompra(CriarFatura(periodo), periodo.Fim);

        FaturasPluggy.TemFaturaFechada(periodo, [compra]).Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void TemFaturaFechada_Quando_PendenteSemFaturaOuForaPeriodo_Deve_SerFalso(Periodo periodo)
    {
        Bill fatura = CriarFatura(periodo);
        Transaction pendente = CriarCompra(fatura, periodo.Inicio);
        pendente.Status = TransactionStatus.PENDING;
        Transaction faturaAberta = CriarCompra(fatura, periodo.Inicio);
        faturaAberta.CreditCardMetadata = null;
        Transaction diaSeguinte = CriarCompra(fatura, periodo.Fim);
        diaSeguinte.Date = InstantesPluggy.ObterEmBrasilia(periodo.Fim.AddDays(1), hora: 0, minuto: 0);

        FaturasPluggy.TemFaturaFechada(periodo, [pendente, faturaAberta, diaSeguinte]).Should().BeFalse();
    }

    /// <summary>A fatura que fecha no fim do período e vence dias depois, como as datas puras da Pluggy.</summary>
    private static Bill CriarFatura(Periodo periodo)
    {
        return new Bill
        {
            Id = Guid.NewGuid().ToString(),
            BillClosingDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Fim),
            DueDate = InstantesPluggy.ObterMeiaNoiteUtc(periodo.Fim.AddDays(DiasFechamentoAteVencimento)),
        };
    }

    /// <summary>A compra à vista efetivada da fatura, lançada ao meio-dia de Brasília do dia.</summary>
    private static Transaction CriarCompra(Bill fatura, DateOnly dia)
    {
        return new Transaction
        {
            Id = Guid.NewGuid(),
            Status = TransactionStatus.POSTED,
            Date = InstantesPluggy.ObterEmBrasilia(dia, hora: 12, minuto: 0),
            Amount = 10,
            DescriptionRaw = Guid.NewGuid().ToString(),
            CreditCardMetadata = new TransactionCreditCardMetadata { BillId = fatura.Id, CardNumber = FinalCartao },
        };
    }

    private static FalhaOpenFinance CriarRespostaInvalida(string mensagem) => new(TipoFalhaOpenFinance.RespostaInvalida, mensagem);
}
