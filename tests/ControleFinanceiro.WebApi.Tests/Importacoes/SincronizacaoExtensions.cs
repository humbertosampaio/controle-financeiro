using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using Newtonsoft.Json;
using Pluggy.SDK.Model;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using WireMock.Admin.Mappings;
using WireMock.Admin.Requests;

namespace ControleFinanceiro.WebApi.Tests.Importacoes;

/// <summary>
/// Monta as respostas da <see cref="PluggySimulada"/> para a sincronização e lê as requisições que ela recebeu. Os corpos
/// saem dos tipos do SDK da Pluggy serializados pelo Newtonsoft, como o SDK os lê. Todo item configurado na API dos
/// testes recebe resposta, porque um 404 derruba a listagem inteira: o que o teste não descreve é uma conexão
/// atualizada, sem contas.
/// </summary>
internal static class SincronizacaoExtensions
{
    private const string RotaAutenticacao = "/auth";
    private const string RotaTransacoes = "/v2/transactions";
    private const string ParametroConta = "accountId";
    private const string ParametroCursor = "after";
    private const string ParametroInicio = "dateFrom";
    private const string ParametroFim = "dateTo";

    /// <summary>O cursor da segunda página das transações de uma conta.</summary>
    private const string CursorSegundaPagina = "segunda-pagina";

    /// <summary>A hora de Brasília das transações: longe da virada do dia em UTC.</summary>
    private const int HoraTransacao = 12;

    /// <summary>Um conector de banco que o app não conhece.</summary>
    private const long ConectorDesconhecido = 1;

    /// <summary>A prioridade da falha, que vence a resposta de sucesso da mesma rota.</summary>
    private const int PrioridadeFalha = 1;

    /// <summary>A prioridade da segunda página, que vence a da primeira quando o pedido traz o cursor.</summary>
    private const int PrioridadeSegundaPagina = 1;

    private const int PrioridadePrimeiraPagina = 2;

    private static readonly Dictionary<Banco, long> _conectores = new()
    {
        [Banco.C6] = ConectoresPluggy.C6,
        [Banco.MercadoPago] = ConectoresPluggy.MercadoPago,
    };

    private static readonly Dictionary<TipoConta, AccountSubtype> _subtipos = new()
    {
        [TipoConta.ContaCorrente] = AccountSubtype.CHECKING_ACCOUNT,
        [TipoConta.ContaPoupanca] = AccountSubtype.SAVINGS_ACCOUNT,
    };

    extension(ApiComPostgresFixture api)
    {
        /// <summary>Como o outro, com o extrato completo de cada cenário.</summary>
        public Task<IReadOnlyList<Guid>> ResponderConexaoAsync(params ExtratoDeTeste[] extratos) =>
            api.ResponderConexaoAsync(extratos.Select(e => e.Completo()).ToArray());

        /// <summary>
        /// A primeira conexão, atualizada, no banco dos extratos, com uma conta para cada um, cujas transações são os
        /// lançamentos dele; a segunda, sem contas. Devolve o id de cada conta na Pluggy, na ordem dos extratos.
        /// </summary>
        /// <param name="extratos">Do mesmo banco, que é o da conexão.</param>
        public Task<IReadOnlyList<Guid>> ResponderConexaoAsync(params Extrato[] extratos) =>
            api.ResponderConexaoAsync(EstadoConexaoDeTeste.Atualizada, extratos);

        /// <summary>Como o outro, com o extrato completo de cada cenário e a primeira conexão no <paramref name="estado"/>.</summary>
        public Task<IReadOnlyList<Guid>> ResponderConexaoAsync(EstadoConexaoDeTeste estado, params ExtratoDeTeste[] extratos) =>
            api.ResponderConexaoAsync(estado, extratos.Select(e => e.Completo()).ToArray());

