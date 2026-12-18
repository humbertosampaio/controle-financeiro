using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarFatura;

/// <summary>
/// Monta um <see cref="ImportarFaturaRequest"/> válido para os testes do validator, com a fonte da fatura do C6, o
/// vencimento que ela pede e um
/// arquivo de 1 byte: o validator só confere o tamanho, e o conteúdo é do leitor. O teste do endpoint manda o formulário
/// multipart direto, com a fatura fictícia do C6.
/// </summary>
internal sealed class ImportarFaturaRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Guid idUsuario, DateOnly dataVencimento) =>
            new ImportarFaturaRequest
            {
                IdUsuario = idUsuario,
                Fonte = FonteImportacao.C6CartaoCsv,
                Arquivo = ArquivoFormulario.ComTamanho(tamanho: 1),
                DataVencimento = dataVencimento,
            });
    }
}
