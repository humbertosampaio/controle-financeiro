---
name: orquestrar-issue
description: Conduz uma issue não trivial do controle-financeiro do planejamento ao merge, sem escrever código. Inicia a sessão de planejamento quando ainda não há plano publicado, uma de implementação por etapa e uma de fechamento por PR, confere cada relatório por saída curta e registra o andamento na seção Execução do plano. Use quando o pedido for "/orquestrar-issue N", "orquestrar a issue N", "implementar a issue N" ou "planejar e implementar a issue N".
---

# orquestrar-issue

Leva uma issue de "problema descrito" a "PRs das sub-issues mesclados", uma sessão por vez: o planejamento, as etapas e os fechamentos. **Não planeja, não escreve código, não lê diff nem saída longa**: quem planeja e implementa são as sessões que ela inicia, e o que volta delas é um relatório curto. Assim a conversa da orquestradora fica pequena o bastante para acompanhar a issue inteira.

As sessões do ciclo e o que cada uma entrega estão no [manual](../../../docs/trabalhando-com-ia.md#ciclo-de-uma-issue).

É a sessão que o dono abre, e as outras são filhas diretas dela: nenhuma filha inicia outra sessão. Uma orquestradora por issue-pai, cobrindo todas as sub-issues. Valide que `<n>` é numérico antes de usá-lo em comando.

## 1. Ler a issue, o plano e as sub-issues, e só eles

```bash
gh issue view <n> --json number,title,body
gh api repos/{owner}/{repo}/issues/<n>/comments --paginate --jq '.[] | select(.body | startswith("<!-- plano -->")) | {id, body}'
gh api repos/{owner}/{repo}/issues/<n>/sub_issues --jq '.[] | {number, title, state}'
```

Se o corpo começar com `Plano: #<pai>`, `<n>` é uma sub-issue: a orquestração é da issue-pai. Diga isso ao dono, use `<pai>` no lugar de `<n>` daqui em diante e releia.

Leia o corpo de cada sub-issue aberta (`gh issue view <m> --json number,title,body`): cada etapa é uma seção `#### <k>. <título>` dela. Não leia os demais comentários da issue, o código nem o histórico: a orquestradora sabe o que o plano e as sub-issues dizem e o que os relatórios contam.

Num plano sem sub-issues, `<m>` é o próprio `<n>`, e as etapas (1, 2, …) estão no comentário do plano.

Sem comentário de plano, ou sem a seção **Execução** nele, a próxima sessão é a de planejamento. Se o corpo da issue deixar claro que a tarefa é trivial, pelo critério do [manual](../../../docs/trabalhando-com-ia.md#ciclo-de-uma-issue), ela não tem plano nem orquestradora: diga isso ao dono e pare. Na dúvida, planeje.

### Planejamento

Se esta sessão estiver no checkout ocupado por outra issue, passe a vez (seção 9) antes de planejar. Depois, procure em `list_sessions` (sem `linked`, para ver também as que outra sessão iniciou) uma sessão `#<n> planejamento`, ou outra que esteja planejando a issue:

- **filha desta e não arquivada**: espere por ela, que pode estar no meio do debate;
- **de outra origem e não arquivada**: não inicie a segunda. Dê o link ao dono e pergunte se o planejamento termina lá ou recomeça aqui. Se terminar lá, o aviso não chega a esta sessão: peça ao dono que avise;
- **nenhuma, ou só arquivadas**: inicie. A sessão nova retoma pelo relatório da anterior, quando houver.

Inicie-a como na seção 5, com o título `#<n> planejamento`, o prompt `/planejar-issue <n> orquestradora <id>` e o `background` "Planejamento da issue #<n>, conduzido pela orquestradora dela; o problema está descrito na issue." Diga ao dono, com o link da sessão, que o debate e a aprovação do plano são lá. Se ele comentar o desenho aqui, aponte o link em vez de debater: o que for dito aqui não chega ao plano.

O título do relatório `<n>-planejamento.md` diz em que pé ele está. Ache-o pelo comando da [`planejar-issue`](../planejar-issue/SKILL.md#o-relatório-local), porque a sessão pode ter rodado em outro worktree:

- **`em andamento`**: a nota de fim de turno é só uma pausa do debate;
- **`encerrado sem plano: <motivo>`**: o dono recusou o plano, desistiu da issue ou a tarefa é trivial. Arquive a sessão como na seção 6, leve o motivo ao dono e pare;
- **`concluído`**: confira o plano, arquive a sessão como na seção 6 e siga para a primeira etapa, sem pedir outra aprovação.

O aviso do planejamento quase sempre chega por mensagem, porque o dono escreveu lá, e nesse turno o app recusa iniciar sessão: proponha a etapa como cartão (seção 5).

Não copie nada do relatório do planejamento para o GitHub: ele guarda justamente o que não pode ser publicado.

### Conferir o plano

Antes da primeira etapa, com todas as linhas da Execução `pendente`, confira por saída curta, mesmo que o plano tenha vindo de outra sessão:

- há um único comentário de plano, com a seção Execução;
- cada etapa da tabela tem a sua seção `#### <k>. <título>`, na sub-issue da linha ou, num plano sem sub-issues, no próprio comentário;
- as sub-issues da tabela estão vinculadas à issue.

O que não bater volta para a sessão de planejamento, como na seção 6. Se ela não existir mais, inicie outra: a `planejar-issue` completa o que falta.

## 2. O id desta sessão

O id `local_…` desta sessão vai no prompt das filhas: é para ele que a filha em que o dono escreveu manda o aviso (seção 6). Ele aparece:

- no campo `startedBy` de qualquer sessão que esta iniciou, em `mcp__ccd_session_mgmt__list_sessions` com `linked: true`;
- na nota "Linked sessions now" que o app mantém na conversa, quando houver.

Antes da primeira sessão filha, nenhum dos dois existe: passe no prompt a palavra `startedBy` no lugar do id, e a sessão filha procura a que a iniciou. Depois do primeiro `start_session`, leia o id no `startedBy` da sessão nova e use-o daí em diante. Se não achar de nenhum jeito, pergunte ao dono.

## 3. Descobrir a próxima etapa

A tabela da Execução diz a situação de cada etapa. A próxima é a primeira `pendente` cuja sub-issue não depende de outra fora da `main` (seção "Depende de"). Outra issue em andamento no checkout, ou um arquivo em comum com ela, não bloqueia a etapa: se a issue puder seguir num worktree e o conflito esperado no merge for pequeno, siga, e só espere quando o conflito esperado for grande (o mesmo trecho reescrito pelas duas, uma migration concorrente). Se esta sessão estiver no checkout ocupado por outra issue, passe a vez (seção 9) para uma orquestradora num worktree próprio. Uma etapa ou um fechamento `em andamento`, com o relatório ausente ou também `em andamento`, é de uma sessão que ainda trabalha, ou que parou: confira em `list_sessions` (`linked: true`) antes de iniciar outra para ela. A etapa cuja sessão parou, ou relatada como `parada no passo <X>`, volta a `pendente`, com os commits que já tem, e a sessão nova retoma do primeiro passo sem commit.

Quando todas as etapas de uma sub-issue estão `concluída`, a próxima é o **fechamento** dela, depois de conferir os outros fechamentos em andamento (seção 8).

## 4. Antes de cada etapa, o que está em aberto

O início desta orquestradora já autoriza as sessões da issue inteira, do planejamento aos fechamentos: não pergunte se pode iniciar. Inicie a próxima sessão quando tudo isto valer:

- a sessão anterior, se houver, está concluída no relatório e conferida: o planejamento, pela seção 1, a etapa, pela seção 6, e o fechamento, com o merge, pela seção 8. Na retomada de uma etapa parada, o motivo da parada está resolvido; na de um fechamento, a sessão anterior foi encerrada (seção 8);
- o relatório não deixa pergunta ao dono sem resposta, nem desvio ou item em aberto que peça escolha dele;
- o plano não deixa nada em aberto para a etapa: nem uma escolha que ele adiou para ela, nem um item de "Pergunte em vez de improvisar" que já dá para responder.

Se algo disso faltar, leve ao dono só o que falta, numa pergunta curta, com botões quando houver opções. Grave a resposta em **Respostas por etapa** (seção 7) antes de iniciar a sessão: a sessão filha lê o plano, não esta conversa.

Os achados da revisão, o PR e qualquer ação destrutiva continuam com o dono.

## 5. Iniciar a sessão

Uma de cada vez: o planejamento primeiro, as etapas de uma sub-issue na mesma branch, e todas as sessões na mesma pasta. As filhas herdam a pasta desta sessão, por isso a orquestradora precisa rodar na pasta da issue: o worktree dela, quando houver, ou o checkout original. Inicie-a por `mcp__ccd_session__start_session`:

- `initiation: "user_asked"`, `context: "fresh"`, `use_worktree: false` (numa sessão em worktree, a filha nasce nesse mesmo worktree);
- `effort: "medium"`, em todas. O que pede High declara o próprio nível: o agente `planejador`, os revisores e, só no turno em que é chamada, a `planejar-issue`. O app não aceita um nível acima do desta sessão: se ela estiver abaixo de Medium, avise o dono antes de iniciar a filha;
- `title`: `#<m> etapa <k>/<total de etapas>, passos <p>-<total de passos>/<total de passos>` ou `#<m> fechamento`, também no cartão. O intervalo são os passos que a sessão vai fazer, e o número depois da barra é sempre o total: `#352 etapa 2/3, passos 1-4/4` no começo, `#352 etapa 1/3, passos 2-5/5` na retomada, `#352 etapa 1/3, passo 5/5` quando só falta o último e `#352 etapa 1/3, gates` quando os passos acabaram e faltam só os gates e o relatório. O total de etapas é o da sub-issue, com as acrescentadas depois do plano;
- `prompt`, e nada além dele:
  - planejamento: `/planejar-issue <n> orquestradora <id>`;
  - etapa: `/implementar-issue <m> etapa <k> orquestradora <id>`;
  - fechamento: `/revisar-mudanca <m> orquestradora <id>`, ou `/revisar-mudanca <m> base <branch> orquestradora <id>` quando ele parte do PR de outro (seção 8);
- `background`: uma frase fixa, sem resumo do plano: "Etapa <k> da issue #<m>, conduzida pela orquestradora da issue #<n>; o briefing está publicado no GitHub, no plano e na sub-issue."

Se faltar à sessão algo para trabalhar, a falta é do plano: corrija a Execução ou peça ao dono a resposta, nunca complete pelo prompt.

O app recusa iniciar sessão num turno aberto pela mensagem de outra sessão, como o aviso de um fechamento em que o dono escreveu. O turno que ele abre quando a sessão filha termina (`<side-sessions-event>`) aceita o início. Se recusar, proponha-a como cartão (`initiation: "own_initiative"`, mesmo prompt) e diga ao dono que ela espera o clique dele.

Fora do app desktop, mostre o comando para o dono abrir num terminal novo:

```bash
claude --effort medium "/implementar-issue <m> etapa <k> orquestradora <id>"
```

Registre a etapa como `em andamento`, com o nome da sessão, na Execução.

## 6. Conferir o relatório

A sessão filha grava o relatório em `.claude/relatorios/<m>-etapa-<k>.md`. O aviso chega pela nota de fim de turno do app ou, se o dono escreveu nela, por uma mensagem curta. A nota também chega em pausas no meio da etapa: confira só quando o título do relatório disser `concluída` ou `parada no passo <X>`. **Não aceite sem conferir**, e só por saída curta:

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

Algo errado volta **para a mesma sessão**, por `SendMessage` com o id `local_…` dela, dizendo o que não bateu. A orquestradora não corrige: a sessão corrige, atualiza o relatório e avisa de novo do mesmo jeito.

Com a conferência em ordem e a etapa registrada na Execução, arquive a sessão filha (`mcp__ccd_session_mgmt__archive_session`, com o id `local_…` dela): o dono pediu isso em regra, e o relatório já está no arquivo e no plano. Se ela roda num worktree, copie antes os relatórios dele (`.claude/relatorios/<m>-*.md` e `<n>-planejamento.md`) para a mesma pasta do checkout original, com `cp -pu`, que preserva a data e não troca um arquivo mais novo por um velho: eles estão fora do git e podem se perder ao arquivar. Tente em toda etapa, mesmo que o app tenha recusado numa anterior. Se ele não deixar agora (a sessão ainda está trabalhando, ou a chamada é recusada), diga ao dono, na mensagem do turno, qual sessão ficou aberta e por quê, e tente mais uma vez no turno em que iniciar a próxima, antes do `start_session`.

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

Dois fechamentos ao mesmo tempo que mudam o mesmo arquivo fazem o segundo revisar de novo. Antes de iniciar um, procure em `list_sessions` (sem `linked`, para ver as de outras orquestradoras) as sessões `#<x> fechamento` cuja branch ainda não está na `main`, e compare cada uma com a desta sub-issue:

```bash
git diff --name-only origin/main...<branch>
git merge-tree --write-tree <branch desta> <branch da outra>
```

- **Nenhum arquivo em comum e merge sem conflito:** inicie.
- **Senão:** espere o PR da outra ser aberto e inicie com a branch dele como base (`base <branch>` no prompt, seção 5). Registre a espera na Situação e acompanhe em segundo plano (`gh pr list --head <branch da outra> --state all --json number,state`); se ele já entrou na `main`, inicie sem `base`. Se a outra estiver parada sem previsão, pergunte ao dono qual entra primeiro.

O relatório do fechamento fica em `.claude/relatorios/<m>-fechamento.md`. Com o fechamento concluído, confira o merge por saída curta:

```bash
gh pr view <p> --json state,mergeCommit --jq '.state, .mergeCommit.oid'
```

Com `MERGED` e o hash do relatório, marque o fechamento na Execução, troque os commits das etapas pelos que o relatório lista como entraram na `main` (casando pelo assunto), acrescente aos Desvios os que ele traz, registre os commits da seção Refino dele, arquive a sessão de fechamento como na seção 6 e siga para a próxima sub-issue.

O fechamento `parado em <passo>` quase sempre só está esperando: a sessão grava esse título também enquanto trabalha e enquanto o dono não decide os achados ou não dá o ok do PR. Enquanto ela existir em `list_sessions` (`linked: true`) sem estar arquivada, não inicie outra, que disputaria a mesma branch; se ela parou por outro motivo, leve-o ao dono. Só com a sessão encerrada inicie outra de fechamento como na seção 5, com o mesmo prompt, inclusive a `base`: ela retoma pelo relatório, como no [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento).

## 9. Passar a vez

Uma orquestradora só conduz a issue inteira: conversa longa não é motivo para passar a vez, porque o estado está todo no plano. Ao receber o [aviso de contexto](../../../docs/harness.md#aviso-de-contexto) do harness, ponha a Execução em dia e continue; depois de uma compactação, releia o plano e as sub-issues abertas.

Passe a vez só quando a issue precisar seguir noutro worktree (seção 3): com a Execução em dia, inicie uma orquestradora nova com `initiation: "user_asked"`, `context: "fresh"`, `use_worktree: true`, `effort: "medium"`, o prompt `/orquestrar-issue <n>` e o título `#<n> orquestradora`. Solte-a em seguida com `mcp__ccd_session_mgmt__detach_session`, para ela ficar no primeiro nível e as filhas dela, no segundo. Diga ao dono, com o link, que a issue segue nela e que esta sessão pode ser arquivada, e pare.

Fora desse caso, a orquestradora fica aberta até o último merge: arquivá-la arquiva também as filhas.
