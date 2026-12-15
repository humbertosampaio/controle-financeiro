using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Cartoes;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O que o usuário precisa resolver pela API antes de importar a fatura. As categorias vão só como quantidade, porque os
/// textos são do arquivo; os finais de cartão vão inteiros, como em <see cref="Tools.ListarCartoes"/>. O texto de
/// beneficiário sem alias não impede a importação e não entra aqui.
/// </summary>
public sealed record PendenciasImportacaoParaModelo : ISaidaModelo
{
    /// <summary>As categorias do banco no arquivo que ainda não são alias de nenhuma categoria.</summary>
    [JsonPropertyName("categorias")]
    public int Categorias { get; }

    /// <summary>Os finais de cartão da fatura sem cartão cadastrado no banco dela.</summary>
    [JsonPropertyName("finais_sem_cartao")]
    public IReadOnlyList<string> FinaisSemCartao { get; }

    private PendenciasImportacaoParaModelo(int categorias, IReadOnlyList<SufixoCartao> finaisSemCartao)
    {
        Categorias = categorias;
        FinaisSemCartao = finaisSemCartao.Select(final => (string)final).ToArray();
    }

    public static PendenciasImportacaoParaModelo DaFatura(PendenciasFaturaDto pendencias)
    {
        return new PendenciasImportacaoParaModelo(
            pendencias.CategoriasBanco.Count,
            pendencias.Finais.Where(final => final.Cartao.HasNoValue).Select(final => final.Sufixo).ToArray());
    }
}
