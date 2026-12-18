using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes.Eventos;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Importacoes;

/// <summary>A importação da fatura de um cartão, com a data em que ela vence.</summary>
public sealed class ImportacaoFatura : Importacao
{
    public IdCartao IdCartao { get; private set; }

    /// <summary>O vencimento da fatura do arquivo.</summary>
    public VencimentoFatura Vencimento { get; private set; } = null!;

    /// <summary>O mês em que vence a fatura do arquivo, o do <see cref="Vencimento"/>.</summary>
    public MesReferencia MesVencimento => Vencimento.Mes;

    private ImportacaoFatura()
    {
    }

    private ImportacaoFatura(
        IdImportacao id,
        IdUsuario idUsuario,
        IdCartao idCartao,
        FonteImportacao fonte,
        Periodo periodo,
        VencimentoFatura vencimento,
        int lidas,
        DateTimeOffset importadaEm)
            : base(id, idUsuario, fonte, periodo, lidas, importadaEm)
    {
        IdCartao = idCartao;
        Vencimento = vencimento;
    }

    /// <summary>Registra a importação e o <see cref="FaturaCartaoImportadaEvent"/> dela.</summary>
    /// <param name="lidas">Quantos lançamentos o arquivo trazia.</param>
    /// <remarks>
    /// Interno pois o <paramref name="idUsuario"/> precisa ser o dono do cartão, e só a
    /// <see cref="Services.ImportacaoFactory"/>, que recebe o cartão, garante isso.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando a <paramref name="fonte"/> não é de cartão.</exception>
    internal static ImportacaoFatura Registrar(
        IdUsuario idUsuario,
        IdCartao idCartao,
        FonteImportacao fonte,
        Periodo periodo,
        VencimentoFatura vencimento,
        int lidas,
        DateTimeOffset importadaEm)
    {
        if (!FonteImportacao.Cartoes.Contains(fonte))
            throw new ArgumentException("A importação da fatura é de uma fonte de cartão.", nameof(fonte));

        ImportacaoFatura importacao = new(IdImportacao.FromNewVersion7Guid(), idUsuario, idCartao, fonte, periodo, vencimento, lidas, importadaEm);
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
    /// O vencimento real da <paramref name="fatura"/>, quando esta importação a trouxe: é de um cartão dela, com vencimento
    /// no mês dela. É o que o arquivo trouxe ou o usuário informou, e não o projetado pelo dia do cartão. Vazio na
    /// importação de outra fatura.
    /// </summary>
    public Maybe<VencimentoFatura> VencimentoImportado(FaturaCartao fatura)
    {
        if (fatura.Contem(IdCartao) && MesVencimento == fatura.Vencimento.Mes)
            return Vencimento;

        return Maybe<VencimentoFatura>.None;
    }
}
