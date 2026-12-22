using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using CSharpFunctionalExtensions;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// Uma conta da conexão, como a sincronização a deixou: o tipo e o final, e as contagens da importação gravada ou só o
/// código da recusa. Nenhum lançamento, nem o número inteiro da conta, nem os ids.
/// </summary>
public sealed record ContaSincronizadaParaModelo : ISaidaModelo
{
    /// <summary>O nome do tipo da conta, como <c>Conta corrente</c>.</summary>
    [JsonPropertyName("tipo")]
    public string Tipo { get; }

    /// <summary>Os 4 últimos dígitos da conta, que a distinguem das outras do mesmo banco.</summary>
    [JsonPropertyName("final")]
    public string Final { get; }

    /// <summary>Se a conta não existia e foi criada pela sincronização.</summary>
    [JsonPropertyName("contaCriada")]
    public bool? ContaCriada { get; }

    [JsonPropertyName("periodo")]
    public PeriodoParaModelo? Periodo { get; }

    [JsonPropertyName("lidas")]
    public int? Lidas { get; }

    [JsonPropertyName("novas")]
    public int? Novas { get; }

    /// <summary>As lidas que já estavam gravadas, de uma sincronização anterior.</summary>
    [JsonPropertyName("jaExistentes")]
    public int? JaExistentes { get; }

    /// <summary>Os textos de beneficiário distintos do extrato que ainda não são alias.</summary>
    [JsonPropertyName("beneficiariosSemAlias")]
    public int? BeneficiariosSemAlias { get; }

    /// <summary>Os dias entre a importação anterior da conta e esta que nenhuma importação cobriu.</summary>
    [JsonPropertyName("periodoNaoImportado")]
    public PeriodoParaModelo? PeriodoNaoImportado { get; }

    /// <summary>Avisos de texto fixo do domínio, que não impediram a gravação.</summary>
    [JsonPropertyName("avisos")]
    public IReadOnlyList<string>? Avisos { get; }

    /// <summary>O código da recusa, quando nada foi gravado na conta.</summary>
    [JsonPropertyName("recusa")]
    public string? Recusa { get; }

    /// <param name="avisos">Os avisos do domínio, que só trazem texto fixo.</param>
    private ContaSincronizadaParaModelo(
        TipoConta tipo,
        SufixoConta final,
        bool contaCriada,
        Periodo periodo,
        int lidas,
        int novas,
        int jaExistentes,
        int beneficiariosSemAlias,
        PeriodoParaModelo? periodoNaoImportado,
        IReadOnlyList<DocumentoMascarado> avisos)
    {
        Tipo = tipo.Name;
        Final = final;
        ContaCriada = contaCriada;
        Periodo = PeriodoParaModelo.De(periodo);
        Lidas = lidas;
        Novas = novas;
        JaExistentes = jaExistentes;
        BeneficiariosSemAlias = beneficiariosSemAlias;
        PeriodoNaoImportado = periodoNaoImportado;
        Avisos = avisos.Count == 0 ? null : avisos.Select(aviso => (string)aviso).ToArray();
    }

    /// <param name="recusa">O código da recusa, fixo no código.</param>
    private ContaSincronizadaParaModelo(TipoConta tipo, SufixoConta final, DocumentoMascarado recusa)
    {
        Tipo = tipo.Name;
        Final = final;
        Recusa = recusa;
    }

    public static ContaSincronizadaParaModelo De(ContaSincronizadaDto conta)
    {
        ContaOpenFinance origem = conta.Conta;

        return conta.Importacao.TryGetValue(out ExtratoImportadoDto? importado, out RecusaOrigemDto? recusa)
            ? Gravada(origem, importado)
            : new ContaSincronizadaParaModelo(origem.TipoConta, origem.SufixoConta, (DocumentoMascarado)recusa.Codigo);
    }

    private static ContaSincronizadaParaModelo Gravada(ContaOpenFinance origem, ExtratoImportadoDto importado)
    {
        DocumentoMascarado[] avisos = importado.SomaPeriodo.IsFailure ? [(DocumentoMascarado)importado.SomaPeriodo.Error] : [];

        return new ContaSincronizadaParaModelo(
            origem.TipoConta,
            origem.SufixoConta,
            importado.ContaCriada,
            importado.Periodo,
            importado.Lidas,
            importado.Novas,
            importado.JaExistentes,
            importado.BeneficiariosSemAlias,
            importado.PeriodoNaoImportado.Map(PeriodoParaModelo.De).GetValueOrDefault(),
            avisos);
    }
}
