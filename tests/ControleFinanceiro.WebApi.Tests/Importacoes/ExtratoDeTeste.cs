using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// O extrato de uma conta, montado pelo AutoFixture a partir de lançamentos gerados, com um papel para cada um: duas
/// saídas, uma entrada e uma tarifa que vem duas vezes, idêntica. O construtor só ajusta o sinal de cada papel e tira a
/// categoria do banco, que a importação exige resolvida e as pendências do extrato não listam. O período vai da menor à
/// maior data dos lançamentos.
/// </summary>
public sealed class ExtratoDeTeste
{
    public Banco Banco { get; }
    public TipoConta TipoConta { get; }
    public SufixoConta SufixoConta { get; }
    public LancamentoConta Saida { get; }

    /// <summary>Uma saída além da <see cref="Saida"/>.</summary>
    public LancamentoConta OutraSaida { get; }

    public LancamentoConta Entrada { get; }

    /// <summary>A saída que vem duas vezes, idêntica, no mesmo extrato.</summary>
    public LancamentoConta TarifaRepetida { get; }

    public ExtratoDeTeste(
        Banco banco,
        TipoConta tipoConta,
        SufixoConta sufixoConta,
        LancamentoConta saida,
        LancamentoConta outraSaida,
        LancamentoConta entrada,
        LancamentoConta tarifaRepetida)
    {
        Banco = banco;
        TipoConta = tipoConta;
        SufixoConta = sufixoConta;
        Saida = saida.SemCategoria().ComoSaida();
        OutraSaida = outraSaida.SemCategoria().ComoSaida();
        Entrada = entrada.SemCategoria().ComoEntrada();
        TarifaRepetida = tarifaRepetida.SemCategoria().ComoSaida();
    }

    public Extrato Completo()
    {
        LancamentoConta[] lancamentos = [Saida, Entrada, OutraSaida, TarifaRepetida, TarifaRepetida];
        Periodo periodo = Periodo.Criar(lancamentos.Min(l => l.Data), lancamentos.Max(l => l.Data)).Value;

        return ExtratoOpenFinance.Criar(Banco, TipoConta, SufixoConta, periodo, lancamentos).Value;
    }
}
