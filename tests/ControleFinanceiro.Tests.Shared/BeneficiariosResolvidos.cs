using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>
/// Os beneficiários que deixam resolvidos os textos de beneficiário de um lote, para o teste que precisa das despesas que
/// as compras do cartão só ganham com o beneficiário.
/// </summary>
public static class BeneficiariosResolvidos
{
    /// <returns>Um beneficiário do usuário por texto pendente, com o próprio texto como nome e alias.</returns>
    public static IReadOnlyList<Beneficiario> Dos(IdUsuario idUsuario, IEnumerable<Lancamento> lancamentos)
    {
        IEnumerable<BeneficiarioNovo> novos = AliasesBeneficiarioPendentesService
            .Listar(idUsuario, beneficiariosDoUsuario: [], lancamentos)
            .Select(alias => new BeneficiarioNovo((TextoObrigatorio)alias.TextoOriginal, alias));

        return BeneficiarioFactory.Resolver(idUsuario, beneficiariosDoUsuario: [], novos).Value;
    }
}
