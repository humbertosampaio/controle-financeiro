using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarFatura;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Importacoes.ImportarFatura;

/// <summary>
/// A importação da fatura pela rota, compartilhada pelos testes de cada fonte de fatura: todos usam o mesmo endpoint.
/// </summary>
internal static class ImportacaoFaturaExtensions
{
    public static Uri RotaFatura(Guid idUsuario, string fonte) => new($"/api/usuarios/{idUsuario}/importacoes/faturas/{fonte}", UriKind.Relative);

    /// <summary>O vencimento que o usuário informa na fonte de fatura sem o vencimento no arquivo; nulo nos outros.</summary>
    public static DateOnly? VencimentoPadrao(FonteImportacao fonte) =>
        FonteImportacao.FaturasVencimentoInformado.Contains(fonte) ? FaturaCartaoC6.Vencimento : null;

    /// <summary>O formulário da importação e da prévia da fatura, com o vencimento em ISO quando ele vem.</summary>
    public static MultipartFormDataContent FormularioFatura(byte[] arquivo, DateOnly? dataVencimento)
    {
        ByteArrayContent conteudo = new(arquivo);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue("text/csv");

        MultipartFormDataContent formulario = new() { { conteudo, "arquivo", "fatura.csv" } };
        if (dataVencimento is DateOnly data)
            formulario.Add(new StringContent(data.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), "dataVencimento");

        return formulario;
    }

    extension(ApiComPostgresFixture api)
    {
        /// <summary>A importação com o <see cref="VencimentoPadrao"/> da fonte.</summary>
        public Task<HttpResponseMessage> ImportarFaturaAsync(Guid idUsuario, FonteImportacao fonte, byte[] arquivo)
        {
            return api.ImportarFaturaAsync(idUsuario, fonte, arquivo, VencimentoPadrao(fonte));
        }

        public async Task<HttpResponseMessage> ImportarFaturaAsync(
            Guid idUsuario,
            FonteImportacao fonte,
            byte[] arquivo,
            DateOnly? dataVencimento)
        {
            using MultipartFormDataContent formulario = FormularioFatura(arquivo, dataVencimento);

            return await api.Client.PostAsync(RotaFatura(idUsuario, fonte), formulario);
        }

        public async Task<ImportarFaturaResponse> ImportarFaturaComSucessoAsync(Guid idUsuario, FonteImportacao fonte, byte[] arquivo)
        {
            using HttpResponseMessage resposta = await api.ImportarFaturaAsync(idUsuario, fonte, arquivo);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
            return (await resposta.Content.ReadFromJsonAsync<ImportarFaturaResponse>())!;
        }

        /// <summary>A fatura fictícia do C6 importada por um usuário sem pendências, com a parcela 9/10 no final 1111.</summary>
        public async Task ImportarFaturaC6Async(Guid idUsuario)
        {
            await api.ResolverPendenciasFaturaC6Async(idUsuario);
            await api.ImportarFaturaComSucessoAsync(idUsuario, FonteImportacao.C6CartaoCsv, FaturaCartaoC6.Completo());
        }

        /// <summary>Os cartões, os beneficiários e as categorias da fatura fictícia do C6, cadastrados pela API.</summary>
        public async Task ResolverPendenciasFaturaC6Async(Guid idUsuario)
        {
            FonteImportacao fonte = FonteImportacao.C6CartaoCsv;
            byte[] arquivo = FaturaCartaoC6.Completo();
            await api.ResolverCartoesDaFaturaAsync(idUsuario, fonte, arquivo);
            await api.ResolverBeneficiariosDaFaturaAsync(idUsuario, fonte, arquivo);
            await api.ResolverCategoriasDaFaturaAsync(idUsuario, fonte, arquivo);
        }

        /// <summary>
        /// A <see cref="FaturaCartaoC6.PagaPeloBoletoExtrato"/> importada por um usuário sem pendências, com o
        /// <see cref="FaturaCartaoC6.VencimentoPagaPeloBoleto"/> informado.
        /// </summary>
        public async Task<ImportarFaturaResponse> ImportarFaturaPagaPeloBoletoAsync(Guid idUsuario)
        {
            FonteImportacao fonte = FonteImportacao.C6CartaoCsv;
            byte[] arquivo = FaturaCartaoC6.PagaPeloBoletoExtrato();
            await api.ResolverCartoesDaFaturaAsync(idUsuario, fonte, arquivo);
            await api.ResolverBeneficiariosDaFaturaAsync(idUsuario, fonte, arquivo);
            await api.ResolverCategoriasDaFaturaAsync(idUsuario, fonte, arquivo);

            using HttpResponseMessage resposta = await api.ImportarFaturaAsync(idUsuario, fonte, arquivo, FaturaCartaoC6.VencimentoPagaPeloBoleto);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
            return (await resposta.Content.ReadFromJsonAsync<ImportarFaturaResponse>())!;
        }

        public async Task DeveEstarSemImportacaoAsync()
        {
            (await api.ObterTodosAsync(db => db.Transacoes)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.Importacoes)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"))).Should().BeEmpty();
        }
    }
}