        /// <summary>Como o outro, com a primeira conexão no <paramref name="estado"/>.</summary>
        public async Task<IReadOnlyList<Guid>> ResponderConexaoAsync(EstadoConexaoDeTeste estado, params Extrato[] extratos)
        {
            Guid[] idsContas = await api.ResponderItemComContasAsync(ApiComPostgresFixture.ItemPrimeiraConexao, estado, extratos);
            await api.ResponderItemAsync(
                Guid.Parse(ApiComPostgresFixture.ItemSegundaConexao),
                _conectores[extratos[0].Banco],
                contas: [],
                EstadoConexaoDeTeste.Atualizada);

            return idsContas;
        }

        /// <summary>
        /// A primeira conexão no <paramref name="estadoPrimeira"/>, com a conta da <paramref name="primeira"/>; a segunda,
        /// atualizada, com a conta da <paramref name="segunda"/>. Devolve o id de cada conta na Pluggy, na ordem das
        /// conexões.
        /// </summary>
        public async Task<(Guid ContaPrimeira, Guid ContaSegunda)> ResponderDuasConexoesAsync(
            EstadoConexaoDeTeste estadoPrimeira,
            ExtratoDeTeste primeira,
            ExtratoDeTeste segunda)
        {
            Guid[] contaPrimeira = await api.ResponderItemComContasAsync(ApiComPostgresFixture.ItemPrimeiraConexao, estadoPrimeira, [primeira.Completo()]);
            Guid[] contaSegunda = await api.ResponderItemComContasAsync(ApiComPostgresFixture.ItemSegundaConexao, EstadoConexaoDeTeste.Atualizada, [segunda.Completo()]);

            return (contaPrimeira.Single(), contaSegunda.Single());
        }

        /// <summary>A <c>/v2/transactions</c> da conta passa a responder <paramref name="status"/>.</summary>
        public Task ResponderTransacoesComFalhaAsync(Guid idConta, HttpStatusCode status) =>
            api.ResponderFalhaAsync(PedirTransacoes(idConta), status);

        /// <summary>As duas conexões, atualizadas e sem contas, no banco <paramref name="banco"/>.</summary>
        public async Task ResponderConexoesSemContasAsync(Banco banco)
        {
            await api.ResponderItemAsync(Guid.Parse(ApiComPostgresFixture.ItemPrimeiraConexao), _conectores[banco], contas: [], EstadoConexaoDeTeste.Atualizada);
            await api.ResponderItemAsync(Guid.Parse(ApiComPostgresFixture.ItemSegundaConexao), _conectores[banco], contas: [], EstadoConexaoDeTeste.Atualizada);
        }

        /// <summary>O <c>POST /auth</c> passa a responder <paramref name="status"/>, no lugar da apiKey.</summary>
        public Task ResponderAutenticacaoComFalhaAsync(HttpStatusCode status) =>
            api.ResponderFalhaAsync(new RequestModel { Path = RotaAutenticacao, Methods = ["POST"] }, status);

        /// <summary>O <c>GET /items/{id}</c> da primeira conexão responde <paramref name="status"/>.</summary>
        public Task ResponderPrimeiraConexaoComFalhaAsync(HttpStatusCode status)
        {
            RequestModel pedido = new() { Path = $"/items/{ApiComPostgresFixture.ItemPrimeiraConexao}", Methods = ["GET"] };

            return api.ResponderFalhaAsync(pedido, status);
        }

        /// <summary>A primeira conexão, sem contas, num conector de banco que o app não conhece.</summary>
        public Task ResponderPrimeiraConexaoComConectorDesconhecidoAsync() =>
            api.ResponderItemAsync(Guid.Parse(ApiComPostgresFixture.ItemPrimeiraConexao), ConectorDesconhecido, contas: [], EstadoConexaoDeTeste.Atualizada);

