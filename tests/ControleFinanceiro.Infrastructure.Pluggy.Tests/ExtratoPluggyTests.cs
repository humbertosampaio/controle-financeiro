using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Tests;

public sealed class ExtratoPluggyTests
{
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

    private static Transaction CriarEfetivada(DateTime data, string descricao) =>
        new() { Id = Guid.NewGuid(), Status = TransactionStatus.POSTED, Date = data, Amount = -10, DescriptionRaw = descricao };
}
