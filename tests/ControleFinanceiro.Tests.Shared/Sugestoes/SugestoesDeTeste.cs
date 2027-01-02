using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;

namespace ControleFinanceiro.Tests.Shared.Sugestoes;

/// <summary>Deriva de uma <see cref="SugestaoVinculo"/> gerada a sugestão de que o teste precisa.</summary>
public static class SugestoesDeTeste
{
    extension(SugestaoVinculo sugestao)
    {
        /// <summary>A mesma sugestão, só com as <paramref name="alternativas"/>, que precisam ser válidas.</summary>
        public SugestaoVinculo ComAlternativas(params IdDespesa[] alternativas)
        {
            return SugestaoVinculo
                .Criar(sugestao.IdTransacao, sugestao.IdDespesa, sugestao.Confianca, sugestao.Criterios, sugestao.Motivo, alternativas)
                .Value;
        }
    }
}
