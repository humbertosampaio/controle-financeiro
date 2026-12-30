using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>
/// Outra despesa com os campos de uma despesa do fixture, trocando só a recorrente: os generators montam a simples gerada
/// pela recorrente e a adiada sem ela.
/// </summary>
public static class DespesasDeTeste
{
    extension(DespesaSimples despesa)
    {
        /// <summary>A mesma despesa sem recorrente, já paga no dia em que ocorreu, como o lançamento avulso.</summary>
        public DespesaSimples SemRecorrente()
        {
            return DespesaSimples
                .Criar(
                    despesa.IdUsuario,
                    despesa.IdBeneficiario,
                    despesa.Descricao,
                    despesa.IdCategoria,
                    despesa.DataOcorrencia,
                    despesa.FormaPagamento,
                    despesa.Pagamento.ValorProjetado)
                .Value;
        }
    }

    extension(DespesaAdiada despesa)
    {
        /// <summary>A mesma despesa pendente, gerada pela recorrente, como a geração do mês.</summary>
        public DespesaAdiada GeradaPor(IdDespesaRecorrente idDespesaRecorrente)
        {
            return DespesaAdiada.Prever(
                despesa.IdUsuario,
                despesa.IdBeneficiario,
                despesa.Descricao,
                despesa.IdCategoria,
                despesa.DataOcorrencia,
                despesa.Pagamento.ValorProjetado,
                despesa.IdCartao,
                (VencimentoFatura)despesa.Pagamento.DataProjetada,
                idDespesaRecorrente);
        }
    }
}
