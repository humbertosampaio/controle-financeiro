using ArchUnitNET.xUnit;
using Ardalis.SmartEnum.EFCore;
using ControleFinanceiro.Infrastructure.Persistence;
using System.Reflection;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Architecture = ArchUnitNET.Domain.Architecture;
using ArchLoader = ArchUnitNET.Loader.ArchLoader;

namespace ControleFinanceiro.SaidaModelo.Tests.Arquitetura;

/// <summary>
/// O SmartEnum não ganha conversão na configuração: a convenção que o <see cref="ControleFinanceiroDbContext"/> liga já
/// grava o <see cref="Ardalis.SmartEnum.SmartEnum{TEnum,TValue}.Value"/> de todos, também o de complex type e o declarado só numa filha da hierarquia.
/// </summary>
public sealed class ConversaoSmartEnumTests
{
    private static readonly Assembly _persistence = typeof(PersistenceAssemblyMarker).Assembly;

    /// <summary>A regra só olha a Persistence e o conversor: o EF e o Npgsql, que ela não cita, ficam de fora.</summary>
    private static readonly Architecture _arquitetura = new ArchLoader()
        .LoadAssemblies(_persistence, typeof(SmartEnumConverter<,>).Assembly)
        .Build();

    /// <summary>A convenção, a única que usa o conversor. É <c>internal</c>, então entra pelo nome: o rename faz o teste falhar.</summary>
    private const string Convencao = @"^ControleFinanceiro\.Infrastructure\.Persistence\.Conventions\.SmartEnumConventions";

    [Fact]
    public void Persistence_Deve_NaoConverterSmartEnumNaConfiguracao()
    {
        Types().That().ResideInAssembly(_persistence)
            .And().DoNotHaveFullNameMatching(Convencao)
            .Should().NotDependOnAny(Types().That().HaveFullNameMatching(@"^Ardalis\.SmartEnum\.EFCore\.SmartEnumConverter`\d+$"))
            .Because("a SmartEnumConventions já converte todo SmartEnum do domínio, onde quer que a propriedade esteja")
            .Check(_arquitetura);
    }
}
