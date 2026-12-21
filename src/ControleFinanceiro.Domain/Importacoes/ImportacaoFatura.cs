using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>
/// A importação da fatura de um cartão, com a data em que ela vence. A do principal vigente guarda também os pagamentos
/// da fatura anterior que a fatura trouxe, como vieram da fonte.
/// </summary>
public sealed class ImportacaoFatura : Importacao
{
    private readonly List<PagamentoFaturaAnterior> _pagamentosAnteriores = [];

    public IdCartao IdCartao { get; private set; }

    /// <summary>O vencimento da fatura importada.</summary>
    public VencimentoFatura Vencimento { get; private set; } = null!;

    /// <summary>O mês em que vence a fatura importada, o do <see cref="Vencimento"/>.</summary>
    public MesReferencia MesVencimento => Vencimento.Mes;

    /// <summary>
    /// Os pagamentos da fatura anterior, na importação do principal; vazio nas dos demais cartões. São o retrato do que a
    /// fonte trouxe nesta importação: reimportar a mesma fatura os repete na importação nova, e eles não se somam entre
    /// importações.
    /// </summary>
    public IReadOnlyList<PagamentoFaturaAnterior> PagamentosAnteriores => _pagamentosAnteriores.AsReadOnly();

    private ImportacaoFatura()
    {
    }

    private ImportacaoFatura(
        IdImportacao id,
        IdUsuario idUsuario,
        IdCartao idCartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        int lidas,
        IEnumerable<PagamentoFaturaAnterior> pagamentosAnteriores,
        DateTimeOffset importadaEm)
            : base(id, idUsuario, periodo, lidas, importadaEm)
    {
        IdCartao = idCartao;
        Vencimento = vencimento;
        _pagamentosAnteriores.AddRange(pagamentosAnteriores);
    }

    /// <summary>Registra a importação e o <see cref="FaturaCartaoImportadaEvent"/> dela.</summary>
    /// <param name="lidas">Quantos lançamentos a fatura do cartão trazia.</param>
    /// <remarks>
    /// Interno pois o <paramref name="idUsuario"/> precisa ser o dono do cartão, e o cartão com pagamento, o principal, e
    /// só a <see cref="Services.ImportacaoFactory"/>, que recebe o cartão, garante isso.
    /// </remarks>
    internal static ImportacaoFatura Registrar(
        IdUsuario idUsuario,
        IdCartao idCartao,
        Periodo periodo,
        VencimentoFatura vencimento,
        int lidas,
        IEnumerable<PagamentoFaturaAnterior> pagamentosAnteriores,
        DateTimeOffset importadaEm)
    {
        ImportacaoFatura importacao = new(
            IdImportacao.FromNewVersion7Guid(),
            idUsuario,
            idCartao,
            periodo,
            vencimento,
            lidas,
            pagamentosAnteriores,
            importadaEm);
        importacao.RegistrarEvento(new FaturaCartaoImportadaEvent(idUsuario, importacao.Id, idCartao));

        return importacao;
    }

    /// <summary>
    /// Se esta importação é de um cartão da <paramref name="fatura"/>, com vencimento no mesmo mês do dela, mas em outra
    /// data, pelo <see cref="VencimentoFatura.EhOutraDataNoMesmoMes"/>.
    /// </summary>
    public bool TemOutroVencimentoNoMesmoMes(FaturaCartao fatura) =>
        fatura.Contem(IdCartao) && Vencimento.EhOutraDataNoMesmoMes(fatura.Vencimento);

    /// <summary>
    /// Se esta importação trouxe a <paramref name="fatura"/>: é de um cartão dela, com o vencimento exato dela. Com outra
    /// data no mesmo mês, não trouxe (<see cref="TemOutroVencimentoNoMesmoMes"/>).
    /// </summary>
    public bool TrouxeFatura(FaturaCartao fatura) => fatura.Contem(IdCartao) && Vencimento == fatura.Vencimento;

    /// <summary>
    /// O vencimento real da <paramref name="fatura"/>, quando esta importação a trouxe: é de um cartão dela, com vencimento
    /// no mês dela. É o que a fatura trouxe, e não o projetado pelo dia do cartão. Vazio na importação de outra
    /// fatura.
    /// </summary>
    public Maybe<VencimentoFatura> VencimentoImportado(FaturaCartao fatura)
    {
        if (fatura.Contem(IdCartao) && MesVencimento == fatura.Vencimento.Mes)
            return Vencimento;

        return Maybe<VencimentoFatura>.None;
    }
}
