---
name: revisar-mudanca
description: Roda a revisão completa da branch do controle-financeiro antes do PR — gates mecânicos (build, testes, guardrail, varredura de secrets e de dados) e os agentes revisores pertinentes ao diff. Use quando a implementação está pronta, antes de abrir-pr.
---

# revisar-mudanca

Gates mecânicos primeiro (baratos e objetivos), agentes depois (caros e contextuais). Não adianta pedir revisão de código que não compila.

## 1. O que mudou

```bash
git fetch origin main --quiet
git diff origin/main...HEAD --stat
```

Decida os revisores pelo diff (esta tabela é a fonte de quando cada agente roda):

| O diff toca | Agente |
|---|---|
| `src/**` | `revisor-dominio` |
| `src/**` ou `tests/**` | `revisor-convencoes` |
| sempre (é barato rodar a mais e caro pular) | `revisor-privacidade` |
| código novo sem teste correspondente | `autor-de-testes` |

## 2. Gates mecânicos

Rode todos, inclusive os que "com certeza passam":

```bash
dotnet build ControleFinanceiro.slnx
dotnet test ControleFinanceiro.slnx --no-build --filter "FullyQualifiedName!~ControleFinanceiro.WebApi.Tests&FullyQualifiedName!~ControleFinanceiro.Mcp.Tests"
filtro=$(git diff --name-only --no-renames origin/main...HEAD | node scripts/harness/testes-afetados.mjs); echo "integração: ${filtro:-nenhum}"
filtro_mcp=$(git diff --name-only --no-renames origin/main...HEAD | node scripts/harness/testes-afetados.mjs --mcp); echo "servidor MCP: ${filtro_mcp:-nenhum}"
node scripts/harness/guardrail.test.mjs
node scripts/harness/testes-afetados.test.mjs
node scripts/harness/claude-md-aplicaveis.test.mjs
node scripts/harness/espelho-endpoints.test.mjs
node scripts/harness/instrucoes.test.mjs
sh .githooks/scan-staged.sh --branch origin/main
```

Depois, os testes de integração afetados (precisam do Docker), conforme o `filtro`:

- vazio: nenhum;
- `todos`: `dotnet test tests/ControleFinanceiro.WebApi.Tests --no-build`;
- outro valor: `dotnet test tests/ControleFinanceiro.WebApi.Tests --no-build --filter "$filtro"`.

Se o `filtro_mcp` não estiver vazio, rode também `dotnet test tests/ControleFinanceiro.Mcp.Tests --no-build`.

O último comando da lista varre os arquivos alterados na branch em busca de secret e de dado financeiro.

Se o diff toca `src/ControleFinanceiro.Domain/**` ou `src/ControleFinanceiro.Infrastructure.Persistence/**`, confira se o modelo do EF mudou sem migration:

```bash
dotnet tool restore
dotnet ef migrations has-pending-model-changes --project src/ControleFinanceiro.Infrastructure.Persistence
```

Saída diferente de "No changes have been made to the model since the last migration." (o comando sai com código 1) é vermelho: gere a migration ou desfaça a mudança no mapeamento. Sem essa conferência, o problema só aparece nos testes de integração, como falha no `MigrateAsync` que não aponta a causa.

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

## 4. Agentes

Rode os revisores escolhidos no passo 1, em paralelo. Se o `autor-de-testes` escrever testes, rode o passo 2 de novo.

## 5. Relatório

```
## Gates
build ✅ | unidade ✅ (N) | integração ✅ (N, filtro) | modelo do EF ✅ (ou "não se aplica") | guardrail ✅ | varredura ✅

## Revisores
<achados agrupados por severidade, com arquivo:linha>

## Não verificado
<o que nenhum gate ou revisor cobriu>
```

Todo achado, de qualquer severidade, é corrigido antes do `abrir-pr`, e a revisão roda de novo. Corrija você mesmo, antes do relatório, todo achado objetivo: o que tem uma correção só e não muda comportamento nem decisão do plano (doc, comentário ou `<remarks>` desatualizado, nome com substituto óbvio, teste que falta num lugar óbvio), e rode o passo 2 de novo. Vale também quando a sessão foi aberta só para revisar. Ao dono vão só os achados que pedem escolha (exceção a regra, mudança de comportamento, nome com mais de uma boa opção, decisão do plano), cada um com a sua recomendação. Achado que você não pretende atender (mesmo BAIXO, MÉDIO ou contrário a uma decisão fechada no plano): pare, explique ao dono o que o revisor apontou e por que você o ignoraria, e espere a decisão dele. Só ele decide ignorar; não basta citar o achado no PR ou no relato final.

## 6. Na sessão de fechamento

Chamada pela `orquestrar-issue` como `/revisar-mudanca <m> orquestradora <id>`, esta sessão leva a sub-issue `<m>` até o merge. `<id>` é o id `local_…` da orquestradora; a palavra `startedBy` no lugar dele quer dizer a sessão que iniciou esta (o campo `startedBy` desta sessão em `mcp__ccd_session_mgmt__list_sessions` com `linked: true`).

O relatório da seção 5 termina perguntando ao dono se pode abrir o PR. Com o ok, siga a `abrir-pr` nesta mesma sessão, até o CI verde e o merge. No fim, mande à orquestradora, por `SendMessage`, uma mensagem curta cuja primeira linha é `Fechamento de #<m> concluído: PR #<p>, merge <hash>`. Inclua os hashes novos das etapas, se o autosquash os mudou, e os achados que o dono decidiu, para a Execução.
