using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Tests.Shared;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// Uma fatura de dois cartões, montada pelo AutoFixture a partir de lançamentos gerados, com um papel para cada um. O
/// cartão físico traz duas compras à vista, uma compra parcelada e o pagamento da fatura anterior; o virtual, uma compra à
/// vista, uma compra que se repete e um estorno. O construtor só ajusta o que a fatura exige: o sinal de cada papel e as
/// datas, para que o vencimento feche com as compras (<see cref="Fatura.ConferirVencimento"/>).
/// </summary>
/// <remarks>
/// A compra à vista cai no mês anterior ao do vencimento, no dia da compra gerada, e a parcelada, na data de uma compra
/// tantos meses antes quantas forem as parcelas até a da fatura: a primeira fatura possível dela é a do mês anterior, e a
/// da <see cref="ComParcelaSeguinte()"/> é a do próprio vencimento. A parcela nunca é a primeira, para haver parcelas
/// anteriores, já pagas, nem a última, para a seguinte existir. A
/// identidade de cada lançamento é remontada dos campos ajustados, como num layout sem identificador próprio.
/// </remarks>
public sealed class FaturaDeTeste
{
    /// <summary>Os cartões da fatura: o físico e o virtual.</summary>
    public const int QuantidadeCartoes = 2;

    private readonly LancamentoCartao _pagamentoFaturaAnterior;
    private readonly LancamentoCartao _estorno;

    /// <summary>A primeira parcela que tem outra antes dela.</summary>
    private const int NumeroPrimeiraParcelaComAnterior = 2;

    public Banco Banco { get; }
    public SufixoCartao SufixoFisico { get; }
    public SufixoCartao SufixoVirtual { get; }
    public VencimentoFatura Vencimento { get; }
    public MesReferencia MesVencimento => Vencimento.Mes;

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

    /// <summary>A parcela da <see cref="CompraParcelada"/> que a fatura traz.</summary>
    public Parcela Parcela => CompraParcelada.Parcela!;

    /// <summary>A parcela seguinte à da <see cref="CompraParcelada"/>, que a <see cref="ComParcelaSeguinte()"/> traz.</summary>
    public Parcela ParcelaSeguinte => (Parcela)(Parcela.Numero + 1, Parcela.Total);

    /// <summary>As compras à vista, uma por linha: a <see cref="CompraRepetida"/> aparece duas vezes.</summary>
    public IReadOnlyList<LancamentoCartao> ComprasAVista => [CompraAVista, OutraCompraAVista, CompraAVistaVirtual, CompraRepetida, CompraRepetida];

    public FaturaDeTeste(
        Banco banco,
        MesReferencia mesVencimento,
        DiaVencimentoCartao diaVencimento,
        SufixoCartao sufixoFisico,
        SufixoCartao sufixoVirtual,
        LancamentoCartao compraAVista,
        LancamentoCartao outraCompraAVista,
        LancamentoCartao compraAVistaVirtual,
        LancamentoCartao compraRepetida,
        LancamentoCartao compraParcelada,
        LancamentoCartao estorno,
        LancamentoCartao pagamentoFaturaAnterior)
    {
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
        _estorno = Remontar(NoMes(estorno, mesCompras, parcela: null).ComoEntrada());
        _pagamentoFaturaAnterior = Remontar(NoMes(pagamentoFaturaAnterior, mesCompras, parcela: null)).ComoPagamentoFaturaAnterior();
    }

    public Fatura Completa() => Montar(Lancamentos(CompraParcelada));

    /// <summary>A fatura seguinte da compra parcelada: a mesma compra, na <see cref="ParcelaSeguinte"/>.</summary>
    public Fatura ComParcelaSeguinte() => Montar(Lancamentos(NaParcelaSeguinte(CompraParcelada)));

    /// <summary>
    /// A fatura seguinte da compra parcelada, com o texto dela trocado pelo <paramref name="outroTexto"/>, como o banco que
    /// troca o texto da mesma compra entre faturas.
    /// </summary>
    public Fatura ComParcelaSeguinte(TextoObrigatorio outroTexto)
    {
        LancamentoCartao comOutroTexto = CompraParcelada.ComTextos(outroTexto, CompraParcelada.Contraparte);

        return Montar(Lancamentos(NaParcelaSeguinte(comOutroTexto)));
    }

    /// <summary>A fatura só com os lançamentos de um cartão, como a de um cartão importada à parte.</summary>
    public Fatura ApenasLancamentosFinal(SufixoCartao sufixo) =>
        Montar(Lancamentos(CompraParcelada).Where(l => l.SufixoCartao == sufixo));

    /// <summary>A fatura com duas compras idênticas parceladas: a <see cref="CompraParcelada"/> vem duas vezes.</summary>
    public Fatura ComCompraParceladaGemea() =>
        Montar([.. Lancamentos(CompraParcelada), LancamentoFatura.Criar(CompraParcelada, SufixoFisico)]);

    private LancamentoFatura[] Lancamentos(LancamentoCartao parcelada)
    {
        return
        [
            LancamentoFatura.Criar(CompraAVista, SufixoFisico),
            LancamentoFatura.Criar(CompraAVistaVirtual, SufixoVirtual),
            LancamentoFatura.Criar(parcelada, SufixoFisico),
            LancamentoFatura.Criar(OutraCompraAVista, SufixoFisico),
            LancamentoFatura.Criar(_pagamentoFaturaAnterior, SufixoFisico),
            LancamentoFatura.Criar(_estorno, SufixoVirtual),
            LancamentoFatura.Criar(CompraRepetida, SufixoVirtual),
            LancamentoFatura.Criar(CompraRepetida, SufixoVirtual),
        ];
    }

    private Fatura Montar(IEnumerable<LancamentoFatura> lancamentos) => Fatura.Criar(Banco, Vencimento, lancamentos).Value;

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

    /// <summary>O lançamento no <paramref name="mes"/>, no dia em que foi gerado, ou no último dia válido em todo mês.</summary>
    private static LancamentoCartao NoMes(LancamentoCartao lancamento, MesReferencia mes, Parcela? parcela)
    {
        DateOnly data = mes.Inicio.AddDays(Math.Min(lancamento.Data.Day, DiaValidoEmTodoMes.Maximo) - 1);

        return lancamento.NaFatura(data, parcela);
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
