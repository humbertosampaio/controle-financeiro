using AutoFixture.Xunit2;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using CSharpFunctionalExtensions;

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

    [Theory, DomainAutoData]
    public void Contas_Deve_TrazerApenasAsContasNaOrdem(
        [Frozen] Banco banco,
        ContaOpenFinance conta,
        CartaoOpenFinance cartao,
        ContaOpenFinance outraConta)
    {
        ConexaoOpenFinance sut = ConexaoOpenFinance.Criar(banco, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, [conta, cartao, outraConta]);

        sut.Contas.Should().Equal(conta, outraConta);
    }

    [Theory, DomainAutoData]
    public void Cartoes_Deve_TrazerApenasOsCartoesNaOrdem(
        [Frozen] Banco banco,
        CartaoOpenFinance cartao,
        ContaOpenFinance conta,
        CartaoOpenFinance outroCartao)
    {
        ConexaoOpenFinance sut = ConexaoOpenFinance.Criar(banco, SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: null, [cartao, conta, outroCartao]);

        sut.Cartoes.Should().Equal(cartao, outroCartao);
    }

    [Fact]
    public void ConferirAutorizacao_Quando_Expirada_Deve_FalharPedindoRenovacao()
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Expirada);

        Result result = sut.ConferirAutorizacao();

        result.Should().FailWith(
            "A autorização da conexão com o C6 Bank expirou: renove-a no Open Finance. Ao renovar a autorização, a conexão muda de identificador e precisa ser atualizada na configuração.");
    }

    [Theory]
    [MemberData(nameof(SituacoesNaoExpiradas))]
    public void ConferirAutorizacao_Quando_NaoExpirada_Deve_Passar(string nomeSituacao)
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.FromName(nomeSituacao));

        Result result = sut.ConferirAutorizacao();

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirConsentimento_Quando_VenceEmTrintaDias_Deve_FalharCitandoBancoEData(DateOnly hoje)
    {
        DateOnly vencimento = hoje.AddDays(30);
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: vencimento);

        Result result = sut.ConferirConsentimento(hoje);

        result.Should().FailWith(
            $"O consentimento da conexão com o C6 Bank vence em {vencimento:dd/MM/yyyy}: renove a autorização antes disso. Ao renovar a autorização, a conexão muda de identificador e precisa ser atualizada na configuração.");
    }

    [Theory]
    [InlineDomainAutoData(0)]
    [InlineDomainAutoData(-1)]
    public void ConferirConsentimento_Quando_VenceHojeOuJaVenceu_Deve_Falhar(int diasAteVencimento, DateOnly hoje)
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: hoje.AddDays(diasAteVencimento));

        Result result = sut.ConferirConsentimento(hoje);

        result.Should().Fail();
    }

    [Theory, DomainAutoData]
    public void ConferirConsentimento_Quando_VenceDepoisDeTrintaDias_Deve_Passar(DateOnly hoje)
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Atualizada, consentimentoVenceEm: hoje.AddDays(31));

        Result result = sut.ConferirConsentimento(hoje);

        result.Should().Succeed();
    }

    [Theory, DomainAutoData]
    public void ConferirConsentimento_Quando_SemVencimento_Deve_Passar(DateOnly hoje)
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Atualizada);

        Result result = sut.ConferirConsentimento(hoje);

        result.Should().Succeed();
    }

    [Fact]
    public void ConferirAtualizacao_Quando_Atualizando_Deve_AvisarQueOExtratoEAsFaturasPodemVirIncompletos()
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Atualizando);

        Result result = sut.ConferirAtualizacao();

        result.Should().FailWith("A conexão com o C6 Bank está sendo atualizada: o extrato e as faturas podem vir incompletos.");
    }

    [Fact]
    public void ConferirAtualizacao_Quando_Desatualizada_Deve_AvisarQueOExtratoEAsFaturasSaoDaAtualizacaoAnterior()
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.Desatualizada);

        Result result = sut.ConferirAtualizacao();

        result.Should().FailWith("A última atualização da conexão com o C6 Bank falhou: o extrato e as faturas são os da atualização anterior.");
    }

    [Fact]
    public void ConferirAtualizacao_Quando_AtualizadaParcialmente_Deve_AvisarQueOExtratoEAsFaturasPodemVirIncompletos()
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.AtualizadaParcialmente);

        Result result = sut.ConferirAtualizacao();

        result.Should().FailWith("A última atualização da conexão com o C6 Bank terminou sem alguns dados: o extrato e as faturas podem vir incompletos.");
    }

    [Theory]
    [InlineData(nameof(SituacaoConexaoOpenFinance.Atualizada))]
    [InlineData(nameof(SituacaoConexaoOpenFinance.Expirada))]
    public void ConferirAtualizacao_Quando_AtualizadaOuExpirada_Deve_Passar(string nomeSituacao)
    {
        ConexaoOpenFinance sut = CriarSemOrigens(SituacaoConexaoOpenFinance.FromName(nomeSituacao));

        Result result = sut.ConferirAtualizacao();

        result.Should().Succeed();
    }

    public static TheoryData<string> SituacoesNaoExpiradas()
    {
        return new TheoryData<string>(SituacaoConexaoOpenFinance.List
            .Where(s => s != SituacaoConexaoOpenFinance.Expirada)
            .Select(s => s.Name));
    }

    private static ConexaoOpenFinance CriarSemOrigens(SituacaoConexaoOpenFinance situacao, DateOnly? consentimentoVenceEm = null) =>
        ConexaoOpenFinance.Criar(Banco.C6, situacao, consentimentoVenceEm, origens: []);
}
