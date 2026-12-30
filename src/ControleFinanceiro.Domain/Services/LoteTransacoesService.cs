using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// As conferências do lote que valem para o extrato e para a fatura, comuns à <see cref="LoteTransacoesContaFactory"/> e
/// à <see cref="LoteTransacoesCartaoFactory"/>.
/// </summary>
internal static class LoteTransacoesService
{
    /// <summary>
    /// Falha quando a conta ou o cartão é de outro usuário e, depois, quando falta resolver uma categoria do banco. O
    /// texto de beneficiário sem alias não impede o lote: a transação entra e espera o alias.
    /// </summary>
    /// <param name="donoOrigem">O dono da conta ou do cartão dos lançamentos.</param>
    /// <exception cref="ArgumentException">Quando as categorias são de outro usuário.</exception>
    internal static UnitResult<Erro> Conferir(
        IdUsuario idUsuario,
        CategoriasUsuario categoriasUsuario,
        IdUsuario donoOrigem,
        IReadOnlyList<Lancamento> lancamentos)
    {
        if (donoOrigem != idUsuario)
            return ErroOrigemNaoPertenceAoUsuario.Instancia;

        categoriasUsuario.ConferirDono(idUsuario, nameof(categoriasUsuario));
        return categoriasUsuario.ConferirCategoriasBanco(lancamentos);
    }
}
