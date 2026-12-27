using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;

namespace ControleFinanceiro.Application.IA.Escritas;

/// <summary>
/// O registro do vínculo automático, lido da confiança e dos critérios que o agente manda à ferramenta. Quem os escreve é
/// o código do agente, a partir do domínio, e não o modelo: o nome precisa ser o do domínio, com o acento.
/// </summary>
public static class VinculoAutomaticoInformado
{
    /// <param name="confianca">O nome de um <see cref="NivelConfianca"/>.</param>
    /// <param name="criterios">Os nomes dos <see cref="CriterioSugestao"/>, ao menos um.</param>
    /// <returns>
    /// O registro, ou a falha quando um nome não existe, não há critério ou a confiança não basta para vincular sem
    /// perguntar.
    /// </returns>
    public static Result<VinculoAutomatico, ErroParaModelo> Ler(
        IdTransacao idTransacao,
        string confianca,
        IEnumerable<string> criterios,
        DateTimeOffset registradoEm)
    {
        if (!NivelConfianca.TryFromName(confianca, out NivelConfianca nivel))
            return ErrosParaModelo.Vinculo.SugestaoInvalida;

        List<CriterioSugestao> criteriosLidos = [];
        foreach (string nome in criterios)
        {
            if (!CriterioSugestao.TryFromName(nome, out CriterioSugestao criterio))
                return ErrosParaModelo.Vinculo.SugestaoInvalida;

            criteriosLidos.Add(criterio);
        }

        return CriteriosSugestao
            .Criar(criteriosLidos)
            .Bind(lidos => VinculoAutomatico.Criar(idTransacao, nivel, lidos, registradoEm))
            .MapError(_ => ErrosParaModelo.Vinculo.SugestaoInvalida);
    }
}