        /// <summary>
        /// O período de cada pedido de transações da conta que a Pluggy simulada recebeu, na ordem: o <c>dateFrom</c> e o
        /// <c>dateTo</c>, em todas as páginas.
        /// </summary>
        public async Task<IReadOnlyList<Periodo>> ListarPeriodosPedidosAsync(Guid idConta)
        {
            IList<LogEntryModel> requisicoes = await api.PluggySimulada.Administracao.GetRequestsAsync();

            return requisicoes
                .Select(r => r.Request!)
                .Where(r => r.Path == RotaTransacoes && r.Query![ParametroConta].Single() == idConta.ToString())
                .OrderBy(r => r.DateTime)
                .Select(r => Periodo.Criar(
                    DateOnly.Parse(r.Query![ParametroInicio].Single(), CultureInfo.InvariantCulture),
                    DateOnly.Parse(r.Query[ParametroFim].Single(), CultureInfo.InvariantCulture)).Value)
                .ToArray();
        }

        /// <summary>A sincronização no período padrão de cada conta, com o corpo sem o período.</summary>
        public Task<HttpResponseMessage> SincronizarAsync(Guid idUsuario) => api.SincronizarAsync(idUsuario, inicio: null, fim: null);

        public async Task<SincronizarResponse> SincronizarComSucessoAsync(Guid idUsuario)
        {
            using HttpResponseMessage resposta = await api.SincronizarAsync(idUsuario);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());

            return (await resposta.Content.ReadFromJsonAsync<SincronizarResponse>())!;
        }

        /// <summary>Como o outro, com o período escolhido no corpo; o campo nulo vai nulo.</summary>
        public Task<HttpResponseMessage> SincronizarAsync(Guid idUsuario, DateOnly? inicio, DateOnly? fim)
        {
            return api.Client.PostAsJsonAsync(new Uri($"/api/usuarios/{idUsuario}/sincronizacoes", UriKind.Relative), new { inicio, fim });
        }

        public async Task<SincronizarResponse> SincronizarComSucessoAsync(Guid idUsuario, Periodo periodoEscolhido)
        {
            using HttpResponseMessage resposta = await api.SincronizarAsync(idUsuario, periodoEscolhido.Inicio, periodoEscolhido.Fim);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());

