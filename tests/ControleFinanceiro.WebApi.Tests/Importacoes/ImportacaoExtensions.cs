using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Autenticacao;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Categorias.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using CSharpFunctionalExtensions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// A importação nos testes. O extrato entra pela API: a <see cref="PluggySimulada"/> o traz numa conta da primeira
/// conexão, e a sincronização o grava e cria a conta. A fatura, até a sincronização dos cartões ter endpoint, entra pela
/// ponte: chama o <see cref="ImportacaoFaturaAppService"/> e o <see cref="PendenciasImportacaoAppService"/> num escopo
/// da API, com o usuário na rota de uma requisição montada à mão. Não passa pelo <see cref="UsuarioRotaPreProcessor"/>:
/// o usuário precisa existir. As pendências se resolvem pelas rotas de cadastro: cada final sem cartão vira um cartão e
/// cada texto pendente vira um beneficiário ou uma categoria nova, com o próprio texto como nome e alias. Sem pendentes,
/// o lote não é enviado, porque o validator recusa a lista vazia.
/// </summary>
internal static class ImportacaoExtensions
{
    /// <summary>
    /// O fechamento dos cartões que a ponte cadastra. Ele só decide a data das compras que a recorrente prevê, e não a
    /// fatura em que a compra importada entra.
    /// </summary>
    private const int DiaFechamentoCartao = 3;

    private static readonly ReferenciaOpenFinance ReferenciaCartao = (ReferenciaOpenFinance)"cartao-de-teste";

    extension(ApiComPostgresFixture api)
    {
        /// <summary>
        /// A fatura importada como se viesse de uma conta-cartão que não diz o papel de nenhum final: o papel fica o que
        /// a ponte cadastrou.
        /// </summary>
        public Task<Result<FaturaImportadaDto, Erro>> ImportarFaturaAsync(Guid idUsuario, Fatura fatura)
        {
            CartaoOpenFinance semFinais = CartaoOpenFinance.Criar(fatura.Banco, ReferenciaCartao, sufixoPrincipal: null, sufixosAdicionais: []);

            return api.ImportarFaturaAsync(idUsuario, semFinais, faturasCartao: [], fatura);
        }

        /// <summary>
        /// A fatura importada pela ponte. Quando ela vence depois de hoje, o relógio da API avança até o vencimento, como
        /// se a importação acontecesse depois de a fatura fechar; nunca volta.
        /// </summary>
        public Task<Result<FaturaImportadaDto, Erro>> ImportarFaturaAsync(
            Guid idUsuario,
            CartaoOpenFinance cartaoOpenFinance,
            IReadOnlyCollection<Fatura> faturasCartao,
            Fatura fatura)
        {
            api.AvancarRelogioAte(fatura.Vencimento);

            return api.ExecutarComoUsuarioAsync(
                idUsuario,
                (ImportacaoFaturaAppService importacao, IdUsuario id) =>
                    importacao.ImportarAsync(id, cartaoOpenFinance, faturasCartao, fatura, CancellationToken.None));
        }

        public async Task<FaturaImportadaDto> ImportarFaturaComSucessoAsync(Guid idUsuario, Fatura fatura)
        {
            Result<FaturaImportadaDto, Erro> importacao = await api.ImportarFaturaAsync(idUsuario, fatura);
            importacao.Should().Succeed();
            return importacao.Value;
        }

        /// <summary>
        /// O extrato completo sincronizado pela API, com a Pluggy simulada respondendo só ele, e depois os textos de
        /// beneficiário da fila cadastrados. O beneficiário é resolvido na leitura, então cadastrá-los depois não muda o
        /// resultado.
        /// </summary>
        public async Task ResolverEImportarExtratoAsync(Guid idUsuario, ExtratoDeTeste cenario)
        {
            await api.PluggySimulada.ResetarAsync();
            await api.ResponderConexaoAsync(cenario);
            await api.SincronizarComSucessoAsync(idUsuario);
            ListarPendenciasBeneficiarioResponse pendencias = await api.ListarPendenciasBeneficiarioAsync(idUsuario);

            await api.CadastrarBeneficiariosPendentesAsync(idUsuario, pendencias.Pendencias.Select(p => (Alias)p.Texto).ToArray());
        }

