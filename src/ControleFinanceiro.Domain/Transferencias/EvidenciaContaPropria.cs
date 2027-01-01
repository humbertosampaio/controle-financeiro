using Ardalis.SmartEnum;
using ControleFinanceiro.Domain.Transacoes;

namespace ControleFinanceiro.Domain.Transferencias;

/// <summary>
/// Se a <see cref="Contraparte"/> de uma transação prova que do outro lado está uma conta do próprio titular, num banco dado. A
/// transferência entre contas próprias tem uma evidência da saída e outra da entrada.
/// </summary>
public sealed class EvidenciaContaPropria : SmartEnum<EvidenciaContaPropria>
{
    /// <summary>A contraparte é o próprio titular, numa conta desse banco.</summary>
    public static readonly EvidenciaContaPropria Comprovada = new(nameof(Comprovada), 0);

    /// <summary>Não se sabe de quem é a conta da contraparte: ela pode ser essa ou qualquer outra.</summary>
    public static readonly EvidenciaContaPropria TitularidadeNaoInformada = new(nameof(TitularidadeNaoInformada), 1);

    /// <summary>A contraparte é o próprio titular, mas não se sabe em que banco: pode ser uma conta que ele não conectou.</summary>
    public static readonly EvidenciaContaPropria BancoNaoInformado = new(nameof(BancoNaoInformado), 2);

    /// <summary>A contraparte é outra pessoa, ou o próprio titular numa conta de outro banco: não é essa conta.</summary>
    public static readonly EvidenciaContaPropria Contraditoria = new(nameof(Contraditoria), 3);

    private EvidenciaContaPropria(string name, int value) : base(name, value)
    {
    }
}
