using ControleFinanceiro.Domain.Beneficiarios;
using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Services;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.ListarPendencias;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.AdicionarCartao;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// A importação nos testes, pela API: a <see cref="PluggySimulada"/> traz o extrato numa conta da primeira conexão, ou a
/// fatura no cartão da segunda, e a sincronização os grava. As pendências se resolvem pelas rotas de cadastro: cada final
/// sem cartão vira um cartão e cada texto sem alias vira um beneficiário novo, com o próprio texto como nome e alias. Os
/// da fatura entram antes de sincronizar, para as despesas nascerem na importação. Sem pendentes, o lote não é enviado,
/// porque o validator recusa a lista vazia.
/// </summary>
internal static class ImportacaoExtensions
{
    /// <summary>
    /// O fechamento dos cartões que os testes cadastram. Ele só decide a data das compras que a recorrente prevê, e não a
    /// fatura em que a compra importada entra.
    /// </summary>
    private const int DiaFechamentoCartao = 3;

    /// <summary>
    /// O id da conta-cartão na Pluggy simulada, o mesmo em todas as importações, para a fatura seguinte cair na mesma
    /// conta-cartão.
    /// </summary>
    private static readonly Guid _idCartaoPluggy = new("0b6f3c2e-5d1a-4f7e-9c84-2a1d6e3b7f90");

    extension(ApiComPostgresFixture api)
    {
        /// <summary>
        /// A fatura sincronizada como se viesse de uma conta-cartão que não diz o papel de nenhum final: o papel fica o
        /// que o teste cadastrou.
        /// </summary>
        public Task<SincronizarResponse.Fatura> ImportarFaturaAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            CartaoOpenFinance semFinais = CartaoOpenFinance.Criar(
                fatura.Banco,
                (ReferenciaOpenFinance)_idCartaoPluggy.ToString(),
                sufixoPrincipal: null,
                sufixosAdicionais: []);

            return api.ImportarFaturaAsync(idUsuario, semFinais, fatura);
        }

        /// <summary>
        /// As faturas sincronizadas pela API, com a Pluggy simulada recomeçada e respondendo só o cartão, na segunda
        /// conexão: a sincronização traz uma fatura nova, cujo relato é devolvido. O relógio avança como na
        /// <see cref="SincronizacaoExtensions.ResponderCartaoAsync(ApiComPostgresFixture, CartaoOpenFinance, FaturaOpenFinance[])"/>.
        /// </summary>
        /// <param name="cartaoOpenFinance">Com a referência no formato da Pluggy, o id da conta-cartão.</param>
        public async Task<SincronizarResponse.Fatura> ImportarFaturaAsync(
            Guid idUsuario,
            CartaoOpenFinance cartaoOpenFinance,
            params FaturaOpenFinance[] faturas)
        {
            await api.PluggySimulada.ResetarAsync();
            await api.ResponderConexoesSemContasAsync(cartaoOpenFinance.Banco);
            await api.ResponderCartaoAsync(cartaoOpenFinance, faturas);

            SincronizarResponse corpo = await api.SincronizarComSucessoAsync(idUsuario);

            return corpo.Conexoes[1].Cartoes.Should().ContainSingle().Subject.Faturas!.Novas.Should().ContainSingle().Subject;
        }

        public async Task<SincronizarResponse.ImportacaoFatura> ImportarFaturaComSucessoAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            SincronizarResponse.Fatura sincronizada = await api.ImportarFaturaAsync(idUsuario, fatura);
            sincronizada.Recusa.Should().BeNull();
            return sincronizada.Importacao!;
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

        /// <summary>A fatura completa importada depois de cadastrados os cartões e os beneficiários dela.</summary>
        public Task<SincronizarResponse.ImportacaoFatura> ResolverEImportarFaturaAsync(Guid idUsuario, FaturaDeTeste cenario) =>
            api.ResolverEImportarFaturaAsync(idUsuario, cenario.Completa());

        /// <summary>A fatura do caso importada depois de cadastrados os cartões e os beneficiários dela.</summary>
        public async Task<SincronizarResponse.ImportacaoFatura> ResolverEImportarFaturaAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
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

