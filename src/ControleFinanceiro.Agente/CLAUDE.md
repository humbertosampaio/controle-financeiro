@../ControleFinanceiro.Application/IA/CLAUDE.md

# Agente de conciliação

As regras importadas acima valem para tudo que vai à Claude API. Como rodar: `docs/agente-conciliacao.md`.

- **Os dados chegam só pelo servidor MCP publicado.** Nada de serviço da Application, Persistence ou Importação (`AgenteArquiteturaTests`).
- **Lista fechada para o modelo:** só as listagens do `FerramentasPermitidas.Leitura` e as ferramentas locais, e a conversa executa só elas; a `prever_vinculo` e o gabarito só o agente chama, e o resultado não vai ao modelo. Só entra ferramenta `ReadOnly` do servidor, nunca `confirmar_*`.
- **Só o código do agente grava, depois da conversa**, na `Vinculacao/`, da qual `Conversa`, `Ferramentas` e `Avaliacao` não dependem. O limiar não vai ao prompt.
- **Só a `ConversaConciliacao` fala com o modelo**, e só o `DependencyInjection` conhece o SDK da Anthropic. Listagem que falha encerra a conversa, e exceção de ferramenta local vira resposta fixa, nunca a mensagem.
- **Ferramenta local devolve tipo de saída**, sem texto livre: a recusa é um `MotivoRecusaSugestao`, e a `SugestaoVinculo` nunca volta ao modelo.
- **A chave fica nos User Secrets do host**, validada na partida, sem o valor em mensagem ou log.
- **O host escolhe o destino** da sugestão (`IDestinoSugestoes`) e do vínculo (`IDestinoVinculos`).
