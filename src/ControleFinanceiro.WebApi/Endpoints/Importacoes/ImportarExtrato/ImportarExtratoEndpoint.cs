using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Application.Despesas;
using ControleFinanceiro.Application.Importacoes;
using ControleFinanceiro.Domain.Categorias;
using ControleFinanceiro.Domain.Contas;
using ControleFinanceiro.Domain.Despesas;
using ControleFinanceiro.Domain.Importacoes;
using ControleFinanceiro.Domain.Shared;
using ControleFinanceiro.Domain.Transacoes;
using ControleFinanceiro.Domain.Usuarios;
using CSharpFunctionalExtensions;
using FastEndpoints;
using Microsoft.AspNetCore.Mvc;

namespace ControleFinanceiro.WebApi.Endpoints.Importacoes.ImportarExtrato;

/// <summary>
/// Lê o extrato da fonte da rota e o importa pelo <see cref="ImportacaoExtratoAppService"/>. A fonte cujo arquivo não
/// traz a conta é lido com o sufixo que o usuário informou. Nada é gravado quando a resposta é de erro.
/// </summary>
public sealed class ImportarExtratoEndpoint : Endpoint<ImportarExtratoRequest, ImportarExtratoResponse>
{
    /// <summary>
    /// O maior formulário que a rota lê: o arquivo no tamanho máximo do validator, com folga para o outro campo e
    /// os cabeçalhos do multipart.
    /// </summary>
    public const long TamanhoMaximoFormulario = ImportarExtratoValidator.TamanhoMaximoArquivo + 1024 * 1024;

    private readonly IUsuarioAtual _usuarioAtual;
    private readonly LeituraExtratoAppService _leituraExtratoAppService;
    private readonly ImportacaoExtratoAppService _importacaoExtratoAppService;
    private readonly CandidatosPagamentoFaturaAppService _candidatosPagamentoFaturaAppService;

    public ImportarExtratoEndpoint(
        IUsuarioAtual usuarioAtual,
        LeituraExtratoAppService leituraExtratoAppService,
        ImportacaoExtratoAppService importacaoExtratoAppService,
        CandidatosPagamentoFaturaAppService candidatosPagamentoFaturaAppService)
    {
        _usuarioAtual = usuarioAtual;
        _leituraExtratoAppService = leituraExtratoAppService;
        _importacaoExtratoAppService = importacaoExtratoAppService;
        _candidatosPagamentoFaturaAppService = candidatosPagamentoFaturaAppService;
    }

