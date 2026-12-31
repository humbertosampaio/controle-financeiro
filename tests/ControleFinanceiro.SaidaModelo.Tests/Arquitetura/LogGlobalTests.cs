using ControleFinanceiro.Observabilidade;
using Microsoft.Extensions.Hosting;
using Serilog;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// Cada host registra e fecha o próprio logger, pelo
/// <see cref="LoggingExtensions.AddLogging(IHostApplicationBuilder, Action{LoggerConfiguration})"/>, pelo
/// <see cref="LoggingExtensions.RegistrarFalhaFatal(IHostApplicationBuilder, Exception, string)"/> e pelo
/// <see cref="LoggingExtensions.FecharLogAsync(IHostApplicationBuilder)"/>. O <see cref="Log"/> do Serilog é um só no processo: com mais de um host nele,
/// como as APIs em memória dos testes, um registraria no log do outro ou o fecharia. A conferência lê os metadados porque o
/// ArchUnitNET não vê o corpo assíncrono do <c>Program.cs</c>, que é onde o log se fecha.
/// </summary>
public sealed class LogGlobalTests
{
    private static readonly string[] _hosts =
    [
        "ControleFinanceiro.Agente.Cli",
        "ControleFinanceiro.Mcp",
        "ControleFinanceiro.WebApi",
        "ControleFinanceiro.Worker"
    ];

    [Fact]
    public void Projetos_Deve_NaoUsarOLogGlobal()
    {
        string[] projetos = Directory
            .GetFiles(AppContext.BaseDirectory, "ControleFinanceiro.*.dll")
            .Where(caminho => !Path.GetFileName(caminho).Contains(".Tests", StringComparison.Ordinal))
            .ToArray();

        projetos.Select(Path.GetFileNameWithoutExtension).Should().Contain(_hosts);
        projetos.Where(UsaLogGlobal).Select(Path.GetFileNameWithoutExtension).Should().BeEmpty();
    }

    private static bool UsaLogGlobal(string caminhoAssembly)
    {
        using PEReader leitor = new(File.OpenRead(caminhoAssembly));
        MetadataReader metadados = leitor.GetMetadataReader();

        return metadados.TypeReferences
            .Select(metadados.GetTypeReference)
            .Any(tipo => metadados.StringComparer.Equals(tipo.Name, nameof(Log))
                && metadados.StringComparer.Equals(tipo.Namespace, typeof(Log).Namespace!));
    }
}
