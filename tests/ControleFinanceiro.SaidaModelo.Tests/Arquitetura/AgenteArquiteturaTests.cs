using Anthropic;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.xUnit;
using ControleFinanceiro.Agente;
using ControleFinanceiro.Agente.Avaliacao;
using ControleFinanceiro.Agente.Conversa;
using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Agente.Vinculacao;
using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Conciliacao;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Application.Validation.Options;
using ControleFinanceiro.Domain;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Mcp;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Server;
using System.Reflection;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// O que o agente manda à Claude API: os dados chegam só pelo servidor MCP, só a conversa fala com o modelo, só o registro
/// conhece o SDK da Anthropic, e a sugestão nunca volta ao modelo. As regras comuns a quem fala com o modelo estão no
/// <see cref="SaidaModeloArquiteturaTests"/>.
/// </summary>
public sealed class AgenteArquiteturaTests
{
    private static readonly Assembly _agente = typeof(AgenteAssemblyMarker).Assembly;
    private static readonly Assembly _application = typeof(ApplicationAssemblyMarker).Assembly;
    private static readonly Assembly _domain = typeof(DomainAssemblyMarker).Assembly;
    private static readonly Assembly _mcp = typeof(McpAssemblyMarker).Assembly;
    private static readonly Assembly _sdkAnthropic = typeof(AnthropicClient).Assembly;

    /// <summary>O único tipo que monta a conversa e chama o modelo.</summary>
    private const string NomeConversa = "ControleFinanceiro.Agente.Conversa.ConversaConciliacao";

    /// <summary>O único tipo que conhece o SDK da Anthropic: monta o <see cref="IChatClient"/> dele.</summary>
    private const string NomeRegistro = "ControleFinanceiro.Agente.DependencyInjection";

