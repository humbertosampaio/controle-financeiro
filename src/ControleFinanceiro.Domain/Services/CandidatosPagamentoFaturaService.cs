using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.PagamentosFatura;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Aponta as saídas da conta que provavelmente pagaram uma fatura, sem gravar nada: a fatura ainda sem pagamento, com
/// importação no mês e total positivo (<see cref="FaturaCartaoAberta"/>), e a saída livre, com o valor exatamente igual ao total
/// e a data na janela do <see cref="VencimentoFatura.AceitaPagamentoEm"/>. Só vira candidato o par único nos dois
/// sentidos: uma saída só para a fatura e uma fatura só para a saída, inclusive entre as faturas dos meses vizinhos, cujas
/// janelas cruzam as dos meses pedidos (<see cref="MesesConferidos"/>). O empate e a ausência ficam para o pagamento manual.
/// Nada é alterado.
/// </summary>
public static class CandidatosPagamentoFaturaService
{
    /// <summary>
    /// Os meses de vencimento cujas faturas competem pelas saídas que podem pagar as dos <paramref name="mesesVencimento"/>,
    /// pelo <see cref="VencimentoFatura.MesesVencimentoFaturasConcorrentes"/> de cada mês, em ordem e sem repetir.
    /// Quem chama carrega as listas desses meses, e não só dos pedidos, para o empate entre meses vizinhos valer em
    /// qualquer porta de entrada.
    /// </summary>
    public static IReadOnlyList<MesReferencia> MesesConferidos(IReadOnlyCollection<MesReferencia> mesesVencimento)
    {
        return mesesVencimento
            .SelectMany(VencimentoFatura.MesesVencimentoFaturasConcorrentes)
            .Distinct()
            .Order()
            .ToList();
    }

    /// <param name="mesesVencimento">Os meses de vencimento das faturas cujos candidatos se quer.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="importacoesFaturas">
    /// As importações de fatura com vencimento nos <see cref="MesesConferidos"/>, de onde sai o vencimento real.
    /// </param>
    /// <param name="transacoesFaturas">As transações das faturas dos <see cref="MesesConferidos"/>, que compõem os totais.</param>
    /// <param name="saidasConta">As transações da conta que podem pagar as faturas; as entradas são ignoradas.</param>
    /// <param name="despesasMeses">As despesas com pagamento nos <see cref="MesesConferidos"/>, para saber que fatura já foi paga.</param>
    /// <param name="despesasPagasSaidas">As despesas que alguma das saídas já pagou, inteiras ou por uma das parcelas.</param>
    /// <param name="pagamentosFaturas">Todos os pagamentos de fatura do usuário.</param>
    /// <param name="transferenciasProprias">Todas as transferências próprias do usuário, vigentes e desfeitas.</param>
    /// <param name="empresasUsuario">Todas as empresas do usuário.</param>
    /// <returns>Os candidatos das faturas dos meses pedidos, um por fatura e por saída, na ordem dos meses e das faturas.</returns>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário: é bug de quem chama.</exception>
    public static IReadOnlyList<CandidatoPagamentoFatura> Apontar(
        IdUsuario idUsuario,
        IReadOnlyCollection<MesReferencia> mesesVencimento,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas,
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas,
        IReadOnlyCollection<TransacaoConta> saidasConta,
        IReadOnlyCollection<Despesa> despesasMeses,
        IReadOnlyCollection<Despesa> despesasPagasSaidas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        importacoesFaturas.ConferirDono(idUsuario, nameof(importacoesFaturas));
        transacoesFaturas.ConferirDono(idUsuario, nameof(transacoesFaturas));
        saidasConta.ConferirDono(idUsuario, nameof(saidasConta));
        despesasMeses.ConferirDono(idUsuario, nameof(despesasMeses));
        despesasPagasSaidas.ConferirDono(idUsuario, nameof(despesasPagasSaidas));
        pagamentosFaturas.ConferirDono(idUsuario, nameof(pagamentosFaturas));
        transferenciasProprias.ConferirDono(idUsuario, nameof(transferenciasProprias));
        empresasUsuario.ConferirDono(idUsuario, nameof(empresasUsuario));

        FaturaCartaoAberta[] faturas = MesesConferidos(mesesVencimento)
            .SelectMany(mes => FaturaCartao.TodasVencendoEm(cartoesUsuario, mes))
            .Where(fatura => !EstaPaga(fatura, despesasMeses, pagamentosFaturas))
            .Select(fatura => Abrir(fatura, importacoesFaturas, transacoesFaturas))
            .Choose()
            .ToArray();

        TransacaoConta[] saidasLivres = SaidasLivres(
            saidasConta,
            despesasPagasSaidas,
            pagamentosFaturas,
            transferenciasProprias,
            empresasUsuario);

        return Emparelhar(faturas, saidasLivres)
            .Where(candidato => mesesVencimento.Contains(candidato.FaturaCartaoAberta.Fatura.Vencimento.Mes))
            .ToList();
    }

