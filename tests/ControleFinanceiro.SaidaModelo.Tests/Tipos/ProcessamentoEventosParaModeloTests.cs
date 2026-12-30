using AutoFixture.Xunit2;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Tests.Shared.Respostas;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.SaidaModelo.Tests.Tipos;

public sealed class ProcessamentoEventosParaModeloTests
{
    [Theory, AutoData]
    public void Serializar_Deve_TerApenasAsDuasContagens(EventosPendentesDto contagem)
    {
        JsonObject json = ProcessamentoEventosParaModelo.De(contagem).Serializar();

        json.Select(campo => campo.Key).Should().BeEquivalentTo("pendentesSemFalha", "pendentesComFalha");
        json["pendentesSemFalha"]!.GetValue<int>().Should().Be(contagem.QuantidadePendentesSemFalha);
        json["pendentesComFalha"]!.GetValue<int>().Should().Be(contagem.QuantidadePendentesComFalha);
    }
}
