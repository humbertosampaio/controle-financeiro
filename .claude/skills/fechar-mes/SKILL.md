---
name: fechar-mes
description: Fecha um mês do controle financeiro com o usuário, da importação ao balanço conferido. Sincroniza o Open Finance, avisa buracos de período, espera o worker, roda o agente de conciliação, confirma vínculos e pagamentos de fatura com o usuário e mostra o que ficou em aberto e o balanço. Use quando o pedido for "/fechar-mes", "/fechar-mes 11 2026" ou "fechar o mês". Não serve para uma consulta isolada, como só o balanço ou só as transações do mês.
---

# fechar-mes

Leva um mês da importação ao balanço conferido, pelas ferramentas do servidor MCP `controle-financeiro` e por um script que roda o agente de conciliação. O AppHost precisa estar de pé, pelo Postgres e pelo worker.

Rodar de novo é a forma de retomar um fechamento interrompido: a sincronização e os vínculos não se repetem.

## Limites

- **Só as ferramentas do MCP, o script do passo 6 e a espera do passo 5** (`sleep 10`). Não chame a API, não rode o agente por outro comando, e não leia logs nem `dados/`. Quando a causa estiver num log, diga qual, e o usuário o consulta.
- **Nada do que aparecer aqui sai da conversa**: nem para arquivo, memória, issue, PR ou commit.
- **Quem decide é o usuário.** As ferramentas que gravam pedem a aprovação dele. Nunca proponha liberá-las nas permissões. A exceção é o agente: com o limiar do vínculo automático ligado, ele grava sozinho, sem passar por essa aprovação, e por isso só roda com o ok do usuário (passo 6).
- **Sem ninguém para responder** (modo `dontAsk`, execução agendada), nada grava: faça só as leituras. Não sincronize, não confirme nada e não rode o agente.

## 1. Mês

Os argumentos são o mês e o ano (`11 2026`). Sem eles, use o mês anterior ao de hoje e anuncie-o antes de começar. Mês em curso, futuro ou mais antigo que o anterior: peça confirmação.

O mês e o ano do fechamento valem para todas as chamadas abaixo, menos a busca do pagamento no passo 8.

## 2. Servidor

Se não houver nenhuma ferramenta do `controle-financeiro`, o servidor não está conectado: aponte os pré-requisitos e o registro do [docs/servidor-mcp.md](../../../docs/servidor-mcp.md), e pare.

Chame a `verificar_servidor`. Com o banco `indisponivel`, peça para subir o AppHost e pare:

```powershell
dotnet run --project src/ControleFinanceiro.AppHost
```

Se a `verificar_processamento` não existir entre as ferramentas, o servidor publicado está desatualizado: peça para publicá-lo de novo e reconectar com `/mcp`, e pare. A opção encerra os servidores em execução, que travam os arquivos, inclusive o desta sessão:

```powershell
pwsh scripts/PublicarMcp.ps1 -EncerrarServidores
```

## 3. Sincronização

Chame a `sincronizar_open_finance` sem período. O período padrão alcança os 12 meses até hoje, e a fatura que não cabe inteira nele fica de fora sem aviso. Por isso, se o dia 1 de dois meses antes do mês vier antes do início do padrão, ofereça um período no lugar do padrão: `inicio` nesse dia e `fim` no último dia do mês seguinte, ou hoje, se vier antes. O mês seguinte entra porque a fatura pode ser paga depois do vencimento, e as compras do fim do mês vêm na fatura dele.

- **Recusada:** siga, e avise que a cobertura do mês não foi conferida.
- **Erro com motivo:** mostre-o e pergunte se segue sem sincronizar.
- **Falha sem motivo:** lembre que o worker também sincroniza ao subir com o AppHost, e as duas podem ter se cruzado. Ofereça tentar de novo.

**Sem o relato**, porque a sincronização foi recusada, falhou ou não rodou, a skill não sabe quais faturas não fecham: diga nos passos 8 e 9 que elas não foram conferidas.

## 4. Cobertura

Leia o relato da sincronização e mostre um aviso para cada caso, com o banco e o final da conta ou do cartão:

| No relato | Aviso |
|---|---|
| `falha` da conexão | o banco não foi lido: a autorização precisa ser renovada |
| `avisos` da conexão, da conta, do cartão ou da fatura | o texto do aviso |
| `recusa` da conta, do cartão ou da fatura | o que não entrou, com o código |
| `periodoNaoImportado` da conta | o buraco, com as datas |
| `contaCriada` com `periodo.inicio` depois do dia 1 do mês | o mês começou sem dados |
| `periodo.fim` antes do fim do mês | o mês ainda não está completo |

