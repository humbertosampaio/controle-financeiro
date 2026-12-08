using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Cria as despesas adiadas das compras à vista que uma fatura trouxe sem despesa prevista. Cada uma nasce cobrada pela
/// compra e pendente. Só cria, nunca altera uma despesa existente: a prevista continua sem cobrança, para quem vincula
/// ligá-la à compra. Cada adiada prevista, pela regra do <see cref="DespesaAdiada.EhPrevisaoDe"/>, cobre uma compra só,
/// e a compra seguinte do mesmo beneficiário na mesma fatura ganha despesa.
/// </summary>
public static class DespesaAdiadaFactory
{
    /// <param name="beneficiariosDoUsuario">Todos os beneficiários do usuário, e só os dele.</param>
    /// <param name="categoriasDoUsuario">Todas as categorias do usuário, e só as dele.</param>
    /// <param name="cartoesDoUsuario">Todos os cartões do usuário, entre eles o de cada compra.</param>
    /// <param name="adiadasDoUsuario">Todas as despesas adiadas do usuário, e só as dele.</param>
    /// <param name="vencimento">O vencimento da fatura do arquivo: a adiada criada vence nele.</param>
    /// <param name="transacoesNovas">
    /// As transações que a importação acabou de gravar, de todos os cartões do arquivo, na ordem dele: reimportar não cria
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
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        IReadOnlyCollection<Cartao> cartoesDoUsuario,
        IReadOnlyCollection<DespesaAdiada> adiadasDoUsuario,
        VencimentoFatura vencimento,
        IReadOnlyList<TransacaoCartao> transacoesNovas)
    {
        beneficiariosDoUsuario.ConferirDono(idUsuario, nameof(beneficiariosDoUsuario));
        categoriasDoUsuario.ConferirDono(idUsuario, nameof(categoriasDoUsuario));
        cartoesDoUsuario.ConferirDono(idUsuario, nameof(cartoesDoUsuario));
        adiadasDoUsuario.ConferirDono(idUsuario, nameof(adiadasDoUsuario));
        transacoesNovas.ConferirDono(idUsuario, nameof(transacoesNovas));

        MesReferencia mesVencimento = vencimento.Mes;
        if (transacoesNovas.Any(t => t.MesVencimentoFatura != mesVencimento))
            throw new ArgumentException("A lista traz uma transação de outra fatura.", nameof(transacoesNovas));

        List<DespesaAdiada> previsoesLivres = adiadasDoUsuario.ToList();
        List<DespesaAdiada> criadas = [];

        foreach (TransacaoCartao compra in transacoesNovas.Where(t => t.EhCompraAVista))
        {
            Maybe<IdBeneficiario> beneficiarioResolvido = AliasesResolvidos.IdBeneficiarioDo(beneficiariosDoUsuario, compra.AliasTextoBeneficiario!);
            if (beneficiarioResolvido.HasNoValue)
                continue;

            IdBeneficiario idBeneficiario = beneficiarioResolvido.Value;
            IdCartao idCartao = compra.IdCartao;
            FaturaCartao fatura = FaturaCartao.DoCartao(idCartao, cartoesDoUsuario, mesVencimento);

            DespesaAdiada? previsao = previsoesLivres.FirstOrDefault(d => d.EhPrevisaoDe(fatura, idBeneficiario));
            if (previsao is not null)
            {
                previsoesLivres.Remove(previsao);
                continue;
            }

            criadas.Add(Criar(idUsuario, categoriasDoUsuario, idCartao, idBeneficiario, vencimento, compra));
        }

        return criadas;
    }

    private static DespesaAdiada Criar(
        IdUsuario idUsuario,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        IdCartao idCartao,
        IdBeneficiario idBeneficiario,
        VencimentoFatura vencimento,
        TransacaoCartao compra)
    {
        return DespesaAdiada.CriarCobrada(
            idUsuario,
            idBeneficiario,
            compra.Descricao,
            AliasesResolvidos.IdCategoriaDo(categoriasDoUsuario, compra.AliasCategoriaBanco),
            compra.Data,
            idCartao,
            vencimento,
            new Cobranca(compra.Id, compra.ValorAbsoluto));
    }
}
