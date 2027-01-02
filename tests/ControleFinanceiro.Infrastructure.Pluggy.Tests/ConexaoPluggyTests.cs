using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.OpenFinance;
using CSharpFunctionalExtensions;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Tests;

public sealed class ConexaoPluggyTests
{
    /// <summary>Os ids dos conectores na Pluggy, copiados literais: são contrato com ela.</summary>
    private const long ConectorC6 = 626;
    private const long ConectorMercadoPago = 606;
    private const long ConectorDesconhecido = 1;

    private const AccountType TipoContaDesconhecido = (AccountType)99;
    private const ItemStatus SituacaoItemDesconhecida = (ItemStatus)99;

    [Fact]
    public void Criar_Quando_ContaCorrenteContaPoupancaECartao_Deve_CriarAsOrigensNaOrdem()
    {
        Account corrente = CriarContaBanco(AccountSubtype.CHECKING_ACCOUNT, "1234-5");
        Account poupanca = CriarContaBanco(AccountSubtype.SAVINGS_ACCOUNT, "98765");
        Account cartao = CriarCartao("1111 22** **** 1234", "**** 5678");

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6), [corrente, poupanca, cartao]).Value;

        conexao.Banco.Should().Be(Banco.C6);
        conexao.Origens.Should().Equal(
            ContaOpenFinance.Criar(Banco.C6, ObterReferencia(corrente), TipoConta.ContaCorrente, (SufixoConta)"2345"),
            ContaOpenFinance.Criar(Banco.C6, ObterReferencia(poupanca), TipoConta.ContaPoupanca, (SufixoConta)"8765"),
            CartaoOpenFinance.Criar(Banco.C6, ObterReferencia(cartao), (SufixoCartao)"1234", [(SufixoCartao)"5678"]));
    }

    [Fact]
    public void Criar_Quando_ConectorMercadoPago_Deve_SerDoBancoMercadoPago()
    {
        Account cartao = CriarCartao();

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorMercadoPago), [cartao]).Value;

        conexao.Banco.Should().Be(Banco.MercadoPago);
        conexao.Origens.Should().Equal(CartaoOpenFinance.Criar(Banco.MercadoPago, ObterReferencia(cartao), (SufixoCartao)"1234", sufixosAdicionais: []));
    }

    [Fact]
    public void Criar_Quando_CartaoSemNumeroNemAdicionais_Deve_CriarOCartaoSemFinais()
    {
        Account cartao = CriarCartao(numero: null);

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6), [cartao]).Value;

        conexao.Origens.Should().Equal(CartaoOpenFinance.Criar(Banco.C6, ObterReferencia(cartao), sufixoPrincipal: null, sufixosAdicionais: []));
    }

    [Fact]
    public void Criar_Quando_CartaoComVariosAdicionais_Deve_LerOsFinaisNaOrdem()
    {
        Account cartao = CriarCartao("1234", "**** 5678", "9012", "3456");

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6), [cartao]).Value;

        conexao.Origens.Cast<CartaoOpenFinance>().Single().SufixosAdicionais.Should().Equal(
            (SufixoCartao)"5678",
            (SufixoCartao)"9012",
            (SufixoCartao)"3456");
    }

    [Fact]
    public void Criar_Quando_NumeroCartaoSemQuatroDigitos_Deve_FalharSemCitarONumero()
    {
        Account cartao = CriarCartao("**3");

        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorC6), [cartao]);

        result.Should().FailWith(CriarRespostaInvalida("O número de um cartão da Pluggy não tem o formato esperado."));
    }

    [Fact]
    public void Criar_Quando_AdicionalSemNumero_Deve_DeixarOAdicionalDeFora()
    {
        Account cartao = CriarCartao("1234", null, "5678");

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6), [cartao]).Value;

        conexao.Origens.Cast<CartaoOpenFinance>().Single().SufixosAdicionais.Should().Equal((SufixoCartao)"5678");
    }

    [Fact]
    public void Criar_Quando_NumeroAdicionalSemQuatroDigitos_Deve_FalharSemCitarONumero()
    {
        Account cartao = CriarCartao("1234", "**3");

        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorC6), [cartao]);

        result.Should().FailWith(CriarRespostaInvalida("O número de um cartão adicional da Pluggy não tem o formato esperado."));
    }

    [Fact]
    public void Criar_Quando_NumeroContaComSeparadoresEVerificador_Deve_LerOsQuatroUltimosCaracteres()
    {
        Account[] contas =
        [
            CriarContaBanco(AccountSubtype.CHECKING_ACCOUNT, "0001234-5"),
            CriarContaBanco(AccountSubtype.CHECKING_ACCOUNT, "00.123.456-x"),
            CriarContaBanco(AccountSubtype.CHECKING_ACCOUNT, "12345 6"),
        ];

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6), contas).Value;

        conexao.Origens.Cast<ContaOpenFinance>().Select(c => c.SufixoConta).Should().Equal(
            (SufixoConta)"2345",
            (SufixoConta)"456X",
            (SufixoConta)"3456");
    }

    [Theory]
    [InlineData("12-3")]
    [InlineData("")]
    [InlineData(null)]
    public void Criar_Quando_NumeroContaSemQuatroCaracteres_Deve_FalharSemCitarONumero(string? numero)
    {
        Account conta = CriarContaBanco(AccountSubtype.CHECKING_ACCOUNT, numero);

        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorC6), [conta]);

        result.Should().FailWith(CriarRespostaInvalida("O número de uma conta da Pluggy não tem o formato esperado."));
    }

    [Fact]
    public void Criar_Quando_ConectorDesconhecido_Deve_Falhar()
    {
        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorDesconhecido), [CriarCartao()]);

        result.Should().FailWith(CriarRespostaInvalida("Uma conexão configurada é de um banco que o app não conhece."));
    }

    [Fact]
    public void Criar_Quando_SubtipoContaBancoDesconhecido_Deve_Falhar()
    {
        Account conta = CriarContaBanco(AccountSubtype.CREDIT_CARD, "12345");

        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorC6), [conta]);

        result.Should().FailWith(CriarRespostaInvalida("Uma conta do banco na Pluggy tem um subtipo que a leitura não conhece."));
    }

    [Fact]
    public void Criar_Quando_TipoContaDesconhecido_Deve_Falhar()
    {
        Account conta = CriarContaBanco(AccountSubtype.CHECKING_ACCOUNT, "12345");
        conta.Type = TipoContaDesconhecido;

        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorC6), [conta]);

        result.Should().FailWith(CriarRespostaInvalida("Uma conta da Pluggy tem um tipo que a leitura não conhece."));
    }

    [Fact]
    public void Criar_Quando_ItemAtualizadoComSucessoParcial_Deve_SerAtualizadaParcialmente()
    {
        Item item = CriarItem(ConectorC6, ItemStatus.UPDATED);
        item.ExecutionStatus = "PARTIAL_SUCCESS";

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(item, contas: []).Value;

        conexao.Situacao.Should().Be(SituacaoConexaoOpenFinance.AtualizadaParcialmente);
    }

    [Fact]
    public void Criar_Quando_ItemAtualizadoComSucesso_Deve_SerAtualizada()
    {
        Item item = CriarItem(ConectorC6, ItemStatus.UPDATED);
        item.ExecutionStatus = "SUCCESS";

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(item, contas: []).Value;

        conexao.Situacao.Should().Be(SituacaoConexaoOpenFinance.Atualizada);
    }

    [Theory]
    [InlineData(ItemStatus.UPDATED)]
    [InlineData(ItemStatus.OUTDATED)]
    [InlineData(ItemStatus.LOGIN_ERROR)]
    public void Criar_Quando_ConsentimentoVencido_Deve_SerExpirada(ItemStatus status)
    {
        Item item = CriarItem(ConectorC6, status);
        item.ExecutionStatus = "USER_AUTHORIZATION_EXPIRED";

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(item, contas: []).Value;

        conexao.Situacao.Should().Be(SituacaoConexaoOpenFinance.Expirada);
    }

    [Theory]
    [InlineData(ItemStatus.UPDATING)]
    [InlineData(ItemStatus.CREATED)]
    public void Criar_Quando_ItemAtualizandoOuSemPrimeiraAtualizacao_Deve_SerAtualizando(ItemStatus status)
    {
        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6, status), contas: []).Value;

        conexao.Situacao.Should().Be(SituacaoConexaoOpenFinance.Atualizando);
    }

    [Fact]
    public void Criar_Quando_ItemDesatualizado_Deve_SerDesatualizada()
    {
        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6, ItemStatus.OUTDATED), contas: []).Value;

        conexao.Situacao.Should().Be(SituacaoConexaoOpenFinance.Desatualizada);
    }

    [Theory]
    [InlineData(ItemStatus.LOGIN_ERROR)]
    [InlineData(ItemStatus.WAITING_USER_INPUT)]
    public void Criar_Quando_ItemPedeAcaoUsuario_Deve_SerExpirada(ItemStatus status)
    {
        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6, status), contas: []).Value;

        conexao.Situacao.Should().Be(SituacaoConexaoOpenFinance.Expirada);
    }

    [Fact]
    public void Criar_Quando_SituacaoItemDesconhecida_Deve_Falhar()
    {
        Result<ConexaoOpenFinance, FalhaOpenFinance> result = ConexaoPluggy.Criar(CriarItem(ConectorC6, SituacaoItemDesconhecida), contas: []);

        result.Should().FailWith(CriarRespostaInvalida("Uma conexão da Pluggy está numa situação que a leitura não conhece."));
    }

    [Fact]
    public void Criar_Quando_ConsentimentoVenceDepoisDas21hBrasilia_Deve_VencerNoDiaDeBrasilia()
    {
        DateOnly diaBrasilia = new(2026, 5, 10);
        Item item = CriarItem(ConectorC6);
        item.ConsentExpiresAt = InstantesPluggy.ObterEmBrasilia(diaBrasilia, hora: 22, minuto: 30);

        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(item, contas: []).Value;

        conexao.ConsentimentoVenceEm.Should().Be(diaBrasilia);
    }

    [Fact]
    public void Criar_Quando_ItemSemVencimentoConsentimento_Deve_DeixarOVencimentoVazio()
    {
        ConexaoOpenFinance conexao = ConexaoPluggy.Criar(CriarItem(ConectorC6), contas: []).Value;

        conexao.ConsentimentoVenceEm.Should().BeNull();
    }

    private static Item CriarItem(long idConector, ItemStatus status = ItemStatus.UPDATED) =>
        new() { Id = Guid.NewGuid(), Connector = new Connector { Id = idConector }, Status = status };

    private static Account CriarContaBanco(AccountSubtype subtipo, string? numero) =>
        new() { Id = Guid.NewGuid(), Type = AccountType.BANK, Subtype = subtipo, Number = numero };

    private static Account CriarCartao(string? numero = "1234", params string?[] numerosAdicionais)
    {
        return new Account
        {
            Id = Guid.NewGuid(),
            Type = AccountType.CREDIT,
            Subtype = AccountSubtype.CREDIT_CARD,
            Number = numero,
            CreditData = new CreditAccount
            {
                AdditionalCards = numerosAdicionais.Select(n => new AdditionalCard { Number = n }).ToList(),
            },
        };
    }

    private static ReferenciaOpenFinance ObterReferencia(Account conta) => (ReferenciaOpenFinance)conta.Id.ToString();

    private static FalhaOpenFinance CriarRespostaInvalida(string mensagem) => new(TipoFalhaOpenFinance.RespostaInvalida, mensagem);
}
