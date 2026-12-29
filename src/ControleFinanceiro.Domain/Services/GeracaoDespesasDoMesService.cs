using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions.ValueTasks;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Gera as despesas de um mês a partir das despesas recorrentes: a recorrente guarda o padrão que se repete
/// todo mês, e cada despesa gerada é a desse padrão num mês de referência. Gera só as que faltam: a recorrente que
/// já tem despesa no mês fica de fora, então gerar o mesmo mês de novo não duplica nada. A recorrente no crédito cuja fatura
/// do mês já foi importada também não ganha despesa nova, porque a compra, se houve, já virou uma: o
/// <see cref="LigacaoRecorrenteService"/> liga a que existe. A recorrente que ainda não é vigente no mês fica de fora de tudo.
/// </summary>
public static class GeracaoDespesasDoMesService
{
    /// <param name="recorrentes">As despesas recorrentes do usuário.</param>
    /// <param name="cartoesDoUsuario">Os cartões do usuário, entre eles o de cada recorrente no crédito.</param>
    /// <param name="despesasDoMes">
    /// As despesas do usuário no mês de referência, geradas ou não por uma recorrente. As que forem ligadas a uma mudam.
    /// </param>
    /// <param name="importacoesFaturaMes">As importações das faturas do usuário que vencem no mês de referência.</param>
    /// <exception cref="ArgumentException">
    /// Quando uma das listas traz item de outro usuário, o cartão de uma recorrente no crédito não está na lista, ou
    /// uma despesa da lista é de outro mês.
    /// </exception>
    public static Result<GeracaoDespesasDoMes> GerarParaMes(
        IdUsuario idUsuario,
        IReadOnlyCollection<DespesaRecorrente> recorrentes,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<Despesa> despesasDoMes,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturaMes,
        MesReferencia mesReferencia)
    {
        recorrentes.ConferirDono(idUsuario, nameof(recorrentes));
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        despesasDoMes.ConferirDono(idUsuario, nameof(despesasDoMes));
        importacoesFaturaMes.ConferirDono(idUsuario, nameof(importacoesFaturaMes));

        if (despesasDoMes.OfType<DespesaInteira>().Any(d => d.MesReferencia != mesReferencia))
            throw new ArgumentException("A lista traz uma despesa de outro mês.", nameof(despesasDoMes));

        HashSet<IdDespesaRecorrente> idsRecorrentesComDespesa = despesasDoMes
            .Select(d => d.IdDespesaRecorrente)
            .OfType<IdDespesaRecorrente>()
            .ToHashSet();

        ILookup<bool, DespesaRecorrente> recorrentesPorTerDespesa = recorrentes
            .Where(recorrente => recorrente.EstaVigenteEm(mesReferencia))
            .ToLookup(recorrente => idsRecorrentesComDespesa.Contains(recorrente.Id));
        ILookup<bool, DespesaRecorrente> semDespesaPorFaturaImportada = recorrentesPorTerDespesa[false]
            .ToLookup(recorrente => TemFaturaImportada(recorrente, cartoesDoUsuario, importacoesFaturaMes, mesReferencia));

        Result<Despesa>[] resultados = semDespesaPorFaturaImportada[false]
            .Select(recorrente => Gerar(recorrente, cartoesDoUsuario, mesReferencia))
            .ToArray();

        return resultados
            .Combine()
            .Map(geradas => LigarCompras(
                jaComDespesa: recorrentesPorTerDespesa[true].ToArray(),
                geradas.ToArray(),
                semDespesaPorFaturaImportada[true].ToArray(),
                cartoesDoUsuario,
                despesasDoMes,
                mesReferencia));
    }

    /// <summary>
    /// Liga as compras às recorrentes cuja fatura já foi importada e separa as que ficaram sem despesa. Vem depois de gerar,
    /// para a geração que falha não deixar nenhuma despesa ligada.
    /// </summary>
    private static GeracaoDespesasDoMes LigarCompras(
        DespesaRecorrente[] jaComDespesa,
        Despesa[] geradas,
        DespesaRecorrente[] comFaturaImportada,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<Despesa> despesasDoMes,
        MesReferencia mesReferencia)
    {
        DespesaAdiada[] adiadasDoMes = despesasDoMes.OfType<DespesaAdiada>().ToArray();
        IReadOnlyList<DespesaAdiada> ligadas = LigacaoRecorrenteService.Ligar(comFaturaImportada, cartoesDoUsuario, adiadasDoMes, mesReferencia);

        DespesaRecorrente[] naoLigadas = comFaturaImportada
            .ExceptBy(ligadas.Select(despesa => despesa.IdDespesaRecorrente), recorrente => recorrente.Id)
            .ToArray();
        IReadOnlyList<DespesaRecorrente> aConfirmar = LigacaoRecorrenteService.ListarAConfirmar(naoLigadas, cartoesDoUsuario, adiadasDoMes, mesReferencia);

        return new GeracaoDespesasDoMes(geradas, ligadas, aConfirmar, SemCompra: naoLigadas.Except(aConfirmar).ToArray(), jaComDespesa);
    }

