using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.Extensions;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O pagamento da fatura do cartão por uma saída da conta, já aplicado pelo domínio, ou só o erro que o impediu. É também
/// a prévia que o usuário aprova antes de gravar: a confirmação só grava se o pagamento recalculado tiver o mesmo resumo
/// que ele leu.
/// </summary>
public sealed record PagamentoFaturaParaModelo : IEnvelopeParaModelo
{
    /// <summary>A saída da conta que paga a fatura.</summary>
    [JsonPropertyName("transacao")]
    public TransacaoParaModelo? Transacao { get; }

    /// <summary>As despesas que a saída paga no mês de vencimento, já pagas com o valor cobrado, também as que ela já pagava antes.</summary>
    [JsonPropertyName("despesas")]
    public IReadOnlyList<DespesaParaModelo>? Despesas { get; }

    /// <summary>A soma do que a saída paga no mês de vencimento, para comparar com o valor dela.</summary>
    [JsonPropertyName("total")]
    public decimal? Total { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    /// <summary>
    /// O pagamento em uma frase, só com texto mascarado, o nome do banco, o final do cartão informado e o mês de
    /// vencimento, sem ids e com espaços comuns, para o usuário ler no pedido de aprovação da confirmação. Com estornos
    /// sem cobrança na fatura, uma segunda frase diz quantos são e o total deles, que o pagamento não descontou.
    /// </summary>
    [JsonPropertyName("resumo")]
    public string? Resumo { get; }

    private PagamentoFaturaParaModelo(
        TransacaoParaModelo transacao,
        IReadOnlyList<DespesaParaModelo> despesas,
        Reais total,
        DateOnly dataSaida,
        Reais valorSaida,
        DocumentoMascarado descricaoSaida,
        DocumentoMascarado contraparteSaida,
        Banco banco,
        SufixoCartao finalCartao,
        MesReferencia mesVencimento,
        int quantidadeEstornosSemCobranca,
        Reais totalEstornosSemCobranca)
    {
        Transacao = transacao;
        Despesas = despesas;
        Total = total;
        Resumo = MontarResumo(
            dataSaida,
            valorSaida,
            descricaoSaida,
            contraparteSaida,
            banco,
            finalCartao,
            mesVencimento,
            despesas.Count,
            total,
            MontarAvisoEstornos(quantidadeEstornosSemCobranca, totalEstornosSemCobranca));
    }

    private PagamentoFaturaParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    /// <param name="saida">A saída que pagou a fatura.</param>
    /// <param name="cartao">O cartão da fatura que o modelo informou.</param>
    /// <param name="despesasMes">As despesas do mês de vencimento, com o pagamento da fatura já registrado: saem as que a saída paga.</param>
    /// <param name="estornosSemCobranca">Os estornos da fatura que nenhuma despesa guarda: só a quantidade e o total saem.</param>
    public static PagamentoFaturaParaModelo De(
        Transacao saida,
        Cartao cartao,
        DespesasMes despesasMes,
        IReadOnlyCollection<TransacaoCartao> estornosSemCobranca)
    {
        IReadOnlyList<DespesaMes> despesasPagas = despesasMes.ListarPagasPor(saida.Id);

        return new PagamentoFaturaParaModelo(
            saida.ParaModelo(),
            despesasPagas.Select(despesa => despesa.ParaModelo()).ToArray(),
            despesasPagas.Sum(despesa => despesa.ValorVigente),
            saida.Data,
            saida.ValorAbsoluto,
            ResumoAprovado.MascararEmUmaLinha(saida.Descricao),
            ResumoAprovado.MascararEmUmaLinha(saida.Contraparte.Texto),
            cartao.Banco,
            cartao.Sufixo,
            despesasMes.Mes,
            estornosSemCobranca.Count,
            estornosSemCobranca.Sum(estorno => estorno.ValorAbsoluto));
    }

    public static PagamentoFaturaParaModelo Falha(ErroParaModelo erro) => new(erro);

    /// <summary>Se o resumo que o usuário aprovou é o deste pagamento, pelo <see cref="ResumoAprovado.Confere"/>.</summary>
    public bool ConfereResumo(string resumo) => ResumoAprovado.Confere(Resumo, resumo);

    private static string MontarResumo(
        DateOnly dataSaida,
        Reais valorSaida,
        DocumentoMascarado descricaoSaida,
        DocumentoMascarado contraparteSaida,
        Banco banco,
        SufixoCartao finalCartao,
        MesReferencia mesVencimento,
        int quantidadeDespesas,
        Reais total,
        string avisoEstornos)
    {
        string contraparte = contraparteSaida.TemConteudo ? $" ({contraparteSaida})" : string.Empty;
        string despesas = quantidadeDespesas switch
        {
            0 => "nenhuma despesa cobrada até agora",
            1 => $"1 despesa, no total de {total}",
            _ => $"{quantidadeDespesas} despesas, no total de {total}",
        };

        return ResumoAprovado.JuntarBlocos([
            $"A saída de {valorSaida} em {dataSaida.ToStringPtBr()}, "
            + $"\"{descricaoSaida.ConteudoOuVazio}\"{contraparte}, paga a fatura do {banco.Name} em que sai o cartão final {finalCartao}, "
            + $"com vencimento em {mesVencimento}: "
            + $"{despesas}.{avisoEstornos}"]);
    }

    /// <summary>A frase dos estornos sem cobrança, começando pelo espaço que a separa da anterior; vazia quando não há nenhum.</summary>
    private static string MontarAvisoEstornos(int quantidade, Reais total)
    {
        return quantidade switch
        {
            0 => string.Empty,
            1 => $" A fatura tem 1 estorno sem cobrança, no total de {total}, que não foi descontado.",
            _ => $" A fatura tem {quantidade} estornos sem cobrança, no total de {total}, que não foram descontados.",
        };
    }
}