No buraco, ofereça sincronizar o trecho, que pode ser de qualquer data passada. Diga que o período vale para todas as contas e cartões, que a Pluggy só devolve o que guarda e que a fatura que não cabe inteira nele fica de fora. Se o usuário aceitar, leia do relato novo só as falhas, os avisos e as recusas: o período dele é o do trecho, e não diz se o mês está completo.

Diga também que o aviso de buraco e o de conta criada só cobrem esta sincronização. O worker sincroniza ao subir com o AppHost e uma vez por dia: o que ele encontrou antes não se repete aqui nem fica no log dele. Sem aviso, portanto, não dá para afirmar que não há buraco.

## 5. Worker

O worker liga as compras do cartão às despesas fixas, vincula as parcelas, registra os estornos e reconhece as transferências próprias. Chame a `verificar_processamento` até as duas contagens zerarem, no máximo 6 vezes, com 10 segundos entre elas. Faça isso também sem ter sincronizado.

As contagens em zero dizem que o worker tratou o que já foi gravado, e não que a sincronização dele acabou. Sem uma sincronização bem-sucedida neste fechamento, avise que os dados podem estar pela metade se o AppHost acabou de subir, e ofereça sincronizar ou esperar antes de seguir.

Sem zerar, diga qual é o caso e pergunte se segue:

- **`pendentesSemFalha` que não baixa:** o worker está parado ou atrasado.
- **`pendentesComFalha`:** o tratamento de algum evento falhou, e o worker desiste dele depois de 10 falhas. A contagem pode não zerar sozinha, e o motivo está no log do worker.

Nos dois casos, compras de despesas fixas, parcelas, estornos e transferências próprias podem estar sem tratar, e o agente pode sugerir um par errado.

## 6. Agente

Leia a `listar_transacoes_sem_vinculo` e a `listar_despesas_pendentes` do mês. Se uma das duas vier vazia, não há o que casar: diga isso e vá ao passo 8.

Senão, diga que o agente gasta tokens da Claude API e que, com o limiar do vínculo automático ligado, grava vínculos sozinho, e pergunte se pode rodá-lo. Sem o ok, vá ao passo 8. Com ele, rode-o em segundo plano (`run_in_background`), a partir da raiz do repositório, e espere a notificação.

```bash
node scripts/fechamento-mes/conciliar-mes.mjs <mes> <ano>
```

- **Sucesso:** a saída traz `pendentes` (as sugestões a decidir), `vinculos` (os que o agente já gravou), `semSugestao` e `naoAvaliadas`. Se houver `naoAvaliadas`, diga quantas são: o agente não as tratou, ou a prévia delas falhou, e rodar de novo pode resolver.
- **Falha:** a saída traz `falha` e os `vinculos` gravados antes dela. Mostre a mensagem e o comando, que o usuário roda no terminal para ver o erro, e pergunte se segue sem as sugestões. Avise que o comando repete a conciliação inteira: gasta tokens de novo, pode gravar vínculos e pergunta sobre as sugestões no terminal. Se ele terminar bem lá, releia as duas listagens e vá ao passo 8.

Se houver `vinculos`, mostre a transação e a despesa de cada um, cruzando os ids com a `listar_transacoes_sem_vinculo` e a `listar_despesas_pendentes` lidas antes de ele rodar.

A resposta de uma gravação pode se perder, e o vínculo fica gravado sem aparecer em `vinculos`. Quando o agente falhar, ou a `falha` de um pendente disser que a `vincular_automaticamente` falhou, releia as duas listagens: a transação e a despesa que saíram delas e não estão em `vinculos` podem ter sido vinculadas pelo agente. Mostre-as assim, e não como sugestão em aberto.

## 7. Vínculos

Para cada item de `pendentes`, chame a `prever_vinculo` da despesa sugerida e de cada alternativa, com o id da despesa e **o mês e o ano do fechamento**. A despesa prevista se identifica assim, e o id não muda quando ela é gravada.

Mostre uma lista numerada com o resumo de cada opção, a confiança e os critérios da sugestão, e a `falha` quando houver. Diga quais opções o servidor recusou e por quê. Receba as escolhas de uma vez e chame a `confirmar_vinculo` uma a uma, com o resumo da prévia **sem nenhuma alteração**.