    /// <summary>
    /// Verdadeiro quando a recorrente é no crédito e a fatura do cartão dela que vence no mês já foi importada, por qualquer
    /// final: sem despesa no mês, ela não ganha uma na geração. Lê a recorrente, os cartões e as importações, por isso mora aqui.
    /// </summary>
    /// <exception cref="ArgumentException">Quando o cartão da recorrente no crédito não está na lista.</exception>
    public static bool TemFaturaImportada(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesDoUsuario,
        IEnumerable<ImportacaoFatura> importacoesFaturaMes,
        MesReferencia mesReferencia)
    {
        if (recorrente.IdCartao is not IdCartao idCartao)
            return false;

        Cartao cartao = ObterCartaoRecorrente(idCartao, cartoesDoUsuario);
        return FaturaCartao.DoCartao(cartao.Id, cartoesDoUsuario, mesReferencia).FoiImportadaNoMes(importacoesFaturaMes);
    }

    private static Result<Despesa> Gerar(
        DespesaRecorrente recorrente,
        CartoesUsuario cartoesDoUsuario,
        MesReferencia mesReferencia)
    {
        if (recorrente.IdCartao is not IdCartao idCartao)
            return GerarComPagamentoImediato(recorrente, mesReferencia);

        return GerarComPagamentoAdiado(recorrente, ObterCartaoRecorrente(idCartao, cartoesDoUsuario), mesReferencia);
    }

    private static Cartao ObterCartaoRecorrente(IdCartao idCartao, CartoesUsuario cartoesDoUsuario)
    {
        return cartoesDoUsuario.Obter(idCartao)
            .GetValueOrThrow(new ArgumentException("O cartão de uma despesa recorrente não está na lista.", nameof(cartoesDoUsuario)));
    }

    /// <summary>
    /// A despesa do mês de uma recorrente paga sem cartão, ainda pendente: a data e o pagamento projetado ficam no
    /// próprio mês.
    /// </summary>
    /// <remarks>
    /// Lê só a recorrente, mas fica no serviço: movê-lo faria a recorrente criar um agregado de outro tipo, e o par
    /// <see cref="GerarComPagamentoAdiado"/> precisa ficar aqui porque lê também o cartão.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando a despesa recorrente é no crédito.</exception>
    public static Result<Despesa> GerarComPagamentoImediato(DespesaRecorrente despesaRecorrente, MesReferencia mesReferencia)
    {
        if (despesaRecorrente.FormaPagamento == FormaPagamento.Credito)
            throw new ArgumentException("A despesa recorrente no crédito precisa do cartão.", nameof(despesaRecorrente));

        DateOnly dataOcorrencia = mesReferencia.NoDia(despesaRecorrente.DiaOcorrencia);
        return DespesaSimples
            .Prever(
                despesaRecorrente.IdUsuario,
                despesaRecorrente.IdBeneficiario,
                despesaRecorrente.Descricao,
                despesaRecorrente.IdCategoria,
                dataOcorrencia,
                despesaRecorrente.FormaPagamento,
                despesaRecorrente.Valor,
                despesaRecorrente.Id)
            .Map(despesa => despesa as Despesa);
    }

    /// <summary>
    /// A despesa do mês de uma recorrente no crédito: o pagamento fica no vencimento do cartão no mês de referência, e
    /// a data, no mês da compra que cai na fatura desse vencimento, de zero a dois meses antes.
    /// </summary>
    /// <param name="cartao">
    /// O cartão da despesa recorrente. A posse foi conferida na criação da recorrente: outro cartão é erro de
    /// quem chama.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Quando a despesa recorrente não é no crédito ou o cartão não é o dela.
    /// </exception>
    public static Result<Despesa> GerarComPagamentoAdiado(
        DespesaRecorrente despesaRecorrente,
        Cartao cartao,
        MesReferencia mesReferencia)
    {
        if (despesaRecorrente.FormaPagamento != FormaPagamento.Credito)
            throw new ArgumentException("Só a despesa recorrente no crédito tem cartão.", nameof(despesaRecorrente));

        if (cartao.Id != despesaRecorrente.IdCartao)
            throw new ArgumentException("O cartão não é o da despesa recorrente.", nameof(cartao));

        DateOnly dataOcorrencia = cartao.DataOcorrenciaQueVenceEm(mesReferencia, despesaRecorrente.DiaOcorrencia);

        return DespesaAdiada
            .Criar(
                despesaRecorrente.IdUsuario,
                despesaRecorrente.IdBeneficiario,
                despesaRecorrente.Descricao,
                despesaRecorrente.IdCategoria,
                dataOcorrencia,
                despesaRecorrente.Valor,
                cartao.Id,
                cartao.ObterVencimentoNoMes(mesReferencia),
                despesaRecorrente.Id);
    }
}
