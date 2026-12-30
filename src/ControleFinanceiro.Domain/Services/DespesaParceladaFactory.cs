using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ChaveLinha = (ControleFinanceiro.Domain.Despesas.ChaveCompraParcelada Chave, ControleFinanceiro.Domain.Transacoes.CompraParceladaCartao Linha);
using CompraBeneficiario = (ControleFinanceiro.Domain.Beneficiarios.IdBeneficiario IdBeneficiario, ControleFinanceiro.Domain.Transacoes.ICompraCartao Compra);

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria as despesas parceladas que as compras de uma fatura revelam e que o usuário ainda não tem. Só cria, nunca altera
/// uma despesa existente. A mesma compra é reconhecida pela <see cref="ChaveCompraParcelada"/>, que leva o beneficiário
/// do alias, e não o texto: a compra cujo texto muda entre faturas continua a mesma. Compras gêmeas, com a mesma chave e o
/// mesmo número na mesma fatura, viram uma despesa cada, e a que falta é escolhida pelo
/// <see cref="ComprasSemDespesaService"/>.
/// </summary>
public static class DespesaParceladaFactory
{
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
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
        CategoriasUsuario categoriasUsuario,
        Cartao cartao,
        FaturaOpenFinance fatura,
        IReadOnlyCollection<DespesaParcelada> parceladasDoUsuario)
    {
        cartao.ConferirDono(idUsuario, nameof(cartao));

        if (fatura.Banco != cartao.Banco)
            throw new ArgumentException("A fatura é de outro banco.", nameof(fatura));

        if (!fatura.Sufixos.Contains(cartao.Sufixo))
            throw new ArgumentException("A fatura não traz o final do cartão.", nameof(fatura));

        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));
        categoriasUsuario.ConferirDono(idUsuario, nameof(categoriasUsuario));
        parceladasDoUsuario.ConferirDono(idUsuario, nameof(parceladasDoUsuario));

        IEnumerable<CompraBeneficiario> compras = fatura
            .LancamentosCartao(cartao.Sufixo)
            .Select(l => AliasesResolvidosService
                .IdBeneficiarioDo(l.AliasTextoBeneficiario, beneficiariosDoUsuario)
                .Map(idBeneficiario => (idBeneficiario, (ICompraCartao)l)))
            .Choose();

        return Criar(idUsuario, categoriasUsuario, cartao, fatura.Vencimento, parceladasDoUsuario, compras);
    }

    /// <summary>
    /// Cria as parceladas que a importação teria criado se os aliases do <paramref name="beneficiario"/> já existissem. As
    /// compras de todos os aliases entram na conta, e não só as do alias novo, porque a despesa existente também pode ser de
    /// qualquer um deles. As faturas são percorridas da que vence primeiro à mais nova, e a despesa criada numa conta como
    /// existente nas seguintes: cada compra nasce da fatura mais antiga em que aparece, e as parcelas das outras ficam para a
    /// conciliação.
    /// </summary>
    /// <param name="cartoes">Todos os cartões do usuário, entre eles o de cada importação.</param>
    /// <param name="parceladas">Todas as despesas parceladas do usuário, e só as dele.</param>
    /// <param name="importacoesFatura">As importações de fatura do usuário, entre elas a de cada compra.</param>
    /// <param name="transacoesParceladas">
    /// Todas as transações com parcela do usuário, e só as dele; as de outro beneficiário são ignoradas.
    /// </param>
    /// <returns>As despesas que faltam, uma por compra que ainda não tem, e uma por compra gêmea.</returns>
    /// <exception cref="ArgumentException">
    /// Quando o beneficiário ou um item das listas é de outro usuário, ou quando a importação de uma compra ou o cartão de
    /// uma importação não está na lista.
    /// </exception>
    public static IReadOnlyList<DespesaParcelada> CriarDoBeneficiario(
        IdUsuario idUsuario,
        Beneficiario beneficiario,
        CategoriasUsuario categorias,
        CartoesUsuario cartoes,
        IReadOnlyCollection<DespesaParcelada> parceladas,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura,
        IReadOnlyCollection<TransacaoCartao> transacoesParceladas)
    {
        categorias.ConferirDono(idUsuario, nameof(categorias));
        cartoes.ConferirDono(idUsuario, nameof(cartoes));
        parceladas.ConferirDono(idUsuario, nameof(parceladas));
        transacoesParceladas.ConferirDono(idUsuario, nameof(transacoesParceladas));
        TransacaoCartao[] compras = ComprasBeneficiarioService.ObterConferidas(idUsuario, beneficiario, importacoesFatura, transacoesParceladas);

        List<DespesaParcelada> existentes = parceladas.ToList();
        List<DespesaParcelada> criadas = [];
        foreach (ImportacaoFatura importacao in importacoesFatura.OrderBy(i => i.Vencimento))
        {
            CompraBeneficiario[] comprasImportacao = compras
                .Where(t => t.IdImportacao == importacao.Id)
                .Select(t => (beneficiario.Id, (ICompraCartao)t))
                .ToArray();
            if (comprasImportacao.Length == 0)
                continue;

            Cartao cartao = cartoes.Obter(importacao.IdCartao)
                .GetValueOrThrow(new ArgumentException("O cartão de uma importação não está na lista.", nameof(cartoes)));

            IReadOnlyList<DespesaParcelada> novas =
                Criar(idUsuario, categorias, cartao, importacao.Vencimento, existentes, comprasImportacao);
            existentes.AddRange(novas);
            criadas.AddRange(novas);
        }

        return criadas;
    }

    /// <summary>
    /// As despesas que ainda faltam das compras parceladas de uma fatura do cartão, cada uma com o beneficiário já conhecido.
    /// </summary>
    /// <param name="vencimento">O vencimento da fatura que trouxe as compras: a parcela informada vence nele.</param>
    /// <param name="compras">As compras da fatura; a sem parcela é ignorada.</param>
    private static DespesaParcelada[] Criar(
        IdUsuario idUsuario,
        CategoriasUsuario categoriasUsuario,
        Cartao cartao,
        VencimentoFatura vencimento,
        IReadOnlyCollection<DespesaParcelada> parceladasDoUsuario,
        IEnumerable<CompraBeneficiario> compras)
    {
        return compras
            .Select(c => ObterChaveCompra(cartao, c))
            .Choose()
            .GroupBy(c => c.Chave, c => c.Linha)
            .SelectMany(compra => ComprasSemDespesaService.Listar(compra, compra.Key, parceladasDoUsuario)
                .Select(linha => Criar(idUsuario, compra.Key.IdBeneficiario, categoriasUsuario, cartao, vencimento, linha)))
            .ToArray();
    }

    /// <returns>Vazio quando a compra não tem parcela.</returns>
    private static Maybe<ChaveLinha> ObterChaveCompra(Cartao cartao, CompraBeneficiario compra)
    {
        return compra.Compra
            .ComoParcelada()
            .Map(parcelada => (ChaveCompraParcelada.DaCompra(cartao.Id, parcelada, compra.IdBeneficiario), parcelada));
    }

    private static DespesaParcelada Criar(
        IdUsuario idUsuario,
        IdBeneficiario idBeneficiario,
        CategoriasUsuario categoriasUsuario,
        Cartao cartao,
        VencimentoFatura vencimento,
        CompraParceladaCartao parcelada)
    {
        ICompraCartao compra = parcelada.Compra;

        return DespesaParcelada.Criar(
            idUsuario,
            idBeneficiario,
            compra.Descricao,
            categoriasUsuario.ObterDoAlias(compra.AliasCategoriaBanco).GetValueOrDefault()?.Id,
            compra.Data,
            compra.ValorAbsoluto,
            cartao.Id,
            vencimento,
            cartao.CicloFatura.DiaVencimento,
            parcelada.Parcela);
    }
}
