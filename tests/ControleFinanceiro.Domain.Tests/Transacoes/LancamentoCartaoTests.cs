using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Transacoes;

public sealed class LancamentoCartaoTests
{
    private const string TextoQueNormalizaParaVazio = "́";

    [Theory, DomainAutoData]
    public void Criar_Quando_CategoriaBancoComEspacosNasPontas_Deve_Aparar(
        DateOnly data,
        Reais valor,
        TextoObrigatorio descricao,
        string categoriaBanco,
        IdentidadeLancamento identidade)
    {
        LancamentoCartao result = LancamentoCartao.Criar(data, hora: null, valor, descricao, textoContraparte: null, parcela: null, $" {categoriaBanco} ", identidade);

        result.CategoriaBanco.Should().Be(categoriaBanco);
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_GuardarApenasOTextoDaContraparte(
        DateOnly data,
        Reais valor,
        TextoObrigatorio descricao,
        TextoObrigatorio textoContraparte,
        IdentidadeLancamento identidade)
    {
        LancamentoCartao result = LancamentoCartao.Criar(data, hora: null, valor, descricao, textoContraparte, parcela: null, categoriaBanco: null, identidade);

        result.Contraparte.Should().Be(Contraparte.DoTexto(textoContraparte));
    }

    [Theory, DomainAutoData]
    public void Criar_Deve_GuardarAParcela(
        DateOnly data,
        Reais valor,
        TextoObrigatorio descricao,
        Parcela parcela,
        IdentidadeLancamento identidade)
    {
        LancamentoCartao result = LancamentoCartao.Criar(data, hora: null, valor, descricao, textoContraparte: null, parcela, categoriaBanco: null, identidade);

        result.Parcela.Should().Be(parcela);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_MesmosCampos_Deve_SerIgual(
        DateOnly data,
        TimeOnly hora,
        Reais valor,
        TextoObrigatorio descricao,
        TextoObrigatorio textoContraparte,
        Parcela parcela,
        string categoriaBanco,
        IdentidadeLancamento identidade)
    {
        LancamentoCartao lancamento = LancamentoCartao.Criar(data, hora, valor, descricao, textoContraparte, parcela, categoriaBanco, identidade);

        LancamentoCartao outro = LancamentoCartao.Criar(data, hora, valor, descricao, textoContraparte, parcela, categoriaBanco, identidade);

        outro.Should().Be(lancamento);
    }

    [Theory, DomainAutoData]
    public void Equals_Quando_LinhaDaContaComOsMesmosCampos_Deve_SerDiferente(
        DateOnly data,
        TimeOnly hora,
        Reais valor,
        TextoObrigatorio descricao,
        TextoObrigatorio textoContraparte,
        string categoriaBanco,
        IdentidadeLancamento identidade)
    {
        LancamentoCartao lancamento = LancamentoCartao.Criar(data, hora, valor, descricao, textoContraparte, parcela: null, categoriaBanco, identidade);

        LancamentoConta daConta = LancamentoConta.Criar(data, hora, valor, descricao, Contraparte.DoTexto(textoContraparte), categoriaBanco, OperacaoInvestimento.NaoInformada, identidade);

        daConta.Should().NotBe(lancamento);
    }

    [Theory, DomainAutoData]
    public void TextoBeneficiario_Quando_Saida_Deve_RetornarADescricao(LancamentoCartao lancamento, ReaisNaoNegativo valor)
    {
        LancamentoCartao compra = ComValor(lancamento, -valor);

        compra.TextoBeneficiario.Should().Be(lancamento.Descricao);
    }

    [Theory]
    [InlineDomainAutoData(10)]
    [InlineDomainAutoData(0)]
    public void TextoBeneficiario_Quando_EntradaOuValorZero_Deve_RetornarNulo(decimal valor, LancamentoCartao lancamento)
    {
        LancamentoCartao sut = ComValor(lancamento, valor);

        sut.TextoBeneficiario.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void AliasTextoBeneficiario_Quando_Saida_Deve_RetornarOAliasDaDescricao(LancamentoCartao lancamento, ReaisNaoNegativo valor)
    {
        LancamentoCartao compra = ComValor(lancamento, -valor);

        compra.AliasTextoBeneficiario.Should().Be((Alias)lancamento.Descricao.Value);
    }

    [Theory]
    [InlineDomainAutoData(10)]
    [InlineDomainAutoData(0)]
    public void AliasTextoBeneficiario_Quando_EntradaOuValorZero_Deve_RetornarNulo(decimal valor, LancamentoCartao lancamento)
    {
        LancamentoCartao sut = ComValor(lancamento, valor);

        sut.AliasTextoBeneficiario.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void AliasTextoBeneficiario_Quando_DescricaoNormalizaParaVazio_Deve_RetornarNulo(LancamentoCartao lancamento, ReaisNaoNegativo valor)
    {
        LancamentoCartao compra = ComValor(lancamento, -valor, descricao: (TextoObrigatorio)TextoQueNormalizaParaVazio);

        compra.AliasTextoBeneficiario.Should().BeNull();
    }

    [Theory]
    [InlineDomainAutoData(-10)]
    [InlineDomainAutoData(10)]
    public void AliasCategoriaBanco_Quando_TemCategoria_Deve_RetornarOAliasEmSaidaEEntrada(decimal valor, LancamentoCartao lancamento, string categoriaBanco)
    {
        LancamentoCartao comCategoria = ComValor(lancamento, valor, categoriaBanco: categoriaBanco);

        comCategoria.AliasCategoriaBanco.Should().Be((Alias)categoriaBanco);
    }

    [Theory, DomainAutoData]
    public void AliasCategoriaBanco_Quando_SemCategoria_Deve_RetornarNulo(LancamentoCartao lancamento)
    {
        LancamentoCartao semCategoria = ComValor(lancamento, lancamento.Valor);

        semCategoria.AliasCategoriaBanco.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void AliasCategoriaBanco_Quando_TextoNormalizaParaVazio_Deve_RetornarNulo(LancamentoCartao lancamento)
    {
        LancamentoCartao comCategoria = ComValor(lancamento, lancamento.Valor, categoriaBanco: TextoQueNormalizaParaVazio);

        comCategoria.AliasCategoriaBanco.Should().BeNull();
    }

    [Theory, DomainAutoData]
    public void GeraDespesaParcelada_Quando_SaidaComParcela_Deve_SerVerdadeiro(LancamentoCartao lancamento, ReaisNaoNegativo valor, Parcela parcela)
    {
        LancamentoCartao compra = ComValor(lancamento, -valor, parcela: parcela);

        compra.GeraDespesaParcelada.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void GeraDespesaParcelada_Quando_AVista_Deve_SerFalso(LancamentoCartao lancamento, ReaisNaoNegativo valor)
    {
        LancamentoCartao compra = ComValor(lancamento, -valor);

        compra.GeraDespesaParcelada.Should().BeFalse();
    }

    [Theory]
    [InlineDomainAutoData(10)]
    [InlineDomainAutoData(0)]
    public void GeraDespesaParcelada_Quando_NaoEhSaida_Deve_SerFalso(decimal valor, LancamentoCartao lancamento, Parcela parcela)
    {
        LancamentoCartao naoSaida = ComValor(lancamento, valor, parcela: parcela);

        naoSaida.GeraDespesaParcelada.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void GeraDespesaParcelada_Quando_DescricaoNormalizaParaVazio_Deve_SerFalso(LancamentoCartao lancamento, ReaisNaoNegativo valor, Parcela parcela)
    {
        LancamentoCartao compra = ComValor(lancamento, -valor, descricao: (TextoObrigatorio)TextoQueNormalizaParaVazio, parcela: parcela);

        compra.GeraDespesaParcelada.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void EhAVista_Quando_SemParcela_Deve_SerVerdadeiro(LancamentoCartao lancamento)
    {
        lancamento.NaFatura(lancamento.Data, parcela: null).EhAVista.Should().BeTrue();
    }

    [Theory, DomainAutoData]
    public void EhAVista_Quando_ComParcela_Deve_SerFalso(LancamentoCartao lancamento, Parcela parcela)
    {
        lancamento.NaFatura(lancamento.Data, parcela).EhAVista.Should().BeFalse();
    }

    [Theory, DomainAutoData]
    public void PrimeiroMesVencimentoPossivel_Quando_AVista_Deve_SerOMesDaData(LancamentoCartao lancamento)
    {
        LancamentoCartao sut = lancamento.NaFatura(lancamento.Data, parcela: null);

        sut.PrimeiroMesVencimentoPossivel.Should().Be((MesReferencia)sut.Data);
    }

    [Theory, DomainAutoData]
    public void PrimeiroMesVencimentoPossivel_Quando_Parcela_Deve_AvancarUmMesPorParcelaAnterior(LancamentoCartao lancamento)
    {
        LancamentoCartao sut = lancamento.NaFatura(new DateOnly(2025, 7, 15), (Parcela)(9, 10));

        sut.PrimeiroMesVencimentoPossivel.Should().Be((MesReferencia)(03, 2026));
    }

    /// <summary>A linha de fatura com o valor pedido e, além da descrição, só os campos opcionais que o caso informa.</summary>
    private static LancamentoCartao ComValor(
        LancamentoCartao lancamento,
        Reais valor,
        TextoObrigatorio? descricao = null,
        Parcela? parcela = null,
        string? categoriaBanco = null)
    {
        return LancamentoCartao.Criar(lancamento.Data, lancamento.Hora, valor, descricao ?? lancamento.Descricao, textoContraparte: null, parcela, categoriaBanco, lancamento.Identidade);
    }
}
