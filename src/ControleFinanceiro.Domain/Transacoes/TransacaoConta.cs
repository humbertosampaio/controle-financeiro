using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Transacoes;

/// <summary>Uma transação vinda do extrato de uma conta, como a saída que paga uma despesa ou a fatura do cartão.</summary>
public sealed class TransacaoConta : Transacao
{
    /// <summary>Quantos dias corridos podem separar a saída e a entrada de uma transferência, para cada lado.</summary>
    /// <remarks>Cobre o fim de semana emendado com feriado, até o Carnaval: a saída da sexta que o outro banco lança na quarta.</remarks>
    private const int ToleranciaDiasTransferenciaPropria = 5;

    public IdConta IdConta { get; private set; }

    /// <summary>A operação de investimento que a fonte informou no <see cref="LancamentoConta.OperacaoInvestimento"/>.</summary>
    public OperacaoInvestimento OperacaoInvestimento { get; private set; } = null!;

    /// <summary>O mês da data: a saída da conta paga a despesa na hora.</summary>
    public override MesReferencia MesDespesa => Data;

    /// <summary>O texto da contraparte na saída, pela regra do <see cref="LancamentoConta.TextoBeneficiario"/>.</summary>
    public override string? TextoBeneficiario => LancamentoConta.TextoBeneficiarioDe(EhSaida, Contraparte);

    private TransacaoConta()
    {
    }

    private TransacaoConta(
        IdTransacao id,
        IdUsuario idUsuario,
        IdImportacao idImportacao,
        IdConta idConta,
        LancamentoConta lancamento,
        ChaveDeduplicacao chave)
            : base(id, idUsuario, idImportacao, lancamento, chave)
    {
        IdConta = idConta;
        OperacaoInvestimento = lancamento.OperacaoInvestimento;
    }

    /// <summary>
    /// Verdadeiro quando a transação é uma saída que pode ser a mesma transferência que a <paramref name="entrada"/>: de
    /// outra conta, com o mesmo valor e em data próxima, antes ou depois. Compara só as duas: duas entradas iguais aceitam
    /// a mesma saída, e quem chama confere o empate.
    /// </summary>
    public bool PodeSerTransferenciaPropriaPara(TransacaoConta entrada)
    {
        return EhSaida
            && entrada.EhEntrada
            && EhDeOutraContaQue(entrada)
            && TemMesmoValorQue(entrada)
            && OcorreuEmDataProximaDe(entrada);
    }

    /// <summary>
    /// Verdadeiro quando as duas têm a mesma conta, data e valor, com sinal, e a contraparte da mesma titularidade e do mesmo
    /// banco. A hora e os textos não contam. Podem ser dois movimentos, como duas transferências de mesmo valor no mesmo dia, e
    /// a transação tem os mesmos dados que ela própria.
    /// </summary>
    public bool TemMesmosDadosQue(TransacaoConta outra)
    {
        return IdConta == outra.IdConta
            && Data == outra.Data
            && Valor == outra.Valor
            && Contraparte.TemMesmaTitularidadeEBancoQue(outra.Contraparte);
    }

    /// <summary>
    /// O que a entrada representa só pelo que a fonte informou: o investimento, o próprio titular do outro lado e, sem nenhum
    /// deles, um terceiro. Não olha as transferências nem as empresas do usuário, que vêm antes: o tipo que vale é o do
    /// <see cref="Services.ClassificacaoEntradaService"/>, e por isso é interno.
    /// </summary>
    internal TipoEntrada ObterTipoEntradaInformado()
    {
        if (OperacaoInvestimento == OperacaoInvestimento.Rendimento)
            return TipoEntrada.Rendimento;

        if (OperacaoInvestimento == OperacaoInvestimento.Capital)
            return TipoEntrada.CapitalInvestimento;

        return Contraparte.EhProprioTitular ? TipoEntrada.ContaPropria : TipoEntrada.Terceiro;
    }

    /// <summary>Quantos dias separam as duas datas, seja qual for a primeira.</summary>
    public int ContarDiasEntre(TransacaoConta outra) => Math.Abs(Data.DayNumber - outra.Data.DayNumber);

    /// <summary>
    /// Verdadeiro quando as datas são próximas o bastante para uma transferência: até
    /// <see cref="ToleranciaDiasTransferenciaPropria"/> dias antes ou depois, com as duas pontas.
    /// </summary>
    public bool OcorreuEmDataProximaDe(TransacaoConta outra) =>
        ContarDiasEntre(outra) <= ToleranciaDiasTransferenciaPropria;

    private bool EhDeOutraContaQue(TransacaoConta outra) => IdConta != outra.IdConta;

    /// <remarks>
    /// Interno pois a <paramref name="chave"/> precisa vir de <see cref="ChaveDeduplicacao.CalcularLote(Shared.ValueObjects.Banco, Contas.IdConta, IEnumerable{IdentidadeLancamento})"/>, com a mesma conta e o lote do
    /// lançamento, o <paramref name="idUsuario"/> precisa ser o dono da conta e a importação precisa ser da mesma conta, e só a
    /// <see cref="Services.LoteTransacoesContaFactory"/> garante isso.
    /// </remarks>
    internal static TransacaoConta Criar(
        IdUsuario idUsuario,
        IdImportacao idImportacao,
        IdConta idConta,
        LancamentoConta lancamento,
        ChaveDeduplicacao chave)
    {
        return new TransacaoConta(IdTransacao.FromNewVersion7Guid(), idUsuario, idImportacao, idConta, lancamento, chave);
    }
}