    private static bool EstaPaga(
        FaturaCartao fatura,
        IReadOnlyCollection<Despesa> despesasMeses,
        PagamentosFaturas pagamentosFaturas)
    {
        return pagamentosFaturas.FaturaEstaPaga(fatura)
            || despesasMeses.OfType<IDespesaDoCartao>().Any(despesa => despesa.EstaPagaPelaFatura(fatura));
    }

    /// <summary>
    /// A fatura aberta, quando alguma importação a trouxe e o total é positivo. Todas as importações da fatura no mês têm
    /// o mesmo vencimento, pela <see cref="ImportacaoFactory.ConferirVencimentoFatura"/>, então qualquer uma serve.
    /// </summary>
    private static Maybe<FaturaCartaoAberta> Abrir(
        FaturaCartao fatura,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas,
        IReadOnlyCollection<TransacaoCartao> transacoesFaturas)
    {
        return importacoesFaturas
            .Select(importacao => importacao.VencimentoImportado(fatura))
            .Choose()
            .TryFirst()
            .Bind(vencimento => FaturaCartaoAberta.Abrir(fatura, vencimento, transacoesFaturas));
    }

    /// <summary>
    /// As saídas da conta que ainda não pagaram nenhuma despesa nem fatura e podem pagar uma despesa, pela
    /// <see cref="ConferenciaSaidaService.PodePagarOuCobrarDespesa"/>.
    /// </summary>
    private static TransacaoConta[] SaidasLivres(
        IReadOnlyCollection<TransacaoConta> saidasConta,
        IReadOnlyCollection<Despesa> despesasPagasSaidas,
        PagamentosFaturas pagamentosFaturas,
        TransferenciasProprias transferenciasProprias,
        EmpresasUsuario empresasUsuario)
    {
        return saidasConta
            .Where(transacao => ConferenciaSaidaService.PodePagarOuCobrarDespesa(transacao, transferenciasProprias, empresasUsuario))
            .Where(saida => !pagamentosFaturas.UsaTransacao(saida.Id))
            .Where(saida => !despesasPagasSaidas.Any(despesa => despesa.UsaTransacao(saida.Id)))
            .DistinctBy(saida => saida.Id)
            .ToArray();
    }

    /// <summary>Os pares em que a fatura aceita só aquela saída e a saída só cabe naquela fatura.</summary>
    private static CandidatoPagamentoFatura[] Emparelhar(FaturaCartaoAberta[] faturas, TransacaoConta[] saidas)
    {
        IEnumerable<(FaturaCartaoAberta Fatura, TransacaoConta Saida)> paresPossiveis = faturas
            .SelectMany(fatura => saidas
                .Where(saida => fatura.AceitaPagamento(saida.ValorAbsoluto, saida.Data))
                .Select(saida => (Fatura: fatura, Saida: saida)));

        return new ParesUnicos<FaturaCartaoAberta, TransacaoConta>(paresPossiveis)
            .Select(((FaturaCartaoAberta Fatura, TransacaoConta Saida) par) => new CandidatoPagamentoFatura(par.Saida.Id, par.Fatura))
            .ToArray();
    }
}
