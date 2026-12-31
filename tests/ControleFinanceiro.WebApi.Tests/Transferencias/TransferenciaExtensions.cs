using ControleFinanceiro.Domain.Shared.ValueObjects;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using ControleFinanceiro.WebApi.Tests.Eventos;
using ControleFinanceiro.WebApi.Tests.Importacoes;
using ControleFinanceiro.WebApi.Tests.Infraestrutura;
using System.Net;

namespace ControleFinanceiro.WebApi.Tests.Transferencias;

/// <summary>A transferência entre contas próprias pela importação dos extratos, compartilhada pelos testes dela.</summary>
internal static class TransferenciaExtensions
{
    extension(ExtratoDeTeste origem)
    {
        /// <summary>A saída do extrato com o nome do usuário no texto, como o Pix para outra conta dele.</summary>
        public LancamentoConta MontarSaidaTransferencia(CadastrarUsuarioRequest cadastro) =>
            origem.Saida.ComTextos((TextoObrigatorio)$"PIX {cadastro.Nome}", contraparte: null);
    }

    extension(ApiComPostgresFixture api)
    {
        /// <summary>Processa sem deixar mensagem pendente, para a falha do tratador não passar por falta de transferência.</summary>
        public async Task SincronizarEProcessarAsync(Guid idUsuario)
        {
            await api.SincronizarComSucessoAsync(idUsuario);
            await api.ProcessarOutboxAsync();
            (await api.ObterTodosAsync(db => db.MensagensOutbox)).Should().OnlyContain(m => m.FoiProcessada);
        }

        /// <summary>
        /// Cadastra o usuário e importa a saída com o nome dele e a entrada do mesmo dia na outra conta: o par conclusivo,
        /// gravado como a única transferência.
        /// </summary>
        public async Task<TransferenciaPropria> CadastrarETransferirAsync(
            CadastrarUsuarioRequest cadastro,
            ExtratoDeTeste origem,
            ExtratoDeTeste destino)
        {
            LancamentoConta saida = origem.MontarSaidaTransferencia(cadastro);
            Guid idUsuario = await api.CadastrarUsuarioAsync(cadastro);
            await api.ResponderDuasConexoesAsync(
                origem.ComSaida(saida),
                destino.ComEntrada(saida.MontarEntradaTransferencia(diasDepois: 0)));
            await api.SincronizarEProcessarAsync(idUsuario);

            return (await api.ObterTransferenciasAsync()).Should().ContainSingle().Subject;
        }

        public Task<HttpResponseMessage> DesfazerTransferenciaAsync(Guid idUsuario, Guid idTransferenciaPropria) =>
            api.CriarCliente(idUsuario).DeleteAsync(new Uri($"/api/usuarios/{idUsuario}/transferencias-proprias/{idTransferenciaPropria}", UriKind.Relative));

        public async Task DesfazerTransferenciaComSucessoAsync(TransferenciaPropria transferencia)
        {
            using HttpResponseMessage resposta = await api.DesfazerTransferenciaAsync(transferencia.IdUsuario.Value, transferencia.Id.Value);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        public Task<List<TransferenciaPropria>> ObterTransferenciasAsync() => api.ObterTodosAsync(db => db.TransferenciasProprias);

        public async Task<TransacaoConta> ObterTransacaoContaAsync(IdTransacao idTransacao) =>
            (await api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Single(t => t.Id == idTransacao);
    }
}
