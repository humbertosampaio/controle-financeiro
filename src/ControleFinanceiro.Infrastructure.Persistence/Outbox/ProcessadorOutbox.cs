using ControleFinanceiro.Application.Abstractions;
using ControleFinanceiro.Domain.Shared;
using CSharpFunctionalExtensions;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace ControleFinanceiro.Infrastructure.Persistence.Outbox;

/// <summary>
/// Trata uma mensagem pendente do outbox por chamada, num escopo de DI só dela. O efeito do tratador e a marca de
/// processada saem no mesmo commit, então não há mensagem tratada e não marcada.
/// </summary>
public sealed class ProcessadorOutbox
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly MensagemOutboxRepository _mensagemOutboxRepository;
    private readonly IEventDispatcher _eventDispatcher;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ProcessadorOutbox> _logger;

    public ProcessadorOutbox(
        IUnitOfWork unitOfWork,
        MensagemOutboxRepository mensagemOutboxRepository,
        IEventDispatcher eventDispatcher,
        TimeProvider timeProvider,
        ILogger<ProcessadorOutbox> logger)
    {
        _unitOfWork = unitOfWork;
        _mensagemOutboxRepository = mensagemOutboxRepository;
        _eventDispatcher = eventDispatcher;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Trata a próxima pendente abaixo do máximo de falhas: <see langword="true"/> quando a tratou e
    /// <see langword="false"/> quando não havia pendente. A falha do tratamento desfaz o efeito, soma uma falha e grava
    /// o tipo da exceção na mensagem, que é também o erro devolvido. O cancelamento pelo <paramref name="ct"/> não conta
    /// como falha.
    /// </summary>
    public async Task<Result<bool>> ProcessarProximaAsync(int falhasMaximas, CancellationToken ct)
    {
        await using IUnitOfWorkTransaction transacao = await _unitOfWork.BeginTransactionAsync(ct);

        Maybe<MensagemOutbox> proxima = await _mensagemOutboxRepository.ObterProximaPendenteAsync(falhasMaximas, ct);
        if (proxima.HasNoValue)
            return Result.Success(false);

        MensagemOutbox mensagem = proxima.Value;
        using Activity? atividade = OutboxTelemetria.IniciarProcessamento(mensagem);
        try
        {
            IDomainEvent evento = DomainEventSerializer.Deserialize(mensagem.Tipo, mensagem.Conteudo);

            // O tratador grava pelo mesmo IUnitOfWork do escopo: o commit dele entra na transação aberta acima.
            await _eventDispatcher.DispatchAsync(evento, ct);

            // Pelo commit da unidade de trabalho, e não pelo SaveChanges: o evento que o tratador registrou e não gravou
            // também vai para o outbox.
            mensagem.MarcarProcessada(_timeProvider.GetUtcNow());
            await _unitOfWork.CommitAsync(ct);
            await transacao.CommitAsync(ct);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            await transacao.RollbackAsync(CancellationToken.None);
            string erro = await RegistrarFalhaAsync(mensagem.Id, excecao, ct);
            atividade?.SetStatus(ActivityStatusCode.Error, erro);

            return Result.Failure<bool>(erro);
        }

        _logger.LogInformation("Mensagem {IdMensagem} do outbox processada.", mensagem.Id);

        return Result.Success(true);
    }

    /// <summary>
    /// Grava na mensagem só o tipo da exceção, e não a mensagem dela, que pode trazer texto do arquivo importado, e o
    /// devolve. Se a gravação também falhar, a mensagem fica pendente sem somar a falha.
    /// </summary>
    private async Task<string> RegistrarFalhaAsync(Guid idMensagem, Exception excecao, CancellationToken ct)
    {
        string erro = excecao.GetType().FullName ?? excecao.GetType().Name;
        _logger.LogWarning(excecao, "O processamento da mensagem {IdMensagem} do outbox falhou.", idMensagem);

        try
        {
            await _mensagemOutboxRepository.RegistrarFalhaAsync(idMensagem, erro, ct);
        }
        catch (Exception excecaoRegistro) when (excecaoRegistro is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogError(excecaoRegistro, "A falha da mensagem {IdMensagem} do outbox não foi registrada.", idMensagem);
        }

        return erro;
    }
}
