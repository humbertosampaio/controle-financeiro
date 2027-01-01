using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Transferencias;

[ValueObject]
public readonly partial struct IdTransferenciaPropria
{
    private static Validation Validate(Guid input) => Id.Validar(input);
}

/// <summary>
/// A saída de uma conta do usuário e a entrada em outra conta dele que são o mesmo movimento: não é receita nem despesa.
/// O valor é o das duas transações, que só são lidas.
/// </summary>
/// <remarks>A desfeita continua gravada: é ela que impede a regra de refazer o par sozinha.</remarks>
public sealed class TransferenciaPropria : AggregateRoot<IdTransferenciaPropria>, IPertenceAoUsuario
{
    public IdUsuario IdUsuario { get; private set; }

    /// <summary>A transação que tirou o dinheiro da conta de origem.</summary>
    public IdTransacao IdSaida { get; private set; }

    /// <summary>A transação que pôs o dinheiro na conta de destino.</summary>
    public IdTransacao IdEntrada { get; private set; }

    /// <summary>Verdadeiro quando o usuário disse que as duas transações não são a mesma transferência.</summary>
    public bool FoiDesfeita { get; private set; }

    public bool EhVigente => !FoiDesfeita;

    /// <summary>A saída e a entrada da transferência, vigente ou desfeita.</summary>
    public ParTransferenciaPropria Par => ParTransferenciaPropria.Criar(IdSaida, IdEntrada).Value;

    private TransferenciaPropria()
    {
    }

    private TransferenciaPropria(IdTransferenciaPropria id, IdUsuario idUsuario, ParTransferenciaPropria par)
        : base(id)
    {
        IdUsuario = idUsuario;
        IdSaida = par.IdSaida;
        IdEntrada = par.IdEntrada;
    }

    /// <remarks>
    /// Interno pois uma transação só pode estar numa transferência vigente, e só a <see cref="TransferenciasProprias"/>,
    /// que tem todas as do usuário, confere isso.
    /// </remarks>
    internal static TransferenciaPropria Criar(IdUsuario idUsuario, ParTransferenciaPropria par) =>
        new(IdTransferenciaPropria.FromNewVersion7Guid(), idUsuario, par);

    /// <summary>Verdadeiro quando a transação é a saída ou a entrada da transferência vigente. A desfeita não usa nenhuma.</summary>
    public bool UsaTransacao(IdTransacao idTransacao) => EhVigente && Par.Contem(idTransacao);

    /// <summary>
    /// Desfaz a transferência e libera as duas transações, cada uma para formar par com outra. A já desfeita falha com
    /// <see cref="ErroTransferenciaPropriaJaDesfeita"/>.
    /// </summary>
    public UnitResult<Erro> Desfazer()
    {
        if (FoiDesfeita)
            return ErroTransferenciaPropriaJaDesfeita.Instancia;

        FoiDesfeita = true;
        return UnitResult.Success<Erro>();
    }

    /// <summary>Torna vigente a transferência desfeita, que volta a usar as duas transações.</summary>
    /// <remarks>Interno pela mesma razão do <see cref="Criar"/>: uma das transações pode já estar em outra vigente.</remarks>
    internal void Refazer() => FoiDesfeita = false;
}
