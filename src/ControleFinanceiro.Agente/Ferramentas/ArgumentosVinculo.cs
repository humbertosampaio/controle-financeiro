using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using Microsoft.Extensions.AI;

namespace ControleFinanceiro.Agente.Ferramentas;

/// <summary>Os argumentos comuns às ferramentas do servidor que preveem ou gravam um vínculo.</summary>
public static class ArgumentosVinculo
{
    /// <param name="mes">O mês da conciliação, que é o da listagem de onde veio a despesa. O modelo não o informa.</param>
    public static AIFunctionArguments Montar(IdTransacao idTransacao, IdDespesa idDespesa, MesReferencia mes)
    {
        return new AIFunctionArguments
        {
            [Tools.Parametros.IdTransacao] = idTransacao.Value,
            [Tools.Parametros.IdDespesa] = idDespesa.Value,
            [Tools.Parametros.Mes] = mes.Mes,
            [Tools.Parametros.Ano] = mes.Ano,
        };
    }
}
