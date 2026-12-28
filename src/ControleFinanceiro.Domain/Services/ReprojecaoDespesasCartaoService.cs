using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Leva o ciclo atual do cartão às despesas dele que nenhuma fatura importada trouxe: as parcelas pendentes e sem cobrança
/// passam a vencer no dia novo, cada uma no próprio mês, e as despesas adiadas que as recorrentes no crédito geraram, ainda
/// sem cobrança, ganham o vencimento e a ocorrência do ciclo novo. Os meses em que vence uma fatura importada de qualquer final da
/// mesma fatura ficam como estão, porque o vencimento deles é o da fatura. O mês de referência nunca muda. A idempotência
/// vem do estado: a segunda chamada com o mesmo ciclo não muda nada.
/// </summary>
public static class ReprojecaoDespesasCartaoService
{
    /// <param name="idCartao">O cartão cujo ciclo as despesas passam a seguir.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="importacoesFaturas">Todas as importações de fatura do usuário, e só as dele.</param>
    /// <param name="parceladas">Todas as despesas parceladas do usuário, e só as dele.</param>
    /// <param name="adiadas">Todas as despesas adiadas do usuário, e só as dele.</param>
    /// <param name="recorrentes">Todas as despesas recorrentes do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">
    /// Quando um item das listas é de outro usuário, o cartão não está entre os cartões do usuário ou a recorrente de uma
    /// despesa adiada do cartão não está entre as recorrentes: é bug de quem chama.
    /// </exception>
    public static ReprojecaoDespesasCartao Reprojetar(
        IdUsuario idUsuario,
        IdCartao idCartao,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas,
        IReadOnlyCollection<DespesaParcelada> parceladas,
        IReadOnlyCollection<DespesaAdiada> adiadas,
        IReadOnlyCollection<DespesaRecorrente> recorrentes)
    {
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        importacoesFaturas.ConferirDono(idUsuario, nameof(importacoesFaturas));
        parceladas.ConferirDono(idUsuario, nameof(parceladas));
        adiadas.ConferirDono(idUsuario, nameof(adiadas));
        recorrentes.ConferirDono(idUsuario, nameof(recorrentes));

        Cartao cartao = cartoesUsuario
            .Obter(idCartao)
            .GetValueOrThrow(new ArgumentException("O cartão não está na lista.", nameof(cartoesUsuario)));

        HashSet<MesReferencia> mesesFaturaImportada = ObterMesesFaturaImportada(cartao, cartoesUsuario, importacoesFaturas);
        CicloFatura ciclo = cartao.CicloFatura;

        List<DespesaParcelada> parceladasReprojetadas = [];
        foreach (DespesaParcelada parcelada in parceladas.Where(despesa => despesa.IdCartao == cartao.Id))
        {
            if (parcelada.ReprojetarVencimento(ciclo.DiaVencimento, mesesFaturaImportada))
                parceladasReprojetadas.Add(parcelada);
        }

        List<DespesaAdiada> adiadasReprojetadas = [];
        foreach (DespesaAdiada adiada in adiadas.Where(despesa => despesa.EhPrevisaoRecorrenteNo(cartao.Id)))
        {
            if (adiada.ReprojetarPrevisao(ciclo, ObterRecorrente(adiada, recorrentes).DiaOcorrencia, mesesFaturaImportada))
                adiadasReprojetadas.Add(adiada);
        }

        return new ReprojecaoDespesasCartao(parceladasReprojetadas, adiadasReprojetadas);
    }

    /// <summary>
    /// Os meses em que vence uma fatura importada de algum final da mesma fatura do cartão. Lê o cartão e as importações,
    /// dois agregados, por isso mora aqui.
    /// </summary>
    private static HashSet<MesReferencia> ObterMesesFaturaImportada(
        Cartao cartao,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFaturas)
    {
        return importacoesFaturas
            .Select(importacao => importacao.MesVencimento)
            .Distinct()
            .Select(mes => FaturaCartao.DoCartao(cartao.Id, cartoesUsuario, mes))
            .Where(fatura => fatura.FoiImportadaNoMes(importacoesFaturas))
            .Select(fatura => fatura.Vencimento.Mes)
            .ToHashSet();
    }

    /// <summary>A recorrente que gerou a despesa adiada. Lê a despesa e as recorrentes, dois agregados, por isso mora aqui.</summary>
    private static DespesaRecorrente ObterRecorrente(DespesaAdiada adiada, IReadOnlyCollection<DespesaRecorrente> recorrentes)
    {
        return recorrentes
            .TryFirst(recorrente => recorrente.Id == adiada.IdDespesaRecorrente)
            .GetValueOrThrow(new ArgumentException("A recorrente da despesa adiada não está na lista.", nameof(recorrentes)));
    }
}
