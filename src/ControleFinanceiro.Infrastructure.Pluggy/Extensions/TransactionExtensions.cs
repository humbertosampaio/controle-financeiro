using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>A transação da Pluggy lida com o significado que ela tem para a importação.</summary>
internal static class TransactionExtensions
{
    private const string OperacaoPagamentoFatura = "PAGAMENTO_FATURA";

    extension(Transaction transacao)
    {
        /// <summary>
        /// Já efetivada no banco (<c>POSTED</c>). A <c>PENDING</c> pode sumir ou mudar, e sem webhook a mudança nunca
        /// chegaria.
        /// </summary>
        public bool EhEfetivada => transacao.Status == TransactionStatus.POSTED;

        /// <summary>O dia do lançamento em Brasília: o <c>date</c> vem em UTC, com hora.</summary>
        public DateOnly DataLancamento => DatasPluggy.ObterDataBrasilia(transacao.Date);

        /// <summary>
        /// O dia da compra original em Brasília: o <c>purchaseDate</c>, que só vem nas parcelas, ou o dia do lançamento
        /// na compra à vista.
        /// </summary>
        public DateOnly DataCompra => DatasPluggy.ObterDataBrasilia(transacao.CreditCardMetadata?.PurchaseDate ?? transacao.Date);

        /// <summary>O valor na conta, que já vem com o sinal do extrato: negativo na saída.</summary>
        public Reais ValorConta => ValoresPluggy.ObterReais(transacao.Amount);

        /// <summary>
        /// O valor no cartão, do ponto de vista do usuário. A Pluggy manda o cartão com o sinal invertido em relação ao
        /// extrato: a compra positiva, e o pagamento e o estorno negativos.
        /// </summary>
        public Reais ValorCartao => ValoresPluggy.ObterReais(transacao.Amount) * -1;

        /// <summary>
        /// De uma fatura já fechada: só ela traz o <c>billId</c>. A transação da fatura aberta e as parcelas futuras não o
        /// trazem.
        /// </summary>
        public bool PertenceFaturaFechada => !string.IsNullOrEmpty(transacao.CreditCardMetadata?.BillId);

        /// <summary>O <c>billId</c> da fatura fechada; só existe quando a transação pertence a uma.</summary>
        public string IdFatura => transacao.CreditCardMetadata.BillId;

        /// <summary>O pagamento da fatura anterior, que a Pluggy marca pelo <c>operationType</c>.</summary>
        public bool EhPagamentoFaturaAnterior => transacao.OperationType == OperacaoPagamentoFatura;

        /// <summary>
        /// Os 4 últimos dígitos do <c>cardNumber</c>, que pode vir com a máscara do número; menos de 4 quando ele não
        /// traz o final.
        /// </summary>
        public string FinalCartao
        {
            get
            {
                string digitos = string.Concat((transacao.CreditCardMetadata?.CardNumber ?? string.Empty).Where(char.IsAsciiDigit));

                return digitos.Length >= SufixoCartao.QuantidadeDigitos ? digitos[^SufixoCartao.QuantidadeDigitos..] : digitos;
            }
        }

        /// <summary>O número e o total da parcela; vazio quando a compra é à vista, inclusive no total 1.</summary>
        public (int Numero, int Total)? NumeroETotalParcela
        {
            get
            {
                TransactionCreditCardMetadata? metadados = transacao.CreditCardMetadata;

                return metadados?.InstallmentNumber is int numero && metadados.TotalInstallments is int total && total > 1
                    ? (numero, total)
                    : null;
            }
        }

        public bool LancadaEm(Periodo periodo) => periodo.Contem(transacao.DataLancamento);

        /// <summary>
        /// O <c>descriptionRaw</c>, a descrição como o banco a mandou. Falha quando ele vem em branco; a mensagem não cita a
        /// transação.
        /// </summary>
        public Result<TextoObrigatorio, FalhaOpenFinance> ObterDescricao()
        {
            return TextoObrigatorio
                .Criar(transacao.DescriptionRaw, "A descrição da transação")
                .MapError(_ => FalhasPluggy.RespostaInvalida("Uma transação da Pluggy não tem descrição."));
        }
    }
}
