using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// Uma saída e uma entrada que podem ser a mesma transferência entre contas do usuário, com o que se sabe do par. É
/// calculado na hora e nunca gravado: só o <see cref="EhConclusivo"/> vira <see cref="TransferenciaPropria"/> sozinho.
/// </summary>
public sealed class CandidatoTransferenciaPropria : ValueObject, IPertenceAoUsuario
{
    /// <summary>O dono das duas transações.</summary>
    public IdUsuario IdUsuario { get; }

    public ParTransferenciaPropria Par { get; }

    /// <summary>
    /// Verdadeiro quando o par é certo o bastante para ser gravado sem perguntar: um dos
    /// <see cref="ParesTransferenciaPropriaConclusivos"/>. Nenhuma transação aparece em dois conclusivos.
    /// </summary>
    public bool EhConclusivo { get; }

    /// <summary>
    /// Verdadeiro quando a saída só pode formar par com esta entrada, e a entrada, só com esta saída. A transação que já
    /// ficou num par conclusivo não conta para os outros.
    /// </summary>
    public bool EhParUnico { get; }

    /// <summary>O que as contrapartes provam. Nunca contraditória.</summary>
    public ProvaTransferenciaPropria Prova { get; }

    /// <summary>Verdadeiro quando a saída e a entrada têm a mesma data.</summary>
    public bool TemMesmaData { get; }

    /// <remarks>
    /// Interno porque só o <see cref="Services.CandidatosTransferenciaPropriaService"/> vê todos os pares possíveis, e sem
    /// eles não se sabe se o par é único nem se é conclusivo.
    /// </remarks>
    internal CandidatoTransferenciaPropria(
        IdUsuario idUsuario,
        ParTransferenciaPropria par,
        bool ehConclusivo,
        bool ehParUnico,
        ProvaTransferenciaPropria prova,
        bool temMesmaData)
    {
        IdUsuario = idUsuario;
        Par = par;
        EhConclusivo = ehConclusivo;
        EhParUnico = ehParUnico;
        Prova = prova;
        TemMesmaData = temMesmaData;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return IdUsuario;
        yield return Par;
        yield return EhConclusivo;
        yield return EhParUnico;
        yield return Prova;
        yield return TemMesmaData;
    }
}
