using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;

namespace ControleFinanceiro.Domain.Tests.Importacoes;

public sealed class ConexaoOpenFinanceTests
{
    [Theory, DomainAutoData]
    public void Criar_Quando_OrigensMesmoBanco_Deve_GuardarOrigensNaOrdem(
        ReferenciaOpenFinance referenciaCartao,
        ReferenciaOpenFinance outraReferenciaCartao)
    {
        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(Banco.C6, referenciaCartao, sufixoPrincipal: null, sufixosAdicionais: []);
        CartaoOpenFinance outroCartao = CartaoOpenFinance.Criar(Banco.C6, outraReferenciaCartao, sufixoPrincipal: null, sufixosAdicionais: []);

        ConexaoOpenFinance sut = ConexaoOpenFinance.Criar(Banco.C6, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, [cartao, outroCartao]);

        sut.Origens.Should().Equal(cartao, outroCartao);
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_OrigemOutroBanco_Deve_LancarExcecao(ReferenciaOpenFinance referencia)
    {
        CartaoOpenFinance cartaoOutroBanco = CartaoOpenFinance.Criar(Banco.MercadoPago, referencia, sufixoPrincipal: null, sufixosAdicionais: []);

        Func<ConexaoOpenFinance> act = () => ConexaoOpenFinance.Criar(Banco.C6, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, [cartaoOutroBanco]);

        act.Should().ThrowExactly<ArgumentException>().WithParameterName("origens");
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCamposEOrigens_Deve_SerIgual(ReferenciaOpenFinance referenciaCartao)
    {
        CartaoOpenFinance cartao = CartaoOpenFinance.Criar(Banco.C6, referenciaCartao, sufixoPrincipal: null, sufixosAdicionais: []);
        ConexaoOpenFinance conexao = ConexaoOpenFinance.Criar(Banco.C6, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, [cartao]);

        ConexaoOpenFinance outraConexao = ConexaoOpenFinance.Criar(Banco.C6, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, [cartao]);

        outraConexao.Should().Be(conexao);
    }
}
