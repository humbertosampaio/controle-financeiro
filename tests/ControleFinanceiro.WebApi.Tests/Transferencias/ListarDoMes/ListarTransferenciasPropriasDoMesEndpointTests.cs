using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Api.AutoFixture;
using ControleFinanceiro.Tests.Shared.Api.Despesas.VincularTransacao;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Api.Transferencias;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Empresas.Cadastrar;
using ControleFinanceiro.WebApi.Endpoints.Transferencias.ListarDoMes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;
using System.Net.Http.Json;

namespace ControleFinanceiro.WebApi.Tests.Transferencias.ListarDoMes;

[Collection(ApiCollection.Nome)]
public sealed class ListarTransferenciasPropriasDoMesEndpointTests : IAsyncLifetime
{
    private readonly ApiComPostgresFixture _api;

    public ListarTransferenciasPropriasDoMesEndpointTests(ApiComPostgresFixture api)
    {
        _api = api;
    }

    public Task InitializeAsync() => _api.ResetarBancoAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory, ApiAutoData]
    public async Task Get_Quando_ParConclusivo_Deve_TrazerApenasComoTransferencia(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        TransacaoConta saida = await _api.ObterTransacaoContaAsync(transferencia.IdSaida);
        TransacaoConta entrada = await _api.ObterTransacaoContaAsync(transferencia.IdEntrada);

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(transferencia.IdUsuario.Value, saida.Data);

        corpo.TransferenciasProprias.Should().Equal(new ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria(
            transferencia.Id.Value,
            saida.ValorAbsoluto,
            MontarEsperada(saida),
            MontarEsperada(entrada)));
        corpo.Candidatos.Should().BeEmpty();
        corpo.Desfeitas.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_ParConclusivoSemRegistro_Deve_NaoTrazerNemComoCandidato(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saida = origem.MontarSaidaTransferencia(destino);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saida),
            destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0)));
        await _api.SincronizarComSucessoAsync(idUsuario);

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(idUsuario, saida.Data);

        corpo.TransferenciasProprias.Should().BeEmpty();
        corpo.Candidatos.Should().BeEmpty();

        // Sem registrar a transferência aqui, o par não seria conclusivo, e o teste passaria à toa.
        await _api.ProcessarOutboxAsync();
        (await _api.ObterTransferenciasAsync()).Should().ContainSingle();
    }

    // A saída sem o banco e a entrada sem a titularidade: a resposta diz o que faltou em cada uma.
    [Theory, ApiAutoData]
    public async Task Get_Quando_FaltaDadoNaSaidaENaEntrada_Deve_TrazerComoCandidatoComOsFatos(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        LancamentoConta lancamentoVespera)
    {
        LancamentoConta saidaSemBanco = origem.Saida.ComContraparte(Contraparte.DeMesmaTitularidade(origem.Saida.Contraparte.Texto, ispb: null));
        LancamentoConta entradaSemTitularidade = lancamentoVespera
            .NaContaComValor(saidaSemBanco.Data.AddDays(-1), decimal.Abs(saidaSemBanco.Valor));
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(origem.ComSaida(saidaSemBanco), destino.ComEntrada(entradaSemTitularidade));
        await _api.SincronizarEProcessarAsync(idUsuario);
        TransacaoConta saida = (TransacaoConta)await _api.ObterTransacaoAsync(idUsuario, saidaSemBanco);
        TransacaoConta entrada = (TransacaoConta)await _api.ObterTransacaoAsync(idUsuario, entradaSemTitularidade);

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(idUsuario, saida.Data);

        corpo.TransferenciasProprias.Should().BeEmpty();
        corpo.Candidatos.Should().Equal(new ListarTransferenciasPropriasDoMesResponse.Candidato(
            saida.ValorAbsoluto,
            MontarEsperada(saida),
            MontarEsperada(entrada),
            EhParUnico: true,
            EvidenciaSaida: EvidenciaContaPropria.BancoNaoInformado,
            EvidenciaEntrada: EvidenciaContaPropria.TitularidadeNaoInformada,
            TemMesmaData: false));
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaEmpataComDuasEntradas_Deve_TrazerOsCandidatosPelaDataDaEntrada(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino,
        LancamentoConta lancamentoMesmaData,
        LancamentoConta lancamentoVespera)
    {
        LancamentoConta saidaComprovada = origem.MontarSaidaTransferencia(destino);
        decimal valor = decimal.Abs(saidaComprovada.Valor);
        LancamentoConta entradaMesmaData = lancamentoMesmaData.NaContaComValor(saidaComprovada.Data, valor);
        LancamentoConta entradaVespera = lancamentoVespera.NaContaComValor(saidaComprovada.Data.AddDays(-1), valor);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saidaComprovada),
            destino.ComEntradas(entradaMesmaData, entradaVespera));
        await _api.SincronizarEProcessarAsync(idUsuario);
        TransacaoConta saida = (TransacaoConta)await _api.ObterTransacaoAsync(idUsuario, saidaComprovada);
        TransacaoConta transacaoMesmaData = (TransacaoConta)await _api.ObterTransacaoAsync(idUsuario, entradaMesmaData);
        TransacaoConta transacaoVespera = (TransacaoConta)await _api.ObterTransacaoAsync(idUsuario, entradaVespera);

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(idUsuario, saida.Data);

        corpo.TransferenciasProprias.Should().BeEmpty();
        corpo.Candidatos.Should().Equal(
            new ListarTransferenciasPropriasDoMesResponse.Candidato(
                saida.ValorAbsoluto,
                MontarEsperada(saida),
                MontarEsperada(transacaoVespera),
                EhParUnico: false,
                EvidenciaSaida: EvidenciaContaPropria.Comprovada,
                EvidenciaEntrada: EvidenciaContaPropria.TitularidadeNaoInformada,
                TemMesmaData: false),
            new ListarTransferenciasPropriasDoMesResponse.Candidato(
                saida.ValorAbsoluto,
                MontarEsperada(saida),
                MontarEsperada(transacaoMesmaData),
                EhParUnico: false,
                EvidenciaSaida: EvidenciaContaPropria.Comprovada,
                EvidenciaEntrada: EvidenciaContaPropria.TitularidadeNaoInformada,
                TemMesmaData: true));
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_EntradaNoMesAnterior_Deve_TrazerOCandidatoApenasNoMesDaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        MesReferencia mesSaida = origem.Saida.Data;
        LancamentoConta saidaPrimeiroDia = origem.Saida.NaContaComValor(mesSaida.Inicio, origem.Saida.Valor);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saidaPrimeiroDia),
            destino.ComEntrada(saidaPrimeiroDia.MontarEntradaTransferencia(diasDepois: -1)));
        await _api.SincronizarEProcessarAsync(idUsuario);

        ListarTransferenciasPropriasDoMesResponse corpoMesSaida = await ListarComSucessoAsync(idUsuario, mesSaida);
        ListarTransferenciasPropriasDoMesResponse corpoMesEntrada = await ListarComSucessoAsync(idUsuario, mesSaida.Anterior());

        corpoMesSaida.Candidatos.Should().ContainSingle();
        corpoMesEntrada.Candidatos.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_EntradaDaTransferenciaNoMesAnterior_Deve_TrazerATransferenciaApenasNoMesDaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        MesReferencia mesSaida = origem.Saida.Data;
        LancamentoConta saidaPrimeiroDia = origem.MontarSaidaTransferencia(destino).NaContaComValor(mesSaida.Inicio, origem.Saida.Valor);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saidaPrimeiroDia),
            destino.ComEntrada(origem.MontarEntradaTransferencia(saidaPrimeiroDia, diasDepois: -1)));
        await _api.SincronizarEProcessarAsync(idUsuario);

        ListarTransferenciasPropriasDoMesResponse corpoMesSaida = await ListarComSucessoAsync(idUsuario, mesSaida);
        ListarTransferenciasPropriasDoMesResponse corpoMesEntrada = await ListarComSucessoAsync(idUsuario, mesSaida.Anterior());

        corpoMesSaida.TransferenciasProprias.Should().ContainSingle();
        corpoMesEntrada.TransferenciasProprias.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_TransferenciaDeOutroMes_Deve_NaoTrazer(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        MesReferencia mesSaida = origem.Saida.Data;

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(
            transferencia.IdUsuario.Value,
            mesSaida.Posterior());

        corpo.TransferenciasProprias.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_TransferenciaDesfeita_Deve_TrazerApenasComoDesfeitaNoMesDaSaida(
        CadastrarUsuarioRequest cadastro,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        TransferenciaPropria transferencia = await _api.CadastrarETransferirAsync(cadastro, origem, destino);
        TransacaoConta saida = await _api.ObterTransacaoContaAsync(transferencia.IdSaida);
        TransacaoConta entrada = await _api.ObterTransacaoContaAsync(transferencia.IdEntrada);
        await _api.DesfazerTransferenciaComSucessoAsync(transferencia);

        MesReferencia mesSaida = saida.Data;

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(transferencia.IdUsuario.Value, mesSaida);
        ListarTransferenciasPropriasDoMesResponse corpoMesPosterior = await ListarComSucessoAsync(
            transferencia.IdUsuario.Value,
            mesSaida.Posterior());

        corpoMesPosterior.Desfeitas.Should().BeEmpty();
        corpo.Desfeitas.Should().Equal(new ListarTransferenciasPropriasDoMesResponse.TransferenciaPropria(
            transferencia.Id.Value,
            saida.ValorAbsoluto,
            MontarEsperada(saida),
            MontarEsperada(entrada)));
        corpo.TransferenciasProprias.Should().BeEmpty();
        corpo.Candidatos.Should().BeEmpty();
    }

    // Sem a empresa, o par seria conclusivo, e o worker o gravaria.
    [Theory, ApiAutoData]
    public async Task Get_Quando_SaidaParaEmpresaDoUsuario_Deve_NaoTrazerNemComoCandidato(
        CadastrarUsuarioRequest cadastro,
        CadastrarEmpresaRequest empresa,
        ExtratoDeTeste origem,
        ExtratoDeTeste destino)
    {
        LancamentoConta saidaComprovada = origem.MontarSaidaTransferencia(destino);
        LancamentoConta saidaEmpresa = saidaComprovada
            .ComTextos((TextoObrigatorio)$"{saidaComprovada.Descricao} {empresa.Cnpj}", contraparte: null)
            .ComContrapartePropriaEm(destino.Banco);
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);
        await _api.CadastrarEmpresaAsync(idUsuario, empresa);
        await _api.ResponderDuasConexoesAsync(
            origem.ComSaida(saidaEmpresa),
            destino.ComEntrada(origem.MontarEntradaTransferencia(saidaComprovada, diasDepois: 0)));
        await _api.SincronizarEProcessarAsync(idUsuario);

        ListarTransferenciasPropriasDoMesResponse corpo = await ListarComSucessoAsync(idUsuario, saidaEmpresa.Data);

        corpo.TransferenciasProprias.Should().BeEmpty();
        corpo.Candidatos.Should().BeEmpty();
    }

    [Theory, ApiAutoData]
    public async Task Get_Quando_RequisicaoInvalida_Deve_RetornarErroEmCadaCampo(CadastrarUsuarioRequest cadastro)
    {
        Guid idUsuario = await _api.CadastrarUsuarioAsync(cadastro);

        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mes: 13, ano: 0);

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await resposta.CamposComErroAsync()).Should().BeEquivalentTo("mes", "ano");
    }

    private static ListarTransferenciasPropriasDoMesResponse.Transacao MontarEsperada(TransacaoConta transacao) =>
        new(transacao.Id.Value, transacao.IdConta.Value, transacao.Data, transacao.Descricao, transacao.Contraparte.Texto);

    private async Task<ListarTransferenciasPropriasDoMesResponse> ListarComSucessoAsync(Guid idUsuario, MesReferencia mesReferencia)
    {
        using HttpResponseMessage resposta = await ListarAsync(idUsuario, mesReferencia.Mes, mesReferencia.Ano);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);

        return (await resposta.Content.ReadFromJsonAsync<ListarTransferenciasPropriasDoMesResponse>())!;
    }

    private Task<HttpResponseMessage> ListarAsync(Guid idUsuario, int mes, int ano) =>
        _api.CriarCliente(idUsuario).GetAsync(new Uri($"/api/transferencias-proprias?ano={ano}&mes={mes}", UriKind.Relative));
}
