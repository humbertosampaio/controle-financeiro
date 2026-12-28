using ControleFinanceiro.Domain.Cartoes;

namespace ControleFinanceiro.Domain.Importacoes;

public static class ImportacaoFaturaExtensions
{
    extension(IEnumerable<ImportacaoFatura> importacoes)
    {
        /// <summary>
        /// Se alguma das importações trouxe a <paramref name="fatura"/> (<see cref="ImportacaoFatura.TrouxeFatura"/>), isto
        /// é, se ela já foi importada com o vencimento exato. A pergunta que aceita outro dia do mês é a
        /// <see cref="FaturaCartao.FoiImportadaNoMes"/>.
        /// </summary>
        public bool TrouxeramFatura(FaturaCartao fatura) => importacoes.Any(importacao => importacao.TrouxeFatura(fatura));
    }
}