        /// <summary>A fatura completa importada depois de cadastrados os cartões, os beneficiários e as categorias dela.</summary>
        public async Task<FaturaImportadaDto> ResolverEImportarFaturaAsync(Guid idUsuario, FaturaDeTeste cenario)
        {
            Fatura fatura = cenario.Completa();
            await api.ResolverPendenciasFaturaAsync(idUsuario, fatura);

            return await api.ImportarFaturaComSucessoAsync(idUsuario, fatura);
        }

        /// <summary>O usuário cadastrado, com a fatura completa importada depois de resolvidas as pendências dela.</summary>
        public async Task<Guid> CadastrarEImportarFaturaAsync(CadastrarUsuarioRequest cadastro, FaturaDeTeste fatura)
        {
            Guid idUsuario = await api.CadastrarUsuarioAsync(cadastro);
            await api.ResolverEImportarFaturaAsync(idUsuario, fatura);

            return idUsuario;
        }

        /// <summary>O usuário cadastrado, com o extrato e depois a fatura importados, resolvidas as pendências de cada um.</summary>
        public async Task<Guid> CadastrarEImportarExtratoEFaturaAsync(
            CadastrarUsuarioRequest cadastro,
            ExtratoDeTeste extrato,
            FaturaDeTeste fatura)
        {
            Guid idUsuario = await api.CadastrarUsuarioAsync(cadastro);
            await api.ResolverEImportarExtratoAsync(idUsuario, extrato);
            await api.ResolverEImportarFaturaAsync(idUsuario, fatura);

            return idUsuario;
        }

        /// <summary>
        /// A fatura completa importada com os cartões e as categorias cadastrados e nenhum beneficiário: as compras ficam
        /// sem despesa.
        /// </summary>
        public async Task<FaturaImportadaDto> ImportarFaturaSemBeneficiariosAsync(Guid idUsuario, FaturaDeTeste cenario)
        {
            Fatura fatura = cenario.Completa();
            await api.ResolverCartoesFaturaAsync(idUsuario, fatura);
            await api.ResolverCategoriasFaturaAsync(idUsuario, fatura);

            return await api.ImportarFaturaComSucessoAsync(idUsuario, fatura);
        }

        /// <summary>Os cartões, os beneficiários e as categorias da fatura, cadastrados pela API.</summary>
        public async Task ResolverPendenciasFaturaAsync(Guid idUsuario, Fatura fatura)
        {
            await api.ResolverCartoesFaturaAsync(idUsuario, fatura);
            await api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura);
            await api.ResolverCategoriasFaturaAsync(idUsuario, fatura);
        }

        /// <summary>
        /// Cada final sem cartão vira um cartão com o dia de vencimento da fatura. O primeiro final da fatura é o principal,
        /// que recebe o pagamento da fatura anterior, e os demais, adicionais.
        /// </summary>
        public async Task ResolverCartoesFaturaAsync(Guid idUsuario, Fatura fatura)
        {
            PendenciasFaturaDto pendencias = await api.ListarPendenciasFaturaAsync(idUsuario, fatura);

            foreach (PendenciasFaturaDto.FinalCartao final in pendencias.Finais.Where(f => f.Cartao.HasNoValue))
            {
                await api.AdicionarCartaoAsync(idUsuario, new AdicionarCartaoRequest
                {
                    Banco = fatura.Banco,
                    Sufixo = final.Sufixo.ToString(),
                    DiaVencimento = fatura.Vencimento.Value.Day,
                    DiaFechamento = DiaFechamentoCartao,
                    Papel = final == pendencias.Finais[0] ? PapelCartao.Principal : PapelCartao.Adicional,
                });
            }
        }

        public async Task ResolverBeneficiariosFaturaAsync(Guid idUsuario, Fatura fatura)
        {
            PendenciasFaturaDto pendencias = await api.ListarPendenciasFaturaAsync(idUsuario, fatura);

            await api.CadastrarBeneficiariosPendentesAsync(idUsuario, pendencias.Beneficiarios);
        }

        /// <summary>Como o outro, menos o texto da <paramref name="compraSemAlias"/>, que fica pendente.</summary>
        public async Task ResolverBeneficiariosFaturaAsync(Guid idUsuario, Fatura fatura, LancamentoCartao compraSemAlias)
        {
            PendenciasFaturaDto pendencias = await api.ListarPendenciasFaturaAsync(idUsuario, fatura);

            await api.CadastrarBeneficiariosPendentesAsync(
                idUsuario,
                pendencias.Beneficiarios.Where(alias => alias != compraSemAlias.AliasTextoBeneficiario).ToArray());
        }

