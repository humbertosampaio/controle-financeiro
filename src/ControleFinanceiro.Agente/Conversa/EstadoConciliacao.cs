using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>
/// O que uma conversa de conciliação já viu e decidiu: as transações e despesas que as listagens do servidor trouxeram,
/// as transações avaliadas e as despesas já sugeridas. Vale para uma conversa só.
/// </summary>
public sealed class EstadoConciliacao
{
    private readonly List<IdTransacao> _transacoesListadas = [];
    private readonly HashSet<IdDespesa> _despesasListadas = [];
    private readonly HashSet<IdTransacao> _transacoesAvaliadas = [];
    private readonly HashSet<IdDespesa> _despesasSugeridas = [];
    private readonly List<TransacaoSemSugestao> _semSugestao = [];
    private int _quantidadeAceitas;

    /// <summary>
    /// Guarda os ids que uma listagem do servidor trouxe, pelas chaves do tipo de saída dela. Outra ferramenta, ou a
    /// listagem que falhou, não muda nada.
    /// </summary>
    public void AnotarListagem(string ferramenta, JsonObject? conteudo)
    {
        if (ferramenta == Tools.ListarTransacoesSemVinculo)
        {
            JsonNode? transacoes = conteudo?[TransacoesDoMesParaModelo.Campos.Transacoes];
            foreach (Guid id in Ids(transacoes, item => item?[TransacaoParaModelo.Campos.Id]))
            {
                IdTransacao idTransacao = IdTransacao.From(id);
                if (!_transacoesListadas.Contains(idTransacao))
                    _transacoesListadas.Add(idTransacao);
            }
        }
        else if (ferramenta == Tools.ListarDespesasPendentes)
        {
            JsonNode? despesasPendentes = conteudo?[DespesasPendentesDoMesParaModelo.Campos.DespesasPendentes];
            foreach (Guid id in Ids(despesasPendentes, item => item?[DespesaPendenteParaModelo.Campos.Despesa]?[DespesaParaModelo.Campos.Id]))
                _despesasListadas.Add(IdDespesa.From(id));
        }
    }

    public bool TransacaoListada(IdTransacao id) => _transacoesListadas.Contains(id);

    public bool DespesaListada(IdDespesa id) => _despesasListadas.Contains(id);

    public bool TransacaoAvaliada(IdTransacao id) => _transacoesAvaliadas.Contains(id);

    public bool DespesaSugerida(IdDespesa id) => _despesasSugeridas.Contains(id);

    public void RegistrarAceita(SugestaoVinculo sugestao)
    {
        _transacoesAvaliadas.Add(sugestao.IdTransacao);
        _despesasSugeridas.Add(sugestao.IdDespesa);
        _quantidadeAceitas++;
    }

    public void RegistrarSemSugestao(IdTransacao idTransacao, TextoObrigatorio motivo)
    {
        _transacoesAvaliadas.Add(idTransacao);
        _semSugestao.Add(new TransacaoSemSugestao(idTransacao, motivo));
    }

    /// <summary>O relato da conversa: as listadas sem registro ficam como não avaliadas, na ordem em que vieram.</summary>
    public RelatoConciliacao Relatar(UsoTokens uso)
    {
        IdTransacao[] naoAvaliadas = _transacoesListadas.Where(id => !_transacoesAvaliadas.Contains(id)).ToArray();
        return new RelatoConciliacao(_quantidadeAceitas, _semSugestao.ToArray(), naoAvaliadas, uso);
    }

    private static IEnumerable<Guid> Ids(JsonNode? lista, Func<JsonNode?, JsonNode?> id)
    {
        if (lista is not JsonArray itens)
            yield break;

        foreach (JsonNode? item in itens)
        {
            if (id(item) is JsonValue valor && valor.TryGetValue(out Guid guid))
                yield return guid;
        }
    }
}
