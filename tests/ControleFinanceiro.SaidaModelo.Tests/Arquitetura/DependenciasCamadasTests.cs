using ArchUnitNET.xUnit;
using ControleFinanceiro.Application;
using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.IA.Escritas;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain;
using ControleFinanceiro.Infrastructure.Pluggy;
using System.Reflection;
using System.Text.RegularExpressions;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Architecture = ArchUnitNET.Domain.Architecture;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// O domínio não conhece infraestrutura: nenhum tipo do Domain usa EF Core, ASP.NET nem Npgsql (inviolável 4 do
/// <c>CLAUDE.md</c> da raiz), nem tipo de outro projeto da solução. A Application também não usa infraestrutura, e dos
/// projetos da solução usa só o Domain. O adaptador da Pluggy usa só a Application e o Domain, e o SDK da Pluggy não sai
/// dele. Conta o uso no código: uma referência declarada no <c>.csproj</c> e sem uso não é conferida.
/// </summary>
public sealed class DependenciasCamadasTests
{
    private static readonly Assembly _application = typeof(ApplicationAssemblyMarker).Assembly;
    private static readonly Assembly _domain = typeof(DomainAssemblyMarker).Assembly;
    private static readonly Assembly _pluggy = typeof(PluggyAssemblyMarker).Assembly;

    private static readonly Assembly[] _camadas = [_application, _domain, _pluggy];

    /// <summary>
    /// A BCL, que nenhuma regra cita: fica de fora entre as referências diretas. As demais entram pelo nome, qualquer que
    /// seja, porque o nome do assembly nem sempre segue o namespace que as regras olham: o
    /// <c>Microsoft.Extensions.Features</c> traz o <c>Microsoft.AspNetCore.Http.Features</c>.
    /// </summary>
    private const string ReferenciasBcl = @"^(System(\..*)?|netstandard|mscorlib)$";

    private static readonly Architecture _arquitetura = new ArchLoader()
        .LoadAssemblies(_camadas.Concat(CarregarReferenciasDiretas()).ToArray())
        .Build();

    private const string NamespacesInfraestrutura = @"^(Microsoft\.EntityFrameworkCore|Microsoft\.AspNetCore|Npgsql)(\..*)?$";

    [Fact]
    public void Domain_Deve_NaoUsarInfraestrutura()
    {
        Types().That().ResideInAssembly(_domain)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(NamespacesInfraestrutura))
            .Check(_arquitetura);
    }

    [Fact]
    public void Domain_Deve_NaoUsarOutroProjetoSolucao()
    {
        Types().That().ResideInAssembly(_domain)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(@"^ControleFinanceiro\.")
                .And().DoNotResideInAssembly(_domain))
            .Check(_arquitetura);
    }

    [Fact]
    public void Application_Deve_NaoUsarInfraestrutura()
    {
        Types().That().ResideInAssembly(_application)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(NamespacesInfraestrutura))
            .Check(_arquitetura);
    }

    [Fact]
    public void Application_Deve_UsarApenasDomainEntreProjetosSolucao()
    {
        Types().That().ResideInAssembly(_application)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(@"^ControleFinanceiro\.")
                .And().DoNotResideInAssembly(_application)
                .And().DoNotResideInAssembly(_domain))
            .Check(_arquitetura);
    }

    /// <summary>
    /// Quem commita é o entrypoint que iniciou o processo. São exceções a sincronização, que grava cada conta e cada
    /// fatura à parte, e os serviços do modelo, que gravam a confirmação da ferramenta.
    /// </summary>
    [Fact]
    public void Application_Deve_NaoCommitarForaDaSincronizacaoEDoModelo()
    {
        Types().That().ResideInAssembly(_application)
            .And().AreNot(
                typeof(SincronizacaoCartaoAppService),
                typeof(ImportacaoExtratoAppService),
                typeof(ImportacaoFaturaAppService),
                typeof(PagamentoFaturaParaModeloService),
                typeof(VinculoParaModeloService))
            .Should().NotDependOnAny(typeof(IUnitOfWork))
            .Check(_arquitetura);
    }

    [Fact]
    public void Pluggy_Deve_UsarApenasApplicationEDomainEntreProjetosSolucao()
    {
        Types().That().ResideInAssembly(_pluggy)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(@"^ControleFinanceiro\.")
                .And().DoNotResideInAssembly(_pluggy)
                .And().DoNotResideInAssembly(_application)
                .And().DoNotResideInAssembly(_domain))
            .Check(_arquitetura);
    }

    [Fact]
    public void SdkPluggy_Deve_SerUsadoApenasPeloAdaptador()
    {
        Types().That().ResideInNamespaceMatching(@"^ControleFinanceiro\.").And().DoNotResideInAssembly(_pluggy)
            .Should().NotDependOnAny(Types().That().ResideInNamespaceMatching(@"^Pluggy\.SDK(\..*)?$"))
            .Check(_arquitetura);
    }

    /// <summary>
    /// Falha fechado: uma camada que passe a usar um assembly proibido ganha a referência no metadado, e ele entra na
    /// arquitetura para a regra o pegar, seja qual for o nome dele. O destino de um type forward não entra: o filtro supõe
    /// que a infraestrutura chega às camadas pelo próprio assembly, e não por uma fachada fora da BCL.
    /// </summary>
    private static IEnumerable<Assembly> CarregarReferenciasDiretas()
    {
        string?[] camadas = _camadas.Select(camada => camada.GetName().Name).ToArray();

        return _camadas
            .SelectMany(camada => camada.GetReferencedAssemblies())
            .Where(referencia => !Regex.IsMatch(referencia.Name!, ReferenciasBcl) && !camadas.Contains(referencia.Name))
            .DistinctBy(referencia => referencia.Name)
            .Select(Assembly.Load);
    }
}
