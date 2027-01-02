using ControleFinanceiro.Domain.Cartoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Infrastructure.Pluggy;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.AutoFixture;
using ControleFinanceiro.Tests.Shared.OpenFinance;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.Sincronizar;
using Newtonsoft.Json;
using Pluggy.SDK.Model;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using WireMock.Admin.Mappings;
using WireMock.Admin.Requests;

namespace ControleFinanceiro.Tests.Shared.Api.Importacoes;

/// <summary>
/// Monta as respostas da <see cref="PluggySimulada"/> para a sincronização e lê as requisições que ela recebeu. Os corpos
/// saem dos tipos do SDK da Pluggy serializados pelo Newtonsoft, como o SDK os lê. Todo item configurado na API dos
/// testes recebe resposta, porque um 404 derruba a listagem inteira: o que o teste não descreve é uma conexão
/// atualizada, sem contas. A resposta da conexão e das contas de um item tem um mapeamento fixo, e a seguinte a substitui.
/// </summary>
public static class SincronizacaoExtensions
{
    private const string RotaAutenticacao = "/auth";
    private const string RotaTransacoes = "/v2/transactions";
    private const string RotaFaturas = "/bills";
    private const string ParametroConta = "accountId";
    private const string ParametroCursor = "after";
    private const string ParametroInicio = "dateFrom";
    private const string ParametroFim = "dateTo";

    /// <summary>O cursor da segunda página das transações de uma conta.</summary>
    private const string CursorSegundaPagina = "segunda-pagina";

    /// <summary>A hora de Brasília das transações: longe da virada do dia em UTC.</summary>
    private const int HoraTransacao = 12;

    /// <summary>O <c>operationType</c> com que a Pluggy marca o pagamento da fatura anterior.</summary>
    private const string OperacaoPagamentoFatura = "PAGAMENTO_FATURA";

    /// <summary>O <c>operationType</c> de toda operação de aplicação.</summary>
    private const string OperacaoAplicacao = "RESGATE_APLIC_FINANCEIRA";

    /// <summary>A <c>categoryId</c> que faz da entrada de uma aplicação um rendimento.</summary>
    private const string CategoriaJurosEDividendos = "03060000";

    /// <summary>Um conector de banco que o app não conhece.</summary>
    private const long ConectorDesconhecido = 1;

    /// <summary>A prioridade da falha, que vence a resposta de sucesso da mesma rota.</summary>
    private const int PrioridadeFalha = 1;

    /// <summary>A prioridade da segunda página, que vence a da primeira quando o pedido traz o cursor.</summary>
    private const int PrioridadeSegundaPagina = 1;

    private const int PrioridadePrimeiraPagina = 2;

    /// <summary>A prioridade das faturas do cartão, abaixo da falha da mesma rota.</summary>
    private const int PrioridadeFaturas = 2;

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
        public Task<(Guid ContaPrimeira, Guid ContaSegunda)> ResponderDuasConexoesAsync(
            EstadoConexaoDeTeste estadoPrimeira,
            ExtratoDeTeste primeira,
            ExtratoDeTeste segunda)
        {
            return api.ResponderDuasConexoesAsync(estadoPrimeira, primeira.Completo(), segunda.Completo());
        }

        /// <summary>Como o outro, com as duas conexões atualizadas e o extrato montado pelo teste.</summary>
        public Task<(Guid ContaPrimeira, Guid ContaSegunda)> ResponderDuasConexoesAsync(Extrato primeira, Extrato segunda) =>
            api.ResponderDuasConexoesAsync(EstadoConexaoDeTeste.Atualizada, primeira, segunda);

