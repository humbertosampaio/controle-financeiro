using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared.Transacoes;

namespace ControleFinanceiro.Tests.Shared.Api.Importacoes;

/// <summary>
/// Uma fatura de dois cartões, montada pelo AutoFixture a partir de lançamentos gerados, com um papel para cada um. O
/// cartão físico, o principal, traz duas compras à vista e uma compra parcelada; o virtual, uma compra à vista, uma compra
/// que se repete e um estorno. À parte, o pagamento da fatura anterior, no final do físico. O construtor só ajusta o que a fatura exige: o sinal de cada papel e as
/// datas, para que o vencimento feche com as compras (<see cref="FaturaOpenFinance.ConferirVencimento"/>), e tira a categoria do banco,
/// que a Pluggy não traz.
/// </summary>
/// <remarks>
/// A compra à vista cai no mês anterior ao do vencimento, no dia da compra gerada, e a parcelada, na data de uma compra
/// tantos meses antes quantas forem as parcelas até a da fatura: a primeira fatura possível dela é a do mês anterior, e a
/// da <see cref="NaFaturaSeguinte()"/>, a do próprio vencimento. A parcela nunca é a primeira, para haver parcelas
/// anteriores, já pagas, nem a última, para a seguinte existir. A
/// identidade de cada lançamento é remontada dos campos ajustados, como num layout sem identificador próprio.
/// </remarks>
public sealed class FaturaDeTeste
{
    /// <summary>Os cartões da fatura: o físico e o virtual.</summary>
    public const int QuantidadeCartoes = 2;

    /// <summary>
    /// Quantos dias depois do dia do cartão o banco empurra o vencimento na <see cref="ComVencimentoEmpurrado"/>, dentro da
    /// tolerância do ciclo (<see cref="Cartao.ToleranciaDiasVencimento"/>) e no mesmo mês.
    /// </summary>
    private const int DiasVencimentoEmpurrado = 3;
    private const int DiasFechamentoAteVencimento = 7;

    /// <summary>A primeira parcela que tem outra antes dela.</summary>
    private const int NumeroPrimeiraParcelaComAnterior = 2;

    public Banco Banco { get; }
    public SufixoCartao SufixoFisico { get; }
    public SufixoCartao SufixoVirtual { get; }
    public VencimentoFatura Vencimento { get; }
    public MesReferencia MesVencimento => Vencimento.Mes;

    /// <summary>O último dia de compras da fatura, uma semana antes do <see cref="Vencimento"/>.</summary>
    public DateOnly Fechamento => Vencimento.Value.AddDays(-DiasFechamentoAteVencimento);

    /// <summary>O vencimento da <see cref="ComVencimentoEmpurrado"/>, no mesmo mês, alguns dias depois do <see cref="Vencimento"/>.</summary>
    public VencimentoFatura VencimentoEmpurrado => (VencimentoFatura)Vencimento.Value.AddDays(DiasVencimentoEmpurrado);

    /// <summary>Do cartão físico.</summary>
    public LancamentoCartao CompraAVista { get; }

    /// <summary>Do cartão físico, além da <see cref="CompraAVista"/>.</summary>
    public LancamentoCartao OutraCompraAVista { get; }

    /// <summary>A compra à vista do cartão virtual.</summary>
    public LancamentoCartao CompraAVistaVirtual { get; }

    /// <summary>A compra do cartão virtual que vem duas vezes, idêntica, na mesma fatura.</summary>
    public LancamentoCartao CompraRepetida { get; }

    /// <summary>Do cartão físico, numa parcela que não é a primeira nem a última.</summary>
    public LancamentoCartao CompraParcelada { get; }

    /// <summary>O pagamento da fatura anterior, no final do cartão físico.</summary>
    public PagamentoFaturaAnterior PagamentoFaturaAnterior { get; }

    /// <summary>A entrada do cartão virtual que estorna uma compra.</summary>
    public LancamentoCartao Estorno { get; }

    /// <summary>A parcela da <see cref="CompraParcelada"/> que a fatura traz.</summary>
    public Parcela Parcela => CompraParcelada.Parcela!;

    /// <summary>A parcela seguinte à da <see cref="CompraParcelada"/>, que a <see cref="NaFaturaSeguinte()"/> traz.</summary>
    public Parcela ParcelaSeguinte => (Parcela)(Parcela.Numero + 1, Parcela.Total);

