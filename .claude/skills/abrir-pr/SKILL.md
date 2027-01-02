---
name: abrir-pr
description: Publica a branch do controle-financeiro e abre o PR vinculado à issue (Closes #n) no GitHub. Use só depois que revisar-mudanca passou, todo achado foi corrigido ou dispensado pelo dono e ele deu o ok para abrir o PR.
---

# abrir-pr

Leva a branch revisada até o PR aberto e vinculado.

## 1. Pré-condições

- Está numa branch `<tipo>/<n>-<slug>`, não na `main`.
- `revisar-mudanca` rodou sobre a branch, a ponta conferida do relatório do fechamento é o `HEAD` (o [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento) da `revisar-mudanca`), e todo achado, de qualquer severidade, foi corrigido ou o dono decidiu ignorá-lo depois de ouvir o achado e o motivo.
- O dono viu o resultado da revisão e deu o ok explícito para abrir o PR, que a `revisar-mudanca` pede no passo 11. Sem esse ok, pare e peça: o merge depois do CI é automático, e este é o último ponto em que ele decide.
- Working tree limpo (`git status --short` vazio). Se houver mudança solta, pergunte se ela entra (num commit semântico próprio, pelo [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento)) ou fica de fora.

Extraia o número da issue do nome da branch. Se a branch não tiver número, **pergunte** qual issue o PR fecha.

## 2. Conferir os commits

```bash
git log origin/main..HEAD --format='%h %s'
```

Mostre a lista. Cada commit é um bloco coeso em Conventional Commits PT-BR. Se algum misturar assuntos, proponha a divisão antes de publicar.

O merge na `main` é com merge commit, sem squash: estes commits entram na `main` exatamente como estão. Por isso, um commit que só corrige algo criado na própria branch (ex.: `fix(hooks)` sobre um hook adicionado dois commits antes) deve ser dobrado no commit original antes do push:

```bash
git commit --fixup <sha-do-commit-original>
```

Com o PR já aberto, a correção também vai como fixup. O fixup, a divisão de commits e o autosquash seguem o [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento), como toda mudança depois da rodada. O rebase e o push com `--force-with-lease` pedem confirmação ao guardrail.

## 3. Atualizar com a `main`

Com a [base num PR aberto](../revisar-mudanca/SKILL.md#base-num-pr-aberto), espere antes o merge dele, em segundo plano, com o relatório em `parado em abrir-pr §3`:

```bash
until e=$(gh pr view <p> --json state,headRefOid --jq '.state + " " + .headRefOid') && [ "$e" != "OPEN <hash completo gravado da base>" ]; do sleep 60; done; echo "$e"
```

- `OPEN` com outro hash: a branch dele mudou. Atualize como na seção da base e volte a esperar.
- `CLOSED`, sem merge: leve ao dono.
- `MERGED`: a base volta a ser a `origin/main`. Siga abaixo, com o `git rebase --onto` da seção da base no lugar do `git rebase origin/main`.

Sempre, antes do push: outro PR pode ter entrado na `main` enquanto a branch era feita, e o PR tem de ser revisado e testado sobre a `main` que ele vai encontrar.

```bash
git fetch origin --quiet
git log --oneline HEAD..origin/main
```

Lista vazia: siga. Com commits, rebaseie a branch, publicada ou não (os commits entram na `main` como estão, então ficam sobre a ponta atual dela):

```bash
git rebase origin/main
```

Conflito trivial (os dois lados se juntam sem escolha, como imports ou linhas vizinhas), resolva e siga; com qualquer dúvida sobre o resultado, pare e mostre ao dono. Depois do rebase, siga a linha da atualização com a `main` no [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento).

## 4. Push

```bash
git push -u origin HEAD
```

Com a branch já publicada, o push segue o [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento): `--force-with-lease` e, com o PR aberto, de volta à §7.

## 5. PR

Título curto (até ~70 caracteres), no mesmo formato de commit. Corpo pelo template `.github/pull_request_template.md`:

```bash
gh pr create --base main --title "<tipo(escopo): Descrição>" --body-file <arquivo-do-corpo.md>
```

Escreva o corpo no diretório temporário da sessão e, quando a Execução do plano disser que há notas locais do planejamento, confira antes do `gh pr create` que nada delas está nele, como no [passo 11 da `revisar-mudanca`](../revisar-mudanca/SKILL.md#11-resultado-e-ok-do-dono). Uma correção feita depois, como a do CI vermelho, passa pela mesma conferência antes do push. O corpo leva:
- **O que muda e por quê**, em 1 a 3 frases, sem listar arquivos.
- **Como verificar**, com comandos.
- **Privacidade**: o que passou a sair da máquina, ou "nada".
- **Desvios do plano**: o link do comentário `<!-- plano -->`, apontando para a tabela Desvios da seção Execução, para quem revisa saber onde o código diverge do plano de propósito. O plano fica na issue indicada na linha `Plano: #<pai>` da sub-issue, ou na própria issue quando ela não for sub-issue:
  ```bash
  gh api repos/{owner}/{repo}/issues/<pai-ou-n>/comments --paginate --jq '.[] | select(.body | startswith("<!-- plano -->")) | .html_url'
  ```
  Tabela vazia: escreva "nenhum".
- `Closes #<n>` numa linha própria.
- Os itens do checklist do template ficam **desmarcados**: quem marca é o dono do repositório, depois de ler o diff.

## 6. Encerrar

Mostre o link do PR e confira que a issue aparece vinculada:

```bash
gh pr view --json closingIssuesReferences --jq '.closingIssuesReferences[].number'
```

Se vier vazio, o `Closes #n` não foi reconhecido: corrija o corpo com `gh pr edit`.

## 7. Esperar o CI e fazer o merge

O dono do repositório é o único que trabalha nele e revisa cada commit antes de ele ser feito (a aprovação do comando de commit), então não revisa o PR: a própria sessão espera o CI e faz o merge, sem pedir ok. O auto-merge do GitHub está desligado no repositório; por isso a espera é feita pela sessão, em segundo plano:

```bash
gh pr checks <numero> --watch --interval 30
```

- **CI verde:** merge com merge commit (squash e rebase estão desligados no repositório). O `--delete-branch` apaga a branch remota:
  ```bash
  gh pr merge <numero> --merge --delete-branch
  ```
  Depois, limpe o clone. O `gh` tenta trocar para a `main` e apagar a branch local, mas falha em silêncio quando a sessão roda num worktree, e não limpa as refs de branches remotas já apagadas:
  ```bash
  git fetch --prune origin
  git switch main && git pull --ff-only   # num worktree: git switch --detach origin/main
  git branch -d <branch-do-pr>            # se ainda existir; -d só apaga o que já está mergeado
  git branch --merged origin/main         # deve listar só a main
  ```
  Se a última lista trouxer outras branches, são sobras de PRs anteriores: mostre-as ao dono e apague com `git branch -d` só depois do ok dele. Nunca use `-D`.
- **CI vermelho:** corrija como fixup no commit de origem (correção não trivial vai ao dono, como no passo 7 da `revisar-mudanca`) e siga o [Estado do fechamento](../revisar-mudanca/SKILL.md#estado-do-fechamento), com `CI: <falha> — Decisão: <correção>` no lugar dos achados; depois, a análise do refino (passo 10), o autosquash, o push e de novo a espera.
- **Comentário de revisão no PR:** pare e pergunte ao dono antes do merge; a correção que ele decidir segue o caminho do CI vermelho.
- **Conflito com a `main`:** pare e pergunte ao dono antes do merge; a atualização segue a §3 e o push da §4, e volta a esta espera.

Ao fim, confira que a issue foi fechada (`gh issue view <n> --json state`).
