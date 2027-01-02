using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Empresas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas;
using ControleFinanceiro.Tests.Shared.Api.Despesas.PagarFatura;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Empresas;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Api.Transferencias;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Beneficiarios.CadastrarLote;
using ControleFinanceiro.WebApi.Endpoints.Despesas.CadastrarRecorrente;
using ControleFinanceiro.WebApi.Endpoints.Despesas.PagarFatura;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Alterar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Empresas.ListarMovimentosDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Empresas.ListarMovimentosDoMes;

[Collection(ApiCollection.Nome)]
public sealed class ListarMovimentosEmpresaDoMesEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarMovimentosEmpresaDoMesEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_EntradaESaidaDeDuasEmpresas_Deve_TrazerRendaEAporteDeCadaUmaPelaData(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresaRenda,
        CadastrarEmpresaRequest empresaAporte,
        ExtratoDeTeste extrato,
        LancamentoConta lancamentoRenda,
        LancamentoConta lancamentoAporte)
    {
        MesReferencia mesSaida = extrato.Saida.Data;
        MesReferencia mesReferencia = mesSaida.Anterior();
        LancamentoConta linhaRenda = empresaRenda.MontarLinhaComCnpj(lancamentoRenda.ComoEntrada(), mesReferencia.Fim);
        LancamentoConta linhaAporte = empresaAporte.MontarLinhaComCnpj(lancamentoAporte.ComoSaida(), mesReferencia.Inicio);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresaRenda = await _api.CadastrarEmpresaAsync(idUsuario, empresaRenda);
        Guid idEmpresaAporte = await _api.CadastrarEmpresaAsync(idUsuario, empresaAporte);
        await SincronizarAsync(idUsuario, extrato.ComEntradas(linhaRenda, linhaAporte));
        TransacaoConta renda = await ObterTransacaoContaAsync(idUsuario, linhaRenda);
        TransacaoConta aporte = await ObterTransacaoContaAsync(idUsuario, linhaAporte);

        ListarMovimentosEmpresaDoMesResponse corpo = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, mesReferencia);

        corpo.Movimentos.Should().Equal(
            new ListarMovimentosEmpresaDoMesResponse.Movimento(
                idEmpresaAporte,
                empresaAporte.RazaoSocial,
                TipoMovimentoEmpresa.Aporte,
                MontarEsperada(aporte)),
            new ListarMovimentosEmpresaDoMesResponse.Movimento(
                idEmpresaRenda,
                empresaRenda.RazaoSocial,
                TipoMovimentoEmpresa.Renda,
                MontarEsperada(renda)));
    }

    // A empresa é cadastrada depois do vínculo, que recusaria o aporte.
    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaJaPagouDespesa_Deve_TrazerEmUso(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        CadastrarLoteBeneficiariosRequest beneficiarios,
        CadastrarDespesaRecorrenteRequest recorrente,
        MesReferencia mes,
        ExtratoDeTeste extrato)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await SincronizarAsync(idUsuario, extrato.ComSaida(linha));
        TransacaoConta saida = await ObterTransacaoContaAsync(idUsuario, linha);
        DespesaSimples despesa = await _api.PreverSimplesAsync(idUsuario, beneficiarios, recorrente, mes);
        await _api.VincularComSucessoAsync(idUsuario, despesa, saida.Id);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);

        ListarMovimentosEmpresaDoMesResponse corpo = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, saida.Data);

        ListarMovimentosEmpresaDoMesResponse.Movimento movimento = corpo.Movimentos.Should().ContainSingle().Subject;
        movimento.Transacao.Id.Should().Be(saida.Id.Value);
        movimento.Tipo.Should().Be(TipoMovimentoEmpresa.EmUso);
    }

    // A empresa é cadastrada depois do pagamento, que recusaria o aporte.
    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaJaPagouFatura_Deve_TrazerEmUso(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato,
        FaturaDeTeste fatura,
        PagarFaturaRequest requisicao)
    {
        LancamentoConta linha = empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await SincronizarAsync(idUsuario, extrato.ComSaida(linha));
        TransacaoConta saida = await ObterTransacaoContaAsync(idUsuario, linha);
        await _api.ResolverEImportarFaturaAsync(idUsuario, fatura);
        DespesaAdiada despesa = await _api.ObterAdiadaDaCompraAsync(idUsuario, fatura.CompraAVista);
        await _api.PagarFaturaComSucessoAsync(idUsuario, requisicao.Pagando(saida, despesa.IdCartao, despesa.MesReferencia));
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);

        ListarMovimentosEmpresaDoMesResponse corpo = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, saida.Data);

        ListarMovimentosEmpresaDoMesResponse.Movimento movimento = corpo.Movimentos.Should().ContainSingle().Subject;
        movimento.Transacao.Id.Should().Be(saida.Id.Value);
        movimento.Tipo.Should().Be(TipoMovimentoEmpresa.EmUso);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_TransferenciaPropriaVigente_Deve_TrazerASaidaEAEntradaEmUso(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        await _api.CadastrarEmpresaAsync(transferencia.IdUsuario.Value, empresa with { Aliases = [origem.Saida.Descricao] });

        ListarMovimentosEmpresaDoMesResponse corpo = await _api.ListarMovimentosEmpresaComSucessoAsync(transferencia.IdUsuario.Value, origem.Saida.Data);

        corpo.Movimentos
            .Select(m => m.Transacao.Id)
            .Should()
            .BeEquivalentTo([transferencia.IdSaida.Value, transferencia.IdEntrada.Value]);
        corpo.Movimentos.Should().OnlyContain(m => m.Tipo == TipoMovimentoEmpresa.EmUso);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_AliasNovo_Deve_ReconhecerATransacaoJaImportada(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        AlterarEmpresaRequest alteracao,
        ExtratoDeTeste extrato)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await SincronizarAsync(idUsuario, extrato.Completo());
        TransacaoConta entrada = await ObterTransacaoContaAsync(idUsuario, extrato.Entrada);
        ListarMovimentosEmpresaDoMesResponse corpoAntes = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, entrada.Data);

        await _api.AlterarEmpresaComSucessoAsync(idUsuario, idEmpresa, alteracao with { Aliases = [entrada.Descricao] });
        ListarMovimentosEmpresaDoMesResponse corpoDepois = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, entrada.Data);

        corpoAntes.Movimentos.Should().BeEmpty();
        corpoDepois.Movimentos.Should().Equal(
            new ListarMovimentosEmpresaDoMesResponse.Movimento(
                idEmpresa,
                alteracao.RazaoSocial,
                TipoMovimentoEmpresa.Renda,
                MontarEsperada(entrada)));
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_AliasesDoMesmoTamanhoNoTexto_Deve_SerDaCadastradaPrimeiro(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest primeiraEmpresa,
        CadastrarEmpresaRequest segundaEmpresa,
        AlterarEmpresaRequest alteracao,
        ExtratoDeTeste extrato)
    {
        LancamentoConta linha = extrato.Entrada.ComTextos((TextoObrigatorio)"PIX ABC XYZ", contraparte: null);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        Guid idPrimeiraEmpresa = await _api.CadastrarEmpresaAsync(idUsuario, primeiraEmpresa);
        await _api.CadastrarEmpresaAsync(idUsuario, segundaEmpresa with { Aliases = ["ABC"] });
        // Alterada por último, a primeira continua vencendo: a ordem é a do cadastro, e não a da gravação.
        await _api.AlterarEmpresaComSucessoAsync(idUsuario, idPrimeiraEmpresa, alteracao with { Aliases = ["XYZ"] });
        await SincronizarAsync(idUsuario, extrato.ComEntrada(linha));

        ListarMovimentosEmpresaDoMesResponse corpo = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, linha.Data);

        corpo.Movimentos.Should().ContainSingle().Which.IdEmpresa.Should().Be(idPrimeiraEmpresa);
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaNoMes_Deve_TrazerApenasNoMesDela(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste extrato)
    {
        MesReferencia mesSaida = extrato.Saida.Data;
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await SincronizarAsync(idUsuario, extrato.ComSaida(empresa.MontarLinhaComCnpj(extrato.Saida, extrato.Saida.Data)));

        ListarMovimentosEmpresaDoMesResponse corpoMesSaida = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, mesSaida);
        ListarMovimentosEmpresaDoMesResponse corpoMesSeguinte = await _api.ListarMovimentosEmpresaComSucessoAsync(idUsuario, mesSaida.Posterior());

        corpoMesSaida.Movimentos.Should().ContainSingle();
        corpoMesSeguinte.Movimentos.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await _api.ListarMovimentosEmpresaAsync(idUsuario, mes: 13, ano: 0);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("mes", "ano");
    }

    private static ListarMovimentosEmpresaDoMesResponse.Transacao MontarEsperada(TransacaoConta transacao) =>
        new(transacao.Id.Value, transacao.IdConta.Value, transacao.Data, transacao.Valor, transacao.Descricao, transacao.Contraparte.Texto);

    private async Task SincronizarAsync(Guid idUsuario, Extrato extrato)
    {
        await _api.ResponderConexaoAsync(extrato);
        await _api.SincronizarComSucessoAsync(idUsuario);
    }

    private async Task<TransacaoConta> ObterTransacaoContaAsync(Guid idUsuario, LancamentoConta lancamento) =>
        (TransacaoConta)await _api.ObterTransacaoAsync(idUsuario, lancamento);
}
