using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Transacoes;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Um par do gabarito da avaliação: a transação que a conciliação vinculou à despesa prevista pela recorrente. Só ids e
/// marcas, sem texto de transação nem de despesa.
/// </summary>
public sealed record VinculoConciliadoParaModelo : ISaidaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string IdTransacao = "idTransacao";
        public const string IdDespesa = "idDespesa";
        public const string DespesaNoMes = "despesaNoMes";
        public const string TransacaoNoMes = "transacaoNoMes";
        public const string ApenasDocumento = "apenasDocumento";
    }

    [JsonPropertyName(Campos.IdTransacao)]
    public Guid IdTransacao { get; }

    [JsonPropertyName(Campos.IdDespesa)]
    public Guid IdDespesa { get; }

    /// <summary>Se a despesa tem pagamento no mês avaliado.</summary>
    [JsonPropertyName(Campos.DespesaNoMes)]
    public bool DespesaNoMes { get; }

    /// <summary>Se a transação é do mês avaliado.</summary>
    [JsonPropertyName(Campos.TransacaoNoMes)]
    public bool TransacaoNoMes { get; }

    /// <summary>Se a transação identifica o beneficiário da despesa apenas pelo documento mascarado.</summary>
    [JsonPropertyName(Campos.ApenasDocumento)]
    public bool ApenasDocumento { get; }

    private VinculoConciliadoParaModelo(IdTransacao idTransacao, IdDespesa idDespesa, bool despesaNoMes, bool transacaoNoMes, bool apenasDocumento)
    {
        IdTransacao = idTransacao.Value;
        IdDespesa = idDespesa.Value;
        DespesaNoMes = despesaNoMes;
        TransacaoNoMes = transacaoNoMes;
        ApenasDocumento = apenasDocumento;
    }

    public static VinculoConciliadoParaModelo De(
        IdTransacao idTransacao,
        IdDespesa idDespesa,
        bool despesaNoMes,
        bool transacaoNoMes,
        bool apenasDocumento)
    {
        return new VinculoConciliadoParaModelo(idTransacao, idDespesa, despesaNoMes, transacaoNoMes, apenasDocumento);
    }
}
