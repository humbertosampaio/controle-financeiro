using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.Tests.Shared.AutoFixture.Attributes;
using ControleFinanceiro.Tests.Shared.Empresas;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Empresas;

/// <summary>
/// Monta a <see cref="Empresa"/> pelo <see cref="EmpresaFactory"/>, a única entrada, como a primeira do usuário, com um
/// alias. Com <c>[Frozen] Usuario</c> ou o <see cref="EmpresaAutoDataAttribute"/>, a empresa sai desse usuário.
/// </summary>
public sealed class EmpresaGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(Empresa))
            return new NoSpecimen();

        // O guid do AutoFixture às vezes forma um documento, que o alias recusa.
        AliasEmpresa alias = context
            .Create<Generator<string>>()
            .Select(AliasEmpresa.Criar)
            .First(a => a.IsSuccess)
            .Value;

        return context.Create<Usuario>().CadastrarEmpresa(context.Create<Cnpj>(), alias);
    }
}
