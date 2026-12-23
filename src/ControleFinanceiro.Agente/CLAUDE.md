@../ControleFinanceiro.Application/IA/CLAUDE.md

# Agente de conciliação

As regras da saída para o modelo, importadas acima, valem para tudo que o agente manda à Claude API. Como rodar e a saída: [docs/agente-conciliacao.md](../../docs/agente-conciliacao.md).

- **Os dados chegam só pelo servidor MCP publicado.** O agente não usa serviço da Application, a Persistence nem a Importação: o `AgenteArquiteturaTests` confere.
- **Lista fechada.** O modelo recebe só as listagens do `FerramentasPermitidas.Leitura` e as ferramentas locais, e a conversa executa só elas; a `prever_vinculo` e o gabarito da avaliação são chamados pelo agente, e o resultado não vai ao modelo. Ferramenta nova na lista precisa ser `ReadOnly` no servidor, e nenhuma `confirmar_*` entra.
- **Só a `ConversaConciliacao` fala com o modelo**, e só o `DependencyInjection` conhece o SDK da Anthropic. Listagem que falha encerra a conversa, e exceção de ferramenta local vira resposta fixa, nunca a mensagem.
- **Ferramenta local devolve tipo de saída**, sem texto livre: a recusa é um `MotivoRecusaSugestao`, e a `SugestaoVinculo` nunca volta ao modelo.
- **A chave fica nos User Secrets do host**, validada na partida, sem o valor em mensagem ou log.
- **A sugestão vai à porta `IDestinoSugestoes`**; o host escolhe o destino.
