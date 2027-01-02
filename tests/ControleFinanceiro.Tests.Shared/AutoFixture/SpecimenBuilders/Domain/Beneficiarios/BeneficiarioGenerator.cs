using AutoFixture.Kernel;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared.AutoFixture.SpecimenBuilders.Domain.Beneficiarios;

/// <summary>
/// Monta o <see cref="Beneficiario"/> pela <see cref="BeneficiariosUsuario"/>, a única entrada, como o primeiro
/// beneficiário do usuário, com um alias. Com <c>[Frozen] IdUsuario</c> ou <c>[Frozen] Alias</c> no teste, o
/// beneficiário sai desse usuário ou com esse alias.
/// </summary>
public sealed class BeneficiarioGenerator : ISpecimenBuilder
{
    public object Create(object request, ISpecimenContext context)
    {
        if (request is not Type t || t != typeof(Beneficiario))
            return new NoSpecimen();

        BeneficiarioNovo novo = new(context.Create<TextoObrigatorio>(), context.Create<Alias>());

        return new BeneficiariosUsuario(context.Create<IdUsuario>(), beneficiarios: [])
            .Resolver([novo])
            .Value[0];
    }
}
