using ControleFinanceiro.Application.OpenFinance;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using Pluggy.SDK.Model;

namespace ControleFinanceiro.Infrastructure.Pluggy.Extensions;

/// <summary>A transação da Pluggy lida com o significado que ela tem para a importação.</summary>
internal static class TransactionExtensions
{
    private const string OperacaoPagamentoFatura = "PAGAMENTO_FATURA";

    /// <summary>Vem em toda operação de aplicação, e não só no resgate: também na saída e no rendimento.</summary>
    private const string OperacaoAplicacao = "RESGATE_APLIC_FINANCEIRA";

    private const string OperacaoRendimentoAplicacao = "RENDIMENTO_APLIC_FINANCEIRA";

    private const string CategoriaJurosEDividendos = "03060000";
    private const string CategoriaInvestimentoAutomatico = "03010000";

    private const char Mascara = '*';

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
        /// A operação de investimento da transação da conta. O <c>operationType</c> diz se ela é de aplicação, e a
        /// <c>categoryId</c> só separa o rendimento do capital: sozinha, não faz de um Pix um investimento. Na
        /// saída, o <see cref="LancamentoConta"/> a trata como capital.
        /// </summary>
        public OperacaoInvestimento OperacaoInvestimento
        {
            get
            {
                if (!transacao.EhAplicacao)
                    return OperacaoInvestimento.NaoInformada;

                return transacao.EhRendimento ? OperacaoInvestimento.Rendimento : OperacaoInvestimento.Capital;
            }
        }

        private bool EhAplicacao => transacao.OperationType is OperacaoAplicacao or OperacaoRendimentoAplicacao;

        private bool EhRendimento => transacao.TemOperacaoRendimento || transacao.TemCategoriaRendimento;

        private bool TemOperacaoRendimento => transacao.OperationType == OperacaoRendimentoAplicacao;

        private bool TemCategoriaRendimento => transacao.CategoryId is CategoriaJurosEDividendos or CategoriaInvestimentoAutomatico;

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

        /// <summary>
        /// A contraparte com o <paramref name="texto"/> e o que o <c>paymentData</c> informa dela. O documento que não dá para ler
        /// é como o que não vem, e nada falha. Nenhum documento sai daqui.
        /// </summary>
        public Contraparte ObterContraparte(TextoObrigatorio texto)
        {
            TransactionPaymentParticipant? participanteContraparte = transacao.ParticipanteContraparte;

            return Contraparte.IdentificarPelosDocumentos(
                texto,
                ObterDocumento(transacao.ParticipanteTitular),
                ObterDocumento(participanteContraparte),
                ObterIspb(participanteContraparte));
        }

        /// <summary>Do lado da conta: o pagador na saída e o recebedor na entrada. O valor zero não tem nenhum dos dois.</summary>
        private TransactionPaymentParticipant? ParticipanteTitular =>
            transacao.ObterParticipante(naSaida: transacao.PaymentData?.Payer, naEntrada: transacao.PaymentData?.Receiver);

        /// <summary>Do outro lado: o recebedor na saída e o pagador na entrada. O valor zero não tem nenhum dos dois.</summary>
        private TransactionPaymentParticipant? ParticipanteContraparte =>
            transacao.ObterParticipante(naSaida: transacao.PaymentData?.Receiver, naEntrada: transacao.PaymentData?.Payer);

        private TransactionPaymentParticipant? ObterParticipante(TransactionPaymentParticipant? naSaida, TransactionPaymentParticipant? naEntrada)
        {
            Reais valor = transacao.ValorConta;

            if (valor < 0)
                return naSaida;

            return valor > 0 ? naEntrada : null;
        }
    }

    /// <summary>
    /// O documento do participante; nulo quando ele não vem, vem mascarado ou é inválido. A máscara é conferida antes porque o
    /// <see cref="Documento"/> a descarta, e o CNPJ sem três dígitos poderia passar por um CPF.
    /// </summary>
    private static Documento? ObterDocumento(TransactionPaymentParticipant? participante)
    {
        string? numero = participante?.DocumentNumber?.Value;
        if (numero is null || numero.Contains(Mascara))
            return null;

        Result<Documento> documento = Documento.Criar(numero);

        return documento.IsSuccess ? documento.Value : null;
    }

    /// <summary>O ISPB do banco do participante; nulo quando ele não vem ou vem malformado.</summary>
    private static Ispb? ObterIspb(TransactionPaymentParticipant? participante)
    {
        Result<Ispb> ispb = Ispb.Criar(participante?.RoutingNumberISPB);

        return ispb.IsSuccess ? ispb.Value : null;
    }
}
