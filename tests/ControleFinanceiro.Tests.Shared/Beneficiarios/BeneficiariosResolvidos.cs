using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Tests.Shared.Beneficiarios;

/// <summary>
/// Os beneficiários que deixam resolvidos os textos de beneficiário de um lote, para o teste que precisa das despesas que
/// as compras do cartão só ganham com o beneficiário.
/// </summary>
public static class BeneficiariosResolvidos
{
    /// <returns>Um beneficiário do usuário por texto pendente, com o próprio texto como nome e alias.</returns>
    public static BeneficiariosUsuario Dos(IdUsuario idUsuario, IEnumerable<Lancamento> lancamentos)
    {
        BeneficiariosUsuario beneficiarios = new(idUsuario, beneficiarios: []);
        Resolver(beneficiarios, lancamentos);

        return beneficiarios;
    }

    /// <param name="beneficiarios">Os que o usuário já tem, que ganham os novos: o texto que um deles resolve não ganha outro.</param>
    /// <returns>Um beneficiário novo por texto que ainda não é alias de nenhum, com o próprio texto como nome e alias.</returns>
    public static IReadOnlyList<Beneficiario> Resolver(BeneficiariosUsuario beneficiarios, IEnumerable<Lancamento> lancamentos)
    {
        IEnumerable<BeneficiarioNovo> novos = beneficiarios
            .ListarAliasesPendentes(lancamentos)
            .Select(alias => new BeneficiarioNovo((TextoObrigatorio)alias.TextoOriginal, alias));

        return beneficiarios.Resolver(novos).Value;
    }

    /// <summary>
    /// Cadastra o texto como mais um alias do beneficiário, como o banco que muda o texto da mesma compra entre faturas.
    /// </summary>
    /// <param name="beneficiarios">Todos os beneficiários do usuário, entre eles o que ganha o alias.</param>
    public static void AtribuirAlias(BeneficiariosUsuario beneficiarios, Beneficiario beneficiario, string texto)
    {
        Result<IReadOnlyList<Beneficiario>, Erro> result =
            beneficiarios.Resolver([new AliasBeneficiarioExistente(beneficiario, (Alias)texto)]);

        if (result.IsFailure)
            throw new InvalidOperationException($"O alias não foi atribuído: {result.Error.Codigo}");
    }
}
