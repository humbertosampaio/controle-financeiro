using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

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
            .ToLookup(recorrente => LigacaoRecorrenteService.TemFaturaImportada(recorrente, cartoesDoUsuario, importacoesFaturaMes, mesReferencia));

        Despesa[] geradas = semDespesaPorFaturaImportada[false]
            .Select(recorrente => ProjecaoDespesasRecorrentesService.Projetar(recorrente, cartoesDoUsuario, mesReferencia))
            .ToArray();

        return LigarCompras(
            jaComDespesa: recorrentesPorTerDespesa[true].ToArray(),
            geradas,
            semDespesaPorFaturaImportada[true].ToArray(),
            cartoesDoUsuario,
            despesasDoMes,
            mesReferencia);
    }

    /// <summary>
    /// Liga as compras às recorrentes cuja fatura já foi importada e separa as que ficaram sem despesa. Vem depois de gerar,
    /// para a exceção da geração não deixar nenhuma despesa ligada.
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
        DespesaRecorrente[] aConfirmar = naoLigadas
            .Where(recorrente => LigacaoRecorrenteService.PossuiCompraCandidata(recorrente, cartoesDoUsuario, adiadasDoMes, mesReferencia))
            .ToArray();

        return new GeracaoDespesasDoMes(geradas, ligadas, aConfirmar, SemCompra: naoLigadas.Except(aConfirmar).ToArray(), jaComDespesa);
    }
}
