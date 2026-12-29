using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Despesas;

internal static class DespesaInteiraExtensions
{
    extension(IReadOnlyCollection<DespesaInteira> despesas)
    {
        /// <summary>
        /// Confere que toda despesa da lista é da recorrente, e por isso do mesmo usuário. A lista com outra despesa é bug de
        /// quem chama, e não falha prevista.
        /// </summary>
        /// <param name="nomeParametro">O nome do parâmetro que recebeu a lista, para a exceção apontá-lo.</param>
        /// <exception cref="ArgumentException">Quando uma despesa é de outro usuário ou não é da recorrente.</exception>
        internal void ConferirRecorrente(DespesaRecorrente recorrente, string nomeParametro)
        {
            despesas.ConferirDono(recorrente.IdUsuario, nomeParametro);

            if (despesas.Any(despesa => despesa.IdDespesaRecorrente != recorrente.Id))
                throw new ArgumentException("A lista traz uma despesa que não é da recorrente.", nomeParametro);
        }
    }
}
