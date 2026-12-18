using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// De onde vem a importação, uma fonte por banco e tipo de origem: um arquivo, num layout de extrato ou de fatura, ou o
/// Open Finance, com uma fonte para a conta e outra para o cartão. O código é o que o usuário informa ao importar um
/// arquivo e o que fica gravado na importação.
/// </summary>
/// <remarks>
/// Os grupos <see cref="Extratos"/>, <see cref="Faturas"/> e <see cref="OpenFinance"/> dividem as fontes sem sobra nem
/// repetição. Os dois primeiros têm só as fontes de arquivo, que a importação de arquivo aceita. Os grupos
/// <see cref="Contas"/> e <see cref="Cartoes"/> também dividem as fontes, pelo tipo de origem: a importação do extrato
/// só aceita uma fonte de conta, e a da fatura, uma de cartão.
/// </remarks>
public sealed class FonteImportacao : SmartEnum<FonteImportacao, string>
{
    public static readonly FonteImportacao C6ContaCsv = new("c6-conta-csv", "Extrato CSV da conta do C6");
    public static readonly FonteImportacao C6CartaoCsv = new("c6-cartao-csv", "Fatura CSV do cartão do C6");
    public static readonly FonteImportacao MercadoPagoContaCsv = new("mercado-pago-conta-csv", "Extrato CSV da conta do Mercado Pago");
    public static readonly FonteImportacao MercadoPagoCartaoCsv = new("mercado-pago-cartao-csv", "Fatura CSV do cartão do Mercado Pago");
    public static readonly FonteImportacao OpenFinanceConta = new("open-finance-conta", "Extrato da conta pelo Open Finance");
    public static readonly FonteImportacao OpenFinanceCartao = new("open-finance-cartao", "Fatura do cartão pelo Open Finance");

    /// <summary>Os arquivos de extrato de conta, que a importação do extrato aceita.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> Extratos = [C6ContaCsv, MercadoPagoContaCsv];

    /// <summary>As fontes de extrato de conta que trazem a conta no arquivo.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> ExtratosContaNoArquivo = [C6ContaCsv];

    /// <summary>As fontes de extrato de conta sem a conta no arquivo: o usuário informa o sufixo ao importar.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> ExtratosContaInformada = [MercadoPagoContaCsv];

    /// <summary>Os arquivos de fatura de cartão, que a importação da fatura aceita.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> Faturas = [C6CartaoCsv, MercadoPagoCartaoCsv];

    /// <summary>As fontes de fatura sem o vencimento no arquivo: o usuário informa a data ao importar.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> FaturasVencimentoInformado = [C6CartaoCsv];

    /// <summary>As fontes de fatura que trazem o vencimento no arquivo.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> FaturasVencimentoNoArquivo = [MercadoPagoCartaoCsv];

    /// <summary>As fontes do Open Finance, que não vêm de arquivo: a sincronização lê a conta e o cartão pela API.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> OpenFinance = [OpenFinanceConta, OpenFinanceCartao];

    /// <summary>As fontes de conta, de arquivo ou do Open Finance: as que a <see cref="ImportacaoExtrato"/> aceita.</summary>
    public static readonly IReadOnlyList<FonteImportacao> Contas = [.. Extratos, OpenFinanceConta];

    /// <summary>As fontes de cartão, de arquivo ou do Open Finance: as que a <see cref="ImportacaoFatura"/> aceita.</summary>
    public static readonly IReadOnlyList<FonteImportacao> Cartoes = [.. Faturas, OpenFinanceCartao];

    private FonteImportacao(string codigo, string name) : base(name, codigo)
    {
    }
}