    /// <summary>As compras à vista, uma por linha: a <see cref="CompraRepetida"/> aparece duas vezes.</summary>
    public IReadOnlyList<LancamentoCartao> ComprasAVista => [CompraAVista, OutraCompraAVista, CompraAVistaVirtual, CompraRepetida, CompraRepetida];

    /// <param name="hoje">
    /// O dia do relógio da API (<see cref="Infraestrutura.ApiComPostgresFixture.Relogio"/>): a fatura vence no mês dele,
    /// como a última fatura fechada que a sincronização lê.
    /// </param>
    public FaturaDeTeste(
        Banco banco,
        DateOnly hoje,
        DiaVencimentoCartao diaVencimento,
        SufixoCartao sufixoFisico,
        SufixoCartao sufixoVirtual,
        LancamentoCartao compraAVista,
        LancamentoCartao outraCompraAVista,
        LancamentoCartao compraAVistaVirtual,
        LancamentoCartao compraRepetida,
        LancamentoCartao compraParcelada,
        LancamentoCartao estorno,
        PagamentoFaturaAnterior pagamentoFaturaAnterior)
    {
        MesReferencia mesVencimento = hoje;
        MesReferencia mesCompras = mesVencimento.Anterior();

        Banco = banco;
        SufixoFisico = sufixoFisico;
        SufixoVirtual = sufixoVirtual;
        Vencimento = VencimentoFatura.Projetado(mesVencimento, diaVencimento);
        CompraAVista = CompraNoMes(compraAVista, mesCompras);
        OutraCompraAVista = CompraNoMes(outraCompraAVista, mesCompras);
        CompraAVistaVirtual = CompraNoMes(compraAVistaVirtual, mesCompras);
        CompraRepetida = CompraNoMes(compraRepetida, mesCompras);
        CompraParcelada = Parcelada(compraParcelada, mesCompras);
        Estorno = Remontar(NoMes(estorno, mesCompras, parcela: null).ComoEntrada());
        PagamentoFaturaAnterior = Domain.Importacoes.PagamentoFaturaAnterior.Criar(
            mesCompras.Inicio,
            pagamentoFaturaAnterior.Valor,
            pagamentoFaturaAnterior.Descricao,
            sufixoFisico);
    }

    /// <summary>O total que fecha com os lançamentos da <see cref="Completa"/>: as compras menos o <see cref="Estorno"/>.</summary>
    public Reais TotalLancamentos => Lancamentos(CompraParcelada).Sum(l => l.Lancamento.Valor.Value) * -1;

    public FaturaOpenFinance Completa() => Montar(Lancamentos(CompraParcelada));

    /// <summary>A fatura completa com o <paramref name="total"/> cobrado pelo banco, que as outras não informam.</summary>
    public FaturaOpenFinance CompletaComTotal(Reais total) =>
        FaturaOpenFinance.Criar(Banco, Vencimento, Fechamento, total, Lancamentos(CompraParcelada), [PagamentoFaturaAnterior]).Value;

    /// <summary>
    /// A fatura do mês seguinte ao do <see cref="Vencimento"/>, no mesmo dia, com os lançamentos da completa e a compra
    /// parcelada na <see cref="ParcelaSeguinte"/>, como o banco que repete na fatura seguinte o que a anterior já trazia.
    /// </summary>
    public FaturaOpenFinance NaFaturaSeguinte() => MontarSeguinte(Lancamentos(NaParcelaSeguinte(CompraParcelada)));

    /// <summary>
    /// A <see cref="NaFaturaSeguinte()"/> com o total que fecha com o que se grava dela depois da completa: só a
    /// <see cref="ParcelaSeguinte"/>, porque os outros lançamentos já vieram na anterior.
    /// </summary>
    public FaturaOpenFinance NaFaturaSeguinteComTotal() =>
        MontarSeguinte(Lancamentos(NaParcelaSeguinte(CompraParcelada)), CompraParcelada.Valor * -1);

