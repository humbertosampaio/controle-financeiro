using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ChaveLinha = (ControleFinanceiro.Domain.Despesas.ChaveCompraParcelada Chave, ControleFinanceiro.Domain.Transacoes.ICompraCartao Linha);

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria as despesas parceladas que as compras de uma fatura revelam e que o usuário ainda não tem. Só cria, nunca altera
/// uma despesa existente. A mesma compra é reconhecida pela <see cref="ChaveCompraParcelada"/>, que leva o beneficiário
/// do alias, e não o texto: a compra cujo texto muda entre faturas continua a mesma. Compras gêmeas, com a mesma chave e o
/// mesmo número na mesma fatura, viram uma despesa cada.
/// </summary>
public static class DespesaParceladaFactory
{
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="categoriasDoUsuario">Todas as categorias do usuário, e só as dele.</param>
    /// <param name="fatura">
    /// A fatura importada, de onde saem os lançamentos do cartão, na ordem dela, e o vencimento em que a parcela informada
    /// vence: os dois vêm da mesma fatura.
    /// </param>
    /// <param name="parceladasDoUsuario">Todas as despesas parceladas do usuário, e só as dele.</param>
    /// <returns>
    /// As despesas que faltam, na ordem em que as compras aparecem na fatura. A compra cujo texto ainda não é alias de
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

        return Criar(
            idUsuario,
            beneficiariosDoUsuario,
            categoriasDoUsuario,
            cartao,
            fatura.Vencimento,
            parceladasDoUsuario,
            fatura.LancamentosCartao(cartao.Sufixo));
    }

    /// <summary>
    /// Cria as parceladas que a importação teria criado se o <paramref name="alias"/> já fosse do
    /// <paramref name="beneficiario"/>. As faturas são percorridas da que vence primeiro à mais nova, e a despesa criada numa
    /// conta como existente nas seguintes: cada compra nasce da fatura mais antiga em que aparece, e as parcelas das outras
    /// ficam para a conciliação.
    /// </summary>
    /// <param name="categoriasDoUsuario">Todas as categorias do usuário, e só as dele.</param>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, entre eles o de cada importação.</param>
    /// <param name="parceladasDoUsuario">Todas as despesas parceladas do usuário, e só as dele.</param>
    /// <param name="importacoesFatura">As importações de fatura do usuário, entre elas a de cada compra.</param>
    /// <param name="saidasAlias">As saídas do cartão com o texto do alias; as de outro texto são ignoradas.</param>
    /// <returns>As despesas que faltam, uma por compra que ainda não tem, e uma por compra gêmea.</returns>
    /// <exception cref="ArgumentException">
    /// Quando o beneficiário ou um item das listas é de outro usuário, quando o beneficiário não tem o alias, ou quando a
    /// importação de uma compra ou o cartão de uma importação não está na lista.
    /// </exception>
    public static IReadOnlyList<DespesaParcelada> CriarDoAlias(
        IdUsuario idUsuario,
        Beneficiario beneficiario,
        Alias alias,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        IReadOnlyCollection<Cartao> cartoesDoUsuario,
        IReadOnlyCollection<DespesaParcelada> parceladasDoUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura,
        IEnumerable<TransacaoCartao> saidasAlias)
    {
        categoriasDoUsuario.ConferirDono(idUsuario, nameof(categoriasDoUsuario));
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        parceladasDoUsuario.ConferirDono(idUsuario, nameof(parceladasDoUsuario));
        TransacaoCartao[] compras = ComprasAliasService.ObterConferidas(idUsuario, beneficiario, alias, importacoesFatura, saidasAlias);

        List<DespesaParcelada> existentes = parceladasDoUsuario.ToList();
        List<DespesaParcelada> criadas = [];
        foreach (ImportacaoFatura importacao in importacoesFatura.OrderBy(i => i.Vencimento))
        {
            TransacaoCartao[] comprasImportacao = compras.Where(t => t.IdImportacao == importacao.Id).ToArray();
            if (comprasImportacao.Length == 0)
                continue;

            Cartao cartao = cartoesDoUsuario.FirstOrDefault(c => c.Id == importacao.IdCartao)
                ?? throw new ArgumentException("O cartão de uma importação não está na lista.", nameof(cartoesDoUsuario));

            IReadOnlyList<DespesaParcelada> novas =
                Criar(idUsuario, [beneficiario], categoriasDoUsuario, cartao, importacao.Vencimento, existentes, comprasImportacao);
            existentes.AddRange(novas);
            criadas.AddRange(novas);
        }

        return criadas;
    }

    /// <summary>As despesas das compras parceladas de uma fatura do cartão que ainda faltam.</summary>
    /// <param name="vencimento">O vencimento da fatura que trouxe as compras: a parcela informada vence nele.</param>
    private static DespesaParcelada[] Criar(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        Cartao cartao,
        VencimentoFatura vencimento,
        IReadOnlyCollection<DespesaParcelada> parceladasDoUsuario,
        IEnumerable<ICompraCartao> compras)
    {
        return compras
            .Where(c => c.GeraDespesaParcelada)
            .Select(c => ObterChaveCompra(beneficiariosDoUsuario, cartao, c))
            .Choose()
            .GroupBy(c => c.Chave, c => c.Linha)
            .SelectMany(compra => LinhasSemDespesa(compra, compra.Key, parceladasDoUsuario)
                .Select(linha => Criar(idUsuario, compra.Key.IdBeneficiario, categoriasDoUsuario, cartao, vencimento, linha)))
            .ToArray();
    }

    /// <returns>Vazio quando o texto da compra ainda não é alias de nenhum beneficiário: ela espera o alias.</returns>
    private static Maybe<ChaveLinha> ObterChaveCompra(
        IReadOnlyCollection<Beneficiario> beneficiarios,
        Cartao cartao,
        ICompraCartao compra)
    {
        return AliasesResolvidosService
            .IdBeneficiarioDo(compra.AliasTextoBeneficiario, beneficiarios)
            .Map(idBeneficiario => (ChaveCompraParcelada.DaCompra(cartao.Id, compra, idBeneficiario), compra));
    }

    /// <summary>
    /// As linhas do número que mais aparece na compra, descontadas as que já têm despesa. No empate fica o menor número,
    /// porque ele só marca como pagas as parcelas que certamente vieram antes.
    /// </summary>
    private static IEnumerable<ICompraCartao> LinhasSemDespesa(
        IEnumerable<ICompraCartao> compra,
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

    private static DespesaParcelada Criar(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        Cartao cartao,
        VencimentoFatura vencimento,
        ICompraCartao compra)
    {
        return DespesaParcelada.Criar(
            idUsuario,
            idBeneficiario,
            compra.Descricao,
            AliasesResolvidosService.IdCategoriaDo(compra.AliasCategoriaBanco, categoriasDoUsuario),
            compra.Data,
            compra.ValorAbsoluto,
            cartao.Id,
            vencimento,
            cartao.CicloFatura.DiaVencimento,
            compra.Parcela!);
    }
}
