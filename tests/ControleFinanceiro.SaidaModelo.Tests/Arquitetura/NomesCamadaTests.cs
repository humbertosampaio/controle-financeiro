using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Infrastructure.Importacao;
using ControleFinanceiro.Infrastructure.Persistence;
using ControleFinanceiro.Mcp;
using ControleFinanceiro.Worker;
using System.Reflection;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// O sufixo diz a camada: o serviço de domínio termina em <c>Service</c> e o da Application em <c>AppService</c>, ou em
/// <c>ParaModeloService</c> quando fala com o modelo; o que a Application devolve termina em <c>Dto</c>, e o domínio não
/// usa nenhum dos dois sufixos da Application. Todo evento de domínio, em qualquer projeto de <c>src</c>, é uma classe
/// pública do Domain, termina em <c>Event</c>, declara um nome estável só dele e tem ao menos um tratador na Application,
/// que termina em <c>EventHandler</c>.
/// </summary>
public sealed class NomesCamadaTests
{
    private static readonly Assembly _application = typeof(ApplicationAssemblyMarker).Assembly;
    private static readonly Assembly _domain = typeof(DomainAssemblyMarker).Assembly;

    // Todos os tipos, e não só os exportados, para que um evento internal ou fora do Domain também seja conferido.
    private static readonly Type[] _eventos = new[]
        {
            _domain,
            _application,
            typeof(PersistenceAssemblyMarker).Assembly,
            typeof(ImportacaoAssemblyMarker).Assembly,
            typeof(McpAssemblyMarker).Assembly,
            typeof(WorkerAssemblyMarker).Assembly,
        }
        .SelectMany(assembly => assembly.GetTypes())
        .Where(tipo => !tipo.IsAbstract && !tipo.IsInterface && tipo.IsAssignableTo(typeof(IDomainEvent)))
        .ToArray();

    [Fact]
    public void ServicosApplication_Deve_TerminarEmAppServiceOuParaModeloService()
    {
        IEnumerable<string> servicos = NomesPublicos(_application).Where(nome => nome.EndsWith("Service", StringComparison.Ordinal));

        servicos.Should().OnlyContain(nome => nome.EndsWith("AppService", StringComparison.Ordinal) || nome.EndsWith("ParaModeloService", StringComparison.Ordinal));
    }

    [Fact]
    public void TiposDomain_Deve_FicarSemOsSufixosApplication()
    {
        NomesPublicos(_domain).Should().NotContain(nome => nome.EndsWith("AppService", StringComparison.Ordinal) || nome.EndsWith("Dto", StringComparison.Ordinal));
    }

    [Fact]
    public void Eventos_Deve_SerClassesPublicasDomain()
    {
        _eventos.Should().NotBeEmpty().And.OnlyContain(tipo => tipo.IsClass && tipo.IsPublic && tipo.Assembly == _domain);
    }

    [Fact]
    public void Eventos_Deve_TerminarEmEvent()
    {
        _eventos.Should().NotBeEmpty().And.OnlyContain(tipo => tipo.Name.EndsWith("Event", StringComparison.Ordinal));
    }

    [Fact]
    public void Eventos_Deve_DeclararNomesEstaveisDistintos()
    {
        string?[] nomes = _eventos
            .Select(tipo => tipo.GetCustomAttribute<DomainEventNameAttribute>()?.Name)
            .ToArray();

        nomes.Should().NotBeEmpty().And.OnlyContain(nome => !string.IsNullOrWhiteSpace(nome)).And.OnlyHaveUniqueItems();
    }

    [Fact]
    public void TratadoresApplication_Deve_TerminarEmEventHandler()
    {
        IEnumerable<Type> tratadores = _application.GetTypes().Where(tipo => tipo.IsClass && EventosTratados(tipo).Any());

        tratadores.Should().NotBeEmpty().And.OnlyContain(tipo => tipo.Name.EndsWith("EventHandler", StringComparison.Ordinal));
    }

    [Fact]
    public void Eventos_Deve_TerAoMenosUmTratador()
    {
        Type[] tratados = _application.GetTypes()
            .Where(tipo => tipo.IsClass)
            .SelectMany(EventosTratados)
            .ToArray();

        _eventos.Should().NotBeEmpty().And.OnlyContain(evento => tratados.Contains(evento));
    }

    private static IEnumerable<Type> EventosTratados(Type tipo)
    {
        return tipo.GetInterfaces()
            .Where(interfaceTipo => interfaceTipo.IsGenericType && interfaceTipo.GetGenericTypeDefinition() == typeof(IEventHandler<>))
            .Select(interfaceTipo => interfaceTipo.GetGenericArguments()[0]);
    }

    private static IEnumerable<string> NomesPublicos(Assembly assembly) =>
        assembly.GetExportedTypes().Where(tipo => !tipo.IsNested).Select(tipo => tipo.Name);
}