    /// <summary>
    /// Como a outra, com o texto da compra parcelada trocado pelo <paramref name="outroTexto"/>, como o banco que troca o
    /// texto da mesma compra entre faturas.
    /// </summary>
    public FaturaOpenFinance NaFaturaSeguinte(TextoObrigatorio outroTexto)
    {
        LancamentoCartao comOutroTexto = CompraParcelada.ComTextos(outroTexto, CompraParcelada.Contraparte.Texto);

        return MontarSeguinte(Lancamentos(NaParcelaSeguinte(comOutroTexto)));
    }

    /// <summary>A fatura completa sem o <see cref="PagamentoFaturaAnterior"/>, como a primeira fatura do cartão.</summary>
    public FaturaOpenFinance SemPagamentoFaturaAnterior() => FaturaOpenFinance.Criar(Banco, Vencimento, Fechamento, totalCobrado: null, Lancamentos(CompraParcelada), pagamentosAnteriores: []).Value;

    /// <summary>A fatura só com o <see cref="PagamentoFaturaAnterior"/>, sem compras, como a de um mês sem uso do cartão.</summary>
    public FaturaOpenFinance ApenasPagamentoFaturaAnterior() => Montar([]);

    /// <summary>
    /// A fatura completa vencendo no <see cref="VencimentoEmpurrado"/>, como o banco que empurra o vencimento de um fim de
    /// semana ou feriado para o dia útil seguinte.
    /// </summary>
    public FaturaOpenFinance ComVencimentoEmpurrado() => FaturaOpenFinance.Criar(Banco, VencimentoEmpurrado, Fechamento, totalCobrado: null, Lancamentos(CompraParcelada), [PagamentoFaturaAnterior]).Value;

    /// <summary>A fatura só com os lançamentos de um cartão, como a de um cartão importada à parte.</summary>
    public FaturaOpenFinance ApenasLancamentosFinal(SufixoCartao sufixo) =>
        Montar(Lancamentos(CompraParcelada).Where(l => l.SufixoCartao == sufixo));

    /// <summary>A fatura com duas compras idênticas parceladas: a <see cref="CompraParcelada"/> vem duas vezes.</summary>
    public FaturaOpenFinance ComCompraParceladaGemea() =>
        Montar([.. Lancamentos(CompraParcelada), LancamentoFatura.Criar(CompraParcelada, SufixoFisico)]);

    /// <summary>
    /// Como a outra, com a gêmea no <paramref name="outroTexto"/> e com o dobro do valor da <see cref="CompraParcelada"/>.
    /// </summary>
    public FaturaOpenFinance ComCompraParceladaGemea(TextoObrigatorio outroTexto)
    {
        LancamentoCartao gemea = CompraParcelada
            .NoCartaoComValor(CompraParcelada.Valor * 2)
            .ComTextos(outroTexto, CompraParcelada.Contraparte.Texto);

        return Montar([.. Lancamentos(CompraParcelada), LancamentoFatura.Criar(Remontar(gemea), SufixoFisico)]);
    }

    /// <summary>
    /// A fatura completa com o <see cref="MontarEstornoIntegral"/> da <paramref name="compra"/>, uma das que não se repetem,
    /// no cartão dela. O <see cref="Estorno"/> da completa, sem relação com compra nenhuma, continua sem cobrança.
    /// </summary>
    public FaturaOpenFinance ComEstornoIntegral(LancamentoCartao compra)
    {
        LancamentoFatura[] lancamentos = Lancamentos(CompraParcelada);
        SufixoCartao sufixoCompra = lancamentos.Single(l => l.Lancamento == compra).SufixoCartao;

        return Montar([.. lancamentos, LancamentoFatura.Criar(MontarEstornoIntegral(compra), sufixoCompra)]);
    }

    /// <summary>
    /// A <see cref="NaFaturaSeguinte()"/> com mais uma compra do cartão físico, a <paramref name="compra"/>, e o
    /// <see cref="MontarEstornoIntegral"/> dela.
    /// </summary>
    public FaturaOpenFinance NaFaturaSeguinteComCompraEstornada(LancamentoCartao compra)
    {
        LancamentoFatura[] lancamentos = Lancamentos(NaParcelaSeguinte(CompraParcelada));

        return MontarSeguinte([.. lancamentos, LancamentoFatura.Criar(compra, SufixoFisico), LancamentoFatura.Criar(MontarEstornoIntegral(compra), SufixoFisico)]);
    }

