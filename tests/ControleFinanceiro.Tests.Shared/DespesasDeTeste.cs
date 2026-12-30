using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.Tests.Shared;

/// <summary>
/// Outra despesa com os campos de uma despesa do fixture: com ou sem a recorrente, porque os generators montam a simples gerada
/// por ela e a adiada sem ela, ou outra instância da mesma despesa.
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

        /// <summary>Outra instância da mesma despesa prevista pela recorrente, como a calculada em outra consulta.</summary>
        public DespesaSimples PrevistaDeNovo()
        {
            return DespesaSimples
                .Prever(
                    despesa.IdUsuario,
                    despesa.IdBeneficiario,
                    despesa.Descricao,
                    despesa.IdCategoria,
                    despesa.DataOcorrencia,
                    despesa.FormaPagamento,
                    despesa.Pagamento.ValorProjetado,
                    despesa.IdDespesaRecorrente!.Value)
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