        public async Task ResolverCategoriasFaturaAsync(Guid idUsuario, Fatura fatura)
        {
            PendenciasFaturaDto pendencias = await api.ListarPendenciasFaturaAsync(idUsuario, fatura);
            if (pendencias.CategoriasBanco.Count == 0)
                return;

            await api.CadastrarCategoriasAsync(idUsuario, new CadastrarLoteCategoriasRequest
            {
                Itens = pendencias.CategoriasBanco
                    .Select(alias => new ItemCategoriaDto { Alias = alias.ToString(), Nome = alias.ToString() })
                    .ToArray(),
            });
        }

        /// <summary>
        /// Cadastra o texto como mais um alias do beneficiário, como o banco que muda o texto da mesma compra entre faturas.
        /// </summary>
        public async Task AtribuirAliasAsync(Guid idUsuario, IdBeneficiario idBeneficiario, string texto)
        {
            await api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
            {
                Itens = [new ItemBeneficiarioDto { IdBeneficiario = idBeneficiario.Value, Alias = texto }],
            });
        }

        /// <summary>A fila dos textos de beneficiário sem alias do usuário, pela API, conferindo o 200.</summary>
        public async Task<ListarPendenciasBeneficiarioResponse> ListarPendenciasBeneficiarioAsync(Guid idUsuario)
        {
            using HttpResponseMessage resposta = await api.Client.GetAsync(new Uri($"/api/usuarios/{idUsuario}/beneficiarios/pendencias", UriKind.Relative));
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());

            return (await resposta.Content.ReadFromJsonAsync<ListarPendenciasBeneficiarioResponse>())!;
        }

        public Task<PendenciasFaturaDto> ListarPendenciasFaturaAsync(Guid idUsuario, Fatura fatura)
        {
            return api.ExecutarComoUsuarioAsync(
                idUsuario,
                (PendenciasImportacaoAppService pendenciasImportacao, IdUsuario id) => pendenciasImportacao.ListarDaFaturaAsync(id, fatura, CancellationToken.None));
        }

        /// <summary>A importação recusada não grava transação, importação, despesa nem a mensagem da fatura importada.</summary>
        public async Task DeveEstarSemImportacaoAsync()
        {
            (await api.ObterTodosAsync(db => db.Transacoes)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.Importacoes)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"))).Should().BeEmpty();
        }

        /// <summary>Avança o relógio da API até o <paramref name="dia"/>, se ele for depois de hoje.</summary>
        private void AvancarRelogioAte(DateOnly dia)
        {
            DateOnly hoje = DateOnly.FromDateTime(api.Relogio.GetLocalNow().DateTime);

            if (dia > hoje)
                api.Relogio.Advance(TimeSpan.FromDays(dia.DayNumber - hoje.DayNumber));
        }

        private async Task CadastrarBeneficiariosPendentesAsync(Guid idUsuario, IReadOnlyList<Alias> pendentes)
        {
            if (pendentes.Count == 0)
                return;

            await api.CadastrarBeneficiariosAsync(idUsuario, new CadastrarLoteBeneficiariosRequest
            {
                Itens = pendentes
                    .Select(alias => new ItemBeneficiarioDto { Alias = alias.ToString(), Nome = alias.ToString() })
                    .ToArray(),
            });
        }

        /// <summary>
        /// Executa o app service num escopo da API com o <paramref name="idUsuario"/> na rota, como numa requisição: os
        /// repositórios filtram pelo usuário atual.
        /// </summary>
        private async Task<TResultado> ExecutarComoUsuarioAsync<TAppService, TResultado>(
            Guid idUsuario,
            Func<TAppService, IdUsuario, Task<TResultado>> executar)
            where TAppService : notnull
        {
            await using AsyncServiceScope escopo = api.ServiceProvider.CreateAsyncScope();
            IHttpContextAccessor httpContextAccessor = escopo.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
            DefaultHttpContext requisicao = new();
            requisicao.Request.RouteValues[UsuarioAtualRota.ParametroRota] = idUsuario.ToString();
            httpContextAccessor.HttpContext = requisicao;

            try
            {
                return await executar(escopo.ServiceProvider.GetRequiredService<TAppService>(), IdUsuario.From(idUsuario));
            }
            finally
            {
                httpContextAccessor.HttpContext = null;
            }
        }
    }
}
