using ControleFinanceiro.Domain.Despesas;

namespace ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;

public sealed record class CadastrarDespesaRecorrenteRequest
{
    /// <summary>Vem da rota, que vence o corpo.</summary>
    public Guid IdUsuario { get; init; }

    public Guid IdBeneficiario { get; init; }
    public string Descricao { get; init; } = string.Empty;
    public Guid IdCategoria { get; init; }

    /// <summary>
    /// O código da forma de pagamento: o do <see cref="FormaPagamento.Pix"/>, do <see cref="FormaPagamento.Credito"/> ou do
    /// <see cref="FormaPagamento.Boleto"/>.
    /// </summary>
    public int FormaPagamento { get; init; }

    /// <summary>Obrigatório no crédito e proibido nas outras formas.</summary>
    public Guid? IdCartao { get; init; }

    public decimal Valor { get; init; }
    public int DiaOcorrencia { get; init; }
}
