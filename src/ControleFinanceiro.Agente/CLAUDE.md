@../ControleFinanceiro.Application/IA/CLAUDE.md

# Agente de conciliação

As regras acima valem para o que vai à Claude API. Como rodar: `docs/agente-conciliacao.md`.

- **Os dados chegam só pelo servidor MCP publicado.** Nada de serviço da Application, Persistence ou Importação (`AgenteArquiteturaTests`).
- **Lista fechada para o modelo:** só as listagens do `FerramentasPermitidas.Leitura` e as ferramentas locais, e a conversa só executa essas; a `prever_vinculo` e o gabarito só o agente chama, sem ir ao modelo. Só entra ferramenta `ReadOnly` do servidor.
- **Só o código do agente grava, depois da conversa**, na `Vinculacao/`, da qual `Conversa`, `Ferramentas` e `Avaliacao` não dependem. O limiar não vai ao prompt. A `confirmar_vinculo` só leva a escolha do usuário.
- **Só a `ConversaConciliacao` fala com o modelo**, e só o `DependencyInjection` conhece o SDK da Anthropic. Listagem que falha encerra a conversa, e exceção de ferramenta local vira resposta fixa, nunca a mensagem.
- **Ferramenta local devolve tipo de saída**, sem texto livre: a recusa é um `MotivoRecusaSugestao`, e a `SugestaoVinculo` nunca volta ao modelo.
- **A chave fica nos User Secrets do host**, validada na partida, sem o valor em mensagem ou log.
- **O host escolhe o destino** (`IDestinoSugestoes`, `IDestinoVinculos`) e pergunta (`IConfirmacaoVinculo`).