        private async Task<(Guid ContaPrimeira, Guid ContaSegunda)> ResponderDuasConexoesAsync(
            EstadoConexaoDeTeste estadoPrimeira,
            Extrato primeira,
            Extrato segunda)
        {
            Guid[] contaPrimeira = await api.ResponderItemComContasAsync(ApiComPostgresFixture.ItemPrimeiraConexao, estadoPrimeira, [primeira]);
            Guid[] contaSegunda = await api.ResponderItemComContasAsync(ApiComPostgresFixture.ItemSegundaConexao, EstadoConexaoDeTeste.Atualizada, [segunda]);

            return (contaPrimeira.Single(), contaSegunda.Single());
        }

        /// <summary>
        /// A segunda conexão, atualizada, no banco do <paramref name="cartao"/>, com ele como conta-cartão: o principal no
        /// <c>number</c>, os adicionais no <c>creditData</c>, as <paramref name="faturas"/> no <c>/bills</c> e os
        /// lançamentos e pagamentos delas na <c>/v2/transactions</c>. A resposta substitui a da segunda conexão sem contas
        /// do <see cref="ResponderConexaoAsync(ApiComPostgresFixture, ExtratoDeTeste[])"/>, e a primeira conexão fica como
        /// estava. O relógio da API avança até o último vencimento, como se a sincronização acontecesse depois de as
        /// faturas fecharem.
        /// </summary>
        /// <param name="cartao">Com a referência no formato da Pluggy, o id da conta-cartão.</param>
        /// <param name="faturas">Do banco do cartão.</param>
        public Task ResponderCartaoAsync(CartaoOpenFinance cartao, params FaturaOpenFinance[] faturas) =>
            api.ResponderCartaoAsync(cartao, EstadoConexaoDeTeste.Atualizada, faturas);

        /// <summary>Como o outro, com a segunda conexão no <paramref name="estado"/>.</summary>
        public Task ResponderCartaoAsync(CartaoOpenFinance cartao, EstadoConexaoDeTeste estado, params FaturaOpenFinance[] faturas) =>
            api.ResponderCartoesAsync(estado, (cartao, faturas));

        /// <summary>
        /// As duas conexões sem contas, e o cartão das <paramref name="faturas"/> na segunda, como o
        /// <see cref="ResponderCartaoAsync(ApiComPostgresFixture, CartaoOpenFinance, FaturaOpenFinance[])"/>, com a conta-cartão do
        /// <see cref="CriarCartaoOpenFinance"/>.
        /// </summary>
        /// <param name="faturas">Do <paramref name="banco"/>; a primeira dá os finais do cartão.</param>
        public async Task ResponderApenasCartaoAsync(Guid idCartaoPluggy, Banco banco, params FaturaOpenFinance[] faturas)
        {
            await api.ResponderConexoesSemContasAsync(banco);
            await api.ResponderCartaoAsync(CriarCartaoOpenFinance(idCartaoPluggy, banco, faturas[0]), faturas);
        }

        /// <summary>
        /// Como o <see cref="ResponderCartaoAsync(ApiComPostgresFixture, CartaoOpenFinance, FaturaOpenFinance[])"/>, com uma
        /// conta-cartão para cada um dos <paramref name="cartoes"/>, na ordem, todos do mesmo banco.
        /// </summary>
        public Task ResponderCartoesAsync(params (CartaoOpenFinance Cartao, FaturaOpenFinance[] Faturas)[] cartoes) =>
            api.ResponderCartoesAsync(EstadoConexaoDeTeste.Atualizada, cartoes);

        private async Task ResponderCartoesAsync(EstadoConexaoDeTeste estado, params (CartaoOpenFinance Cartao, FaturaOpenFinance[] Faturas)[] cartoes)
        {
            Guid idItem = Guid.Parse(ApiComPostgresFixture.ItemSegundaConexao);

            api.AvancarRelogioAte(cartoes.SelectMany(c => c.Faturas).Max(f => f.Vencimento)!);
            await api.ResponderItemAsync(
                idItem,
                _conectores[cartoes[0].Cartao.Banco],
                cartoes.Select(c => CriarContaCartao(idItem, c.Cartao)).ToArray(),
                estado);

            foreach ((CartaoOpenFinance cartao, FaturaOpenFinance[] faturas) in cartoes)
                await api.ResponderFaturasAsync(Guid.Parse(cartao.Referencia), faturas);
        }

