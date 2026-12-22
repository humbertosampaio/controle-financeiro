# Worker

Processo que trata as mensagens do outbox e sincroniza o Open Finance uma vez por dia, subido pelo AppHost depois da API (que aplica as migrations). O mecanismo dos eventos está nos [padrões de domínio, §6](../../docs/padroes-de-dominio.md#6-efeito-colateral-em-outro-agregado).

- **Tratador novo é só um `IEventHandler<T>` na Application**, em `<Area>/Eventos/`, com o sufixo `EventHandler`: a varredura do `AddApplication` o registra e o `EventDispatcher` o acha pelo tipo do evento. Nada muda aqui.
- **O tratador é idempotente.** A mensagem que falha volta a ser tratada, e uma fatura com dois cartões gera dois eventos; tratar de novo não pode mudar o resultado.
- **Uma mensagem por escopo de DI.** O `ProcessamentoOutboxWorker` abre um escopo para cada uma, e o `DbContext`, a transação e o usuário são dela. O tratador grava pelo `IUnitOfWork` do escopo, e o commit dele entra na transação que marca a mensagem como processada.
- **O usuário é o do evento ou o das opções.** O `EventDispatcher` define o `UsuarioAtualEscopo` pelo `IPertenceAoUsuario` antes de resolver os tratadores; sem isso, o filtro do usuário lança. O `SincronizacaoOpenFinanceWorker` o define pelo `SincronizacaoOpenFinance:IdUsuario`, do User Secrets do worker, como os secrets da Pluggy.
- **A sincronização não pede aprovação**: é código determinístico, e não o modelo, que decide gravar. A origem com pendência fica de fora, e cada recusa e cada aviso vão ao log como `Warning`, com o banco e o texto fixo.
- **O log, o `ultimo_erro` e as tags do span não levam texto da transação**: a mensagem guarda só o tipo da exceção, o span `ProcessarMensagem` leva só o `IdMensagem`, o `TipoEvento` e o tipo da exceção, e o tratador loga contagens, nunca descrição ou valor. A exceção vai inteira ao log local: tratador e domínio não põem descrição, valor nem texto da transação na mensagem de exceção, como o `ConciliacaoParcelasService`, que põe só o código do erro.
