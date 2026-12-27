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

    /// <summary>Verdadeiro quando a saída só pode formar par com esta entrada, e a entrada, só com esta saída.</summary>
    public bool EhParUnico { get; }

    /// <summary>Verdadeiro quando o texto da saída traz o nome do usuário: ele enviou o dinheiro para si mesmo.</summary>
    public bool SaidaMencionaUsuario { get; }

    /// <summary>
    /// Verdadeiro quando o texto da entrada traz o nome do usuário. Sem o nome na saída não basta: a entrada pode ter vindo
    /// de uma conta dele que não está conectada, e a saída ser uma despesa.
    /// </summary>
    public bool EntradaMencionaUsuario { get; }

    /// <summary>Verdadeiro quando a saída e a entrada têm a mesma data.</summary>
    public bool TemMesmaData { get; }

    /// <summary>
    /// Verdadeiro quando o par é certo o bastante para ser gravado sem perguntar: único, com o usuário como destinatário da
    /// saída e com a entrada que a confirma. Um fato só não basta: pagar e receber o mesmo valor de terceiros em poucos dias
    /// é plausível, e gravar esse par esconderia uma despesa.
    /// </summary>
    public bool EhConclusivo => EhParUnico && SaidaMencionaUsuario && EntradaConfirmaSaida;

    /// <summary>
    /// Nem todo banco diz quem enviou o dinheiro. Sem o nome, só a entrada da mesma data confirma a saída: a de outro dia
    /// pode ser de um terceiro que pagou o mesmo valor.
    /// </summary>
    private bool EntradaConfirmaSaida => EntradaMencionaUsuario || TemMesmaData;

    /// <remarks>
    /// Interno porque só o <see cref="Services.CandidatosTransferenciaPropriaService"/> vê todos os pares possíveis, e sem
    /// eles não se sabe se o par é único.
    /// </remarks>
    internal CandidatoTransferenciaPropria(
        IdUsuario idUsuario,
        ParTransferenciaPropria par,
        bool ehParUnico,
        bool saidaMencionaUsuario,
        bool entradaMencionaUsuario,
        bool temMesmaData)
    {
        IdUsuario = idUsuario;
        Par = par;
        EhParUnico = ehParUnico;
        SaidaMencionaUsuario = saidaMencionaUsuario;
        EntradaMencionaUsuario = entradaMencionaUsuario;
        TemMesmaData = temMesmaData;
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return IdUsuario;
        yield return Par;
        yield return EhParUnico;
        yield return SaidaMencionaUsuario;
        yield return EntradaMencionaUsuario;
        yield return TemMesmaData;
    }
}
