using AutoFixture.Xunit2;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Customizations;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using System.Globalization;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class PagamentoFaturaParaModeloTests
{
    [Theory, PagamentoFaturaAutoData]
    public void Serializar_Deve_TerSomenteOsCamposPermitidos(FaturaPagaDeTeste fatura)
    {
        JsonObject json = fatura.ParaModelo().Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("transacao", "despesas", "total", "resumo");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Serializar_Deve_LevarASaidaEAsDespesasPagasComOTotal(FaturaPagaDeTeste fatura)
    {
        JsonObject json = fatura.ParaModelo().Serializar();

        PagamentoFaturaLido lido = new(json);
        lido.Transacao.Id.Should().Be(fatura.Saida.Id.Value);
        lido.Despesas.Select(d => d.Id).Should().Equal(fatura.Despesas.Select(d => d.Id.Value));
        lido.Despesas.Should().OnlyContain(d => d.Status == StatusPagamento.Pago.Name && d.Mes == fatura.DespesasMes.Mes.ToString());
        lido.Total.Should().Be(fatura.Total);
    }

    [Fact]
    public void Serializar_Quando_Falha_Deve_TerSoOErro()
    {
        JsonObject json = PagamentoFaturaParaModelo.Falha(ErrosParaModelo.PagamentoFatura.FaturaNaoImportada).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(ErrosParaModelo.PagamentoFatura.FaturaNaoImportada.Mensagem);
    }

    [Theory, PagamentoFaturaAutoData]
    public void Resumo_Deve_TerASaidaEAFaturaEmBlocos(FaturaPagaDeTeste fatura)
    {
        string? resumo = fatura.ParaModelo().Resumo;

        resumo.Should().Be(ComEspacosComuns(
            "Saída\n"
            + $"Valor: {fatura.Saida.ValorAbsoluto}\n"
            + $"Data: {fatura.Saida.Data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}\n"
            + $"Descrição: {fatura.Saida.Descricao}\n"
            + $"Contraparte: {fatura.Saida.Contraparte.Texto}\n"
            + "\n"
            + "Fatura\n"
            + $"Total das despesas: {fatura.Total}\n"
            + $"Mês de vencimento: {fatura.DespesasMes.Mes}\n"
            + $"Banco: {fatura.Cartao.Banco}\n"
            + $"Cartão: final {fatura.Cartao.Sufixo}\n"
            + $"Despesas: {fatura.Despesas.Count}"));
    }

    [Theory, PagamentoFaturaAutoData]
    public void Resumo_Quando_SemDespesa_Deve_TerOTotalZeradoEDizerQueNenhumaFoiCobrada(
        Cartao cartao,
        MesReferencia mesVencimento,
        TransacoesDeTeste transacoes,
        LancamentoConta lancamento)
    {
        Transacao saida = transacoes.DaConta(lancamento.SemCategoria().ComoSaida());
        DespesasMes despesasMesVazias = cartao.IdUsuario.MontarDespesasMes(mesVencimento);

        string? resumo = PagamentoFaturaParaModelo.De(saida, cartao, despesasMesVazias, estornosSemCobranca: []).Resumo;

        resumo.Should().Contain("\n\nFatura\nTotal das despesas: R$ 0,00\n").And.EndWith("\nDespesas: nenhuma cobrada até agora");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Resumo_Quando_UmEstornoSemCobranca_Deve_TerminarComOAviso(FaturaPagaDeTeste fatura, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoCartao estorno = transacoes.DoCartao(fatura.Cartao, linha.NoCartaoComValor(20m));

        string? resumo = fatura.ParaModelo(estorno).Resumo;

        resumo.Should().Be($"{fatura.ParaModelo().Resumo}\n\nA fatura tem 1 estorno sem cobrança, no total de R$ 20,00, que não foi descontado.");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Resumo_Quando_DoisEstornosSemCobranca_Deve_AvisarASomaDeles(FaturaPagaDeTeste fatura, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoCartao estorno = transacoes.DoCartao(fatura.Cartao, linha.NoCartaoComValor(20m));
        TransacaoCartao outroEstorno = transacoes.DoCartao(fatura.Cartao, linha.NoCartaoComValor(30.5m));

        string? resumo = fatura.ParaModelo(estorno, outroEstorno).Resumo;

        resumo.Should().EndWith("\n\nA fatura tem 2 estornos sem cobrança, no total de R$ 50,50, que não foram descontados.");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Serializar_Quando_EstornoSemCobranca_Deve_ManterOsMesmosCampos(FaturaPagaDeTeste fatura, TransacoesDeTeste transacoes, LancamentoConta linha)
    {
        TransacaoCartao estorno = transacoes.DoCartao(fatura.Cartao, linha.NoCartaoComValor(20m));

        JsonObject json = fatura.ParaModelo(estorno).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("transacao", "despesas", "total", "resumo");
        json.ToJsonString().Should().NotContain(estorno.Id.Value.ToString());
    }

    [Theory]
    [InlinePagamentoFaturaAutoData(FormaDocumento.CpfComPontuacao)]
    [InlinePagamentoFaturaAutoData(FormaDocumento.CnpjPuro)]
    [InlinePagamentoFaturaAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public void Resumo_Quando_SaidaComDocumento_Deve_SairSemODocumento(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        LancamentoConta lancamento,
        Fixture fixture)
    {
        fixture.Inject(lancamento.ComTextos((TextoObrigatorio)$"PIX {documentos.Em(forma)}", $"FULANO {documentos.Em(forma)}"));

        string? resumo = fixture.Create<FaturaPagaDeTeste>().ParaModelo().Resumo;

        resumo.Should().NotContain(documentos.Em(forma));
        resumo.Should().Contain($"\nDescrição: PIX {documentos.Mascarado(forma)}\n").And.Contain($"\nContraparte: FULANO {documentos.Mascarado(forma)}\n");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Resumo_Quando_TextoSimulaOutroCampo_Deve_FicarNaMesmaLinha(LancamentoConta lancamento, Fixture fixture)
    {
        fixture.Inject(lancamento.ComTextos((TextoObrigatorio)"PIX\nTotal das despesas: R$ 1,00", "FULANO\nTotal das despesas: R$ 1,00"));

        string? resumo = fixture.Create<FaturaPagaDeTeste>().ParaModelo().Resumo;

        resumo.Should().Contain("PIX Total das despesas: R$ 1,00").And.Contain("FULANO Total das despesas: R$ 1,00");
    }

    [Theory, PagamentoFaturaAutoData]
    public void Resumo_Deve_TerSoEspacosComuns(FaturaPagaDeTeste fatura)
    {
        fatura.ParaModelo().Resumo.Should().NotContain(EspacoNaoSeparavel);
    }

    [Theory, PagamentoFaturaAutoData]
    public void ConfereResumo_Quando_ResumoIgual_Deve_Conferir(FaturaPagaDeTeste fatura)
    {
        PagamentoFaturaParaModelo pagamento = fatura.ParaModelo();

        pagamento.ConfereResumo(pagamento.Resumo!).Should().BeTrue();
    }

    [Theory, PagamentoFaturaAutoData]
    public void ConfereResumo_Quando_ResumoAlterado_Deve_NaoConferir(FaturaPagaDeTeste fatura)
    {
        PagamentoFaturaParaModelo pagamento = fatura.ParaModelo();

        pagamento.ConfereResumo(pagamento.Resumo!.Replace("Fatura", "Faturas", StringComparison.Ordinal)).Should().BeFalse();
    }

    [Fact]
    public void ConfereResumo_Quando_Falha_Deve_NaoConferir()
    {
        PagamentoFaturaParaModelo.Falha(ErrosParaModelo.PagamentoFatura.FaturaNaoImportada).ConfereResumo(string.Empty).Should().BeFalse();
    }

    private const string EspacoNaoSeparavel = " ";

    private static string ComEspacosComuns(string texto) => texto.Replace(EspacoNaoSeparavel, " ", StringComparison.Ordinal);

    /// <summary>
    /// A fatura do cartão paga por uma saída da conta: cada adiada é cobrada por uma compra à vista do cartão, na data
    /// dela, e a saída feita do lançamento paga todas no mês de vencimento.
    /// </summary>
    public sealed class FaturaPagaDeTeste
    {
        public Cartao Cartao { get; }
        public Transacao Saida { get; }
        public IReadOnlyList<DespesaAdiada> Despesas { get; }
        public DespesasMes DespesasMes { get; }
        public Reais Total => Despesas.Sum(d => d.Cobranca!.Valor);

        /// <param name="despesas">Adiadas do cartão no mesmo mês de vencimento.</param>
        public FaturaPagaDeTeste(Cartao cartao, DespesaAdiada[] despesas, TransacoesDeTeste transacoes, LancamentoConta lancamento)
        {
            foreach (DespesaAdiada despesa in despesas)
            {
                Transacao compra = transacoes.DoCartao(cartao, CompraDa(despesa, lancamento));
                VinculoTransacaoService.Vincular(compra, despesa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(despesa.IdUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(despesa.IdUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(despesa.IdUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
            }

            Cartao = cartao;
            Saida = transacoes.DaConta(lancamento.SemCategoria().ComoSaida());
            Despesas = despesas;

            MesReferencia mesVencimento = despesas[0].MesReferencia;
            PagamentosFaturas pagamentosFaturas = cartao.MontarPagamentosFaturas(mesVencimento, Saida.Id, Saida.Data);
            DespesasMes = cartao.IdUsuario.MontarDespesasMes(mesVencimento, pagamentosFaturas, despesas);
        }

        public PagamentoFaturaParaModelo ParaModelo(params TransacaoCartao[] estornosSemCobranca) =>
            PagamentoFaturaParaModelo.De(Saida, Cartao, DespesasMes, estornosSemCobranca);

        private static LancamentoCartao CompraDa(DespesaAdiada despesa, LancamentoConta lancamento)
        {
            return LancamentoCartao.Criar(
                despesa.DataOcorrencia,
                hora: null,
                (decimal.Abs(lancamento.Valor) + 1m) * -1,
                despesa.Descricao,
                textoContraparte: null,
                parcela: null,
                categoriaBanco: null,
                lancamento.Identidade);
        }
    }

    /// <summary>Tudo sai do mesmo usuário, do mesmo cartão e na mesma data: as adiadas caem na mesma fatura.</summary>
    private sealed class PagamentoFaturaAutoDataAttribute : DomainAutoDataAttribute
    {
        public PagamentoFaturaAutoDataAttribute()
            : base(fixture =>
            {
                fixture.Customize(new TextoSemDocumentoCustomization());
                fixture.Freeze<IdUsuario>();
                fixture.Freeze<DateOnly>();
                fixture.Freeze<Cartao>();
            })
        {
        }
    }

    private sealed class InlinePagamentoFaturaAutoDataAttribute : InlineAutoDataAttribute
    {
        public InlinePagamentoFaturaAutoDataAttribute(params object[] valores)
            : base(new PagamentoFaturaAutoDataAttribute(), valores)
        {
        }
    }
}
