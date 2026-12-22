using Anthropic;
using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Cli;
using ControleFinanceiro.Application;
using ControleFinanceiro.Domain;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Mcp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;
using Architecture = ArchUnitNET.Domain.Architecture;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// A arquitetura que o <see cref="SaidaModeloArquiteturaTests"/> e o <see cref="AgenteArquiteturaTests"/> dividem: o SDK
/// da Anthropic, o maior assembly que elas olham, é carregado uma vez só. O <see cref="Lazy{T}"/> a carrega na primeira
/// regra que a usa, e não quando uma das classes só lê um assembly.
/// </summary>
internal static class ArquiteturaQuemFalaComOModelo
{
    private static readonly Lazy<Architecture> _arquitetura = new(() => new ArchLoader()
        .LoadAssemblies(
            typeof(McpAssemblyMarker).Assembly,
            typeof(AgenteAssemblyMarker).Assembly,
            typeof(DestinoSugestoesConsole).Assembly,
            typeof(ApplicationAssemblyMarker).Assembly,
            typeof(DomainAssemblyMarker).Assembly,
            typeof(PersistenceAssemblyMarker).Assembly,
            typeof(PluggyAssemblyMarker).Assembly,
            typeof(DbContext).Assembly,
            typeof(RelationalDatabaseFacadeExtensions).Assembly,
            typeof(McpServer).Assembly,
            typeof(IChatClient).Assembly,
            typeof(AnthropicClient).Assembly)
        .Build());

    internal static Architecture Arquitetura => _arquitetura.Value;
}