        /// <summary>As <paramref name="faturas"/> no <c>/bills</c> do cartão e os lançamentos e pagamentos delas na <c>/v2/transactions</c>.</summary>
        private async Task ResponderFaturasAsync(Guid idCartao, FaturaOpenFinance[] faturas)
        {
            Bill[] faturasPluggy = faturas.Select(CriarFatura).ToArray();
            Transaction[] transacoes = faturas
                .Zip(faturasPluggy)
                .SelectMany(par => CriarTransacoes(idCartao, par.Second, par.First))
                .ToArray();

            await api.ResponderAsync(
                new RequestModel { Path = RotaFaturas, Methods = ["GET"], Params = [Parametro(ParametroConta, idCartao.ToString())] },
                new PageResults<Bill> { Results = faturasPluggy.ToList() },
                PrioridadeFaturas);
            await api.ResponderTransacoesAsync(idCartao, transacoes);
        }

        /// <summary>A <c>/v2/transactions</c> da conta passa a responder <paramref name="status"/>.</summary>
        public Task ResponderTransacoesComFalhaAsync(Guid idConta, HttpStatusCode status) =>
            api.ResponderFalhaAsync(PedirTransacoes(idConta), status);

        /// <summary>O <c>/bills</c> do cartão passa a responder <paramref name="status"/>.</summary>
        public Task ResponderFaturasComFalhaAsync(Guid idCartao, HttpStatusCode status)
        {
            RequestModel pedido = new() { Path = RotaFaturas, Methods = ["GET"], Params = [Parametro(ParametroConta, idCartao.ToString())] };

            return api.ResponderFalhaAsync(pedido, status);
        }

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

        /// <summary>Quantos pedidos de faturas do cartão a Pluggy simulada recebeu.</summary>
        public async Task<int> ContarPedidosFaturasAsync(Guid idCartao)
        {
            IList<LogEntryModel> requisicoes = await api.PluggySimulada.Administracao.GetRequestsAsync();

            return requisicoes
                .Select(r => r.Request!)
                .Count(r => r.Path == RotaFaturas && r.Query![ParametroConta].Single() == idCartao.ToString());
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
            return api.CriarCliente(idUsuario).PostAsJsonAsync(new Uri("/api/sincronizacoes", UriKind.Relative), new { inicio, fim });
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

            string rotaItem = $"/items/{idItem}";
            string rotaContas = "/accounts";
            await api.ResponderAsync(new RequestModel { Path = rotaItem, Methods = ["GET"] }, item, idMapeamento: ObterIdMapeamento(rotaItem));
            await api.ResponderAsync(
                new RequestModel { Path = rotaContas, Methods = ["GET"], Params = [Parametro("itemId", idItem.ToString())] },
                new PageResults<Account> { Results = contas.ToList() },
                idMapeamento: ObterIdMapeamento($"{rotaContas}?itemId={idItem}"));
        }

        /// <summary>Os lançamentos como transações efetivadas da conta.</summary>
        private Task ResponderTransacoesAsync(Guid idConta, IReadOnlyList<LancamentoConta> lancamentos) =>
            api.ResponderTransacoesAsync(idConta, lancamentos.Select(l => CriarTransacao(idConta, l)).ToArray());

