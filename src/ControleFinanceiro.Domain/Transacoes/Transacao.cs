using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Transacoes;

[ValueObject]
public readonly partial struct IdTransacao
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

/// <summary>
/// Um lançamento importado: a <see cref="TransacaoConta"/>, do extrato de uma conta, ou a <see cref="TransacaoCartao"/>,
/// da fatura de um cartão. Data e hora ficam separadas: sem hora, um <see cref="DateTimeOffset"/> obrigaria a inventar
/// 00:00, e a conversão para UTC deslocaria o dia.
/// </summary>
/// <remarks>
/// A identidade é o <see cref="IdTransacao"/>, que os vínculos com despesas referenciam. A
/// <see cref="ChaveDeduplicacao"/> só reconhece o lançamento numa reimportação e muda com a versão do
/// algoritmo.
/// </remarks>
public abstract class Transacao : AggregateRoot<IdTransacao>, IPertenceAoUsuario
{
    public IdUsuario IdUsuario { get; private set; }

    /// <summary>
    /// A importação que criou a transação. Uma reimportação não a cria de novo, então ela continua ligada à
    /// primeira importação que a trouxe.
    /// </summary>
    public IdImportacao IdImportacao { get; private set; }

    public DateOnly Data { get; private set; }
    public TimeOnly? Hora { get; private set; }

    /// <summary>O mês da despesa que a transação pagaria ou cobraria, em que ela disputa as despesas com as outras.</summary>
    public abstract MesReferencia MesDespesa { get; }

    /// <summary>
    /// Com sinal, <b>do ponto de vista do usuário</b>: negativo é saída. O adaptador de uma fatura que traz as
    /// compras como positivas inverte o sinal ao ler.
    /// </summary>
    public Reais Valor { get; private set; } = null!;

    /// <summary>Verdadeiro quando o dinheiro saiu, ou seja, quando o <see cref="Valor"/> é negativo.</summary>
    public bool EhSaida => Valor < 0;

    /// <summary>
    /// Verdadeiro quando o dinheiro entrou, ou seja, quando o <see cref="Valor"/> é positivo. O valor zero não é
    /// entrada nem saída.
    /// </summary>
    public bool EhEntrada => Valor > 0;

    /// <summary>Verdadeiro quando a transação é entrada ou saída, e não um lançamento de valor zero.</summary>
    public bool MovimentaDinheiro => EhSaida || EhEntrada;

    public TextoObrigatorio Descricao { get; private set; } = null!;

    /// <summary>Quem está do outro lado, pelo que a fonte informou no <see cref="Lancamento.Contraparte"/>.</summary>
    public Contraparte Contraparte { get; private set; } = null!;

    /// <summary>Se a descrição ou a contraparte traz um CPF ou CNPJ, que a máscara deixa reconhecível.</summary>
    public bool TemDocumento => DescricaoMascarada.TemDocumento || ContraparteMascarada.TemDocumento;

    /// <summary>A descrição e a contraparte mascaradas e sem os documentos, juntas, na forma de comparar.</summary>
    public TextoNormalizado DescricaoEContraparteSemDocumentos =>
        (TextoNormalizado)$"{DescricaoMascarada.SemDocumentos.ConteudoOuVazio} {ContraparteMascarada.SemDocumentos.ConteudoOuVazio}";

    private DocumentoMascarado DescricaoMascarada => (DocumentoMascarado)Descricao;

    private DocumentoMascarado ContraparteMascarada => (DocumentoMascarado)Contraparte.Texto;

    /// <summary>O <see cref="Valor"/> sem o sinal.</summary>
    public ReaisNaoNegativo ValorAbsoluto => Valor.Absoluto;

    /// <summary>O texto do lançamento que diz quem recebeu o dinheiro de uma saída, pela regra do <see cref="Lancamento.TextoBeneficiario"/>.</summary>
    public abstract string? TextoBeneficiario { get; }

    /// <summary>
    /// O alias do <see cref="TextoBeneficiario"/>, copiado do <see cref="Lancamento.AliasTextoBeneficiario"/>. Gravado, para
    /// quem procura as saídas de um alias consultar no banco.
    /// </summary>
    public Alias? AliasTextoBeneficiario { get; private set; }

    /// <summary>Verdadeiro quando o <see cref="TextoBeneficiario"/> serve de alias, pela regra do <see cref="Lancamento.MencionaBeneficiario"/>.</summary>
    public bool MencionaBeneficiario => AliasTextoBeneficiario is not null;

    /// <summary>A categoria que o banco deu à compra, quando a fonte traz.</summary>
    public string? CategoriaBanco { get; private set; }

    /// <summary>O alias da <see cref="CategoriaBanco"/>, pela regra do <see cref="Lancamento.AliasCategoriaBanco"/>.</summary>
    public Alias? AliasCategoriaBanco => Alias.DoTextoOuNulo(CategoriaBanco);

    public ChaveDeduplicacao Chave { get; private set; } = null!;

    protected Transacao()
    {
    }

    protected Transacao(
        IdTransacao id,
        IdUsuario idUsuario,
        IdImportacao idImportacao,
        Lancamento lancamento,
        ChaveDeduplicacao chave)
            : base(id)
    {
        IdUsuario = idUsuario;
        IdImportacao = idImportacao;
        Data = lancamento.Data;
        Hora = lancamento.Hora;
        Valor = lancamento.Valor;
        Descricao = lancamento.Descricao;
        Contraparte = lancamento.Contraparte;
        CategoriaBanco = lancamento.CategoriaBanco;
        AliasTextoBeneficiario = lancamento.AliasTextoBeneficiario;
        Chave = chave;
    }

    /// <summary>
    /// Verdadeiro quando a descrição ou a contraparte traz o CNPJ, ou o de outro estabelecimento da mesma empresa
    /// (<see cref="DocumentoMascarado.MencionaCnpj"/>).
    /// </summary>
    public bool MencionaCnpj(Cnpj cnpj) => DescricaoMascarada.MencionaCnpj(cnpj) || ContraparteMascarada.MencionaCnpj(cnpj);

    /// <summary>Verdadeiro quando o valor sem sinal é o mesmo, seja cada uma entrada ou saída.</summary>
    protected bool TemMesmoValorQue(Transacao outra) => ValorAbsoluto == outra.ValorAbsoluto;
}