- **Recusa** não se repete, venha do usuário ou do servidor: a sugestão fica em aberto.
- **"O resumo não corresponde…"** é a exceção: refaça a prévia, mostre o resumo novo e pergunte de novo.
- **"O usuário já desfez o vínculo…":** só o refaça se ele pedir, com `refazerVinculoDesfeito`.
- **"A compra à vista é da fatura de outro mês…":** ela não cobra despesa deste mês. Diga isso e deixe-a em aberto.

## 8. Faturas

Só depois dos vínculos, para o resumo que o usuário aprova trazer todas as despesas já cobradas.

1. Chame a `listar_candidatos_pagamento_fatura` do mês. Para cada candidato, chame a `prever_pagamento_fatura` e mostre o resumo. Os que o usuário escolher vão à `confirmar_pagamento_fatura`, um a um, com o resumo sem alteração. As recusas seguem as regras do passo 7.
2. A fatura que não fecha não aparece entre os candidatos. Para cada uma que vence no mês, procure na `listar_transacoes` a saída com o total que o aviso da sincronização traz, ache o cartão na `listar_cartoes` e siga pela mesma prévia, com o mês e o ano do vencimento. O pagamento pode ser de 7 dias antes a 7 dias depois do vencimento: se esse intervalo passar da virada do mês, procure também no mês vizinho.
3. O aviso da fatura que não fecha se repete em toda sincronização, mesmo com ela paga. A prévia da fatura já paga pela mesma saída sai igual à da não paga, e confirmar de novo não registra outro pagamento. O que as separa é a `listar_transacoes_sem_vinculo` do mês da data da saída, que não traz a que já pagou uma fatura. Se a prévia for aceita e a saída faltar nessa lista, o pagamento já está registrado, por um fechamento anterior: diga isso, e não trate a fatura como pendência. Com a prévia recusada, a falta tem outro motivo, que é o do erro, e a fatura segue pendente, a não ser que o erro diga que outra saída já a pagou.

## 9. Fechamento

Releia tudo e mostre, nesta ordem:

1. **Balanço:** o `balanco_mensal`, com as entradas separadas entre a receita (empresas, rendimentos e terceiros) e o que não é receita (contas próprias, devolução de aporte e capital de investimento), e a receita a receber à parte, como estimativa.
2. **Em aberto:** a `listar_transacoes_sem_vinculo` e a `listar_despesas_pendentes`.
3. **Despesas a conferir:** na `listar_despesas_fixas`, as que têm `aConferir`. A fatura chegou e nenhuma compra está ligada a elas: ou não houve compra, ou ela já conta como despesa avulsa, ou está entre as saídas sem vínculo, em geral do mês anterior. Só mostre. Diga que cadastrar o alias do beneficiário, ou corrigir o início, o valor ou a margem da despesa fixa, faz o worker tentar a ligação de novo. A compra que ficou em dúvida o usuário confirma pela API, como nos [pré-requisitos do agente](../../../docs/agente-conciliacao.md#pré-requisitos).
4. **Faturas:** os candidatos a pagamento não confirmados e as faturas que não fecham e seguem sem pagamento registrado.
5. **Cobertura:** os avisos do passo 4 e o `beneficiariosSemAlias` de cada conta e fatura do relato.
6. **Limites do que foi mostrado:**
   - as entradas são as do extrato, pela data: a entrada na fatura do cartão, como o estorno, não conta;
   - terceiros é tudo o que não foi reconhecido: empréstimo, Pix devolvido e transferência própria ou investimento que o banco não identifica contam como receita ali;
   - a venda de ações pode aparecer como rendimento;
   - a receita a receber é uma estimativa do que falta para as empresas e os rendimentos chegarem à mediana dos 3 meses anteriores ao corrente que possuem extrato, e é zero no mês passado, quando os dois já chegaram a ela e quando nenhum dos 3 possui extrato;
   - as saídas sem vínculo não entram nos totais do balanço, nem a despesa prevista e a conferir;
   - a saída do cartão é listada pelo dia da compra, e a despesa, pelo mês em que a fatura vence;
   - a compra à vista cuja fatura vence noutro mês fica sem sugestão do agente, e se vincula à mão, pela `prever_vinculo` com o mês em que a fatura vence;
   - a fatura não paga e sem candidato só aparece no total pendente;
   - transferências próprias e aportes não aparecem entre as saídas sem vínculo.

Termine com o que ainda depende do usuário, e diga que rodar `/fechar-mes` de novo, com o mesmo mês, continua de onde parou.
