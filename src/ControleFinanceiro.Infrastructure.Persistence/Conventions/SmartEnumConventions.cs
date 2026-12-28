using Ardalis.SmartEnum;
using Ardalis.SmartEnum.EFCore;
using ControleFinanceiro.Domain;
using Microsoft.EntityFrameworkCore;

namespace ControleFinanceiro.Infrastructure.Persistence.Conventions;

/// <summary>
/// Todo SmartEnum do domínio grava o <see cref="SmartEnum{TEnum,TValue}.Value"/>, sem configuração por
/// propriedade, onde quer que ela esteja: numa entidade, numa filha da hierarquia ou num complex type. O
/// <c>ConfigureSmartEnum()</c> do pacote só acha os SmartEnums das entidades que têm <see cref="DbSet{TEntity}"/>.
/// </summary>
internal static class SmartEnumConventions
{
    extension(ModelConfigurationBuilder configurationBuilder)
    {
        public void ConfigurarSmartEnums()
        {
            foreach (Type tipo in typeof(DomainAssemblyMarker).Assembly.GetTypes())
            {
                if (tipo.IsSmartEnum(out Type[] argumentos))
                {
                    configurationBuilder
                        .Properties(tipo)
                        .HaveConversion(typeof(SmartEnumConverter<,>).MakeGenericType(argumentos));
                }
            }
        }
    }
}
