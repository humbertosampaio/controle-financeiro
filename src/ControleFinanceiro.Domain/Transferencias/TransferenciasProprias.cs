using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// Todas as transferências entre contas próprias de um usuário, vigentes e desfeitas, e só as dele: o lugar da regra entre
/// elas, uma só transferência vigente por transação. Quem precisa delas recebe a coleção, já conferida, em vez de uma lista
/// solta.
/// </summary>
public sealed class TransferenciasProprias : ColecaoUsuario<TransferenciaPropria, IdTransferenciaPropria>
{
    /// <summary>As que o usuário desfez: ele já respondeu que aqueles pares não são transferência.</summary>
    public IReadOnlyList<TransferenciaPropria> Desfeitas => Itens.Where(t => t.FoiDesfeita).ToArray();

    /// <summary>Confere que as transferências são do usuário e que nenhuma transação está em duas vigentes.</summary>
    /// <param name="transferencias">Todas as transferências do usuário, inclusive as desfeitas.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma transferência é de outro usuário ou uma transação está em duas vigentes: os dois são bug de quem chama.
    /// </exception>
    public TransferenciasProprias(IdUsuario idUsuario, IEnumerable<TransferenciaPropria> transferencias)
        : base(idUsuario, transferencias, nameof(transferencias))
    {
        bool existeTransacaoEmDuasVigentes = Itens
            .Where(t => t.EhVigente)
            .SelectMany(t => new[] { t.IdSaida, t.IdEntrada })
            .CountBy(idTransacao => idTransacao)
            .Any(quantidade => quantidade.Value > 1);

        if (existeTransacaoEmDuasVigentes)
            throw new ArgumentException("Uma transação está em mais de uma transferência vigente.", nameof(transferencias));
    }

    /// <summary>A transferência vigente que tem a transação como saída ou entrada; vazio quando ela está livre.</summary>
    public Maybe<TransferenciaPropria> ObterDaTransacao(IdTransacao idTransacao) =>
        Itens.TryFirst(t => t.UsaTransacao(idTransacao));

    /// <summary>Verdadeiro quando a transação está numa transferência vigente.</summary>
    public bool UsaTransacao(IdTransacao idTransacao) => ObterDaTransacao(idTransacao).HasValue;

    /// <summary>Falha com <see cref="ErroTransacaoEmTransferenciaPropria"/> quando a transação está numa transferência vigente.</summary>
    internal UnitResult<Erro> ConferirTransacaoSemUso(IdTransacao idTransacao)
    {
        Maybe<TransferenciaPropria> transferenciaVigente = ObterDaTransacao(idTransacao);
        if (transferenciaVigente.HasValue)
            return new ErroTransacaoEmTransferenciaPropria(transferenciaVigente.Value.Id);

        return UnitResult.Success<Erro>();
    }

    /// <summary>Verdadeiro quando o usuário já desfez a transferência do par: nada a refaz sozinho.</summary>
    public bool FoiDesfeita(ParTransferenciaPropria par) =>
        Itens.Any(t => t.FoiDesfeita && t.Par == par);

    /// <summary>
    /// Registra os candidatos conclusivos (<see cref="CandidatoTransferenciaPropria.EhConclusivo"/>), que entram na coleção.
    /// Os outros ficam de fora.
    /// </summary>
    /// <returns>As transferências criadas, que quem chama ainda precisa gravar.</returns>
    /// <exception cref="ArgumentException">
    /// Quando um candidato é de outro usuário, uma transação dele já está numa transferência vigente ou o usuário já desfez o
    /// par: o candidato foi apontado sem esta coleção, e é bug de quem chama.
    /// </exception>
    public IReadOnlyList<TransferenciaPropria> RegistrarConclusivas(IReadOnlyCollection<CandidatoTransferenciaPropria> candidatos)
    {
        candidatos.ConferirDono(IdUsuario, nameof(candidatos));

        List<TransferenciaPropria> transferenciasCriadas = [];

        foreach (CandidatoTransferenciaPropria candidato in candidatos.Where(c => c.EhConclusivo))
        {
            if (UsaAlgumaTransacao(candidato.Par))
                throw new ArgumentException("Uma transação do candidato já está numa transferência vigente.", nameof(candidatos));

            if (FoiDesfeita(candidato.Par))
                throw new ArgumentException("O usuário já desfez a transferência do candidato.", nameof(candidatos));

            TransferenciaPropria transferencia = TransferenciaPropria.Criar(IdUsuario, candidato.Par);
            Adicionar(transferencia);
            transferenciasCriadas.Add(transferencia);
        }

        return transferenciasCriadas;
    }

    /// <summary>Refaz a transferência desfeita.</summary>
    /// <remarks>
    /// Interno porque a transação pode ter outro uso, que a coleção não vê: quem confere é o <see cref="Services.TransferenciaPropriaService"/>.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// Quando a transferência não está na coleção ou uma transação dela está numa vigente: é bug de quem chama.
    /// </exception>
    internal void Refazer(TransferenciaPropria transferencia)
    {
        ConferirPresenca(transferencia, nameof(transferencia));

        if (UsaAlgumaTransacao(transferencia.Par))
            throw new ArgumentException("Uma transação da transferência já está numa transferência vigente.", nameof(transferencia));

        transferencia.Refazer();
    }

    private bool UsaAlgumaTransacao(ParTransferenciaPropria par) => UsaTransacao(par.IdSaida) || UsaTransacao(par.IdEntrada);
}
