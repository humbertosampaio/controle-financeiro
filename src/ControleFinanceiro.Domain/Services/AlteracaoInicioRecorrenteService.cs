using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Altera o mês de início de uma despesa recorrente. Recusa o início posterior a uma despesa já gravada dela, que ficaria
/// num mês em que a recorrente não vale. O início igual ao atual não muda nada, e por isso nunca é recusado.
/// </summary>
public static class AlteracaoInicioRecorrenteService
{
    /// <param name="despesasGravadas">Todas as despesas gravadas da recorrente, e só as dela.</param>
    /// <exception cref="ArgumentException">
    /// Quando a lista traz uma despesa de outro usuário ou que não é da recorrente: é bug de quem chama.
    /// </exception>
    public static UnitResult<Erro> Alterar(
        DespesaRecorrente recorrente,
        IReadOnlyCollection<DespesaInteira> despesasGravadas,
        MesInicioRecorrente mesInicio)
    {
        despesasGravadas.ConferirDono(recorrente.IdUsuario, nameof(despesasGravadas));

        if (despesasGravadas.Any(despesa => despesa.IdDespesaRecorrente != recorrente.Id))
            throw new ArgumentException("A lista traz uma despesa que não é da recorrente.", nameof(despesasGravadas));

        if (recorrente.MesInicio == mesInicio)
            return UnitResult.Success<Erro>();

        if (despesasGravadas.Min(despesa => despesa.MesReferencia) is MesReferencia primeiroMesGravado && !mesInicio.Alcanca(primeiroMesGravado))
            return new ErroInicioPosteriorDespesaGravada(primeiroMesGravado);

        recorrente.AlterarMesInicio(mesInicio);
        return UnitResult.Success<Erro>();
    }
}
