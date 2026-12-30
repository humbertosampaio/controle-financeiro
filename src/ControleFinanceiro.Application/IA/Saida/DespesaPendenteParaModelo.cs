using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O que o modelo vê de uma despesa que aguarda vínculo no mês: a despesa e o beneficiário dela, cujos aliases são o
/// texto que o banco imprime na descrição da saída.
/// </summary>
public sealed record DespesaPendenteParaModelo : ISaidaModelo
{
    /// <summary>As chaves do JSON que o agente lê da resposta do servidor.</summary>
    public static class Campos
    {
        public const string Despesa = "despesa";
    }

    [JsonPropertyName(Campos.Despesa)]
    public DespesaParaModelo Despesa { get; }

    [JsonPropertyName("beneficiario")]
    public BeneficiarioParaModelo Beneficiario { get; }

    /// <summary>
    /// Verdadeiro quando a despesa espera a compra dela com a fatura do mês já importada: a compra pode já estar na fatura.
    /// Omitido nos demais casos.
    /// </summary>
    [JsonPropertyName("aConferir")]
    public bool? AConferir { get; }

    private DespesaPendenteParaModelo(DespesaParaModelo despesa, BeneficiarioParaModelo beneficiario, bool? aConferir)
    {
        Despesa = despesa;
        Beneficiario = beneficiario;
        AConferir = aConferir;
    }

    /// <param name="aConferir">Se a despesa espera a compra dela com a fatura do mês já importada.</param>
    public static DespesaPendenteParaModelo De(DespesaMes despesaMes, Beneficiario beneficiario, bool aConferir)
    {
        return new DespesaPendenteParaModelo(
            despesaMes.ParaModelo(),
            beneficiario.ParaModelo(),
            aConferir ? true : null);
    }
}
