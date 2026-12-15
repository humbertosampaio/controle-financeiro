using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Usuarios;
using ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarExtrato;
using CSharpFunctionalExtensions;
using FastEndpoints;
using Microsoft.AspNetCore.Mvc;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.PreVisualizarExtrato;

/// <summary>
/// Lê o extrato no layout da rota, com o mesmo formulário e as mesmas regras da importação, e devolve o que o usuário
/// precisa resolver antes de importá-lo. Nada é gravado, e o arquivo não fica no servidor.
/// </summary>
public sealed class PreVisualizarExtratoEndpoint : Endpoint<ImportarExtratoRequest, PreVisualizarExtratoResponse>
{
    private readonly IUsuarioAtual _usuarioAtual;
    private readonly LeituraExtratoAppService _leituraExtratoAppService;
    private readonly PendenciasImportacaoAppService _pendenciasImportacaoAppService;

    public PreVisualizarExtratoEndpoint(
        IUsuarioAtual usuarioAtual,
        LeituraExtratoAppService leituraExtratoAppService,
        PendenciasImportacaoAppService pendenciasImportacaoAppService)
    {
        _usuarioAtual = usuarioAtual;
        _leituraExtratoAppService = leituraExtratoAppService;
        _pendenciasImportacaoAppService = pendenciasImportacaoAppService;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/importacoes/extratos/{layout}/previa");
        AllowFileUploads();
        AllowAnonymous();

        // O mesmo limite da importação, pelo mesmo motivo: sem ele, o formulário é lido inteiro antes do validator.
        Options(rota => rota.WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = ImportarExtratoEndpoint.TamanhoMaximoFormulario }));
    }

    public override async Task HandleAsync(ImportarExtratoRequest req, CancellationToken ct)
    {
        IdUsuario idUsuario = _usuarioAtual.Id;
        LayoutArquivoImportacao layout = LayoutArquivoImportacao.FromValue(req.Layout);

        await LerAsync(layout, req, ct)
            .Bind(extrato => PreVisualizarAsync(idUsuario, extrato, ct))
            .Match(
                resposta => Send.OkAsync(resposta, ct),
                falha => EnviarFalhaAsync(layout, falha, ct));
    }

    /// <param name="req">Já validada: traz o sufixo quando o layout pede.</param>
    private async Task<Result<ExtratoArquivo, Falha>> LerAsync(LayoutArquivoImportacao layout, ImportarExtratoRequest req, CancellationToken ct)
    {
        await using Stream conteudo = req.Arquivo!.OpenReadStream();

        return await _leituraExtratoAppService
            .LerAsync(layout, conteudo, SufixoDoLayout(layout, req), ct)
            .MapError(Falha.ArquivoInvalido);
    }

    /// <summary>O validator já garantiu o sufixo no layout de conta informada; nos outros, ele não vale.</summary>
    private static Maybe<SufixoConta> SufixoDoLayout(LayoutArquivoImportacao layout, ImportarExtratoRequest req)
    {
        return LayoutArquivoImportacao.ExtratosContaInformada.Contains(layout)
            ? (SufixoConta)req.SufixoConta
            : Maybe<SufixoConta>.None;
    }

    private async Task<Result<PreVisualizarExtratoResponse, Falha>> PreVisualizarAsync(IdUsuario idUsuario, Extrato extrato, CancellationToken ct)
    {
        return await _pendenciasImportacaoAppService
            .ListarDoExtratoAsync(idUsuario, extrato, ct)
            .Map(pendencias => Responder(extrato, pendencias))
            .MapError(Falha.DeDominio);
    }

    private static PreVisualizarExtratoResponse Responder(Extrato extrato, PendenciasExtratoDto pendencias)
    {
        PreVisualizarExtratoResponse.ContaArquivo conta = new(
            extrato.Banco,
            extrato.TipoConta,
            extrato.SufixoConta,
            pendencias.Conta.HasValue);

        return new PreVisualizarExtratoResponse(conta, pendencias.Beneficiarios.Select(a => a.TextoOriginal).ToList());
    }

    private async Task EnviarFalhaAsync(LayoutArquivoImportacao layout, Falha falha, CancellationToken ct)
    {
        switch (falha)
        {
            case Falha.Arquivo(string mensagem):
                AddError(r => r.Arquivo, mensagem);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            // A conta vem do sufixo quando o usuário o informou, e do arquivo nos outros layouts, como na importação.
            case Falha.Dominio(ErroContaDeOutroTipo erro) when LayoutArquivoImportacao.ExtratosContaInformada.Contains(layout):
                AddError(r => r.SufixoConta, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case Falha.Dominio(ErroContaDeOutroTipo erro):
                AddError(r => r.Arquivo, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case Falha.Dominio(Erro erro):
                throw new InvalidOperationException($"Erro de domínio sem status mapeado: {erro.Codigo}");

            default:
                throw new InvalidOperationException($"Falha sem status mapeado: {falha.GetType().Name}");
        }
    }

    /// <summary>
    /// O que interrompe a prévia, num tipo só para a cadeia: o arquivo que o leitor recusou, inclusive pelo saldo que
    /// não fecha (mensagem em texto), e a conta cadastrada com outro tipo.
    /// </summary>
    private abstract record Falha
    {
        public static Falha ArquivoInvalido(FalhaLeituraArquivo falha) => new Arquivo(falha.Mensagem);

        public static Falha DeDominio(Erro erro) => new Dominio(erro);

        public sealed record Arquivo(string Mensagem) : Falha;

        public sealed record Dominio(Erro Erro) : Falha;
    }
}
