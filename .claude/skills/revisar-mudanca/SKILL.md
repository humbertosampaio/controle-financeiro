---
name: revisar-mudanca
description: Fecha a branch do controle-financeiro antes do PR — gates mecânicos (build, testes, guardrail, varredura de secrets e de dados), uma rodada única de revisores por foco, decisão do dono sobre os achados, conferência das correções e, com o ok dele, a abrir-pr. Use na sessão de fechamento de um PR, como "/revisar-mudanca N orquestradora ID" ou "/revisar-mudanca N", quando a implementação está pronta.
---

# revisar-mudanca

Leva uma branch de "etapas implementadas" a "PR mesclado", numa sessão própria de fechamento, uma por PR; tarefa sem plano pode fechar na sessão que a implementou. Gates mecânicos primeiro (baratos e objetivos), revisores depois (caros e contextuais): não adianta pedir revisão de código que não compila. Os revisores rodam **uma vez só**, cada um no seu foco, fora os casos do [Estado do fechamento](#estado-do-fechamento); o que vem depois deles é decisão, correção e a conferência só das correções, e não uma rodada nova.

## Argumentos

`<n> base <branch> orquestradora <id>`:

- `<n>`: a issue que o PR fecha (a sub-issue, quando houver). Valide que é numérico antes de usá-lo em comando. Sem ele, tire-o do nome da branch.
- `base <branch>`: a branch de outro PR aberto, que entra antes deste na `main` ([Base num PR aberto](#base-num-pr-aberto)). Sem ela, a base é a `origin/main`.
- `orquestradora <id>`: o id `local_…` da sessão que recebe o relatório. A palavra `startedBy` no lugar do id quer dizer a sessão que iniciou esta: o campo `startedBy` desta sessão em `mcp__ccd_session_mgmt__list_sessions` com `linked: true`. Sem orquestradora, o relatório vai no chat.

## Estado do fechamento

Esta seção é a fonte do estado do fechamento: o caminho de toda mudança depois da rodada, quando o relatório (passo 12) é gravado e como se retoma. Os passos daqui e a [`abrir-pr`](../abrir-pr/SKILL.md) remetem a ela.

A **ponta conferida** é a última cujo conteúdo passou pela rodada (passo 5) ou pelo `revisor-correcoes`, ou que chegou de uma dessas por uma linha da tabela que não muda o diff da branch. O relatório grava o passo atual, a base, a ponta conferida, a cobertura e o "Não verificado" de cada revisor, os achados (decididos ou pendentes), o ok do dono e o PR sempre que um deles muda: antes da rodada e à resposta de cada revisor (passo 5), ao fim da consolidação (passo 6), depois de cada decisão do dono, ao fim de cada linha da tabela, ao abrir o PR, no merge e ao receber o aviso de contexto.

| Mudança depois da rodada | Caminho | Ponta gravada como conferida |
|---|---|---|
| Correção de achado (decidida pelo dono ou trivial, passo 7), de CI vermelho ou de comentário do PR; refino aprovado (passo 10); mudança solta que o dono aceita | commit como no passo 8; gates (passos 2 e 3) e `revisor-correcoes` com o brief do passo 9, a ponta conferida como revisada e, por item, `<achado, CI ou mudança> — Decisão: <o decidido>`; o que ele apontar volta a esta linha | a ponta nova, depois da conferência |
| Autosquash e divisão de commits | `GIT_SEQUENCE_EDITOR=true git rebase -i --autosquash --keep-base origin/main` (o `--keep-base` não troca a base), ou a divisão. Mensagem a trocar (passo 8) pede `reword` no lugar do `pick` do commit de origem, com o `GIT_SEQUENCE_EDITOR` e o `GIT_EDITOR` em scripts, e se confere no `git log origin/main..HEAD`, porque o diff não a mostra. Conflito se resolve para que `git diff <ponta conferida> HEAD` fique vazio, e a diferença que sobrar vai ao dono. Cada commit dobrado tem de compilar: a declaração e o uso renomeados vão no mesmo commit | a ponta nova, com esse diff vazio |
| Atualização com a `main` ([`abrir-pr` §3](../abrir-pr/SKILL.md#3-atualizar-com-a-main)) ou com a [base num PR aberto](#base-num-pr-aberto), com ou sem PR desta branch | `git rebase origin/main` e gates (passos 2 e 3). Commits novos da base que tocam os arquivos do diff: se o rebase saiu sem conflito, rode de novo só os revisores que a tabela do passo 1 pede para os arquivos em comum, com o brief do passo 5 e só esses arquivos no Foco; grave o relatório como `parado em revisão dos arquivos em comum`, com essa revisão à parte na seção Rodada, antes de lançá-los e a cada resposta, e siga com os achados do passo 6 em diante; com conflito, volte ao passo 1, sobre a branch rebaseada | a ponta rebaseada, quando os commits novos não tocam o diff ou depois dessa revisão dos arquivos em comum |

Depois de reescrever a branch já publicada, o push usa `--force-with-lease`; com o PR aberto, o caminho volta à espera do CI ([`abrir-pr` §7](../abrir-pr/SKILL.md#7-esperar-o-ci-e-fazer-o-merge)), sem `gh pr create`.

### Base num PR aberto

Com o argumento `base <branch>`, ou quando o dono mandar esperar outro PR, a base é a `origin/<branch>` dele, e não a `origin/main`: rebaseie sobre ela e use-a no lugar de `origin/main` em todos os comandos do fechamento e no `Base:` do brief. Grave no relatório a base e o hash completo da ponta dela a cada rebase. Na retomada, vale a base do relatório, e não a do argumento; se o PR dela já entrou na `main`, siga o que vale depois do merge.

O push espera o merge desse PR ([`abrir-pr` §3](../abrir-pr/SKILL.md#3-atualizar-com-a-main)). Se a branch dele mudar antes, rebaseie de novo e siga a linha da atualização com a `main`. Depois do merge, a base volta a ser a `origin/main`, pela mesma linha. Nos dois casos, busque antes a ponta nova (`git fetch origin --quiet`) e use `git rebase --onto <base> <hash gravado da base>`, que leva só os commits desta branch mesmo que a outra tenha sido reescrita (autosquash, rebase).

### Retomar

Se `.claude/relatorios/<n>-fechamento.md` diz `parado em <passo>` (um passo da `abrir-pr` se escreve `abrir-pr §<k>`), não rode a rodada de novo: leia o relatório e retome do passo em que ele parou; se foi o 5 ou a revisão dos arquivos em comum, lance só os revisores sem resposta gravada naquela revisão. Recomece do passo 1 se ele parou antes do passo 5 ou se `git log <ponta conferida>..HEAD` traz commit fora da tabela; se a base andou, siga a linha da atualização com a `main`; commit da primeira linha ainda não conferido vai à conferência, sem recomeçar. Ponta conferida que não é ancestral de `HEAD` (reescrita sem registro) vale se `git diff <ponta conferida> HEAD` estiver vazio, e o `HEAD` é gravado como conferida. Com o PR aberto, a retomada nunca recomeça a `abrir-pr` pelo push da §4 nem pelo `gh pr create`: segue a tabela e volta à §7.

O [aviso de contexto](../../../docs/harness.md#aviso-de-contexto) do harness não para o fechamento: ponha em dia o relatório do passo 12, com a ponta conferida e todos os achados, decididos ou pendentes, e continue. Depois de uma compactação, releia o que o hook pede e siga do passo gravado, como na retomada.

## 1. O que mudou e o Entendimento

A rodada revisa a versão que vai entrar na `main`, por isso a branch é rebaseada sobre ela, ou sobre a [base num PR aberto](#base-num-pr-aberto), antes de tudo (o guardrail pede confirmação; conflito como na [`abrir-pr` §3](../abrir-pr/SKILL.md#3-atualizar-com-a-main)):

```bash
git fetch origin --quiet
git rebase origin/main
git diff origin/main...HEAD --stat
```

Decida os revisores pelo diff (esta tabela é a fonte de quando cada revisor roda). Se a revisão das instruções (passo 4) acrescentar arquivos ao diff, refaça a escolha antes da rodada.

| O diff toca | Revisores |
|---|---|
| `src/**`, fora `**/CLAUDE.md` | `revisor-comportamento`, `revisor-dominio` |
| `src/**` ou `tests/**`, fora `**/CLAUDE.md` | `revisor-testes`, `revisor-convencoes` |
| instruções, scripts e configuração: `**/CLAUDE.md`, `docs/**`, `.claude/**`, `.github/**`, `scripts/**`, `.githooks/**`, `desenvolvimento-local/**` ou arquivo da raiz (`.editorconfig`, `Directory.*.props`, `.mcp.json`, `global.json`, `*.slnx`, `dotnet-tools.json` e os demais) | `revisor-comportamento`, com o foco no fluxo que essas instruções, scripts e configurações descrevem |
| sempre (é barato rodar a mais e caro pular) | `revisor-privacidade` |

O `autor-de-testes` não roda aqui: o teste que faltar vira achado do `revisor-testes`.

Monte o **Entendimento**: o que a mudança deve fazer, em linguagem de negócio, em poucas frases. Ele sai do Objetivo e dos "Pronto quando" da sub-issue `<n>` e, se ela citar `Plano: #<pai>`, da parte do comentário `<!-- plano -->` da pai que cabe à sub-issue `<n>`; com o plano na própria issue, do comentário `<!-- plano -->` dela; sem plano, do corpo da issue:

```bash
gh issue view <n> --json number,title,body
gh api repos/{owner}/{repo}/issues/<pai-ou-n>/comments --paginate --jq '.[] | select(.body | startswith("<!-- plano -->")) | .body'
```

Os commits de refino da branch (`docs(harness)` das etapas e do passo 4) também entram no Entendimento, em linguagem de regra: o que cada um passa a exigir, tirado do assunto e do corpo dele.

O Entendimento não leva decisões, desvios, justificativas nem resumo do que foi feito: o revisor que os recebe julga o código pela explicação, e não pelo que ele faz.

## 2. Gates mecânicos

Rode todos, inclusive os que "com certeza passam":

```bash
dotnet build ControleFinanceiro.slnx
dotnet test ControleFinanceiro.slnx --no-build --filter "FullyQualifiedName!~ControleFinanceiro.WebApi.Tests&FullyQualifiedName!~ControleFinanceiro.Mcp.Tests"
git diff --name-only --no-renames origin/main...HEAD | node scripts/harness/testes-integracao.mjs
node scripts/harness/guardrail.test.mjs
node scripts/harness/testes-afetados.test.mjs
node scripts/harness/testes-integracao.test.mjs
node scripts/harness/claude-md-aplicaveis.test.mjs
node scripts/harness/espelho-endpoints.test.mjs
node scripts/harness/instrucoes.test.mjs
node scripts/fechamento-mes/conciliar-mes.test.mjs
sh .githooks/scan-staged.sh --branch origin/main
```

A terceira linha roda em paralelo as suítes de integração afetadas pelo diff (a `WebApi.Tests`, com o filtro dos endpoints, e a `Mcp.Tests`), que precisam do Docker, e termina com um resumo de cada suíte e o tempo dela.

Com o AppHost aberto, a API e o worker travam a saída do build: rode o build e os testes com `--artifacts-path artifacts/<n>`, e as suítes de integração direto pelo `dotnet test`, porque o `testes-integracao.mjs` não aceita a opção.

O último comando da lista varre os arquivos alterados na branch em busca de secret e de dado financeiro.

Se o diff toca `src/ControleFinanceiro.Domain/**` ou `src/ControleFinanceiro.Infrastructure.Persistence/**`, confira se o modelo do EF mudou sem migration:

```bash
dotnet tool restore
dotnet ef migrations has-pending-model-changes --project src/ControleFinanceiro.Infrastructure.Persistence
```

Saída diferente de "No changes have been made to the model since the last migration." (o comando sai com código 1) é vermelho: gere a migration ou desfaça a mudança no mapeamento. Sem essa conferência, o problema só aparece nos testes de integração, como falha no `MigrateAsync` que não aponta a causa.

Se o diff toca `src/ControleFinanceiro.Domain/**`, meça também a cobertura mínima, que o CI cobra:

```bash
dotnet test tests/ControleFinanceiro.Domain.Tests --no-build -p:CollectCoverage=true -p:CoverletOutput=<diretório temporário>/
```

Algum vermelho: **pare e corrija antes de seguir.**

## 3. Checagens rápidas no diff

```bash
git diff origin/main...HEAD | grep -nE '^\+.*(TODO|FIXME|Console\.Write)'
git diff origin/main...HEAD --name-only --diff-filter=d | grep -iE '\.(ofx|csv|xlsx|dump|backup|sql)$' | grep -viE '^desenvolvimento-local/[^/]+\.sql$'
```

Qualquer saída é achado.

Migration que apaga ou renomeia coluna ou tabela pede confirmação do dono (inviolável 8 do `CLAUDE.md` da raiz):

```bash
git diff origin/main...HEAD -- '**/Migrations/*.cs' | grep -nE '^\+.*(DropColumn|DropTable|RenameColumn|RenameTable|AlterColumn|\.Sql\()'
```

No `Up()`, sem a decisão do dono registrada na issue (no plano ou num comentário dele), é achado: `Drop*` e `Rename*`; `AlterColumn` que perde dado (tipo menor, menos precisão, `NOT NULL` sem valor padrão); `Sql` com `DROP`, `DELETE`, `TRUNCATE` ou `UPDATE` que sobrescreve. Leia cada `AlterColumn` e `Sql` da saída para decidir. As linhas do `Down()` desfazem o que o `Up()` criou e não contam.

## 4. Revisão das instruções

Antes da rodada, revise as instruções que valem para o diff ([por quê](../../../docs/harness.md#revisão-das-instruções)), para que o que mudar nelas passe pelos revisores junto com o resto:

```bash
git diff --name-only origin/main...HEAD | node scripts/harness/claude-md-aplicaveis.mjs
```

Leia cada `CLAUDE.md` listado e os guias, agentes e skills que o diff alterou. Se o `instrucoes.test.mjs` acusar um teto estourado, a revisão cobre todos os `CLAUDE.md` da cadeia que estourou, e não só os do diff. Confira:

- regras parecidas que podem virar uma só, mais geral;
- regras obsoletas e as que viraram gate, que saem;
- exemplos citados que não existem mais ou não dizem o que a regra diz;
- regra com mais de uma fonte, ou lugar antigo sem o ponteiro;
- regra que só serve a uma pasta e está num `CLAUDE.md` acima dela, que desce para o da pasta;
- regra que só está na memória de uma sessão e cabe numa dessas instruções.

No chat, proponha o que juntar, tirar ou corrigir, ou diga em uma linha que nada mudou. Com o ok do dono, cada mudança vira um commit `docs(harness)` na branch, a regra dele entra no Entendimento (como no passo 1), e os gates do harness (passo 2) rodam de novo.

## 5. Rodada única

Anote a **ponta revisada**, a que os revisores vão ler (`git rev-parse HEAD`): a conferência do passo 9 parte dela. Grave-a no relatório, como `parado em 5`, antes de lançar os revisores, e acrescente, assim que cada um responder, os achados dele (mesmo que nenhum), os arquivos do foco que ficaram parciais ou não lidos e o "Não verificado": a compactação ou a queda da sessão no meio da rodada não perde o que já chegou.

Os revisores rodam com a definição de `.claude/agents/` que esta sessão carregou ao começar: se o passo 4 ou uma correção alterar um deles, diga isso em "Não verificado" no resultado (passo 11).

Rode os revisores do passo 1 **em paralelo, num só turno**. Diff acima de ~3.000 linhas (sem migrations geradas): divida também por grupo de arquivos, um revisor do mesmo foco por grupo, e diga a cada um o seu grupo.

O brief de cada revisor é mínimo, e só isto:

```
Repositório: <caminho da pasta>
Branch: <branch>   Base: <origin/main, ou a base num PR aberto>
Foco: <o do agente; com divisão ou na revisão dos arquivos em comum, os arquivos>
Entendimento: <o do passo 1>
```

Nada de decisões, desvios, justificativas nem resumo do que foi feito: o revisor lê o diff e julga contra o Entendimento e as regras escritas. O formato da resposta e as regras comuns a todos estão no [relatório do revisor](../../../docs/harness.md#relatório-do-revisor).

## 6. Consolidar

- **Repetidos**: o mesmo problema no mesmo `arquivo:linha`, apontado por mais de um foco, vira um achado só, citando os focos.
- **Cobertura**: confira a tabela de cada revisor. Arquivo do foco dele que ficou "não lido" ou "parcial" sem motivo aceitável ganha um revisor extra do mesmo foco, só para esses arquivos, ainda nesta rodada. "Fora do foco", "fora do grupo" (na rodada dividida ou na revisão dos arquivos em comum) e arquivo gerado são motivos aceitáveis.
- **Confiança baixa**: fica na lista, com o que faltou para confirmar. Confirme você, se der com uma leitura ou um comando; senão, ela vai ao dono como está.
- **Não verificado**: junte as seções dos revisores; vai para o resultado do passo 11.

Numere os achados consolidados (1, 2, …): a decisão, a correção e a conferência se referem a eles por esse número. Grave o relatório como `parado em 7` ([Estado do fechamento](#estado-do-fechamento)).

## 7. Decidir

Corrija direto só o achado **trivial e de total certeza**: confiança alta, correção única e local, sem alternativa razoável, sem mudar comportamento e sem contrariar o plano (doc, comentário ou `<remarks>` desatualizado, link quebrado, nome com substituto óbvio). A correção trivial segue a forma do passo 8. Liste esses à parte, com a correção feita.

O resto vai ao dono numa mensagem só, numerado, cada um com severidade, `arquivo:linha`, o problema, a correção proposta e a sua opinião (corrigir assim, corrigir de outro jeito, não corrigir e por quê). Ele aprova em bloco ou ajusta item a item. O brief dos revisores não traz o plano: confira nele o achado que depende de uma decisão (justificativa, motivo registrado, "Decisões fechadas"). Achado contrário a uma decisão fechada do plano vai com essa observação, mas a decisão do plano não basta para propor não corrigir: julgue o achado pelo mérito. A correção pequena entra nesta branch, e não numa issue própria. O que o dono decidir contra o plano entra no relatório (passo 12) como desvio.

**Achado sem decisão não se corrige nem se ignora.** Só o dono decide não atender um achado, de qualquer severidade: não basta citá-lo no PR ou no relato final.

## 8. Corrigir

Antes de corrigir, procure no diff da branch as outras ocorrências do mesmo problema e corrija todas juntas, acrescentando ao achado o `arquivo:linha` de cada uma.

Cada correção vai no commit de origem do trecho, como fixup (as linhas vêm de `git log --format='%h %s' -L <linha>,<linha>:<arquivo> origin/main..HEAD` ou do `git blame`):

```bash
git commit --fixup <sha-do-commit-de-origem>
```

Um commit de fixup por commit de origem, juntando os achados que caem nele. Se a correção desmente o assunto ou o corpo do commit de origem, a mensagem também muda, no autosquash. Trecho sem commit de origem na branch (veio da `main`) vai num commit semântico próprio. O autosquash fica para o ok do passo 11 e segue o [Estado do fechamento](#estado-do-fechamento).

Nome que a correção cria ou troca segue a seção "Nomes" do `src/CLAUDE.md`: confira o termo no `docs/modelo-de-dominio.md` antes de escolher, e leve o escolhido a todas as camadas na mesma correção.

A correção muda só o necessário, mas o trecho tocado tem de ficar coerente com o que está em volta, como se a regra tivesse nascido ali: ajuste a frase ou o parágrafo em vez de pendurar cláusula ou exceção, e deixe o resto como está. Regra usada em mais de um lugar fica numa fonte só, e os outros lugares remetem a ela. Ao trocar texto por ponteiro, o que o texto dizia e a fonte não diz (o quando, o porquê) vai para a fonte ou fica junto do ponteiro.

## 9. Conferir as correções

Sem rodada nova. Rode de novo os gates (passos 2 e 3) e o `revisor-correcoes`, com este brief:

```
Repositório: <caminho da pasta>
Branch: <branch>
Entendimento: <o do passo 1>
Ponta revisada: <sha do passo 5>   Ponta nova: <git rev-parse HEAD>
Achados:
<n>. <arquivo:linha> — <problema> — Decisão: <corrigir assim | não corrigir>
```

Na primeira conferência, liste todos os achados decididos, inclusive os corrigidos direto e os que o dono decidiu não corrigir; nas seguintes, a ponta revisada é a da conferência anterior, e vão só os achados que ela apontou, decididos (passos 7 e 8). O resto do ciclo está no [Estado do fechamento](#estado-do-fechamento).

## 10. Refinar o harness

Faça a análise do [refino contínuo](../../../docs/harness.md#refino-contínuo) para cada achado que **só a conferência ou o dono pegou**, e nenhum revisor da rodada: o critério que faltou vai, de preferência, para o item do revisor do foco certo. Vale também para correções do dono durante a sessão. No chat, liste cada uma com a causa e a proposta de texto e de lugar, ou a linha que diz que as instruções já davam o critério; com o ok do dono, cada mudança vira um commit `docs(harness)` próprio na branch, que segue o [Estado do fechamento](#estado-do-fechamento) com cada proposta aprovada no lugar dos achados.

Achado que só o CI pegar, depois do PR aberto, passa pela mesma análise antes do merge.

## 11. Resultado e ok do dono

Se a Execução do plano disser que há notas locais do planejamento, leia "O que não foi publicado" no relatório dele (ache-o pelo comando da [`planejar-issue`](../planejar-issue/SKILL.md#o-relatório-local), com o número da issue-pai) e confira que nada dali está no diff nem nas mensagens dos commits. Não repasse o conteúdo aos revisores nem ao relatório do fechamento. Se algo vazou, corrija antes de pedir o ok, pelo [Estado do fechamento](#estado-do-fechamento): a mensagem de commit pede o `reword` já, sem esperar o ok, e o achado descreve o vazamento sem repetir o conteúdo. Se o arquivo não aparecer, diga isso ao dono no resultado.

Mostre o resultado e termine perguntando se pode abrir o PR:

```
## Gates
build ✅ | unidade ✅ (N) | integração: WebApi ✅ (N, filtro, tempo), Mcp ✅ (N, tempo) | modelo do EF ✅ (ou "não se aplica") | cobertura do domínio ✅ (ou "não se aplica") | guardrail ✅ | varredura ✅

## Rodada
<cada revisor: o resumo dele e a cobertura em contagem (inteiros / parciais / não lidos do foco)>

## Achados
<n>. [SEVERIDADE] <título> (focos) — <arquivo:linha> — <decisão> — <conferência: feita / parcial / não>
Corrigidos direto: <números>

## Não verificado
<o que nenhum gate ou revisor cobriu>
```

**Sem o ok explícito do dono, não abra o PR**: depois dele, push, CI e merge são automáticos. Com o ok, grave-o no relatório, dobre os fixups no commit de origem (o autosquash do [Estado do fechamento](#estado-do-fechamento)) e siga a [`abrir-pr`](../abrir-pr/SKILL.md) nesta mesma sessão, até o CI verde e o merge.

## 12. Relatar

Grave o relatório em `.claude/relatorios/<n>-fechamento.md` (a pasta está no `.gitignore`):

```markdown
# #<n> fechamento: <concluído | parado em <passo>>

## PR
ok do dono: <sim | não>; PR <nenhum | #<p> aberto | #<p> merge <hash>>; commits como entraram na `main` (depois do merge): <hash curto e assunto, um por linha>

## Base
<origin/main | origin/<branch>, do PR #<p>>, na ponta <hash completo>

## Ponta conferida
<a do [Estado do fechamento](#estado-do-fechamento); a do passo 5, até a primeira conferência>

## Rodada
<um revisor por linha: os arquivos do foco parciais ou não lidos, com o motivo, e o "Não verificado" dele; ou "sem resposta">
<revisão dos arquivos em comum, se houve: a base e o hash, os arquivos, os revisores pedidos e a resposta de cada um, na mesma forma>

## Achados
<n>. <arquivo:linha> — <título e problema> — <foco> — <decisão | pendente> — <quem decidiu: sessão (trivial) | dono>

## Desvios
<O plano previa | O que ficou | Por quê | Decidido por, para cada achado decidido contra o plano; "nenhum">

## Refino
<cada commit docs(harness) e o achado que o originou; "nenhum">

## Em aberto
<o que ficou para depois e para quem; "nada">
```

Como o relatório da [`implementar-issue`](../implementar-issue/SKILL.md#7-relatar), ele descreve só estrutura e regra: nunca valores, descrições nem nomes vindos de `dados/` ou colados no chat, porque a orquestradora o copia para o plano, que é público.

Com orquestradora, avise-a pelo caminho da [`implementar-issue` §7](../implementar-issue/SKILL.md#7-relatar), que depende de o dono ter escrito nesta sessão, com `Fechamento de #<n> concluído: PR #<p>, merge <hash>` (ou `parado em <passo>: <motivo>`) na primeira linha e o arquivo do relatório. Sem orquestradora, mostre o relatório no chat.
