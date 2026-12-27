using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using System.Collections;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// Todas as transferências entre contas próprias de um usuário, vigentes e desfeitas, e só as dele: o lugar da regra entre
/// elas, uma só transferência vigente por transação. Quem precisa delas recebe a coleção, já conferida, em vez de uma lista
/// solta.
/// </summary>
public sealed class TransferenciasProprias : IReadOnlyCollection<TransferenciaPropria>
{
    private readonly List<TransferenciaPropria> _transferencias;

    /// <summary>O dono de todas as transferências.</summary>
    public IdUsuario IdUsuario { get; }

    public int Count => _transferencias.Count;

    /// <summary>Confere que as transferências são do usuário e que nenhuma transação está em duas vigentes.</summary>
    /// <param name="transferencias">Todas as transferências do usuário, inclusive as desfeitas.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma transferência é de outro usuário ou uma transação está em duas vigentes: os dois são bug de quem chama.
    /// </exception>
    public TransferenciasProprias(IdUsuario idUsuario, IEnumerable<TransferenciaPropria> transferencias)
    {
        List<TransferenciaPropria> transferenciasUsuario = transferencias.ToList();
        transferenciasUsuario.ConferirDono(idUsuario, nameof(transferencias));

        bool existeTransacaoEmDuasVigentes = transferenciasUsuario
            .Where(t => t.EhVigente)
            .SelectMany(t => new[] { t.IdSaida, t.IdEntrada })
            .CountBy(idTransacao => idTransacao)
            .Any(quantidade => quantidade.Value > 1);

        if (existeTransacaoEmDuasVigentes)
            throw new ArgumentException("Uma transação está em mais de uma transferência vigente.", nameof(transferencias));

        IdUsuario = idUsuario;
        _transferencias = transferenciasUsuario;
    }

    /// <summary>
    /// Confere que a coleção é do usuário. A coleção de outro usuário é bug de quem chama, e não falha prevista.
    /// </summary>
    /// <param name="nomeParametro">O nome do parâmetro que recebeu a coleção, para a exceção apontá-lo.</param>
    /// <exception cref="ArgumentException">Quando a coleção é de outro usuário.</exception>
    public void ConferirDono(IdUsuario idUsuario, string nomeParametro)
    {
        if (IdUsuario != idUsuario)
            throw new ArgumentException("As transferências são de outro usuário.", nomeParametro);
    }

    /// <summary>A transferência vigente que tem a transação numa das pontas; vazio quando ela está livre.</summary>
    public Maybe<TransferenciaPropria> ObterDaTransacao(IdTransacao idTransacao) =>
        _transferencias.TryFirst(t => t.UsaTransacao(idTransacao));

    /// <summary>Verdadeiro quando a transação está numa transferência vigente.</summary>
    public bool UsaTransacao(IdTransacao idTransacao) => ObterDaTransacao(idTransacao).HasValue;

    /// <summary>Verdadeiro quando o usuário já desfez a transferência do par: nada a refaz sozinho.</summary>
    public bool FoiDesfeita(ParTransferenciaPropria par) =>
        _transferencias.Exists(t => t.FoiDesfeita && t.Par == par);

    /// <summary>
    /// Registra os candidatos conclusivos (<see cref="CandidatoTransferenciaPropria.EhConclusivo"/>), que entram na coleção.
    /// Os outros ficam de fora.
    /// </summary>
    /// <returns>As transferências criadas, que quem chama ainda precisa gravar.</returns>
    /// <exception cref="ArgumentException">
    /// Quando um candidato é de outro usuário, uma ponta já está numa transferência vigente ou o usuário já desfez o par: o
    /// candidato foi apontado sem esta coleção, e é bug de quem chama.
    /// </exception>
    public IReadOnlyList<TransferenciaPropria> RegistrarConclusivas(IReadOnlyCollection<CandidatoTransferenciaPropria> candidatos)
    {
        candidatos.ConferirDono(IdUsuario, nameof(candidatos));

        List<TransferenciaPropria> transferenciasCriadas = [];

        foreach (CandidatoTransferenciaPropria candidato in candidatos.Where(c => c.EhConclusivo))
        {
            if (UsaTransacao(candidato.Par.IdSaida) || UsaTransacao(candidato.Par.IdEntrada))
                throw new ArgumentException("Uma ponta do candidato já está numa transferência vigente.", nameof(candidatos));

            if (FoiDesfeita(candidato.Par))
                throw new ArgumentException("O usuário já desfez a transferência do candidato.", nameof(candidatos));

            TransferenciaPropria transferencia = TransferenciaPropria.Criar(IdUsuario, candidato.Par);
            _transferencias.Add(transferencia);
            transferenciasCriadas.Add(transferencia);
        }

        return transferenciasCriadas;
    }

    public IEnumerator<TransferenciaPropria> GetEnumerator() => _transferencias.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
