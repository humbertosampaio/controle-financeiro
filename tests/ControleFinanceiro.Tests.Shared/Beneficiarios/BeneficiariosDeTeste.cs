using ControleFinanceiro.Domain.Beneficiarios;

namespace ControleFinanceiro.Tests.Shared.Beneficiarios;

/// <summary>Junta os beneficiários do teste na <see cref="BeneficiariosUsuario"/> do dono deles.</summary>
public static class BeneficiariosDeTeste
{
    extension(Beneficiario beneficiario)
    {
        /// <summary>Os beneficiários do dono deste: ele e os <paramref name="outros"/>, na ordem.</summary>
        public BeneficiariosUsuario MontarBeneficiariosUsuario(params IEnumerable<Beneficiario> outros) =>
            new(beneficiario.IdUsuario, [beneficiario, .. outros]);
    }
}
