using ArchUnitNET.xUnit;
using Ardalis.SmartEnum.EFCore;
using ControleFinanceiro.Infrastructure.Persistence;
using System.Reflection;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Architecture = ArchUnitNET.Domain.Architecture;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// O SmartEnum não ganha conversão na configuração: o <c>ConfigureSmartEnum()</c> do
/// <see cref="ControleFinanceiroDbContext"/> já grava o <c>Value</c> de todos. A exceção é o SmartEnum dentro de
/// complex type, que a convenção não alcança: a configuração que o declara entra na lista, com o comentário no lugar.
/// </summary>
public sealed class ConversaoSmartEnumTests
{
    private static readonly Assembly _persistence = typeof(PersistenceAssemblyMarker).Assembly;

    /// <summary>A regra só olha a Persistence e o conversor: o EF e o Npgsql, que ela não cita, ficam de fora.</summary>
    private static readonly Architecture _arquitetura = new ArchLoader()
        .LoadAssemblies(_persistence, typeof(SmartEnumConverter<,>).Assembly)
        .Build();

    /// <summary>
    /// Convertem o <c>Pagamento.Status</c>, que mora num complex type. São <c>internal</c>, então entram pelo nome: o
    /// rename de uma delas faz o teste falhar.
    /// </summary>
    private const string ConfiguracoesComplexType =
        @"^ControleFinanceiro\.Infrastructure\.Persistence\.Despesas\.(DespesaInteiraConfiguration|ParcelaDespesaConfiguration)$";

    [Fact]
    public void Persistence_Deve_NaoConverterSmartEnumNaConfiguracao()
    {
        Types().That().ResideInAssembly(_persistence)
            .And().DoNotHaveFullNameMatching(ConfiguracoesComplexType)
            .Should().NotDependOnAny(Types().That().HaveFullNameMatching(@"^Ardalis\.SmartEnum\.EFCore\.SmartEnumConverter`\d+$"))
            .Because("o ConfigureSmartEnum() do ControleFinanceiroDbContext já converte todo SmartEnum; só o de complex type, que ele não alcança, declara a conversão e entra na lista de exceções do teste")
            .Check(_arquitetura);
    }
}
