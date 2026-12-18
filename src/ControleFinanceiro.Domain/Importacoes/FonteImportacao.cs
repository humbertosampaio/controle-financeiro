using Ardalis.SmartEnum;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// De onde vem a importação, uma fonte por banco e tipo de origem. Hoje, cada fonte é um layout de arquivo. O código é o
/// que o usuário informa ao importar e o que fica gravado na importação.
/// </summary>
public sealed class FonteImportacao : SmartEnum<FonteImportacao, string>
{
    public static readonly FonteImportacao C6ContaCsv = new("c6-conta-csv", "Extrato CSV da conta do C6");
    public static readonly FonteImportacao C6CartaoCsv = new("c6-cartao-csv", "Fatura CSV do cartão do C6");
    public static readonly FonteImportacao MercadoPagoContaCsv = new("mercado-pago-conta-csv", "Extrato CSV da conta do Mercado Pago");
    public static readonly FonteImportacao MercadoPagoCartaoCsv = new("mercado-pago-cartao-csv", "Fatura CSV do cartão do Mercado Pago");

    /// <summary>As fontes de extrato de conta, que a importação do extrato aceita.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> Extratos = [C6ContaCsv, MercadoPagoContaCsv];

    /// <summary>As fontes de extrato de conta que trazem a conta no arquivo.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> ExtratosContaNoArquivo = [C6ContaCsv];

    /// <summary>As fontes de extrato de conta sem a conta no arquivo: o usuário informa o sufixo ao importar.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> ExtratosContaInformada = [MercadoPagoContaCsv];

    /// <summary>As fontes de fatura de cartão, que a importação da fatura aceita.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> Faturas = [C6CartaoCsv, MercadoPagoCartaoCsv];

    /// <summary>As fontes de fatura sem o vencimento no arquivo: o usuário informa a data ao importar.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> FaturasVencimentoInformado = [C6CartaoCsv];

    /// <summary>As fontes de fatura que trazem o vencimento no arquivo.</summary>
    public static readonly IReadOnlyCollection<FonteImportacao> FaturasVencimentoNoArquivo = [MercadoPagoCartaoCsv];

    private FonteImportacao(string codigo, string name) : base(name, codigo)
    {
    }
}
