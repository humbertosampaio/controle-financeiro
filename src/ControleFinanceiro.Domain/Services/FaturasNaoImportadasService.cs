using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Usuarios;

namespace ControleFinanceiro.Domain.Services;

/// <summary>
/// As faturas lidas da fonte que nenhuma importação trouxe, as que a sincronização importa. A fatura já importada é a que
/// tem uma importação com o vencimento exato dela num cartão da mesma fatura (<see cref="ImportacaoFatura.TrouxeFatura"/>).
/// Com outra data no mesmo mês, ela fica na lista, e a importação a recusa com
/// <see cref="ErroFaturaJaImportadaComOutroVencimento"/>.
/// </summary>
public static class FaturasNaoImportadasService
{
    /// <param name="faturas">As faturas lidas da fonte.</param>
    /// <param name="cartoesUsuario">Todos os cartões do usuário, e só os dele.</param>
    /// <param name="importacoesFatura">As importações de fatura do usuário.</param>
    /// <returns>As faturas que nenhuma importação trouxe, na ordem recebida.</returns>
    /// <remarks>
    /// Os cartões de cada fatura são os já cadastrados que a importação dela usaria
    /// (<see cref="CartoesUsuario.ListarCadastradosFatura"/>), com os da mesma fatura que eles: o final sem cartão não tem
    /// importação, e a fatura que só tem finais assim é nova.
    /// </remarks>
    /// <exception cref="ArgumentException">Quando os cartões ou uma importação são de outro usuário.</exception>
    public static IReadOnlyList<Fatura> Listar(
        IdUsuario idUsuario,
        IEnumerable<Fatura> faturas,
        CartoesUsuario cartoesUsuario,
        IReadOnlyCollection<ImportacaoFatura> importacoesFatura)
    {
        cartoesUsuario.ConferirDono(idUsuario, nameof(cartoesUsuario));
        importacoesFatura.ConferirDono(idUsuario, nameof(importacoesFatura));

        return faturas
            .Where(fatura =>
            {
                FaturaCartao faturaCartao = FaturaCartao.Importada(
                    fatura.Banco,
                    cartoesUsuario.ListarCadastradosFatura(fatura),
                    cartoesUsuario,
                    fatura.Vencimento);

                return !importacoesFatura.Any(importacao => importacao.TrouxeFatura(faturaCartao));
            })
            .ToArray();
    }
}
