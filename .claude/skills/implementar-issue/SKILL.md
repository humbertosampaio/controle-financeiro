---
name: implementar-issue
description: Implementa uma etapa de uma issue do controle-financeiro a partir do plano publicado, numa sessão nova e com o contexto limpo. Lê só o plano, a sub-issue e o relatório local do planejamento, cria ou retoma a branch, segue os passos da etapa com commits semânticos, roda os gates da etapa, tira as dúvidas com o dono no chat e relata à orquestradora. Use quando o pedido for "/implementar-issue N etapa K orquestradora ID" ou "/implementar-issue N". Para um pedido de implementar a issue N inteira, use a orquestrar-issue.
---

# implementar-issue

Leva uma etapa de uma issue de "plano publicado" a "commits da etapa com os gates verdes", e relata. Roda numa sessão nova, iniciada pela orquestradora (`orquestrar-issue`): o que esta sessão sabe do trabalho vem do GitHub e do relatório do planejamento, não da conversa em que o plano nasceu. Uma sessão faz só a sua etapa; a revisão e o PR são da sessão de fechamento, e o registro dos desvios no plano é da orquestradora.

## Argumentos

`<n> etapa <k> orquestradora <id>`:

- `<n>`: a issue a implementar (a sub-issue, quando houver). Valide que é numérico antes de usá-lo em comando.
- `etapa <k>`: a etapa, como no título `#### <k>. <título>` da sub-issue. Sem ela, a issue inteira é uma etapa só, com os passos do plano.
- `orquestradora <id>`: o id `local_…` da sessão que recebe o relatório. A palavra `startedBy` no lugar do id quer dizer a sessão que iniciou esta: é o campo `startedBy` desta sessão em `mcp__ccd_session_mgmt__list_sessions` com `linked: true`. Sem orquestradora, o relatório vai no chat.

## 1. Ler o briefing, e só ele

```bash
gh issue view <n> --json number,title,body,labels
```

Da sub-issue, leia a seção da etapa `<k>` e as que valem para todas as etapas (Objetivo, Decisões fechadas, Pergunte em vez de improvisar, Depende de). O plano é o comentário que começa com `<!-- plano -->`, na issue pai indicada na linha `Plano: #<pai>` do corpo, ou na própria issue quando ela não for sub-issue:

```bash
gh api repos/{owner}/{repo}/issues/<pai-ou-n>/comments --paginate --jq '.[] | select(.body | startswith("<!-- plano -->")) | .body'
```

Na seção **Execução** do plano, as **Respostas por etapa** valem como decisões do dono para esta etapa.

