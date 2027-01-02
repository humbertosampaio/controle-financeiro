using AutoFixture.Xunit2;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Cartoes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.PagamentosFatura;
using ControleFinanceiro.Tests.Shared.Respostas;
using ControleFinanceiro.Tests.Shared.Transacoes;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class DespesaFixaParaModeloTests
{
    [Theory, RecorrenteSemCartaoAutoData]
    public void Serializar_Quando_DespesaPrevista_Deve_TerOsCamposDaRecorrenteEDaDespesa(DespesaRecorrente recorrente, MesReferencia mes)
    {
        JsonObject json = recorrente.ParaModelo(recorrente.Prever(mes)).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "despesaDoMes");
        json["despesaDoMes"]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("id", "descricao", "dataOcorrencia", "valor", "mes", "status");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_DespesaAConferir_Deve_IndicarAConferir([Frozen] Cartao cartao, ImportacaoFatura importacao, Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        DespesaMes despesaMes = recorrente.PreverAConferir(cartao, importacao);

        JsonObject json = recorrente.ParaModelo(despesaMes).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "despesaDoMes", "aConferir");
        new DespesaFixaLida(json).AConferir.Should().BeTrue();
    }

    // Que há compra candidata não vai ao modelo.
    [Theory, DomainAutoData]
    public void Serializar_Quando_DespesaAConferirComCompraCandidata_Deve_IndicarApenasAConferir(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        ImportacaoFatura importacao,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        DespesaAdiada avulsa = DespesaAdiada.Criar(
            idUsuario, recorrente.IdBeneficiario, recorrente.Descricao, idCategoria: null, importacao.Vencimento.Mes.Inicio, recorrente.Valor, cartao.Id, importacao.Vencimento);
        Transacao compra = transacoes.CopiarParaFatura(importacao.Vencimento).DoCartao(cartao, linha.SemCategoria().ComoSaida());
        VinculoTransacaoService.Vincular(compra, avulsa, despesaQueUsaATransacao: Maybe<Despesa>.None, new PagamentosFaturas(idUsuario, pagamentos: []), transferenciasProprias: new TransferenciasProprias(idUsuario, transferencias: []), empresasUsuario: new EmpresasUsuario(idUsuario, empresas: []), cartoesDoUsuario: cartao.MontarCartoesUsuario(), refazerVinculoDesfeito: false).Should().Succeed();
        DespesaMes despesaMes = recorrente.PreverAConferir(cartao, importacao, avulsa);
        despesaMes.PossuiCompraCandidata.Should().BeTrue();

        JsonObject json = recorrente.ParaModelo(despesaMes).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "despesaDoMes", "aConferir");
        json["despesaDoMes"]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("id", "descricao", "dataOcorrencia", "valor", "mes", "status");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_DespesaDoMesCobradaEmFaturaPaga_Deve_SairPagaComOValorCobrado(
        [Frozen] IdUsuario idUsuario,
        [Frozen] Cartao cartao,
        VencimentoFatura vencimento,
        TransacoesDeTeste transacoes,
        LancamentoConta linha,
        Fixture fixture)
    {
        fixture.Inject(FormaPagamento.Credito);
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        DespesaAdiada despesa = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoAdiado(recorrente, cartao, vencimento.Mes);
        Transacao compra = transacoes.CopiarParaFatura(vencimento).DoCartao(cartao, linha.SemCategoria().ComoSaida());
        VinculoTransacaoService
            .Vincular(
                compra,
                despesa,
                despesaQueUsaATransacao: Maybe<Despesa>.None,
                new PagamentosFaturas(idUsuario, pagamentos: []),
                transferenciasProprias: new TransferenciasProprias(idUsuario, transferencias: []),
                empresasUsuario: new EmpresasUsuario(idUsuario, empresas: []),
                cartoesDoUsuario: cartao.MontarCartoesUsuario(),
                refazerVinculoDesfeito: false)
            .Should()
            .Succeed();
        DespesaMes despesaMes = despesa.ObterNoMes(vencimento.Mes, cartao.MontarPagamentosFaturas(vencimento.Mes));

        JsonObject json = recorrente.ParaModelo(despesaMes).Serializar();

        DespesaFixaLida despesaFixa = new(json);
        despesaFixa.DespesaDoMes.Status.Should().Be(StatusPagamento.Pago.Name);
        despesaFixa.DespesaDoMes.Valor.Should().Be(compra.ValorAbsoluto);
    }

    [Theory, RecorrenteSemCartaoAutoData]
    public void Serializar_Deve_LevarOsValoresDaRecorrenteEDaDespesaDoMes(DespesaRecorrente recorrente, MesReferencia mes)
    {
        DespesaMes despesaMes = recorrente.Prever(mes);

        JsonObject json = recorrente.ParaModelo(despesaMes).Serializar();

        DespesaFixaLida despesaFixa = new(json);
        despesaFixa.Id.Should().Be(recorrente.Id.Value);
        despesaFixa.Valor.Should().Be(recorrente.Valor);
        despesaFixa.DiaOcorrencia.Should().Be(recorrente.DiaOcorrencia);
        despesaFixa.DespesaDoMes.Id.Should().Be(despesaMes.Despesa.Id.Value);
        despesaFixa.DespesaDoMes.Status.Should().Be(StatusPagamento.Pendente.Name);
    }

    [Theory]
    [InlineRecorrenteSemCartaoAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineRecorrenteSemCartaoAutoData(FormaDocumento.CnpjPuro)]
    [InlineRecorrenteSemCartaoAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public void Serializar_Quando_DescricaoComDocumento_Deve_SairSemODocumentoNaRecorrenteENaDespesaDoMes(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        MesReferencia mes,
        Fixture fixture)
    {
        fixture.Inject((TextoObrigatorio)$"ALUGUEL {documentos.Em(forma)}");
        DespesaRecorrente recorrente = fixture.Create<DespesaRecorrente>();
        DespesaMes despesaMes = recorrente.Prever(mes);

        JsonObject json = recorrente.ParaModelo(despesaMes).Serializar();

        string esperada = $"ALUGUEL {documentos.Mascarado(forma)}";
        DespesaFixaLida despesaFixa = new(json);
        despesaFixa.Descricao.Should().Be(esperada);
        despesaFixa.DespesaDoMes.Descricao.Should().Be(esperada);
    }

    /// <summary>A recorrente sem cartão, para a despesa do mês ser prevista sem depender de fatura.</summary>
    private sealed class RecorrenteSemCartaoAutoDataAttribute : DomainAutoDataAttribute
    {
        public RecorrenteSemCartaoAutoDataAttribute()
            : base(fixture => fixture.Inject(FormaPagamento.Pix))
        {
        }
    }

    private sealed class InlineRecorrenteSemCartaoAutoDataAttribute : InlineAutoDataAttribute
    {
        public InlineRecorrenteSemCartaoAutoDataAttribute(params object[] valores)
            : base(new RecorrenteSemCartaoAutoDataAttribute(), valores)
        {
        }
    }
}
