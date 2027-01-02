using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using System.Xml.Linq;

namespace ControleFinanceiro.WebApi.Tests.Infraestrutura;

public sealed class PluggySimuladaImagemTests
{
    private const string Pacote = "WireMock.Net.Testcontainers";

    [Fact]
    public void Tag_Quando_ComparadaAoPacote_Deve_TerAMesmaMajor()
    {
        // Num PR do Dependabot que sobe a major do pacote, este teste falha e aponta a tag a atualizar.
        Version.Parse(PluggySimulada.Tag).Major.Should().Be(
            LerVersaoPacote().Major,
            $"a tag de {nameof(PluggySimulada)} precisa ser de uma imagem da major do {Pacote} do Directory.Packages.props");
    }

    [Fact]
    public void Tag_Quando_ComparadaAoPacote_Deve_NaoPassarDaVersaoDele()
    {
        Version.Parse(PluggySimulada.Tag).Should().BeLessThanOrEqualTo(
            LerVersaoPacote(),
            $"a tag de {nameof(PluggySimulada)} precisa ser a da última imagem publicada até a versão do {Pacote}");
    }

    private static Version LerVersaoPacote()
    {
        string pacotes = Path.Combine(AppContext.BaseDirectory, "Infraestrutura", "Directory.Packages.props");
        string versao = XDocument.Load(pacotes)
            .Descendants("PackageVersion")
            .Single(pacote => (string?)pacote.Attribute("Include") == Pacote)
            .Attribute("Version")!
            .Value;

        return Version.Parse(versao);
    }
}
