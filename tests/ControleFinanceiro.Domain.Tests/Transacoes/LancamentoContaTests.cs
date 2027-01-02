using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Transacoes;

public sealed class LancamentoContaTests
{
    [Theory]
    [InlineDomainAutoData(null)]
    [InlineDomainAutoData("")]
    [InlineDomainAutoData("   ")]
    public void Criar_Quando_CategoriaBancoEmBranco_Deve_DeixarNula(
        string? categoriaBanco,
        DateOnly data,
        Reais valor,
        TextoObrigatorio descricao,
        IdentidadeLancamento identidade)
    {
        LancamentoConta result = LancamentoConta.Criar(data, hora: null, valor, descricao, Contraparte.DoTexto(texto: null), categoriaBanco, OperacaoInvestimento.NaoInformada, identidade);

        result.CategoriaBanco.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void Criar_Quando_CategoriaBancoComEspacosNasPontas_Deve_Aparar(
        DateOnly data,
        Reais valor,
        TextoObrigatorio descricao,
        string categoriaBanco,
        IdentidadeLancamento identidade)
    {
        LancamentoConta result = LancamentoConta.Criar(data, hora: null, valor, descricao, Contraparte.DoTexto(texto: null), $" {categoriaBanco} ", OperacaoInvestimento.NaoInformada, identidade);

        result.CategoriaBanco.Should().Be(categoriaBanco);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(
        DateOnly data,
        TimeOnly hora,
        Reais valor,
        TextoObrigatorio descricao,
        Contraparte contraparte,
        string categoriaBanco,
        IdentidadeLancamento identidade)
    {
        LancamentoConta lancamento = LancamentoConta.Criar(data, hora, valor, descricao, contraparte, categoriaBanco, OperacaoInvestimento.NaoInformada, identidade);

        LancamentoConta outro = LancamentoConta.Criar(data, hora, valor, descricao, contraparte, categoriaBanco, OperacaoInvestimento.NaoInformada, identidade);

        outro.Should().Be(lancamento);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_ContrapartesDiferentes_Deve_SerDiferente(LancamentoConta lancamento, Contraparte outraContraparte)
    {
        lancamento.ComContraparte(outraContraparte).Should().NotBe(lancamento);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_OperacoesInvestimentoDiferentes_Deve_SerDiferente(LancamentoConta lancamento)
    {
        LancamentoConta rendimento = lancamento.ComoEntradaInvestimento(OperacaoInvestimento.Rendimento);
        LancamentoConta capital = lancamento.ComoEntradaInvestimento(OperacaoInvestimento.Capital);

        capital.Should().NotBe(rendimento);
    }

    [Theory]
    [InlineDomainAutoData(-0.01)]
    [InlineDomainAutoData(0)]
    public void Criar_Quando_RendimentoNaoEhEntrada_Deve_SerCapital(decimal valor, LancamentoConta lancamento)
    {
        LancamentoConta rendimento = lancamento.ComoEntradaInvestimento(OperacaoInvestimento.Rendimento);

        LancamentoConta result = rendimento.NaContaComValor(rendimento.Data, valor);

        rendimento.OperacaoInvestimento.Should().Be(OperacaoInvestimento.Rendimento);
        result.OperacaoInvestimento.Should().Be(OperacaoInvestimento.Capital);
    }

    [Theory]
    [InlineDomainAutoData(-0.01, true)]
    [InlineDomainAutoData(0, false)]
    [InlineDomainAutoData(0.01, false)]
    public void EhSaida_Deve_SerVerdadeiroSoComValorNegativo(decimal valor, bool esperado, LancamentoConta lancamento)
    {
        LancamentoConta sut = ComValor(lancamento, valor);

        sut.EhSaida.Should().Be(esperado);
    }

    [Theory]
    [InlineDomainAutoData(-0.01, false)]
    [InlineDomainAutoData(0, false)]
    [InlineDomainAutoData(0.01, true)]
    public void EhEntrada_Deve_SerVerdadeiroSoComValorPositivo(decimal valor, bool esperado, LancamentoConta lancamento)
    {
        LancamentoConta sut = ComValor(lancamento, valor);

        sut.EhEntrada.Should().Be(esperado);
    }

    [Theory]
    [InlineDomainAutoData(-10.5, 10.5)]
    [InlineDomainAutoData(10.5, 10.5)]
    [InlineDomainAutoData(0, 0)]
    public void ValorAbsoluto_Deve_SerOValorSemOSinal(decimal valor, decimal esperado, LancamentoConta lancamento)
    {
        LancamentoConta sut = ComValor(lancamento, valor);

        sut.ValorAbsoluto.Should().Be((ReaisNaoNegativo)esperado);
    }

    [Theory, DomainAutoData]
    public void TextoBeneficiario_Quando_Saida_Deve_RetornarAContraparte(LancamentoConta lancamento, ReaisNaoNegativo valor, TextoObrigatorio textoContraparte)
    {
        LancamentoConta saida = ComValor(lancamento, -valor, textoContraparte);

        saida.TextoBeneficiario.Should().Be(textoContraparte);
    }

    [Theory, DomainAutoData]
    public void TextoBeneficiario_Quando_SaidaSemContraparte_Deve_RetornarNulo(LancamentoConta lancamento, ReaisNaoNegativo valor)
    {
        LancamentoConta boleto = ComValor(lancamento, -valor, textoContraparte: null);

        boleto.TextoBeneficiario.Should().BeNull();
    }

    [Theory]
    [InlineDomainAutoData(10)]
    [InlineDomainAutoData(0)]
    public void TextoBeneficiario_Quando_EntradaOuValorZero_Deve_RetornarNulo(decimal valor, LancamentoConta lancamento, TextoObrigatorio textoContraparte)
    {
        LancamentoConta sut = ComValor(lancamento, valor, textoContraparte);

        sut.TextoBeneficiario.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void AliasTextoBeneficiario_Quando_Saida_Deve_RetornarOAliasDaContraparte(LancamentoConta lancamento, ReaisNaoNegativo valor, TextoObrigatorio textoContraparte)
    {
        LancamentoConta saida = ComValor(lancamento, -valor, textoContraparte);

        saida.AliasTextoBeneficiario.Should().Be((Alias)textoContraparte.Value);
    }

    [Theory, DomainAutoData]
    public void AliasTextoBeneficiario_Quando_SaidaSemContraparte_Deve_RetornarNulo(LancamentoConta lancamento, ReaisNaoNegativo valor)
    {
        LancamentoConta boleto = ComValor(lancamento, -valor, textoContraparte: null);

        boleto.AliasTextoBeneficiario.Should().BeNull();
    }

    /// <summary>A mesma linha com o valor pedido e a contraparte do caso, sem categoria.</summary>
    private static LancamentoConta ComValor(LancamentoConta lancamento, Reais valor, TextoObrigatorio? textoContraparte = null)
    {
        return LancamentoConta.Criar(lancamento.Data, lancamento.Hora, valor, lancamento.Descricao, Contraparte.DoTexto(textoContraparte), categoriaBanco: null, lancamento.OperacaoInvestimento, lancamento.Identidade);
    }
}
