---
name: planejar-issue
description: Transforma uma issue existente do controle-financeiro num plano publicado no GitHub, antes de qualquer código. O plano vai num único comentário da issue, com a seção Execução; cada PR vira uma sub-issue, dividida em etapas dimensionadas para uma sessão cada; no fim, avisa a orquestradora. Use na sessão de planejamento que a orquestrar-issue inicia, como "/planejar-issue N orquestradora ID", ou quando o pedido for só "planejar a issue N". Para planejar e implementar, use a orquestrar-issue. Não implementa nada.
effort: high
---

# planejar-issue

Leva uma issue de "problema descrito" a "plano aprovado e publicado". **Não escreve código nem inicia outra sessão**: termina com o plano publicado e a orquestradora avisada. O debate do plano com o dono acontece todo aqui.

A implementação nunca acontece na sessão que planejou. Cada etapa roda numa sessão com o contexto limpo, que lê só o que foi publicado e o relatório local da seção 5, sem as versões descartadas do plano nem as voltas da conversa. Por isso o que vai para o GitHub precisa se bastar sozinho.

Em tarefa não trivial, o agente `planejador` monta o plano no chat. As sessões do ciclo, e o que cada uma entrega, estão no [manual](../../../docs/trabalhando-com-ia.md#ciclo-de-uma-issue).

## Argumentos

`<n> orquestradora <id>`:

- `<n>`: a issue a planejar.
- `orquestradora <id>`: a sessão que recebe o aviso no fim, como na [`implementar-issue`](../implementar-issue/SKILL.md#argumentos). Sem ela, o resultado vai no chat.

## 1. Ler a issue inteira

```bash
gh issue view <n> --comments
```

Valide que `<n>` é numérico antes de usá-lo em comando. Leia corpo e comentários: o que já foi decidido não se replaneja por cima. Se já existir um comentário começando com `<!-- plano -->`, é o plano anterior: a revisão parte dele e, no passo 4, edita esse comentário em vez de criar outro. Se ele já foi aprovado e só falta publicar parte, como uma sub-issue, complete o que falta sem replanejar.

### O relatório local

O `.claude/relatorios/<n>-planejamento.md` pode já existir, nesta pasta ou em outro worktree. Procure-o em todos:

```bash
git worktree list --porcelain | sed -n 's/^worktree //p' | while read -r pasta; do f="$pasta/.claude/relatorios/<n>-planejamento.md"; if [ -f "$f" ]; then ls -l "$f"; fi; done
```

Com mais de um, vale o de data mais recente. Se ele não estiver nesta pasta, copie-o para cá antes de continuar. Conforme o título:

- **nenhum arquivo**: crie-o agora, com o título `# Planejamento de #<n>: em andamento`;
- **`em andamento`**: uma sessão anterior parou no meio. Retome pelas decisões registradas nele;
- **`concluído`** ou **`encerrado sem plano`**: volte o título a `em andamento` e mantenha o conteúdo, sobretudo "O que não foi publicado", que não existe em outro lugar.

Registre cada decisão do dono assim que ela sair: é o que sobra do debate se a sessão compactar ou cair. O arquivo guarda só estrutura, regra e conclusão (uma contagem, um "todas casaram"), nunca valores, descrições nem nomes vindos de `dados/` ou colados no chat: estar fora do git não o torna lugar de dado real.

## 2. Montar o plano

Use o agente `planejador` com o número e o resumo da issue. Revise o que ele devolver:
- cita arquivos reais do repositório?
- a seção de privacidade diz o que sai da máquina? O agente não escreve em `dados/` (o guardrail bloqueia): script que lê dados reais é escrito no diretório temporário da sessão, e o plano diz que o dono o copia para `dados/`.
- cada passo da ordem de execução é verificável e vira um commit semântico?
- cada etapa tem o "Ler antes", com o membro de cada âncora, no formato da seção 4?
- cada etapa cabe numa sessão, pelo critério de tamanho da seção 4? A que passar vira duas antes de mostrar o plano.
- com serviço de domínio novo, a tabela de arquivos (e a seção "Arquivos" da sub-issue) lista os membros novos nas entidades e nos value objects, por nome, e não só o arquivo do serviço? O item 9 do checklist do `docs/padroes-de-dominio.md` está respondido?
- cada tipo novo do Domain está na tabela do item 7 do checklist, com a forma decidida pelas perguntas da seção 7 do guia? Um tipo com nome de conceito do produto que ficou `record` "de retorno", primitivo ou tupla pede revisão antes de mostrar o plano.

## 3. Mostrar e esperar aprovação

Mostre o plano no chat e **pare até o dono do repositório aprovar**. Ajuste o que ele pedir. Nada é publicado antes do "pode publicar".

O pedido que mexe no desenho (a fonte de um dado, um tipo novo, a divisão das etapas) volta ao mesmo `planejador`, por `SendMessage`: ele roda em High, e a sessão, só no turno em que a skill foi chamada. O ajuste pontual e a dúvida a sessão resolve direto.

Antes de publicar, consolide a conversa no plano. Ele precisa ser lido por quem não estava nela:
- cada decisão tomada no chat entra numa seção **Decisões fechadas**, com o motivo em uma frase. O que ficar só na conversa não existe para quem implementa;
- nada de "como conversamos", "a opção B" ou referência a uma versão anterior: o plano descreve o desenho final, não o caminho até ele;
- o que continua em aberto fica em "Riscos e decisões pendentes", dizendo quem decide e quando;
- o plano e as sub-issues inteiros descrevem estrutura e regra, nunca valores, descrições ou nomes vindos de `dados/` ou colados no chat, e nada de "O que não foi publicado" (seção 5) entra neles.

## 4. Publicar

Publique nesta ordem, para o plano só aparecer quando o que ele cita já existir: as sub-issues, vinculadas à issue (o formato está em "Etapas", abaixo), e por último o comentário do plano, com a Execução. Antes de criar uma sub-issue, veja se ela já existe (`gh api repos/{owner}/{repo}/issues/<n>/sub_issues`), de uma publicação interrompida.

O plano vive num **único comentário** da issue, que começa com a linha `<!-- plano -->`. Escreva o arquivo no diretório temporário da sessão, não no repositório.

```bash
id=$(gh api repos/{owner}/{repo}/issues/<n>/comments --paginate --jq '.[] | select(.body | startswith("<!-- plano -->")) | .id' | head -n 1)
if [ -z "$id" ]; then
  gh issue comment <n> --body-file <arquivo-do-plano.md>
else
  gh api repos/{owner}/{repo}/issues/comments/$id -X PATCH -F body=@<arquivo-do-plano.md>
fi
```

Revisão do plano antes da aprovação edita esse comentário, nunca cria um segundo. **Depois de aprovado, o desenho não se edita mais**: ele registra o que foi combinado antes do código. O andamento e o que ficar diferente vão para a seção Execução, no fim do mesmo comentário, que só a orquestradora escreve. O plano nasce com ela assim, cada etapa e cada fechamento `pendente`:

```markdown
## Execução

Situação: nenhuma etapa iniciada.

Notas locais do planejamento: <"há" ou "nenhuma", conforme o relatório da seção 5; nunca o conteúdo>.

| Etapa | Sub-issue | Situação | Commits | Sessão |
|---|---|---|---|---|
| A1 | #<m> | pendente | — | — |
| fechamento A | #<m> | pendente | — | — |

### Respostas por etapa

nenhuma

### Desvios

| O plano previa | O que ficou | Por quê | Decidido por |
|---|---|---|---|
```

### Etapas

Uma **etapa** é o que uma sessão de implementação faz do início ao relatório, e precisa caber na conversa dela com no máximo uma compactação. Dimensione cada uma por este critério:

- até 5 passos (commits), o teto medido;
- numa área principal (domínio, persistência, API, MCP, agente, importação, harness).

O que passar de um deles vira duas etapas. Mais de ~10 arquivos com mudança de conteúdo (sem contar a mudança de uma linha: referência, registro, linha de tabela) ou mais de ~600 linhas de diff esperadas é sinal de alerta: diga no plano por que a etapa ainda cabe, ou divida. Base: cada commit custou ~35K de contexto nas sessões medidas, sobre ~90K de partida, e a compactação automática disparou entre 201K e 399K: a etapa no teto pode compactar uma vez, o que é aceitável. Os números se recalibram com medições novas e com as compactações que a Execução registra por etapa.

Cada PR é uma sub-issue, identificada por uma letra na ordem de execução (A, B, …), e as etapas dela levam a letra e um número (A1, A2). Um plano de um PR só, sem sub-issues, numera as etapas 1, 2, …. Depois das etapas de cada PR vem o fechamento dele (revisão e PR), numa sessão própria.

Para cada PR, crie uma sub-issue com as mesmas labels de `fase:*` e `area:*` da pai e o tipo adequado:

```bash
url=$(gh issue create --title "<etapa>" --label "tipo:us,fase:0,area:importacao" --body-file <arquivo-da-etapa.md>)
filho=${url##*/}
id=$(gh api repos/{owner}/{repo}/issues/$filho --jq .id)
gh api repos/{owner}/{repo}/issues/<n>/sub_issues -X POST -F sub_issue_id=$id
```

A sub-issue é o briefing de quem implementa e precisa se bastar sozinha. Use este formato:

```markdown
Plano: #<n> (comentário `<!-- plano -->`)

### Objetivo
<uma frase>

### Etapas

Cada etapa roda numa sessão de implementação própria. Uma sessão faz só a sua etapa.

#### <k>. <título da etapa>

**Arquivos**
<caminho | novo ou alterado | o que muda, citando o análogo a seguir>

**Ler antes**
<caminho da âncora | membro ou caso a ler, ou "inteiro" | para quê>

**Passos**
1. <passo verificável, que vira um commit>

**Pronto quando**
- [ ] <critério verificável>

### Decisões fechadas
<as do plano que valem para estas etapas; não se reabrem sem o dono>

### Pergunte em vez de improvisar
<o que o plano não resolveu ou que pode não fechar com o código>

### Depende de
<sub-issues que precisam estar na `main` antes, ou "nada">
```

Em "Ler antes" entram os análogos e os helpers que a etapa usa sem alterar, cada um com o membro que interessa: quem planeja já o achou, e a sessão de implementação lê só ele em vez do arquivo. "Inteiro" fica para o análogo de um arquivo novo.

Em "Depende de" entra só dependência de código: a sub-issue usa o que a outra cria ou muda. Arquivo em comum com outra issue em andamento não é dependência: registre-o à parte, com o tamanho do conflito esperado, e não condicione o início ao merge da outra quando a issue puder correr num worktree e o conflito esperado for pequeno (trechos diferentes do mesmo arquivo, um rebase simples).

A `implementar-issue` acha a etapa pelo título `#### <k>. <título>`: mantenha esse formato.

Sem sub-issues (o plano cabe num PR só), o próprio comentário do plano é o briefing e precisa ter as mesmas seções.

Se o repositório tiver um Project, adicione cada sub-issue a ele:

```bash
gh project list --owner humbertosampaio
gh project item-add <numero-do-project> --owner humbertosampaio --url "$url"
```

## 5. Relatar

Feche o `.claude/relatorios/<n>-planejamento.md`, que fica fora do git, com o título `# Planejamento de #<n>: concluído`. Tire dele o registro do debate, que já está no plano, e deixe:

- o link do comentário do plano e as sub-issues, na ordem de execução, com as etapas de cada uma;
- **O que não foi publicado**: o que quem implementa precisa saber e não pode ir para o GitHub, como o resultado de um teste sobre os dados reais. Traga o mínimo, no limite de conteúdo da seção 1. Sem nada disso, escreva "nada".

Se não houver plano, porque o dono o recusou, desistiu da issue ou o `planejador` concluiu que a tarefa é trivial, o título é `# Planejamento de #<n>: encerrado sem plano: <motivo>`. Tire também o registro do debate, deixando só o que serviria a um novo planejamento; nada é publicado, e o aviso abaixo diz isso.

O que pode ser público vai no plano, e não aqui: o relatório não substitui uma decisão que faltou publicar.

Com orquestradora, avise-a pelo caminho da [`implementar-issue` §7](../implementar-issue/SKILL.md#7-relatar), com `Planejamento de #<n> concluído` (ou `encerrado sem plano: <motivo>`) na primeira linha e o arquivo do relatório. Como o dono quase sempre escreveu aqui, o aviso costuma ser por `SendMessage`. Depois, se houver plano, diga a ele que a issue segue na orquestradora.

Sem orquestradora, diga no chat o motivo, se não houver plano. Se houver, mostre o link dele e a lista de sub-issues, e diga que o próximo passo é abrir uma sessão nova com `/orquestrar-issue <n>`. Não a inicie nem a proponha: nascida daqui, ela seria filha desta sessão, e as etapas ficariam no terceiro nível.
