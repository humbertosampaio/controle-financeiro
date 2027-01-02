using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Contas;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Contas;

public sealed class ContasUsuarioTests
{
    [Theory, DomainAutoData]
    public void Construtor_Quando_MesmoSufixoEmBancosDiferentes_Deve_ReunirNaOrdem(ContaBancaria conta)
    {
        ContaBancaria contaOutroBanco = conta.EmOutroBanco();

        ContasUsuario result = new(conta.IdUsuario, [conta, contaOutroBanco]);

        result.Should().Equal(conta, contaOutroBanco);
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_SufixosDiferentesNoMesmoBanco_Deve_ReunirNaOrdem(ContaBancaria conta, SufixoConta outroSufixo)
    {
        ContaBancaria contaOutroSufixo = conta.OutroFinal(outroSufixo);

        ContasUsuario result = new(conta.IdUsuario, [conta, contaOutroSufixo]);

        result.Should().Equal(conta, contaOutroSufixo);
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_ContaDeOutroUsuario_Deve_LancarExcecao(IdUsuario idUsuario, ContaBancaria contaOutroUsuario)
    {
        Action act = () => _ = new ContasUsuario(idUsuario, [contaOutroUsuario]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("contas")
            .WithMessage("A lista traz um item de outro usuário.*");
    }

    [Theory, DomainAutoData]
    public void Construtor_Quando_BancoESufixoRepetidos_Deve_LancarExcecao(ContaBancaria conta)
    {
        ContaBancaria contaRepetida = conta.ComOutroTipo();

        Action act = () => _ = new ContasUsuario(conta.IdUsuario, [conta, contaRepetida]);

        act.Should().ThrowExactly<ArgumentException>()
            .WithParameterName("contas")
            .WithMessage("Um banco tem mais de uma conta com o mesmo final.*");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiraConta_Deve_CriarAContaDoUsuario(
        IdUsuario idUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        ContasUsuario sut = new(idUsuario, contas: []);

        Result<ContaBancaria, Erro> result = sut.Criar(banco, tipo, sufixo);

        ContaBancaria conta = result.Should().Succeed().Subject;
        conta.IdUsuario.Should().Be(idUsuario);
        conta.Banco.Should().Be(banco);
        conta.Tipo.Should().Be(tipo);
        conta.Sufixo.Should().Be(sufixo);
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_IncluirAContaNaColecao(ContaBancaria existente, SufixoConta outroSufixo)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaBancaria, Erro> result = sut.Criar(existente.Banco, existente.Tipo, outroSufixo);

        sut.Should().Equal(existente, result.Should().Succeed().Subject);
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_NomearPeloTipoBancoESufixo(IdUsuario idUsuario)
    {
        ContasUsuario sut = new(idUsuario, contas: []);

        Result<ContaBancaria, Erro> result = sut.Criar(Banco.C6, TipoConta.ContaPoupanca, (SufixoConta)"123X");

        result.Should().Succeed().Which.Apelido.Value.Should().Be("Conta poupança C6 Bank final 123X");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesmoSufixoEmOutroBanco_Deve_CriarAConta(ContaBancaria existente)
    {
        Banco outroBanco = existente.EmOutroBanco().Banco;
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaBancaria, Erro> result = sut.Criar(outroBanco, existente.Tipo, existente.Sufixo);

        result.Should().Succeed().Which.Banco.Should().Be(outroBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarFalha(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaBancaria, Erro> result = sut.Criar(existente.Banco, existente.Tipo, existente.Sufixo);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroContaJaCadastrada>()
            .Which.Descricao.Should().Be($"O usuário já tem uma conta {existente.Banco.Name} com final {existente.Sufixo}.");
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBancoComOutroTipo_Deve_RetornarFalha(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaBancaria, Erro> result = sut.Criar(existente.Banco, existente.ComOutroTipo().Tipo, existente.Sufixo);

        result.Should().Fail().Which.Should().BeOfType<ErroContaJaCadastrada>();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_SemContaNoBancoComOSufixo_Deve_RetornarVazio(
        IdUsuario idUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        ContasUsuario sut = new(idUsuario, contas: []);

        Result<Maybe<ContaBancaria>, Erro> result = sut.ObterDoFinal(banco, tipo, sufixo);

        result.Should().Succeed().Which.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_ContaComMesmoBancoSufixoETipo_Deve_RetornarAConta(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<Maybe<ContaBancaria>, Erro> result = sut.ObterDoFinal(existente.Banco, existente.Tipo, existente.Sufixo);

        result.Should().Succeed().Which.Should().HaveValue(existente);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_MesmoSufixoEmOutroBanco_Deve_RetornarVazio(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<Maybe<ContaBancaria>, Erro> result = sut.ObterDoFinal(existente.EmOutroBanco().Banco, existente.Tipo, existente.Sufixo);

        result.Should().Succeed().Which.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_ContaComMesmoBancoESufixoDeOutroTipo_Deve_RetornarFalha(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<Maybe<ContaBancaria>, Erro> result = sut.ObterDoFinal(existente.Banco, existente.ComOutroTipo().Tipo, existente.Sufixo);

        ErroContaDeOutroTipo erro = result.Should().Fail().Which.Should().BeOfType<ErroContaDeOutroTipo>().Subject;
        erro.TipoExistente.Should().Be(existente.Tipo);
        erro.Descricao.Should().Be(
            $"O usuário já tem uma conta {existente.Banco.Name} com final {existente.Sufixo}, mas do tipo {existente.Tipo.Name}.");
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_ContaComMesmoBancoSufixoETipo_Deve_RetornarAContaSemCriar(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaObtida, Erro> result = sut.ObterOuCriar(existente.Banco, existente.Tipo, existente.Sufixo);

        result.Should().Succeed().Which.Should().Be(new ContaObtida(existente, Criada: false));
        sut.Should().Equal(existente);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_SemContaNoBancoComOSufixo_Deve_CriarAContaDoExtrato(ContaBancaria existente)
    {
        Banco outroBanco = existente.EmOutroBanco().Banco;
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaObtida, Erro> result = sut.ObterOuCriar(outroBanco, existente.Tipo, existente.Sufixo);

        ContaObtida obtida = result.Should().Succeed().Subject;
        obtida.Criada.Should().BeTrue();
        obtida.Conta.IdUsuario.Should().Be(existente.IdUsuario);
        obtida.Conta.Banco.Should().Be(outroBanco);
        obtida.Conta.Tipo.Should().Be(existente.Tipo);
        obtida.Conta.Sufixo.Should().Be(existente.Sufixo);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_CriaAConta_Deve_IncluirNaColecao(ContaBancaria existente, SufixoConta outroSufixo)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaObtida, Erro> result = sut.ObterOuCriar(existente.Banco, existente.Tipo, outroSufixo);

        sut.Should().Equal(existente, result.Should().Succeed().Subject.Conta);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_CriaAConta_Deve_NomearPeloTipoBancoESufixo(IdUsuario idUsuario)
    {
        ContasUsuario sut = new(idUsuario, contas: []);

        Result<ContaObtida, Erro> result = sut.ObterOuCriar(Banco.C6, TipoConta.ContaPoupanca, (SufixoConta)"123X");

        result.Should().Succeed().Which.Conta.Apelido.Value.Should().Be("Conta poupança C6 Bank final 123X");
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_ContaComMesmoBancoESufixoDeOutroTipo_Deve_RetornarFalha(ContaBancaria existente)
    {
        ContasUsuario sut = existente.MontarContasUsuario();

        Result<ContaObtida, Erro> result = sut.ObterOuCriar(existente.Banco, existente.ComOutroTipo().Tipo, existente.Sufixo);

        result.Should().Fail().Which.Should().BeOfType<ErroContaDeOutroTipo>()
            .Which.TipoExistente.Should().Be(existente.Tipo);
    }
}
