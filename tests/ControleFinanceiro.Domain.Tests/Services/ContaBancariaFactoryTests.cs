using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Domain.Tests.Services;

public sealed class ContaBancariaFactoryTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_PrimeiraConta_Deve_CriarAContaDoUsuario(
        IdUsuario idUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Criar(idUsuario, contasDoUsuario: [], banco, tipo, sufixo);

        ContaBancaria conta = result.Should().Succeed().Subject;
        conta.IdUsuario.Should().Be(idUsuario);
        conta.Banco.Should().Be(banco);
        conta.Tipo.Should().Be(tipo);
        conta.Sufixo.Should().Be(sufixo);
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_NomearPeloTipoBancoESufixo(IdUsuario idUsuario)
    {
        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Criar(
            idUsuario, contasDoUsuario: [], Banco.C6, TipoConta.ContaPoupanca, (SufixoConta)"123X");

        result.Should().Succeed().Which.Apelido.Value.Should().Be("Conta poupança C6 Bank final 123X");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_MesmoSufixoEmOutroBanco_Deve_CriarAConta(
        [Frozen] IdUsuario idUsuario,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Criar(idUsuario, [existente], outroBanco, tipo, sufixo);

        result.Should().Succeed().Which.Banco.Should().Be(outroBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBanco_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Criar(idUsuario, [existente], banco, tipo, sufixo);

        result.Should().Fail()
            .Which.Should().BeOfType<ErroContaJaCadastrada>()
            .Which.Descricao.Should().Be($"O usuário já tem uma conta {banco.Name} com final {sufixo}.");
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_SufixoRepetidoNoMesmoBancoComOutroTipo_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        TipoConta outroTipo = TipoConta.List.First(t => t != existente.Tipo);

        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Criar(idUsuario, [existente], banco, outroTipo, sufixo);

        result.Should().Fail().Which.Should().BeOfType<ErroContaJaCadastrada>();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_ListaComContaDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        ContaBancaria contaDeOutroUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        Action act = () => ContaBancariaFactory.Criar(idUsuario, [contaDeOutroUsuario], banco, tipo, sufixo);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_SemContaNoBancoComOSufixo_Deve_RetornarVazio(
        IdUsuario idUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        Result<Maybe<ContaBancaria>, Erro> result = ContaBancariaFactory.ObterDoFinal(idUsuario, contasDoUsuario: [], banco, tipo, sufixo);

        result.Should().Succeed().Which.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_ContaComMesmoBancoSufixoETipo_Deve_RetornarAConta(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Result<Maybe<ContaBancaria>, Erro> result = ContaBancariaFactory.ObterDoFinal(idUsuario, [existente], banco, tipo, sufixo);

        result.Should().Succeed().Which.Should().HaveValue(existente);
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_MesmoSufixoEmOutroBanco_Deve_RetornarVazio(
        [Frozen] IdUsuario idUsuario,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<Maybe<ContaBancaria>, Erro> result = ContaBancariaFactory.ObterDoFinal(idUsuario, [existente], outroBanco, tipo, sufixo);

        result.Should().Succeed().Which.Should().HaveNoValue();
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_ContaComMesmoBancoESufixoDeOutroTipo_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        TipoConta outroTipo = TipoConta.List.First(t => t != existente.Tipo);

        Result<Maybe<ContaBancaria>, Erro> result = ContaBancariaFactory.ObterDoFinal(idUsuario, [existente], banco, outroTipo, sufixo);

        ErroContaDeOutroTipo erro = result.Should().Fail().Which.Should().BeOfType<ErroContaDeOutroTipo>().Subject;
        erro.TipoExistente.Should().Be(existente.Tipo);
        erro.Descricao.Should().Be(
            $"O usuário já tem uma conta {banco.Name} com final {sufixo}, mas do tipo {existente.Tipo.Name}.");
    }

    [Theory, DomainAutoData]
    public void ObterDoFinal_Quando_ListaComContaDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        ContaBancaria contaDeOutroUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        Action act = () => ContaBancariaFactory.ObterDoFinal(idUsuario, [contaDeOutroUsuario], banco, tipo, sufixo);

        act.Should().ThrowExactly<ArgumentException>();
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_SemContaNoBancoComOSufixo_Deve_RetornarFalha(
        IdUsuario idUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Obter(idUsuario, contasDoUsuario: [], banco, tipo, sufixo);

        result.Should().Fail().Which.Should().BeSameAs(ErroContaNaoResolvida.Instancia);
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_ContaComMesmoBancoSufixoETipo_Deve_RetornarAConta(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Obter(idUsuario, [existente], banco, tipo, sufixo);

        result.Should().Succeed().Which.Should().BeSameAs(existente);
    }

    [Theory, DomainAutoData]
    public void Obter_Quando_ContaComMesmoBancoESufixoDeOutroTipo_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        TipoConta outroTipo = TipoConta.List.First(t => t != existente.Tipo);

        Result<ContaBancaria, Erro> result = ContaBancariaFactory.Obter(idUsuario, [existente], banco, outroTipo, sufixo);

        result.Should().Fail().Which.Should().BeOfType<ErroContaDeOutroTipo>();
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_ContaComMesmoBancoSufixoETipo_Deve_RetornarAContaSemCriar(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Result<ContaObtida, Erro> result = ContaBancariaFactory.ObterOuCriar(idUsuario, [existente], banco, tipo, sufixo);

        result.Should().Succeed().Which.Should().Be(new ContaObtida(existente, Criada: false));
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_SemContaNoBancoComOSufixo_Deve_CriarAContaDoExtrato(
        [Frozen] IdUsuario idUsuario,
        [Frozen] TipoConta tipo,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        Banco outroBanco = Banco.List.First(b => b != existente.Banco);

        Result<ContaObtida, Erro> result = ContaBancariaFactory.ObterOuCriar(idUsuario, [existente], outroBanco, tipo, sufixo);

        ContaObtida obtida = result.Should().Succeed().Subject;
        obtida.Criada.Should().BeTrue();
        obtida.Conta.IdUsuario.Should().Be(idUsuario);
        obtida.Conta.Banco.Should().Be(outroBanco);
        obtida.Conta.Tipo.Should().Be(tipo);
        obtida.Conta.Sufixo.Should().Be(sufixo);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_CriaAConta_Deve_NomearPeloTipoBancoESufixo(IdUsuario idUsuario)
    {
        Result<ContaObtida, Erro> result = ContaBancariaFactory.ObterOuCriar(
            idUsuario, contasDoUsuario: [], Banco.C6, TipoConta.ContaPoupanca, (SufixoConta)"123X");

        result.Should().Succeed().Which.Conta.Apelido.Value.Should().Be("Conta poupança C6 Bank final 123X");
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_ContaComMesmoBancoESufixoDeOutroTipo_Deve_RetornarFalha(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Banco banco,
        [Frozen] SufixoConta sufixo,
        ContaBancaria existente)
    {
        TipoConta outroTipo = TipoConta.List.First(t => t != existente.Tipo);

        Result<ContaObtida, Erro> result = ContaBancariaFactory.ObterOuCriar(idUsuario, [existente], banco, outroTipo, sufixo);

        result.Should().Fail().Which.Should().BeOfType<ErroContaDeOutroTipo>()
            .Which.TipoExistente.Should().Be(existente.Tipo);
    }

    [Theory, DomainAutoData]
    public void ObterOuCriar_Quando_ListaComContaDeOutroUsuario_Deve_LancarExcecao(
        IdUsuario idUsuario,
        ContaBancaria contaDeOutroUsuario,
        Banco banco,
        TipoConta tipo,
        SufixoConta sufixo)
    {
        Action act = () => ContaBancariaFactory.ObterOuCriar(idUsuario, [contaDeOutroUsuario], banco, tipo, sufixo);

        act.Should().ThrowExactly<ArgumentException>();
    }
}
