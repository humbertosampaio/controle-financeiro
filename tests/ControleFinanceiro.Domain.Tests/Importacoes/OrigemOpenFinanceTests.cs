using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class OrigemOpenFinanceTests
{
    [Theory, DomainAutoData]
    public void Equals_Quando_ContasComMesmosCampos_Deve_SerIgual(
        Banco banco,
        ReferenciaOpenFinance referencia,
        TipoConta tipoConta,
        SufixoConta sufixoConta)
    {
        ContaOpenFinance conta = ContaOpenFinance.Criar(banco, referencia, tipoConta, sufixoConta);

        ContaOpenFinance outraConta = ContaOpenFinance.Criar(banco, referencia, tipoConta, sufixoConta);

        outraConta.Should().Be(conta);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_ContasComOutroSufixo_Deve_SerDiferente(
        Banco banco,
        ReferenciaOpenFinance referencia,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        SufixoConta outroSufixoConta)
    {
        ContaOpenFinance conta = ContaOpenFinance.Criar(banco, referencia, tipoConta, sufixoConta);

        ContaOpenFinance contaOutroSufixo = ContaOpenFinance.Criar(banco, referencia, tipoConta, outroSufixoConta);

        contaOutroSufixo.Should().NotBe(conta);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_ContaECartaoComMesmaReferencia_Deve_SerDiferente(
        Banco banco,
        ReferenciaOpenFinance referencia,
        TipoConta tipoConta,
        SufixoConta sufixoConta)
    {
        ContaOpenFinance conta = ContaOpenFinance.Criar(banco, referencia, tipoConta, sufixoConta);

        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal: null, sufixosAdicionais: []);

        cartao.Should().NotBe(conta);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_CartaoComMesmosFinais_Deve_SerIgual(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao sufixoPrincipal,
        SufixoCartao[] sufixosAdicionais)
    {
        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, sufixosAdicionais);

        CartaoOpenFinance outro = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, sufixosAdicionais);

        outro.Should().Be(cartao);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_CartaoComOutroPrincipal_Deve_SerDiferente(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao sufixoPrincipal,
        SufixoCartao outroSufixoPrincipal,
        SufixoCartao[] sufixosAdicionais)
    {
        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, sufixosAdicionais);

        CartaoOpenFinance outro = CartaoOpenFinance.Criar(banco, referencia, outroSufixoPrincipal, sufixosAdicionais);

        outro.Should().NotBe(cartao);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_PrincipalPassaAAdicional_Deve_SerDiferente(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao sufixo)
    {
        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(banco, referencia, sufixo, sufixosAdicionais: []);

        CartaoOpenFinance outro = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal: null, [sufixo]);

        outro.Should().NotBe(cartao);
    }

    [Theory, DomainAutoData]
    public void ObterPapel_Quando_FinalDoPrincipal_Deve_SerPrincipal(Banco banco, ReferenciaOpenFinance referencia, SufixoCartao sufixo)
    {
        CartaoOpenFinance sut = CartaoOpenFinance.Criar(banco, referencia, sufixo, sufixosAdicionais: []);

        sut.ObterPapel(sufixo).Should().Be(PapelCartao.Principal);
    }

    [Theory, DomainAutoData]
    public void ObterPapel_Quando_FinalAdicional_Deve_SerAdicional(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao sufixoPrincipal,
        SufixoCartao sufixo)
    {
        CartaoOpenFinance sut = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, [sufixo]);

        sut.ObterPapel(sufixo).Should().Be(PapelCartao.Adicional);
    }

    [Theory, DomainAutoData]
    public void ObterPapel_Quando_FinalForaDaFonte_Deve_SerAClassificar(
        Banco banco,
        ReferenciaOpenFinance referencia,
        SufixoCartao sufixoPrincipal,
        SufixoCartao sufixoAdicional,
        SufixoCartao sufixo)
    {
        CartaoOpenFinance sut = CartaoOpenFinance.Criar(banco, referencia, sufixoPrincipal, [sufixoAdicional]);

        sut.ObterPapel(sufixo).Should().Be(PapelCartao.AClassificar);
    }
}
