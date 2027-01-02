using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Transferencias;
using ControleFinanceiro.Tests.Shared.Api.Eventos;
using ControleFinanceiro.Tests.Shared.Api.Importacoes;
using ControleFinanceiro.Tests.Shared.Api.Infraestrutura;
using ControleFinanceiro.Tests.Shared.Transacoes;
using ControleFinanceiro.WebApi.Endpoints.Usuarios.Cadastrar;
using System.Net;

namespace ControleFinanceiro.Tests.Shared.Api.Transferencias;

/// <summary>A transferência entre contas próprias pela importação dos extratos, compartilhada pelos testes dela.</summary>
public static class TransferenciaExtensions
{
    extension(ExtratoDeTeste origem)
    {
        /// <summary>
        /// A saída do extrato como o Pix do usuário para a conta dele no <paramref name="destino"/>, com ele como contraparte.
        /// </summary>
        public LancamentoConta MontarSaidaTransferencia(ExtratoDeTeste destino) => origem.Saida.ComContrapartePropriaEm(destino.Banco);

        /// <summary>
        /// A entrada da transferência que saiu do extrato, como o outro banco a lança, tantos dias depois (negativo, antes), com
        /// o usuário como contraparte.
        /// </summary>
        public LancamentoConta MontarEntradaTransferencia(LancamentoConta saida, int diasDepois) =>
            saida.MontarEntradaTransferencia(diasDepois).ComContrapartePropriaEm(origem.Banco);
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
        /// Cadastra o usuário e importa a saída e a entrada do mesmo dia na outra conta, cada uma com ele como contraparte: o par
        /// conclusivo, gravado como a única transferência.
        /// </summary>
        public async Task<TransferenciaPropria> CadastrarETransferirAsync(
            CadastrarUsuarioRequest cadastro,
            ExtratoDeTeste origem,
            ExtratoDeTeste destino)
        {
            LancamentoConta saida = origem.MontarSaidaTransferencia(destino);
            Guid idUsuario = await api.CadastrarUsuarioAsync(cadastro);
            await api.ResponderDuasConexoesAsync(
                origem.ComSaida(saida),
                destino.ComEntrada(origem.MontarEntradaTransferencia(saida, diasDepois: 0)));
            await api.SincronizarEProcessarAsync(idUsuario);

            return (await api.ObterTransferenciasAsync()).Should().ContainSingle().Subject;
        }

        public Task<HttpResponseMessage> DesfazerTransferenciaAsync(Guid idUsuario, Guid idTransferenciaPropria) =>
            api.CriarCliente(idUsuario).DeleteAsync(new Uri($"/api/transferencias-proprias/{idTransferenciaPropria}", UriKind.Relative));

        public async Task DesfazerTransferenciaComSucessoAsync(TransferenciaPropria transferencia)
        {
            using HttpResponseMessage resposta = await api.DesfazerTransferenciaAsync(transferencia.IdUsuario.Value, transferencia.Id.Value);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        public Task<HttpResponseMessage> RefazerTransferenciaAsync(Guid idUsuario, Guid idTransferenciaPropria)
        {
            return api.CriarCliente(idUsuario).PutAsync(
                new Uri($"/api/transferencias-proprias/{idTransferenciaPropria}", UriKind.Relative),
                content: null);
        }

        public Task<List<TransferenciaPropria>> ObterTransferenciasAsync() => api.ObterTodosAsync(db => db.TransferenciasProprias);

        public async Task<TransacaoConta> ObterTransacaoContaAsync(IdTransacao idTransacao) =>
            (await api.ObterTodosAsync(db => db.Transacoes.OfType<TransacaoConta>())).Single(t => t.Id == idTransacao);
    }
}
