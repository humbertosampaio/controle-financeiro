using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using CSharpFunctionalExtensions;
using System.Text.Json.Serialization;

namespace ControleFinanceiro.Application.IA.Saida;

/// <summary>
/// O vínculo de uma transação a uma despesa, já aplicado pelo domínio, ou só o erro que o impediu. É também a prévia que
/// o usuário aprova antes de gravar: a confirmação só grava se o vínculo recalculado tiver o mesmo resumo que ele leu.
/// </summary>
public sealed record VinculoParaModelo : IEnvelopeParaModelo
{
    /// <summary>A chave do JSON que o agente lê da prévia.</summary>
    public static class Campos
    {
        public const string Resumo = "resumo";
    }

    [JsonPropertyName("transacao")]
    public TransacaoParaModelo? Transacao { get; }

    /// <summary>
    /// A despesa no mês que a transação pagou ou cobrou. A do cartão, cobrada pela compra, continua pendente, com o valor
    /// cobrado, fica paga quando a fatura já foi paga, ou estornada quando a fatura já devolveu a compra.
    /// </summary>
    [JsonPropertyName("despesa")]
    public DespesaParaModelo? Despesa { get; }

    /// <summary>O valor previsto do pagamento, para comparar com o da transação.</summary>
    [JsonPropertyName("valorProjetado")]
    public decimal? ValorProjetado { get; }

    [JsonPropertyName(ErroParaModelo.Campos.Erro)]
    public ErroParaModelo? Erro { get; }

    /// <summary>
    /// O vínculo em uma frase, só com texto mascarado, sem ids e com espaços comuns, para o usuário ler no pedido de
    /// aprovação da confirmação.
    /// </summary>
    [JsonPropertyName(Campos.Resumo)]
    public string? Resumo { get; }

    private VinculoParaModelo(
        TransacaoParaModelo transacao,
        DespesaParaModelo despesa,
        Reais valorProjetado,
        DateOnly dataTransacao,
        Reais valorTransacao,
        DocumentoMascarado descricaoTransacao,
        DocumentoMascarado contraparteTransacao,
        DocumentoMascarado descricaoDespesa,
        MesReferencia mes,
        DocumentoMascarado sujeito,
        DocumentoMascarado efeito,
        bool compraFoiEstornada,
        bool cancelouParcelasSeguintes,
        bool refazVinculoDesfeito)
    {
        Transacao = transacao;
        Despesa = despesa;
        ValorProjetado = valorProjetado;
        Resumo = MontarResumo(dataTransacao, valorTransacao, descricaoTransacao, contraparteTransacao, descricaoDespesa, mes, valorProjetado, sujeito, efeito, compraFoiEstornada, cancelouParcelasSeguintes, refazVinculoDesfeito);
    }

    private VinculoParaModelo(ErroParaModelo erro)
    {
        Erro = erro;
    }

    /// <param name="despesa">A despesa já vinculada à transação.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="refazVinculoDesfeito">Se o usuário já tinha desfeito este vínculo: o resumo o avisa.</param>
    /// <exception cref="ArgumentException">
    /// Quando a transação não cobrou nem pagou nenhum pagamento da despesa, ou os pagamentos de fatura são de outro usuário.
    /// </exception>
    public static VinculoParaModelo De(Transacao transacao, Despesa despesa, PagamentosFaturas pagamentosFaturas, bool refazVinculoDesfeito)
    {
        Maybe<Pagamento> cobrado = despesa.PagamentoCobradoPor(transacao.Id);
        MesReferencia mes = (cobrado.HasValue ? cobrado : despesa.PagamentosRealizadosPor(transacao.Id).TryFirst())
            .GetValueOrThrow(new ArgumentException("A transação não cobrou nem pagou nenhum pagamento da despesa.", nameof(despesa)))
            .MesReferencia;

        // O Value é seguro: o mês é o de um pagamento da despesa.
        Pagamento pagamento = PagamentoDespesaMesService.Obter(despesa, mes, pagamentosFaturas).Value;

        // Texto fixo, como o do ErroParaModelo: passa pela máscara como qualquer texto.
        (DocumentoMascarado sujeito, DocumentoMascarado efeito) = cobrado.HasValue
            ? ((DocumentoMascarado)"A compra", (DocumentoMascarado)"cobra")
            : ((DocumentoMascarado)"A saída", (DocumentoMascarado)"paga");

        return new VinculoParaModelo(
            transacao.ParaModelo(),
            despesa.ParaModelo(pagamento),
            pagamento.ValorProjetado,
            transacao.Data,
            transacao.ValorAbsoluto,
            (DocumentoMascarado)transacao.Descricao,
            (DocumentoMascarado)transacao.Contraparte,
            (DocumentoMascarado)despesa.Descricao,
            mes,
            sujeito,
            efeito,
            compraFoiEstornada: pagamento.FoiEstornado,
            cancelouParcelasSeguintes: pagamento.FoiEstornado && TemParcelaSeguinteCancelada(despesa, transacao.Id),
            refazVinculoDesfeito);
    }

    public static VinculoParaModelo Falha(ErroParaModelo erro) => new(erro);

    /// <summary>Se o resumo que o usuário aprovou é o deste vínculo, pelo <see cref="ResumoAprovado.Confere"/>.</summary>
    public bool ConfereResumo(string resumo) => ResumoAprovado.Confere(Resumo, resumo);

    /// <summary>Verdadeiro na parcelada em que alguma parcela depois da cobrada pela compra está cancelada.</summary>
    private static bool TemParcelaSeguinteCancelada(Despesa despesa, IdTransacao idCompra)
    {
        return despesa is DespesaParcelada parcelada
            && parcelada
                .ParcelaCobradaPor(idCompra)
                .Map(cobrada => parcelada.Parcelas.Any(p => p.FoiCancelada && p.NumeroParcela > cobrada.NumeroParcela))
                .GetValueOrDefault(defaultValue: false);
    }

    private static string MontarResumo(
        DateOnly dataTransacao,
        Reais valorTransacao,
        DocumentoMascarado descricaoTransacao,
        DocumentoMascarado contraparteTransacao,
        DocumentoMascarado descricaoDespesa,
        MesReferencia mes,
        Reais valorProjetado,
        DocumentoMascarado sujeito,
        DocumentoMascarado efeito,
        bool compraFoiEstornada,
        bool cancelouParcelasSeguintes,
        bool refazVinculoDesfeito)
    {
        string contraparte = contraparteTransacao.TemConteudo ? $" ({contraparteTransacao})" : string.Empty;
        string estorno = compraFoiEstornada ? " A compra foi estornada na mesma fatura, e a despesa fica estornada." : string.Empty;
        string cancelamento = cancelouParcelasSeguintes ? " As parcelas seguintes ainda sem cobrança ficam canceladas." : string.Empty;
        string aviso = refazVinculoDesfeito ? " Atenção: este vínculo já tinha sido desfeito e está sendo refeito." : string.Empty;

        return ResumoAprovado.Normalizar(
            $"{sujeito} de {valorTransacao} em {dataTransacao.ToStringPtBr()}, "
            + $"\"{descricaoTransacao.ConteudoOuVazio}\"{contraparte}, {efeito} a despesa \"{descricaoDespesa.ConteudoOuVazio}\" "
            + $"de {mes}, com valor previsto de {valorProjetado}.{estorno}{cancelamento}{aviso}");
    }
}
