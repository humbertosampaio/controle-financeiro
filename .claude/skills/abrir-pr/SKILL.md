---
name: abrir-pr
description: Publica a branch do controle-financeiro e abre o PR vinculado à issue (Closes #n) no GitHub. Use só depois que revisar-mudanca passou, todo achado foi corrigido ou dispensado pelo dono e ele deu o ok para abrir o PR.
---

# abrir-pr

Leva a branch revisada até o PR aberto e vinculado.

## 1. Pré-condições

- Está numa branch `<tipo>/<n>-<slug>`, não na `main`.
- `revisar-mudanca` rodou sobre a branch, todo commit depois da rodada passou pela conferência do `revisor-correcoes`, e todo achado, de qualquer severidade, foi corrigido ou o dono decidiu ignorá-lo depois de ouvir o achado e o motivo.
- O dono viu o resultado da revisão e deu o ok explícito para abrir o PR, que a `revisar-mudanca` pede no passo 11. Sem esse ok, pare e peça: o merge depois do CI é automático, e este é o último ponto em que ele decide.
- Working tree limpo (`git status --short` vazio). Se houver mudança solta, pergunte se ela entra (num commit semântico próprio) ou fica de fora.

Extraia o número da issue do nome da branch. Se a branch não tiver número, **pergunte** qual issue o PR fecha.

## 2. Conferir os commits

```bash
git log origin/main..HEAD --format='%h %s'
```

Mostre a lista. Cada commit é um bloco coeso em Conventional Commits PT-BR. Se algum misturar assuntos, proponha a divisão antes de publicar.

O merge na `main` é com merge commit, sem squash: estes commits entram na `main` exatamente como estão. Por isso, um commit que só corrige algo criado na própria branch (ex.: `fix(hooks)` sobre um hook adicionado dois commits antes) deve ser dobrado no commit original antes do push:

```bash
git commit --fixup <sha-do-commit-original>
GIT_SEQUENCE_EDITOR=true git rebase -i --autosquash origin/main
```

O rebase pede confirmação ao guardrail. Se a branch já foi publicada, o push depois disso precisa de `--force-with-lease`, que também pede confirmação. Com o PR já aberto, a correção também vai como fixup. Todo conteúdo novo ou mudado depois da rodada (fixup, mudança solta que entra, correção pedida num comentário do PR) segue o ciclo do [passo 9 da `revisar-mudanca`](../revisar-mudanca/SKILL.md#9-conferir-as-correções): gates e `revisor-correcoes`, com a ponta conferida como revisada e, no lugar dos achados, `<mudança> — Decisão: <o que o dono aprovou>`, e a ponta nova gravada no relatório. A divisão de commits, que não muda o conteúdo, só grava a ponta nova. O `--keep-base` dobra sem trocar a base, que só a §3 atualiza.

## 3. Atualizar com a `main`

Sempre, antes do push: outro PR pode ter entrado na `main` enquanto a branch era feita, e o PR tem de ser revisado e testado sobre a `main` que ele vai encontrar.

```bash
git fetch origin main --quiet
git log --oneline HEAD..origin/main
```

Lista vazia: siga. Com commits, rebaseie a branch ainda não publicada (os commits entram na `main` como estão, então ficam sobre a ponta atual dela):

```bash
git rebase origin/main
```

Conflito trivial (os dois lados se juntam sem escolha, como imports ou linhas vizinhas), resolva e siga; com qualquer dúvida sobre o resultado, pare e mostre ao dono. Depois do rebase, rode de novo os gates mecânicos e as checagens rápidas da `revisar-mudanca` (passos 2 e 3). Se os commits novos da `main` tocam os arquivos do diff, a versão revisada não vale mais: volte ao passo 1 da `revisar-mudanca`, com a rodada sobre a branch rebaseada. Se não tocam, grave no relatório do fechamento a ponta rebaseada como conferida.

## 4. Push

```bash
git push -u origin HEAD
```

## 5. PR

Título curto (até ~70 caracteres), no mesmo formato de commit. Corpo pelo template `.github/pull_request_template.md`:

```bash
gh pr create --base main --title "<tipo(escopo): Descrição>" --body-file <arquivo-do-corpo.md>
```

Escreva o corpo no diretório temporário da sessão. Ele leva:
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
- **CI vermelho:** corrija como fixup no commit de origem e passe a correção pelo `revisor-correcoes` como no [passo 9 da `revisar-mudanca`](../revisar-mudanca/SKILL.md#9-conferir-as-correções), com a ponta conferida como revisada e, no lugar dos achados, `CI: <falha> — Decisão: <correção>` (correção não trivial vai ao dono, como no passo 7). Grave a ponta conferida no relatório, faça a análise do refino (passo 10), dobre com o autosquash (§2), grave a ponta dobrada como conferida, faça o push com `--force-with-lease` e espere de novo.
- **Conflito com a `main`, ou um comentário de revisão no PR:** pare e pergunte ao dono antes do merge.

Ao fim, confira que a issue foi fechada (`gh issue view <n> --json state`).