Quando a Execução diz que há notas locais do planejamento, leia o relatório dele, `<pai-ou-n>-planejamento.md`. Ele fica na pasta em que o planejamento rodou, que pode ser outro worktree: ache-o pelo comando da [`planejar-issue`](../planejar-issue/SKILL.md#o-relatório-local), com o número da issue-pai. A seção "O que não foi publicado" traz o que não pode ir para o GitHub. Nada dela entra no que vai para o git ou para o GitHub (código, comentário, teste, documento, mensagem de commit, PR, issue) nem no relatório da etapa: se ela motivar uma escolha, descreva só a regra. Se a Execução diz que há notas e o arquivo não aparece, pergunte ao dono antes de começar.

Na retomada, o que a sessão anterior deixou (o relatório do passo 7, um patch ou uma nota na pasta das sessões) é anterior às decisões que a orquestradora registrou depois dele: leia o plano antes desse material, e a Execução vence onde os dois divergem.

Não leia os demais comentários: a discussão do planejamento já está consolidada no plano, e lê-la de novo traz de volta as opções descartadas. Só abra um comentário que o plano ou a sub-issue citem.

Sem comentário de plano e com tarefa não trivial (mais de 2 arquivos, classe, endpoint ou migration nova, integração externa), pare e sugira a `orquestrar-issue`, que começa pelo planejamento.

Leia também os arquivos-âncora que a etapa cita antes de escrever qualquer coisa, e o `docs/testes-com-autofixture.md` antes de escrever teste. Comece pelas âncoras, com a ferramenta `Read`: ela anexa à conversa o `CLAUDE.md` das pastas do arquivo, e o `cat` do Bash não. Depois, passe ao script os caminhos da tabela de Arquivos da etapa e leia, também com o `Read`, só os `CLAUDE.md` da lista que ainda não estão na conversa, para que nenhum entre duas vezes (o que o `cat` leu é anexado de novo no primeiro `Read` da pasta):

```bash
node scripts/harness/claude-md-aplicaveis.mjs <caminho>...
```

Leitura ampla (procurar em muitos arquivos, entender uma área) vai para um subagente `Explore`: entra na conversa a conclusão, e não os arquivos.

O que a sessão lê fica no contexto até o fim, então leia cada arquivo de código ou de teste na medida do uso:

- **inteiro**: o arquivo que a etapa altera e um análogo por tipo de arquivo novo. Se ele for grande e a mudança couber num membro, vale o item seguinte;
- **só o trecho**: os demais, e a classe de testes ou a fixture grande de que se usa um caso ou um helper. Ache o membro com `git grep -n` e leia as linhas dele. Quando a etapa diz o membro da âncora, comece por ele, e amplie se faltar contexto;
- **pouco por comando**: no máximo ~25 KB de saída. Acima do limite, o Bash grava a saída num arquivo, e lê-lo inteiro em seguida traz tudo o que o comando juntou. Se acontecer, busque nele só o trecho que falta.

Documento grande se lê pela seção que a etapa usa (`grep -n '^#'` e depois o trecho). Dois se leem inteiros, com o `Read`: o `docs/padroes-de-dominio.md`, antes de criar ou mudar tipo ou regra do domínio, e o `docs/testes-com-autofixture.md`, antes de escrever teste. Do `docs/modelo-de-dominio.md`, leia as seções dos agregados que a etapa toca.

## 2. Preparar a branch

A sessão trabalha na pasta em que foi iniciada: o checkout original ou o worktree da issue. Antes de mexer nele:

```bash
git status --short
git branch --show-current
```

Working tree sujo ou branch de outra issue: **pare e pergunte**. Pode ser trabalho do dono em andamento.

Se a branch da issue já existe (uma etapa anterior a criou, ou a sessão está retomando o trabalho), troque para ela e continue do primeiro passo da etapa sem commit. Senão, crie-a.

Se a sub-issue depende de outra (seção "Depende de") que ainda não está na `main`, pergunte se a branch parte da branch dela ou se a implementação espera o merge.

Branch `<tipo>/<n>-<slug>` a partir da `main` atualizada, sem rastrear a `origin/main` (o `abrir-pr` define o upstream no push). O tipo vem da label: `tipo:us` → `feat`, `tipo:bug` → `fix`, `tipo:tech` → `chore`, `refactor`, `test` ou `docs`, conforme o conteúdo; na dúvida, pergunte.

```bash
git fetch origin main --quiet
git switch --no-track -c <tipo>/<n>-<slug> origin/main
```

Ao criar a branch, a issue começou: mude o Status dela para **In Progress** no Project do GitHub, e o da issue pai também, quando houver (`Plano: #<pai>`). O `item-add` devolve o item que já existe, ou inclui a issue que ainda não está no Project:

```bash
item=$(gh project item-add 1 --owner humbertosampaio --url "https://github.com/humbertosampaio/controle-financeiro/issues/<n-ou-pai>" --format json --jq .id)
gh project item-edit --id "$item" --project-id PVT_kwHOAFD6vc4Bnohi --field-id PVTSSF_lAHOAFD6vc4BnohizhmML-s --single-select-option-id 47fc9ee4
```

## 3. Implementar

Siga os passos da etapa na ordem do plano. Cada passo vira um commit semântico em Conventional Commits PT-BR, com `Refs #<n>` no corpo.

Código novo segue o análogo citado no plano. Escolha o análogo de um método pelo que significa "não deu certo" na operação, e não só pela vizinhança do fluxo: antes de copiar a forma do retorno (`bool`, `Maybe`, `Result`), confira com [filtro ou falha](../../../docs/padroes-de-dominio.md#5-falhas) que o "não aplica" tem o mesmo sentido nos dois. Desfazer o pagamento da fatura copiou o `bool` do pagar, quando o análogo certo era o `Result` dos outros desfazeres.

Regra nova tem teste no mesmo commit, ou no seguinte quando o plano separa. Se a etapa traz código novo sem teste correspondente (regra de domínio, adaptador da Pluggy, ferramenta MCP, lógica do agente), rode o `autor-de-testes` antes do último gate: os testes dele entram na etapa, e a revisão do fechamento os confere.

Ao criar uma classe de testes com muitos casos, escreva dois ou três, releia-os com o critério de [cada parâmetro precisa se justificar](../../../docs/testes-com-autofixture.md#cada-parâmetro-precisa-se-justificar) e só então replique o formato nos demais.

Antes de criar um tipo no Domain, confira a forma dele com as perguntas de [a forma do tipo vem do conceito](../../../docs/padroes-de-dominio.md#7-value-objects-e-ids) (entidade, SmartEnum, value object ou `record`), mesmo que o plano já a tenha definido: a forma que o plano escolheu é desenho a conferir, e não decisão fechada, a não ser que esteja em "Decisões fechadas". Se o critério der outra forma, pergunte ao dono como na seção 4 e registre o desvio. O mesmo vale para o nome que "Um termo por conceito" (`src/CLAUDE.md`, "Nomes") trocar: se ele estiver em "Decisões fechadas", só muda com o dono.

Num passo que escreve lógica, de qualquer camada, depois de os testes passarem e antes de mostrar o passo, releia-a com os critérios da [seção 3 dos padrões de domínio](../../../docs/padroes-de-dominio.md#3-regras-que-cruzam-agregados):

- confira o lugar de cada lógica pela ordem de lá (value object, entidade, agregado, serviço de domínio e só então app service), considerando em cada degrau um tipo existente e um conceito novo, sem forçar: leve-a ao lugar mais fundo em que ela cabe de fato. No serviço de domínio, releia cada método que o passo escreveu, público ou privado, contra os sinais listados lá. Um membro que o plano não previa entra na lista de desvios;
- num serviço criado ou alterado, de qualquer camada, conte as responsabilidades dele: com mais de uma, proponha ao dono um serviço por responsabilidade, mesmo que o plano tenha previsto um só, como na seção 4.

Em todo passo que cria um nome (tipo, membro, coluna, helper de teste), antes de mostrar o passo, releia cada nome novo como quem só vê a chamada, sem o `<summary>`, inclusive o que veio do plano: ele diz do que trata, não sugere uma relação que não existe e usa um termo do negócio ("Nomes", no `src/CLAUDE.md`). `EvidenciaContraparte` não dizia evidência de quê, e `EhEquivalenteA` sugeria igualdade entre dois movimentos distintos.

## 4. Quando o plano não fecha com o código

O plano pode errar: um arquivo que não é como ele supôs, uma decisão que o código torna impossível, um caso que ele não previu. Nesses casos, **pergunte no chat, não improvise**:

- diga o que o plano previa, o que o código mostra e as alternativas, com a sua recomendação;
- espere a decisão do dono e implemente como ele disser;
- anote o desvio (o que o plano dizia, o que ficou, por quê e quem decidiu) para o relatório.

As "Decisões fechadas" do plano e as Respostas por etapa valem como decididas: só se reabrem com o dono, nunca por iniciativa da sessão. Desvio pequeno e sem escolha (um nome de arquivo diferente do previsto, um passo dividido em dois commits) não precisa de pergunta, mas entra na lista.

O plano não é editado por esta sessão: o desenho registra o que foi combinado antes do código, e a Execução é da orquestradora.

## 5. Gates da etapa

Com os passos da etapa feitos, rode:

```bash
dotnet build ControleFinanceiro.slnx
dotnet test ControleFinanceiro.slnx --no-build --filter "FullyQualifiedName!~ControleFinanceiro.WebApi.Tests&FullyQualifiedName!~ControleFinanceiro.Mcp.Tests"
git diff --name-only --no-renames origin/main...HEAD | node scripts/harness/testes-integracao.mjs
```

A última linha roda os testes de integração afetados, como no [passo 2 da `revisar-mudanca`](../revisar-mudanca/SKILL.md#2-gates-mecânicos). Se a etapa toca `scripts/harness/`, `.claude/`, `docs/` ou um `CLAUDE.md`, rode também os testes do harness da mesma lista. Etapa que só toca instruções e scripts do harness dispensa o build e os testes do .NET.

Algum vermelho: corrija antes de relatar. A revisão por agentes não roda aqui: ela é da sessão de fechamento, numa rodada só para o PR inteiro.

## 6. Refinar o harness

Antes do relatório, faça a análise do [refino contínuo](../../../docs/harness.md#refino-contínuo) para cada correção do dono e cada sugestão dele que você aceitou durante a etapa, inclusive as que viraram desvio do plano e as que vieram como comentário numa linha de código. No chat, liste cada uma com a causa e a proposta de texto e de lugar, ou com a linha que diz que as instruções já davam o critério. Leia o item 3 do refino contínuo antes de propor, em vez de reconstruí-lo de memória: cada proposta diz o lugar escolhido e, para cada lugar mais barato da ordem dele, em uma linha, por que esse lugar não serve. Com o ok do dono, cada mudança vira um commit `docs(harness)` próprio na branch da issue.

A revisão das instruções que valem para o diff é do fechamento, no [passo 4 da `revisar-mudanca`](../revisar-mudanca/SKILL.md#4-revisão-das-instruções).

## 7. Relatar

O relatório é também a memória da sessão: grave-o no primeiro commit da etapa ou na primeira decisão do dono, o que vier antes, como `em andamento no passo <X>` (na retomada, continue o que já existe), e atualize-o a cada commit e a cada decisão do dono, com o que falta no passo atual em "Em aberto". O [aviso de contexto](../../../docs/harness.md#aviso-de-contexto) do harness não para a etapa: ponha o relatório em dia e continue. Depois de uma compactação, releia o que o hook pede, some-a em "Compactações" e siga do ponto em que estava, quantas vezes for preciso.

Grave o relatório em `.claude/relatorios/<n>-etapa-<k>.md` (a pasta está no `.gitignore`; sem etapa, `.claude/relatorios/<n>.md`):

```markdown
# #<n> etapa <k>: <em andamento no passo X | concluída | parada no passo X>

## Commits
<hash curto e assunto, um por linha, na ordem>

## Gates
<cada comando e o resultado em uma linha: contagem de testes, "sem erro", "nenhum">

## Compactações
<quantas vezes a conversa foi compactada na etapa; "nenhuma">

## Desvios
| O plano previa | O que ficou | Por quê | Decidido por |
|---|---|---|---|

## Perguntas ao dono
<cada pergunta e a resposta dele; "nenhuma">

## Refino
<cada commit docs(harness) da etapa e a regra que ele passa a exigir; "nenhum">

## Em aberto
<o que ficou para depois e para quem; "nada">
```

O relatório inteiro (desvios, perguntas e respostas) descreve só estrutura e regra (campos, formatos): nunca valores, descrições nem nomes vindos de `dados/` ou colados no chat, porque a orquestradora o copia para o plano, que é público.

Com orquestradora, avise-a com a conclusão na primeira linha, "Etapa <k> concluída: commits <hashes>" ou "Etapa <k> parada no passo <X>: <motivo>", e o arquivo do relatório. O caminho depende de o dono ter escrito nesta sessão:

- **não escreveu**: a conclusão vai no resumo e na mensagem final do turno, que o app repassa à orquestradora numa nota. Não use o `SendMessage`: num turno aberto por mensagem, o app não a deixa iniciar a próxima sessão;
- **escreveu**, mesmo que uma vez: mande uma mensagem curta por `SendMessage` (`to`: o id `local_…`), porque a nota de um turno conduzido pelo dono não acorda a orquestradora.

Avise uma vez só. Se a orquestradora pedir uma correção, corrija, atualize o relatório e avise de novo do mesmo jeito.

Sem orquestradora, mostre o relatório no chat. Se for a última etapa, o próximo passo é o fechamento, numa sessão nova: `/revisar-mudanca <n>`.
