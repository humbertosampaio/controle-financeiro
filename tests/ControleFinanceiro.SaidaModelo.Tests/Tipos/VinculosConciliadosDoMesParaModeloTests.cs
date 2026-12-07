using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Respostas;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class VinculosConciliadosDoMesParaModeloTests
{
    [Theory, DomainAutoData]
    public void Serializar_Deve_TerOMesEOsVinculos(MesReferencia mes, IdTransacao idTransacao, IdDespesa idDespesa)
    {
        JsonObject json = Serializar(mes, idTransacao, idDespesa);

        json.Select(campo => campo.Key).Should().BeEquivalentTo("mes", "vinculos");
        VinculosConciliadosDoMesLidos lidos = new(json);
        lidos.Mes.Should().Be(mes.ToString());
        lidos.Vinculos.Should().ContainSingle();
    }

    // O gabarito leva só ids e marcas: nenhum texto de transação ou de despesa.
    [Theory, DomainAutoData]
    public void Serializar_Deve_TerApenasIdsEMarcasNoVinculo(MesReferencia mes, IdTransacao idTransacao, IdDespesa idDespesa)
    {
        JsonObject json = Serializar(mes, idTransacao, idDespesa);

        json["vinculos"]![0]!.AsObject()
            .Select(campo => campo.Key)
            .Should().BeEquivalentTo("idTransacao", "idDespesa", "despesaNoMes", "transacaoNoMes", "apenasDocumento");
    }

    [Theory, DomainAutoData]
    public void Serializar_Deve_LevarOParEAsMarcas(MesReferencia mes, IdTransacao idTransacao, IdDespesa idDespesa)
    {
        JsonObject json = Serializar(mes, idTransacao, idDespesa);

        VinculoConciliadoLido lido = new VinculosConciliadosDoMesLidos(json).Vinculos.Single();
        lido.IdTransacao.Should().Be(idTransacao.Value);
        lido.IdDespesa.Should().Be(idDespesa.Value);
        lido.DespesaNoMes.Should().BeTrue();
        lido.TransacaoNoMes.Should().BeFalse();
        lido.ApenasDocumento.Should().BeTrue();
    }

    [Fact]
    public void Serializar_Quando_Falha_Deve_TerApenasOErro()
    {
        JsonObject json = VinculosConciliadosDoMesParaModelo.Falha(ErrosParaModelo.Consulta.MesInvalido).Serializar();

        json.Select(campo => campo.Key).Should().Equal("erro");
        ErroLido.DoEnvelope(json).Mensagem.Should().Be(ErrosParaModelo.Consulta.MesInvalido.Mensagem);
    }

    private static JsonObject Serializar(MesReferencia mes, IdTransacao idTransacao, IdDespesa idDespesa)
    {
        VinculoConciliadoParaModelo vinculo = VinculoConciliadoParaModelo.De(
            idTransacao,
            idDespesa,
            despesaNoMes: true,
            transacaoNoMes: false,
            apenasDocumento: true);

        return VinculosConciliadosDoMesParaModelo.De(mes, [vinculo]).Serializar();
    }
}
