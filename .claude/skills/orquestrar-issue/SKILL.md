---
name: orquestrar-issue
description: Conduz a execução de uma issue planejada do controle-financeiro, sem escrever código. Lê o plano publicado e as sub-issues, inicia uma sessão de implementação por etapa e uma de fechamento por PR, confere cada relatório por saída curta e registra o andamento na seção Execução do plano. Use quando o pedido for "/orquestrar-issue N" ou "orquestrar a issue N", depois da planejar-issue.
---

# orquestrar-issue

Leva uma issue de "plano aprovado" a "PRs das sub-issues mesclados", uma etapa por vez. **Não escreve código, não lê diff nem saída longa**: quem implementa são as sessões que ela inicia, e o que volta delas é um relatório curto. Assim a conversa da orquestradora fica pequena o bastante para acompanhar a issue inteira.

As sessões do ciclo e o que cada uma entrega estão no [manual](../../../docs/trabalhando-com-ia.md#ciclo-de-uma-issue).

Uma orquestradora por issue-pai, cobrindo todas as sub-issues. Valide que `<n>` é numérico antes de usá-lo em comando.

## 1. Ler o plano e as sub-issues, e só eles

```bash
gh api repos/{owner}/{repo}/issues/<n>/comments --paginate --jq '.[] | select(.body | startswith("<!-- plano -->")) | {id, body}'
gh api repos/{owner}/{repo}/issues/<n>/sub_issues --jq '.[] | {number, title, state}'
```

Leia o corpo de cada sub-issue aberta (`gh issue view <m> --json number,title,body`): cada etapa é uma seção `#### <k>. <título>` dela. Não leia os demais comentários da issue, o código nem o histórico: a orquestradora sabe o que o plano e as sub-issues dizem e o que os relatórios contam.

Num plano sem sub-issues, `<m>` é o próprio `<n>`, e as etapas (1, 2, …) estão no comentário do plano.

Sem comentário de plano, ou sem a seção **Execução** nele, pare e sugira a `planejar-issue`.

## 2. O id desta sessão

As sessões filhas mandam o relatório para o id `local_…` desta sessão. Ele aparece:

- no campo `startedBy` de qualquer sessão que esta iniciou, em `mcp__ccd_session_mgmt__list_sessions` com `linked: true`;
- na nota "Linked sessions now" que o app mantém na conversa, quando houver.

Antes da primeira sessão filha, nenhum dos dois existe: passe no prompt a palavra `startedBy` no lugar do id, e a `implementar-issue` procura a sessão que a iniciou. Depois do primeiro `start_session`, leia o id no `startedBy` da sessão nova e use-o daí em diante. Se não achar de nenhum jeito, pergunte ao dono.

## 3. Descobrir a próxima etapa

A tabela da Execução diz a situação de cada etapa. A próxima é a primeira `pendente` cuja sub-issue não depende de outra fora da `main` (seção "Depende de"). Outra issue em andamento no checkout, ou um arquivo em comum com ela, não bloqueia a etapa: se a issue puder seguir num worktree e o conflito esperado no merge for pequeno, siga, e só espere quando o conflito esperado for grande (o mesmo trecho reescrito pelas duas, uma migration concorrente). Se esta sessão estiver no checkout ocupado por outra issue, passe a vez (seção 9) para uma orquestradora num worktree próprio. Uma etapa ou um fechamento `em andamento`, com o relatório ausente ou também `em andamento`, é de uma sessão que ainda trabalha, ou que parou: confira em `list_sessions` (`linked: true`) antes de iniciar outra para ela. A etapa cuja sessão parou, ou relatada como `parada no passo <X>`, volta a `pendente`, com os commits que já tem, e a sessão nova retoma do primeiro passo sem commit.

Quando todas as etapas de uma sub-issue estão `concluída`, a próxima é o **fechamento** dela.

## 4. Antes de cada etapa, a pergunta ao dono

Leve ao dono, numa pergunta curta, o que o plano deixa em aberto para a etapa: a seção "Pergunte em vez de improvisar" que já dá para responder, uma escolha que o plano adiou para ela. Sem nada em aberto, pergunte só se pode iniciar.

Grave a resposta em **Respostas por etapa** (seção 7) antes de iniciar a sessão: a sessão filha lê o plano, não esta conversa.

## 5. Iniciar a sessão

Uma de cada vez: as etapas de uma sub-issue na mesma branch, e todas as sessões na mesma pasta. As filhas herdam a pasta desta sessão, por isso a orquestradora precisa rodar na pasta da issue: o worktree dela, quando houver, ou o checkout original. Inicie-a no turno da resposta do dono, por `mcp__ccd_session__start_session`:

- `initiation: "user_asked"`, `context: "fresh"`, `use_worktree: false` (numa sessão em worktree, a filha nasce nesse mesmo worktree);
- `effort: "medium"`, nas etapas e no fechamento. O app não aceita um nível acima do desta sessão: se ela estiver abaixo de Medium, avise o dono antes de iniciar a filha;
- `title`: `#<m> etapa <k>/<total de etapas>, passos <p>-<total de passos>/<total de passos>` ou `#<m> fechamento`, também no cartão. O intervalo são os passos que a sessão vai fazer, e o número depois da barra é sempre o total: `#352 etapa 2/3, passos 1-4/4` no começo, `#352 etapa 1/3, passos 2-5/5` na retomada, `#352 etapa 1/3, passo 5/5` quando só falta o último e `#352 etapa 1/3, gates` quando os passos acabaram e faltam só os gates e o relatório. O total de etapas é o da sub-issue, com as acrescentadas depois do plano;
- `prompt`, e nada além dele:
  - etapa: `/implementar-issue <m> etapa <k> orquestradora <id>`;
  - fechamento: `/revisar-mudanca <m> orquestradora <id>`;
- `background`: uma frase fixa, sem resumo do plano: "Etapa <k> da issue #<m>, conduzida pela orquestradora da issue #<n>; o briefing está publicado no GitHub, no plano e na sub-issue."

Se faltar à sessão algo para trabalhar, a falta é do plano: corrija a Execução ou peça ao dono a resposta, nunca complete pelo prompt.

O app recusa iniciar sessão num turno aberto pela mensagem de outra sessão. Se recusar, proponha-a como cartão (`initiation: "own_initiative"`, mesmo prompt) e diga ao dono que ela espera o clique dele.

Fora do app desktop, mostre o comando para o dono abrir num terminal novo:

```bash
claude --effort medium "/implementar-issue <m> etapa <k> orquestradora <id>"
```

Registre a etapa como `em andamento`, com o nome da sessão, na Execução.

## 6. Conferir o relatório

A sessão filha grava o relatório em `.claude/relatorios/<m>-etapa-<k>.md` e manda uma mensagem curta cuja primeira linha é a conclusão. **Não aceite sem conferir**, e só por saída curta:

```bash
git log --oneline origin/main..HEAD
git status --short
dotnet build ControleFinanceiro.slnx -v q 2>&1 | tail -n 3
dotnet test ControleFinanceiro.slnx --no-build --filter "FullyQualifiedName!~ControleFinanceiro.WebApi.Tests&FullyQualifiedName!~ControleFinanceiro.Mcp.Tests" 2>&1 | grep -iE "passed!|failed!|aprovado!|com falha!"
```

- os commits batem com os passos da etapa, um por passo, mais os de refino que o relatório lista;
- `git status --short` vazio;
- build sem erro e testes passando (só a contagem).

Etapa que só toca instruções e scripts do harness dispensa o build e os testes do .NET, como na [`implementar-issue`](../implementar-issue/SKILL.md#5-gates-da-etapa): confira os commits, o `git status` e a linha de gates do relatório.

Do relatório, leia a conclusão, os gates, as compactações, os desvios, as perguntas ao dono e o que ficou em aberto. Não abra o diff nem peça a saída inteira de um comando: o que a conferência não explica volta para a sessão.

Algo errado volta **para a mesma sessão**, por `SendMessage` com o id `local_…` dela, dizendo o que não bateu. A orquestradora não corrige: a sessão corrige, atualiza o relatório e manda outra mensagem curta.

Com a conferência em ordem e a etapa registrada na Execução, arquive a sessão filha (`mcp__ccd_session_mgmt__archive_session`, com o id `local_…` dela): o dono pediu isso em regra, e o relatório já está no arquivo e no plano. Se ela roda num worktree, copie antes os relatórios dele (`.claude/relatorios/<m>-*.md`) para a mesma pasta do checkout original: eles estão fora do git e podem se perder ao arquivar. Se o app não deixar arquivar agora (a sessão ainda está trabalhando, ou a chamada é recusada), arquive-a no turno em que iniciar a próxima sessão, antes do `start_session`.

## 7. Registrar na Execução

Na Execução do comentário do plano só a orquestradora escreve, e o desenho acima dela nunca muda. Edite só o que vem depois de `## Execução`, num arquivo do diretório temporário da sessão:

```bash
gh api repos/{owner}/{repo}/issues/comments/<id-do-comentario> --jq .body > <arquivo-do-plano.md>
# edite só a seção Execução do arquivo
gh api repos/{owner}/{repo}/issues/comments/<id-do-comentario> -X PATCH -F body=@<arquivo-do-plano.md>
```

- **Situação**: a etapa em andamento, ou o que se espera (o dono, o CI).
- **Tabela de etapas**: situação (`pendente`, `em andamento`, `concluída`, com o número de compactações quando houver), commits (os hashes curtos) e a sessão.
- **Respostas por etapa**: a pergunta da seção 4 e a resposta do dono.
- **Desvios**: as linhas do relatório, na forma `O plano previa | O que ficou | Por quê | Decidido por`. O PR aponta para esta tabela.

A Execução (respostas e desvios) descreve só estrutura e regra: nunca valores, descrições nem nomes vindos de `dados/` ou colados no chat.

## 8. Fechamento e PR

O relatório do fechamento fica em `.claude/relatorios/<m>-fechamento.md`. Com o fechamento concluído, confira o merge por saída curta:

```bash
gh pr view <p> --json state,mergeCommit --jq '.state, .mergeCommit.oid'
```

Com `MERGED` e o hash do relatório, marque o fechamento na Execução, troque os commits das etapas pelos que o relatório lista como entraram na `main` (casando pelo assunto), acrescente aos Desvios os que ele traz, registre os commits da seção Refino dele, arquive a sessão de fechamento como na seção 6 e siga para a próxima sub-issue.

Com o fechamento `parado em <passo>`, confira em `list_sessions` (`linked: true`) que a sessão anterior parou (ela grava o relatório também enquanto espera o dono) e inicie outra sessão de fechamento como na seção 5, com o mesmo prompt: ela retoma pelo relatório, como no [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento).

## 9. Passar a vez

Uma orquestradora só conduz a issue inteira: conversa longa não é motivo para passar a vez, porque o estado está todo no plano. Ao receber o [aviso de contexto](../../../docs/harness.md#aviso-de-contexto) do harness, ponha a Execução em dia e continue; depois de uma compactação, releia o plano e as sub-issues abertas.

Passe a vez só quando a issue precisar seguir noutro worktree (seção 3): com a Execução em dia, inicie uma orquestradora nova como na [`planejar-issue` §6](../planejar-issue/SKILL.md#6-propor-a-orquestradora), com `use_worktree: true`, o prompt `/orquestrar-issue <n>` e o título `#<n> orquestradora`, e pare.