        /// <summary>A fatura completa importada com os cartões cadastrados e nenhum beneficiário: as compras ficam sem despesa.</summary>
        public Task<SincronizarResponse.ImportacaoFatura> ImportarFaturaSemBeneficiariosAsync(Guid idUsuario, FaturaDeTeste cenario) =>
            api.ImportarFaturaSemBeneficiariosAsync(idUsuario, cenario.Completa());

        /// <summary>Como a outra, com a <paramref name="fatura"/> do caso.</summary>
        public async Task<SincronizarResponse.ImportacaoFatura> ImportarFaturaSemBeneficiariosAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            await api.ResolverCartoesFaturaAsync(idUsuario, fatura);

            return await api.ImportarFaturaComSucessoAsync(idUsuario, fatura);
        }

        /// <summary>Os cartões e os beneficiários da fatura, cadastrados pela API.</summary>
        public async Task ResolverPendenciasFaturaAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            await api.ResolverCartoesFaturaAsync(idUsuario, fatura);
            await api.ResolverBeneficiariosFaturaAsync(idUsuario, fatura);
        }

        /// <summary>
        /// Cada final sem cartão vira um cartão com o dia de vencimento da fatura. O primeiro final da fatura é o principal,
        /// que recebe o pagamento da fatura anterior, e os demais, adicionais.
        /// </summary>
        public async Task ResolverCartoesFaturaAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            SufixoCartao[] cadastrados = (await api.ObterTodosAsync(db => db.Cartoes))
                .Where(c => c.IdUsuario == IdUsuario.From(idUsuario) && c.Banco == fatura.Banco)
                .Select(c => c.Sufixo)
                .ToArray();

            foreach (SufixoCartao sufixo in fatura.Sufixos.Except(cadastrados))
            {
                await api.AdicionarCartaoAsync(idUsuario, new AdicionarCartaoRequest
                {
                    Banco = fatura.Banco,
                    Sufixo = sufixo.ToString(),
                    DiaVencimento = fatura.Vencimento.Value.Day,
                    DiaFechamento = DiaFechamentoCartao,
                    Papel = sufixo == fatura.Sufixos[0] ? PapelCartao.Principal : PapelCartao.Adicional,
                });
            }
        }

        /// <summary>Cada texto de beneficiário das saídas da fatura que ainda não é alias vira um beneficiário.</summary>
        public async Task ResolverBeneficiariosFaturaAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            IReadOnlyList<Alias> pendentes = await api.ListarAliasesBeneficiarioPendentesAsync(idUsuario, fatura);

            await api.CadastrarBeneficiariosPendentesAsync(idUsuario, pendentes);
        }

        /// <summary>Como o outro, menos o texto da <paramref name="compraSemAlias"/>, que fica pendente.</summary>
        public async Task ResolverBeneficiariosFaturaAsync(Guid idUsuario, FaturaOpenFinance fatura, LancamentoCartao compraSemAlias)
        {
            IReadOnlyList<Alias> pendentes = await api.ListarAliasesBeneficiarioPendentesAsync(idUsuario, fatura);

            await api.CadastrarBeneficiariosPendentesAsync(
                idUsuario,
                pendentes.Where(alias => alias != compraSemAlias.AliasTextoBeneficiario).ToArray());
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

        /// <summary>A importação recusada não grava transação, importação, despesa nem a mensagem da fatura importada.</summary>
        public async Task DeveEstarSemImportacaoAsync()
        {
            (await api.ObterTodosAsync(db => db.Transacoes)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.Importacoes)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.Despesas)).Should().BeEmpty();
            (await api.ObterTodosAsync(db => db.MensagensOutbox.Where(m => m.Tipo == "fatura-cartao-importada"))).Should().BeEmpty();
        }

        /// <summary>
        /// Os textos de beneficiário das saídas da fatura que ainda não são alias de nenhum beneficiário do usuário, lidos
        /// pela fixture.
        /// </summary>
        private async Task<IReadOnlyList<Alias>> ListarAliasesBeneficiarioPendentesAsync(Guid idUsuario, FaturaOpenFinance fatura)
        {
            IdUsuario id = IdUsuario.From(idUsuario);
            Beneficiario[] beneficiarios = (await api.ObterTodosAsync(db => db.Beneficiarios))
                .Where(b => b.IdUsuario == id)
                .ToArray();

            return AliasesBeneficiarioPendentesService.Listar(id, beneficiarios, fatura.Lancamentos.Select(l => l.Lancamento));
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
    }
}