    /// <summary>
    /// Nenhum serviço da Application, como o <c>ConciliacaoParaModeloService</c>: um dado que chegasse ao modelo por eles
    /// não passaria pelo servidor. Ficam os nomes das ferramentas, os tipos de saída e as opções com que são serializados,
    /// a porta de destino, a validação e as feature flags, que o agente liga no servidor em modo de avaliação.
    /// </summary>
    [Fact]
    public void Agente_Deve_NaoUsarServicosApplication()
    {
        Type[] proibidos = TiposDe(_application)
            .Where(tipo => tipo != typeof(Tools)
                && tipo != typeof(Features)
                && tipo != typeof(ISaidaModelo)
                && tipo != typeof(SerializacaoModelo)
                && tipo != typeof(IDestinoSugestoes)
                && tipo.Namespace != typeof(ServiceCollectionExtensions).Namespace)
            .ToArray();

        TiposDoAgente().Should().NotDependOnAny(proibidos).Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    [Theory]
    [InlineData("ControleFinanceiro.Infrastructure.Persistence")]
    [InlineData("ControleFinanceiro.Infrastructure.Pluggy")]
    public void Agente_Deve_NaoReferenciarPersistenceNemPluggy(string assembly)
    {
        _agente.GetReferencedAssemblies().Select(referencia => referencia.Name).Should().NotContain(assembly);
    }

    [Fact]
    public void Agente_Deve_FalarComOModeloSoPelaConversa()
    {
        TiposDoAgenteMenos(NomeConversa)
            .Should().NotDependOnAny(typeof(ChatMessage), typeof(FunctionResultContent))
            .Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    /// <summary>O registro monta o <see cref="IChatClient"/> da Claude API, e só a conversa o chama.</summary>
    [Fact]
    public void Agente_Deve_UsarOIChatClientSoNaConversaENoRegistro()
    {
        TiposDoAgenteMenos(NomeConversa, NomeRegistro)
            .Should().NotDependOnAny(typeof(IChatClient))
            .Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    /// <summary>
    /// A ferramenta do servidor devolve o texto como <see cref="TextContent"/>, e o <see cref="ResultadoFerramentaServidor"/>
    /// o lê sem montar mensagem: é a única exceção.
    /// </summary>
    [Fact]
    public void Agente_Deve_LerTextContentSoNaConversaENaLeituraDoServidor()
    {
        TiposDoAgenteMenos(NomeConversa, typeof(ResultadoFerramentaServidor).FullName!)
            .Should().NotDependOnAny(typeof(TextContent))
            .Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    [Fact]
    public void Agente_Deve_UsarOSdkAnthropicSoNoRegistro()
    {
        Type[] sdk = TiposDe(_sdkAnthropic).ToArray();

        TiposDoAgenteMenos(NomeRegistro).Should().NotDependOnAny(sdk).Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    /// <summary>
    /// Quem grava é o código do agente, depois da conversa: nem a conversa, nem as ferramentas que o modelo recebe, nem a
    /// avaliação alcançam a gravação.
    /// </summary>
    [Theory]
    [InlineData(typeof(ConversaConciliacao))]
    [InlineData(typeof(FerramentasPermitidas))]
    [InlineData(typeof(AvaliacaoConciliacao))]
    public void ConversaFerramentasEAvaliacao_Deve_NaoDependerDaVinculacao(Type tipoDaPasta)
    {
        Type[] vinculacao = TiposDe(_agente).Where(tipo => tipo.Namespace == typeof(VinculadorSugestoes).Namespace).ToArray();

        Types().That().ResideInNamespace(tipoDaPasta.Namespace!)
            .Should().NotDependOnAny(vinculacao)
            .Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    /// <summary>
    /// O retorno das ferramentas locais vai ao modelo: como as ferramentas do servidor, elas devolvem só tipos de saída. O
    /// que elas expõem ao modelo são os métodos públicos de instância.
    /// </summary>
    [Fact]
    public void FerramentasLocais_Deve_DevolverSoTiposDeSaida()
    {
        IEnumerable<MethodInfo> ferramentas = _agente
            .GetTypes()
            .Where(tipo => tipo.Name.EndsWith("Ferramenta", StringComparison.Ordinal))
            .SelectMany(tipo => tipo.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(metodo => !metodo.IsSpecialName);

        ferramentas.Should().NotBeEmpty();
        ferramentas
            .Where(ferramenta => !SaidaModeloArquiteturaTests.DevolveSaida(ferramenta.ReturnType))
            .Select(ferramenta => ferramenta.Name)
            .Should().BeEmpty();
    }

    /// <summary>
    /// A lista fechada só tem ferramentas de leitura do servidor, gabarito incluído, conferidas pelo atributo, sem Docker. O
    /// agente também as recusa na partida quando o servidor não as anuncia como só leitura.
    /// </summary>
    [Fact]
    public void FerramentasPermitidas_Deve_SerSoLeituraDoServidor()
    {
        Dictionary<string, McpServerToolAttribute> doServidor = _mcp
            .GetTypes()
            .SelectMany(tipo => tipo.GetMethods(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            .Select(metodo => metodo.GetCustomAttribute<McpServerToolAttribute>())
            .OfType<McpServerToolAttribute>()
            .ToDictionary(atributo => atributo.Name!);
        string[] permitidas = FerramentasPermitidas.Leitura
            .Append(FerramentasPermitidas.PreverVinculo)
            .Append(FerramentasPermitidas.Gabarito)
            .ToArray();

        permitidas.Should().OnlyContain(nome => doServidor.ContainsKey(nome) && doServidor[nome].ReadOnly);
        permitidas.Should().NotContain(nome => nome.StartsWith("confirmar_", StringComparison.Ordinal));
    }

    /// <summary>A sugestão é texto do modelo que vai só ao destino local: nenhum tipo de saída a leva de volta à API.</summary>
    [Fact]
    public void TiposDeSaida_Deve_NaoDependerDaSugestao()
    {
        Type[] sugestao = TiposDe(_domain).Where(tipo => tipo.Namespace == typeof(SugestaoVinculo).Namespace).ToArray();

        Types().That().ImplementInterface(typeof(ISaidaModelo))
            .Should().NotDependOnAny(sugestao)
            .Check(ArquiteturaQuemFalaComOModelo.Arquitetura);
    }

    private static GivenTypesConjunction TiposDoAgente() => Types().That().ResideInAssembly(_agente);

    /// <summary>Os tipos do agente, menos os <paramref name="nomes"/> e os que o compilador gera dentro deles, como o do <c>async</c>.</summary>
    private static GivenTypesConjunction TiposDoAgenteMenos(params string[] nomes)
    {
        GivenTypesConjunction tipos = TiposDoAgente();
        foreach (Type excluido in _agente.GetTypes().Where(tipo => nomes.Any(nome => tipo.FullName == nome || tipo.FullName!.StartsWith(nome + "+", StringComparison.Ordinal))))
            tipos = tipos.And().DoNotHaveFullName(excluido.FullName!);

        return tipos;
    }

    /// <summary>Sem os tipos que o compilador gera, que o ArchUnitNET não carrega.</summary>
    private static IEnumerable<Type> TiposDe(Assembly assembly) => assembly.GetTypes().Where(tipo => tipo.FullName?.Contains('<') == false);
}