    /// <summary>Uma compra como a <see cref="CompraAVista"/>, com o <paramref name="outroTexto"/>.</summary>
    public LancamentoCartao MontarCompraAVista(TextoObrigatorio outroTexto) =>
        Remontar(CompraAVista.ComTextos(outroTexto, CompraAVista.Contraparte.Texto));

    /// <summary>
    /// O estorno integral da <paramref name="compra"/>, com o prefixo no texto: a descrição distingue as duas transações.
    /// </summary>
    public static LancamentoCartao MontarEstornoIntegral(LancamentoCartao compra) =>
        Remontar(compra.MontarEstorno().ComTextos((TextoObrigatorio)$"ESTORNO {compra.Descricao}", compra.Contraparte.Texto));

    private LancamentoFatura[] Lancamentos(LancamentoCartao parcelada)
    {
        return
        [
            LancamentoFatura.Criar(CompraAVista, SufixoFisico),
            LancamentoFatura.Criar(CompraAVistaVirtual, SufixoVirtual),
            LancamentoFatura.Criar(parcelada, SufixoFisico),
            LancamentoFatura.Criar(OutraCompraAVista, SufixoFisico),
            LancamentoFatura.Criar(Estorno, SufixoVirtual),
            LancamentoFatura.Criar(CompraRepetida, SufixoVirtual),
            LancamentoFatura.Criar(CompraRepetida, SufixoVirtual),
        ];
    }

    private FaturaOpenFinance Montar(IEnumerable<LancamentoFatura> lancamentos) => FaturaOpenFinance.Criar(Banco, Vencimento, Fechamento, totalCobrado: null, lancamentos, [PagamentoFaturaAnterior]).Value;

    private FaturaOpenFinance MontarSeguinte(IEnumerable<LancamentoFatura> lancamentos, Reais? totalCobrado = null) =>
        FaturaOpenFinance.Criar(Banco, (VencimentoFatura)Vencimento.Value.AddMonths(1), Fechamento.AddMonths(1), totalCobrado, lancamentos, [PagamentoFaturaAnterior]).Value;

    private LancamentoCartao NaParcelaSeguinte(LancamentoCartao parcelada) =>
        Remontar(parcelada.NaFatura(parcelada.Data, ParcelaSeguinte));

    private static LancamentoCartao CompraNoMes(LancamentoCartao compra, MesReferencia mes) =>
        Remontar(NoMes(compra, mes, parcela: null).ComoSaida());

    /// <summary>
    /// A compra numa parcela que não é a primeira nem a última, na data em que a primeira fatura possível dela é a do
    /// <paramref name="mesCompras"/>.
    /// </summary>
    private static LancamentoCartao Parcelada(LancamentoCartao compra, MesReferencia mesCompras)
    {
        int numero = Math.Max(compra.Parcela!.Numero, NumeroPrimeiraParcelaComAnterior);
        int numeroParcelaSeguinte = numero + 1;
        Parcela parcela = (Parcela)(numero, Math.Max(compra.Parcela.Total, numeroParcelaSeguinte));
        MesReferencia mesCompraOriginal = mesCompras.Anterior(parcela.QuantidadeParcelasAnteriores);

        return Remontar(NoMes(compra, mesCompraOriginal, parcela).ComoSaida());
    }

    /// <summary>
    /// O lançamento no <paramref name="mes"/>, no dia em que foi gerado, ou no último dia válido em todo mês, sem a
    /// categoria do banco.
    /// </summary>
    private static LancamentoCartao NoMes(LancamentoCartao lancamento, MesReferencia mes, Parcela? parcela)
    {
        DateOnly data = mes.Inicio.AddDays(Math.Min(lancamento.Data.Day, DiaValidoEmTodoMes.Maximo) - 1);

        return lancamento.NaFatura(data, parcela).SemCategoria();
    }

    /// <summary>O lançamento com a identidade dos campos dele: a data, o valor, o texto e a parcela.</summary>
    private static LancamentoCartao Remontar(LancamentoCartao lancamento)
    {
        IdentidadeLancamento identidade = IdentidadeLancamento.Composta(lancamento.Data)
            .ComValor(lancamento.Valor)
            .ComTexto(lancamento.Descricao)
            .ComParcela(lancamento.Parcela);

        return lancamento.ComIdentidade(identidade);
    }
}