        /// <summary>
        /// As transações em duas páginas pelo cursor quando há mais de uma, para todo teste passar pela paginação.
        /// </summary>
        private async Task ResponderTransacoesAsync(Guid idConta, Transaction[] transacoes)
        {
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

        /// <summary>Avança o relógio da API até o <paramref name="dia"/>, se ele for depois de hoje.</summary>
        private void AvancarRelogioAte(DateOnly dia)
        {
            DateOnly hoje = DateOnly.FromDateTime(api.Relogio.GetLocalNow().DateTime);

            if (dia > hoje)
                api.Relogio.Advance(TimeSpan.FromDays(dia.DayNumber - hoje.DayNumber));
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

        /// <param name="idMapeamento">
        /// O id do mapeamento no WireMock: a resposta com o mesmo id substitui a anterior. Sem ele, cada resposta é um
        /// mapeamento novo.
        /// </param>
        private Task ResponderAsync(RequestModel pedido, object corpo, int? prioridade = null, Guid? idMapeamento = null)
        {
            return api.PluggySimulada.Administracao.PostMappingAsync(new MappingModel
            {
                Guid = idMapeamento,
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

    /// <summary>
    /// A conta-cartão da <paramref name="fatura"/>, com o primeiro final dela como principal e os demais como adicionais:
    /// na <see cref="FaturaDeTeste"/>, o físico e o virtual.
    /// </summary>
    public static CartaoOpenFinance CriarCartaoOpenFinance(Guid idCartaoPluggy, Banco banco, FaturaOpenFinance fatura)
    {
        return CartaoOpenFinance.Criar(
            banco,
            (ReferenciaOpenFinance)idCartaoPluggy.ToString(),
            sufixoPrincipal: fatura.Sufixos[0],
            sufixosAdicionais: fatura.Sufixos.Skip(1));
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

    /// <summary>O id fixo do mapeamento da <paramref name="rota"/>, para a resposta seguinte da mesma rota a substituir.</summary>
    private static Guid ObterIdMapeamento(string rota) => new(MD5.HashData(Encoding.UTF8.GetBytes(rota)));

    /// <summary>A conta-cartão, com o principal no <c>number</c> e os adicionais no <c>creditData</c>.</summary>
    private static Account CriarContaCartao(Guid idItem, CartaoOpenFinance cartao)
    {
        return new Account
        {
            Id = Guid.Parse(cartao.Referencia),
            ItemId = idItem,
            Type = AccountType.CREDIT,
            Subtype = AccountSubtype.CREDIT_CARD,
            Number = cartao.SufixoPrincipal?.ToString(),
            CreditData = new CreditAccount
            {
                AdditionalCards = cartao.SufixosAdicionais.Select(s => new AdditionalCard { Number = s.ToString() }).ToList(),
            },
        };
    }

    /// <summary>A fatura fechada, com o total cobrado e o vencimento e o fechamento como as datas puras da Pluggy.</summary>
    private static Bill CriarFatura(FaturaOpenFinance fatura)
    {
        return new Bill
        {
            Id = Guid.NewGuid().ToString(),
            DueDate = InstantesPluggy.ObterMeiaNoiteUtc(fatura.Vencimento),
            BillClosingDate = fatura.Fechamento is DateOnly fechamento ? InstantesPluggy.ObterMeiaNoiteUtc(fechamento) : null,
            TotalAmount = (double?)fatura.TotalCobrado?.Value,
        };
    }

    /// <summary>Os lançamentos e os pagamentos da fatura anterior da <paramref name="fatura"/>, na fatura fechada da Pluggy.</summary>
    private static IEnumerable<Transaction> CriarTransacoes(Guid idCartao, Bill faturaPluggy, FaturaOpenFinance fatura)
    {
        IEnumerable<Transaction> lancamentos = fatura.Lancamentos.Select(l => CriarTransacaoCartao(idCartao, faturaPluggy, fatura, l));
        IEnumerable<Transaction> pagamentos = fatura.PagamentosAnteriores.Select(p => CriarPagamentoFaturaAnterior(idCartao, faturaPluggy, p));

        return lancamentos.Concat(pagamentos);
    }

    /// <summary>
    /// A transação efetivada do cartão, com o valor com o sinal invertido, como a Pluggy manda o cartão. A compra à vista
    /// é lançada no dia dela; a parcela, no fechamento da fatura, com o dia da compra original no <c>purchaseDate</c>.
    /// </summary>
    private static Transaction CriarTransacaoCartao(Guid idCartao, Bill faturaPluggy, FaturaOpenFinance fatura, LancamentoFatura lancamentoFatura)
    {
        LancamentoCartao lancamento = lancamentoFatura.Lancamento;
        TransactionCreditCardMetadata metadados = new() { BillId = faturaPluggy.Id, CardNumber = lancamentoFatura.SufixoCartao.ToString() };
        DateOnly lancadaEm = lancamento.Data;

        if (lancamento.Parcela is Parcela parcela)
        {
            metadados.InstallmentNumber = parcela.Numero;
            metadados.TotalInstallments = parcela.Total;
            metadados.PurchaseDate = InstantesPluggy.ObterEmBrasilia(lancamento.Data, HoraTransacao, minuto: 0);
            lancadaEm = fatura.Fechamento!.Value;
        }

        return new Transaction
        {
            Id = Guid.NewGuid(),
            AccountId = idCartao,
            Amount = (double)lancamento.Valor.Value * -1,
            Description = lancamento.Descricao,
            DescriptionRaw = lancamento.Descricao,
            Date = InstantesPluggy.ObterEmBrasilia(lancadaEm, HoraTransacao, minuto: 0),
            Status = TransactionStatus.POSTED,
            CreditCardMetadata = metadados,
        };
    }

    private static Transaction CriarPagamentoFaturaAnterior(Guid idCartao, Bill faturaPluggy, PagamentoFaturaAnterior pagamento)
    {
        return new Transaction
        {
            Id = Guid.NewGuid(),
            AccountId = idCartao,
            Amount = (double)pagamento.Valor.Value * -1,
            Description = pagamento.Descricao,
            DescriptionRaw = pagamento.Descricao,
            Date = InstantesPluggy.ObterEmBrasilia(pagamento.Data, HoraTransacao, minuto: 0),
            Status = TransactionStatus.POSTED,
            OperationType = OperacaoPagamentoFatura,
            CreditCardMetadata = new TransactionCreditCardMetadata { BillId = faturaPluggy.Id, CardNumber = pagamento.Sufixo.ToString() },
        };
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
    /// A transação efetivada, com o valor com o sinal do extrato, a descrição crua, a data ao meio-dia de Brasília, em
    /// UTC, a operação de investimento e os participantes que dão a titularidade da contraparte.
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
            OperationType = lancamento.OperacaoInvestimento == OperacaoInvestimento.NaoInformada ? null : OperacaoAplicacao,
            CategoryId = lancamento.OperacaoInvestimento == OperacaoInvestimento.Rendimento ? CategoriaJurosEDividendos : null,
            PaymentData = CriarDadosPagamento(lancamento),
        };
    }

    /// <summary>
    /// O pagador e o recebedor, com o mesmo CPF aleatório na mesma titularidade e um para cada na outra; nulo quando a
    /// titularidade não é informada, como no lançamento em que a Pluggy não traz o <c>paymentData</c>.
    /// </summary>
    private static TransactionPaymentData? CriarDadosPagamento(LancamentoConta lancamento)
    {
        if (lancamento.Contraparte.Titularidade == Titularidade.NaoInformada)
            return null;

        DomainFixture fixture = new();
        Cpf cpfTitular = fixture.Create<Cpf>();
        Cpf cpfContraparte = lancamento.Contraparte.Titularidade == Titularidade.Mesma ? cpfTitular : fixture.Create<Cpf>();
        TransactionPaymentParticipant participanteTitular = new() { DocumentNumber = new Document { Value = cpfTitular } };
        TransactionPaymentParticipant participanteContraparte = new()
        {
            DocumentNumber = new Document { Value = cpfContraparte },
            RoutingNumberISPB = lancamento.Contraparte.Ispb,
        };

        return lancamento.Valor < 0
            ? new TransactionPaymentData { Payer = participanteTitular, Receiver = participanteContraparte }
            : new TransactionPaymentData { Payer = participanteContraparte, Receiver = participanteTitular };
    }
}