    public override void Configure()
    {
        Post("usuarios/{idUsuario}/importacoes/extratos/{fonte}");
        AllowFileUploads();
        AllowAnonymous();

        // Sem o limite na rota, o formulário é lido inteiro, e acima de 64 KB guardado em disco, antes de o validator
        // recusar o arquivo. Acima do limite, a leitura para e a resposta é um 400 geral, sem chegar ao validator.
        Options(rota => rota.WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = TamanhoMaximoFormulario }));
    }

    public override async Task HandleAsync(ImportarExtratoRequest req, CancellationToken ct)
    {
        IdUsuario idUsuario = _usuarioAtual.Id;
        FonteImportacao fonte = FonteImportacao.FromValue(req.Fonte);

        await LerAsync(fonte, req, ct)
            .Bind(extrato => _importacaoExtratoAppService
                .ImportarAsync(idUsuario, fonte, extrato, ct)
                .MapError(Falha.DeDominio))
            .Map(importado => ResponderAsync(importado, ct))
            .Match(
                resposta => Send.OkAsync(resposta, ct),
                falha => EnviarFalhaAsync(fonte, falha, ct));
    }

    /// <param name="req">Já validada: traz o sufixo quando a fonte pede.</param>
    private async Task<Result<ExtratoArquivo, Falha>> LerAsync(FonteImportacao fonte, ImportarExtratoRequest req, CancellationToken ct)
    {
        await using Stream conteudo = req.Arquivo!.OpenReadStream();

        return await _leituraExtratoAppService
            .LerAsync(fonte, conteudo, SufixoFonte(fonte, req), ct)
            .MapError(Falha.ArquivoInvalido);
    }

    /// <summary>O validator já garantiu o sufixo na fonte de conta informada; nos outros, ele não vale.</summary>
    private static Maybe<SufixoConta> SufixoFonte(FonteImportacao fonte, ImportarExtratoRequest req)
    {
        return FonteImportacao.ExtratosContaInformada.Contains(fonte)
            ? (SufixoConta)req.SufixoConta
            : Maybe<SufixoConta>.None;
    }

    /// <summary>Os candidatos saem depois do commit, que o <see cref="ImportacaoExtratoAppService.ImportarAsync"/> já fez.</summary>
    private async Task<ImportarExtratoResponse> ResponderAsync(ExtratoImportadoDto importado, CancellationToken ct)
    {
        IReadOnlyList<CandidatoPagamentoFaturaDto> candidatos = await _candidatosPagamentoFaturaAppService.ListarCandidatosExtratoAsync(importado, ct);

        return new ImportarExtratoResponse(
            importado.IdImportacao,
            importado.IdConta,
            importado.Lidas,
            importado.Novas,
            importado.JaExistentes,
            importado.BeneficiariosSemAlias,
            importado.PeriodoNaoImportado.Map(p => new ImportarExtratoResponse.Periodo(p.Inicio, p.Fim)).GetValueOrDefault(),
            importado.SomaPeriodo.IsFailure ? importado.SomaPeriodo.Error : null,
            candidatos.Select(Responder).ToArray());
    }

    private static ImportarExtratoResponse.CandidatoPagamentoFaturaResponse Responder(CandidatoPagamentoFaturaDto candidatoDto)
    {
        CandidatoPagamentoFatura candidato = candidatoDto.Candidato;

        return new ImportarExtratoResponse.CandidatoPagamentoFaturaResponse(
            candidato.IdSaida.Value,
            candidatoDto.Saida.Data,
            candidato.IdCartao.Value,
            candidato.FaturaCartaoAberta.Fatura.Banco.Name,
            candidato.FaturaCartaoAberta.Vencimento.Mes.Ano,
            candidato.FaturaCartaoAberta.Vencimento.Mes.Mes,
            candidato.FaturaCartaoAberta.Vencimento,
            candidato.FaturaCartaoAberta.Total);
    }

    private async Task EnviarFalhaAsync(FonteImportacao fonte, Falha falha, CancellationToken ct)
    {
        switch (falha)
        {
            case Falha.Arquivo(string mensagem):
                await EnviarArquivoInvalidoAsync(mensagem, ct);
                break;

            // A conta vem do sufixo quando o usuário o informou, e do arquivo nas outras fontes.
            case Falha.Dominio(ErroContaDeOutroTipo erro) when FonteImportacao.ExtratosContaInformada.Contains(fonte):
                AddError(r => r.SufixoConta, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            case Falha.Dominio(ErroContaDeOutroTipo erro):
                AddError(r => r.Arquivo, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status409Conflict, ct);
                break;

            // Na fonte de conta informada, o sufixo digitado é a causa provável da conta não cadastrada.
            case Falha.Dominio(ErroContaNaoResolvida erro) when FonteImportacao.ExtratosContaInformada.Contains(fonte):
                AddError(r => r.SufixoConta, erro.Descricao);
                await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
                break;

            case Falha.Dominio(ErroContaNaoResolvida erro):
                await EnviarArquivoInvalidoAsync(erro.Descricao, ct);
                break;

            case Falha.Dominio(ErroIdentificadorRepetido erro):
                await EnviarArquivoInvalidoAsync(erro.Descricao, ct);
                break;

            // Nenhum leitor de extrato preenche a categoria do banco hoje; o case evita o 500 numa fonte futura que preencha.
            case Falha.Dominio(ErroCategoriasBancoNaoResolvidas erro):
                await EnviarArquivoInvalidoAsync(erro.Descricao, ct);
                break;

            // ErroOrigemNaoPertenceAoUsuario é bug de quem escolheu a conta, e cai aqui: 500. A mensagem leva só o
            // código, e não a descrição, que vai para o log.
            case Falha.Dominio(Erro erro):
                throw new InvalidOperationException($"Erro de domínio sem status mapeado: {erro.Codigo}");

            default:
                throw new InvalidOperationException($"Falha sem status mapeado: {falha.GetType().Name}");
        }
    }

    private async Task EnviarArquivoInvalidoAsync(string mensagem, CancellationToken ct)
    {
        AddError(r => r.Arquivo, mensagem);
        await Send.ErrorsAsync(StatusCodes.Status422UnprocessableEntity, ct);
    }

    /// <summary>
    /// O que interrompe a importação, num tipo só para a cadeia: o arquivo que o leitor recusou, inclusive pelo saldo
    /// que não fecha (mensagem em texto), e os erros tipados do domínio.
    /// </summary>
    private abstract record Falha
    {
        public static Falha ArquivoInvalido(FalhaLeituraArquivo falha) => new Arquivo(falha.Mensagem);

        public static Falha DeDominio(Erro erro) => new Dominio(erro);

        public sealed record Arquivo(string Mensagem) : Falha;

        public sealed record Dominio(Erro Erro) : Falha;
    }
}
