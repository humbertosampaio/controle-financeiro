using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarExtrato;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarExtrato;

/// <summary>
/// Monta um <see cref="ImportarExtratoRequest"/> válido para os testes do validator, com a fonte do extrato (a da
/// fatura é recusada) e um arquivo de 1 byte:
/// o validator só confere o tamanho, e o conteúdo é do leitor. O teste do endpoint manda o formulário multipart
/// direto, com o extrato fictício do C6.
/// </summary>
internal sealed class ImportarExtratoRequestCustomization : ICustomization
{
    public void Customize(IFixture fixture)
    {
        fixture.Register((Guid idUsuario) => new ImportarExtratoRequest
        {
            IdUsuario = idUsuario,
            Fonte = FonteImportacao.C6ContaCsv,
            Arquivo = ArquivoFormulario.ComTamanho(tamanho: 1),
        });
    }
}