            return (await resposta.Content.ReadFromJsonAsync<SincronizarResponse>())!;
        }

        /// <summary>Quantas requisições a Pluggy simulada recebeu, de qualquer rota.</summary>
        public async Task<int> ContarRequisicoesPluggyAsync()
        {
            return (await api.PluggySimulada.Administracao.GetRequestsAsync()).Count;
        }

        /// <summary>
        /// A conexão do <paramref name="item"/>, no banco dos extratos, com uma conta para cada um, cujas transações são
        /// os lançamentos dele. Devolve o id de cada conta na Pluggy, na ordem dos extratos.
        /// </summary>
        /// <param name="extratos">Do mesmo banco, que é o da conexão.</param>
        private async Task<Guid[]> ResponderItemComContasAsync(string item, EstadoConexaoDeTeste estado, IReadOnlyList<Extrato> extratos)
        {
            Banco banco = extratos[0].Banco;
            if (extratos.Any(e => e.Banco != banco))
                throw new ArgumentException("Os extratos de uma conexão são do mesmo banco.", nameof(extratos));

            Guid idItem = Guid.Parse(item);
            Account[] contas = extratos.Select(extrato => CriarConta(idItem, extrato)).ToArray();

            await api.ResponderItemAsync(idItem, _conectores[banco], contas, estado);

            foreach ((Account conta, Extrato extrato) in contas.Zip(extratos))
                await api.ResponderTransacoesAsync(conta.Id, extrato.Lancamentos);

            return contas.Select(c => c.Id).ToArray();
        }

        private async Task ResponderItemAsync(Guid idItem, long idConector, IReadOnlyList<Account> contas, EstadoConexaoDeTeste estado)
        {
            Item item = new()
            {
                Id = idItem,
                Connector = new Connector { Id = idConector },
                Status = estado.Status,
                ExecutionStatus = estado.ExecutionStatus,
                ConsentExpiresAt = estado.ConsentimentoVenceEm is DateOnly vencimento
                    ? InstantesPluggy.ObterEmBrasilia(vencimento, HoraTransacao, minuto: 0)
                    : null,
            };

            await api.ResponderAsync(new RequestModel { Path = $"/items/{idItem}", Methods = ["GET"] }, item);
            await api.ResponderAsync(
                new RequestModel { Path = "/accounts", Methods = ["GET"], Params = [Parametro("itemId", idItem.ToString())] },
                new PageResults<Account> { Results = contas.ToList() });
        }

        /// <summary>
        /// Os lançamentos como transações efetivadas, em duas páginas pelo cursor quando há mais de um, para todo teste
        /// passar pela paginação.
        /// </summary>
        private async Task ResponderTransacoesAsync(Guid idConta, IReadOnlyList<LancamentoConta> lancamentos)
        {
            Transaction[] transacoes = lancamentos.Select(l => CriarTransacao(idConta, l)).ToArray();
            Transaction[] primeiraPagina = transacoes.Take(1).ToArray();
            Transaction[] segundaPagina = transacoes.Skip(1).ToArray();

            await api.ResponderAsync(
                PedirTransacoes(idConta),
                new CursorPageResults<Transaction>
                {
                    Results = primeiraPagina,
                    Next = segundaPagina.Length == 0 ? null : $"?{ParametroCursor}={CursorSegundaPagina}",
                },
                PrioridadePrimeiraPagina);

            if (segundaPagina.Length == 0)
                return;

            RequestModel pedidoSegundaPagina = PedirTransacoes(idConta);
            pedidoSegundaPagina.Params!.Add(Parametro(ParametroCursor, CursorSegundaPagina));
            await api.ResponderAsync(
                pedidoSegundaPagina,
                new CursorPageResults<Transaction> { Results = segundaPagina, Next = null },
                PrioridadeSegundaPagina);
        }

        private Task ResponderFalhaAsync(RequestModel pedido, HttpStatusCode status)
        {
            return api.PluggySimulada.Administracao.PostMappingAsync(new MappingModel
            {
                Priority = PrioridadeFalha,
                Request = pedido,
                Response = new ResponseModel { StatusCode = (int)status },
            });
        }

        private Task ResponderAsync(RequestModel pedido, object corpo, int? prioridade = null)
        {
            return api.PluggySimulada.Administracao.PostMappingAsync(new MappingModel
            {
                Priority = prioridade,
                Request = pedido,
                Response = new ResponseModel
                {
                    StatusCode = (int)HttpStatusCode.OK,
                    Body = JsonConvert.SerializeObject(corpo),
                    Headers = new Dictionary<string, object> { ["Content-Type"] = "application/json" },
                },
            });
        }
    }

    private static RequestModel PedirTransacoes(Guid idConta)
    {
        return new RequestModel
        {
            Path = RotaTransacoes,
            Methods = ["GET"],
            Params = [Parametro(ParametroConta, idConta.ToString())],
        };
    }

    private static ParamModel Parametro(string nome, string valor)
    {
        return new ParamModel { Name = nome, Matchers = [new MatcherModel { Name = "ExactMatcher", Pattern = valor }] };
    }

    /// <summary>A conta do banco, com o subtipo do tipo e o número terminado no final do extrato.</summary>
    private static Account CriarConta(Guid idItem, Extrato extrato)
    {
        return new Account
        {
            Id = Guid.NewGuid(),
            ItemId = idItem,
            Type = AccountType.BANK,
            Subtype = _subtipos[extrato.TipoConta],
            Number = $"00012-{extrato.SufixoConta}",
        };
    }

    /// <summary>
    /// A transação efetivada, com o valor com o sinal do extrato, a descrição crua e a data ao meio-dia de Brasília, em
    /// UTC.
    /// </summary>
    private static Transaction CriarTransacao(Guid idConta, LancamentoConta lancamento)
    {
        return new Transaction
        {
            Id = Guid.NewGuid(),
            AccountId = idConta,
            Amount = (double)lancamento.Valor.Value,
            Description = lancamento.Descricao,
            DescriptionRaw = lancamento.Descricao,
            Date = InstantesPluggy.ObterEmBrasilia(lancamento.Data, HoraTransacao, minuto: 0),
            Status = TransactionStatus.POSTED,
        };
    }
}
