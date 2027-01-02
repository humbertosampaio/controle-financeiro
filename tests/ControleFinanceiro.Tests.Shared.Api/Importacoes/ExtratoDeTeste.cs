using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Tests.Shared.Api.Importacoes;

/// <summary>
/// O extrato de uma conta, montado pelo AutoFixture a partir de lançamentos gerados, com um papel para cada um: duas
/// saídas, uma entrada e uma tarifa que vem duas vezes, idêntica. O construtor só ajusta o sinal de cada papel e tira a
/// categoria do banco, que a importação exige resolvida e que o extrato de teste não resolveria. O período vai da menor à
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

    public Extrato Completo() => Montar(Lancamentos());

    /// <summary>O extrato completo com outra linha no lugar da <see cref="Saida"/>.</summary>
    public Extrato ComSaida(LancamentoConta saida) => Montar(Lancamentos().Select(l => l == Saida ? saida : l));

    /// <summary>O extrato completo com outras linhas no lugar da <see cref="Saida"/> e da <see cref="OutraSaida"/>.</summary>
    public Extrato ComSaidas(LancamentoConta saida, LancamentoConta outraSaida) =>
        Montar(Lancamentos().Select(l => l == Saida ? saida : l == OutraSaida ? outraSaida : l));

    /// <summary>O extrato completo com outra linha no lugar da <see cref="Entrada"/>.</summary>
    public Extrato ComEntrada(LancamentoConta entrada) => ComEntradas(entrada);

    /// <summary>O extrato completo com outras linhas no lugar da <see cref="Entrada"/>.</summary>
    public Extrato ComEntradas(params LancamentoConta[] entradas) => Montar(Lancamentos().SelectMany(l => l == Entrada ? entradas : [l]));

    /// <summary>O extrato completo sem a <see cref="Saida"/>, como o que a conta trazia antes de ela entrar.</summary>
    public Extrato SemSaida() => Montar(Lancamentos().Where(l => l != Saida));

    /// <summary>
    /// O extrato completo sem a <see cref="Saida"/>, no mesmo período do <see cref="Completo"/>, como o banco que deixa de
    /// trazer um lançamento já importado.
    /// </summary>
    public Extrato SemSaidaNoMesmoPeriodo() => Montar(Lancamentos().Where(l => l != Saida), Completo().Periodo);

    /// <summary>
    /// O extrato seguinte da conta, que começa <paramref name="diasSemImportacao"/> dias depois do fim do
    /// <see cref="Completo"/>: as mesmas linhas, deslocadas para o período seguinte, com a identidade remontada da data nova.
    /// </summary>
    public Extrato Seguinte(int diasSemImportacao)
    {
        Periodo periodo = Completo().Periodo;
        int dias = periodo.Fim.DayNumber - periodo.Inicio.DayNumber + 1 + diasSemImportacao;

        return Montar(Lancamentos().Select(l => Deslocado(l, dias)));
    }

    /// <summary>
    /// O <see cref="Completo"/> e o <see cref="Seguinte"/> num extrato só, como a releitura que traz de novo o que já foi
    /// importado junto com o que é novo.
    /// </summary>
    public Extrato ComSeguinte(int diasSemImportacao) => Montar(Lancamentos().Concat(Seguinte(diasSemImportacao).Lancamentos));

    /// <summary>O extrato da conta sem nenhum lançamento, no período do <see cref="Completo"/>.</summary>
    public Extrato Vazio() => Montar(lancamentos: [], Completo().Periodo);

    private LancamentoConta[] Lancamentos() => [Saida, Entrada, OutraSaida, TarifaRepetida, TarifaRepetida];

    private Extrato Montar(IEnumerable<LancamentoConta> lancamentos)
    {
        LancamentoConta[] lancamentosExtrato = lancamentos.ToArray();
        Periodo periodo = Periodo.Criar(lancamentosExtrato.Min(l => l.Data), lancamentosExtrato.Max(l => l.Data)).Value;

        return Montar(lancamentosExtrato, periodo);
    }

    private Extrato Montar(IEnumerable<LancamentoConta> lancamentos, Periodo periodo) =>
        Extrato.Criar(Banco, TipoConta, SufixoConta, periodo, lancamentos.ToArray()).Value;

    /// <summary>O lançamento <paramref name="dias"/> dias depois, com a identidade dos campos dele, como o gerado.</summary>
    private static LancamentoConta Deslocado(LancamentoConta lancamento, int dias)
    {
        DateOnly data = lancamento.Data.AddDays(dias);
        IdentidadeLancamento identidade = IdentidadeLancamento.Composta(data)
            .ComHora(lancamento.Hora)
            .ComValor(lancamento.Valor)
            .ComTexto(lancamento.Descricao)
            .ComTexto(lancamento.Contraparte.Texto);

        return LancamentoConta.Criar(
            data,
            lancamento.Hora,
            lancamento.Valor,
            lancamento.Descricao,
            lancamento.Contraparte,
            categoriaBanco: null,
            lancamento.OperacaoInvestimento,
            identidade);
    }
}
