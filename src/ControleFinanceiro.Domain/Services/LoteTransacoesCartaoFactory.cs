using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// Transforma os lançamentos lidos da fatura de um cartão nas transações do lote, cada uma com a sua chave de
/// deduplicação e o mês de vencimento da fatura. O banco da chave sai do cartão, e cada transação fica ligada à
/// importação do arquivo. O lote só nasce quando toda categoria do banco já é alias de uma categoria do usuário. O texto de
/// beneficiário sem alias não o impede.
/// </summary>
public static class LoteTransacoesCartaoFactory
{
    /// <param name="categoriasDoUsuario">Todas as categorias do usuário, e só as dele.</param>
    /// <param name="importacao">A importação do arquivo, do mesmo cartão.</param>
    /// <exception cref="ArgumentException">
    /// Quando a importação é de outro cartão, ou a lista traz uma categoria de outro usuário.
    /// </exception>
    public static Result<IReadOnlyList<TransacaoCartao>, Erro> Criar(
        IdUsuario idUsuario,
        IReadOnlyCollection<CategoriaDespesa> categoriasDoUsuario,
        Cartao cartao,
        ImportacaoFatura importacao,
        IReadOnlyList<LancamentoCartao> lancamentos)
    {
        if (importacao.IdCartao != cartao.Id)
            throw new ArgumentException("A importação é de outro cartão.", nameof(importacao));

        return LoteTransacoesService
            .Conferir(idUsuario, categoriasDoUsuario, cartao.IdUsuario, lancamentos)
            .Map(IReadOnlyList<TransacaoCartao> () => CriarTransacoes(idUsuario, cartao, importacao, lancamentos));
    }

    private static TransacaoCartao[] CriarTransacoes(
        IdUsuario idUsuario,
        Cartao cartao,
        ImportacaoFatura importacao,
        IReadOnlyList<LancamentoCartao> lancamentos)
    {
        IReadOnlyList<ChaveDeduplicacao> chaves = ChaveDeduplicacao.CalcularLote(cartao.Banco, cartao.Id, lancamentos.Select(l => l.Identidade));

        return lancamentos
            .Zip(chaves, (lancamento, chave) => TransacaoCartao.Criar(idUsuario, importacao.Id, cartao.Id, importacao.MesVencimento, lancamento, chave))
            .ToArray();
    }
}
