using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.OpenFinance;
using CSharpFunctionalExtensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Tests;

public sealed class ExtratoPluggyTests
{
    private const string CpfMascarado = "***.456.789-**";
    private const string OperacaoAplicacao = "RESGATE_APLIC_FINANCEIRA";
    private const string OperacaoRendimentoAplicacao = "RENDIMENTO_APLIC_FINANCEIRA";
    private const string CategoriaJurosEDividendos = "03060000";
    private const string CategoriaInvestimentoAutomatico = "03010000";
    private const string CategoriaInvestimentos = "03000000";

    [Theory, DomainAutoData]
    public void Criar_Deve_CriarOExtratoDaContaNoPeriodo(ContaOpenFinance conta, Periodo periodo)
    {
        Extrato extrato = ExtratoPluggy.Criar(conta, periodo, transacoes: []).Value;

        extrato.Banco.Should().Be(conta.Banco);
        extrato.TipoConta.Should().Be(conta.TipoConta);
        extrato.SufixoConta.Should().Be(conta.SufixoConta);
        extrato.Periodo.Should().Be(periodo);
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_LerOValorComOSinalDoExtratoEADescricaoComoContraparte(ContaOpenFinance conta, Periodo periodo, string descricao)
    {
        Transaction transacao = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao);
        transacao.Amount = -123.45;

        LancamentoConta lancamento = ExtratoPluggy.Criar(conta, periodo, [transacao]).Value.Lancamentos.Single();

        lancamento.Valor.Should().Be((Reais)(-123.45m));
        lancamento.Descricao.Should().Be((TextoObrigatorio)descricao);
        lancamento.Contraparte.Should().Be(Contraparte.DoTexto((TextoObrigatorio)descricao));
        lancamento.Hora.Should().BeNull();
        lancamento.CategoriaBanco.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ValorDoubleSemCentavosExatos_Deve_ArredondarEmCentavos(ContaOpenFinance conta, Periodo periodo, string descricao)
    {
        Transaction transacao = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao);
        transacao.Amount = 0.1 + 0.2;

        LancamentoConta lancamento = ExtratoPluggy.Criar(conta, periodo, [transacao]).Value.Lancamentos.Single();

        lancamento.Valor.Should().Be((Reais)0.30m);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_LancamentoNasPontasPeriodoEmBrasilia_Deve_IncluirComODiaDeBrasilia(
        ContaOpenFinance conta,
        Periodo periodo,
        string descricao)
    {
        Transaction primeiroInstante = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 0, minuto: 0), descricao);
        Transaction ultimoInstante = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Fim, hora: 23, minuto: 59), descricao);

        Extrato extrato = ExtratoPluggy.Criar(conta, periodo, [primeiroInstante, ultimoInstante]).Value;

        extrato.Lancamentos.Select(l => l.Data).Should().Equal(periodo.Inicio, periodo.Fim);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_LancamentoForaPeriodoEmBrasilia_Deve_DeixarDeFora(ContaOpenFinance conta, Periodo periodo, string descricao)
    {
        Transaction vespera = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio.AddDays(-1), hora: 23, minuto: 59), descricao);
        Transaction diaSeguinte = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Fim.AddDays(1), hora: 0, minuto: 0), descricao);

        Extrato extrato = ExtratoPluggy.Criar(conta, periodo, [vespera, diaSeguinte]).Value;

        extrato.Lancamentos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_TransacaoPendente_Deve_DeixarDeFora(ContaOpenFinance conta, Periodo periodo, string descricao)
    {
        Transaction pendente = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao);
        pendente.Status = TransactionStatus.PENDING;

        Extrato extrato = ExtratoPluggy.Criar(conta, periodo, [pendente]).Value;

        extrato.Lancamentos.Should().BeEmpty();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_IdPluggyMuda_Deve_ManterAIdentidade(ContaOpenFinance conta, Periodo periodo, string descricao)
    {
        Transaction transacao = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao);
        Transaction recriada = CriarEfetivada(transacao.Date, descricao);

        IdentidadeLancamento identidade = ExtratoPluggy.Criar(conta, periodo, [transacao]).Value.Lancamentos.Single().Identidade;
        IdentidadeLancamento identidadeRecriada = ExtratoPluggy.Criar(conta, periodo, [recriada]).Value.Lancamentos.Single().Identidade;

        recriada.Id.Should().NotBe(transacao.Id);
        identidadeRecriada.Should().Be(identidade);
    }

    [Theory]
    [InlineDomainAutoData("")]
    [InlineDomainAutoData("   ")]
    public void Criar_Quando_DescricaoEmBranco_Deve_Falhar(string descricao, ContaOpenFinance conta, Periodo periodo)
    {
        Transaction transacao = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao);

        Result<Extrato, FalhaOpenFinance> result = ExtratoPluggy.Criar(conta, periodo, [transacao]);

        result.Should().FailWith(new FalhaOpenFinance(TipoFalhaOpenFinance.RespostaInvalida, "Uma transação da Pluggy não tem descrição."));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SaidaParaOMesmoDocumento_Deve_LerAMesmaTitularidadeEOBancoDoRecebedor(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Ispb ispbPagador,
        Ispb ispbRecebedor)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispbPagador),
            CriarParticipante(cpfTitular, ispbRecebedor));

        Contraparte contraparte = LerContraparte(conta, periodo, transacao);

        contraparte.Should().Be(Contraparte.DeMesmaTitularidade((TextoObrigatorio)transacao.DescriptionRaw, ispbRecebedor));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_EntradaDoMesmoDocumento_Deve_LerAMesmaTitularidadeEOBancoDoPagador(
        ContaOpenFinance conta,
        Periodo periodo,
        Cnpj cnpjTitular,
        Ispb ispbPagador,
        Ispb ispbRecebedor)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: 10,
            CriarParticipante(cnpjTitular, ispbPagador),
            CriarParticipante(cnpjTitular, ispbRecebedor));

        Contraparte contraparte = LerContraparte(conta, periodo, transacao);

        contraparte.Should().Be(Contraparte.DeMesmaTitularidade((TextoObrigatorio)transacao.DescriptionRaw, ispbPagador));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ApenasUmDocumentoVemComMascara_Deve_LerAMesmaTitularidade(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Ispb ispb)
    {
        string digitos = cpfTitular;
        string documentoComMascara = $"{digitos[..3]}.{digitos[3..6]}.{digitos[6..9]}-{digitos[9..]}";
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(documentoComMascara, ispb));

        LerContraparte(conta, periodo, transacao).Titularidade.Should().Be(Titularidade.Mesma);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DocumentosDiferentes_Deve_LerOutraTitularidadeSemOBanco(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Cpf cpfTerceiro,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(cpfTerceiro, ispb));

        Contraparte contraparte = LerContraparte(conta, periodo, transacao);

        contraparte.Should().Be(Contraparte.DeOutraTitularidade((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory]
    [InlineDomainAutoData(null)]
    [InlineDomainAutoData("")]
    [InlineDomainAutoData(CpfMascarado)]
    [InlineDomainAutoData("11111111111")]
    public void Criar_Quando_DocumentoContraparteIlegivel_Deve_DeixarATitularidadeNaoInformada(
        string? documentoIlegivel,
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(documentoIlegivel, ispb));

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_DocumentoTitularIlegivel_Deve_DeixarATitularidadeNaoInformada(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf documento,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(CpfMascarado, ispb),
            CriarParticipante(documento, ispb));

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_OsDoisDocumentosComAMesmaMascara_Deve_DeixarATitularidadeNaoInformada(
        ContaOpenFinance conta,
        Periodo periodo,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(CpfMascarado, ispb),
            CriarParticipante(CpfMascarado, ispb));

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    /// <summary>O CNPJ sem os três dígitos mascarados tem a quantidade de dígitos de um CPF, e aqui também os verificadores.</summary>
    [Theory, DomainAutoData]
    public void Criar_Quando_CnpjMascaradoPassariaPorCpf_Deve_DeixarATitularidadeNaoInformada(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Cpf cpfAparente,
        Ispb ispb)
    {
        string digitos = cpfAparente;
        string cnpjMascarado = $"{digitos[..2]}.***.{digitos[2..5]}/{digitos[5..9]}-{digitos[9..]}";
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(cnpjMascarado, ispb));

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ParticipanteSemDocumento_Deve_DeixarATitularidadeNaoInformada(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            new TransactionPaymentParticipant { RoutingNumberISPB = ispb });

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SemUmDosParticipantes_Deve_DeixarATitularidadeNaoInformada(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(periodo, valor: -10, CriarParticipante(cpfTitular, ispb), recebedor: null);

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ValorZero_Deve_DeixarATitularidadeNaoInformada(
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular,
        Ispb ispb)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: 0,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(cpfTitular, ispb));

        LerContraparte(conta, periodo, transacao).Should().Be(Contraparte.DoTexto((TextoObrigatorio)transacao.DescriptionRaw));
    }

    [Theory]
    [InlineDomainAutoData(null)]
    [InlineDomainAutoData("")]
    [InlineDomainAutoData("1234567")]
    [InlineDomainAutoData("1234567A")]
    public void Criar_Quando_IspbAusenteOuMalformado_Deve_LerAMesmaTitularidadeSemOBanco(
        string? ispb,
        ContaOpenFinance conta,
        Periodo periodo,
        Cpf cpfTitular)
    {
        Transaction transacao = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(cpfTitular, ispb));

        Contraparte contraparte = LerContraparte(conta, periodo, transacao);

        contraparte.Should().Be(Contraparte.DeMesmaTitularidade((TextoObrigatorio)transacao.DescriptionRaw, ispb: null));
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ReleituraInformaATitularidade_Deve_ManterAIdentidade(ContaOpenFinance conta, Periodo periodo, Cpf cpfTitular, Ispb ispb)
    {
        Transaction transacaoComPaymentData = CriarComParticipantes(
            periodo,
            valor: -10,
            CriarParticipante(cpfTitular, ispb),
            CriarParticipante(cpfTitular, ispb));
        Transaction transacaoSemPaymentData = CriarEfetivada(transacaoComPaymentData.Date, transacaoComPaymentData.DescriptionRaw);

        LancamentoConta lancamento = LerLancamento(conta, periodo, transacaoSemPaymentData);
        LancamentoConta lancamentoRelido = LerLancamento(conta, periodo, transacaoComPaymentData);

        lancamentoRelido.Contraparte.Should().NotBe(lancamento.Contraparte);
        lancamentoRelido.Identidade.Should().Be(lancamento.Identidade);
    }

    [Theory]
    [InlineDomainAutoData(OperacaoAplicacao, CategoriaJurosEDividendos)]
    [InlineDomainAutoData(OperacaoAplicacao, CategoriaInvestimentoAutomatico)]
    [InlineDomainAutoData(OperacaoRendimentoAplicacao, null)]
    [InlineDomainAutoData(OperacaoRendimentoAplicacao, CategoriaInvestimentos)]
    public void Criar_Quando_EntradaDeRendimento_Deve_LerORendimento(
        string operacao,
        string? categoria,
        ContaOpenFinance conta,
        Periodo periodo)
    {
        Transaction transacao = CriarComOperacao(periodo, valor: 10, operacao, categoria);

        LerLancamento(conta, periodo, transacao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.Rendimento);
    }

    [Theory]
    [InlineDomainAutoData(CategoriaInvestimentos)]
    [InlineDomainAutoData(null)]
    public void Criar_Quando_EntradaDeAplicacaoSemCategoriaDeRendimento_Deve_LerOCapital(
        string? categoria,
        ContaOpenFinance conta,
        Periodo periodo)
    {
        Transaction transacao = CriarComOperacao(periodo, valor: 10, OperacaoAplicacao, categoria);

        LerLancamento(conta, periodo, transacao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.Capital);
    }

    [Theory]
    [InlineDomainAutoData(OperacaoAplicacao, CategoriaInvestimentos)]
    [InlineDomainAutoData(OperacaoAplicacao, CategoriaInvestimentoAutomatico)]
    [InlineDomainAutoData(OperacaoRendimentoAplicacao, CategoriaJurosEDividendos)]
    public void Criar_Quando_SaidaDeAplicacao_Deve_LerOCapital(
        string operacao,
        string categoria,
        ContaOpenFinance conta,
        Periodo periodo)
    {
        Transaction transacao = CriarComOperacao(periodo, valor: -10, operacao, categoria);

        LerLancamento(conta, periodo, transacao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.Capital);
    }

    [Theory]
    [InlineDomainAutoData("PIX")]
    [InlineDomainAutoData(null)]
    public void Criar_Quando_OperacaoNaoEhDeAplicacao_Deve_DeixarNaoInformadaMesmoComCategoriaDeInvestimento(
        string? operacao,
        ContaOpenFinance conta,
        Periodo periodo)
    {
        Transaction transacao = CriarComOperacao(periodo, valor: 10, operacao, CategoriaJurosEDividendos);

        LerLancamento(conta, periodo, transacao).OperacaoInvestimento.Should().Be(OperacaoInvestimento.NaoInformada);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ReleituraInformaAOperacaoInvestimento_Deve_ManterAIdentidade(ContaOpenFinance conta, Periodo periodo)
    {
        Transaction transacaoSemOperacao = CriarComOperacao(periodo, valor: 10, operacao: null, categoria: null);
        Transaction transacaoComOperacao = CriarComOperacao(periodo, valor: 10, OperacaoAplicacao, CategoriaJurosEDividendos);

        LancamentoConta lancamento = LerLancamento(conta, periodo, transacaoSemOperacao);
        LancamentoConta lancamentoRelido = LerLancamento(conta, periodo, transacaoComOperacao);

        lancamentoRelido.OperacaoInvestimento.Should().NotBe(lancamento.OperacaoInvestimento);
        lancamentoRelido.Identidade.Should().Be(lancamento.Identidade);
    }

    private static Transaction CriarComOperacao(Periodo periodo, double valor, string? operacao, string? categoria)
    {
        Transaction transacao = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao: "Movimento");
        transacao.Amount = valor;
        transacao.OperationType = operacao;
        transacao.CategoryId = categoria;

        return transacao;
    }

    private static Contraparte LerContraparte(ContaOpenFinance conta, Periodo periodo, Transaction transacao) =>
        LerLancamento(conta, periodo, transacao).Contraparte;

    private static LancamentoConta LerLancamento(ContaOpenFinance conta, Periodo periodo, Transaction transacao) =>
        ExtratoPluggy.Criar(conta, periodo, [transacao]).Value.Lancamentos.Single();

    private static Transaction CriarComParticipantes(
        Periodo periodo,
        double valor,
        TransactionPaymentParticipant? pagador,
        TransactionPaymentParticipant? recebedor)
    {
        Transaction transacao = CriarEfetivada(InstantesPluggy.ObterEmBrasilia(periodo.Inicio, hora: 12, minuto: 0), descricao: "Pix");
        transacao.Amount = valor;
        transacao.PaymentData = new TransactionPaymentData { Payer = pagador, Receiver = recebedor };

        return transacao;
    }

    private static TransactionPaymentParticipant CriarParticipante(string? documento, string? ispb) =>
        new() { DocumentNumber = new Document { Value = documento }, RoutingNumberISPB = ispb };

    private static Transaction CriarEfetivada(DateTime data, string descricao) =>
        new() { Id = Guid.NewGuid(), Status = TransactionStatus.POSTED, Date = data, Amount = -10, DescriptionRaw = descricao };
}
