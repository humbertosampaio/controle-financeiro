using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Leva o ciclo atual do cartão às despesas dele que nenhuma fatura importada trouxe: as parcelas pendentes e sem cobrança
/// passam a vencer no dia novo, cada uma no próprio mês. Os meses em que vence uma fatura importada de qualquer final da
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
    /// Quando um item das listas é de outro usuário ou o cartão não está entre os cartões do usuário: é bug de quem chama.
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
        DiaVencimentoCartao diaVencimento = cartao.CicloFatura.DiaVencimento;

        int quantidadeParceladas = parceladas
            .Where(despesa => despesa.IdCartao == cartao.Id)
            .Count(despesa => despesa.ReprojetarVencimento(diaVencimento, mesesFaturaImportada));

        return new ReprojecaoDespesasCartao(quantidadeParceladas, Adiadas: 0);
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
            .Where(fatura => importacoesFaturas.Any(importacao => importacao.VencimentoImportado(fatura).HasValue))
            .Select(fatura => fatura.Vencimento.Mes)
            .ToHashSet();
    }
}
