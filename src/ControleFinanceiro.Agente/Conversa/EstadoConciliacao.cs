using ControleFinanceiro.Agente.Ferramentas;
using ControleFinanceiro.Application.IA;
using ControleFinanceiro.Application.IA.Saida;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Sugestoes;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using System.Text.Json.Nodes;

namespace ControleFinanceiro.Agente.Conversa;

/// <summary>
/// O que uma conversa de conciliação já viu e decidiu: as transações e despesas que as listagens do servidor trouxeram,
/// as transações avaliadas, as que ficaram sem prévia, as sugestões aceitas e as despesas já sugeridas. Vale para uma
/// conversa só.
/// </summary>
public sealed class EstadoConciliacao
{
    private readonly List<IdTransacao> _transacoesListadas = [];
    private readonly HashSet<IdDespesa> _despesasListadas = [];
    private readonly HashSet<IdTransacao> _transacoesAvaliadas = [];
    private readonly HashSet<IdTransacao> _transacoesComPreviaIndisponivel = [];
    private readonly HashSet<IdDespesa> _despesasSugeridas = [];
    private readonly List<SugestaoVinculo> _aceitas = [];
    private readonly List<TransacaoSemSugestao> _semSugestao = [];

    /// <summary>
    /// Guarda os ids que uma listagem do servidor trouxe, pelas chaves do tipo de saída dela. Falha, com o motivo, quando
    /// ela não trouxe a lista.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A ferramenta não é uma das listagens da conversa.</exception>
    public Result AnotarListagem(string ferramenta, JsonObject? conteudo)
    {
        return ferramenta switch
        {
            Tools.ListarTransacoesSemVinculo => ResultadoFerramentaServidor
                .LerLista(ferramenta, conteudo, TransacoesDoMesParaModelo.Campos.Transacoes)
                .Tap(AnotarTransacoes),
            Tools.ListarDespesasPendentes => ResultadoFerramentaServidor
                .LerLista(ferramenta, conteudo, DespesasPendentesDoMesParaModelo.Campos.DespesasPendentes)
                .Tap(AnotarDespesas),
            _ => throw new ArgumentOutOfRangeException(nameof(ferramenta), ferramenta, "A ferramenta não é uma listagem da conversa."),
        };
    }

    /// <summary>A transação aceita um registro quando foi listada, ainda não foi avaliada e não ficou sem prévia.</summary>
    public UnitResult<MotivoRecusaSugestao> ConferirTransacao(IdTransacao id)
    {
        if (!_transacoesListadas.Contains(id))
            return MotivoRecusaSugestao.TransacaoDesconhecida;
        if (_transacoesAvaliadas.Contains(id))
            return MotivoRecusaSugestao.TransacaoJaAvaliada;
        if (_transacoesComPreviaIndisponivel.Contains(id))
            return MotivoRecusaSugestao.PreviaIndisponivel;

        return UnitResult.Success<MotivoRecusaSugestao>();
    }

    public bool DespesaListada(IdDespesa id) => _despesasListadas.Contains(id);

    public bool DespesaSugerida(IdDespesa id) => _despesasSugeridas.Contains(id);

    public void RegistrarAceita(SugestaoVinculo sugestao)
    {
        _transacoesAvaliadas.Add(sugestao.IdTransacao);
        _despesasSugeridas.Add(sugestao.IdDespesa);
        _aceitas.Add(sugestao);
    }

    public void RegistrarSemSugestao(TransacaoSemSugestao semSugestao)
    {
        _transacoesAvaliadas.Add(semSugestao.IdTransacao);
        _semSugestao.Add(semSugestao);
    }

    /// <summary>
    /// Guarda a transação cuja prévia o servidor não fez. Ela não foi avaliada, e não aceita outro registro: um "sem
    /// sugestão" esconderia a falha. A despesa continua livre para outra transação.
    /// </summary>
    public void RegistrarPreviaIndisponivel(IdTransacao id) => _transacoesComPreviaIndisponivel.Add(id);

    /// <summary>O relato da conversa: as listadas sem registro ficam como não avaliadas, na ordem em que vieram.</summary>
    public RelatoConciliacao Relatar(UsoTokens uso)
    {
        IdTransacao[] naoAvaliadas = _transacoesListadas.Where(id => !_transacoesAvaliadas.Contains(id)).ToArray();
        return new RelatoConciliacao(_aceitas.ToArray(), _semSugestao.ToArray(), naoAvaliadas, uso);
    }

    private void AnotarTransacoes(JsonArray transacoes)
    {
        foreach (Guid id in Ids(transacoes, item => item?[TransacaoParaModelo.Campos.Id]))
        {
            IdTransacao idTransacao = IdTransacao.From(id);
            if (!_transacoesListadas.Contains(idTransacao))
                _transacoesListadas.Add(idTransacao);
        }
    }

    private void AnotarDespesas(JsonArray despesasPendentes)
    {
        foreach (Guid id in Ids(despesasPendentes, item => item?[DespesaPendenteParaModelo.Campos.Despesa]?[DespesaParaModelo.Campos.Id]))
            _despesasListadas.Add(IdDespesa.From(id));
    }

    private static IEnumerable<Guid> Ids(JsonArray itens, Func<JsonNode?, JsonNode?> id)
    {
        foreach (JsonNode? item in itens)
        {
            if (id(item) is JsonValue valor && valor.TryGetValue(out Guid guid))
                yield return guid;
        }
    }
}
