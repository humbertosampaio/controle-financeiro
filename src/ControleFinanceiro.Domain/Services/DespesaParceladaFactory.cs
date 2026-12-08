using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria as despesas parceladas que as compras de uma fatura revelam e que o usuário ainda não tem. Só cria, nunca altera
/// uma despesa existente. A mesma compra é reconhecida pela <see cref="ChaveCompraParcelada"/>. Compras gêmeas, com a
/// mesma chave e o mesmo número na mesma fatura, viram uma despesa cada.
/// </summary>
public static class DespesaParceladaFactory
{
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="categoriasDoUsuario">Todas as categorias do usuário, e só as dele.</param>
    /// <param name="fatura">
    /// A fatura do arquivo, de onde saem os lançamentos do cartão, na ordem dele, e o vencimento em que a parcela informada
    /// vence: os dois vêm da mesma fatura.
    /// </param>
    /// <param name="parceladasDoUsuario">Todas as despesas parceladas do usuário, e só as dele.</param>
    /// <returns>
    /// As despesas que faltam, na ordem em que as compras aparecem no arquivo. A compra cujo texto ainda não é alias de
    /// nenhum beneficiário fica sem despesa até o alias ser cadastrado.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Quando o cartão ou um item das listas é de outro usuário, ou quando a fatura é de outro banco ou não traz o final do
    /// cartão.
    /// </exception>
    public static IReadOnlyList<DespesaParcelada> CriarDaFatura(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        Cartao cartao,
        Fatura fatura,
        IReadOnlyCollection<DespesaParcelada> parceladasDoUsuario)
    {
        cartao.ConferirDono(idUsuario, nameof(cartao));

        if (fatura.Banco != cartao.Banco)
            throw new ArgumentException("A fatura é de outro banco.", nameof(fatura));

        if (!fatura.Sufixos.Contains(cartao.Sufixo))
            throw new ArgumentException("A fatura não traz o final do cartão.", nameof(fatura));

        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));
        categoriasDoUsuario.ConferirDono(idUsuario, nameof(categoriasDoUsuario));
        parceladasDoUsuario.ConferirDono(idUsuario, nameof(parceladasDoUsuario));

        return fatura
            .LancamentosCartao(cartao.Sufixo)
            .Where(l => l.EhCompraParcelada)
            .GroupBy(l => ChaveCompraParcelada.DoLancamento(cartao.Id, l))
            .SelectMany(compra => LinhasSemDespesa(compra, compra.Key, parceladasDoUsuario))
            .Select(lancamento => Criar(idUsuario, beneficiariosDoUsuario, categoriasDoUsuario, cartao, fatura.Vencimento, lancamento))
            .Choose()
            .ToArray();
    }

    /// <summary>
    /// As linhas do número que mais aparece na compra, descontadas as que já têm despesa. No empate fica o menor número,
    /// porque ele só marca como pagas as parcelas que certamente vieram antes.
    /// </summary>
    private static IEnumerable<LancamentoCartao> LinhasSemDespesa(
        IEnumerable<LancamentoCartao> compra,
        ChaveCompraParcelada chave,
        IReadOnlyCollection<DespesaParcelada> parceladasDoUsuario)
    {
        int existentes = parceladasDoUsuario.Count(d => d.EhDaCompra(chave));

        return compra
            .GroupBy(l => l.Parcela!.Numero)
            .OrderByDescending(numero => numero.Count())
            .ThenBy(numero => numero.Key)
            .First()
            .Skip(existentes);
    }

    /// <returns>Vazio quando o texto da compra ainda não é alias de nenhum beneficiário.</returns>
    private static Maybe<DespesaParcelada> Criar(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        Cartao cartao,
        VencimentoFatura vencimento,
        LancamentoCartao lancamento)
    {
        return AliasesResolvidos
            .IdBeneficiarioDo(beneficiariosDoUsuario, lancamento.AliasTextoBeneficiario!)
            .Map(idBeneficiario => DespesaParcelada.Criar(
                idUsuario,
                idBeneficiario,
                lancamento.Descricao,
                AliasesResolvidos.IdCategoriaDo(categoriasDoUsuario, lancamento.AliasCategoriaBanco),
                lancamento.Data,
                lancamento.ValorAbsoluto,
                cartao.Id,
                vencimento,
                cartao.DiaVencimento,
                lancamento.Parcela!));
    }
}
