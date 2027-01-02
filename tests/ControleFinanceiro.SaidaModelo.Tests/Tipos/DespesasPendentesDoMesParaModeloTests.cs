using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Despesas;
using ControleFinanceiro.Tests.Shared.Documentos;
using ControleFinanceiro.Tests.Shared.Respostas;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class DespesasPendentesDoMesParaModeloTests
{
    [Theory, DomainAutoData]
    public void Serializar_Deve_TerOMesEAsDespesasPendentes(DespesaSimples despesa, Beneficiario beneficiario)
    {
        JsonObject json = Serializar(despesa, beneficiario);

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "despesasPendentes");
        DespesasPendentesDoMesLidas lidas = new(json);
        lidas.Mes.Should().Be(despesa.MesReferencia.ToString());
        lidas.DespesasPendentes.Should().ContainSingle();
    }

    // Categoria, forma de pagamento e id do beneficiário não vão ao modelo.
    [Theory, DomainAutoData]
    public void Serializar_Deve_TerSomenteOsCamposPermitidosNaDespesaENoBeneficiario(DespesaSimples despesa, Beneficiario beneficiario)
    {
        JsonObject json = Serializar(despesa, beneficiario);

        JsonObject despesaPendente = json["despesasPendentes"]![0]!.AsObject();
        despesaPendente.Select(campo => campo.Key).Should().BeEquivalentTo("despesa", "beneficiario");
        despesaPendente["despesa"]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("id", "descricao", "dataOcorrencia", "valor", "mes", "status");
        despesaPendente["beneficiario"]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("nome", "aliases");
        json.ToJsonString().Should().NotContain(beneficiario.Id.Value.ToString());
    }

    [Theory, DomainAutoData]
    public void Serializar_Quando_DespesaAConferir_Deve_IndicarAConferir(DespesaAdiada despesa, Beneficiario beneficiario)
    {
        JsonObject json = despesa.ObterNoMes(despesa.MesReferencia).ParaModelo(beneficiario, aConferir: true).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("despesa", "beneficiario", "aConferir");
        new DespesaPendenteLida(json).AConferir.Should().BeTrue();
    }

    [Theory, TextoSemDocumentoAutoData]
    public void Serializar_Deve_LevarADespesaEOBeneficiarioDela(DespesaSimples despesa, Beneficiario beneficiario)
    {
        JsonObject json = Serializar(despesa, beneficiario);

        DespesaPendenteLida lida = new DespesasPendentesDoMesLidas(json).DespesasPendentes.Single();
        lida.Despesa.Id.Should().Be(despesa.Id.Value);
        lida.Despesa.Status.Should().Be(StatusPagamento.Pendente.Name);
        lida.Beneficiario.Nome.Should().Be(beneficiario.Nome);
        lida.Beneficiario.Aliases.Should().Equal(beneficiario.Aliases.Select(alias => alias.Alias.TextoOriginal));
    }

    [Theory]
    [InlineDomainAutoData(FormaDocumento.CpfComPontuacao)]
    [InlineDomainAutoData(FormaDocumento.CnpjPuro)]
    [InlineDomainAutoData(FormaDocumento.CnpjComLetrasComPontuacao)]
    public void Serializar_Quando_DocumentoNoNomeENosAliasesDoBeneficiario_Deve_SairMascarado(
        FormaDocumento forma,
        DocumentosDeTeste documentos,
        DespesaSimples despesa,
        Fixture fixture)
    {
        fixture.Inject((Alias)$"PIX FULANO {documentos.Em(forma)}");
        Beneficiario beneficiario = fixture.Create<Beneficiario>();
        beneficiario.Renomear((TextoObrigatorio)$"FULANO {documentos.Em(forma)}");

        JsonObject json = Serializar(despesa, beneficiario);

        BeneficiarioLido lido = new DespesasPendentesDoMesLidas(json).DespesasPendentes.Single().Beneficiario;
        lido.Nome.Should().Be($"FULANO {documentos.Mascarado(forma)}");
        lido.Aliases.Should().Equal($"PIX FULANO {documentos.Mascarado(forma)}");
    }

    [Fact]
    public void Serializar_Quando_Falha_Deve_TerApenasOErro()
    {
        JsonObject json = DespesasPendentesDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(ErrosParaModelo.Consulta.MesInvalido.Mensagem);
    }

    private static JsonObject Serializar(DespesaSimples despesa, Beneficiario beneficiario)
    {
        MesReferencia mes = despesa.MesReferencia;

        return DespesasPendentesDoMesParaModelo
            .De(mes, [despesa.ObterNoMes(mes).ParaModelo(beneficiario, aConferir: false)])
            .Serializar();
    }
}
