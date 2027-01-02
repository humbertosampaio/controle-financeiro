using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Domain.Tests.Transacoes;

public sealed class TransacaoCartaoTests
{
    [Theory, UsuarioUnicoAutoData]
    public void GeraDespesaAdiada_Quando_SaidaSemParcelaNoCartao_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());

        transacao.GeraDespesaAdiada.Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void GeraDespesaAdiada_Quando_Parcelada_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento, Parcela parcela)
    {
        LancamentoCartao compra = LancamentoCartao.Criar(
            lancamento.Data,
            lancamento.Hora,
            (decimal.Abs(lancamento.Valor) + 1m) * -1,
            lancamento.Descricao,
            lancamento.Contraparte.Texto,
            parcela,
            categoriaBanco: null,
            lancamento.Identidade);

        TransacaoCartao transacao = transacoes.DoCartao(cartao, compra);

        transacao.GeraDespesaAdiada.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void GeraDespesaAdiada_Quando_EntradaNoCartao_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        LancamentoCartao entrada = LancamentoCartao.Criar(
            lancamento.Data,
            lancamento.Hora,
            decimal.Abs(lancamento.Valor) + 1m,
            lancamento.Descricao,
            lancamento.Contraparte.Texto,
            parcela: null,
            categoriaBanco: null,
            lancamento.Identidade);

        TransacaoCartao transacao = transacoes.DoCartao(cartao, entrada);

        transacao.GeraDespesaAdiada.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void GeraDespesaAdiada_Quando_DescricaoNormalizaParaVazio_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        LancamentoConta semTexto = lancamento.SemCategoria().ComoSaida().ComTextos((TextoObrigatorio)"\u0301", contraparte: null);

        TransacaoCartao transacao = transacoes.DoCartao(cartao, semTexto);

        transacao.GeraDespesaAdiada.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void AliasTextoBeneficiario_Deve_SerODoLancamento(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida().NoCartao();

        TransacaoCartao transacao = transacoes.DoCartao(cartao, compra);

        transacao.AliasTextoBeneficiario.Should().Be(compra.AliasTextoBeneficiario);
    }

    [Theory, UsuarioUnicoAutoData]
    public void CompoeTotalFatura_Quando_CompraNoCartaoNoMesDaFatura_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());

        transacao.CompoeTotalFatura(FaturaTransacao(cartao, transacao)).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void CompoeTotalFatura_Quando_EstornoNoCartao_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoEntrada());

        transacao.CompoeTotalFatura(FaturaTransacao(cartao, transacao)).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void CompoeTotalFatura_Quando_FaturaDeOutroMes_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());
        FaturaCartao faturaMesSeguinte = FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), transacao.MesVencimentoFatura.Posterior());

        transacao.CompoeTotalFatura(faturaMesSeguinte).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void CompoeTotalFatura_Quando_FaturaDeOutroCartao_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());

        transacao.CompoeTotalFatura(FaturaTransacao(cartao.EmOutroBanco(), transacao)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhParcelaPaga_Quando_SaidaParcelada_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());

        transacao.EhParcelaPaga.Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhParcelaPaga_Quando_EntradaParcelada_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoEntrada());

        transacao.EhParcelaPaga.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhParcelaPaga_Quando_AVista_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoConta lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());

        transacao.EhParcelaPaga.Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void TextoBeneficiario_Quando_Saida_Deve_SerADescricao(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoSaida());

        transacao.TextoBeneficiario.Should().Be(lancamento.Descricao);
    }

    [Theory, UsuarioUnicoAutoData]
    public void TextoBeneficiario_Quando_Entrada_Deve_SerNulo(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        TransacaoCartao transacao = transacoes.DoCartao(cartao, lancamento.SemCategoria().ComoEntrada());

        transacao.TextoBeneficiario.Should().BeNull();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_MesmoTexto_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();

        transacoes.DoCartao(cartao, compra.MontarEstorno()).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeTrue();
    }

    [Theory]
    [InlineUsuarioUnicoAutoData("Estorno ")]
    [InlineUsuarioUnicoAutoData("ESTORNO   ")]
    public void EhEstornoDe_Quando_TextoComPrefixo_Deve_SerVerdadeiro(
        string prefixo,
        TransacoesDeTeste transacoes,
        Cartao cartao,
        LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();
        LancamentoCartao estorno = compra.MontarEstorno().ComTextos((TextoObrigatorio)$"{prefixo}{compra.Descricao}", contraparte: null);

        transacoes.DoCartao(cartao, estorno).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_DataPosteriorNaMesmaFatura_Deve_SerVerdadeiro(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();
        LancamentoCartao estorno = compra.MontarEstorno().NaFatura(compra.Data.AddDays(1), compra.Parcela);

        transacoes.DoCartao(cartao, estorno).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeTrue();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_DataAnteriorACompra_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();
        LancamentoCartao entrada = compra.MontarEstorno().NaFatura(compra.Data.AddDays(-1), compra.Parcela);

        transacoes.DoCartao(cartao, entrada).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeFalse();
    }

    [Theory]
    [InlineUsuarioUnicoAutoData("Estorno")]
    [InlineUsuarioUnicoAutoData("Estorno: ")]
    [InlineUsuarioUnicoAutoData("Credito ")]
    public void EhEstornoDe_Quando_OutroPrefixo_Deve_SerFalso(
        string prefixo,
        TransacoesDeTeste transacoes,
        Cartao cartao,
        LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();
        LancamentoCartao entrada = compra.MontarEstorno().ComTextos((TextoObrigatorio)$"{prefixo}{compra.Descricao}", contraparte: null);

        transacoes.DoCartao(cartao, entrada).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_ValorParcial_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();
        LancamentoCartao parcial = compra.NoCartaoComValor(decimal.Abs(compra.Valor) - 0.01m);

        transacoes.DoCartao(cartao, parcial).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_OutroFinalDaMesmaFatura_Deve_SerFalso(
        TransacoesDeTeste transacoes,
        Cartao cartao,
        SufixoCartao outroSufixo,
        LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();

        transacoes.DoCartao(cartao.OutroFinal(outroSufixo), compra.MontarEstorno()).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_FaturaSeguinte_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();

        transacoes.CopiarParaFaturaSeguinte().DoCartao(cartao, compra.MontarEstorno()).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_OutraCompraIgual_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao compra = lancamento.SemCategoria().ComoSaida();

        transacoes.DoCartao(cartao, compra).EhEstornoDe(transacoes.DoCartao(cartao, compra)).Should().BeFalse();
    }

    [Theory, UsuarioUnicoAutoData]
    public void EhEstornoDe_Quando_ComparadoComOutroEstorno_Deve_SerFalso(TransacoesDeTeste transacoes, Cartao cartao, LancamentoCartao lancamento)
    {
        LancamentoCartao estorno = lancamento.SemCategoria().ComoSaida().MontarEstorno();

        transacoes.DoCartao(cartao, estorno).EhEstornoDe(transacoes.DoCartao(cartao, estorno)).Should().BeFalse();
    }

    /// <summary>A fatura do <paramref name="cartao"/> no mês em que vence a fatura que trouxe a transação.</summary>
    private static FaturaCartao FaturaTransacao(Cartao cartao, TransacaoCartao transacao) =>
        FaturaCartao.DoCartao(cartao.Id, cartao.MontarCartoesUsuario(), transacao.MesVencimentoFatura);
}
