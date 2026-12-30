using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CompraBeneficiario = (ControleFinanceiro.Domain.Beneficiarios.IdBeneficiario IdBeneficiario, ControleFinanceiro.Domain.Transacoes.TransacaoCartao Compra);

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria as despesas adiadas das compras à vista que uma fatura trouxe sem despesa prevista. Cada uma nasce cobrada pela
/// compra e pendente. Só cria, nunca altera uma despesa existente: a prevista continua sem cobrança, para ser vinculada
/// à compra depois. Cada adiada prevista, pela regra do <see cref="DespesaAdiada.EhPrevisaoDe"/>, cobre uma compra só,
/// e a compra seguinte do mesmo beneficiário na mesma fatura ganha despesa.
/// </summary>
public static class DespesaAdiadaFactory
{
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, entre eles o de cada compra.</param>
    /// <param name="adiadasDoUsuario">Todas as despesas adiadas do usuário, e só as dele.</param>
    /// <param name="vencimento">O vencimento da fatura importada: a adiada criada vence nele.</param>
    /// <param name="transacoesNovas">
    /// As transações que a importação acabou de gravar, de todos os cartões da fatura, na ordem dela: reimportar não cria
    /// a despesa de novo.
    /// </param>
    /// <returns>
    /// As despesas que faltam, na ordem em que as compras aparecem. A compra cujo texto ainda não é alias de nenhum
    /// beneficiário fica sem despesa até o alias ser cadastrado.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// Quando um item das listas é de outro usuário, ou quando uma transação é de outra fatura ou o cartão dela não está na
    /// lista.
    /// </exception>
    public static IReadOnlyList<DespesaAdiada> CriarDaFatura(
        IdUsuario idUsuario,
        IReadOnlyCollection<Beneficiario> beneficiariosDoUsuario,
        CategoriasUsuario categoriasUsuario,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
        VencimentoFatura vencimento,
        IReadOnlyList<TransacaoCartao> transacoesNovas)
    {
        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));
        categoriasUsuario.ConferirDono(idUsuario, nameof(categoriasUsuario));
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        adiadasDoUsuario.ConferirDono(idUsuario, nameof(adiadasDoUsuario));
        transacoesNovas.ConferirDono(idUsuario, nameof(transacoesNovas));

        MesReferencia mesVencimento = vencimento.Mes;
        if (transacoesNovas.Any(t => t.MesVencimentoFatura != mesVencimento))
            throw new ArgumentException("A lista traz uma transação de outra fatura.", nameof(transacoesNovas));

        CompraBeneficiario[] compras = transacoesNovas
            .Select(t => AliasesResolvidosService
                .IdBeneficiarioDo(t.AliasTextoBeneficiario, beneficiariosDoUsuario)
                .Map(idBeneficiario => (idBeneficiario, t)))
            .Choose()
            .ToArray();

        return CriarSemPrevisao(idUsuario, categoriasUsuario, cartoesDoUsuario, adiadasDoUsuario, vencimento, compras);
    }

    /// <summary>
    /// Cria as adiadas que a importação teria criado se o <paramref name="alias"/> já fosse do
    /// <paramref name="beneficiario"/>: as compras à vista do alias ainda sem cobrança, cada uma na fatura que a trouxe,
    /// com a previsão do beneficiário consumida como no <see cref="CriarDaFatura"/>.
    /// </summary>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, entre eles o de cada compra.</param>
    /// <param name="adiadasDoUsuario">Todas as despesas adiadas do usuário, e só as dele.</param>
    /// <param name="importacoesFatura">As importações de fatura do usuário, entre elas a de cada compra.</param>
    /// <param name="saidasAlias">As saídas do cartão com o texto do alias; as de outro texto são ignoradas.</param>
    /// <returns>As despesas que faltam, da fatura que vence primeiro à mais nova.</returns>
    /// <exception cref="ArgumentException">
    /// Quando o beneficiário ou um item das listas é de outro usuário, quando o beneficiário não tem o alias, ou quando a
    /// importação ou o cartão de uma compra não está na lista.
    /// </exception>
    public static IReadOnlyList<DespesaAdiada> CriarDoAlias(
        IdUsuario idUsuario,
        Beneficiario beneficiario,
        Alias alias,
        CategoriasUsuario categoriasUsuario,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura,
        IEnumerable<TransacaoCartao> saidasAlias)
    {
        categoriasUsuario.ConferirDono(idUsuario, nameof(categoriasUsuario));
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        adiadasDoUsuario.ConferirDono(idUsuario, nameof(adiadasDoUsuario));
        TransacaoCartao[] semCobranca = ComprasBeneficiarioService
            .ObterConferidas(idUsuario, beneficiario, alias, importacoesFatura, saidasAlias)
            .Where(t => !adiadasDoUsuario.Any(d => d.UsaTransacao(t.Id)))
            .ToArray();

        // Os cartões da mesma fatura são importados um a um, com o mesmo vencimento: a previsão vale para a fatura inteira.
        return importacoesFatura
            .GroupBy(i => i.Vencimento)
            .OrderBy(fatura => fatura.Key)
            .SelectMany(fatura => CriarSemPrevisao(
                idUsuario,
                categoriasUsuario,
                cartoesDoUsuario,
                adiadasDoUsuario,
                vencimento: fatura.Key,
                semCobranca.Where(t => fatura.Any(i => i.Id == t.IdImportacao)).Select(t => (beneficiario.Id, t))))
            .ToArray();
    }

    /// <summary>
    /// As adiadas das compras à vista de uma fatura, cada uma com o beneficiário já conhecido, que nenhuma adiada prevista
    /// cobre.
    /// </summary>
    /// <param name="vencimento">O vencimento da fatura que trouxe as compras: a adiada criada vence nele.</param>
    /// <param name="compras">As compras da fatura; a que não gera despesa adiada é ignorada.</param>
    private static List<DespesaAdiada> CriarSemPrevisao(
        IdUsuario idUsuario,
        CategoriasUsuario categoriasUsuario,
        CartoesUsuario cartoesDoUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
        VencimentoFatura vencimento,
        IEnumerable<CompraBeneficiario> compras)
    {
        MesReferencia mesVencimento = vencimento.Mes;
        List<DespesaAdiada> previsoesLivres = adiadasDoUsuario.ToList();
        List<DespesaAdiada> criadas = [];

        foreach ((IdBeneficiario idBeneficiario, TransacaoCartao compra) in compras.Where(c => c.Compra.GeraDespesaAdiada))
        {
            IdCartao idCartao = compra.IdCartao;
            FaturaCartao fatura = FaturaCartao.DoCartao(idCartao, cartoesDoUsuario, mesVencimento);

            DespesaAdiada? previsao = previsoesLivres.FirstOrDefault(d => d.EhPrevisaoDe(fatura, idBeneficiario));
            if (previsao is not null)
            {
                previsoesLivres.Remove(previsao);
                continue;
            }

            criadas.Add(Criar(idUsuario, categoriasUsuario, idCartao, idBeneficiario, vencimento, compra));
        }

        return criadas;
    }

    private static DespesaAdiada Criar(
        IdUsuario idUsuario,
        CategoriasUsuario categoriasUsuario,
        IdCartao idCartao,
        IdBeneficiario idBeneficiario,
        VencimentoFatura vencimento,
        TransacaoCartao compra)
    {
        return DespesaAdiada.CriarCobrada(
            idUsuario,
            idBeneficiario,
            compra.Descricao,
            categoriasUsuario.ObterDoAlias(compra.AliasCategoriaBanco).GetValueOrDefault()?.Id,
            compra.Data,
            idCartao,
            vencimento,
            new Cobranca(compra.Id, compra.ValorAbsoluto));
    }
}
