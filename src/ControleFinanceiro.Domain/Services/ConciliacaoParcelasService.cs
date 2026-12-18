using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using static ControleFinanceiro.Domain.Services.EmparelhamentoParcelasService;
using ParcelaTransacao = (ControleFinanceiro.Domain.Despesas.ParcelaDaCompra Parcela, ControleFinanceiro.Domain.Transacoes.TransacaoCartao Transacao);

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Liga cada saída parcelada sem vínculo à parcela de mesmo número da mesma compra, reconhecida pela
/// <see cref="ChaveCompraParcelada"/>, que passa a ser a cobrança da parcela. A saída cujo texto ainda não é alias de
/// nenhum beneficiário espera o alias. Só vincula: não cria despesa, não altera transação e não toca nas cobranças
/// existentes. A idempotência vem do estado, porque só entram transação livre e parcela sem cobrança.
/// </summary>
public static class ConciliacaoParcelasService
{
    /// <param name="beneficiarios">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="parceladas">Todas as despesas parceladas do usuário, e só as dele.</param>
    /// <param name="transacoesParceladas">Todas as transações com parcela do usuário, e só as dele.</param>
    /// <exception cref="ArgumentException">Quando um item das listas é de outro usuário.</exception>
    /// <exception cref="InvalidOperationException">Quando o vínculo falha depois do agrupamento: é bug.</exception>
    public static ConciliacaoParcelas Conciliar(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiarios,
        IReadOnlyCollection<DespesaParcelada> parceladas,
        IReadOnlyCollection<TransacaoCartao> transacoesParceladas)
    {
        beneficiarios.ConferirDono(idUsuario, nameof(beneficiarios));
        parceladas.ConferirDono(idUsuario, nameof(parceladas));
        transacoesParceladas.ConferirDono(idUsuario, nameof(transacoesParceladas));

        // Transação com parcela só cobra parcela, então as parceladas bastam para saber quais já têm vínculo.
        HashSet<IdTransacao> jaVinculadas = parceladas.SelectMany(d => d.TransacoesCobranca).ToHashSet();

        TransacaoCartao[] candidatas = transacoesParceladas
            .Where(t => t.EhParcelaPaga && !jaVinculadas.Contains(t.Id))
            .ToArray();

        Vinculo[] vinculos = candidatas
            .Select(t => ObterParcelaDaCompra(beneficiarios, t))
            .Choose()
            .GroupBy(c => c.Parcela, c => c.Transacao)
            .SelectMany(grupo => Emparelhar(grupo, VagasDe(parceladas, grupo.Key)))
            .ToArray();

        foreach (Vinculo vinculo in vinculos)
            Vincular(vinculo);

        return new ConciliacaoParcelas(vinculos.Length, candidatas.Length - vinculos.Length);
    }

    /// <returns>Vazio quando o texto da transação ainda não é alias de nenhum beneficiário.</returns>
    private static Maybe<ParcelaTransacao> ObterParcelaDaCompra(
        IReadOnlyCollection<Beneficiario> beneficiarios,
        TransacaoCartao transacao)
    {
        return AliasesResolvidosService
            .IdBeneficiarioDo(transacao.AliasTextoBeneficiario, beneficiarios)
            .Map(idBeneficiario => (ParcelaDaCompra.DaTransacao(transacao, idBeneficiario), transacao));
    }

    /// <summary>
    /// A parcela que nasceu paga também é vaga: recebe a cobrança, que liga a compra a ela, e o valor vigente continua o
    /// efetivo.
    /// </summary>
    private static IEnumerable<Vaga> VagasDe(IEnumerable<DespesaParcelada> parceladas, ParcelaDaCompra parcela)
    {
        return parceladas
            .Where(d => d.EhDaCompra(parcela.Chave))
            .Select(d => new Vaga(d, d.ParcelaNumero(parcela.Numero)))
            .Where(vaga => !vaga.Parcela.TemCobranca);
    }

    private static void Vincular(Vinculo vinculo)
    {
        UnitResult<Erro> result = VinculoTransacaoService.VincularParcelada(vinculo.Transacao, vinculo.Despesa);

        // O agrupamento já garante o usuário, a saída e a transação livre, que o Vincular conferiria antes do VincularParcelada. A mensagem leva só o código, sem dado da transação.
        if (result.IsFailure)
            throw new InvalidOperationException($"Vínculo recusado na conciliação das parcelas: {result.Error.Codigo}");
    }
}
