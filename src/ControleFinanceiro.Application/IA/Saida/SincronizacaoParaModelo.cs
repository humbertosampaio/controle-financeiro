using ControleFinanceiro.Application.OpenFinance;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O relato da sincronização com o Open Finance, só com contagens, períodos, vencimentos, banco, finais, avisos do domínio
/// e códigos de recusa, ou só o erro que impediu a sincronização inteira, sem nada gravado. O único valor em dinheiro é o
/// do aviso da fatura que não fecha: o total dela e a diferença.
/// </summary>
public sealed record SincronizacaoParaModelo : IEnvelopeParaModelo
{
    /// <summary>As conexões configuradas, na ordem da fonte.</summary>
    [JsonPropertyName("conexoes")]
    public IReadOnlyList<ConexaoSincronizadaParaModelo>? Conexoes { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    private SincronizacaoParaModelo(IReadOnlyList<ConexaoSincronizadaParaModelo> conexoes)
    {
        Conexoes = conexoes;
    }

    private SincronizacaoParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    public static SincronizacaoParaModelo De(SincronizacaoDto sincronizacao)
    {
        return new SincronizacaoParaModelo(sincronizacao.Conexoes.Select(ConexaoSincronizadaParaModelo.De).ToArray());
    }

    public static SincronizacaoParaModelo Falha(ErroParaModelo erro) => new(erro);
}
