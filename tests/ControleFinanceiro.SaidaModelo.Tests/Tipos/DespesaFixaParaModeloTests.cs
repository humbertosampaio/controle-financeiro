using AutoFixture.Xunit2;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class DespesaFixaParaModeloTests
{
    [Theory, RecorrenteSemCartaoAutoData]
    public void Serializar_Quando_SemDespesaDoMes_Deve_TerSomenteOsCamposDaRecorrente(DespesaRecorrente recorrente, MesReferencia mes)
    {
        JsonObject json = recorrente.ParaModelo(despesaDoMes: null, faturaFoiImportada: false, mes).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia");
    }

    [Theory, RecorrenteSemCartaoAutoData]
    public void Serializar_Quando_ComDespesaDoMes_Deve_TerOsCamposDaRecorrenteEDaDespesa(DespesaRecorrente recorrente, MesReferencia mes)
    {
        Despesa despesaDoMes = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        JsonObject json = recorrente.ParaModelo(despesaDoMes, faturaFoiImportada: false, mes).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "despesaDoMes");
        json["despesaDoMes"]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("id", "descricao", "dataOcorrencia", "valor", "mes", "status");
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_SemDespesaDoMesComFaturaImportada_Deve_IndicarAFaturaImportada(DespesaRecorrente recorrente, MesReferencia mes)
    {
        JsonObject json = recorrente.ParaModelo(despesaDoMes: null, faturaFoiImportada: true, mes).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "faturaFoiImportada");
        new DespesaFixaLida(json).FaturaFoiImportada.Should().BeTrue();
    }

    [Theory, RecorrenteSemCartaoAutoData]
    public void Serializar_Quando_ComDespesaDoMesEFaturaImportada_Deve_OmitirAFaturaImportada(DespesaRecorrente recorrente, MesReferencia mes)
    {
        Despesa despesaDoMes = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        JsonObject json = recorrente.ParaModelo(despesaDoMes, faturaFoiImportada: true, mes).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("id", "descricao", "valor", "diaOcorrencia", "despesaDoMes");
    }

    [Theory, RecorrenteSemCartaoAutoData]
    public void Serializar_Deve_LevarOsValoresDaRecorrenteEDaDespesaDoMes(DespesaRecorrente recorrente, MesReferencia mes)
    {
        Despesa despesaDoMes = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        JsonObject json = recorrente.ParaModelo(despesaDoMes, faturaFoiImportada: false, mes).Serializar();

        DespesaFixaLida despesaFixa = new(json);
        despesaFixa.Id.Should().Be(recorrente.Id.Value);
        despesaFixa.Valor.Should().Be(recorrente.Valor);
        despesaFixa.DiaOcorrencia.Should().Be(recorrente.DiaOcorrencia);
        despesaFixa.DespesaDoMes!.Id.Should().Be(despesaDoMes.Id.Value);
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
        Despesa despesaDoMes = ProjecaoDespesasRecorrentesService.ProjetarComPagamentoImediato(recorrente, mes);

        JsonObject json = recorrente.ParaModelo(despesaDoMes, faturaFoiImportada: false, mes).Serializar();

        string esperada = $"ALUGUEL {documentos.Mascarado(forma)}";
        DespesaFixaLida despesaFixa = new(json);
        despesaFixa.Descricao.Should().Be(esperada);
        despesaFixa.DespesaDoMes!.Descricao.Should().Be(esperada);
    }

    /// <summary>A recorrente sem cartão, para a despesa do mês sair da geração com pagamento imediato.</summary>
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
